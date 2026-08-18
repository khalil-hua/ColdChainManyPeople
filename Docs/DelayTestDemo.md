# Delay Test Demo 当前状态

> 房间系统 1.0 已在此基础上加入，详见 `Docs/RoomSystem1.md`。房间模式下不再由全局
> `NetworkPickupSpawner` 在服务启动时生成物品，而是在每个房间自己的 `Game` 物理场景中生成。

## 1. 当前目标

项目继续使用 Unity 2020.1.0f1、Mirror 和 Zenject 构建 Windows Dedicated Server 多人漫游 Demo。

原有“客户端直接修改 Transform + 客户端权威 NetworkTransform”的延迟测试实现已经移除。当前版本改为：

- Dedicated Server 仍以纯 `ServerOnly` 模式运行，不创建 Host 本地客户端。
- 服务端权威处理玩家移动，客户端只发送移动输入、yaw、pitch 和输入序号。
- 本地玩家进行即时预测和权威位置纠偏。
- 远端玩家使用带时间戳的快照缓冲插值位置与水平旋转。
- 每名本地玩家使用自己预制体内的第一/第三人称相机。
- PC、WebGL、Android 和 iOS 共用统一输入结构。
- 服务端同时监听 Telepathy TCP 和 WebSocket，WebGL 不再依赖不可用的原生 TCP Socket。
- 提供经过服务端距离、方向和遮挡校验的最小网络物品拾取流程。

## 2. 技术与运行参数

| 类型 | 当前使用 |
| --- | --- |
| 游戏引擎 | Unity 2020.1.0f1 |
| 开发语言 | C# 7.3 / .NET 4.x |
| 网络框架 | Mirror 旧版本 |
| 桌面/移动传输 | TelepathyTransport，TCP `7777` |
| WebGL 传输 | WebsocketTransport，WebSocket `7778` |
| 组合传输 | Mirror `MultiplexTransport` |
| 依赖注入 | Zenject / Extenject |
| 服务端平台 | Windows x86_64 Server Build，Mono |
| 输入 | Unity Legacy Input + 运行时 UGUI 移动控件 |
| 服务端 Tick Rate | `60Hz` |
| 输入上传频率 | `20Hz` |
| 权威快照频率 | `20Hz` |
| 远端插值延迟 | `0.1` 秒 |
| 玩家速度 | `4m/s` |

Telepathy 保持 No Delay 开启，Server/Client Max Receives Per Tick 分别为 `10000` 和 `1000`。

## 3. 玩家预制体与控制

`NetworkPlayer.prefab` 当前主要结构：

```text
NetworkPlayer
├─ CharacterController
├─ NetworkIdentity / NetworkPlayer
├─ PlayerMotor
├─ CrossPlatformPlayerInput
├─ PlayerCameraController
├─ NetworkPlayerMotor
├─ PlayerInteractionNetwork
├─ VisualRoot
└─ ViewPivot
   └─ PlayerCamera + AudioListener
```

相机和 AudioListener 默认禁用，只有 `OnStartLocalPlayer` 对应的实例会启用。第一人称时只在本机隐藏自己的 `VisualRoot`；远端玩家仍能看到该胶囊体。

### 3.1 PC 与 WebGL

- WASD/方向键：移动。
- 按住鼠标右键：锁定鼠标并旋转视角。
- `E`：交互/拾取。
- `V`：切换第一、第三人称。
- 失去焦点、松开右键或 WebGL 中按 Esc 后释放鼠标锁定；再次右键可重新获取。

### 3.2 Android 与 iOS

- 左下角固定圆形摇杆：移动。
- 非摇杆和按钮区域拖动：旋转视角。
- 右下角“交互”：拾取物品。
- 右下角“切换”：切换第一、第三人称。
- 触摸按 fingerId 分流，允许一只手移动、另一只手旋转。
- UI 使用 Canvas Scaler 和 `Screen.safeArea` 适配不同屏幕。

移动端控件由本地玩家在运行时创建，桌面、WebGL、远端玩家和 Dedicated Server 不创建移动 UI。

## 4. 权威移动与同步

移动链路：

```text
本地输入
  → 本地 CharacterController 立即预测
  → 20Hz Command 上传 Move/Yaw/Pitch/Sequence
  → 服务端校验并使用 CharacterController 执行移动
  → 20Hz ClientRpc 广播 Position/Yaw/Sequence/ServerTime
  → 本地所有者纠偏，远端玩家快照插值
```

