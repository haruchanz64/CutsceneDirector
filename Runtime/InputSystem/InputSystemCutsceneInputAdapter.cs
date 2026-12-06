using CutsceneDirector.Runtime.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CutsceneDirector.InputSystemBridge
{
    /// <summary>
    /// Optional Unity Input System adapter implementing <see cref="ICutsceneInputProvider"/> for hold-to-skip,
    /// fast-forward, and subtitle/signal advance controls.
    /// </summary>
    public sealed class InputSystemCutsceneInputAdapter : MonoBehaviour, ICutsceneInputProvider
    {
        [Header("Optional InputActionReferences (Uses fallback bindings if empty)")]
        [SerializeField] private InputActionReference skipAction;
        [SerializeField] private InputActionReference fastForwardAction;
        [SerializeField] private InputActionReference advanceAction;

        [Header("Default Fallback Bindings")]
        [SerializeField] private string fallbackSkipBinding = "<Keyboard>/escape";
        [SerializeField] private string fallbackFastForwardBinding = "<Keyboard>/tab";
        [SerializeField] private string fallbackAdvanceBinding = "<Keyboard>/space";

        private InputAction _runtimeSkip;
        private InputAction _runtimeFastForward;
        private InputAction _runtimeAdvance;

        private InputAction EffectiveSkip => skipAction != null ? skipAction.action : _runtimeSkip;
        private InputAction EffectiveFastForward => fastForwardAction != null ? fastForwardAction.action : _runtimeFastForward;
        private InputAction EffectiveAdvance => advanceAction != null ? advanceAction.action : _runtimeAdvance;

        public bool IsSkipHeld => EffectiveSkip != null && EffectiveSkip.IsPressed();
        public bool WasSkipPressedThisFrame => EffectiveSkip != null && EffectiveSkip.WasPressedThisFrame();
        public bool IsFastForwardHeld => EffectiveFastForward != null && EffectiveFastForward.IsPressed();
        public bool WasAdvancePressedThisFrame => EffectiveAdvance != null && EffectiveAdvance.WasPressedThisFrame();

        private void OnEnable()
        {
            if (skipAction != null && skipAction.action != null)
            {
                skipAction.action.Enable();
            }
            else if (!string.IsNullOrWhiteSpace(fallbackSkipBinding))
            {
                _runtimeSkip = new InputAction("CutsceneSkip", InputActionType.Button, fallbackSkipBinding);
                _runtimeSkip.Enable();
            }

            if (fastForwardAction != null && fastForwardAction.action != null)
            {
                fastForwardAction.action.Enable();
            }
            else if (!string.IsNullOrWhiteSpace(fallbackFastForwardBinding))
            {
                _runtimeFastForward = new InputAction("CutsceneFastForward", InputActionType.Button, fallbackFastForwardBinding);
                _runtimeFastForward.Enable();
            }

            if (advanceAction != null && advanceAction.action != null)
            {
                advanceAction.action.Enable();
            }
            else if (!string.IsNullOrWhiteSpace(fallbackAdvanceBinding))
            {
                _runtimeAdvance = new InputAction("CutsceneAdvance", InputActionType.Button, fallbackAdvanceBinding);
                _runtimeAdvance.Enable();
            }
        }

        private void OnDisable()
        {
            _runtimeSkip?.Disable();
            _runtimeSkip?.Dispose();
            _runtimeSkip = null;

            _runtimeFastForward?.Disable();
            _runtimeFastForward?.Dispose();
            _runtimeFastForward = null;

            _runtimeAdvance?.Disable();
            _runtimeAdvance?.Dispose();
            _runtimeAdvance = null;
        }
    }
}
