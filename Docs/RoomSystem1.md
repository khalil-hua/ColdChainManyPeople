# 房间系统 1.0

> 状态：单机内存版已落地并完成基础联调，最后更新于 2026-08-18。下一阶段是在保持 DTO、UI 服务接口和房间规则不变的前提下接入 backend。

## 1. 当前结论

- 不使用 `NetworkRoomManager`。项目保留 `ProjectNetworkManager : NetworkManager`，由自己的服务端权威房间状态机管理多个房间。
- 一个 Mirror Dedicated Server 进程可以同时维护多个等待中或游戏中的房间，不需要为每个房间启动一个 exe。
- `NetworkClientTest` 是产品意义上的离线大厅，但客户端进入该场景后立即连接 Mirror，并在离线大厅、房间、游戏之间保持同一条连接。
- `Lobby` 和 `Game` 由客户端 Additive 加载；客户端始终保留 `NetworkClientTest` 基础场景。
- 每个开始游戏的房间在服务端单独加载一份 `Game` Additive Scene，并使用独立的 `LocalPhysicsMode.Physics3D`。
- 玩家和拾取物通过 `RoomVisibility` 按服务端 `RuntimeRoomId` 隔离。
- 1.0 房间状态只保存在 Mirror 服务进程内存中，服务端重启后全部清空。
- 所有项目代码位于 `Assets/_Project`，没有修改 `Assets/ThirdParty`。

## 2. 已实现功能

### 离线大厅

- 客户端启动后自动连接 Mirror。
- 从本地 JSON 读取固定测试玩家，并通过下拉框选择玩家身份。
- 同一玩家 ID 重复在线时，后登录的连接会被服务端拒绝。
- 使用胶囊体预览 `Character1`～`Character4`，左右箭头可以切换角色。
- 房间面板支持刷新、创建房间、按六位房间码加入以及点击房间列表加入。
- 创建房间时填写房间名称、可选密码和最大人数，容量范围为 2～8。
- 房间列表显示名称、房间码、人数、等待/游戏状态以及是否有密码。

### 房间大厅

- 创建或加入成功后，客户端 Additive 加载 `Lobby`。
- 房间使用 2 行 × 4 列共 8 个槽位，按加入顺序从左到右、从下到上分配。
- 每个成员显示玩家名称、角色类别、房主/准备状态；空槽显示邀请功能未开放。
- 普通成员可以准备、取消准备、退出房间和切换角色。
- 普通成员切换角色后由服务端自动取消准备。
- 房主显示开始游戏和关闭房间，房主无需准备。
- 房主独自时可以开始；存在其他成员时，所有非房主成员必须准备。
- 未全部准备时，服务端返回未准备玩家名称供客户端提示。
- 房主退出、断线或关闭房间时，房间销毁，其他成员返回离线大厅。

### 游戏

- 房主开始后，服务端为该房间加载独立 `Game` 和 PhysicsScene。
- 客户端加载 `Game` 后发送就绪消息，服务端再创建该连接的网络玩家。
- 客户端等待 `ClientScene.localPlayer` 和本地玩家相机真正启用后，才关闭“正在进入游戏”遮罩。
- 游戏中服务端再次推送 `Playing` 房间快照时，客户端只缓存数据，不会重新打开房间预览相机。
- `NetworkPlayer` 同步玩家 ID、玩家名称和角色类别；远端玩家显示对应胶囊体外观和头顶标签。
- 游戏场景保留上一版的服务端权威移动、第一/第三人称相机及拾取测试。
- 房间实例内生成静态测试世界和三个网络拾取物，不再由全局 Spawner 在服务启动时生成。

游戏操作：

- `WASD` / 方向键：移动。
- 按住鼠标右键：旋转视角。
- `E`：交互/拾取。
- `V`：切换第一/第三人称。

## 3. 服务端房间规则

- 房间保存在 `Dictionary<string, RoomRuntime>` 中，没有静态全局业务状态。
- 初始房间列表为空，房间必须由已登记且已连接的玩家创建。
- 房间码由服务端生成六位数字，并在当前活动房间中保证唯一。
- 只有 `Waiting` 状态允许加入；`LoadingGame` 和 `Playing` 均不可加入。
- 房间原始密码不会出现在房间列表或快照中，只同步 `HasPassword`。
- 1.0 使用随机盐和 PBKDF2 哈希保存在服务端内存中。
- 所有请求均重新验证玩家会话、房间状态、容量、密码、权限、角色范围和准备条件。
- 加载游戏时，`NetworkServer.AddPlayerForConnection` 完成后才刷新房间观察者，避免旧版 Mirror 在首次 Spawn 过程中重入发送观察者消息。
- 1.0 暂不支持游戏结束后返回大厅。

## 4. 公共数据与预留接口

主要数据位于：

