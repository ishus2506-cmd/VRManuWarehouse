using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Quest hand/controller interaction for the lightweight goods-to-person SKU task.
/// Grip picks the SKU, trigger simulates a wearable ring-scan confirmation, and
/// release places it only when the hand is over the matching cell's order tote.
/// The trigger is a test input; a physical ring-scanner SDK is not integrated.
/// </summary>
[DisallowMultipleComponent]
public sealed class XRHandBoxGrab : MonoBehaviour
{
    [Header("Tracked hand input")]
    public XRNode handNode = XRNode.RightHand;
    public Transform handVisual;
    [Min(.05f)] public float grabRadius = .16f;
    public LayerMask grabbableMask = ~0;
    public OCRAActionRecorder recorder;
    public OCRAWorkCycleRecorder cycleRecorder;

    [Header("Placement")]
    [Min(.2f)] public float destinationReleaseRadius = .85f;
    [Min(.1f)] public float trackingFollowSharpness = 24f;

    InputDevice device;
    OCRABox held;
    Rigidbody heldBody;
    Vector3 localHoldOffset;
    Quaternion localHoldRotation;
    bool wasGripPressed;
    bool wasScanPressed;
    bool scanConfirmed;

    void Awake()
    {
        if (handVisual == null) handVisual = transform;
        if (recorder == null) recorder = FindFirstObjectByType<OCRAActionRecorder>();
        if (cycleRecorder == null) cycleRecorder = FindFirstObjectByType<OCRAWorkCycleRecorder>();
    }

    void Update()
    {
        if (!device.isValid)
            device = InputDevices.GetDeviceAtXRNode(handNode);

        if (!device.isValid) return;

        bool gripPressed = device.TryGetFeatureValue(CommonUsages.gripButton, out bool grip) && grip;
        bool scanPressed = device.TryGetFeatureValue(CommonUsages.triggerButton, out bool trigger) && trigger;

        if (gripPressed && !wasGripPressed && held == null)
            TryGrab();

        if (held != null && scanPressed && !wasScanPressed && !scanConfirmed)
            ConfirmRingScan();

        if (!gripPressed && wasGripPressed && held != null)
            ReleaseOrReturnToSource();

        wasGripPressed = gripPressed;
        wasScanPressed = scanPressed;
    }

    void FixedUpdate()
    {
        if (held == null || heldBody == null || handVisual == null) return;

        Vector3 targetPosition = handVisual.TransformPoint(localHoldOffset);
        Quaternion targetRotation = handVisual.rotation * localHoldRotation;
        float blend = 1f - Mathf.Exp(-trackingFollowSharpness * Time.fixedDeltaTime);
        Vector3 nextPosition = Vector3.Lerp(heldBody.position, targetPosition, blend);
        Quaternion nextRotation = Quaternion.Slerp(heldBody.rotation, targetRotation, blend);
        heldBody.MovePosition(nextPosition);
        heldBody.MoveRotation(nextRotation);
    }

    void TryGrab()
    {
        if (handVisual == null) return;
        Collider[] hits = Physics.OverlapSphere(handVisual.position, grabRadius, grabbableMask,
            QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        OCRABox candidate = null;

        foreach (Collider hit in hits)
        {
            OCRABox box = hit.GetComponentInParent<OCRABox>();
            if (box == null || box.held) continue;
            float distance = (box.transform.position - handVisual.position).sqrMagnitude;
            if (distance < best) { best = distance; candidate = box; }
        }
        if (candidate == null) return;

        heldBody = candidate.GetComponent<Rigidbody>();
        if (heldBody == null) return;

        held = candidate;
        held.held = true;
        scanConfirmed = false;
        heldBody.linearVelocity = Vector3.zero;
        heldBody.angularVelocity = Vector3.zero;
        heldBody.interpolation = RigidbodyInterpolation.Interpolate;
        heldBody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        heldBody.isKinematic = true;
        localHoldOffset = handVisual.InverseTransformPoint(held.transform.position);
        localHoldRotation = Quaternion.Inverse(handVisual.rotation) * held.transform.rotation;

        cycleRecorder?.RegisterPickStart(held);
        cycleRecorder?.RegisterPhase("BILATERAL_GRIP_ESTABLISHED");
        recorder?.BeginPick(held);
    }

    void ConfirmRingScan()
    {
        scanConfirmed = true;
        cycleRecorder?.RegisterPhase("RING_SCAN_CONFIRM");
        Debug.Log("[OCRA XR] Simulated wearable ring-scan confirmation. Connect the real scanner SDK for hardware trials.", this);
    }

    void ReleaseOrReturnToSource()
    {
        if (held == null || heldBody == null) return;

        Transform destination = FindSiblingTote("Outfeed tote");
        bool destinationReady = scanConfirmed && destination != null &&
            HorizontalDistance(handVisual.position, destination.position) <= destinationReleaseRadius;

        if (destinationReady)
        {
            PlaceIntoTote(destination);
            cycleRecorder?.RegisterPhase("PLACE_AND_RELEASE");
            cycleRecorder?.RegisterPlaceComplete(held);
            recorder?.EndPlace(held);
        }
        else
        {
            Transform source = FindSiblingTote("Infeed tote");
            if (source != null) PlaceIntoTote(source);
            cycleRecorder?.RegisterPickCancelled(scanConfirmed
                ? "RETURN_TO_SOURCE_NOT_OVER_DESTINATION"
                : "RETURN_TO_SOURCE_SCAN_NOT_CONFIRMED");
            recorder?.CancelPick(held);
        }

        held.held = false;
        held = null;
        heldBody = null;
        scanConfirmed = false;
    }

    void PlaceIntoTote(Transform tote)
    {
        Bounds bounds = GetHeldBounds();
        Vector3 slot = tote.TransformPoint(held.outputToteLocalOffset);
        float topOfToteFloor = tote.position.y - tote.lossyScale.y * .5f + .04f;
        Vector3 target = new Vector3(slot.x,
            topOfToteFloor + bounds.extents.y + .008f, slot.z);

        heldBody.position = target;
        heldBody.rotation = Quaternion.Euler(0f, held.transform.eulerAngles.y, 0f);
        held.transform.SetPositionAndRotation(target, heldBody.rotation);
        heldBody.linearVelocity = Vector3.zero;
        heldBody.angularVelocity = Vector3.zero;
        heldBody.isKinematic = false;
        heldBody.useGravity = true;
        heldBody.WakeUp();
    }

    Transform FindSiblingTote(string toteName)
    {
        if (held == null || held.transform.parent == null) return null;
        foreach (Transform child in held.transform.parent)
            if (child != null && child.name == toteName) return child;
        return null;
    }

    Bounds GetHeldBounds()
    {
        Collider collider = held != null ? held.GetComponent<Collider>() : null;
        return collider != null ? collider.bounds : new Bounds(held.transform.position, new Vector3(.16f,.10f,.12f));
    }

    static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f; b.y = 0f;
        return Vector3.Distance(a, b);
    }
}
