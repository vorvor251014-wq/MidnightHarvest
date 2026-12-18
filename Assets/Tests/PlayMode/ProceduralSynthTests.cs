using NUnit.Framework;
using UnityEngine;

namespace ChromaDemo.Tests
{
    public class ProceduralSynthTests
    {
        private static readonly SfxId[] AudioIds =
        {
            SfxId.AmbDayBed,
            SfxId.AmbNightBed,
            SfxId.AmbDungeonBed,
            SfxId.AmbDungeonDeep,
            SfxId.FarmSow,
            SfxId.FarmWater,
            SfxId.FarmFertilize,
            SfxId.FarmHarvest,
            SfxId.FarmGrowDawn,
            SfxId.FarmDenied,
            SfxId.PlayerFootstepWalk,
            SfxId.PlayerFootstepSprint,
            SfxId.PlayerJump,
            SfxId.PlayerLand,
            SfxId.UiClick,
            SfxId.UiHover,
            SfxId.UiConfirm,
            SfxId.UiBack,
            SfxId.UiError,
            SfxId.UiPanelOpen,
            SfxId.UiPanelClose,
            SfxId.UiNotification,
            SfxId.TimeWarning60,
            SfxId.TimeWarning30,
            SfxId.TimeCountdownTick,
            SfxId.TimeDayToNightSwell,
            SfxId.TimeNewDaySting,
            SfxId.DngStairsDescend,
            SfxId.DngStairsAscend,
            SfxId.DngExitWhoosh,
            SfxId.DngRelicPickup,
            SfxId.CombatSwing,
            SfxId.CombatHit,
        };

        [TearDown]
        public void TearDown()
        {
            ProceduralSynth.ClearCache();
        }

        private static float ExpectedSeconds(SfxId id)
        {
            switch (id)
            {
                case SfxId.AmbDayBed:
                    return ProceduralSfxTable.AmbDayDurationSeconds;
                case SfxId.AmbNightBed:
                    return ProceduralSfxTable.AmbNightDurationSeconds;
                case SfxId.AmbDungeonBed:
                    return ProceduralSfxTable.AmbDungeonBedDurationSeconds;
                case SfxId.AmbDungeonDeep:
                    return ProceduralSfxTable.AmbDungeonDeepDurationSeconds;
                case SfxId.DngStairsDescend:
                    return ProceduralSfxTable.DngStairsDescendDurationSeconds;
                case SfxId.DngStairsAscend:
                    return ProceduralSfxTable.DngStairsAscendDurationSeconds;
                case SfxId.DngExitWhoosh:
                    return ProceduralSfxTable.DngExitWhooshDurationSeconds;
                case SfxId.DngRelicPickup:
                    return ProceduralSfxTable.DngRelicPickupDurationSeconds;
                case SfxId.CombatSwing:
                    return ProceduralSfxTable.CombatSwingDurationSeconds;
                case SfxId.CombatHit:
                    return ProceduralSfxTable.CombatHitDurationSeconds;
                case SfxId.FarmSow:
                    return ProceduralSfxTable.FarmSowDurationSeconds;
                case SfxId.FarmWater:
                    return ProceduralSfxTable.FarmWaterDurationSeconds;
                case SfxId.FarmFertilize:
                    return ProceduralSfxTable.FarmFertilizeDurationSeconds;
                case SfxId.FarmHarvest:
                    return ProceduralSfxTable.FarmHarvestDurationSeconds;
                case SfxId.FarmGrowDawn:
                    return ProceduralSfxTable.FarmGrowDawnDurationSeconds;
                case SfxId.FarmDenied:
                    return ProceduralSfxTable.FarmDeniedDurationSeconds;
                case SfxId.PlayerFootstepWalk:
                case SfxId.PlayerFootstepSprint:
                    return ProceduralSfxTable.FootstepDurationSeconds;
                case SfxId.PlayerJump:
                    return ProceduralSfxTable.PlayerJumpDurationSeconds;
                case SfxId.PlayerLand:
                    return ProceduralSfxTable.PlayerLandDurationSeconds;
                case SfxId.UiClick:
                    return ProceduralSfxTable.UiClickDurationSeconds;
                case SfxId.UiHover:
                    return ProceduralSfxTable.UiHoverDurationSeconds;
                case SfxId.UiConfirm:
                    return ProceduralSfxTable.UiConfirmDurationSeconds;
                case SfxId.UiBack:
                    return ProceduralSfxTable.UiBackDurationSeconds;
                case SfxId.UiError:
                    return ProceduralSfxTable.UiErrorDurationSeconds;
                case SfxId.UiPanelOpen:
                    return ProceduralSfxTable.UiPanelOpenDurationSeconds;
                case SfxId.UiPanelClose:
                    return ProceduralSfxTable.UiPanelCloseDurationSeconds;
                case SfxId.UiNotification:
                    return ProceduralSfxTable.UiNotificationDurationSeconds;
                case SfxId.TimeWarning60:
                    return ProceduralSfxTable.TimeWarning60DurationSeconds;
                case SfxId.TimeWarning30:
                    return ProceduralSfxTable.TimeWarning30DurationSeconds;
                case SfxId.TimeCountdownTick:
                    return ProceduralSfxTable.TimeCountdownTickDurationSeconds;
                case SfxId.TimeDayToNightSwell:
                    return ProceduralSfxTable.TimeDayToNightSwellDurationSeconds;
                case SfxId.TimeNewDaySting:
                    return ProceduralSfxTable.TimeNewDayStingDurationSeconds;
                default:
                    return 0f;
            }
        }

