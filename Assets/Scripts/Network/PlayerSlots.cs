using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Four spawn slots around the open floor of the greybox room. Slots are derived from the
    /// client id so every peer computes the same position without extra network state.
    /// </summary>
    public static class PlayerSlots
    {
        private static readonly Vector3[] SpawnPositions =
        {
            new Vector3(-8.2f, 0.05f, 0f),
            new Vector3(8.2f, 0.05f, 0f),
            new Vector3(0f, 0.05f, -8.2f),
            new Vector3(0f, 0.05f, 8.2f),
        };

        private static readonly float[] SpawnYaws = { 90f, 270f, 0f, 180f };

        public static Vector3 SpawnPosition(int slot)
        {
            return SpawnPositions[Wrap(slot)];
        }

        public static Quaternion SpawnRotation(int slot)
        {
            return Quaternion.Euler(0f, SpawnYaws[Wrap(slot)], 0f);
        }

        private static int Wrap(int slot)
        {
            int count = ConnectionApprovalPolicy.MaxPlayers;
            return ((slot % count) + count) % count;
        }
    }
}
