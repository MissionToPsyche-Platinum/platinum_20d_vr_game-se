using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using PsycheVR.Data;

/// <summary>
/// The glass case over a launch button. Selecting it (grip or trigger) swings it open about its back
/// bottom edge until it lies on its back on the desk, and the button is armed as soon as the case has
/// swung clear of it, well before the swing ends.
///
/// The swing is driven here, not by physics. The case sits under a parent with uneven scale, so a
/// rotating child is sheared, and a HingeJoint fought both the hand holding the case and the desk
/// collider: the case bent, sank into the desk, and its angle reading only reached "open" at the very
/// end. For the swing the case is moved under an unscaled pivot at the hinge line, which keeps its
/// shape, and its body stays kinematic and uninterpolated throughout, so nothing can push it into the desk
/// or pull it back toward its last physics pose.
/// </summary>
public class ButtonCaseController : MonoBehaviour, ISessionInteractable
{
    private XRGrabInteractable _grabInteractable;
    private Rigidbody _body;
    private Transform _pivot;
    private bool _isOpen;
    private bool _opening;
    private bool _openAllowed = true;

    [SerializeField] private bool startOpenForTesting = false;
    [SerializeField] ButtonController launchButton;

    [Header("Hinge")]
    [Tooltip("A point on the hinge line, in this object's local space: the back bottom edge of the case.")]
    [SerializeField] private Vector3 hingeAnchor = new Vector3(0.29f, 0.18f, 0f);

    [Tooltip("Direction of the hinge line, in this object's local space.")]
    [SerializeField] private Vector3 hingeAxis = new Vector3(0f, 0f, 1f);

    [Tooltip("Degrees the case swings to when open. 90 lays it flat on its back.")]
    [Range(0f, 120f)]
    [SerializeField] private float openAngle = 90f;

    [Tooltip("Degrees of swing at which the case is clear of the button and the button is armed. Measured in the scene: clear from the player's side at 40, from straight above at 70.")]
    [Range(0f, 120f)]
    [SerializeField] private float buttonClearAngle = 50f;

    [Tooltip("Seconds the swing takes.")]
    [Min(0.05f)]
    [SerializeField] private float swingSeconds = 0.6f;

    /// <summary>Degrees the case has swung from shut. 0 until it is opened.</summary>
    public float CurrentAngle { get; private set; }

    /// <summary>Degrees of swing at which the button is armed.</summary>
    public float ButtonClearAngle => buttonClearAngle;

    /// <summary>Degrees the case rests at when open.</summary>
    public float OpenAngle => openAngle;

    /// <summary>True once the case has swung clear of the button; it stays true from then on.</summary>
    public bool GetIsOpen()
    {
        return _isOpen;
    }

    public void SetIsOpen(bool value) => _isOpen = value;

    /// <summary>Whether the player can open the case right now. True unless Story mode holds it shut.</summary>
    public bool OpenAllowed => _openAllowed;

    /// <summary>
    /// Story mode holds the case shut until the real launch. While not allowed the case cannot be selected.
    /// Its body is always kinematic, so a hand cannot push it open either. No effect once the case is opening.
    /// </summary>
    public void SetOpenAllowed(bool allowed)
    {
        _openAllowed = allowed;
        if (GetIsOpen() || _opening)
            return;

        if (_grabInteractable == null)
            _grabInteractable = GetComponent<XRGrabInteractable>();
        if (_grabInteractable != null)
        {
            if (!allowed && _grabInteractable.isSelected && _grabInteractable.interactionManager != null)
                _grabInteractable.interactionManager.CancelInteractableSelection(
                    (IXRSelectInteractable)_grabInteractable);
            _grabInteractable.enabled = allowed;
        }
    }

    /// <summary>
    /// Wired to this object's XRGrabInteractable Select Entered event: selecting the case opens it.
    /// The hand is released on the next frame, so the case is never carried; it only swings on its hinge.
    /// </summary>
    public void OpenOnInteract()
    {
        if (GetIsOpen() || _opening || !_openAllowed)
            return;

        SessionEvents.Interaction("button_case_opened", this);
        _opening = true;
        StartCoroutine(SwingOpen());
    }

