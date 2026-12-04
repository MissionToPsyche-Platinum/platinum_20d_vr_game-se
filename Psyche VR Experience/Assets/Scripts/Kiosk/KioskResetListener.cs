using UnityEngine;
using PsycheVR.Modes;
using PsycheVR.UI;

namespace PsycheVR.Kiosk
{
    /// <summary>
    /// The helper's reset: on the left controller grip, trigger and Y, on the right grip, trigger and a
    /// thumbstick click, all six held together, from any state. The old grips + A/X hold was too easy
    /// for a visitor holding two props to fall into; this one needs a deliberate hand shape on each
    /// controller, and nothing in Event mode uses Y or the stick click. After
    /// <see cref="indicatorDelaySeconds"/> the shared <see cref="HoldRingHud"/> appears mid-view and fills;
    /// completing the hold reloads the master scene, which resets every object: back to the Story / Event
    /// select screen in a build that opens on it, otherwise straight back into Event mode. In the Event kiosk
    /// release build the first completed hold also arms kiosk mode (<see cref="KioskArming"/>).
    ///
    /// Ticks on unscaled time so it works while the game is paused. F9 in the editor.
    /// </summary>
    public sealed class KioskResetListener : MonoBehaviour
    {
        private const string LogPrefix = "[KioskResetListener]";
        private const string GripControl = "/gripPressed";
        private const string TriggerControl = "/triggerPressed";
        private const string SecondaryButtonControl = "/secondaryButton";      // Y on the left controller
        private const string ThumbstickClickControl = "/{Primary2DAxisClick}";
        private const string EditorFallbackControl = "<Keyboard>/f9";

        // The kiosk mode notice uses the hand-over card's look at the session's distances and timings.
        private const float NoticeDistance = 1.35f;
        private const float NoticeFadeSeconds = 1f;
        private const float NoticeHoldSeconds = 4f;
        private const float NoticeMarginSeconds = 0.25f;   // the guide appears just after the card has gone

        private static readonly string[] Controls =
        {
            ControllerHoldCombo.LeftHand + GripControl,
            ControllerHoldCombo.LeftHand + TriggerControl,
            ControllerHoldCombo.LeftHand + SecondaryButtonControl,
            ControllerHoldCombo.RightHand + GripControl,
            ControllerHoldCombo.RightHand + TriggerControl,
            ControllerHoldCombo.RightHand + ThumbstickClickControl
        };

        [Tooltip("Seconds the combo (left grip + trigger + Y, right grip + trigger + stick click) must be held before the room resets. F9 in the editor.")]
        [Min(0.5f)]
        [SerializeField] private float holdSeconds = 4f;

        [Tooltip("Seconds into the hold before the progress ring appears mid-view. A brief accidental press shows nothing.")]
        [Min(0f)]
        [SerializeField] private float indicatorDelaySeconds = 1f;

        [Tooltip("Headset camera the ring locks to. Unset: Camera.main.")]
        [SerializeField] private Transform cameraTransform;

        private ControllerHoldCombo _combo;
        private HoldRingHud _ring;
        private bool _ready;

        // Built in OnEnable and disposed in OnDisable, unlike KioskSession, because this
        // listener has no Start-time lookups and must simply follow the object's active state.
        private void OnEnable()
        {
            _ready = false;
            _combo = new ControllerHoldCombo("Kiosk Reset", Controls, EditorFallbackControl, holdSeconds, indicatorDelaySeconds);
            _combo.Completed += ResetRoom;
            _combo.Enable();
        }

        private void OnDisable()
        {
            if (_ring != null)
                _ring.Report(this, false, 0f);

            if (_combo == null)
                return;

            _combo.Completed -= ResetRoom;
            _combo.Dispose();
            _combo = null;
        }

        private void Update()
        {
            if (_combo == null)
                return;

            // Arm only after a frame with the combo released, so a helper still holding it
            // through the reload does not trigger a second reload 3 s later.
            if (!_ready)
            {
                _ready = !_combo.IsHeld;
                return;
            }

            // Unscaled: the reset must work while the pause menu has the game frozen.
            _combo.Tick(Time.unscaledDeltaTime);
            ShowRing();
        }

        private void ShowRing()
        {
            if (_ring == null)
            {
                if (cameraTransform == null && Camera.main != null)
                    cameraTransform = Camera.main.transform;
                _ring = HoldRingHud.For(cameraTransform);
                if (_ring == null)
                    return;
            }
            _ring.Report(this, _combo.IndicatorVisible, _combo.Progress);
        }

        private void ResetRoom()
        {
            GameMode target = GameModeManager.EventResetTarget;
            Debug.Log($"{LogPrefix} Reset combo held {holdSeconds:0.#}s; reloading into {target}.", this);
            if (GameModeManager.KioskArmingBuild && KioskArming.Arm())
                Debug.Log($"{LogPrefix} Kiosk mode armed; every session now ends with the hand-over message.", this);
            GameModeManager.SwitchTo(target);
        }

        private bool _showNotice;

        /// <summary>
        /// Claims the pending notice in Awake, before any Start runs, so the controller guide and the session
        /// already know to wait for it when they start.
        /// </summary>
        private void Awake()
        {
            if (!GameModeManager.KioskArmingBuild || !KioskArming.TakePendingNotice())
                return;

            _showNotice = true;
            KioskArming.NoticeShownFor(NoticeFadeSeconds * 2f + NoticeHoldSeconds + NoticeMarginSeconds);
        }

        /// <summary>
        /// In the Event kiosk release build, shows "Kiosk mode activated" once, in the first room after the
        /// hold that armed kiosk mode. The notice is queued before the reload because the reload destroys
        /// anything shown before it.
        /// </summary>
        private void Start()
        {
            if (!_showNotice)
                return;

            if (cameraTransform == null && Camera.main != null)
                cameraTransform = Camera.main.transform;
            if (cameraTransform == null)
            {
                KioskArming.NoticeShownFor(0f);
                Debug.LogError($"{LogPrefix} No camera for the kiosk mode notice.", this);
                return;
            }

            HandoverMessage.Spawn(cameraTransform, NoticeDistance).ShowNotice(KioskArming.ActivatedText, NoticeFadeSeconds, NoticeHoldSeconds);
            Debug.Log($"{LogPrefix} Showed the kiosk mode notice.", this);
        }
    }
}
