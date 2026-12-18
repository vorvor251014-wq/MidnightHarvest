using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Presentation for one chessboard farm plot. Polls FarmManager for its plot state every frame
    /// and swaps soil/crop materials and crop height; also toggles the art "LockOverlay" child
    /// (dark mossy cover + padlock sign from FarmBoardArtBuilder) while the plot is still locked.
    /// Hosts the plot collider that FarmInteractor raycasts against.
    /// </summary>
    public sealed class FarmPlotView : MonoBehaviour
    {
        public const float SoilTopY = 0.2f;
        public const float CropWidth = 0.35f;
        public const float SeedlingHeight = 0.15f;
        public const float WateredHeight = 0.4f;
        public const float GrownHeight = 0.75f;
        public const string LockOverlayName = "LockOverlay";

        [SerializeField] private int plotIndex;
        [SerializeField] private Renderer soilRenderer;
        [SerializeField] private Renderer cropRenderer;
        [SerializeField] private Material drySoilMaterial;
        [SerializeField] private Material wetSoilMaterial;
        [SerializeField] private Material seedlingMaterial;
        [SerializeField] private Material wateredMaterial;
        [SerializeField] private Material ripeMaterial;
        [SerializeField] private Material fertilizedMaterial;

        private FarmManager _farm;
        private bool _applied;
        private GameObject _lockOverlay;
        private bool _lockOverlaySearched;

        public int PlotIndex => plotIndex;

        public FarmPlotStage AppliedStage { get; private set; }

        public bool AppliedFertilized { get; private set; }

        /// <summary>True while the plot is shown locked (LockOverlay visible, no crop, no farming).</summary>
        public bool AppliedLocked { get; private set; }

        public FarmManager BoundFarm => _farm;

        public bool IsCropVisible => cropRenderer != null && cropRenderer.enabled;

        public bool IsLockOverlayVisible => LockOverlay != null && LockOverlay.activeSelf;

        public Renderer SoilRenderer => soilRenderer;

        public Renderer CropRenderer => cropRenderer;

        private GameObject LockOverlay
        {
            get
            {
                if (!_lockOverlaySearched)
                {
                    _lockOverlaySearched = true;
                    Transform found = transform.Find(LockOverlayName);
                    _lockOverlay = found != null ? found.gameObject : null;
                }

                return _lockOverlay;
            }
        }

        public static float HeightFor(FarmPlotStage stage)
        {
            switch (stage)
            {
                case FarmPlotStage.Seeded:
                    return SeedlingHeight;
                case FarmPlotStage.Watered:
                    return WateredHeight;
                case FarmPlotStage.Grown:
                    return GrownHeight;
                default:
                    return 0f;
            }
        }

        private void Awake()
        {
            ApplyVisual(FarmPlotState.Empty, false);
        }

        private void OnDestroy()
        {
            _farm = null;
        }

        public void Configure(
            int index,
            Renderer soil,
            Renderer crop,
            Material drySoil,
            Material wetSoil,
            Material seedling,
            Material watered,
            Material ripe,
            Material fertilized)
        {
            plotIndex = index;
            soilRenderer = soil;
            cropRenderer = crop;
            drySoilMaterial = drySoil;
            wetSoilMaterial = wetSoil;
            seedlingMaterial = seedling;
            wateredMaterial = watered;
            ripeMaterial = ripe;
            fertilizedMaterial = fertilized;
            _applied = false;
            ApplyVisual(FarmPlotState.Empty, false);
        }

        public void Bind(FarmManager farm)
        {
            _farm = farm;
            ApplyVisual(_farm != null ? _farm.GetPlot(plotIndex) : FarmPlotState.Empty, _farm != null && !_farm.IsPlotUnlocked(plotIndex));
        }

        public void Unbind()
        {
            _farm = null;
            ApplyVisual(FarmPlotState.Empty, false);
        }

        private void Update()
        {
            if (_farm == null)
            {
                return;
            }

            if (!_farm.IsSpawned)
            {
                Unbind();
                return;
            }

            ApplyVisual(_farm.GetPlot(plotIndex), !_farm.IsPlotUnlocked(plotIndex));
        }

        private void ApplyVisual(FarmPlotState state, bool locked)
        {
            if (_applied && AppliedStage == state.Stage && AppliedFertilized == state.Fertilized && AppliedLocked == locked)
            {
                return;
            }

            AppliedStage = state.Stage;
            AppliedFertilized = state.Fertilized;
            AppliedLocked = locked;
            _applied = true;

            GameObject overlay = LockOverlay;
            if (overlay != null && overlay.activeSelf != locked)
            {
                overlay.SetActive(locked);
            }

            bool wet = state.Stage == FarmPlotStage.Watered || state.Stage == FarmPlotStage.Grown;
            if (soilRenderer != null)
            {
                soilRenderer.sharedMaterial = wet ? wetSoilMaterial : drySoilMaterial;
            }

            if (cropRenderer != null)
            {
                bool visible = !locked && state.Stage != FarmPlotStage.Empty;
                cropRenderer.enabled = visible;
                if (visible)
                {
                    float height = HeightFor(state.Stage);
                    cropRenderer.transform.localScale = new Vector3(CropWidth, height, CropWidth);
                    cropRenderer.transform.localPosition = new Vector3(0f, SoilTopY + height * 0.5f, 0f);
                    Material material;
                    if (state.Stage == FarmPlotStage.Seeded)
                    {
                        material = seedlingMaterial;
                    }
                    else if (state.Stage == FarmPlotStage.Watered)
                    {
                        material = wateredMaterial;
                    }
                    else
                    {
                        material = state.Fertilized ? fertilizedMaterial : ripeMaterial;
                    }

                    cropRenderer.sharedMaterial = material;
                }
            }
        }
    }
}
