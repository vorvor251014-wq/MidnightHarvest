namespace ChromaDemo
{
    public enum DayNightPhase
    {
        Day = 0,
        Night = 1,
    }

    public enum DayNightTransition
    {
        None = 0,
        DayToNight = 1,
        NightToDay = 2,
    }

    public readonly struct DayNightChange
    {
        public readonly DayNightPhase PreviousPhase;
        public readonly DayNightPhase NewPhase;
        public readonly int DayNumber;

        public DayNightChange(DayNightPhase previousPhase, DayNightPhase newPhase, int dayNumber)
        {
            PreviousPhase = previousPhase;
            NewPhase = newPhase;
            DayNumber = dayNumber;
        }
    }
}
