using NetProto.Core;
using Unity.Collections;
using Unity.Netcode;

namespace NetProto.Net
{
    /// <summary>Serialization of the approval payload carried inside the NGO connection request.</summary>
    public static class ConnectionProtocol
    {
        const int MaxPayloadSize = 2048;

        public static byte[] Encode(in ConnectRequest req)
        {
            var writer = new FastBufferWriter(512, Allocator.Temp);
            using (writer)
            {
                writer.WriteValueSafe(req.BuildVersion ?? string.Empty);
                writer.WriteValueSafe(req.PlayerId ?? string.Empty);
                writer.WriteValueSafe(req.PlayerName ?? string.Empty);
            }
            return writer.ToArray();
        }

        public static bool TryDecode(byte[] payload, out ConnectRequest req)
        {
            req = default;
            if (payload == null || payload.Length == 0 || payload.Length > MaxPayloadSize)
                return false;
            try
            {
                var reader = new FastBufferReader(payload, Allocator.Temp);
                using (reader)
                {
                    reader.ReadValueSafe(out string version);
                    reader.ReadValueSafe(out string playerId);
                    reader.ReadValueSafe(out string playerName);
                    req = new ConnectRequest
                    {
                        BuildVersion = version,
                        PlayerId = playerId,
                        PlayerName = string.IsNullOrWhiteSpace(playerName) ? "Player" : playerName.Trim()
                    };
                }
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
