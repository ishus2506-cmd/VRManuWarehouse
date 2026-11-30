using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

/// <summary>
/// Desktop first-person rehearsal for the OCRA worker task, before Quest approval.
/// WASD move, mouse look, E pick/place, Left Shift slow/precise walk, C crouch.
/// Does not replace the XR rig: it yields control when an XR HMD is active.
/// </summary>
[DisallowMultipleComponent]
public sealed class OCRAFirstPersonWorkerController : MonoBehaviour
{
    [Header("Rig references")]
    public Camera workerCamera;
    public Transform leftTrackedHand;
    public Transform rightTrackedHand;
    public OCRAActionRecorder actionRecorder;
    public OCRAWorkCycleRecorder workCycleRecorder;

    [Header("Desktop walking")]
    public float walkSpeed = 1.55f;
    public float slowWalkSpeed = 0.85f;
    public float mouseSensitivity = 0.12f;
    public float gravity = -18f;
    public float standingCameraHeight = 1.65f;
    public float crouchedCameraHeight = 1.18f;
    public float bodyRadius = 0.24f;

    [Header("Manual handling")]
    public float pickReach = 1.15f;
    public float pickConeDegrees = 65f;
    public Vector3 carryOffset = new Vector3(0f, -0.45f, 0.58f);
    public float reachDuration = 0.38f;
    public float liftDuration = 0.52f;
    public float placeForwardDistance = 0.82f;

    Rigidbody rigBody;
    CapsuleCollider playerTrigger;
    OCRABox heldBox;
    Rigidbody heldBody;
    float pitch;
    float verticalVelocity;
    float cameraHeight;
    bool crouchHeld;
    bool xrWasActive;
    bool actionBusy;
    bool rightMouseLookActive;
    bool suppressRightMouseLookUntilRelease;
    Transform leftArm, rightArm, leftUpperArm, rightUpperArm, leftElbow, rightElbow, leftGlove, rightGlove;
    bool cartonOrientedForScan;
    bool barcodeScanConfirmed;
    Quaternion carriedYawOffset = Quaternion.identity;
    string taskPrompt = "Approach the light SKU in the infeed tote and press E to pick";
    Transform leftFinger1, leftFinger2, leftFinger3, rightFinger1, rightFinger2, rightFinger3;
    Material sleeveMat, gloveMat, gloveDetailMat;
    Transform ringScannerEmitter;
    Renderer ringScannerLed;
    LineRenderer ringScanBeam;
    Material ringScannerIdleMaterial, ringScannerActiveMaterial, ringScannerConfirmedMaterial;
    Vector3 leftHandRestLocal, rightHandRestLocal;
    Quaternion leftHandRestRotation, rightHandRestRotation;

    void Awake()
    {
        if (workerCamera == null) workerCamera = GetComponentInChildren<Camera>();
        if (workerCamera == null) { Debug.LogError("OCRA first-person controller: no child Camera found.", this); enabled = false; return; }
        if (actionRecorder == null) actionRecorder = FindFirstObjectByType<OCRAActionRecorder>();
        if (workCycleRecorder == null) workCycleRecorder = FindFirstObjectByType<OCRAWorkCycleRecorder>();
        if (workCycleRecorder == null)
        {
            GameObject recorderObject = new GameObject("OCRA_WorkCycleRecorder");
            workCycleRecorder = recorderObject.AddComponent<OCRAWorkCycleRecorder>();
        }
        workCycleRecorder.nominalBoxMassKg = 0.5f;
        workCycleRecorder.taskId = "GoodsToPerson_SKU_Pick_PutToLight";
        workCycleRecorder.condition = "Ergonomic_GoodsToPerson";
        if (leftTrackedHand == null || rightTrackedHand == null)
        {
            var q = GetComponent<QuestTrackingRig>();
            if (q != null) { leftTrackedHand = q.leftHand; rightTrackedHand = q.rightHand; }
        }

        // The editor repair configures the player capsule as a solid, non-trigger collider.
        // Movement still uses capsule casts to prevent tunnelling through static equipment.
        playerTrigger = GetComponent<CapsuleCollider>();
        rigBody = GetComponent<Rigidbody>();
        if (rigBody != null)
            rigBody.constraints = (rigBody.constraints & ~RigidbodyConstraints.FreezeRotationY) |
                                  RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

        cameraHeight = standingCameraHeight;
        var lp = workerCamera.transform.localPosition; lp.y = standingCameraHeight; workerCamera.transform.localPosition = lp;
        CreateDesktopArms();
        xrWasActive = XRSettings.isDeviceActive;
        SetXRProxyVisibility(xrWasActive);
    }

    void Update()
    {
        bool xrActive = XRSettings.isDeviceActive && XRSettings.loadedDeviceName != "";
        if (xrActive != xrWasActive)
        {
            SetXRProxyVisibility(xrActive);
            xrWasActive = xrActive;
        }
        if (xrActive)
        {
            // The real HMD/controller pose and existing XRHandBoxGrab own the XR session.
            SetDesktopArmsVisible(false);
            return;
        }
        SetDesktopArmsVisible(true);
        HandleMouseLook();
        HandleMovement();
        HandleTaskInput();
        UpdateHeldBox();
        UpdateArms();
    }

    void HandleMouseLook()
    {
        var mouse = Mouse.current;
        if (mouse == null) return;

        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            suppressRightMouseLookUntilRelease = mouse.rightButton.isPressed;
            rightMouseLookActive = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return;
        }

        // The production-line START/STOP panel is an IMGUI mouse interface.
        // Never capture the cursor on left-click: it must remain available to that panel.
        if (suppressRightMouseLookUntilRelease)
        {
            if (!mouse.rightButton.isPressed)
                suppressRightMouseLookUntilRelease = false;
            return;
        }

