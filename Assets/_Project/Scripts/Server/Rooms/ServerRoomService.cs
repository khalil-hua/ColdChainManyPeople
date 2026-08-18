using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ColdChain.Networking;
using Mirror;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zenject;

namespace ColdChain.Rooms
{
    /// <summary>
    /// 单个 Dedicated Server 进程内的权威多房间状态机。Network 层只把消息转交到这里，
    /// 房间规则、成员顺序、准备校验与游戏实例生命周期均不依赖客户端数据。
    /// </summary>
    public sealed class ServerRoomService : IInitializable, IDisposable, IRoomConnectionLookup
    {
        private sealed class ClientSession
        {
            public NetworkConnection Connection;
            public PlayerProfile Profile;
            public RoomRuntime Room;
            public CharacterType Character = CharacterType.Character1;
            public byte SlotIndex;
            public bool Ready;
            public bool GameSceneReady;
        }

        private sealed class RoomRuntime
        {
            public readonly Guid RuntimeId = Guid.NewGuid();
            public readonly List<ClientSession> Members = new List<ClientSession>(RoomRules.MaxCapacity);
            public readonly List<GameObject> NetworkObjects = new List<GameObject>();
            public string Code;
            public string Name;
            public string OwnerPlayerId;
            public byte MaxPlayers;
            public RoomPassword Password;
            public RoomState State = RoomState.Waiting;
            public Scene GameScene;
        }

        private readonly ProjectNetworkManager networkManager;
        private readonly IPlayerProfileSource profileSource;
        private readonly IRoomLifecycleGateway lifecycleGateway;
        private readonly Dictionary<int, ClientSession> sessions = new Dictionary<int, ClientSession>();
        private readonly Dictionary<string, ClientSession> players = new Dictionary<string, ClientSession>(StringComparer.Ordinal);
        private readonly Dictionary<string, RoomRuntime> rooms = new Dictionary<string, RoomRuntime>(StringComparer.Ordinal);
        private readonly Queue<RoomRuntime> gameLoadQueue = new Queue<RoomRuntime>();

        private bool handlersRegistered;
        private bool processingGameLoads;

        public ServerRoomService(
            ProjectNetworkManager networkManager,
            IPlayerProfileSource profileSource,
            IRoomLifecycleGateway lifecycleGateway)
        {
            this.networkManager = networkManager;
            this.profileSource = profileSource;
            this.lifecycleGateway = lifecycleGateway;
        }

        public void Initialize()
        {
            networkManager.ServerStarted += OnServerStarted;
            networkManager.ServerStopped += OnServerStopped;
            networkManager.ServerDisconnected += OnServerDisconnected;
        }

        public void Dispose()
        {
            networkManager.ServerStarted -= OnServerStarted;
            networkManager.ServerStopped -= OnServerStopped;
            networkManager.ServerDisconnected -= OnServerDisconnected;
            UnregisterHandlers();
            sessions.Clear();
            players.Clear();
            rooms.Clear();
            gameLoadQueue.Clear();
        }

        public bool TryGetRoomId(NetworkConnection connection, out Guid roomId)
        {
            if (connection != null && sessions.TryGetValue(connection.connectionId, out ClientSession session) && session.Room != null)
            {
                roomId = session.Room.RuntimeId;
                return true;
            }

            roomId = Guid.Empty;
            return false;
        }

        private void OnServerStarted()
        {
            RegisterHandlers();
            RoomSummary[] initialRooms = lifecycleGateway.GetInitialRooms();
            if (initialRooms != null && initialRooms.Length > 0)
            {
                Debug.LogWarning("[Rooms] 1.0 ignores pre-created rooms because every room requires a connected owner.");
            }

            BroadcastRoomList();
        }

        private void OnServerStopped()
        {
            UnregisterHandlers();
            sessions.Clear();
            players.Clear();
            rooms.Clear();
            gameLoadQueue.Clear();
            processingGameLoads = false;
        }

