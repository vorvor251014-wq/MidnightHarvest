using System.Collections.Generic;

namespace ChromaDemo
{
    /// <summary>
    /// Server-side allocator for the four spawn slots. Client ids grow monotonically, so slots
    /// cannot be derived from the id; a freed slot is reused only after its client disconnects.
    /// </summary>
    public sealed class PlayerSlotTable
    {
        private readonly Dictionary<ulong, int> _byClient = new Dictionary<ulong, int>();
        private readonly bool[] _used = new bool[ConnectionApprovalPolicy.MaxPlayers];

        public int Count => _byClient.Count;

        public bool TryAllocate(ulong clientId, out int slot)
        {
            if (_byClient.TryGetValue(clientId, out slot))
            {
                return true;
            }

            for (int i = 0; i < _used.Length; i++)
            {
                if (_used[i])
                {
                    continue;
                }

                _used[i] = true;
                slot = i;
                _byClient[clientId] = slot;
                return true;
            }

            slot = -1;
            return false;
        }

        public void Release(ulong clientId)
        {
            if (!_byClient.TryGetValue(clientId, out int slot))
            {
                return;
            }

            _byClient.Remove(clientId);
            _used[slot] = false;
        }

        public void Reset()
        {
            _byClient.Clear();
            for (int i = 0; i < _used.Length; i++)
            {
                _used[i] = false;
            }
        }
    }
}
