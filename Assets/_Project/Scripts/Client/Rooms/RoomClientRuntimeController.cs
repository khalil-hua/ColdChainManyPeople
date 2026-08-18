using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ColdChain.Client;
using ColdChain.Networking;
using Mirror;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Zenject;

namespace ColdChain.Rooms
{
    /// <summary>
    /// Room System 1.0 的无美术依赖测试 UI。全部控件运行时创建，后续接入正式 Prefab UI 时
    /// 只需替换本控制器，IRoomClientGateway 和房间协议保持不变。
    /// </summary>
    public sealed class RoomClientRuntimeController : MonoBehaviour
    {
        private const float GamePlayerReadyTimeout = 10f;

        private IRoomClientGateway gateway;
        private IPlayerProfileSource profileSource;
        private Canvas canvas;
        private GameObject offlinePanel;
        private GameObject browserPanel;
        private GameObject roomPanel;
        private GameObject passwordPanel;
        private GameObject gameLoadingPanel;
        private Text gameLoadingText;
        private Text connectionText;
        private Text characterText;
        private Text roomTitleText;
        private Text toastText;
        private Dropdown profileDropdown;
        private RectTransform roomListContent;
        private InputField createNameInput;
        private InputField createPasswordInput;
        private InputField createMaxInput;
        private InputField joinCodeInput;
        private InputField passwordInput;
        private Button primaryRoomButton;
        private Text primaryRoomButtonText;
        private Button secondaryRoomButton;
        private Text secondaryRoomButtonText;
        private readonly Text[] slotTexts = new Text[RoomRules.MaxCapacity];
        private RoomPreviewStage previewStage;
        private CharacterType selectedCharacter = CharacterType.Character1;
        private RoomSnapshot currentRoom;
        private ClientRoomScene activeClientScene = ClientRoomScene.Offline;
        private bool hasRoom;
        private string pendingPasswordRoomCode;
        private int toastVersion;

        [Inject]
        public void Construct(IRoomClientGateway gateway, IPlayerProfileSource profileSource)
        {
            this.gateway = gateway;
            this.profileSource = profileSource;
        }

        public void Initialize()
        {
            PrepareOfflineScene();
            BuildUi();
            previewStage = new RoomPreviewStage(transform);
            previewStage.ShowOffline(selectedCharacter);

            gateway.ConnectionChanged += OnConnectionChanged;
            gateway.RoomListChanged += OnRoomListChanged;
            gateway.RoomChanged += OnRoomChanged;
            gateway.OperationCompleted += OnOperationCompleted;
            gateway.SceneRequested += OnSceneRequested;

            PopulateProfiles();
            OnConnectionChanged(gateway.IsConnected);
        }

        private void OnDestroy()
        {
            if (gateway != null)
            {
                gateway.ConnectionChanged -= OnConnectionChanged;
                gateway.RoomListChanged -= OnRoomListChanged;
                gateway.RoomChanged -= OnRoomChanged;
                gateway.OperationCompleted -= OnOperationCompleted;
                gateway.SceneRequested -= OnSceneRequested;
            }

            previewStage?.Dispose();
        }

