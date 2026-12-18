using System.Globalization;

namespace ChromaDemo
{
    /// <summary>
    /// Pure rules and pinned copy for the hidden Royal Blade ending (Midnight Harvest — Plan 8).
    /// Lives in the ChromaDemo namespace next to EndingTypes. No networking state here.
    /// </summary>
    public static class EndingRules
    {
        public const ulong NoHolder = ulong.MaxValue;
        public const string RoyalBladePromptText = "Take the royal blade: [E]";
        public const string EndingClaimedAltarText = "The royal altar rests. The royal blade has been claimed.";
        public const string EndingTitleText = "ENDING - The Royal Blade is reclaimed";
        public const string EndingHostHintText = "Press Return to Lobby to continue.";
        public const string EndingClientHintText = "The host will return everyone to the lobby.";
        public const string EndingBodyFormat = "Player {0} raises the Royal Blade. The usurper's curse breaks and the village is free!";

        public static string FormatEndingBody(int holderPlayerNumber)
        {
            int safe = holderPlayerNumber < 1 ? 1 : holderPlayerNumber;
            return string.Format(CultureInfo.InvariantCulture, EndingBodyFormat, safe);
        }
    }
}
