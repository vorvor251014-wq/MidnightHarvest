using System.Globalization;

namespace ChromaDemo
{
    /// <summary>
    /// Parsing and validation for the host/join menu inputs.
    /// </summary>
    public static class ConnectionSettings
    {
        public const string DefaultAddress = "127.0.0.1";
        public const ushort DefaultPort = 7777;

        public static bool TryParsePort(string text, out ushort port)
        {
            port = 0;
            if (text == null)
            {
                return false;
            }

            string trimmed = text.Trim();
            if (!ushort.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out ushort parsed) || parsed < 1)
            {
                return false;
            }

            port = parsed;
            return true;
        }

        public static bool TryNormalizeAddress(string text, out string address)
        {
            address = text == null ? string.Empty : text.Trim();
            return !string.IsNullOrEmpty(address);
        }
    }
}