        if (!mouse.rightButton.isPressed)
        {
            if (rightMouseLookActive)
            {
                rightMouseLookActive = false;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            return;
        }

        if (!rightMouseLookActive)
        {
            rightMouseLookActive = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        if (Cursor.lockState != CursorLockMode.Locked) return;
        Vector2 d = mouse.delta.ReadValue() * mouseSensitivity;
        Quaternion yaw = Quaternion.Euler(0f, transform.eulerAngles.y + d.x, 0f);
        if (rigBody != null && rigBody.isKinematic) rigBody.MoveRotation(yaw);
        else transform.rotation = yaw;
        pitch = Mathf.Clamp(pitch - d.y, -78f, 78f);
        workerCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    void HandleMovement()
    {
        var k = Keyboard.current;
        if (k == null) return;
        crouchHeld = k.cKey.isPressed;
        float targetHeight = crouchHeld ? crouchedCameraHeight : standingCameraHeight;
        cameraHeight = Mathf.MoveTowards(cameraHeight, targetHeight, Time.deltaTime * 2.4f);
        var cp = workerCamera.transform.localPosition; cp.y = cameraHeight; workerCamera.transform.localPosition = cp;
        if (playerTrigger != null)
        {
            playerTrigger.height = Mathf.Lerp(playerTrigger.height, crouchHeld ? 1.28f : 1.72f, Time.deltaTime * 5f);
            playerTrigger.center = new Vector3(0f, playerTrigger.height * .5f, 0f);
        }

        Vector2 input = Vector2.zero;
        if (k.wKey.isPressed) input.y += 1;
        if (k.sKey.isPressed) input.y -= 1;
        if (k.dKey.isPressed) input.x += 1;
        if (k.aKey.isPressed) input.x -= 1;
        input = Vector2.ClampMagnitude(input, 1f);
        float speed = k.leftShiftKey.isPressed ? slowWalkSpeed : walkSpeed;
        Vector3 planar = (transform.forward * input.y + transform.right * input.x) * speed;
        Vector3 displacement = planar * Time.deltaTime;
        if (displacement.sqrMagnitude > 0.000001f)
        {
            Vector3 bottom = transform.position + Vector3.up * (crouchHeld ? .22f : .24f);
            Vector3 top = transform.position + Vector3.up * (crouchHeld ? 1.12f : 1.48f);
            float distance = displacement.magnitude;
            Vector3 direction = displacement / distance;
            // Sweep-and-slide in up to two passes. Ignore this rig's own colliders;
            // the old single cast could hit its own trigger and still move through pillars.
            Vector3 remaining = displacement;
            Vector3 resolved = Vector3.zero;
            for (int pass = 0; pass < 2 && remaining.sqrMagnitude > 0.000001f; pass++)
            {
                float remainingDistance = remaining.magnitude;
                Vector3 moveDir = remaining / remainingDistance;
                RaycastHit nearest = default;
                bool blocked = false;
                float nearestDistance = remainingDistance + 0.04f;
                RaycastHit[] hits = Physics.CapsuleCastAll(
                    bottom + resolved, top + resolved, bodyRadius, moveDir,
                    remainingDistance + 0.04f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore);
                foreach (RaycastHit candidateHit in hits)
                {
                    if (candidateHit.collider == null) continue;
                    Transform hitTransform = candidateHit.collider.transform;
                    if (hitTransform == transform || hitTransform.IsChildOf(transform)) continue;
                    if (candidateHit.collider.isTrigger) continue;
                    if (candidateHit.distance < nearestDistance)
                    {
                        nearestDistance = candidateHit.distance;
                        nearest = candidateHit;
                        blocked = true;
                    }
                }
                if (!blocked)
                {
                    resolved += remaining;
                    remaining = Vector3.zero;
                }
                else
                {
                    float safeDistance = Mathf.Max(0f, nearest.distance - 0.035f);
                    resolved += moveDir * safeDistance;
                    Vector3 leftover = remaining - moveDir * safeDistance;
                    remaining = Vector3.ProjectOnPlane(leftover, nearest.normal);
                }
            }
            Vector3 next = transform.position + resolved;
            if (rigBody != null && rigBody.isKinematic) rigBody.MovePosition(next);
            else transform.position = next;
        }
    }

    void HandleTaskInput()
    {
        Keyboard k = Keyboard.current;
        if (k == null || actionBusy) return;

        if (heldBox != null)
        {
            if (k.rKey.wasPressedThisFrame)
            {
                StartCoroutine(OrientCartonForScan());
                return;
            }

            if (k.fKey.wasPressedThisFrame)
            {
                if (!cartonOrientedForScan)
                {
                    taskPrompt = "Turn the SKU once with R before scanning";
                    return;
                }
                if (!barcodeScanConfirmed) StartCoroutine(ScanHeldSku());
                return;
            }

            if (k.eKey.wasPressedThisFrame)
            {
                if (!barcodeScanConfirmed)
                {
                    taskPrompt = "Scan the barcode with F before placing the SKU";
                    return;
                }
                StartCoroutine(PlaceSequence());
            }
            return;
        }

        if (k.eKey.wasPressedThisFrame)
            StartCoroutine(PickSequence());
    }

    IEnumerator PickSequence()
    {
        OCRABox candidate = FindReachableBox();
        if (candidate == null)
        {
            taskPrompt = "No SKU in reach — approach the open source tote";
            Debug.Log("OCRA: no light SKU is within reach. Walk closer to the open source tote.", this);
            yield break;
        }

        actionBusy = true;
        cartonOrientedForScan = false;
        barcodeScanConfirmed = false;
        if (ringScannerLed != null) ringScannerLed.sharedMaterial = ringScannerIdleMaterial;
        taskPrompt = "Bilateral grip — lifting the SKU clear of the tote";
        workCycleRecorder?.RegisterPickStart(candidate);

        Vector3 startPosition = candidate.transform.position;
        Quaternion startRotation = candidate.transform.rotation;
        yield return MoveHandsToWorldBox(candidate, reachDuration);

        heldBox = candidate;
        heldBody = heldBox.GetComponent<Rigidbody>();
        if (heldBody != null)
        {
            heldBody.linearVelocity = Vector3.zero;
            heldBody.angularVelocity = Vector3.zero;
            heldBody.isKinematic = true;
            heldBody.useGravity = false;
            heldBody.detectCollisions = true;
        }
        heldBox.held = true;
        actionRecorder?.BeginPick(heldBox);
        workCycleRecorder?.RegisterPhase("BILATERAL_GRIP_ESTABLISHED");

        Bounds itemBounds = GetBoxBounds(heldBox);
        Transform sourceTote = heldBox.transform.parent != null
            ? heldBox.transform.parent.Find("Infeed tote") : null;
        float toteRim = sourceTote != null
            ? sourceTote.position.y + sourceTote.lossyScale.y * .5f
            : startPosition.y + .16f;

        // Lift vertically through the open top before moving towards the operator.
        // This prevents the carton crossing the tote wall or bench on a diagonal.
        Vector3 liftPosition = startPosition;
        liftPosition.y = Mathf.Max(startPosition.y + .18f, toteRim + itemBounds.extents.y + .055f);
        yield return MoveHeldBoxSmooth(liftPosition, startRotation, .28f);
        if (heldBox == null || Vector3.Distance(heldBox.transform.position, liftPosition) > .055f)
        {
            actionBusy = false;
            taskPrompt = "Lift path obstructed — keep the SKU clear of the tote rim";
            Debug.LogWarning("[OCRA Task] SKU lift was obstructed; the item remains held.", this);
            yield break;
        }

        Vector3 carryPosition = workerCamera.transform.TransformPoint(carryOffset);
        Quaternion carryRotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        carriedYawOffset = Quaternion.identity;
        yield return MoveHeldBoxSmooth(carryPosition, carryRotation, .42f);
        if (heldBox == null || Vector3.Distance(heldBox.transform.position, carryPosition) > .065f)
        {
            actionBusy = false;
            taskPrompt = "Carry path obstructed — reposition before continuing";
            Debug.LogWarning("[OCRA Task] Carry path was obstructed; the item remains held.", this);
            yield break;
        }

        workCycleRecorder?.RegisterPhase("PICK_TRANSFER_COMPLETE");
        taskPrompt = "SKU held — turn it with R, then scan its barcode with F";
        actionBusy = false;
    }

    IEnumerator OrientCartonForScan()
    {
        if (heldBox == null || actionBusy) yield break;
        actionBusy = true;

        Quaternion from = heldBox.transform.rotation;
        Quaternion to = from * Quaternion.Euler(0f, 90f, 0f);
        Vector3 fixedPosition = heldBox.transform.position;
        float elapsed = 0f;
        while (elapsed < .65f)
        {
            elapsed += Time.deltaTime;
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / .65f));
            heldBox.transform.SetPositionAndRotation(fixedPosition, Quaternion.Slerp(from, to, blend));
            SetHandsForCarry();
            yield return null;
        }

        heldBox.transform.SetPositionAndRotation(fixedPosition, to);
        carriedYawOffset = Quaternion.Inverse(Quaternion.Euler(0f, transform.eulerAngles.y, 0f)) * to;
        SetHandsForCarry();
        cartonOrientedForScan = true;
        workCycleRecorder?.RegisterPhase("MANUAL_SKU_REORIENTATION_90_DEGREES");
        taskPrompt = "SKU turned — scan the visible barcode with F";
        actionBusy = false;
    }