        private void BuildUi()
        {
            RuntimeUiFactory.EnsureEventSystem();
            GameObject canvasObject = new GameObject("RoomSystemCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            offlinePanel = RuntimeUiFactory.Panel(canvasObject.transform, "OfflinePanel", new Color(0f, 0f, 0f, 0f));
            connectionText = RuntimeUiFactory.Text(offlinePanel.transform, "连接中...", 24, TextAnchor.UpperRight,
                new Vector2(0.68f, 0.92f), new Vector2(0.98f, 0.98f));

            RuntimeUiFactory.Text(offlinePanel.transform, "离线大厅 / 角色选择", 34, TextAnchor.UpperCenter,
                new Vector2(0.32f, 0.88f), new Vector2(0.68f, 0.97f));
            profileDropdown = RuntimeUiFactory.Dropdown(offlinePanel.transform, new Vector2(0.03f, 0.86f), new Vector2(0.25f, 0.92f));
            profileDropdown.onValueChanged.AddListener(OnProfileSelected);

            RuntimeUiFactory.Button(offlinePanel.transform, "房间", () => browserPanel.SetActive(true),
                new Vector2(0.03f, 0.74f), new Vector2(0.16f, 0.82f));
            RuntimeUiFactory.Button(offlinePanel.transform, "<", () => ChangeCharacter(-1),
                new Vector2(0.34f, 0.18f), new Vector2(0.4f, 0.27f));
            RuntimeUiFactory.Button(offlinePanel.transform, ">", () => ChangeCharacter(1),
                new Vector2(0.6f, 0.18f), new Vector2(0.66f, 0.27f));
            characterText = RuntimeUiFactory.Text(offlinePanel.transform, selectedCharacter.ToString(), 30, TextAnchor.MiddleCenter,
                new Vector2(0.41f, 0.18f), new Vector2(0.59f, 0.27f));

            BuildBrowserPanel(canvasObject.transform);
            BuildRoomPanel(canvasObject.transform);
            BuildPasswordPanel(canvasObject.transform);
            BuildGameLoadingPanel(canvasObject.transform);

            toastText = RuntimeUiFactory.Text(canvasObject.transform, string.Empty, 28, TextAnchor.MiddleCenter,
                new Vector2(0.25f, 0.03f), new Vector2(0.75f, 0.11f));
            toastText.color = new Color(1f, 0.88f, 0.35f);
        }

        private void BuildBrowserPanel(Transform parent)
        {
            browserPanel = RuntimeUiFactory.Panel(parent, "RoomBrowser", new Color(0.05f, 0.07f, 0.1f, 0.96f),
                new Vector2(0.12f, 0.1f), new Vector2(0.88f, 0.9f));
            RuntimeUiFactory.Text(browserPanel.transform, "房间列表", 32, TextAnchor.UpperCenter,
                new Vector2(0.35f, 0.9f), new Vector2(0.65f, 0.98f));
            RuntimeUiFactory.Button(browserPanel.transform, "关闭", () => browserPanel.SetActive(false),
                new Vector2(0.86f, 0.91f), new Vector2(0.97f, 0.98f));
            RuntimeUiFactory.Button(browserPanel.transform, "刷新", gateway.RefreshRooms,
                new Vector2(0.03f, 0.82f), new Vector2(0.16f, 0.89f));

            GameObject scroll = RuntimeUiFactory.ScrollList(browserPanel.transform,
                new Vector2(0.03f, 0.24f), new Vector2(0.58f, 0.8f), out roomListContent);
            scroll.name = "RoomList";

            RuntimeUiFactory.Text(browserPanel.transform, "创建房间", 24, TextAnchor.MiddleLeft,
                new Vector2(0.62f, 0.73f), new Vector2(0.94f, 0.79f));
            createNameInput = RuntimeUiFactory.Input(browserPanel.transform, "房间名称", false,
                new Vector2(0.62f, 0.65f), new Vector2(0.94f, 0.72f));
            createPasswordInput = RuntimeUiFactory.Input(browserPanel.transform, "密码（可留空）", true,
                new Vector2(0.62f, 0.56f), new Vector2(0.94f, 0.63f));
            createMaxInput = RuntimeUiFactory.Input(browserPanel.transform, "最大人数 2-8", false,
                new Vector2(0.62f, 0.47f), new Vector2(0.78f, 0.54f));
            createMaxInput.text = "8";
            createMaxInput.contentType = InputField.ContentType.IntegerNumber;
            RuntimeUiFactory.Button(browserPanel.transform, "创建并进入", CreateRoom,
                new Vector2(0.8f, 0.47f), new Vector2(0.94f, 0.54f));

            RuntimeUiFactory.Text(browserPanel.transform, "按房间码加入", 24, TextAnchor.MiddleLeft,
                new Vector2(0.62f, 0.35f), new Vector2(0.94f, 0.41f));
            joinCodeInput = RuntimeUiFactory.Input(browserPanel.transform, "六位房间码", false,
                new Vector2(0.62f, 0.26f), new Vector2(0.78f, 0.33f));
            RuntimeUiFactory.Button(browserPanel.transform, "加入", JoinByCode,
                new Vector2(0.8f, 0.26f), new Vector2(0.94f, 0.33f));
            browserPanel.SetActive(false);
        }

        private void BuildRoomPanel(Transform parent)
        {
            roomPanel = RuntimeUiFactory.Panel(parent, "RoomPanel", new Color(0f, 0f, 0f, 0f));
            roomTitleText = RuntimeUiFactory.Text(roomPanel.transform, "房间", 32, TextAnchor.UpperCenter,
                new Vector2(0.25f, 0.89f), new Vector2(0.75f, 0.98f));

            for (int index = 0; index < slotTexts.Length; index++)
            {
                int column = index % 4;
                int row = index / 4;
                float xMin = 0.12f + column * 0.2f;
                float yMin = 0.48f + row * 0.2f;
                slotTexts[index] = RuntimeUiFactory.Text(roomPanel.transform, "+", 22, TextAnchor.LowerCenter,
                    new Vector2(xMin, yMin), new Vector2(xMin + 0.16f, yMin + 0.13f));
            }

            RuntimeUiFactory.Button(roomPanel.transform, "<", () => ChangeCharacter(-1),
                new Vector2(0.34f, 0.2f), new Vector2(0.4f, 0.28f));
            RuntimeUiFactory.Button(roomPanel.transform, ">", () => ChangeCharacter(1),
                new Vector2(0.6f, 0.2f), new Vector2(0.66f, 0.28f));
            RuntimeUiFactory.Text(roomPanel.transform, "切换角色", 22, TextAnchor.MiddleCenter,
                new Vector2(0.42f, 0.2f), new Vector2(0.58f, 0.28f));

            primaryRoomButton = RuntimeUiFactory.Button(roomPanel.transform, "准备", OnPrimaryRoomAction,
                new Vector2(0.03f, 0.04f), new Vector2(0.18f, 0.12f));
            primaryRoomButtonText = primaryRoomButton.GetComponentInChildren<Text>();
            secondaryRoomButton = RuntimeUiFactory.Button(roomPanel.transform, "退出房间", OnSecondaryRoomAction,
                new Vector2(0.82f, 0.04f), new Vector2(0.97f, 0.12f));
            secondaryRoomButtonText = secondaryRoomButton.GetComponentInChildren<Text>();
            roomPanel.SetActive(false);
        }

        private void BuildPasswordPanel(Transform parent)
        {
            passwordPanel = RuntimeUiFactory.Panel(parent, "PasswordPanel", new Color(0.05f, 0.07f, 0.1f, 0.98f),
                new Vector2(0.34f, 0.38f), new Vector2(0.66f, 0.62f));
            RuntimeUiFactory.Text(passwordPanel.transform, "请输入房间密码", 26, TextAnchor.UpperCenter,
                new Vector2(0.08f, 0.68f), new Vector2(0.92f, 0.92f));
            passwordInput = RuntimeUiFactory.Input(passwordPanel.transform, "密码", true,
                new Vector2(0.1f, 0.4f), new Vector2(0.9f, 0.62f));
            RuntimeUiFactory.Button(passwordPanel.transform, "取消", () => passwordPanel.SetActive(false),
                new Vector2(0.1f, 0.1f), new Vector2(0.42f, 0.3f));
            RuntimeUiFactory.Button(passwordPanel.transform, "确认", ConfirmPassword,
                new Vector2(0.58f, 0.1f), new Vector2(0.9f, 0.3f));
            passwordPanel.SetActive(false);
        }

        private void BuildGameLoadingPanel(Transform parent)
        {
            gameLoadingPanel = RuntimeUiFactory.Panel(parent, "GameLoadingPanel", new Color(0.02f, 0.03f, 0.05f, 0.98f));
            gameLoadingText = RuntimeUiFactory.Text(gameLoadingPanel.transform, "正在进入游戏...", 32, TextAnchor.MiddleCenter,
                new Vector2(0.2f, 0.4f), new Vector2(0.8f, 0.6f));
            gameLoadingPanel.SetActive(false);
        }

        private void PopulateProfiles()
        {
            List<string> labels = profileSource.Profiles
                .Select(profile => $"{profile.PlayerName} ({profile.PlayerId})")
                .ToList();
            profileDropdown.ClearOptions();
            profileDropdown.AddOptions(labels);
            if (profileSource.Profiles.Count > 0)
            {
                profileDropdown.value = 0;
                gateway.SelectProfile(profileSource.Profiles[0]);
            }
        }

        private void OnProfileSelected(int index)
        {
            if (index >= 0 && index < profileSource.Profiles.Count)
            {
                gateway.SelectProfile(profileSource.Profiles[index]);
            }
        }

        private void ChangeCharacter(int direction)
        {
            int value = (int)selectedCharacter - 1;
            value = (value + direction + 4) % 4;
            selectedCharacter = (CharacterType)(value + 1);
            characterText.text = selectedCharacter.ToString();
            if (hasRoom)
            {
                gateway.ChangeCharacter(selectedCharacter);
            }
            else
            {
                previewStage.ShowOffline(selectedCharacter);
            }
        }

        private void CreateRoom()
        {
            if (!int.TryParse(createMaxInput.text, out int maximum))
            {
                ShowToast("最大人数必须是 2-8 的整数。");
                return;
            }

            gateway.CreateRoom(createNameInput.text, createPasswordInput.text, maximum, selectedCharacter);
        }

        private void JoinByCode()
        {
            gateway.JoinRoom(joinCodeInput.text, string.Empty, selectedCharacter);
        }

        private void JoinRoom(RoomSummary room)
        {
            if (room.State != RoomState.Waiting)
            {
                ShowToast("游戏中的房间不能加入。");
                return;
            }

            if (room.HasPassword)
            {
                pendingPasswordRoomCode = room.RoomCode;
                passwordInput.text = string.Empty;
                passwordPanel.SetActive(true);
            }
            else
            {
                gateway.JoinRoom(room.RoomCode, string.Empty, selectedCharacter);
            }
        }

        private void ConfirmPassword()
        {
            gateway.JoinRoom(pendingPasswordRoomCode, passwordInput.text, selectedCharacter);
        }

        private void OnPrimaryRoomAction()
        {
            RoomMemberSnapshot local = GetLocalMember();
            if (local.IsOwner)
            {
                gateway.StartGame();
            }
            else
            {
                gateway.SetReady(!local.IsReady);
            }
        }

        private void OnSecondaryRoomAction()
        {
            if (GetLocalMember().IsOwner)
            {
                gateway.CloseRoom();
            }
            else
            {
                gateway.LeaveRoom();
            }
        }

        private void OnConnectionChanged(bool connected)
        {
            connectionText.text = connected ? "Mirror：已连接" : "Mirror：未连接";
            connectionText.color = connected ? new Color(0.35f, 1f, 0.45f) : new Color(1f, 0.35f, 0.35f);
        }

        private void OnRoomListChanged(RoomSummary[] rooms)
        {
            for (int index = roomListContent.childCount - 1; index >= 0; index--)
            {
                Destroy(roomListContent.GetChild(index).gameObject);
            }

            if (rooms == null || rooms.Length == 0)
            {
                RuntimeUiFactory.Text(roomListContent, "暂无房间", 22, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(0f, 55f));
                return;
            }

            for (int index = 0; index < rooms.Length; index++)
            {
                RoomSummary room = rooms[index];
                string state = room.State == RoomState.Waiting ? "等待中" : "游戏中";
                string locked = room.HasPassword ? "🔒" : string.Empty;
                Button row = RuntimeUiFactory.LayoutButton(roomListContent,
                    $"{locked}{room.RoomName}  [{room.RoomCode}]  {room.JoinedPlayers}/{room.MaxPlayers}  {state}",
                    () => JoinRoom(room));
                row.interactable = room.State == RoomState.Waiting && room.JoinedPlayers < room.MaxPlayers;
            }
        }

        private void OnRoomChanged(RoomSnapshot snapshot)
        {
            currentRoom = snapshot;
            hasRoom = true;
            RoomMemberSnapshot local = GetLocalMember();
            if (RoomRules.IsValidCharacter(local.Character))
            {
                selectedCharacter = local.Character;
                characterText.text = selectedCharacter.ToString();
            }

            // 所有客户端进入 Game 后，服务端会再发布一次 Playing 快照。
            // 游戏中只缓存这份数据，绝不能重新启用房间预览相机，否则它会覆盖玩家相机，
            // 造成 Game 已加载但画面看起来仍停留在房间场景。
            if (activeClientScene == ClientRoomScene.Game)
            {
                previewStage.Hide();
                Debug.Log("[Rooms] Room snapshot updated during Game; room preview remains hidden.");
                return;
            }

            roomTitleText.text = $"{snapshot.Summary.RoomName}  房间码：{snapshot.Summary.RoomCode}  房主：{snapshot.Summary.OwnerName}";
            for (int slot = 0; slot < slotTexts.Length; slot++)
            {
                RoomMemberSnapshot? member = FindMemberAtSlot((byte)slot);
                slotTexts[slot].text = member.HasValue
                    ? $"{member.Value.PlayerName}\n{member.Value.Character}\n{(member.Value.IsOwner ? "房主" : member.Value.IsReady ? "已准备" : "未准备")}"
                    : "+\n邀请（未开放）";
            }

            bool owner = local.IsOwner;
            primaryRoomButtonText.text = owner ? "开始游戏" : local.IsReady ? "取消准备" : "准备";
            secondaryRoomButtonText.text = owner ? "关闭房间" : "退出房间";
            profileDropdown.interactable = false;
            previewStage.ShowRoom(snapshot);
        }

        private void OnOperationCompleted(RoomCommandType command, RoomErrorCode error, string message, string roomCode)
        {
            ShowToast(message);
            if (error == RoomErrorCode.PasswordRequired || error == RoomErrorCode.WrongPassword)
            {
                pendingPasswordRoomCode = roomCode;
                passwordInput.text = string.Empty;
                passwordPanel.SetActive(true);
            }
            else if (error == RoomErrorCode.None && command == RoomCommandType.Join)
            {
                passwordPanel.SetActive(false);
            }
        }

        private void OnSceneRequested(ClientRoomScene scene)
        {
            StartCoroutine(TransitionScene(scene));
        }

        private IEnumerator TransitionScene(ClientRoomScene target)
        {
            // 在第一次异步 yield 之前更新逻辑场景，避免加载期间收到的快照把旧界面重新打开。
            activeClientScene = target;

            if (target == ClientRoomScene.Offline)
            {
                yield return UnloadIfLoaded("Lobby");
                yield return UnloadIfLoaded("Game");
                gameLoadingPanel.SetActive(false);
                hasRoom = false;
                currentRoom = default(RoomSnapshot);
                offlinePanel.SetActive(true);
                browserPanel.SetActive(false);
                roomPanel.SetActive(false);
                profileDropdown.interactable = true;
                canvas.enabled = true;
                previewStage.ShowOffline(selectedCharacter);
                gateway.RefreshRooms();
                gateway.NotifySceneReady(target);
                yield break;
            }

            if (target == ClientRoomScene.Room)
            {
                yield return UnloadIfLoaded("Game");
                yield return LoadIfMissing("Lobby");
                DisableSceneCameras("Lobby");
                gameLoadingPanel.SetActive(false);
                offlinePanel.SetActive(false);
                browserPanel.SetActive(false);
                roomPanel.SetActive(true);
                canvas.enabled = true;
                if (hasRoom)
                {
                    previewStage.ShowRoom(currentRoom);
                }
                gateway.NotifySceneReady(target);
                yield break;
            }

            yield return UnloadIfLoaded("Lobby");
            yield return LoadIfMissing("Game");
            Scene gameScene = SceneManager.GetSceneByName("Game");
            if (!gameScene.IsValid() || !gameScene.isLoaded)
            {
                ShowGameLoadFailure("Game 场景加载失败，请确认它已加入 Build Settings。");
                yield break;
            }

            DisableSceneCameras("Game");
            if (!gameScene.GetRootGameObjects().Any(root => root.name == "RoomGameWorld_Runtime"))
            {
                RoomGameWorldBuilder.BuildClientWorld(gameScene);
            }

            offlinePanel.SetActive(false);
            roomPanel.SetActive(false);
            browserPanel.SetActive(false);
            passwordPanel.SetActive(false);
            canvas.enabled = true;
            gameLoadingText.text = "正在进入游戏...\n等待服务端创建本地玩家";
            gameLoadingPanel.SetActive(true);
            previewStage.Hide();

            Debug.Log("[Rooms] Client Game scene loaded. Notifying server and waiting for local player camera.");
            gateway.NotifySceneReady(target);

            float deadline = Time.realtimeSinceStartup + GamePlayerReadyTimeout;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (!gateway.IsConnected)
                {
                    ShowGameLoadFailure("连接已断开，无法进入游戏。");
                    yield break;
                }

                NetworkIdentity localPlayer = ClientScene.localPlayer;
                if (localPlayer != null)
                {
                    PlayerCameraController cameraController = localPlayer.GetComponent<PlayerCameraController>();
                    Camera activeCamera = cameraController != null ? cameraController.ActiveCamera : null;
                    if (activeCamera != null && activeCamera.enabled)
                    {
                        Debug.Log(
                            $"[Rooms] Local game player and camera ready. " +
                            $"NetId={localPlayer.netId}, Name={localPlayer.name}.");
                        previewStage.Hide();
                        gameLoadingPanel.SetActive(false);
                        canvas.enabled = false;
                        yield break;
                    }
                }

                yield return null;
            }

            ShowGameLoadFailure("进入游戏超时：本地玩家或相机未就绪，请检查客户端与服务端日志。");
        }

