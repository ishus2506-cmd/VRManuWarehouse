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
    bool weightConfirmed;
    XRHandFingerVisual fingerVisual;
    bool wasGradePressed;
    bool wasWeighPressed;
    bool wasRepackPressed;
    float inspectionRotationDegrees;
    Quaternion previousHandRotation;
    bool tapePickupRecorded;
    bool labelApplyRecorded;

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
        bool weighPressed = false;
        bool repackPressed = false;
        if (device.isValid)
        {
            device.TryGetFeatureValue(CommonUsages.gripButton, out controllerGrip);
            if (device.TryGetFeatureValue(CommonUsages.grip, out float gripValue))
                controllerGrip |= gripValue >= .72f;
            device.TryGetFeatureValue(CommonUsages.triggerButton, out scanPressed);
            device.TryGetFeatureValue(CommonUsages.primaryButton, out gradePressed);
            device.TryGetFeatureValue(CommonUsages.menuButton, out weighPressed);
            device.TryGetFeatureValue(CommonUsages.secondaryButton, out repackPressed);
        }

        bool trackedPinch = fingerVisual != null && fingerVisual.IsHandTracked &&
                            fingerVisual.PinchDistance < .035f;
        bool gripPressed = controllerGrip || trackedPinch;

        if (gripPressed && !wasGripPressed && held == null)
            TryGrab();

        XRHandBoxGrab active = FindActiveGrab();
        if (active != null)
        {
            if (held != null) TrackInspectionRotation();

            if (scanPressed && !wasScanPressed && IsNearStation(active, "Return ID scan pad", .34f))
                active.ConfirmRingScan();

            if (weighPressed && !wasWeighPressed)
                active.TryConfirmWeightAtHand();

            if (gradePressed && !wasGradePressed)
                active.TrySelectDispositionAtHand(GetInteractionPosition());

            if (repackPressed && !wasRepackPressed)
                active.TryRepackToolContact(GetInteractionPosition());
        }

        if (!gripPressed && wasGripPressed && held != null)
            ReleaseOrReturnToSource();

        wasGripPressed = gripPressed;
        wasScanPressed = scanPressed;
        wasGradePressed = gradePressed;
        wasWeighPressed = weighPressed;
        wasRepackPressed = repackPressed;
    }

    XRHandBoxGrab FindActiveGrab()
    {
        if (held != null) return this;
        XRHandBoxGrab[] hands = FindObjectsByType<XRHandBoxGrab>(FindObjectsSortMode.None);
        foreach (XRHandBoxGrab hand in hands)
            if (hand != null && hand.held != null) return hand;
        return null;
    }

    bool IsNearStation(XRHandBoxGrab active, string stationName, float radius)
    {
        if (handVisual == null || active == null || active.held == null) return false;
        Transform station = FindStationObject(active.held.transform.parent, stationName);
        return station != null && Vector3.Distance(GetInteractionPosition(), station.position) <= radius;
    }

    void TrySelectDispositionAtHand(Vector3 actingHandPosition)
    {
        XRHandBoxGrab active = FindActiveGrab();
        if (active == null || active.cycleRecorder == null || active.held == null ||
            !active.scanConfirmed || active.cycleRecorder.InspectionTurns < 3) return;

        Transform cell = active.held.transform.parent;
        string[] bins = { "Outfeed tote", "REFURBISHMENT_BIN", "QUARANTINE_BIN" };
        string[] grades = { "A", "B", "C" };
        for (int i = 0; i < bins.Length; i++)
        {
            Transform target = FindStationObject(cell, bins[i]);
            if (target == null || Vector3.Distance(actingHandPosition, target.position) > .58f)
                continue;
            if (active.cycleRecorder.SelectGrade(grades[i]))
            {
                active.cycleRecorder.RegisterPhase("DISPOSITION_BIN_CONTACT_" + grades[i]);
                Debug.Log("[OCRA Returns XR] Grade " + grades[i] + " selected at its physical disposition bin.", this);
            }
            return;
        }
    }

    void TryConfirmWeightAtHand()
    {
        XRHandBoxGrab active = FindActiveGrab();
        if (active == null || active.held == null || active.cycleRecorder == null || active.weightConfirmed) return;
        Transform scale = FindStationObject(active.held.transform.parent, "Returns digital scale weighing plate");
        if (scale == null) return;

        // Require the item to be physically held over the scale before confirming.
        if (Vector3.Distance(active.held.transform.position, scale.position) > .28f)
            return;

        active.cycleRecorder.RegisterPhase("WEIGHT_CONFIRM");
        active.weightConfirmed = true;
        Debug.Log("[OCRA Returns XR] Scale reading confirmation recorded at the weighing plate.", this);
    }

    void TryRepackToolContact(Vector3 actingHandPosition)
    {
        XRHandBoxGrab active = FindActiveGrab();
        if (active == null || active.held == null || active.cycleRecorder == null)
            return;
        Transform cell = active.held.transform.parent;
        if (string.IsNullOrEmpty(active.cycleRecorder.SelectedGrade))
            return;

        if (!active.tapePickupRecorded)
        {
            Transform tape = FindStationObject(cell, "Tape dispenser");
            if (tape != null && Vector3.Distance(actingHandPosition, tape.position) <= .30f)
            {
                active.tapePickupRecorded = true;
                active.cycleRecorder.RegisterPhase("TAPE_DISPENSER_CONTACT");
                Debug.Log("[OCRA Returns XR] Tape dispenser contacted.", this);
            }
            return;
        }

        if (!active.labelApplyRecorded)
        {
            Transform label = FindStationObject(cell, "Label printer output slot");
            if (label != null && Vector3.Distance(actingHandPosition, label.position) <= .30f)
            {
                active.labelApplyRecorded = true;
                active.cycleRecorder.RegisterPhase("LABEL_APPLY_CONTACT");
                active.cycleRecorder.RegisterPhase("REPACK_AND_LABEL_COMPLETE");
                Debug.Log("[OCRA Returns XR] Label applied after tape/repack tool contact.", this);
            }
        }
    }

    static Transform FindStationObject(Transform parent, string name)
    {
        if (parent == null) return null;
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
            if (child != null && child.name == name) return child;
        return null;
    }

    static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    Vector3 GetInteractionPosition()
    {
        return fingerVisual != null ? fingerVisual.InteractionPosition :
            handVisual != null ? handVisual.position : transform.position;
    }

    Quaternion GetInteractionRotation()
    {
        return fingerVisual != null ? fingerVisual.InteractionRotation :
            handVisual != null ? handVisual.rotation : transform.rotation;
    }

    void FixedUpdate()
    {
        if (held == null || heldBody == null || handVisual == null) return;

        Vector3 targetPosition = GetInteractionPosition() + GetInteractionRotation() * localHoldOffset;
        Quaternion targetRotation = GetInteractionRotation() * localHoldRotation;
        float blend = 1f - Mathf.Exp(-trackingFollowSharpness * Time.fixedDeltaTime);
        Vector3 nextPosition = Vector3.Lerp(heldBody.position, targetPosition, blend);
        Quaternion nextRotation = Quaternion.Slerp(heldBody.rotation, targetRotation, blend);
        heldBody.MovePosition(nextPosition);
        heldBody.MoveRotation(nextRotation);
    }

    void TryGrab()
    {
        if (handVisual == null) return;
        Vector3 interactionPosition = GetInteractionPosition();
        Quaternion interactionRotation = GetInteractionRotation();
        Collider[] hits = Physics.OverlapSphere(interactionPosition, grabRadius, grabbableMask,
            QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        OCRABox candidate = null;

        foreach (Collider hit in hits)
        {
            OCRABox box = hit.GetComponentInParent<OCRABox>();
            if (box == null || box.held) continue;
            float distance = (box.transform.position - interactionPosition).sqrMagnitude;
            if (distance < best) { best = distance; candidate = box; }
        }
        if (candidate == null) return;

        heldBody = candidate.GetComponent<Rigidbody>();
        if (heldBody == null) return;

        held = candidate;
        held.held = true;
        scanConfirmed = false;
        weightConfirmed = false;
        tapePickupRecorded = false;
        labelApplyRecorded = false;
        heldBody.linearVelocity = Vector3.zero;
        heldBody.angularVelocity = Vector3.zero;
        heldBody.interpolation = RigidbodyInterpolation.Interpolate;
        heldBody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        heldBody.isKinematic = true;
        localHoldOffset = Quaternion.Inverse(interactionRotation) * (held.transform.position - interactionPosition);
        localHoldRotation = Quaternion.Inverse(interactionRotation) * held.transform.rotation;

        inspectionRotationDegrees = 0f;
        tapePickupRecorded = false;
        labelApplyRecorded = false;
        previousHandRotation = GetInteractionRotation();
        cycleRecorder?.RegisterPickStart(held);
        cycleRecorder?.RegisterPhase("BILATERAL_GRIP_ESTABLISHED");
        recorder?.BeginPick(held);
    }

    void TrackInspectionRotation()
    {
        if (held == null || !scanConfirmed) return;
        Transform turntable = FindStationObject(held.transform.parent, "Returns inspection turntable top");
        if (turntable == null || Vector3.Distance(held.transform.position, turntable.position) > .34f)
        {
            previousHandRotation = GetInteractionRotation();
            return;
        }

        Quaternion currentRotation = GetInteractionRotation();
        inspectionRotationDegrees += Quaternion.Angle(previousHandRotation, currentRotation);
        previousHandRotation = currentRotation;
        while (inspectionRotationDegrees >= 75f)
        {
            inspectionRotationDegrees -= 75f;
            cycleRecorder?.RegisterPhase("INSPECTION_TURN_90");
        }
    }

    void ConfirmRingScan()
    {
        scanConfirmed = true;
        cycleRecorder?.RegisterPhase("RETURN_ID_SCAN_CONFIRM");
        Debug.Log("[OCRA Returns XR] Return-ID scan confirmation recorded at the physical scan pad (hardware scanner SDK not connected).", this);
    }

    void ReleaseOrReturnToSource()
    {
        if (held == null || heldBody == null) return;

        string binName = cycleRecorder != null ? cycleRecorder.DestinationBinName : "";
        Transform destination = string.IsNullOrEmpty(binName) ? null : FindSiblingTote(binName);
        bool ready = cycleRecorder != null && cycleRecorder.IsReadyForPlacement;
        bool destinationReady = ready && destination != null &&
            HorizontalDistance(GetInteractionPosition(), destination.position) <= destinationReleaseRadius;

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
        weightConfirmed = false;
        inspectionRotationDegrees = 0f;
        tapePickupRecorded = false;
        labelApplyRecorded = false;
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