        private void RegisterHandlers()
        {
            if (handlersRegistered)
            {
                return;
            }

            handlersRegistered = true;
            NetworkServer.RegisterHandler<ClientHelloMessage>(OnClientHello);
            NetworkServer.RegisterHandler<RoomCommandMessage>(OnRoomCommand);
            NetworkServer.RegisterHandler<ClientSceneReadyMessage>(OnClientSceneReady);
        }

        private void UnregisterHandlers()
        {
            if (!handlersRegistered)
            {
                return;
            }

            handlersRegistered = false;
            NetworkServer.UnregisterHandler<ClientHelloMessage>();
            NetworkServer.UnregisterHandler<RoomCommandMessage>();
            NetworkServer.UnregisterHandler<ClientSceneReadyMessage>();
        }

        private void OnClientHello(NetworkConnection connection, ClientHelloMessage message)
        {
            string playerId = Normalize(message.PlayerId);
            string playerName = Normalize(message.PlayerName);
            if (!profileSource.TryGet(playerId, out PlayerProfile configured) ||
                !string.Equals(configured.PlayerName, playerName, StringComparison.Ordinal))
            {
                SendResult(connection, RoomCommandType.Refresh, RoomErrorCode.InvalidRequest, "模拟玩家资料无效。", null);
                return;
            }

            if (sessions.TryGetValue(connection.connectionId, out ClientSession existing) && existing.Room != null)
            {
                SendResult(connection, RoomCommandType.Refresh, RoomErrorCode.AlreadyInRoom, "进入房间后不能切换测试玩家。", existing.Room.Code);
                return;
            }

            if (players.TryGetValue(playerId, out ClientSession duplicate) && duplicate.Connection != connection)
            {
                SendResult(connection, RoomCommandType.Refresh, RoomErrorCode.DuplicatePlayer, "该玩家已经在线，请选择其他测试玩家。", null);
                return;
            }

            if (existing != null)
            {
                players.Remove(existing.Profile.PlayerId);
            }

            ClientSession session = existing ?? new ClientSession { Connection = connection };
            session.Profile = configured;
            session.Character = CharacterType.Character1;
            sessions[connection.connectionId] = session;
            players[configured.PlayerId] = session;

            SendResult(connection, RoomCommandType.Refresh, RoomErrorCode.None, $"已登录：{configured.PlayerName}", null);
            SendRoomList(connection);
        }

        private void OnRoomCommand(NetworkConnection connection, RoomCommandMessage message)
        {
            if (!sessions.TryGetValue(connection.connectionId, out ClientSession session))
            {
                SendResult(connection, message.Command, RoomErrorCode.NotRegistered, "请先选择并登记模拟玩家。", null);
                return;
            }

            switch (message.Command)
            {
                case RoomCommandType.Refresh:
                    SendRoomList(connection);
                    break;
                case RoomCommandType.Create:
                    CreateRoom(session, message);
                    break;
                case RoomCommandType.Join:
                    JoinRoom(session, message);
                    break;
                case RoomCommandType.Leave:
                    LeaveRoom(session);
                    break;
                case RoomCommandType.Close:
                    CloseRoom(session);
                    break;
                case RoomCommandType.SetReady:
                    SetReady(session, message.Ready);
                    break;
                case RoomCommandType.ChangeCharacter:
                    ChangeCharacter(session, message.Character);
                    break;
                case RoomCommandType.StartGame:
                    StartGame(session);
                    break;
                default:
                    SendResult(connection, message.Command, RoomErrorCode.InvalidRequest, "未知房间命令。", null);
                    break;
            }
        }

