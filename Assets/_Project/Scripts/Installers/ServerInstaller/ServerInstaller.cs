using System;
using ColdChain.Networking;
using ColdChain.Server;
using Mirror;
using UnityEngine;
using Zenject;

namespace ColdChain.Installers
{
    /// <summary>
    /// DedicatedServer 场景的 Zenject 依赖安装器。
    /// 负责校验并绑定场景中的 ProjectNetworkManager、TelepathyTransport 和 ServerConfig，
    /// 同时以单例方式注册 ServerLogic 与 ServerBootstrap，使服务端启动、事件处理和销毁流程
    /// 统一由 SceneContext 管理，而不依赖全局静态入口或 Host 模式。
    /// </summary>
    public sealed class ServerInstaller : MonoInstaller
    {
        [SerializeField]
        private ProjectNetworkManager networkManager;

        [SerializeField]
        private TelepathyTransport transport;

        [SerializeField]
        private ServerConfig config = new ServerConfig();

        private void OnValidate()
        {
            if (networkManager == null)
            {
                networkManager = FindObjectOfType<ProjectNetworkManager>();
            }

            if (transport == null && networkManager != null)
            {
                transport = networkManager.GetComponent<TelepathyTransport>();
            }
        }

        public override void InstallBindings()
        {
            if (networkManager == null)
            {
                throw new InvalidOperationException(
                    "ServerInstaller requires a ProjectNetworkManager reference.");
            }

            if (transport == null)
            {
                throw new InvalidOperationException(
                    "ServerInstaller requires a TelepathyTransport reference.");
            }

            if (config == null)
            {
                throw new InvalidOperationException(
                    "ServerInstaller requires a ServerConfig.");
            }

            Container.BindInstance(networkManager).AsSingle();
            Container.BindInstance(transport).AsSingle();
            Container.BindInstance(config).AsSingle();
            Container.Bind<ServerLogic>().AsSingle();
            Container.BindInterfacesAndSelfTo<ServerBootstrap>().AsSingle().NonLazy();
        }
    }
}
