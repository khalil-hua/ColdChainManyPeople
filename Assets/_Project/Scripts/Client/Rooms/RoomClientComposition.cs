using ColdChain.Installers;
using ColdChain.Networking;
using Zenject;

namespace ColdChain.Rooms
{
    public static class RoomClientComposition
    {
        private static bool installed;
        private static MirrorRoomClientGateway gateway;

        public static void EnsureInstalled(ProjectNetworkManager networkManager)
        {
            if (installed)
            {
                gateway?.Attach();
                return;
            }

            installed = true;
            DiContainer container = ProjectContext.Instance.Container;
            ClientRoomInstaller.Install(container);
            gateway = container.Resolve<MirrorRoomClientGateway>();
            gateway.Attach();

            RoomClientRuntimeController controller =
                container.InstantiateComponentOnNewGameObject<RoomClientRuntimeController>("RoomClientRuntime");
            // Zenject 可能把新对象挂到 ProjectContext 下；DontDestroyOnLoad 只接受根对象。
            // 注入完成后将运行时控制器脱离父级，再跨场景保留。
            controller.transform.SetParent(null, false);
            UnityEngine.Object.DontDestroyOnLoad(controller.gameObject);
            controller.Initialize();
        }

        public static void NotifyConnected()
        {
            gateway?.NotifyConnected();
        }

        public static void NotifyDisconnected()
        {
            gateway?.NotifyDisconnected();
        }
    }
}
