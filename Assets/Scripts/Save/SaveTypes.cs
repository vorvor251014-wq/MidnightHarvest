using System;
using System.Collections.Generic;

namespace ChromaDemo
{
    /// <summary>
    /// Save data transfer objects for Midnight Harvest (Plan 9). Plain [Serializable] classes with
    /// public fields so UnityEngine.JsonUtility can round-trip them; items are stored as stable
    /// string ids (never ItemDatabase indices) and monster parts by enum kind + count.
    /// </summary>
    [Serializable]
    public sealed class SaveFileDto
    {
        public int Version;
        public string SavedAtUtc;
        public int DayNumber;
        public int RoundNumber;
        public SaveEconomyDto Economy;
        public SaveFarmDto Farm;
        public SavePlayerDto[] Players;
    }

    [Serializable]
    public sealed class SaveEconomyDto
    {
        public int Money;
        public int Debt;
        public int SpecialMoney;
        public int Round;
        public int DueDay;
        public bool RoundPaid;
        public int OverdueRounds;
    }

    [Serializable]
    public sealed class SaveFarmDto
    {
        public int SeedStock;
        public int FertilizerStock;
        public int RiceStock;
        // v2 field model: number of unlocked fields (Field 1 is always free; 1..11). UnlockedPlotCount
        // is kept as the derived count of unlocked squares for older readers.
        public int UnlockedFieldCount;
        public int UnlockedPlotCount;
        public SavePlotDto[] Plots;
    }

    [Serializable]
    public sealed class SavePlotDto
    {
        public FarmPlotStage Stage;
        public bool Fertilized;
    }

    [Serializable]
    public sealed class SavePlayerDto
    {
        public int Slot;
        public List<string> ItemIds = new List<string>();
        public int SelectedIndex;
        public float Mana;
        public float Stamina;
        public int ManaPotions;
        public int BagLevel;
        public float Hp;
        public List<int> RelicFloors = new List<int>();
        public List<SavePartDto> Parts = new List<SavePartDto>();
    }

    [Serializable]
    public sealed class SavePartDto
    {
        public MonsterPartKind Kind;
        public int Count;
    }

    [Serializable]
    public sealed class ProfileDto
    {
        public int Version;
        public bool RoyalBladeUnlocked;
        public int HighestDayReached;
        public GameEnding LastEnding;
        public int LastEndingHolderNumber;
        public string LastEndingUtc;
    }
}