        private static bool ArraysEqual(float[] a, float[] b)
        {
            if (a == null || b == null || a.Length != b.Length)
            {
                return false;
            }

            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }

            return true;
        }

        [TestCase(SfxId.AmbDayBed)]
        [TestCase(SfxId.AmbNightBed)]
        [TestCase(SfxId.AmbDungeonBed)]
        [TestCase(SfxId.AmbDungeonDeep)]
        [TestCase(SfxId.FarmSow)]
        [TestCase(SfxId.FarmWater)]
        [TestCase(SfxId.FarmFertilize)]
        [TestCase(SfxId.FarmHarvest)]
        [TestCase(SfxId.FarmGrowDawn)]
        [TestCase(SfxId.FarmDenied)]
        [TestCase(SfxId.PlayerFootstepWalk)]
        [TestCase(SfxId.PlayerFootstepSprint)]
        [TestCase(SfxId.PlayerJump)]
        [TestCase(SfxId.PlayerLand)]
        [TestCase(SfxId.UiClick)]
        [TestCase(SfxId.UiHover)]
        [TestCase(SfxId.UiConfirm)]
        [TestCase(SfxId.UiBack)]
        [TestCase(SfxId.UiError)]
        [TestCase(SfxId.UiPanelOpen)]
        [TestCase(SfxId.UiPanelClose)]
        [TestCase(SfxId.UiNotification)]
        [TestCase(SfxId.TimeWarning60)]
        [TestCase(SfxId.TimeWarning30)]
        [TestCase(SfxId.TimeCountdownTick)]
        [TestCase(SfxId.TimeDayToNightSwell)]
        [TestCase(SfxId.TimeNewDaySting)]
        [TestCase(SfxId.DngStairsDescend)]
        [TestCase(SfxId.DngStairsAscend)]
        [TestCase(SfxId.DngExitWhoosh)]
        [TestCase(SfxId.DngRelicPickup)]
        [TestCase(SfxId.CombatSwing)]
        [TestCase(SfxId.CombatHit)]
        public void Render_Sound_IsFiniteAudibleUnclipped_AndEndsClean(SfxId id)
        {
            float[] data = ProceduralSynth.Render(id, 0);
            Assert.IsNotNull(data, id.ToString());
            Assert.AreEqual(ProceduralSynth.SecondsToSamples(ExpectedSeconds(id)), data.Length, id + " length");

            float peak = ProceduralSynth.PeakOf(data);
            Assert.Greater(peak, 0.05f, id + " must be audible.");
            Assert.LessOrEqual(peak, 1f, id + " must not clip.");

            for (int i = 0; i < data.Length; i++)
            {
                Assert.IsFalse(float.IsNaN(data[i]) || float.IsInfinity(data[i]), id + " has NaN/Inf at sample " + i);
            }

            Assert.Less(Mathf.Abs(data[0]), 0.02f, id + " must start near silence (no click).");
            Assert.Less(Mathf.Abs(data[data.Length - 1]), 0.02f, id + " must end near silence (no click).");
        }

