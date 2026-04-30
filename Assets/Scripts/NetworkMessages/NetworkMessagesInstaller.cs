using Zenject;

namespace MirrorDI.NetworkMessages
{
    public sealed class NetworkMessagesInstaller : MonoInstaller
    {
        public override void InstallBindings()
        {
            Container.BindInterfacesAndSelfTo<MirrorNetworkMessagesService>().AsSingle();
        }
    }
}
