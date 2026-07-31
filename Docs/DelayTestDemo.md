# Delay Test Demo 项目状态总结

## 1. 项目目标

本阶段目标是在 Unity 项目中基于 Mirror 和 Zenject 搭建一个可独立运行的 Windows Dedicated Server，用最小的多人移动 Demo 验证以下能力：

- 服务端以纯 `ServerOnly` 模式运行，不使用 Mirror Host 模式。
- 多个客户端可以通过 TCP 连接同一个独立服务端。
- 服务端为每个连接创建独立的网络玩家。
- 玩家连接 ID、生成与销毁状态能够正确同步。
- 每个客户端只能控制自己的胶囊体，并能看到其他客户端的位置变化。
- 为后续登录、Lobby、房间、正式移动同步和服务端权威玩法建立基础架构。

当前 Dedicated Server 的启动、监听、客户端连接、玩家生成和断开流程已经验证成功。移动测试中，两个客户端表现流畅，但连接三个及以上客户端后，远端玩家移动出现延迟和卡顿，后续需要重点处理同步频率与插值策略。

## 2. 技术栈

| 类型 | 当前使用 |
| --- | --- |
| 游戏引擎 | Unity 2020.1.0f1 |
| 开发语言 | C# 7.3 / .NET 4.x |
| 网络框架 | Mirror 旧版本 |
| 传输层 | TelepathyTransport，TCP |
| 依赖注入 | Zenject / Extenject |
| 服务端平台 | Windows x86_64 Server Build |
| 脚本后端 | Mono |
| 测试输入 | Unity Legacy Input，WASD/方向键 |
| 玩家同步 | Mirror `NetworkTransform`，客户端权威 |

当前 Telepathy 默认配置：

- Port：`7777`
- No Delay：开启
- Server Max Receives Per Tick：`10000`
- Client Max Receives Per Tick：`1000`

当前移动同步配置：

- NetworkTransform Client Authority：开启
- NetworkTransform Sync Interval：`0.1` 秒，即约 10Hz
- 服务端 Tick Rate：`30Hz`
- 玩家移动速度：`4`

## 3. 当前架构设计

### 3.1 目录分层

项目业务代码放在 `Assets/_Project`，Mirror 和 Zenject 保留在 `Assets/ThirdParty`，避免业务代码直接修改第三方插件。

主要职责划分：

- `Scripts/Network`：Mirror 网络连接、网络玩家和同步入口，不放具体游戏业务。
- `Scripts/Server`：Dedicated Server 启动、运行配置和服务端事件逻辑。
- `Scripts/Client`：测试客户端连接、输入和本地玩家控制。
- `Scripts/Installers`：Zenject 场景依赖绑定。
- `Prefabs/Network`：共享 NetworkManager 和 Transport 预制体。
- `Prefabs/Player`：客户端与服务端共享的网络玩家预制体。
- `Scenes`：独立服务端场景和客户端联调场景。

### 3.2 服务端启动流程

```text
DedicatedServer 场景
    ↓
SceneContext
    ↓
ServerInstaller 注册依赖
    ↓
ServerBootstrap.Initialize()
    ↓
校验场景和玩家预制体
    ↓
读取 Inspector 默认配置
    ↓
解析 -port / -maxConnections 命令行参数
    ↓
配置 Telepathy 与 ProjectNetworkManager
    ↓
ProjectNetworkManager.StartServer()
```

`ServerBootstrap` 是唯一的服务端启动入口。Dedicated Build 中不会通过 Mirror 默认 `Start()` 重复启动，也不会调用 `StartHost()` 创建本地客户端。

### 3.3 网络事件与业务解耦

`ProjectNetworkManager` 继承 Mirror `NetworkManager`，保留默认玩家创建流程，并把以下服务端事件转发给 `ServerLogic`：

- 服务端启动和停止。
- 客户端连接和断开。
- 网络玩家创建完成。
- 网络错误。

`ServerLogic` 只处理服务端业务事件和日志，不直接负责 Transport 初始化。释放时会解除事件订阅，避免场景重载后重复回调。

### 3.4 玩家生成与移动

`NetworkPlayer` 通过 `SyncVar` 同步服务端连接 ID。Mirror 默认 `OnServerAddPlayer` 使用 `NetworkPlayer.prefab` 为每个连接生成玩家。

移动流程：

```text
本地客户端 NetworkPlayerMovement
    ↓
仅 isLocalPlayer 读取 WASD/方向键
    ↓
修改本地 Transform
    ↓
客户端权威 NetworkTransform
    ↓
Telepathy TCP 上传服务端
    ↓
服务端转发给其他观察者客户端
    ↓
远端 NetworkTransform 插值显示
```

该方案适合快速验证网络链路，但客户端直接控制坐标，不适合作为正式游戏中的防作弊移动方案。

### 3.5 场景与预制体

当前已经创建：

- `Assets/_Project/Prefabs/Network/NetworkRoot.prefab`
  - `ProjectNetworkManager`
  - `TelepathyTransport`
- `Assets/_Project/Prefabs/Player/NetworkPlayer.prefab`
  - Capsule
  - `NetworkIdentity`
  - `NetworkPlayer`
  - `NetworkTransform`
  - `NetworkPlayerMovement`
- `Assets/_Project/Scenes/DedicatedServer.unity`
  - `SceneContext`
  - `ServerInstaller`
  - NetworkRoot
  - 四个 `NetworkStartPosition`
- `Assets/_Project/Scenes/NetworkClientTest.unity`
  - NetworkRoot
  - `ClientNetworkConnector`
  - Camera 和 Light

当前 Build Settings 启用的是 `NetworkClientTest.unity`。重新构建 Dedicated Server 前，需要将 Build Settings 切换为只启用 `DedicatedServer.unity`，并勾选 `Server Build`。

