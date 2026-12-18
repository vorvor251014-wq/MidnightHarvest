using NUnit.Framework;

namespace ChromaDemo.Tests
{
    public class ConnectionSettingsTests
    {
        [TestCase("7777", 7777)]
        [TestCase(" 8080 ", 8080)]
        [TestCase("1", 1)]
        [TestCase("65535", 65535)]
        public void TryParsePort_AcceptsValidPorts(string text, int expected)
        {
            Assert.IsTrue(ConnectionSettings.TryParsePort(text, out ushort port));
            Assert.AreEqual((ushort)expected, port);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("0")]
        [TestCase("65536")]
        [TestCase("-1")]
        [TestCase("abc")]
        [TestCase("7777.5")]
        public void TryParsePort_RejectsInvalidPorts(string text)
        {
            Assert.IsFalse(ConnectionSettings.TryParsePort(text, out ushort port));
            Assert.AreEqual((ushort)0, port);
        }

        [Test]
        public void TryNormalizeAddress_Trims_AndRejectsBlank()
        {
            Assert.IsTrue(ConnectionSettings.TryNormalizeAddress(" 192.168.1.20 ", out string address));
            Assert.AreEqual("192.168.1.20", address);
            Assert.IsFalse(ConnectionSettings.TryNormalizeAddress("   ", out _));
            Assert.IsFalse(ConnectionSettings.TryNormalizeAddress(null, out _));
        }
    }
}
