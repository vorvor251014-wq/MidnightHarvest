using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace ChromaDemo.Tests
{
    public class PlayerSlotsTests
    {
        [Test]
        public void SpawnPoints_AreFourDistinctFloorSpots_InsideRoom()
        {
            var seen = new HashSet<Vector3>();
            for (int slot = 0; slot < 4; slot++)
            {
                Vector3 p = PlayerSlots.SpawnPosition(slot);
                Assert.IsTrue(seen.Add(p), "Duplicate spawn position at slot " + slot);
                Assert.Less(Mathf.Abs(p.x), 9f);
                Assert.Less(Mathf.Abs(p.z), 9f);
                Assert.AreEqual(0.05f, p.y, 0.001f);
            }
            Assert.AreEqual(PlayerSlots.SpawnPosition(0), PlayerSlots.SpawnPosition(4), "Slots wrap modulo 4.");
            Assert.AreEqual(PlayerSlots.SpawnPosition(0), PlayerSlots.SpawnPosition(-4), "Negative slots wrap modulo 4.");
        }

        [Test]
        public void SpawnRotation_FacesRoomCentre()
        {
            Assert.AreEqual(90f, PlayerSlots.SpawnRotation(0).eulerAngles.y, 0.01f);
            Assert.AreEqual(270f, PlayerSlots.SpawnRotation(1).eulerAngles.y, 0.01f);
            Assert.AreEqual(0f, PlayerSlots.SpawnRotation(2).eulerAngles.y, 0.01f);
            Assert.AreEqual(180f, PlayerSlots.SpawnRotation(3).eulerAngles.y, 0.01f);
        }
    }
}
