using ColdChain.Rooms;
using Zenject;

namespace ColdChain.Installers
{
    public sealed class ClientRoomInstaller : Installer<ClientRoomInstaller>
    {
        public override void InstallBindings()
        {
            Container.Bind<IPlayerProfileSource>().To<JsonMockPlayerProfileSource>().AsSingle();
            Container.BindInterfacesAndSelfTo<MirrorRoomClientGateway>().AsSingle();
        }
    }
}