        private void CreateRoom(ClientSession owner, RoomCommandMessage message)
        {
            if (owner.Room != null)
            {
                SendResult(owner.Connection, message.Command, RoomErrorCode.AlreadyInRoom, "你已经在一个房间中。", owner.Room.Code);
                return;
            }

            string roomName = Normalize(message.RoomName);
            string password = message.Password ?? string.Empty;
            if (string.IsNullOrEmpty(roomName) || roomName.Length > RoomRules.MaxRoomNameLength ||
                password.Length > RoomRules.MaxPasswordLength ||
                message.MaxPlayers < RoomRules.MinCapacity || message.MaxPlayers > RoomRules.MaxCapacity ||
                !RoomRules.IsValidCharacter(message.Character))
            {
                SendResult(owner.Connection, message.Command, RoomErrorCode.InvalidRequest, "房间名称、密码、人数或角色参数不合法。", null);
                return;
            }

            RoomRuntime room = new RoomRuntime
            {
                Code = GenerateRoomCode(),
                Name = roomName,
                OwnerPlayerId = owner.Profile.PlayerId,
                MaxPlayers = (byte)message.MaxPlayers,
                Password = RoomPassword.Create(password)
            };

            rooms.Add(room.Code, room);
            AddMember(room, owner, message.Character);
            CompleteRoomEntry(owner, RoomCommandType.Create, "房间创建成功。");
        }

        private void JoinRoom(ClientSession session, RoomCommandMessage message)
        {
            if (session.Room != null)
            {
                SendResult(session.Connection, message.Command, RoomErrorCode.AlreadyInRoom, "你已经在一个房间中。", session.Room.Code);
                return;
            }

            string code = Normalize(message.RoomCode);
            if (!rooms.TryGetValue(code, out RoomRuntime room))
            {
                SendResult(session.Connection, message.Command, RoomErrorCode.RoomNotFound, "房间码不存在。", code);
                return;
            }

            if (room.State != RoomState.Waiting)
            {
                SendResult(session.Connection, message.Command, RoomErrorCode.RoomNotJoinable, "房间已经开始游戏。", code);
                return;
            }

            if (room.Members.Count >= room.MaxPlayers)
            {
                SendResult(session.Connection, message.Command, RoomErrorCode.RoomFull, "房间人数已满。", code);
                return;
            }

            if (!RoomRules.IsValidCharacter(message.Character))
            {
                SendResult(session.Connection, message.Command, RoomErrorCode.InvalidRequest, "角色类别无效。", code);
                return;
            }

            if (room.Password != null)
            {
                if (string.IsNullOrEmpty(message.Password))
                {
                    SendResult(session.Connection, message.Command, RoomErrorCode.PasswordRequired, "该房间需要密码。", code);
                    return;
                }

                if (!room.Password.Verify(message.Password))
                {
                    SendResult(session.Connection, message.Command, RoomErrorCode.WrongPassword, "房间密码错误。", code);
                    return;
                }
            }

            AddMember(room, session, message.Character);
            CompleteRoomEntry(session, RoomCommandType.Join, "加入房间成功。");
        }

        private void CompleteRoomEntry(ClientSession session, RoomCommandType command, string message)
        {
            SendResult(session.Connection, command, RoomErrorCode.None, message, session.Room.Code);
            session.Connection.Send(new RoomSceneMessage { Scene = ClientRoomScene.Room, RoomCode = session.Room.Code });
            PublishRoom(session.Room);
            BroadcastRoomList();
        }

        private void AddMember(RoomRuntime room, ClientSession session, CharacterType character)
        {
            session.Room = room;
            session.Character = character;
            session.Ready = false;
            session.GameSceneReady = false;
            session.SlotIndex = FindAvailableSlot(room);
            room.Members.Add(session);
        }

        private void LeaveRoom(ClientSession session)
        {
            if (session.Room == null)
            {
                SendResult(session.Connection, RoomCommandType.Leave, RoomErrorCode.NotInRoom, "当前不在房间中。", null);
                return;
            }

            RoomRuntime room = session.Room;
            if (IsOwner(room, session))
            {
                DestroyRoom(room, "房主已退出，房间已关闭。");
                return;
            }

            RemoveMember(room, session);
            SendResult(session.Connection, RoomCommandType.Leave, RoomErrorCode.None, "已退出房间。", null);
            session.Connection.Send(new RoomSceneMessage { Scene = ClientRoomScene.Offline, RoomCode = null });
            PublishRoom(room);
            BroadcastRoomList();
        }