        [TestCase(SfxId.AmbDayBed)]
        [TestCase(SfxId.AmbNightBed)]
        [TestCase(SfxId.AmbDungeonBed)]
        [TestCase(SfxId.AmbDungeonDeep)]
        [TestCase(SfxId.FarmSow)]
        [TestCase(SfxId.FarmWater)]
        [TestCase(SfxId.FarmFertilize)]
        [TestCase(SfxId.FarmHarvest)]
        [TestCase(SfxId.FarmGrowDawn)]
        [TestCase(SfxId.FarmDenied)]
        [TestCase(SfxId.PlayerFootstepWalk)]
        [TestCase(SfxId.PlayerFootstepSprint)]
        [TestCase(SfxId.PlayerJump)]
        [TestCase(SfxId.PlayerLand)]
        [TestCase(SfxId.UiClick)]
        [TestCase(SfxId.UiHover)]
        [TestCase(SfxId.UiConfirm)]
        [TestCase(SfxId.UiBack)]
        [TestCase(SfxId.UiError)]
        [TestCase(SfxId.UiPanelOpen)]
        [TestCase(SfxId.UiPanelClose)]
        [TestCase(SfxId.UiNotification)]
        [TestCase(SfxId.TimeWarning60)]
        [TestCase(SfxId.TimeWarning30)]
        [TestCase(SfxId.TimeCountdownTick)]
        [TestCase(SfxId.TimeDayToNightSwell)]
        [TestCase(SfxId.TimeNewDaySting)]
        [TestCase(SfxId.DngStairsDescend)]
        [TestCase(SfxId.DngStairsAscend)]
        [TestCase(SfxId.DngExitWhoosh)]
        [TestCase(SfxId.DngRelicPickup)]
        [TestCase(SfxId.CombatSwing)]
        [TestCase(SfxId.CombatHit)]
        public void Render_VariantsDiffer_WhenDefHasMultipleVariants(SfxId id)
        {
            if (SfxDefs.Get(id).Variants <= 1)
            {
                Assert.Pass(id + " is single-variant.");
            }

            float[] first = ProceduralSynth.Render(id, 0);
            float[] second = ProceduralSynth.Render(id, 1);
            Assert.IsFalse(ArraysEqual(first, second), id + " variant 0 and 1 must differ.");
            Assert.AreEqual(first.Length, second.Length, id + " variants must keep the same length.");
        }

        [Test]
        public void Render_IsDeterministic_ForSameIdAndVariant()
        {
            float[] a = ProceduralSynth.Render(SfxId.FarmWater, 0);
            ProceduralSynth.ClearCache();
            float[] b = ProceduralSynth.Render(SfxId.FarmWater, 0);
            Assert.IsTrue(ArraysEqual(a, b), "Same (SfxId, variant) must render identical samples.");
        }

        [Test]
        public void GetClip_CreatesMono44kClip_WithExpectedLength_AndCachesIt()
        {
            AudioClip clip = ProceduralSynth.GetClip(SfxId.FarmWater, 0);
            Assert.IsNotNull(clip);
            Assert.AreEqual(1, clip.channels);
            Assert.AreEqual(ProceduralSynth.SampleRate, clip.frequency);
            Assert.AreEqual(ProceduralSfxTable.FarmWaterDurationSeconds, clip.length, 0.02f);
            Assert.AreSame(clip, ProceduralSynth.GetClip(SfxId.FarmWater, 0), "Clip must be cached.");
            Assert.AreSame(clip, ProceduralSynth.GetClip(SfxId.FarmWater, SfxDefs.Get(SfxId.FarmWater).Variants),
                "Variant index must wrap around the defined variant count.");
        }

