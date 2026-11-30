using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Hands;

/// <summary>
/// Quest returns interaction with tracked-joint visuals and controller-grip fallback.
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
    XRHandFingerVisual fingerVisual;
    bool wasGradePressed;
    bool wasRepackPressed;
    float inspectionRotationDegrees;
    Quaternion previousHandRotation;
    int nextGradeIndex;
    static readonly string[] Grades = { "A", "B", "C" };

    void Awake()
    {
        if (handVisual == null) handVisual = transform;
        if (recorder == null) recorder = FindFirstObjectByType<OCRAActionRecorder>();
        if (cycleRecorder == null) cycleRecorder = FindFirstObjectByType<OCRAWorkCycleRecorder>();
        fingerVisual = GetComponent<XRHandFingerVisual>();
        if (fingerVisual == null) fingerVisual = gameObject.AddComponent<XRHandFingerVisual>();
        fingerVisual.handNode = handNode;
        fingerVisual.trackingOrigin = transform.parent;
    }

    void Update()
    {
        if (!device.isValid)
            device = InputDevices.GetDeviceAtXRNode(handNode);

        bool controllerGrip = false;
        bool scanPressed = false;
        bool gradePressed = false;
        bool repackPressed = false;
        if (device.isValid)
        {
            device.TryGetFeatureValue(CommonUsages.gripButton, out controllerGrip);
            if (device.TryGetFeatureValue(CommonUsages.grip, out float gripValue))
                controllerGrip |= gripValue >= .72f;
            device.TryGetFeatureValue(CommonUsages.triggerButton, out scanPressed);
            device.TryGetFeatureValue(CommonUsages.primaryButton, out gradePressed);
            device.TryGetFeatureValue(CommonUsages.secondaryButton, out repackPressed);
        }

        bool trackedPinch = fingerVisual != null && fingerVisual.IsHandTracked &&
                            fingerVisual.PinchDistance < .035f;
        bool gripPressed = controllerGrip || trackedPinch;

        if (gripPressed && !wasGripPressed && held == null)
            TryGrab();

        if (held != null)
        {
            TrackInspectionRotation();
            if (scanPressed && !wasScanPressed && !scanConfirmed)
                ConfirmRingScan();
            if (gradePressed && !wasGradePressed)
                SelectNextGrade();
            if (repackPressed && !wasRepackPressed)
                ConfirmRepackAndLabel();
        }

        if (!gripPressed && wasGripPressed && held != null)
            ReleaseOrReturnToSource();

        wasGripPressed = gripPressed;
        wasScanPressed = scanPressed;
        wasGradePressed = gradePressed;
        wasRepackPressed = repackPressed;
    }

    void TrackInspectionRotation()
    {
        if (handVisual == null || held == null) return;
        inspectionRotationDegrees += Quaternion.Angle(previousHandRotation, handVisual.rotation);
        previousHandRotation = handVisual.rotation;
        while (inspectionRotationDegrees >= 75f)
        {
            inspectionRotationDegrees -= 75f;
            cycleRecorder?.RegisterPhase("INSPECTION_TURN_90");
        }
    }

    void SelectNextGrade()
    {
        if (cycleRecorder == null || !scanConfirmed || cycleRecorder.InspectionTurns < 3) return;
        string grade = Grades[nextGradeIndex % Grades.Length];
        if (cycleRecorder.SelectGrade(grade))
        {
            nextGradeIndex++;
            Debug.Log("[OCRA Returns XR] Selected disposition grade " + grade + ".", this);
        }
    }

    void ConfirmRepackAndLabel()
    {
        if (cycleRecorder == null || string.IsNullOrEmpty(cycleRecorder.SelectedGrade)) return;
        cycleRecorder.RegisterPhase("REPACK_AND_LABEL_COMPLETE");
        Debug.Log("[OCRA Returns XR] Repack and relabel confirmation recorded.", this);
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

        inspectionRotationDegrees = 0f;
        nextGradeIndex = 0;
        previousHandRotation = handVisual.rotation;
        cycleRecorder?.RegisterPickStart(held);
        cycleRecorder?.RegisterPhase("BILATERAL_GRIP_ESTABLISHED");
        recorder?.BeginPick(held);
    }

    void ConfirmRingScan()
    {
        scanConfirmed = true;
        cycleRecorder?.RegisterPhase("RETURN_ID_SCAN_CONFIRM");
        Debug.Log("[OCRA XR] Simulated wearable ring-scan confirmation. Connect the real scanner SDK for hardware trials.", this);
    }

    void ReleaseOrReturnToSource()
    {
        if (held == null || heldBody == null) return;

        string binName = cycleRecorder != null ? cycleRecorder.DestinationBinName : "";
        Transform destination = string.IsNullOrEmpty(binName) ? null : FindSiblingTote(binName);
        bool ready = cycleRecorder != null && cycleRecorder.IsReadyForPlacement;
        bool destinationReady = ready && destination != null &&
            HorizontalDistance(handVisual.position, destination.position) <= destinationReleaseRadius;

        if (destinationReady)
        {
            PlaceIntoTote(destination);
            cycleRecorder.RegisterPhase("PLACE_AND_RELEASE");
            cycleRecorder.RegisterPlaceComplete(held);
            recorder?.EndPlace(held);
        }
        else
        {
            Transform source = FindSiblingTote("Infeed tote");
            if (source != null) PlaceIntoTote(source);
            cycleRecorder?.RegisterPickCancelled("RETURN_TO_SOURCE_INCOMPLETE_RETURNS_WORKFLOW");
            recorder?.CancelPick(held);
        }

        held.held = false;
        held = null;
        heldBody = null;
        scanConfirmed = false;
        inspectionRotationDegrees = 0f;
        nextGradeIndex = 0;
    }

    void PlaceIntoTote(Transform tote)
    {
        Bounds bounds = GetHeldBounds();
        Vector3 slot = tote.name == "Outfeed tote" ? tote.TransformPoint(held.outputToteLocalOffset) : tote.position;
        Collider floorCollider = tote.GetComponent<Collider>();
        float topOfToteFloor = floorCollider != null ? floorCollider.bounds.max.y : tote.position.y - tote.lossyScale.y * .5f + .04f;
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