```text
Assets/_Project/Scripts/Data/Rooms/RoomContracts.cs
```

包含：

- `CharacterType`
- `PlayerProfile`
- `RoomSummary`
- `RoomMemberSnapshot`
- `RoomSnapshot`
- `RoomState`
- `RoomErrorCode`
- `RoomRules`

当前固定限制：

- 最大人数：8
- 最小人数：2
- 房间码：6 位
- 房间名称：最多 24 字符
- 房间密码：最多 32 字符
- 玩家名称：最多 24 字符

预留接口位于：

```text
Assets/_Project/Scripts/Services/Rooms/RoomServiceInterfaces.cs
```

- `IPlayerProfileSource`：读取测试玩家；2.0 替换为 backend 玩家资料来源。
- `IRoomClientGateway`：UI 使用的房间操作和状态事件接口；1.0 为 Mirror 实现。
- `IRoomLifecycleGateway`：Mirror 服务向 backend 上报房间状态并接收生命周期指令的边界；1.0 为内存实现。
- `IRoomConnectionLookup`：游戏逻辑查询连接所在的内部房间 ID。

## 5. 网络协议

协议定义位于：

```text
Assets/_Project/Scripts/Network/Rooms/RoomNetworkMessages.cs
```

当前支持：

- 玩家登记 `ClientHello`
- 刷新房间列表
- 创建、加入、退出和关闭房间
- 准备、取消准备和切换角色
- 开始游戏
- 房间列表和房间完整快照
- 操作结果和错误码
- 客户端场景迁移通知
- 客户端场景加载完成确认

`MirrorRoomClientGateway` 负责协议和客户端服务接口之间的转换，UI 不直接发送 Mirror 消息。

## 6. 主要文件

```text
Assets/_Project/Resources/MockBackendData.json

Assets/_Project/Scripts/Bootstrap/ApplicationEntryPoint.cs
Assets/_Project/Scripts/Data/Rooms/RoomContracts.cs
Assets/_Project/Scripts/Services/Players/JsonMockPlayerProfileSource.cs
Assets/_Project/Scripts/Services/Rooms/RoomServiceInterfaces.cs
Assets/_Project/Scripts/Services/Rooms/InMemoryRoomLifecycleGateway.cs
Assets/_Project/Scripts/Services/Rooms/RoomPassword.cs

Assets/_Project/Scripts/Network/Rooms/RoomNetworkMessages.cs
Assets/_Project/Scripts/Network/Rooms/MirrorRoomClientGateway.cs
Assets/_Project/Scripts/Network/Rooms/RoomVisibility.cs
Assets/_Project/Scripts/Server/Rooms/ServerRoomService.cs

Assets/_Project/Scripts/Client/Rooms/RoomClientComposition.cs
Assets/_Project/Scripts/Client/Rooms/RoomClientRuntimeController.cs
Assets/_Project/Scripts/Client/Rooms/RoomPreviewStage.cs
Assets/_Project/Scripts/Client/Rooms/RuntimeUiFactory.cs

Assets/_Project/Scripts/Gameplay/Rooms/RoomGameWorldBuilder.cs
Assets/_Project/Scripts/Gameplay/Rooms/RoomPhysicsSimulator.cs
Assets/_Project/Scripts/Network/Player/NetworkCharacterVisual.cs
```

Zenject 注册：

- 客户端：`Assets/_Project/Scripts/Installers/ClientRoomInstaller.cs`
- 服务端：`Assets/_Project/Scripts/Installers/ServerInstaller/ServerInstaller.cs`

## 7. 场景和构建顺序

Build Settings 必须保持以下顺序：

1. `Bootstrap`
2. `DedicatedServer`
3. `NetworkClientTest`
4. `Lobby`
5. `Game`

`Bootstrap` 在 Server Build 中进入 `DedicatedServer`，普通客户端进入 `NetworkClientTest`。

当前本机测试配置：

```text
Server Address: 127.0.0.1
TCP Port: 7777
WebSocket Port: 7778
Auto Connect: true
```

局域网测试时，将 `NetworkClientTest/ClientConnector` 的 `Server Address` 改为运行服务端机器的局域网 IP，并重新构建客户端。

## 8. 启动与联调

最快的本机测试方式：

1. 构建普通 Windows 客户端，不勾选 `Server Build`。
2. 在 Editor 中打开 `DedicatedServer`，进入 Play Mode。
3. 启动多个客户端 exe，并分别选择不同模拟玩家。
4. 创建房间、加入、准备并由房主开始。

正式服务端构建时勾选 `Server Build`，可使用：

```powershell
.\ColdChainServer.exe -batchmode -nographics -logFile server.log -port 7777 -websocketPort 7778 -maxConnections 100
```

多客户端排错时应给每个进程指定不同日志文件，避免多个 Unity Player 同时覆盖默认 `Player.log`：

