using System;
using ColdChain.Networking;
using Mirror;
using Mirror.Websocket;
using UnityEngine;
using Zenject;

namespace ColdChain.Server
{
    /// <summary>
    /// Dedicated Server 的唯一启动入口，由 Zenject 通过 IInitializable 生命周期自动执行。
    /// 负责校验场景网络组件和玩家预制体、解析 Inspector 默认配置及命令行覆盖参数，
    /// 配置 Mirror、Telepathy 与 WebSocket 后只调用 StartServer 启动纯服务端；容器销毁或程序退出时，
    /// 负责安全停止服务端并解除 ServerLogic 注册的网络事件。
    /// </summary>
    public sealed class ServerBootstrap : IInitializable, IDisposable
    {
        private readonly ProjectNetworkManager networkManager;
        private readonly TelepathyTransport telepathyTransport;
        private readonly WebsocketTransport websocketTransport;
        private readonly MultiplexTransport multiplexTransport;
        private readonly ServerConfig config;
        private readonly ServerLogic serverLogic;

        private bool initialized;
        private bool logicAttached;

        public ServerBootstrap(
            ProjectNetworkManager networkManager,
            TelepathyTransport telepathyTransport,
            WebsocketTransport websocketTransport,
            MultiplexTransport multiplexTransport,
            ServerConfig config,
            ServerLogic serverLogic)
        {
            this.networkManager = networkManager;
            this.telepathyTransport = telepathyTransport;
            this.websocketTransport = websocketTransport;
            this.multiplexTransport = multiplexTransport;
            this.config = config;
            this.serverLogic = serverLogic;
        }

        public void Initialize()
        {
            if (initialized)
            {
                return;
            }

            initialized = true;

#if !UNITY_SERVER
            if (!Application.isEditor || !config.StartInEditor)
            {
                Debug.Log(
                    "[DedicatedServer] Startup skipped because this is not a Server Build. " +
                    "Enable Server Build or Start In Editor.");
                return;
            }
#endif

            if (!ValidateSceneConfiguration())
            {
                QuitWithFailure();
                return;
            }

            if (!config.TryResolve(
                    Environment.GetCommandLineArgs(),
                    out ResolvedServerConfig resolved,
                    out string error))
            {
                Debug.LogError($"[DedicatedServer] Configuration error: {error}");
                QuitWithFailure();
                return;
            }

            ApplyConfiguration(resolved);
            serverLogic.Attach(networkManager);
            logicAttached = true;

            try
            {
                Debug.Log(
                    $"[DedicatedServer] Starting TCP/WebSocket server. " +
                    $"TcpPort={resolved.Port}, WebSocketPort={resolved.WebsocketPort}, " +
                    $"MaxConnections={resolved.MaxConnections}, " +
                    $"TickRate={resolved.TickRate}.");

                networkManager.StartServer();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Debug.LogError("[DedicatedServer] Server startup failed.");
                DetachLogic();
                QuitWithFailure();
            }
        }

        public void Dispose()
        {
            if (NetworkServer.active)
            {
                networkManager.StopServer();
            }

            DetachLogic();
        }

        private bool ValidateSceneConfiguration()
        {
            if (networkManager == null)
            {
                Debug.LogError("[DedicatedServer] ProjectNetworkManager reference is missing.");
                return false;
            }

            if (telepathyTransport == null)
            {
                Debug.LogError("[DedicatedServer] TelepathyTransport reference is missing.");
                return false;
            }

            if (websocketTransport == null)
            {
                Debug.LogError("[DedicatedServer] WebsocketTransport reference is missing.");
                return false;
            }

            if (multiplexTransport == null)
            {
                Debug.LogError("[DedicatedServer] MultiplexTransport reference is missing.");
                return false;
            }

            if (networkManager.playerPrefab == null)
            {
                Debug.LogError("[DedicatedServer] NetworkManager Player Prefab is missing.");
                return false;
            }

            if (networkManager.playerPrefab.GetComponent<NetworkIdentity>() == null)
            {
                Debug.LogError("[DedicatedServer] Player Prefab must contain a NetworkIdentity.");
                return false;
            }

            if (networkManager.autoCreatePlayer)
            {
                Debug.LogError("[DedicatedServer] Room System 1.0 requires Auto Create Player to be disabled.");
                return false;
            }

            return true;
        }

        private void ApplyConfiguration(ResolvedServerConfig resolved)
        {
            networkManager.autoStartServerBuild = false;
            networkManager.runInBackground = true;
            networkManager.maxConnections = resolved.MaxConnections;
            networkManager.serverTickRate = resolved.TickRate;

            telepathyTransport.port = (ushort)resolved.Port;
            websocketTransport.port = resolved.WebsocketPort;
            Transport.activeTransport = multiplexTransport;
            Application.runInBackground = true;
        }

        private void DetachLogic()
        {
            if (!logicAttached)
            {
                return;
            }

            serverLogic.Dispose();
            logicAttached = false;
        }

        private static void QuitWithFailure()
        {
#if UNITY_EDITOR
            Debug.LogError("[DedicatedServer] Server was not started. Fix the errors above and enter Play Mode again.");
#else
            Application.Quit(1);
#endif
        }
    }
}