    IEnumerator ScanHeldSku()
    {
        if (heldBox == null || !cartonOrientedForScan || actionBusy) yield break;
        actionBusy = true;

        Bounds bounds = GetBoxBounds(heldBox);
        Transform label = heldBox.transform.Find("OCRA_BARCODE_LABEL");
        Vector3 barcodePoint = label != null
            ? label.position
            : new Vector3(bounds.center.x, bounds.max.y + .002f, bounds.center.z);
        Vector3 emitterPoint = ringScannerEmitter != null
            ? ringScannerEmitter.position : leftGlove.position;

        workCycleRecorder?.RegisterPhase("RING_SCAN_START");
        if (ringScanBeam != null)
        {
            ringScanBeam.positionCount = 2;
            ringScanBeam.SetPosition(0, emitterPoint);
            ringScanBeam.SetPosition(1, barcodePoint);
            ringScanBeam.enabled = true;
        }
        if (ringScannerLed != null) ringScannerLed.sharedMaterial = ringScannerActiveMaterial;

        yield return new WaitForSeconds(.28f);

        if (ringScanBeam != null) ringScanBeam.enabled = false;
        if (ringScannerLed != null) ringScannerLed.sharedMaterial = ringScannerConfirmedMaterial;
        barcodeScanConfirmed = true;
        workCycleRecorder?.RegisterPhase("RING_SCAN_CONFIRM");
        taskPrompt = "Barcode read — place the SKU in the outfeed tote with E";
        actionBusy = false;
    }

