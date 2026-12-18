using System;
using System.Collections.Generic;

namespace ChromaDemo
{
    /// <summary>
    /// Client-side poll-diff binder for farm one-shots (SoundDesignDoc §5.3): FarmManager raises
    /// PlotChanged/Harvested on the server only, but the replicated NetworkList is readable on every
    /// client through GetPlot(i). The first complete snapshot after bind/spawn is adopted silently
    /// ("adopt-first-quiet"); later stage changes map to sounds:
    ///   Empty    -> Seeded   = FarmSow
    ///   Seeded   -> Watered  = FarmWater
    ///   Watered  -> Grown    = FarmFertilize when Fertilized == true (planted fertilizer)
    ///                          FarmGrowDawn when Fertilized == false (overnight growth, Phase B)
    ///   Grown    -> Empty    = FarmHarvest
    /// </summary>
    public sealed class FarmAudioBinder
    {
        private FarmManager _farm;
        private readonly Dictionary<int, FarmPlotState> _snapshot = new Dictionary<int, FarmPlotState>();
        private bool _adopted;

        public FarmManager BoundFarm => _farm;
        public bool HasAdopted => _adopted;

        public void Bind(FarmManager farm)
        {
            if (_farm == farm)
            {
                return;
            }

            _farm = farm;
            ResetSnapshot();
        }

        public void Unbind()
        {
            _farm = null;
            ResetSnapshot();
        }

        private void ResetSnapshot()
        {
            _snapshot.Clear();
            _adopted = false;
        }

        public void Tick(Action<SfxId, int> onSfx)
        {
            FarmManager farm = _farm;
            if (farm == null || !farm.IsSpawned || farm.PlotCount <= 0)
            {
                // Despawned or not replicated yet: drop the snapshot so the next full state is adopted silently.
                if (_adopted || _snapshot.Count > 0)
                {
                    ResetSnapshot();
                }

                return;
            }

            int count = farm.PlotCount;
            if (!_adopted)
            {
                for (int i = 0; i < count; i++)
                {
                    _snapshot[i] = farm.GetPlot(i);
                }

                _adopted = true;
                return;
            }

            for (int i = 0; i < count; i++)
            {
                FarmPlotState current = farm.GetPlot(i);
                if (!_snapshot.TryGetValue(i, out FarmPlotState previous))
                {
                    _snapshot[i] = current; // plot appeared after adopt: record quietly
                    continue;
                }

                if (previous.Equals(current))
                {
                    continue;
                }

                _snapshot[i] = current;
                SfxId sfx = Resolve(previous, current);
                if (sfx != SfxId.None && onSfx != null)
                {
                    onSfx(sfx, i);
                }
            }

            if (_snapshot.Count > count)
            {
                List<int> stale = null;
                foreach (int key in _snapshot.Keys)
                {
                    if (key >= count)
                    {
                        if (stale == null)
                        {
                            stale = new List<int>();
                        }

                        stale.Add(key);
                    }
                }

                if (stale != null)
                {
                    for (int i = 0; i < stale.Count; i++)
                    {
                        _snapshot.Remove(stale[i]);
                    }
                }
            }
        }

        /// <summary>Pure state-transition → sound mapping (Phase A P0 only).</summary>
        public static SfxId Resolve(FarmPlotState previous, FarmPlotState current)
        {
            if (previous.Stage == current.Stage)
            {
                return SfxId.None;
            }

            switch (current.Stage)
            {
                case FarmPlotStage.Seeded:
                    return previous.Stage == FarmPlotStage.Empty ? SfxId.FarmSow : SfxId.None;
                case FarmPlotStage.Watered:
                    return previous.Stage == FarmPlotStage.Seeded ? SfxId.FarmWater : SfxId.None;
                case FarmPlotStage.Grown:
                    if (previous.Stage != FarmPlotStage.Watered)
                    {
                        return SfxId.None;
                    }

                    return current.Fertilized ? SfxId.FarmFertilize : SfxId.FarmGrowDawn;
                case FarmPlotStage.Empty:
                    return previous.Stage == FarmPlotStage.Grown ? SfxId.FarmHarvest : SfxId.None;
                default:
                    return SfxId.None;
            }
        }
    }
}