        private void ShowGameLoadFailure(string message)
        {
            Debug.LogError($"[Rooms] {message}");
            canvas.enabled = true;
            gameLoadingPanel.SetActive(true);
            gameLoadingText.text = message;
        }

        private static IEnumerator LoadIfMissing(string sceneName)
        {
            Scene scene = SceneManager.GetSceneByName(sceneName);
            if (scene.IsValid() && scene.isLoaded)
            {
                yield break;
            }

            AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            if (operation != null)
            {
                yield return operation;
            }
        }

        private static IEnumerator UnloadIfLoaded(string sceneName)
        {
            Scene scene = SceneManager.GetSceneByName(sceneName);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                yield break;
            }

            AsyncOperation operation = SceneManager.UnloadSceneAsync(scene);
            if (operation != null)
            {
                yield return operation;
            }
        }

        private static void DisableSceneCameras(string sceneName)
        {
            Scene scene = SceneManager.GetSceneByName(sceneName);
            if (!scene.IsValid())
            {
                return;
            }

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Camera camera in root.GetComponentsInChildren<Camera>(true))
                {
                    camera.enabled = false;
                    camera.gameObject.tag = "Untagged";
                }
                foreach (AudioListener listener in root.GetComponentsInChildren<AudioListener>(true))
                {
                    listener.enabled = false;
                }
                foreach (Light light in root.GetComponentsInChildren<Light>(true))
                {
                    light.enabled = false;
                }
            }
        }

        private void ShowToast(string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                return;
            }

            toastVersion++;
            toastText.text = message;
            StartCoroutine(ClearToastLater(toastVersion));
        }

        private IEnumerator ClearToastLater(int version)
        {
            yield return new WaitForSecondsRealtime(3f);
            if (toastVersion == version)
            {
                toastText.text = string.Empty;
            }
        }

        private RoomMemberSnapshot GetLocalMember()
        {
            if (currentRoom.Members != null)
            {
                for (int index = 0; index < currentRoom.Members.Length; index++)
                {
                    if (string.Equals(currentRoom.Members[index].PlayerId, gateway.CurrentProfile.PlayerId, StringComparison.Ordinal))
                    {
                        return currentRoom.Members[index];
                    }
                }
            }

            return default(RoomMemberSnapshot);
        }

        private RoomMemberSnapshot? FindMemberAtSlot(byte slot)
        {
            if (currentRoom.Members != null)
            {
                for (int index = 0; index < currentRoom.Members.Length; index++)
                {
                    if (currentRoom.Members[index].SlotIndex == slot)
                    {
                        return currentRoom.Members[index];
                    }
                }
            }

            return null;
        }

        private static void PrepareOfflineScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name.IndexOf("DemoTestWorld", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    root.SetActive(false);
                }

                foreach (Light light in root.GetComponentsInChildren<Light>(true))
                {
                    light.enabled = false;
                }
            }
        }
    }
}