        private void CloseRoom(ClientSession session)
        {
            if (session.Room == null)
            {
                SendResult(session.Connection, RoomCommandType.Close, RoomErrorCode.NotInRoom, "当前不在房间中。", null);
                return;
            }

            if (!IsOwner(session.Room, session))
            {
                SendResult(session.Connection, RoomCommandType.Close, RoomErrorCode.NotOwner, "只有房主可以关闭房间。", session.Room.Code);
                return;
            }

            DestroyRoom(session.Room, "房间已关闭。");
        }

        private void SetReady(ClientSession session, bool ready)
        {
            if (!RequireWaitingRoom(session, RoomCommandType.SetReady, out RoomRuntime room))
            {
                return;
            }

            if (IsOwner(room, session))
            {
                session.Ready = false;
                SendResult(session.Connection, RoomCommandType.SetReady, RoomErrorCode.InvalidRequest, "房主无需准备。", room.Code);
                return;
            }

            session.Ready = ready;
            SendResult(session.Connection, RoomCommandType.SetReady, RoomErrorCode.None, ready ? "已准备。" : "已取消准备。", room.Code);
            PublishRoom(room);
        }

        private void ChangeCharacter(ClientSession session, CharacterType character)
        {
            if (!RequireWaitingRoom(session, RoomCommandType.ChangeCharacter, out RoomRuntime room))
            {
                return;
            }

            if (!RoomRules.IsValidCharacter(character))
            {
                SendResult(session.Connection, RoomCommandType.ChangeCharacter, RoomErrorCode.InvalidRequest, "角色类别无效。", room.Code);
                return;
            }

            session.Character = character;
            if (!IsOwner(room, session))
            {
                session.Ready = false;
            }

            SendResult(session.Connection, RoomCommandType.ChangeCharacter, RoomErrorCode.None, $"已选择 {character}。", room.Code);
            PublishRoom(room);
        }

        private void StartGame(ClientSession session)
        {
            if (!RequireWaitingRoom(session, RoomCommandType.StartGame, out RoomRuntime room))
            {
                return;
            }

            if (!IsOwner(room, session))
            {
                SendResult(session.Connection, RoomCommandType.StartGame, RoomErrorCode.NotOwner, "只有房主可以开始游戏。", room.Code);
                return;
            }

            string[] notReady = room.Members
                .Where(member => !IsOwner(room, member) && !member.Ready)
                .Select(member => member.Profile.PlayerName)
                .ToArray();
            if (notReady.Length > 0)
            {
                SendResult(session.Connection, RoomCommandType.StartGame, RoomErrorCode.MembersNotReady,
                    $"未准备：{string.Join("、", notReady)}", room.Code);
                return;
            }

            room.State = RoomState.LoadingGame;
            for (int index = 0; index < room.Members.Count; index++)
            {
                room.Members[index].GameSceneReady = false;
            }

            SendResult(session.Connection, RoomCommandType.StartGame, RoomErrorCode.None, "正在加载游戏场景。", room.Code);
            PublishRoom(room);
            BroadcastRoomList();
            gameLoadQueue.Enqueue(room);
            if (!processingGameLoads)
            {
                networkManager.StartCoroutine(ProcessGameLoadQueue());
            }
        }

