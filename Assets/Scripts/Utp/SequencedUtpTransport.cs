using Unity.Netcode;
using Unity.Netcode.Transports.UTP;

namespace NetProto.Utp
{
    /// <summary>
    /// UTP transport variant that sends unreliable traffic on the sequenced
    /// pipeline. Transform snapshots are state streams where an old packet is
    /// never useful after a newer one, so this prevents jitter reordering while
    /// remaining unreliable (lost packets are still simply skipped).
    /// </summary>
    public sealed class SequencedUtpTransport : UnityTransport
    {
        public override void Send(ulong clientId, System.ArraySegment<byte> payload, NetworkDelivery networkDelivery)
        {
            if (networkDelivery == NetworkDelivery.Unreliable)
                networkDelivery = NetworkDelivery.UnreliableSequenced;
            base.Send(clientId, payload, networkDelivery);
        }
    }
}