## 4. 已完成事项

- 完成 Windows Dedicated Server 基础架构。
- 服务端只调用 `StartServer()`，没有 Host 启动逻辑。
- 完成 Zenject 服务端依赖注册和生命周期管理。
- 支持 Inspector 默认配置：
  - Port：`7777`
  - Max Connections：`100`
  - Tick Rate：`30`
  - Start In Editor
- 支持命令行覆盖：
  - `-port`
  - `-maxConnections`
- 完成服务端配置合法性校验。
- 完成服务端启动、停止、连接、断开、玩家生成和错误日志。
- 完成共享 NetworkPlayer 及连接 ID 同步。
- 完成测试客户端自动连接组件。
- 完成客户端本地玩家 WASD/方向键移动。
- 完成 NetworkTransform 客户端权威位置同步。
- 已实测服务端成功监听 `7777`。
- 已实测客户端连接后服务端生成对应玩家。
- 已实测客户端断开后服务端收到断开事件。
- 已实测两个客户端之间的位置同步基本流畅。
- 已为当前新增类补充详细的类级中文 XML 注释。

已验证的典型服务端日志流程：

```text
[DedicatedServer] Starting TCP server...
Server: listening port=7777
[DedicatedServer] Mirror server started in ServerOnly mode.
[DedicatedServer] Client connected.
[NetworkPlayer] Server spawned player.
[DedicatedServer] Player added.
[DedicatedServer] Client disconnected.
```

## 5. 未完成事项

### 5.1 延迟与卡顿

- 三个及以上客户端连接后，远端胶囊体移动出现延迟和卡顿。
- 尚未记录各客户端的实时 FPS、RTT、RTT 波动和消息吞吐量。
- 尚未确认问题主要来自：
  - 旧版 NetworkTransform 的简单插值算法。
  - 10Hz 同步频率过低。
  - 30Hz 服务端 Tick Rate。
  - 多个客户端在同一台机器运行造成的帧率下降。
  - Telepathy TCP 的队头阻塞和可靠消息抖动。
- 尚未实施推荐的 `60Hz Tick Rate + 0.05 秒同步间隔` 对比测试。
- 尚未实现自定义快照缓冲、插值或预测方案。

当前配置下，Telepathy 每帧消息处理上限远高于三个客户端产生的消息量，因此暂时没有证据表明问题由消息上限或服务端最大连接数造成。

### 5.2 正式游戏功能

- 未实现服务端权威移动和位置合法性校验。
- 未实现速度检测、瞬移检测和防作弊。
- 未实现登录认证和连接鉴权。
- 未实现 Lobby、房间及房间玩家管理。
- 未实现游戏场景切换。
- 未实现玩家断线重连和状态恢复。
- 未实现数据库、存档或后端服务。
- 未实现正式客户端 UI、地址输入和连接状态提示。
- 未实现网络性能统计、监控与压力测试工具。
- 未升级 Mirror，也未引入 KCP 或其他非 TCP Transport。

## 6. 下一步开发计划

### 第一阶段：建立性能基线

1. 在客户端显示或记录：
   - 当前 FPS。
   - `NetworkTime.rtt`。
   - `NetworkTime.rttSd`。
   - 当前连接状态。
2. 分别测试：
   - 1 个服务端 + 2 个客户端。
   - 1 个服务端 + 3 个客户端。
   - 1 个服务端 + 5 个客户端。
3. 区分同机多开测试与不同机器测试，确认是否存在客户端帧率争抢。
4. 记录静止、单人移动和多人同时移动三种场景的数据。

### 第二阶段：调整现有 Mirror 参数

1. 将 `ServerInstaller` 的 Tick Rate 从 `30` 调整为 `60`。
2. 将 `NetworkPlayer.prefab` 上 NetworkTransform 的 Sync Interval 从 `0.1` 调整为 `0.05`。
3. 保持 Client Authority 和 Telepathy No Delay 开启。
4. 重新构建服务端与全部客户端。
5. 使用第一阶段相同测试场景进行对比，确认卡顿、RTT 和 CPU 占用是否改善。

### 第三阶段：替换旧 NetworkTransform 插值

如果参数调整后 RTT 较低、FPS稳定但远端移动仍卡顿，则：

1. 移除测试玩家上的旧版 NetworkTransform。
2. 实现自定义位置快照同步组件。
3. 本地玩家按固定频率发送位置或输入。
4. 服务端保存并广播带时间信息的位置快照。
5. 远端客户端使用快照缓冲和 `SmoothDamp`/时间插值显示。
6. 对丢包、突发延迟和长时间无更新设置追赶与瞬移阈值。

### 第四阶段：转向正式服务端权威玩法

1. 客户端只上传移动输入，不直接决定最终坐标。
2. 服务端校验并执行移动。
3. 服务端广播权威位置，客户端进行预测和回滚/纠正。
4. 加入登录鉴权、Lobby 和房间系统。
5. 根据目标人数评估升级 Mirror 以及改用 KCP 等更适合实时移动的 Transport。

## 7. 构建与运行备忘

Dedicated Server 构建设置：

- Platform：PC, Mac & Linux Standalone
- Target Platform：Windows
- Architecture：x86_64
- Server Build：开启
- Scripting Backend：Mono
- Development Build：关闭
- Script Debugging：关闭
- Build Settings 中只启用 `DedicatedServer.unity`

运行示例：

```powershell
.\ColdChainServer.exe -batchmode -nographics -port 7777 -maxConnections 100 -logFile server.log
```

Unity Server Build 不是单文件程序。部署时必须同时保留 EXE、`ColdChainServer_Data`、`UnityPlayer.dll` 及构建产生的其他依赖文件。
