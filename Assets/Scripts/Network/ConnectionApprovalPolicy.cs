using Unity.Netcode;

namespace ChromaDemo
{
    /// <summary>
    /// Decides whether an incoming connection is approved. Kept free of MonoBehaviour state so it
    /// can be unit tested without running a network session.
    /// </summary>
    public static class ConnectionApprovalPolicy
    {
        public const int MaxPlayers = 4;
        public const string FullReason = "Server is full (4 players max).";

        public static void Decide(int connectedClientCount, NetworkManager.ConnectionApprovalResponse response)
        {
            if (connectedClientCount < MaxPlayers)
            {
                response.Approved = true;
                response.CreatePlayerObject = true;
                return;
            }

            response.Approved = false;
            response.Reason = FullReason;
        }
    }
}