        [Test]
        public void AmbienceClips_AreLoopLengths_AndQuieterThanOneShots()
        {
            float[] day = ProceduralSynth.Render(SfxId.AmbDayBed, 0);
            float[] night = ProceduralSynth.Render(SfxId.AmbNightBed, 0);
            Assert.AreEqual(ProceduralSynth.SecondsToSamples(ProceduralSfxTable.AmbDayDurationSeconds), day.Length);
            Assert.AreEqual(ProceduralSynth.SecondsToSamples(ProceduralSfxTable.AmbNightDurationSeconds), night.Length);
            Assert.LessOrEqual(ProceduralSynth.PeakOf(day), 0.56f);
            Assert.LessOrEqual(ProceduralSynth.PeakOf(night), 0.51f);
        }

        [Test]
        public void Defs_CoverEveryId_WithSaneDefaults()
        {
            foreach (SfxId id in AudioIds)
            {
                SfxDef def = SfxDefs.Get(id);
                Assert.AreEqual(id, def.Id, id + " def id mismatch.");
                Assert.GreaterOrEqual(def.Variants, 1, id + " variants");
                Assert.GreaterOrEqual(def.MaxConcurrent, 1, id + " max concurrent");
                Assert.Greater(def.LinearVolume, 0f, id + " linear volume");
            }

            Assert.IsTrue(SfxDefs.Get(SfxId.AmbDayBed).Loop, "Day bed is a loop owned by AudioDirector.");
            Assert.IsTrue(SfxDefs.Get(SfxId.AmbNightBed).Loop, "Night bed is a loop owned by AudioDirector.");
            Assert.IsTrue(SfxDefs.Get(SfxId.AmbDungeonDeep).Loop, "Dungeon depth layer is a loop owned by AudioDirector.");
            Assert.IsTrue(SfxDefs.Get(SfxId.AmbDungeonBed).Loop, "Dungeon bed is a loop owned by AudioDirector.");
            Assert.AreEqual(SfxGroup.Ambience, SfxDefs.Get(SfxId.AmbDungeonDeep).Group);
            Assert.AreEqual(SfxGroup.Ambience, SfxDefs.Get(SfxId.AmbDungeonBed).Group);
            Assert.AreEqual(SfxGroup.Sfx, SfxDefs.Get(SfxId.DngStairsDescend).Group);
            Assert.AreEqual(SfxGroup.Sfx, SfxDefs.Get(SfxId.DngStairsAscend).Group);
            Assert.AreEqual(SfxGroup.Sfx, SfxDefs.Get(SfxId.DngExitWhoosh).Group);
            Assert.AreEqual(SfxGroup.Sfx, SfxDefs.Get(SfxId.DngRelicPickup).Group);
            Assert.AreEqual(SfxGroup.Sfx, SfxDefs.Get(SfxId.CombatSwing).Group);
            Assert.AreEqual(SfxGroup.Sfx, SfxDefs.Get(SfxId.CombatHit).Group);
            Assert.AreEqual(SfxGroup.Ui, SfxDefs.Get(SfxId.UiClick).Group);
            Assert.AreEqual(SfxGroup.Sfx, SfxDefs.Get(SfxId.FarmSow).Group);
            Assert.AreEqual(SfxGroup.Sfx, SfxDefs.Get(SfxId.FarmGrowDawn).Group);
            Assert.AreEqual(SfxGroup.Sfx, SfxDefs.Get(SfxId.FarmDenied).Group);
            Assert.AreEqual(SfxGroup.Ambience, SfxDefs.Get(SfxId.AmbNightBed).Group);

            SfxId[] uiIds = { SfxId.UiClick, SfxId.UiHover, SfxId.UiConfirm, SfxId.UiBack, SfxId.UiError, SfxId.UiPanelOpen, SfxId.UiPanelClose, SfxId.UiNotification };
            foreach (SfxId uiId in uiIds)
            {
                Assert.AreEqual(SfxGroup.Ui, SfxDefs.Get(uiId).Group, uiId + " must live on the UI bus group.");
            }
        }

        [Test]
        public void Render_UnknownId_ReturnsShortSilence()
        {
            float[] data = ProceduralSynth.Render(SfxId.None, 0);
            Assert.IsNotNull(data);
            Assert.Greater(data.Length, 0);
            Assert.AreEqual(0f, ProceduralSynth.PeakOf(data), 0.0001f);
        }
    }
}
