using NUnit.Framework;
using Unity.Netcode;

namespace ChromaDemo.Tests
{
    public class ConnectionApprovalPolicyTests
    {
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void Decide_Approves_WhenFewerThanFourConnected(int connected)
        {
            var response = new NetworkManager.ConnectionApprovalResponse();
            ConnectionApprovalPolicy.Decide(connected, response);
            Assert.IsTrue(response.Approved);
            Assert.IsTrue(response.CreatePlayerObject);
        }

        [TestCase(4)]
        [TestCase(5)]
        public void Decide_Rejects_WithFullServerReason(int connected)
        {
            var response = new NetworkManager.ConnectionApprovalResponse();
            ConnectionApprovalPolicy.Decide(connected, response);
            Assert.IsFalse(response.Approved);
            Assert.AreEqual("Server is full (4 players max).", response.Reason);
        }

        [Test]
        public void MaxPlayers_IsFour()
        {
            Assert.AreEqual(4, ConnectionApprovalPolicy.MaxPlayers);
        }
    }
}
