using System;
using ColdChain.Networking;
using ColdChain.Rooms;
using ColdChain.Server;
using Mirror;
using Mirror.Websocket;
using UnityEngine;
using Zenject;

namespace ColdChain.Installers
{
    /// <summary>
    /// DedicatedServer 场景的 Zenject 依赖安装器。
    /// 负责校验并绑定场景中的 ProjectNetworkManager、底层 Transport 和 ServerConfig，
    /// 同时以单例方式注册 ServerLogic 与 ServerBootstrap，使服务端启动、事件处理和销毁流程
    /// 统一由 SceneContext 管理，而不依赖全局静态入口或 Host 模式。
    /// </summary>
    public sealed class ServerInstaller : MonoInstaller
    {
        [SerializeField]
        private ProjectNetworkManager networkManager;

        [SerializeField]
        private TelepathyTransport telepathyTransport;

        [SerializeField]
        private WebsocketTransport websocketTransport;

        [SerializeField]
        private MultiplexTransport multiplexTransport;

        [SerializeField]
        private ServerConfig config = new ServerConfig();

        private void OnValidate()
        {
            if (networkManager == null)
            {
                networkManager = FindObjectOfType<ProjectNetworkManager>();
            }

            if (telepathyTransport == null && networkManager != null)
            {
                telepathyTransport = networkManager.GetComponent<TelepathyTransport>();
            }

            if (websocketTransport == null && networkManager != null)
            {
                websocketTransport = networkManager.GetComponent<WebsocketTransport>();
            }

            if (multiplexTransport == null && networkManager != null)
            {
                multiplexTransport = networkManager.GetComponent<MultiplexTransport>();
            }
        }

        public override void InstallBindings()
        {
            if (networkManager == null)
            {
                throw new InvalidOperationException(
                    "ServerInstaller requires a ProjectNetworkManager reference.");
            }

            if (telepathyTransport == null)
            {
                throw new InvalidOperationException(
                    "ServerInstaller requires a TelepathyTransport reference.");
            }

            if (websocketTransport == null)
            {
                throw new InvalidOperationException(
                    "ServerInstaller requires a WebsocketTransport reference.");
            }

            if (multiplexTransport == null)
            {
                throw new InvalidOperationException(
                    "ServerInstaller requires a MultiplexTransport reference.");
            }

            if (config == null)
            {
                throw new InvalidOperationException(
                    "ServerInstaller requires a ServerConfig.");
            }

            Container.BindInstance(networkManager).AsSingle();
            Container.BindInstance(telepathyTransport).AsSingle();
            Container.BindInstance(websocketTransport).AsSingle();
            Container.BindInstance(multiplexTransport).AsSingle();
            Container.BindInstance(config).AsSingle();
            Container.Bind<IPlayerProfileSource>().To<JsonMockPlayerProfileSource>().AsSingle();
            Container.Bind<IRoomLifecycleGateway>().To<InMemoryRoomLifecycleGateway>().AsSingle();
            Container.BindInterfacesAndSelfTo<ServerRoomService>().AsSingle().NonLazy();
            Container.Bind<ServerLogic>().AsSingle();
            Container.BindInterfacesAndSelfTo<ServerBootstrap>().AsSingle().NonLazy();
        }
    }
}
