using System;
using ColdChain.Networking;
using Mirror;
using UnityEngine;

namespace ColdChain.Server
{
    /// <summary>
    /// Dedicated Server 的基础业务事件处理层，用于隔离 Mirror 网络框架与服务端业务逻辑。
    /// 通过订阅 ProjectNetworkManager 暴露的生命周期事件，集中处理服务端启动、停止、
    /// 客户端连接与断开、玩家创建及网络错误日志；释放时解除全部订阅，避免场景重载后重复响应。
    /// </summary>
    public sealed class ServerLogic : IDisposable
    {
        private ProjectNetworkManager networkManager;

        public void Attach(ProjectNetworkManager manager)
        {
            if (manager == null)
            {
                throw new ArgumentNullException(nameof(manager));
            }

            if (networkManager == manager)
            {
                return;
            }

            Detach();
            networkManager = manager;
            networkManager.ServerStarted += OnServerStarted;
            networkManager.ServerStopped += OnServerStopped;
            networkManager.ServerConnected += OnServerConnected;
            networkManager.ServerDisconnected += OnServerDisconnected;
            networkManager.ServerPlayerAdded += OnServerPlayerAdded;
            networkManager.ServerError += OnServerError;
        }

        public void Dispose()
        {
            Detach();
        }

        private void Detach()
        {
            if (networkManager == null)
            {
                return;
            }

            networkManager.ServerStarted -= OnServerStarted;
            networkManager.ServerStopped -= OnServerStopped;
            networkManager.ServerConnected -= OnServerConnected;
            networkManager.ServerDisconnected -= OnServerDisconnected;
            networkManager.ServerPlayerAdded -= OnServerPlayerAdded;
            networkManager.ServerError -= OnServerError;
            networkManager = null;
        }

        private static void OnServerStarted()
        {
            Debug.Log("[DedicatedServer] Mirror server started in ServerOnly mode.");
        }

        private static void OnServerStopped()
        {
            Debug.Log("[DedicatedServer] Mirror server stopped.");
        }

        private static void OnServerConnected(NetworkConnection connection)
        {
            Debug.Log(
                $"[DedicatedServer] Client connected. " +
                $"Id={connection.connectionId}, Address={connection.address}, " +
                $"Connections={NetworkServer.connections.Count}.");
        }

        private static void OnServerDisconnected(NetworkConnection connection)
        {
            Debug.Log(
                $"[DedicatedServer] Client disconnected. " +
                $"Id={connection.connectionId}, Address={connection.address}.");
        }

        private static void OnServerPlayerAdded(NetworkConnection connection, GameObject player)
        {
            string playerName = player != null ? player.name : "<missing>";
            Debug.Log(
                $"[DedicatedServer] Player added. " +
                $"ConnectionId={connection.connectionId}, Player={playerName}.");
        }

        private static void OnServerError(NetworkConnection connection, int errorCode)
        {
            string connectionId = connection != null
                ? connection.connectionId.ToString()
                : "<none>";

            Debug.LogError(
                $"[DedicatedServer] Network error. " +
                $"ConnectionId={connectionId}, ErrorCode={errorCode}.");
        }
    }
}