        private IEnumerator ProcessGameLoadQueue()
        {
            processingGameLoads = true;
            while (gameLoadQueue.Count > 0)
            {
                RoomRuntime room = gameLoadQueue.Dequeue();
                if (!rooms.ContainsKey(room.Code) || room.State != RoomState.LoadingGame)
                {
                    continue;
                }

                AsyncOperation operation = SceneManager.LoadSceneAsync(
                    "Game",
                    new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
                if (operation == null)
                {
                    FailGameLoad(room, "服务端无法加载 Game 场景。");
                    continue;
                }

                yield return operation;
                room.GameScene = FindNewestUnclaimedGameScene();
                if (!room.GameScene.IsValid())
                {
                    FailGameLoad(room, "服务端未找到新加载的 Game 场景实例。");
                    continue;
                }

                RoomGameWorldBuilder.BuildServerWorld(room.GameScene, room.RuntimeId, networkManager, room.NetworkObjects);
                for (int index = 0; index < room.Members.Count; index++)
                {
                    room.Members[index].Connection.Send(new RoomSceneMessage
                    {
                        Scene = ClientRoomScene.Game,
                        RoomCode = room.Code
                    });
                }
            }

            processingGameLoads = false;
        }

        private Scene FindNewestUnclaimedGameScene()
        {
            for (int index = SceneManager.sceneCount - 1; index >= 0; index--)
            {
                Scene scene = SceneManager.GetSceneAt(index);
                if (!scene.isLoaded || !string.Equals(scene.name, "Game", StringComparison.Ordinal))
                {
                    continue;
                }

                bool claimed = rooms.Values.Any(room => room.GameScene.IsValid() && room.GameScene.handle == scene.handle);
                if (!claimed)
                {
                    return scene;
                }
            }

            return default(Scene);
        }

        private void OnClientSceneReady(NetworkConnection connection, ClientSceneReadyMessage message)
        {
            if (message.Scene != ClientRoomScene.Game ||
                !sessions.TryGetValue(connection.connectionId, out ClientSession session) ||
                session.Room == null ||
                session.Room.State != RoomState.LoadingGame ||
                session.GameSceneReady)
            {
                return;
            }

            RoomRuntime room = session.Room;
            session.GameSceneReady = true;
            SpawnGamePlayer(room, session);
            if (room.Members.All(member => member.GameSceneReady))
            {
                room.State = RoomState.Playing;
                PublishRoom(room);
                BroadcastRoomList();
            }
        }

        private void SpawnGamePlayer(RoomRuntime room, ClientSession session)
        {
            if (session.Connection.identity != null)
            {
                NetworkServer.DestroyPlayerForConnection(session.Connection);
            }

            Vector3 spawnPosition = new Vector3((session.SlotIndex % 4) * 2f - 3f, 0.05f, (session.SlotIndex / 4) * 2f - 1f);
            GameObject player = UnityEngine.Object.Instantiate(networkManager.playerPrefab, spawnPosition, Quaternion.identity);
            SceneManager.MoveGameObjectToScene(player, room.GameScene);

            RoomVisibility visibility = player.GetComponent<RoomVisibility>();
            if (visibility == null)
            {
                Debug.LogError("[Rooms] NetworkPlayer prefab is missing RoomVisibility.");
                UnityEngine.Object.Destroy(player);
                FailGameLoad(room, "NetworkPlayer 配置缺少 RoomVisibility。");
                return;
            }

            visibility.SetRoomId(room.RuntimeId);
            NetworkCharacterVisual characterVisual = player.GetComponent<NetworkCharacterVisual>();
            if (characterVisual != null)
            {
                characterVisual.SetServerCharacter(session.Character, session.Profile.PlayerName);
            }

            ColdChain.Networking.NetworkPlayer networkPlayer =
                player.GetComponent<ColdChain.Networking.NetworkPlayer>();
            if (networkPlayer != null)
            {
                networkPlayer.ConfigureIdentity(session.Profile.PlayerId, session.Profile.PlayerName);
            }

            if (!NetworkServer.AddPlayerForConnection(session.Connection, player))
            {
                UnityEngine.Object.Destroy(player);
                FailGameLoad(room, $"无法为 {session.Profile.PlayerName} 创建游戏玩家。");
                return;
            }

            // AddPlayerForConnection 完成后 connection.identity 才能稳定代表本地玩家。
            // 此时再刷新房间观察者，避免在旧版 Mirror 首次 Spawn 中重入发送消息。
            visibility.RebuildRoomObservers();
            room.NetworkObjects.Add(player);
            networkManager.NotifyServerPlayerAdded(session.Connection, player);
            Debug.Log(
                $"[Rooms] Game player ready. Room={room.Code}, " +
                $"Connection={session.Connection.connectionId}, NetId={player.GetComponent<NetworkIdentity>().netId}.");
        }

        private void FailGameLoad(RoomRuntime room, string message)
        {
            Debug.LogError($"[Rooms] {message} Room={room.Code}");
            ClientSession[] members = room.Members.ToArray();
            for (int index = 0; index < members.Length; index++)
            {
                SendResult(members[index].Connection, RoomCommandType.StartGame, RoomErrorCode.SceneLoadFailed, message, room.Code);
            }

            DestroyRoom(room, "游戏场景加载失败，房间已关闭。");
        }

        private bool RequireWaitingRoom(ClientSession session, RoomCommandType command, out RoomRuntime room)
        {
            room = session.Room;
            if (room == null)
            {
                SendResult(session.Connection, command, RoomErrorCode.NotInRoom, "当前不在房间中。", null);
                return false;
            }

            if (room.State != RoomState.Waiting)
            {
                SendResult(session.Connection, command, RoomErrorCode.RoomNotJoinable, "房间当前不能执行该操作。", room.Code);
                return false;
            }

            return true;
        }

        private void OnServerDisconnected(NetworkConnection connection)
        {
            if (!sessions.TryGetValue(connection.connectionId, out ClientSession session))
            {
                return;
            }

            players.Remove(session.Profile.PlayerId);
            sessions.Remove(connection.connectionId);

            if (session.Room != null)
            {
                RoomRuntime room = session.Room;
                if (IsOwner(room, session))
                {
                    DestroyRoom(room, "房主已断线，房间已关闭。", connection);
                }
                else
                {
                    RemoveMember(room, session);
                    PublishRoom(room);
                    BroadcastRoomList();
                }
            }

        }

        private void RemoveMember(RoomRuntime room, ClientSession session)
        {
            room.Members.Remove(session);
            session.Room = null;
            session.Ready = false;
            session.GameSceneReady = false;
            if (session.Connection.identity != null)
            {
                NetworkServer.DestroyPlayerForConnection(session.Connection);
            }
        }

        private void DestroyRoom(RoomRuntime room, string reason, NetworkConnection disconnectedOwner = null)
        {
            if (room == null || !rooms.ContainsKey(room.Code))
            {
                return;
            }

            room.State = RoomState.Closing;
            ClientSession[] members = room.Members.ToArray();
            room.Members.Clear();
            for (int index = 0; index < members.Length; index++)
            {
                ClientSession member = members[index];
                member.Room = null;
                member.Ready = false;
                member.GameSceneReady = false;
                if (member.Connection.identity != null)
                {
                    NetworkServer.DestroyPlayerForConnection(member.Connection);
                }

                if (member.Connection != disconnectedOwner)
                {
                    SendResult(member.Connection, RoomCommandType.Close, RoomErrorCode.None, reason, room.Code);
                    member.Connection.Send(new RoomSceneMessage { Scene = ClientRoomScene.Offline, RoomCode = room.Code });
                }
            }

            for (int index = room.NetworkObjects.Count - 1; index >= 0; index--)
            {
                GameObject networkObject = room.NetworkObjects[index];
                if (networkObject != null && networkObject.GetComponent<NetworkIdentity>() != null)
                {
                    NetworkServer.Destroy(networkObject);
                }
            }
            room.NetworkObjects.Clear();

            rooms.Remove(room.Code);
            lifecycleGateway.PublishRoomDestroyed(room.Code);
            if (room.GameScene.IsValid() && room.GameScene.isLoaded)
            {
                networkManager.StartCoroutine(UnloadGameScene(room.GameScene));
            }

            BroadcastRoomList();
        }

        private static IEnumerator UnloadGameScene(Scene scene)
        {
            AsyncOperation operation = SceneManager.UnloadSceneAsync(scene);
            if (operation != null)
            {
                yield return operation;
            }
        }

        private void PublishRoom(RoomRuntime room)
        {
            RoomSnapshot snapshot = BuildSnapshot(room);
            lifecycleGateway.PublishRoom(snapshot);
            RoomSnapshotMessage message = new RoomSnapshotMessage { Snapshot = snapshot };
            for (int index = 0; index < room.Members.Count; index++)
            {
                room.Members[index].Connection.Send(message);
            }
        }

        private RoomSnapshot BuildSnapshot(RoomRuntime room)
        {
            RoomMemberSnapshot[] members = room.Members
                .OrderBy(member => member.SlotIndex)
                .Select(member => new RoomMemberSnapshot
                {
                    PlayerId = member.Profile.PlayerId,
                    PlayerName = member.Profile.PlayerName,
                    Character = member.Character,
                    SlotIndex = member.SlotIndex,
                    IsOwner = IsOwner(room, member),
                    IsReady = member.Ready
                })
                .ToArray();

            return new RoomSnapshot
            {
                Summary = BuildSummary(room),
                Members = members
            };
        }

        private RoomSummary BuildSummary(RoomRuntime room)
        {
            string ownerName = room.Members
                .Where(member => string.Equals(member.Profile.PlayerId, room.OwnerPlayerId, StringComparison.Ordinal))
                .Select(member => member.Profile.PlayerName)
                .FirstOrDefault() ?? string.Empty;
            return new RoomSummary
            {
                RoomCode = room.Code,
                RoomName = room.Name,
                OwnerPlayerId = room.OwnerPlayerId,
                OwnerName = ownerName,
                HasPassword = room.Password != null,
                MaxPlayers = room.MaxPlayers,
                JoinedPlayers = (byte)room.Members.Count,
                State = room.State
            };
        }

        private void BroadcastRoomList()
        {
            RoomSummary[] summaries = rooms.Values
                .OrderBy(room => room.Code)
                .Select(BuildSummary)
                .ToArray();
            lifecycleGateway.PublishRooms(summaries);
            RoomListMessage message = new RoomListMessage { Rooms = summaries };
            foreach (ClientSession session in sessions.Values)
            {
                session.Connection.Send(message);
            }
        }

        private void SendRoomList(NetworkConnection connection)
        {
            connection.Send(new RoomListMessage
            {
                Rooms = rooms.Values.OrderBy(room => room.Code).Select(BuildSummary).ToArray()
            });
        }

        private static void SendResult(
            NetworkConnection connection,
            RoomCommandType command,
            RoomErrorCode error,
            string message,
            string roomCode)
        {
            connection.Send(new RoomResultMessage
            {
                Command = command,
                Error = error,
                Message = message,
                RoomCode = roomCode
            });
        }

        private string GenerateRoomCode()
        {
            for (int attempt = 0; attempt < 1000000; attempt++)
            {
                string code = UnityEngine.Random.Range(0, 1000000).ToString("D6");
                if (!rooms.ContainsKey(code))
                {
                    return code;
                }
            }

            throw new InvalidOperationException("No room code is available.");
        }

        private static byte FindAvailableSlot(RoomRuntime room)
        {
            for (byte slot = 0; slot < RoomRules.MaxCapacity; slot++)
            {
                bool used = room.Members.Any(member => member.SlotIndex == slot);
                if (!used)
                {
                    return slot;
                }
            }

            throw new InvalidOperationException("Room has no available slot.");
        }

        private static bool IsOwner(RoomRuntime room, ClientSession session)
        {
            return string.Equals(room.OwnerPlayerId, session.Profile.PlayerId, StringComparison.Ordinal);
        }

        private static string Normalize(string value)
        {
            return value != null ? value.Trim() : string.Empty;
        }
    }
}