```powershell
.\ColdChainManyPeople.exe -logFile client1.log
.\ColdChainManyPeople.exe -logFile client2.log
```

进入游戏的正常关键日志：

```text
[Rooms] Client Game scene loaded. Notifying server and waiting for local player camera.
[Rooms] Game player ready. Room=..., Connection=..., NetId=...
[NetworkPlayer] Client spawned player. ... IsLocal=True, HasAuthority=True.
[NetworkPlayer] Local player ready. ...
[Rooms] Local game player and camera ready. ...
[Rooms] Room snapshot updated during Game; room preview remains hidden.
```

## 9. 本轮已修复问题

### Unity 忽略模拟玩家脚本

`JsonMockPlayerProfileSource.cs.meta` 曾使用无效长度的 GUID，导致 Unity 忽略脚本并报 `CS0246`。现已改为合法 32 位 GUID，并检查过新增 `.meta` 没有无效或重复 GUID。

### 点击开始后停留在房间画面

服务端和本地玩家相机实际已经就绪，但房间进入 `Playing` 后推送的新快照再次调用了 `RoomPreviewStage.ShowRoom()`，预览相机覆盖玩家相机。现通过 `activeClientScene` 判断，游戏中快照只更新数据，并强制保持预览相机关闭。

同时增加了以下保护：

- 本地玩家和相机就绪前显示加载遮罩。
- 10 秒未就绪时显示明确错误，不再无反馈定格。
- 修正 `RoomClientRuntime` 非根对象调用 `DontDestroyOnLoad` 的警告。
- 调整房间观察者刷新到 `AddPlayerForConnection` 成功之后。

### 下拉框和房间列表文字不可见

运行时 UI 曾对 `Color.clear` 的 `Image` 添加 `Mask`，部分平台不会写入有效模板缓冲，导致子节点文字被完全裁掉。现在下拉框和房间滚动列表使用有效的不透明 Mask Graphic，并通过 `showMaskGraphic = false` 隐藏遮罩自身。

当前 UI 仍使用 Unity 内置 `Arial.ttf`。Windows 测试中文可显示；制作正式 UI 时应导入项目自己的中文字体或 TMP Font Asset，不依赖系统字体回退。

## 10. 本轮验证状态

已由本机 Dedicated Server 和多个 Windows 客户端完成：

- Mirror 自动连接和不同模拟玩家登记。
- 创建房间、加入房间、准备和房主开始。
- 服务端成功创建独立 `Game` 场景实例和网络玩家。
- 客户端正确获得本地玩家权限并启用玩家相机。
- 房间预览相机不会在游戏中重新覆盖玩家相机。
- 玩家下拉框和房间列表文字正常显示。
- 当前 C# 工程编译结果为 0 警告、0 错误。

后续仍建议专项验证：

- 三个房间同时等待，房间码唯一且列表实时同步。
- 无密码、空密码、错误密码、正确密码、无效房间码和房间满员。
- 两个房间同时进入游戏后的玩家、物品、碰撞、射线和 RPC 隔离。
- 房主退出/断线销毁房间和卸载对应 Game 实例。
- Windows TCP 与 WebGL WebSocket 同时连接。
- 2、3、5 个客户端的完整回归测试。

## 11. Backend 2.0 接入边界

- backend 与客户端、backend 与 Mirror 服务建议使用长期 `wss://` 控制连接。
- 客户端 UI 继续只依赖 `IRoomClientGateway` 和 `IPlayerProfileSource`。
- backend 接管房间生命周期后，用新的实现替换 `InMemoryRoomLifecycleGateway`。
- 真实密码只提交给 backend；backend 校验后签发短期 Mirror 加入凭证。
- Mirror 服务验证 backend 下发的房间、合法成员和加入凭证，不持久化原始密码。
- DTO、房间状态机和 UI 操作接口尽量保持不变，避免重写房间 UI。

## 12. 下一步建议

优先顺序：

1. 为房间规则和序列化协议增加 EditMode 测试。
2. 完成多房间同时游戏的隔离回归，重点检查物理查询和拾取。
3. 增加游戏结束并返回离线大厅/房间的生命周期。
4. 将运行时测试 UI 替换为正式 Prefab UI，并导入中文字体资源。
5. 定义 backend WSS 消息协议、鉴权和短期加入凭证。
6. 实现 backend 版 `IPlayerProfileSource`、`IRoomClientGateway` 和 `IRoomLifecycleGateway`。

## 13. 1.0 已知边界

- 暂无邀请、踢人、房主转让、断线重连和对局结束。
- 暂未连接真实 backend 或数据库。
- 游戏中的房间显示在列表中但不能加入。
- 密码通过当前 Mirror 测试连接提交，不适用于公网安全环境。
- 测试 UI、底座、角色和游戏世界均为运行时生成的临时表现。
- 暂无正式中文字体资源。
