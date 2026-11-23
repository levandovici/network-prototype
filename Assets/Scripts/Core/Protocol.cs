namespace NetProto.Core
{
    /// <summary>Fields sent inside the NGO connection request, checked during approval.</summary>
    public struct ConnectRequest
    {
        public string BuildVersion;
        public string PlayerId;
        public string PlayerName;
    }
}