    IEnumerator MoveHeldBoxSmooth(Vector3 targetPosition, Quaternion targetRotation, float duration)
    {
        if (heldBox == null) yield break;
        Vector3 startPosition = heldBox.transform.position;
        Quaternion startRotation = heldBox.transform.rotation;
        float elapsed = 0f;
        while (elapsed < duration && heldBox != null)
        {
            elapsed += Time.deltaTime;
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            SetHeldPose(Vector3.Lerp(startPosition, targetPosition, blend),
                Quaternion.Slerp(startRotation, targetRotation, blend));
            SetHandsForCarry();
            yield return null;
        }
        if (heldBox != null)
        {
            SetHeldPose(targetPosition, targetRotation);
            SetHandsForCarry();
        }
    }

    void SetHeldPose(Vector3 targetPosition, Quaternion targetRotation)
    {
        if (heldBox == null) return;

        Vector3 currentPosition = heldBox.transform.position;
        Vector3 delta = targetPosition - currentPosition;
        float distance = delta.magnitude;
        float safeDistance = distance;
        BoxCollider boxCollider = heldBox.GetComponent<BoxCollider>();

        if (boxCollider != null && distance > .001f)
        {
            Vector3 halfExtents = Vector3.Scale(boxCollider.size * .5f, heldBox.transform.lossyScale);
            Vector3 castCentre = heldBox.transform.TransformPoint(boxCollider.center);
            RaycastHit[] hits = Physics.BoxCastAll(castCentre, halfExtents,
                delta / distance, heldBox.transform.rotation, distance + .002f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            foreach (RaycastHit hit in hits)
            {
                if (hit.collider == null || hit.collider.isTrigger) continue;
                Transform hitTransform = hit.collider.transform;
                if (hitTransform == heldBox.transform || hitTransform.IsChildOf(heldBox.transform)) continue;
                if (hitTransform == transform || hitTransform.IsChildOf(transform)) continue;
                if (heldBody != null && hit.collider.attachedRigidbody == heldBody) continue;
                if (hit.distance <= .008f) continue;
                safeDistance = Mathf.Min(safeDistance, Mathf.Max(0f, hit.distance - .012f));
            }
        }

        Vector3 safePosition = distance > .001f
            ? currentPosition + delta.normalized * safeDistance
            : targetPosition;
        heldBox.transform.SetPositionAndRotation(safePosition, targetRotation);
        if (heldBody != null)
        {
            heldBody.position = safePosition;
            heldBody.rotation = targetRotation;
        }
    }

    IEnumerator PlaceSequence()
    {
        if (heldBox == null || actionBusy) yield break;
        Vector3 target = FindDestinationToteCenter(heldBox);
        if ((target - heldBox.transform.position).sqrMagnitude < .000001f) yield break;
        actionBusy = true;

        Transform destination = heldBox.transform.parent != null
            ? heldBox.transform.parent.Find("Outfeed tote") : null;
        if (destination == null)
        {
            actionBusy = false;
            taskPrompt = "Outfeed tote missing — placement cancelled";
            yield break;
        }

        Bounds itemBounds = GetBoxBounds(heldBox);
        float rimTop = destination.position.y + destination.lossyScale.y * .5f;
        float clearHeight = rimTop + itemBounds.extents.y + .075f;
        Quaternion placeRotation = heldBox.transform.rotation;

        // Three clear stages: lift above the current hand position, translate over
        // the tote opening, then lower vertically. Never drag the SKU through a wall.
        Vector3 liftAboveHands = heldBox.transform.position;
        liftAboveHands.y = Mathf.Max(liftAboveHands.y, clearHeight);
        yield return MoveHeldBoxSmooth(liftAboveHands, placeRotation, .22f);
        if (heldBox == null || Vector3.Distance(heldBox.transform.position, liftAboveHands) > .055f)
        {
            actionBusy = false;
            taskPrompt = "Clear the obstruction before placing";
            yield break;
        }

        Vector3 aboveTote = new Vector3(target.x, clearHeight, target.z);
        yield return MoveHeldBoxSmooth(aboveTote, placeRotation, .38f);
        if (heldBox == null || Vector3.Distance(heldBox.transform.position, aboveTote) > .055f)
        {
            actionBusy = false;
            taskPrompt = "Outfeed approach obstructed — item remains held";
            yield break;
        }

        yield return MoveHeldBoxSmooth(target, placeRotation, .34f);
        if (heldBox == null || Vector3.Distance(heldBox.transform.position, target) > .045f)
        {
            actionBusy = false;
            taskPrompt = "Placement obstructed — item remains held";
            Debug.LogWarning("[OCRA Task] Placement was obstructed; the SKU remains in the operator's hands.", this);
            yield break;
        }

        OCRABox placed = heldBox;
        if (heldBody != null)
        {
            heldBody.linearVelocity = Vector3.zero;
            heldBody.angularVelocity = Vector3.zero;
            heldBody.useGravity = true;
            heldBody.isKinematic = false;
            heldBody.detectCollisions = true;
            heldBody.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            heldBody.WakeUp();
        }

        placed.held = false;
        workCycleRecorder?.RegisterPhase("PLACE_AND_RELEASE");
        actionRecorder?.EndPlace(placed);
        workCycleRecorder?.RegisterPlaceComplete(placed);

        heldBox = null;
        heldBody = null;
        cartonOrientedForScan = false;
        barcodeScanConfirmed = false;
        if (ringScanBeam != null) ringScanBeam.enabled = false;
        if (ringScannerLed != null) ringScannerLed.sharedMaterial = ringScannerIdleMaterial;
        taskPrompt = "Cycle complete — pick the next SKU with E";
        yield return ReturnHandsToRest(.24f);
        actionBusy = false;
    }

    IEnumerator PlaceSequence()
    {
        Vector3 target = FindDestinationToteCenter(heldBox);
        if (heldBox == null || (target - heldBox.transform.position).sqrMagnitude < 0.000001f)
            yield break;
        actionBusy = true;
        Vector3 start = heldBox.transform.position;
        Quaternion startRot = heldBox.transform.rotation;
        Quaternion endRot = startRot; // no forced carton twist on a standard SKU put
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(.05f, liftDuration);
            float eased = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            heldBox.transform.SetPositionAndRotation(Vector3.Lerp(start, target, eased), Quaternion.Slerp(startRot, endRot, eased));
            SetHandsForCarry();
            yield return null;
        }
        var placed = heldBox;
        placed.transform.position = target;
        if (heldBody != null)
        {
            heldBody.position = target;
            heldBody.rotation = placed.transform.rotation;
            heldBody.linearVelocity = Vector3.zero;
            heldBody.angularVelocity = Vector3.zero;
            heldBody.isKinematic = false;
            heldBody.useGravity = true;
            heldBody.WakeUp();
        }
        workCycleRecorder?.RegisterPhase("PLACE_AND_RELEASE");
        placed.held = false;
        actionRecorder?.EndPlace(placed);
        workCycleRecorder?.RegisterPlaceComplete(placed);
        heldBox = null; heldBody = null;
        cartonOrientedForScan = false;
        barcodeScanConfirmed = false;
        taskPrompt = "Cycle complete — pick the next SKU from the source tote";
        yield return ReturnHandsToRest(.24f);
        actionBusy = false;
    }