服务端校验：

- 拒绝 NaN、Infinity 和过期/重复输入序号。
- 将移动向量长度限制到 `1`。
- yaw 归一化到 `0～360`，pitch 限制到 `-80～80`。
- `0.25` 秒未收到输入时停止水平移动。

本地纠偏：

- 误差小于 `0.05m` 时忽略。
- `0.05m～2m` 时在约 `0.1s` 内平滑修正。
- 误差达到 `2m` 时立即设置到权威位置。

玩家根节点只同步水平 yaw。pitch 用于本地相机和服务端交互射线，不会使远端胶囊体上下倾倒。

## 5. 测试世界与拾取

`DemoTestWorld.prefab` 同时放入 Dedicated Server 和客户端测试场景，提供一致的地面与相机碰撞墙。

服务端启动后由 `NetworkPickupSpawner` 生成三个已注册的 `NetworkPickup.prefab`。客户端按交互键时只提交目标 `netId`，服务端会重新验证：

- 目标仍存在且是可拾取网络物品。
- 物品到玩家权威眼睛位置不超过约 `3m`。
- 玩家最近一次合法 yaw/pitch 对应的射线首先命中该物品，没有被墙体或其他对象遮挡。

验证成功后服务端通过 `NetworkServer.Destroy` 销毁物品。并发拾取只会有一个请求成功。本阶段不包含背包 UI、持久化或数据库写入。

## 6. 网络与服务端启动

`NetworkRoot.prefab` 当前包含：

- `TelepathyTransport`：TCP `7777`。
- `WebsocketTransport`：WebSocket `7778`。
- `MultiplexTransport`：服务端同时监听两个传输；客户端按平台选择首个可用传输。
- `ProjectNetworkManager`：保持默认玩家创建和服务端事件转发。
- `NetworkPickupSpawner`：仅在服务端生成测试物品。

服务端仍由 Zenject 创建 `ServerBootstrap`，唯一启动调用为：

```text
ServerBootstrap.Initialize()
  → 校验 NetworkManager 与三个 Transport
  → 解析配置
  → 配置 TCP/WebSocket 端口、最大连接数和 Tick Rate
  → Transport.activeTransport = MultiplexTransport
  → ProjectNetworkManager.StartServer()
```

支持命令行覆盖：

- `-port`：TCP 端口，默认 `7777`。
- `-websocketPort`：WebSocket 端口，默认 `7778`。
- `-maxConnections`：最大连接数，默认 `100`。

运行示例：

```powershell
.\ColdChainServer.exe -batchmode -nographics -port 7777 -websocketPort 7778 -maxConnections 100 -logFile server.log
```

本地 HTTP WebGL 可以使用 `ws://`。正式 HTTPS 页面必须由部署环境通过反向代理或证书提供 `wss://`；TLS 终止不在当前 Demo 代码范围内。

## 7. 已移除的旧实现

- 已删除 `Scripts/Client/Input/Keyboard/NetworkPlayerMovement.cs` 及对应 `.meta`。
- 已从玩家预制体移除旧版客户端权威 `NetworkTransform`。
- 已移除 `NetworkClientTest.unity` 中固定的 Main Camera 和 AudioListener。
- `ClientNetworkConnector`、`ServerInstaller` 和 `ServerBootstrap` 不再把 Telepathy 当作唯一活动 Transport。
- 未修改或删除 `Assets/ThirdParty` 中的 Mirror、Zenject 源码。

## 8. 后续验证

需要在 Unity 内完成以下人工联调：

1. Dedicated Server + 2、3、5 个客户端的移动与旋转同步。
2. Windows TCP 客户端和 WebGL WebSocket 客户端同时连接同一服务端。
3. Android/iOS 双指移动、转向和 Safe Area 显示。
4. 第一/第三人称切换与第三人称墙体碰撞。
5. 多人同时拾取、超距离拾取和遮挡拾取。
6. 记录各客户端 FPS、`NetworkTime.rtt`、`NetworkTime.rttSd` 和远端移动观感。

Unity Server Build 仍不是单文件程序。部署时必须保留 EXE、`ColdChainServer_Data`、`UnityPlayer.dll` 及构建产生的其他依赖文件。
