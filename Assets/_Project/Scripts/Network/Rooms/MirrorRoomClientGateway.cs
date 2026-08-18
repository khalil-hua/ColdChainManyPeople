using System;
using Mirror;

namespace ColdChain.Rooms
{
    public sealed class MirrorRoomClientGateway : IRoomClientGateway, IDisposable
    {
        private bool handlersRegistered;
        private bool connected;
        private PlayerProfile currentProfile;
        private PlayerProfile pendingProfile;

        public event Action<bool> ConnectionChanged;
        public event Action<RoomSummary[]> RoomListChanged;
        public event Action<RoomSnapshot> RoomChanged;
        public event Action<RoomCommandType, RoomErrorCode, string, string> OperationCompleted;
        public event Action<ClientRoomScene> SceneRequested;

        public bool IsConnected => connected && NetworkClient.isConnected;
        public PlayerProfile CurrentProfile => currentProfile;

        public void Attach()
        {
            if (handlersRegistered)
            {
                return;
            }

            handlersRegistered = true;
            NetworkClient.RegisterHandler<RoomListMessage>(OnRoomList);
            NetworkClient.RegisterHandler<RoomSnapshotMessage>(OnRoomSnapshot);
            NetworkClient.RegisterHandler<RoomResultMessage>(OnRoomResult);
            NetworkClient.RegisterHandler<RoomSceneMessage>(OnRoomScene);
        }

        public void NotifyConnected()
        {
            connected = true;
            ConnectionChanged?.Invoke(true);
            SendHelloIfPossible();
        }

        public void NotifyDisconnected()
        {
            connected = false;
            // NetworkClient.Shutdown 会清空全部 handler；允许下一次 StartClient 重新注册。
            handlersRegistered = false;
            ConnectionChanged?.Invoke(false);
        }

        public void SelectProfile(PlayerProfile profile)
        {
            pendingProfile = profile;
            SendHelloIfPossible();
        }

        public void RefreshRooms()
        {
            Send(new RoomCommandMessage { Command = RoomCommandType.Refresh });
        }

        public void CreateRoom(string roomName, string password, int maxPlayers, CharacterType character)
        {
            Send(new RoomCommandMessage
            {
                Command = RoomCommandType.Create,
                RoomName = roomName,
                Password = password,
                MaxPlayers = maxPlayers,
                Character = character
            });
        }

        public void JoinRoom(string roomCode, string password, CharacterType character)
        {
            Send(new RoomCommandMessage
            {
                Command = RoomCommandType.Join,
                RoomCode = roomCode,
                Password = password,
                Character = character
            });
        }

        public void LeaveRoom()
        {
            Send(new RoomCommandMessage { Command = RoomCommandType.Leave });
        }

        public void CloseRoom()
        {
            Send(new RoomCommandMessage { Command = RoomCommandType.Close });
        }

        public void SetReady(bool ready)
        {
            Send(new RoomCommandMessage { Command = RoomCommandType.SetReady, Ready = ready });
        }

        public void ChangeCharacter(CharacterType character)
        {
            Send(new RoomCommandMessage { Command = RoomCommandType.ChangeCharacter, Character = character });
        }

        public void StartGame()
        {
            Send(new RoomCommandMessage { Command = RoomCommandType.StartGame });
        }

        public void NotifySceneReady(ClientRoomScene scene)
        {
            if (IsConnected)
            {
                NetworkClient.Send(new ClientSceneReadyMessage { Scene = scene });
            }
        }

        public void Dispose()
        {
            if (!handlersRegistered)
            {
                return;
            }

            handlersRegistered = false;
            NetworkClient.UnregisterHandler<RoomListMessage>();
            NetworkClient.UnregisterHandler<RoomSnapshotMessage>();
            NetworkClient.UnregisterHandler<RoomResultMessage>();
            NetworkClient.UnregisterHandler<RoomSceneMessage>();
        }

        private void SendHelloIfPossible()
        {
            if (!IsConnected || string.IsNullOrWhiteSpace(pendingProfile.PlayerId))
            {
                return;
            }

            NetworkClient.Send(new ClientHelloMessage
            {
                PlayerId = pendingProfile.PlayerId,
                PlayerName = pendingProfile.PlayerName
            });
        }

        private void Send(RoomCommandMessage message)
        {
            if (!IsConnected)
            {
                OperationCompleted?.Invoke(message.Command, RoomErrorCode.ServerError, "尚未连接 Mirror 服务。", message.RoomCode);
                return;
            }

            NetworkClient.Send(message);
        }

        private void OnRoomList(NetworkConnection connection, RoomListMessage message)
        {
            RoomListChanged?.Invoke(message.Rooms ?? new RoomSummary[0]);
        }

        private void OnRoomSnapshot(NetworkConnection connection, RoomSnapshotMessage message)
        {
            RoomChanged?.Invoke(message.Snapshot);
        }

        private void OnRoomResult(NetworkConnection connection, RoomResultMessage message)
        {
            if (message.Command == RoomCommandType.Refresh && message.Error == RoomErrorCode.None &&
                !string.IsNullOrEmpty(pendingProfile.PlayerId))
            {
                currentProfile = pendingProfile;
            }
            OperationCompleted?.Invoke(message.Command, message.Error, message.Message, message.RoomCode);
        }

        private void OnRoomScene(NetworkConnection connection, RoomSceneMessage message)
        {
            SceneRequested?.Invoke(message.Scene);
        }
    }
}
