using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Quest controller-grip interaction for the warehouse study carton.
/// The tracked hand proxy supplies the pose; the held carton is moved through
/// the Rigidbody kinematic path and returned to continuous dynamic physics on release.
/// </summary>
[DisallowMultipleComponent]
public sealed class XRHandBoxGrab : MonoBehaviour
{
    [Header("Tracked hand input")]
    public XRNode handNode = XRNode.RightHand;
    public Transform handVisual;
    [Min(0.03f)] public float grabRadius = 0.16f;
    public LayerMask grabbableMask = ~0;
    public OCRAActionRecorder recorder;
    public OCRAWorkCycleRecorder workCycleRecorder;
    public OCRAHandPose handPose;

    InputDevice device;
    OCRABox held;
    Rigidbody heldBody;
    Vector3 localHoldOffset;
    Quaternion localHoldRotation;
    bool wasPressed;
    bool wasPrimaryPressed;
    bool wasSecondaryPressed;
    bool cartonOriented;
    bool caseClosed;

    void Awake()
    {
        if (handPose == null)
            handPose = GetComponent<OCRAHandPose>();
    }

    void Update()
    {
        if (!device.isValid)
            device = InputDevices.GetDeviceAtXRNode(handNode);

        if (!device.isValid)
        {
            if (held != null) Release();
            wasPressed = false;
            return;
        }

        if (!device.TryGetFeatureValue(CommonUsages.gripButton, out bool pressed))
        {
            if (held != null) Release();
            wasPressed = false;
            wasPrimaryPressed = false;
            wasSecondaryPressed = false;
            return;
        }

        bool primary = device.TryGetFeatureValue(CommonUsages.primaryButton,out bool primaryValue) && primaryValue;
        bool secondary = device.TryGetFeatureValue(CommonUsages.secondaryButton,out bool secondaryValue) && secondaryValue;

        if (pressed && !wasPressed && held == null)
            TryGrab();

        if (held != null && primary && !wasPrimaryPressed && !cartonOriented)
        {
            held.transform.rotation = Quaternion.AngleAxis(90f,Vector3.up) * held.transform.rotation;
            localHoldRotation = Quaternion.Inverse(handVisual.rotation) * held.transform.rotation;
            cartonOriented = true;
            workCycleRecorder?.RegisterPhase("CARTON_ORIENTED_FOR_MANUAL_PACKING");
        }

        if (held != null && secondary && !wasSecondaryPressed && cartonOriented && !caseClosed)
        {
            caseClosed = true;
            held.CloseCartonFlaps();
            workCycleRecorder?.RegisterPhase("MANUAL_CASE_CLOSURE_AND_TAPE");
        }

        if (!pressed && wasPressed && held != null)
            Release();

        wasPressed = pressed;
        wasPrimaryPressed = primary;
        wasSecondaryPressed = secondary;
    }

    void FixedUpdate()
    {
        if (held == null || heldBody == null || handVisual == null)
            return;

        Vector3 targetPosition = handVisual.TransformPoint(localHoldOffset);
        Quaternion targetRotation = handVisual.rotation * localHoldRotation;

        // Move a kinematic Rigidbody, not just its Transform, so the physics
        // world receives a swept pose and can maintain consistent collision state.
        heldBody.MovePosition(targetPosition);
        heldBody.MoveRotation(targetRotation);
    }

    void TryGrab()
    {
        if (handVisual == null)
            return;

        Collider[] hits = Physics.OverlapSphere(handVisual.position, grabRadius,
            grabbableMask, QueryTriggerInteraction.Ignore);

        float bestDistance = float.MaxValue;
        OCRABox candidate = null;

        foreach (Collider hit in hits)
        {
            if (hit == null) continue;
            OCRABox box = hit.GetComponentInParent<OCRABox>();
            if (box == null || box.held) continue;

            Rigidbody body = box.GetComponent<Rigidbody>();
            if (body == null) continue;

            Vector3 toBox = box.transform.position - handVisual.position;
            float distance = toBox.sqrMagnitude;
            if (distance > 0.0001f && Physics.Raycast(handVisual.position,toBox.normalized,
                out RaycastHit obstruction,toBox.magnitude,Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore))
            {
                if (obstruction.collider.transform != box.transform &&
                    !obstruction.collider.transform.IsChildOf(box.transform)) continue;
            }
            if (distance < bestDistance)
            {
                bestDistance = distance;
                candidate = box;
            }
        }

        if (candidate == null)
            return;

        heldBody = candidate.GetComponent<Rigidbody>();
        if (heldBody == null)
        {
            candidate.held = false;
            return;
        }

        held = candidate;
        held.held = true;

        heldBody.linearVelocity = Vector3.zero;
        heldBody.angularVelocity = Vector3.zero;
        heldBody.isKinematic = true;

        localHoldOffset = handVisual.InverseTransformPoint(held.transform.position);
        localHoldRotation = Quaternion.Inverse(handVisual.rotation) * held.transform.rotation;

        cartonOriented = false;
        caseClosed = false;
        workCycleRecorder?.RegisterPickStart(held);
        workCycleRecorder?.RegisterPhase("BILATERAL_GRIP_ESTABLISHED");
        handPose?.SetGripping(true);
        recorder?.BeginPick(held);
    }

    void Release()
    {
        if (held == null)
            return;

        OCRABox released = held;
        Rigidbody body = heldBody;

        held = null;
        heldBody = null;
        released.held = false;

        if (body != null)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.isKinematic = false;
            body.WakeUp();
        }

        handPose?.SetGripping(false);
        workCycleRecorder?.RegisterPhase("PLACE_AND_RELEASE");
        workCycleRecorder?.RegisterPlaceComplete(released);
        recorder?.EndPlace(released);
    }

    void OnDisable()
    {
        // Do not leave the carton kinematic if the hand component is disabled
        // during a scene transition or XR device reconnect.
        if (held != null)
            Release();
    }
}