    void Awake()
    {
        _grabInteractable = GetComponent<XRGrabInteractable>();
        _body = GetComponent<Rigidbody>();
        MakeBodyKinematic();
    }

    void Start()
    {
        if (startOpenForTesting)
            UnlockCaseForTesting();
    }

    private void MakeBodyKinematic()
    {
        if (_body == null)
            return;
        _body.isKinematic = true;
        _body.useGravity = false;
        // Interpolation writes the body's last physics pose back over the transform every frame, which
        // undid about half of each swing step: the case stopped near 45 degrees while CurrentAngle read 90.
        _body.interpolation = RigidbodyInterpolation.None;
    }

    /// <summary>
    /// World position of the case's local point <paramref name="local"/> after a swing of
    /// <paramref name="angle"/> degrees, without moving anything. Tests and editor checks use it to
    /// prove the case stays above the desk through the whole swing.
    /// </summary>
    public Vector3 SwungPoint(Vector3 local, float angle)
    {
        Vector3 anchor = transform.TransformPoint(hingeAnchor);
        Vector3 axis = transform.TransformDirection(hingeAxis).normalized;
        return anchor + Quaternion.AngleAxis(angle, axis) * (transform.TransformPoint(local) - anchor);
    }

    // Puts the case under an unscaled pivot on the hinge line. Done at the first swing, not in Awake:
    // in Event mode a ModeGate above switches this whole station off, and a case detached before
    // that ran would be left standing on the desk.
    private void AttachPivot()
    {
        if (_pivot != null)
            return;

        var pivotObject = new GameObject(name + " Hinge");
        _pivot = pivotObject.transform;
        _pivot.SetPositionAndRotation(
            transform.TransformPoint(hingeAnchor),
            Quaternion.LookRotation(transform.TransformDirection(hingeAxis).normalized, Vector3.up));
        transform.SetParent(_pivot, true);
    }

    private void SetAngle(float angle)
    {
        AttachPivot();
        // The pivot's forward is the hinge line, so the swing is a roll about it.
        _pivot.localRotation = _pivot.localRotation * Quaternion.AngleAxis(angle - CurrentAngle, Vector3.forward);
        CurrentAngle = angle;

        if (!_isOpen && CurrentAngle >= Mathf.Min(buttonClearAngle, openAngle))
            MarkOpen();
    }

    private IEnumerator SwingOpen()
    {
        // Let the hand go a frame after the select that started this, not inside its callback; the
        // interactable restores the body's settings as it lets go, so kinematic is set after that.
        yield return null;
        ReleaseGrab();
        MakeBodyKinematic();
        for (float t = 0f; t < swingSeconds; t += Time.deltaTime)
        {
            // Ease out: quick off the button, soft onto the desk.
            float k = Mathf.Clamp01(t / swingSeconds);
            SetAngle(openAngle * (1f - (1f - k) * (1f - k)));
            yield return null;
        }
        SetAngle(openAngle);
        _opening = false;
    }

    private void MarkOpen()
    {
        SetIsOpen(true);
        if (launchButton != null)
            launchButton.UnlockButton();
    }

    // Cancels any in-progress selection, then takes the interactable out of
    // play so the case cannot be selected again once it is opening.
    private void ReleaseGrab()
    {
        if (_grabInteractable == null)
            _grabInteractable = GetComponent<XRGrabInteractable>();

        if (_grabInteractable == null)
            return;

        if (_grabInteractable.isSelected && _grabInteractable.interactionManager != null)
            _grabInteractable.interactionManager.CancelInteractableSelection(
                (IXRSelectInteractable)_grabInteractable);

        _grabInteractable.enabled = false;
    }

    private void UnlockCaseForTesting()
    {
        ReleaseGrab();
        MakeBodyKinematic();
        SetAngle(openAngle);
    }
}
