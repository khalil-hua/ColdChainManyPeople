using System;
using ColdChain.Rooms;
using Mirror;
using UnityEngine;

namespace ColdChain.Networking
{
    /// <summary>
    /// 项目的 Mirror 网络管理入口，同时供独立服务端与客户端场景使用。
    /// 负责保留 Mirror 默认的连接、断开和玩家创建流程，并将服务端生命周期转换为事件，
    /// 交由服务端业务层订阅处理。独立服务端的启动统一由 ServerBootstrap 控制，
    /// 本类不会主动启动 Host，从而避免 Dedicated Server 意外创建本地客户端。
    /// </summary>
    public sealed class ProjectNetworkManager : NetworkManager
    {
        public event Action ServerStarted;
        public event Action ServerStopped;
        public event Action<NetworkConnection> ServerConnected;
        public event Action<NetworkConnection> ServerDisconnected;
        public event Action<NetworkConnection, GameObject> ServerPlayerAdded;
        public event Action<NetworkConnection, int> ServerError;

        public override void Start()
        {
#if !UNITY_SERVER
            base.Start();
#endif
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            ServerStarted?.Invoke();
        }

        public override void OnStopServer()
        {
            ServerStopped?.Invoke();
            base.OnStopServer();
        }

        public override void OnServerConnect(NetworkConnection connection)
        {
            base.OnServerConnect(connection);
            ServerConnected?.Invoke(connection);
        }

        public override void OnServerDisconnect(NetworkConnection connection)
        {
            ServerDisconnected?.Invoke(connection);
            base.OnServerDisconnect(connection);
        }

        public override void OnServerAddPlayer(NetworkConnection connection)
        {
            // 房间系统由服务端在对应 Game 实例加载完成后直接创建玩家。
            // 拒绝客户端主动 AddPlayer，避免绕过房间、角色和场景校验。
            Debug.LogWarning($"[Rooms] Rejected unsolicited AddPlayer from connection {connection.connectionId}.");
        }

        public void NotifyServerPlayerAdded(NetworkConnection connection, GameObject player)
        {
            ServerPlayerAdded?.Invoke(connection, player);
        }

        public override void OnServerError(NetworkConnection connection, int errorCode)
        {
            ServerError?.Invoke(connection, errorCode);
            base.OnServerError(connection, errorCode);
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            RoomClientComposition.EnsureInstalled(this);
        }

        public override void OnClientConnect(NetworkConnection connection)
        {
            base.OnClientConnect(connection);
            RoomClientComposition.NotifyConnected();
        }

        public override void OnClientDisconnect(NetworkConnection connection)
        {
            RoomClientComposition.NotifyDisconnected();
            base.OnClientDisconnect(connection);
        }
    }
}
