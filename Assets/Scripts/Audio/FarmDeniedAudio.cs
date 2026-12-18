using UnityEngine;
using UnityEngine.InputSystem;

namespace ChromaDemo
{
    /// <summary>
    /// Local-only FARM_Denied feedback (SoundDesignDoc §4 C, Phase B): when the player presses the
    /// interact key while looking at a farm plot whose action is blocked (no seeds, no fertilizer,
    /// farm closed at night), play the muted double-thud. Lives next to FarmInteractor and is
    /// attached at runtime by AudioBootstrap, so FarmInteractor.cs stays untouched.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FarmDeniedAudio : MonoBehaviour
    {
        [SerializeField] private FarmInteractor interactor;

        private InputAction _interactAction;

        public FarmInteractor Interactor => interactor;

        private void Awake()
        {
            if (interactor == null)
            {
                interactor = GetComponent<FarmInteractor>();
            }

            _interactAction = new InputAction("FarmDeniedInteract", InputActionType.Button, "<Keyboard>/e");
        }

        private void OnEnable()
        {
            if (_interactAction != null)
            {
                _interactAction.Enable();
            }
        }

        private void OnDisable()
        {
            if (_interactAction != null)
            {
                _interactAction.Disable();
            }
        }

        private void OnDestroy()
        {
            if (_interactAction != null)
            {
                _interactAction.Dispose();
                _interactAction = null;
            }
        }

        private void Update()
        {
            if (interactor == null || !interactor.isActiveAndEnabled || _interactAction == null)
            {
                return;
            }

            if (!_interactAction.WasPressedThisFrame())
            {
                return;
            }

            if (!interactor.CursorAllowsInteraction)
            {
                return;
            }

            TryPlayDenied(interactor.CurrentPrompt);
        }

        /// <summary>Plays FARM_Denied when the prompt targets a plot but the action is blocked.</summary>
        public bool TryPlayDenied(FarmPrompt prompt)
        {
            if (!ShouldPlayDenied(prompt))
            {
                return false;
            }

            Sfx.Play2D(SfxId.FarmDenied);
            return true;
        }

        public static bool ShouldPlayDenied(FarmPrompt prompt)
        {
            return prompt.HasTarget && !prompt.IsActionable;
        }
    }
}
