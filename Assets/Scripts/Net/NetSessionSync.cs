using NetProto.Core;
using Unity.Netcode;

namespace NetProto.Net
{
    /// <summary>
    /// Session-wide replicated object spawned by the host at session start
    /// (destroyWithScene: false). Carries control RPCs that must outlive scenes:
    /// synchronized loading-screen control and misc notices.
    /// </summary>
    public sealed class NetSessionSync : NetworkBehaviour
    {
        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        public void ShowLoadingRpc(string message)
        {
            if (Services.TryGet<ILoadingScreen>(out var screen)) screen.Show(message);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        public void HideLoadingRpc()
        {
            if (Services.TryGet<ILoadingScreen>(out var screen)) screen.Hide();
        }
    }
}
