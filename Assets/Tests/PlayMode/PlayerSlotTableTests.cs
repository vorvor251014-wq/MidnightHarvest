using NUnit.Framework;

namespace ChromaDemo.Tests
{
    public class PlayerSlotTableTests
    {
        [Test]
        public void TryAllocate_FillsLowestFreeSlot_AndRejectsWhenFull()
        {
            var table = new PlayerSlotTable();
            Assert.IsTrue(table.TryAllocate(0UL, out int s0));
            Assert.IsTrue(table.TryAllocate(1UL, out int s1));
            Assert.IsTrue(table.TryAllocate(2UL, out int s2));
            Assert.IsTrue(table.TryAllocate(3UL, out int s3));
            Assert.AreEqual(0, s0);
            Assert.AreEqual(1, s1);
            Assert.AreEqual(2, s2);
            Assert.AreEqual(3, s3);
            Assert.AreEqual(4, table.Count);
            Assert.IsFalse(table.TryAllocate(4UL, out int full));
            Assert.AreEqual(-1, full);
        }

        [Test]
        public void Release_ReusesFreedSlot_InsteadOfCollidingWithHost()
        {
            var table = new PlayerSlotTable();
            table.TryAllocate(0UL, out _);
            table.TryAllocate(1UL, out _);
            table.TryAllocate(2UL, out _);
            table.TryAllocate(3UL, out _);

            table.Release(1UL);
            Assert.IsTrue(table.TryAllocate(4UL, out int reused));
            Assert.AreEqual(1, reused, "New client must take the freed slot, not slot 0.");

            table.Release(0UL);
            Assert.IsTrue(table.TryAllocate(5UL, out int hostSlot));
            Assert.AreEqual(0, hostSlot);
            Assert.AreEqual(4, table.Count);
        }

        [Test]
        public void TryAllocate_SameClientTwice_ReturnsSameSlot_AndResetClearsAll()
        {
            var table = new PlayerSlotTable();
            Assert.IsTrue(table.TryAllocate(7UL, out int first));
            Assert.IsTrue(table.TryAllocate(7UL, out int second));
            Assert.AreEqual(first, second);
            Assert.AreEqual(1, table.Count);

            table.Reset();
            Assert.AreEqual(0, table.Count);
            Assert.IsTrue(table.TryAllocate(8UL, out int afterReset));
            Assert.AreEqual(0, afterReset);
        }
    }
}
