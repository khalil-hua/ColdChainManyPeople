# Unity Multiplayer Project Rules

## 1. Project Overview
这是一个 Unity 多人联机漫游项目。

技术栈：

- Unity
- Mirror Networking
- Zenject / Extenject
- Dedicated Server
- Backend Server
- Database

目标：

- 多人在线漫游
- 多房间系统
- 玩家位置同步
- 物品拾取
- 交互系统
- UI界面同步
- 任务系统

# 2. Directory Rules

## ThirdParty

路径：

Assets/ThirdParty


存放：

- Mirror
- Zenject
- 第三方插件


规则：

- 禁止修改第三方源码
- 不直接提交第三方修改

---

## Project

路径：

Assets/_Project

所有自己的代码必须放这里。

# 3. Code Architecture


项目采用分层架构：

Network
    ↓
Gameplay
    ↓
Services
    ↓
Backend


禁止跨层调用。
永久数据必须经过Backend

---

# 4. Mirror Rules


Mirror负责：

- 网络连接
- 玩家同步
- RPC
- Command
- NetworkIdentity
- 实时状态同步


Network代码位置：

Assets/_Project/Scripts/Network


允许：

- NetworkBehaviour
- SyncVar
- Command
- ClientRpc


禁止：

NetworkBehaviour直接：

- 操作数据库
- 调Backend接口
- 保存玩家数据
- 控制UI


错误：

NetworkPlayer
    ↓
Database


正确：

NetworkPlayer
    ↓
Gameplay
    ↓
Service
    ↓
Backend

---

# 5. Server Rules


项目采用 Dedicated Server 架构。


服务器负责：

- 游戏逻辑验证
- 房间管理
- 玩家状态
- 交互判定


服务器必须：

- Server Authority
- 不相信客户端数据


---

# 6. Zenject Rules

所有服务必须通过Zenject注入。

禁止：

new Service()

错误：

```csharp
var service = new InventoryService();
正确：
[Inject]
InventoryService service;

Installer位置：
Assets/_Project/Scripts/Installers