    IEnumerator ReturnHandsToRest(float duration)
    {
        Vector3 l0 = leftGlove.localPosition, r0 = rightGlove.localPosition;
        Quaternion lr0 = leftGlove.localRotation, rr0 = rightGlove.localRotation;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(.05f, duration);
            float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            leftGlove.localPosition = Vector3.Lerp(l0, leftHandRestLocal, e);
            rightGlove.localPosition = Vector3.Lerp(r0, rightHandRestLocal, e);
            leftGlove.localRotation = Quaternion.Slerp(lr0, leftHandRestRotation, e);
            rightGlove.localRotation = Quaternion.Slerp(rr0, rightHandRestRotation, e);
            UpdateArmGeometry();
            yield return null;
        }
    }

    IEnumerator MoveHandsToWorldBox(OCRABox box, float duration)
    {
        Vector3 startL = leftGlove.position;
        Vector3 startR = rightGlove.position;
        GetSideGripPose(box, true, out Vector3 targetL, out Quaternion rotL);
        GetSideGripPose(box, false, out Vector3 targetR, out Quaternion rotR);

        Quaternion startRotL = leftGlove.rotation;
        Quaternion startRotR = rightGlove.rotation;
        // Keep the wrist roll continuous: target poses are derived from the operator
        // frame above, not from the carton yaw. A longer reach blend prevents a snap.
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(.05f, duration * 1.35f);
            float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            leftGlove.SetPositionAndRotation(Vector3.Lerp(startL, targetL, e), Quaternion.Slerp(startRotL, rotL, e));
            rightGlove.SetPositionAndRotation(Vector3.Lerp(startR, targetR, e), Quaternion.Slerp(startRotR, rotR, e));
            UpdateArmGeometry();
            yield return null;
        }
        leftGlove.SetPositionAndRotation(targetL, rotL);
        rightGlove.SetPositionAndRotation(targetR, rotR);
    }

    void GetSideGripPose(OCRABox box, bool left, out Vector3 position, out Quaternion rotation)
    {
        Bounds bounds = GetBoxBounds(box);

        // Use the operator's lateral axis for bilateral placement. The carton may have
        // been spawned with a different yaw; using box.forward here caused the first
        // pickup to visibly roll both wrists by roughly 90 degrees.
        Vector3 operatorRight = Vector3.ProjectOnPlane(workerCamera.transform.right, Vector3.up).normalized;
        if (operatorRight.sqrMagnitude < .001f)
            operatorRight = Vector3.right;

        Vector3 outward = operatorRight * (left ? -1f : 1f);
        float halfWidth = Mathf.Abs(operatorRight.x) * bounds.extents.x
                        + Mathf.Abs(operatorRight.y) * bounds.extents.y
                        + Mathf.Abs(operatorRight.z) * bounds.extents.z;

        // Put the palm just outside the measured carton bounds. Keep the hand centre
        // at the middle of the side face, not at the carton centre or inside the box.
        const float palmThickness = .026f;
        const float clearance = .006f;
        position = bounds.center + outward * (halfWidth + palmThickness + clearance);
        position.y = Mathf.Clamp(bounds.center.y, bounds.min.y + bounds.extents.y * .30f,
                                             bounds.max.y - bounds.extents.y * .30f);

        // Palm local -Y is the contact normal; local +Z follows the worker's view.
        // This keeps both wrists in a repeatable anatomical orientation even when
        // a spawned carton has a non-zero yaw.
        Vector3 fingerDirection = Vector3.ProjectOnPlane(workerCamera.transform.forward, Vector3.up).normalized;
        if (fingerDirection.sqrMagnitude < .001f)
            fingerDirection = Vector3.ProjectOnPlane(box.transform.forward, Vector3.up).normalized;
        rotation = Quaternion.LookRotation(fingerDirection, outward);
    }

    Bounds GetBoxBounds(OCRABox box)
    {
        Collider c = box.GetComponentInChildren<Collider>();
        if (c != null) return c.bounds;
        Renderer r = box.GetComponentInChildren<Renderer>();
        if (r != null) return r.bounds;
        return new Bounds(box.transform.position, new Vector3(.4f,.3f,.3f));
    }

    Vector3 FindDestinationToteCenter(OCRABox box)
    {
        Transform cell = box != null ? box.transform.parent : null;
        Transform destination = cell != null ? cell.Find("Outfeed tote") : null;
        if (destination == null)
        {
            Debug.LogError("[OCRA Task] Outfeed tote missing from this packing cell. Placement cancelled.", this);
            return box != null ? box.transform.position : transform.position;
        }

        Bounds bounds = GetBoxBounds(box);
        Vector3 slot = destination.TransformPoint(box.outputToteLocalOffset);
        float toteFloorTop = destination.position.y - destination.lossyScale.y * .5f + .04f;
        return new Vector3(slot.x, toteFloorTop + bounds.extents.y + .008f, slot.z);
    }

    OCRABox FindReachableBox()
    {
        OCRABox[] boxes = FindObjectsByType<OCRABox>(FindObjectsSortMode.None);
        OCRABox best = null;
        float bestScore = float.MaxValue;
        Vector3 origin = workerCamera.transform.position;
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        Vector3 right = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;

        foreach (OCRABox item in boxes)
        {
            if (item == null || !item.gameObject.activeInHierarchy || item.held ||
                !item.name.StartsWith("OCRA_PICK_UNIT_0_5KG_")) continue;
            Transform cell = item.transform.parent;
            if (cell == null || cell.Find("Infeed tote") == null) continue;

            Bounds bounds = GetBoxBounds(item);
            Vector3 toItem = bounds.center - origin;
            float forwardDistance = Vector3.Dot(toItem, forward);
            float lateralDistance = Mathf.Abs(Vector3.Dot(toItem, right));
            float verticalDistance = Mathf.Abs(toItem.y);
            float surfaceDistance = Vector3.Distance(origin, bounds.ClosestPoint(origin));

            if (forwardDistance < -.15f || forwardDistance > pickReach ||
                lateralDistance > .85f || verticalDistance > 1.15f ||
                surfaceDistance > pickReach) continue;

            float score = surfaceDistance + lateralDistance * .25f + verticalDistance * .15f;
            if (score < bestScore)
            {
                bestScore = score;
                best = item;
            }
        }
        return best;
    }

    OCRABox FindReachableBox()
    {
        OCRABox[] boxes = FindObjectsByType<OCRABox>(FindObjectsSortMode.None);
        OCRABox best = null; float bestScore = float.MaxValue;
        Vector3 origin = workerCamera.transform.position;
        foreach (var b in boxes)
        {
            if (b == null || b.held) continue;
            Bounds bounds = GetBoxBounds(b);
            Vector3 closest = bounds.ClosestPoint(origin + workerCamera.transform.forward * .25f);
            Vector3 delta = closest - origin;
            float dist = delta.magnitude;
            if (dist > pickReach) continue;
            float angle = Vector3.Angle(workerCamera.transform.forward, bounds.center - origin);
            if (angle > pickConeDegrees) continue;
            float score = dist + angle * .012f;
            if (score < bestScore) { bestScore = score; best = b; }
        }
        return best;
    }

    void UpdateHeldBox()
    {
        if (heldBox == null || actionBusy) return;
        Quaternion operatorYaw = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        heldBox.transform.SetPositionAndRotation(workerCamera.transform.TransformPoint(carryOffset), operatorYaw * carriedYawOffset);
        SetHandsForCarry();
    }

    void SetHandsForCarry()
    {
        if (heldBox == null) return;
        GetSideGripPose(heldBox, true, out Vector3 leftPos, out Quaternion leftRot);
        GetSideGripPose(heldBox, false, out Vector3 rightPos, out Quaternion rightRot);
        leftGlove.SetPositionAndRotation(leftPos, leftRot);
        rightGlove.SetPositionAndRotation(rightPos, rightRot);
        UpdateArmGeometry();
    }

    void CreateDesktopArms()
    {
        // Restrained industrial PPE palette: charcoal nitrile gloves and navy work sleeves.
        sleeveMat = MakeMat("OCRA navy workwear", new Color(.075f, .105f, .135f));
        gloveMat = MakeMat("OCRA charcoal nitrile glove", new Color(.105f, .12f, .13f));
        gloveDetailMat = MakeMat("OCRA glove grip coating", new Color(.035f, .045f, .05f));
        Transform root = workerCamera.transform;

        leftUpperArm = CreateArm("LEFT_UPPER_ARM", root, new Vector3(-.19f,-.16f,.04f));
        rightUpperArm = CreateArm("RIGHT_UPPER_ARM", root, new Vector3(.19f,-.16f,.04f));
        leftArm = CreateArm("LEFT_FOREARM", root, new Vector3(-.22f,-.22f,.12f));
        rightArm = CreateArm("RIGHT_FOREARM", root, new Vector3(.22f,-.22f,.12f));
        leftElbow = CreateEllipsoid("LEFT_ELBOW", root, new Vector3(-.22f,-.22f,.12f), new Vector3(.078f,.078f,.078f), sleeveMat).transform;
        rightElbow = CreateEllipsoid("RIGHT_ELBOW", root, new Vector3(.22f,-.22f,.12f), new Vector3(.078f,.078f,.078f), sleeveMat).transform;
        leftGlove = CreateGlove("LEFT_GLOVE", root, true);
        rightGlove = CreateGlove("RIGHT_GLOVE", root, false);
        CreateRingScanner();

        leftGlove.localPosition = new Vector3(-.245f,-.345f,.56f);
        rightGlove.localPosition = new Vector3(.245f,-.345f,.56f);
        leftHandRestLocal = leftGlove.localPosition;
        rightHandRestLocal = rightGlove.localPosition;
        leftHandRestRotation = leftGlove.localRotation;
        rightHandRestRotation = rightGlove.localRotation;
        UpdateArmGeometry();
    }

    void CreateRingScanner()
    {
        ringScannerIdleMaterial = MakeMat("Ring scanner idle indicator", new Color(.8f,.12f,.02f));
        ringScannerActiveMaterial = MakeMat("Ring scanner active indicator", new Color(1f,.32f,.015f));
        ringScannerConfirmedMaterial = MakeMat("Ring scanner confirmed indicator", new Color(.02f,.8f,.12f));

        GameObject scanner = GameObject.CreatePrimitive(PrimitiveType.Cube);
        scanner.name = "WEARABLE_RING_SCANNER";
        scanner.transform.SetParent(leftGlove, false);
        scanner.transform.localPosition = new Vector3(-.012f,.016f,.035f);
        scanner.transform.localRotation = Quaternion.identity;
        scanner.transform.localScale = new Vector3(.028f,.012f,.030f);
        RemoveCollider(scanner);
        scanner.GetComponent<Renderer>().sharedMaterial = gloveDetailMat;
        ringScannerEmitter = scanner.transform;

        GameObject led = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        led.name = "RING_SCANNER_STATUS_LED";
        led.transform.SetParent(scanner.transform, false);
        led.transform.localPosition = new Vector3(0f,.58f,.18f);
        led.transform.localScale = new Vector3(.22f,.25f,.22f);
        RemoveCollider(led);
        ringScannerLed = led.GetComponent<Renderer>();
        ringScannerLed.sharedMaterial = ringScannerIdleMaterial;

        GameObject beamObject = new GameObject("RING_SCANNER_BEAM");
        beamObject.transform.SetParent(scanner.transform, false);
        ringScanBeam = beamObject.AddComponent<LineRenderer>();
        ringScanBeam.useWorldSpace = true;
        ringScanBeam.positionCount = 2;
        ringScanBeam.startWidth = .008f;
        ringScanBeam.endWidth = .003f;
        ringScanBeam.numCapVertices = 2;
        ringScanBeam.startColor = new Color(1f,.04f,.015f,.95f);
        ringScanBeam.endColor = new Color(1f,.16f,.025f,.75f);
        ringScanBeam.material = MakeMat("Ring scanner visible red beam", new Color(1f,.04f,.015f));
        ringScanBeam.enabled = false;
    }

    Transform CreateArm(string name, Transform parent, Vector3 shoulder)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        g.name = name;
        g.transform.SetParent(parent, false);
        RemoveCollider(g);
        g.GetComponent<Renderer>().sharedMaterial = sleeveMat;
        g.transform.localPosition = shoulder;
        g.transform.localScale = new Vector3(.072f,.25f,.072f);
        return g.transform;
    }

    Transform CreateGlove(string name, Transform parent, bool isLeft)
    {
        GameObject hand = new GameObject(name);
        hand.transform.SetParent(parent, false);

        // Palm plane is local X-Z; local -Y is the carton-contacting surface.
        CreateEllipsoid("Glove_Palm", hand.transform,
            new Vector3(0f,0f,.004f), new Vector3(.070f,.022f,.080f), gloveMat);

        // Four fingers are curved around the carton-facing edge rather than straight rods.
        float[] xOffsets = { -.030f, -.010f, .010f, .030f };
        float[] lengths = { .072f, .082f, .080f, .068f };
        for (int i=0;i<4;i++)
        {
            float x=xOffsets[i], len=lengths[i];
            Vector3 p0=new Vector3(x,-.002f,.040f);
            Vector3 p1=new Vector3(x*1.04f,-.004f,.040f+len*.38f);
            Vector3 p2=new Vector3(x*1.08f,-.012f,.040f+len*.62f);
            Vector3 p3=new Vector3(x*1.06f,-.024f,.040f+len*.68f);
            CreateTaperedFinger(hand.transform,"Finger_"+i+"_proximal",p0,p1,.0105f,.0095f,gloveMat);
            CreateTaperedFinger(hand.transform,"Finger_"+i+"_middle",p1,p2,.0095f,.0080f,gloveMat);
            CreateTaperedFinger(hand.transform,"Finger_"+i+"_curl",p2,p3,.0080f,.0065f,gloveMat);
            CreateEllipsoid("Finger_"+i+"_grip_pad",hand.transform,
                new Vector3(x*1.06f,-.023f,.055f+len*.76f),
                new Vector3(.008f,.003f,.009f),gloveDetailMat);
        }

        // Opposing thumb bends across the carton-facing edge to retain the grip.
        float side = isLeft ? -1f : 1f;
        Vector3 thumb0=new Vector3(side*.052f,-.001f,.012f);
        Vector3 thumb1=new Vector3(side*.078f,-.006f,.043f);
        Vector3 thumb2=new Vector3(side*.064f,-.019f,.067f);
        CreateTaperedFinger(hand.transform,"Thumb_base",thumb0,thumb1,.014f,.011f,gloveMat);
        CreateTaperedFinger(hand.transform,"Thumb_curl",thumb1,thumb2,.011f,.008f,gloveMat);

        GameObject cuff = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cuff.name="Wrist_Cuff"; cuff.transform.SetParent(hand.transform,false);
        cuff.transform.localPosition=new Vector3(0f,0f,-.070f);
        cuff.transform.localRotation=Quaternion.Euler(90f,0f,0f);
        cuff.transform.localScale=new Vector3(.070f,.020f,.070f);
        RemoveCollider(cuff); cuff.GetComponent<Renderer>().sharedMaterial=gloveDetailMat;
        return hand.transform;
    }

    GameObject CreateEllipsoid(string name, Transform parent, Vector3 position,
        Vector3 scale, Material material)
    {
        GameObject g=GameObject.CreatePrimitive(PrimitiveType.Sphere);
        g.name=name; g.transform.SetParent(parent,false);
        g.transform.localPosition=position; g.transform.localScale=scale;
        RemoveCollider(g); g.GetComponent<Renderer>().sharedMaterial=material;
        return g;
    }

    void CreateTaperedFinger(Transform parent, string name, Vector3 a, Vector3 b,
        float radiusA, float radiusB, Material material)
    {
        GameObject g=new GameObject(name);
        g.transform.SetParent(parent,false);
        Mesh mesh=BuildTaperedTube(b-a,radiusA,radiusB,10);
        g.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=g.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=material;
        g.transform.localPosition=(a+b)*.5f;
        g.transform.localRotation=Quaternion.FromToRotation(Vector3.up,(b-a).normalized);
    }

    Mesh BuildTaperedTube(Vector3 axis, float radiusA, float radiusB, int sides)
    {
        float length=axis.magnitude;
        float half=length*.5f;
        Vector3[] vertices=new Vector3[(sides+1)*2];
        Vector2[] uv=new Vector2[vertices.Length];
        int[] triangles=new int[sides*6];
        for(int ring=0;ring<2;ring++)
        {
            float y=ring==0 ? -half : half;
            float radius=ring==0 ? radiusA : radiusB;
            for(int i=0;i<=sides;i++)
            {
                float angle=(float)i/sides*Mathf.PI*2f;
                int index=ring*(sides+1)+i;
                vertices[index]=new Vector3(Mathf.Cos(angle)*radius,y,Mathf.Sin(angle)*radius);
                uv[index]=new Vector2((float)i/sides,ring);
            }
        }
        int ti=0;
        for(int i=0;i<sides;i++)
        {
            int a=i,b=i+1,c=sides+1+i,d=sides+2+i;
            triangles[ti++]=a; triangles[ti++]=c; triangles[ti++]=b;
            triangles[ti++]=b; triangles[ti++]=c; triangles[ti++]=d;
        }
        Mesh m=new Mesh(); m.vertices=vertices; m.uv=uv; m.triangles=triangles;
        m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }

    void UpdateArms()
    {
        if (heldBox != null) { SetHandsForCarry(); return; }
        if (leftGlove != null) leftGlove.localRotation = Quaternion.identity;
        if (rightGlove != null) rightGlove.localRotation = Quaternion.identity;
        UpdateArmGeometry();
    }

    void UpdateArmGeometry()
    {
        if (leftArm == null || rightArm == null || leftGlove == null || rightGlove == null) return;
        UpdateOneArm(true, leftUpperArm, leftElbow, leftArm, leftGlove);
        UpdateOneArm(false, rightUpperArm, rightElbow, rightArm, rightGlove);
    }

    void UpdateOneArm(bool left, Transform upper, Transform elbow, Transform forearm, Transform glove)
    {
        Vector3 shoulder = new Vector3(left ? -.19f : .19f, -.16f, .04f);
        Vector3 wrist = workerCamera.transform.InverseTransformPoint(glove.position);
        // Slight outward elbow bend gives the arm a human joint profile rather than one straight capsule.
        Vector3 elbowPoint = Vector3.Lerp(shoulder, wrist, .53f) +
            new Vector3(left ? -.045f : .045f, -.025f, -.035f);
        PositionArm(upper, shoulder, elbowPoint, .044f);
        PositionArm(forearm, elbowPoint, wrist, .036f);
        elbow.localPosition = elbowPoint;
    }

    static void PositionArm(Transform arm, Vector3 start, Vector3 end, float radius)
    {
        Vector3 delta = end - start;
        arm.localPosition = (start + end) * .5f;
        arm.localRotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);
        arm.localScale = new Vector3(radius, Mathf.Max(.045f, delta.magnitude * .55f), radius);
    }

    void SetXRProxyVisibility(bool visible)
    {
        if (leftTrackedHand != null) leftTrackedHand.gameObject.SetActive(visible);
        if (rightTrackedHand != null) rightTrackedHand.gameObject.SetActive(visible);
    }

    void SetDesktopArmsVisible(bool visible)
    {
        if (leftArm != null) leftArm.gameObject.SetActive(visible);
        if (rightArm != null) rightArm.gameObject.SetActive(visible);
        if (leftUpperArm != null) leftUpperArm.gameObject.SetActive(visible);
        if (rightUpperArm != null) rightUpperArm.gameObject.SetActive(visible);
        if (leftElbow != null) leftElbow.gameObject.SetActive(visible);
        if (rightElbow != null) rightElbow.gameObject.SetActive(visible);
        if (leftGlove != null) leftGlove.gameObject.SetActive(visible);
        if (rightGlove != null) rightGlove.gameObject.SetActive(visible);
    }

    void OnGUI()
    {
        if (!enabled || XRSettings.isDeviceActive) return;
        GUI.Box(new Rect(12, Screen.height - 112, 360, 100), "GOODS-TO-PERSON SKU HANDLING");
        GUI.Label(new Rect(24, Screen.height - 86, 336, 20), "WASD move   |   Hold RMB look   |   C crouch   |   Shift slow");
        GUI.Label(new Rect(24, Screen.height - 64, 336, 20), "E pick / place   |   R turn 90°   |   F ring scan");
        GUI.Label(new Rect(24, Screen.height - 42, 336, 28), taskPrompt);
    }

    static Material MakeMat(string name, Color c)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit"); if (s == null) s = Shader.Find("Standard");
        var m = new Material(s); m.name=name; m.color=c; return m;
    }
    static void RemoveCollider(GameObject g) { var c=g.GetComponent<Collider>(); if(c!=null) Destroy(c); }
}
