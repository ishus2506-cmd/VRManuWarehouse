using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

/// <summary>
/// Desktop first-person rehearsal for the e-commerce returns inspection task, before Quest approval.
/// WASD move, mouse look, E pick/release, Left Shift slow/precise walk, C crouch.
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
    public float pickReach = 1.40f;
    public float pickConeDegrees = 78f;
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
    bool weightConfirmed;
    int inspectionTurnCount;
    string currentGrade = "";
    Transform currentCell;
    Transform tapeDispenser;
    Transform labelPrinter;
    Quaternion carriedYawOffset = Quaternion.identity;
    Vector3 heldWorkPosition;
    Quaternion heldWorkRotation = Quaternion.identity;
    bool hasWorkSurfaceAnchor;
    Transform leftFinger1, leftFinger2, leftFinger3, rightFinger1, rightFinger2, rightFinger3;
    Material sleeveMat, gloveMat, gloveDetailMat;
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
        workCycleRecorder.nominalBoxMassKg = 0.65f;
        workCycleRecorder.taskId = "EcommerceReturns_InspectGradeRepack";
        workCycleRecorder.condition = "Manual_Returns_Inspection";
        ResolveCurrentReturnsCell();
        NormalizeInfeedStockPositions();
        if (leftTrackedHand == null || rightTrackedHand == null)
        {
            var q = GetComponent<QuestTrackingRig>();
            if (q != null) { leftTrackedHand = q.leftHand; rightTrackedHand = q.rightHand; }
        }

        // The editor repair configures the player capsule as a solid, non-trigger collider.
        // Movement still uses capsule casts to prevent tunnelling through static equipment.
        playerTrigger = GetComponent<CapsuleCollider>();
        rigBody = GetComponent<Rigidbody>();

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
        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            rightMouseLookActive = false;
            suppressRightMouseLookUntilRelease = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return;
        }

        // Click once inside the Game view to capture the pointer. While captured,
        // mouse motion continuously turns the worker; no right-button hold is needed.
        // Escape releases the pointer so the Editor can be used normally.
        if (Cursor.lockState != CursorLockMode.Locked)
        {
            if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                rightMouseLookActive = true;
            }
            return;
        }

        Vector2 delta = mouse.delta.ReadValue();
        if (delta.sqrMagnitude < .000001f) return;

        transform.Rotate(0f, delta.x * mouseSensitivity, 0f, Space.World);
        pitch = Mathf.Clamp(pitch - delta.y * mouseSensitivity, -78f, 78f);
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
            if (k.fKey.wasPressedThisFrame && !barcodeScanConfirmed)
                StartCoroutine(ScanReturnIdSequence());

            if (k.rKey.wasPressedThisFrame)
                StartCoroutine(InspectItemTurn());

            if (k.qKey.wasPressedThisFrame && !weightConfirmed)
                StartCoroutine(WeighItemSequence());

            if (k.digit1Key.wasPressedThisFrame) SelectDisposition("A");
            if (k.digit2Key.wasPressedThisFrame) SelectDisposition("B");
            if (k.digit3Key.wasPressedThisFrame) SelectDisposition("C");

            if (k.tKey.wasPressedThisFrame)
                StartCoroutine(RepackAndLabelSequence());

            if (k.eKey.wasPressedThisFrame)
            {
                if (workCycleRecorder != null && workCycleRecorder.IsReadyForPlacement)
                    StartCoroutine(PlaceSequence());
                else
                    Debug.Log("[OCRA Returns] Complete scan, three inspection turns, weighing, grade and repack/label before placement.", this);
            }
            return;
        }

        if (k.eKey.wasPressedThisFrame)
            StartCoroutine(PickSequence());
    }

    IEnumerator ScanReturnIdSequence()
    {
        if (heldBox == null || currentCell == null || actionBusy) yield break;
        actionBusy = true;

        // The return unit itself must be presented to the physical scan pad.
        // The previous implementation moved only the hand to the scanner while
        // leaving the item on the turntable, so no scan action was actually visible.
        Vector3 inspectionPosition = heldWorkPosition;
        Quaternion inspectionRotation = heldWorkRotation;
        Vector3 scannerPosition = currentCell.TransformPoint(new Vector3(-.82f, 1.070f, -.30f));
        Quaternion scannerRotation = currentCell.rotation;

        yield return MoveHeldItemToWorkSurface(scannerPosition, scannerRotation, .42f);
        yield return new WaitForSeconds(.20f);
        workCycleRecorder?.RegisterPhase("RETURN_ID_SCAN_CONFIRM");
        barcodeScanConfirmed = true;
        yield return MoveHeldItemToWorkSurface(inspectionPosition, inspectionRotation, .42f);
        actionBusy = false;
    }

    IEnumerator WeighItemSequence()
    {
        if (heldBox == null || currentCell == null || !barcodeScanConfirmed || inspectionTurnCount < 3)
            yield break;
        actionBusy = true;

        Vector3 inspectionPosition = heldWorkPosition;
        Quaternion inspectionRotation = heldWorkRotation;
        Vector3 scalePosition = currentCell.TransformPoint(new Vector3(.48f, 1.081f, -.27f));
        Quaternion scaleRotation = currentCell.rotation;

        yield return MoveHeldItemToWorkSurface(scalePosition, scaleRotation, .34f);
        yield return new WaitForSeconds(.70f);
        workCycleRecorder?.RegisterPhase("WEIGHT_CONFIRM");
        weightConfirmed = true;
        yield return MoveHeldItemToWorkSurface(inspectionPosition, inspectionRotation, .34f);
        actionBusy = false;
    }

    IEnumerator MoveHeldItemToWorkSurface(Vector3 targetPosition, Quaternion targetRotation, float duration)
    {
        if (heldBox == null) yield break;
        Vector3 startPosition = heldWorkPosition;
        Quaternion startRotation = heldWorkRotation;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            heldWorkPosition = Vector3.Lerp(startPosition, targetPosition, blend);
            heldWorkRotation = Quaternion.Slerp(startRotation, targetRotation, blend);
            heldBox.transform.SetPositionAndRotation(heldWorkPosition, heldWorkRotation);
            SetHandsForCarry();
            yield return null;
        }
        heldWorkPosition = targetPosition;
        heldWorkRotation = targetRotation;
        heldBox.transform.SetPositionAndRotation(heldWorkPosition, heldWorkRotation);
    }

    void SelectDisposition(string grade)
    {
        if (workCycleRecorder == null || !barcodeScanConfirmed || inspectionTurnCount < 3 || !weightConfirmed)
        {
            Debug.Log("[OCRA Returns] Grading is available after scan, three inspection turns and scale confirmation.", this);
            return;
        }
        if (workCycleRecorder.SelectGrade(grade))
        {
            currentGrade = grade;
            Debug.Log("[OCRA Returns] Grade " + grade + " selected.", this);
        }
    }

    IEnumerator InspectItemTurn()
    {
        if (heldBox == null || actionBusy || !barcodeScanConfirmed) yield break;
        actionBusy = true;
        Quaternion start = heldWorkRotation;
        Quaternion target = start * Quaternion.Euler(0f, 90f, 0f);
        Vector3 position = heldWorkPosition;
        float elapsed = 0f;
        const float duration = .42f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            heldBox.transform.SetPositionAndRotation(position, Quaternion.Slerp(start, target, blend));
            heldWorkRotation = Quaternion.Slerp(start, target, blend);
            SetHandsForCarry();
            yield return null;
        }
        heldWorkRotation = target;
        heldBox.transform.SetPositionAndRotation(heldWorkPosition, heldWorkRotation);
        inspectionTurnCount++;
        workCycleRecorder?.RegisterPhase("INSPECTION_TURN_90");
        actionBusy = false;
    }

    IEnumerator RepackAndLabelSequence()
    {
        if (heldBox == null || string.IsNullOrEmpty(currentGrade) || workCycleRecorder == null || workCycleRecorder.IsReadyForPlacement)
            yield break;
        if (!barcodeScanConfirmed || inspectionTurnCount < 3 || !weightConfirmed)
            yield break;

        actionBusy = true;
        Vector3 rightRest = rightGlove.position;
        Quaternion rightRotation = rightGlove.rotation;
        Vector3 tapePoint = tapeDispenser != null ? tapeDispenser.position + Vector3.up * .10f :
            workerCamera.transform.TransformPoint(new Vector3(.30f, -.30f, .42f));
        Vector3 labelPoint = labelPrinter != null ? labelPrinter.position + Vector3.up * .03f :
            workerCamera.transform.TransformPoint(new Vector3(-.30f, -.28f, .42f));
        Vector3 productTop = heldBox.transform.position + Vector3.up * .07f;

        yield return MoveOneHand(rightGlove, tapePoint, Quaternion.LookRotation(workerCamera.transform.forward, Vector3.up), .24f);
        workCycleRecorder?.RegisterPhase("TAPE_DISPENSER_CONTACT");
        AnimateFingerCurl(.35f);
        yield return MoveOneHand(rightGlove, productTop, rightRotation, .36f);
        yield return MoveOneHand(rightGlove, labelPoint, Quaternion.LookRotation(workerCamera.transform.forward, Vector3.up), .24f);
        workCycleRecorder?.RegisterPhase("LABEL_APPLY_CONTACT");
        AnimateFingerCurl(.18f);
        yield return MoveOneHand(rightGlove, productTop, rightRotation, .28f);
        rightGlove.SetPositionAndRotation(rightRest, rightRotation);
        SetHandsForCarry();

        workCycleRecorder?.RegisterPhase("REPACK_AND_LABEL_COMPLETE");
        actionBusy = false;
    }

    IEnumerator MoveOneHand(Transform hand, Vector3 targetPosition, Quaternion targetRotation, float duration)
    {
        Vector3 startPosition = hand.position;
        Quaternion startRotation = hand.rotation;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            hand.SetPositionAndRotation(Vector3.Lerp(startPosition, targetPosition, blend),
                Quaternion.Slerp(startRotation, targetRotation, blend));
            UpdateArmGeometry();
            yield return null;
        }
        hand.SetPositionAndRotation(targetPosition, targetRotation);
    }

    IEnumerator PickSequence()
    {
        OCRABox candidate = FindReachableBox();
        if (candidate != null && candidate.transform.parent != null)
        {
            currentCell = candidate.transform.parent;
            tapeDispenser = FindNamedChild(currentCell, "Tape dispenser");
            labelPrinter = FindNamedChild(currentCell, "Label printer output slot");
        }
        if (candidate == null)
        {
            Debug.Log("OCRA Returns: no item is within reach of the infeed tote.", this);
            yield break;
        }
        actionBusy = true;
        cartonOrientedForScan = false;
        barcodeScanConfirmed = false;
        weightConfirmed = false;
        inspectionTurnCount = 0;
        currentGrade = "";
        hasWorkSurfaceAnchor = false;
        workCycleRecorder?.RegisterPickStart(candidate);

        // Reach from the actual infeed tote with both hands. The item then travels
        // in front of the torso and is set down on the inspection turntable.
        yield return MoveHandsToWorldBox(candidate, reachDuration);
        workCycleRecorder?.RegisterPhase("BILATERAL_GRIP_ESTABLISHED");
        heldBox = candidate;
        heldBody = heldBox.GetComponent<Rigidbody>();
        if (heldBody != null)
        {
            heldBody.linearVelocity = Vector3.zero;
            heldBody.angularVelocity = Vector3.zero;
            heldBody.isKinematic = true;
        }
        heldBox.held = true;
        actionRecorder?.BeginPick(heldBox);

        Vector3 startPos = heldBox.transform.position;
        Quaternion startRot = heldBox.transform.rotation;
        Vector3 tablePosition = currentCell != null
            ? currentCell.TransformPoint(new Vector3(0f, 1.076f, 0f))
            : startPos + Vector3.up * .16f;
        Quaternion tableRotation = currentCell != null
            ? currentCell.rotation
            : Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

        // Lift vertically clear of the tote first, then travel over the clear
        // workbench approach, then lower onto the turntable. This prevents the
        // carton being dragged sideways through adjacent rack uprights/stock.
        Vector3 liftPoint = startPos + Vector3.up * .34f;
        Vector3 approachPoint = tablePosition + Vector3.up * .30f;
        const float duration = .92f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float blend = Mathf.Clamp01(elapsed / duration);
            Vector3 position;
            if (blend < .30f)
                position = Vector3.Lerp(startPos, liftPoint, Mathf.SmoothStep(0f, 1f, blend / .30f));
            else if (blend < .78f)
                position = Vector3.Lerp(liftPoint, approachPoint, Mathf.SmoothStep(0f, 1f, (blend - .30f) / .48f));
            else
                position = Vector3.Lerp(approachPoint, tablePosition, Mathf.SmoothStep(0f, 1f, (blend - .78f) / .22f));
            Quaternion rotation = Quaternion.Slerp(startRot, tableRotation, Mathf.SmoothStep(0f, 1f, blend));
            heldBox.transform.SetPositionAndRotation(position, rotation);
            SetHandsForCarry();
            yield return null;
        }

        heldWorkPosition = tablePosition;
        heldWorkRotation = tableRotation;
        hasWorkSurfaceAnchor = true;
        heldBox.transform.SetPositionAndRotation(heldWorkPosition, heldWorkRotation);
        workCycleRecorder?.RegisterPhase("ITEM_SET_ON_INSPECTION_TURNTABLE");
        actionBusy = false;
    }

    IEnumerator PlaceSequence()
    {
        if (heldBox == null || workCycleRecorder == null || !workCycleRecorder.IsReadyForPlacement)
            yield break;
        Vector3 target = FindDestinationToteCenter(heldBox);
        if (heldBox == null || (target - heldBox.transform.position).sqrMagnitude < 0.000001f)
            yield break;
        actionBusy = true;
        Vector3 start = heldBox.transform.position;
        Quaternion startRot = heldBox.transform.rotation;
        Quaternion endRot = startRot;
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
        heldWorkPosition = target;
        heldWorkRotation = endRot;
        hasWorkSurfaceAnchor = false;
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
        hasWorkSurfaceAnchor = false;
        cartonOrientedForScan = false;
        barcodeScanConfirmed = false;
        weightConfirmed = false;
        inspectionTurnCount = 0;
        currentGrade = "";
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
            AnimateFingerCurl(Mathf.Lerp(.78f, 0f, e));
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
            AnimateFingerCurl(.04f);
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
        string binName = workCycleRecorder != null ? workCycleRecorder.DestinationBinName : "";
        Transform destination = null;
        if (cell != null && !string.IsNullOrEmpty(binName))
        {
            foreach (Transform child in cell)
                if (child != null && child.name == binName) { destination = child; break; }
        }
        if (destination == null)
        {
            Debug.LogError("[OCRA Returns] The selected disposition bin is missing from this workcell.", this);
            return box != null ? box.transform.position : transform.position;
        }

        Bounds itemBounds = GetBoxBounds(box);
        Vector3 slot = destination.name == "Outfeed tote"
            ? destination.TransformPoint(box.outputToteLocalOffset)
            : destination.position;
        Collider binFloor = destination.GetComponent<Collider>();
        float floorTop = destination.name == "Outfeed tote"
            ? destination.position.y - destination.lossyScale.y * .5f + .04f
            : binFloor != null ? binFloor.bounds.max.y : destination.position.y;
        return new Vector3(slot.x, floorTop + itemBounds.extents.y + .008f, slot.z);
    }

    void NormalizeInfeedStockPositions()
    {
        if (currentCell == null) ResolveCurrentReturnsCell();
        if (currentCell == null) return;
        Transform tote = FindNamedChild(currentCell, "Infeed tote");
        if (tote == null) return;

        // Keep each light return unit visibly above the open tote rim at a
        // reachable presentation height. This also repairs an already-saved
        // scene when the worker starts, without requiring the editor menu again.
        float presentationY = tote.position.y + tote.lossyScale.y * .5f + .13f;
        foreach (OCRABox item in currentCell.GetComponentsInChildren<OCRABox>(true))
        {
            if (item == null || !item.name.StartsWith("RETURNS_ITEM_0_65KG")) continue;
            if (!item.gameObject.activeInHierarchy) continue;
            Vector3 p = item.transform.position;
            p.y = presentationY;
            item.transform.position = p;
            Rigidbody body = item.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = true;
            }
        }
    }

    OCRABox FindReachableBox()
    {
        if (workerCamera == null) return null;
        if (currentCell == null) ResolveCurrentReturnsCell();
        NormalizeInfeedStockPositions();

        // Only stock in this operator's assigned tote is selectable. Distance is
        // measured to the actual collider, not a camera cone, so looking down into
        // the tote cannot make a visible carton unselectable.
        Transform tote = currentCell != null ? FindNamedChild(currentCell, "Infeed tote") : null;
        if (tote == null) return null;

        OCRABox[] items = currentCell.GetComponentsInChildren<OCRABox>(true);
        OCRABox best = null;
        float bestDistance = float.MaxValue;
        Vector3 handMidpoint = (leftGlove.position + rightGlove.position) * .5f;
        foreach (OCRABox item in items)
        {
            if (item == null || !item.gameObject.activeInHierarchy || item.held ||
                !item.name.StartsWith("RETURNS_ITEM_0_65KG")) continue;
            Bounds bounds = GetBoxBounds(item);
            float distanceToHands = Vector3.Distance(handMidpoint, bounds.ClosestPoint(handMidpoint));
            float distanceToOperator = Vector3.Distance(transform.position, bounds.ClosestPoint(transform.position));
            float score = Mathf.Min(distanceToHands, distanceToOperator + .15f);
            if (score < bestDistance && score <= 2.25f)
            {
                bestDistance = score;
                best = item;
            }
        }
        return best;
    }

    void UpdateHeldBox()
    {
        if (heldBox == null || actionBusy) return;
        if (!hasWorkSurfaceAnchor)
        {
            // Defensive fallback only during the short reach/lift transition.
            heldWorkPosition = heldBox.transform.position;
            heldWorkRotation = heldBox.transform.rotation;
            hasWorkSurfaceAnchor = true;
        }
        heldBox.transform.SetPositionAndRotation(heldWorkPosition, heldWorkRotation);
        SetHandsForCarry();
    }

    void SetHandsForCarry()
    {
        if (heldBox == null) return;
        GetSideGripPose(heldBox, true, out Vector3 leftPos, out Quaternion leftRot);
        GetSideGripPose(heldBox, false, out Vector3 rightPos, out Quaternion rightRot);
        leftGlove.SetPositionAndRotation(leftPos, leftRot);
        rightGlove.SetPositionAndRotation(rightPos, rightRot);
        AnimateFingerCurl(.78f);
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
        ConfigureFingerRig(leftGlove, true);
        ConfigureFingerRig(rightGlove, false);

        leftGlove.localPosition = new Vector3(-.245f,-.345f,.56f);
        rightGlove.localPosition = new Vector3(.245f,-.345f,.56f);
        leftHandRestLocal = leftGlove.localPosition;
        rightHandRestLocal = rightGlove.localPosition;
        leftHandRestRotation = leftGlove.localRotation;
        rightHandRestRotation = rightGlove.localRotation;
        UpdateArmGeometry();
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

        // The wrist root is separate from the anatomical finger pivots. Each
        // finger has nested MCP, PIP and DIP transforms so flexion is visible.
        CreateEllipsoid("Glove_Palm", hand.transform,
            new Vector3(0f, 0f, .004f), new Vector3(.070f, .022f, .080f), gloveMat);

        float[] xOffsets = { -.030f, -.010f, .010f, .030f };
        float[] proximalLengths = { .034f, .038f, .037f, .032f };
        float[] middleLengths = { .026f, .029f, .028f, .024f };
        float[] distalLengths = { .019f, .021f, .020f, .018f };
        for (int i = 0; i < 4; i++)
        {
            string prefix = "Finger_" + i;
            Transform mcp = CreateFingerPivot(hand.transform, prefix + "_proximal",
                new Vector3(xOffsets[i], -.002f, .038f));
            CreateFingerSegment(mcp, prefix + "_proximal_mesh", proximalLengths[i], .0095f);

            Transform pip = CreateFingerPivot(mcp, prefix + "_middle",
                new Vector3(0f, 0f, proximalLengths[i]));
            CreateFingerSegment(pip, prefix + "_middle_mesh", middleLengths[i], .0085f);

            Transform dip = CreateFingerPivot(pip, prefix + "_curl",
                new Vector3(0f, 0f, middleLengths[i]));
            CreateFingerSegment(dip, prefix + "_distal_mesh", distalLengths[i], .007f);
            CreateEllipsoid(prefix + "_grip_pad", dip,
                new Vector3(0f, -.002f, distalLengths[i] * .86f),
                new Vector3(.010f, .004f, .011f), gloveDetailMat);
        }

        float side = isLeft ? -1f : 1f;
        Transform thumbBase = CreateFingerPivot(hand.transform, "Thumb_base",
            new Vector3(side * .050f, -.001f, .006f));
        thumbBase.localRotation = Quaternion.Euler(0f, isLeft ? 36f : -36f, 0f);
        CreateFingerSegment(thumbBase, "Thumb_base_mesh", .038f, .011f);
        Transform thumbCurl = CreateFingerPivot(thumbBase, "Thumb_curl",
            new Vector3(0f, 0f, .038f));
        CreateFingerSegment(thumbCurl, "Thumb_distal_mesh", .030f, .0085f);

        GameObject cuff = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cuff.name = "Wrist_Cuff";
        cuff.transform.SetParent(hand.transform, false);
        cuff.transform.localPosition = new Vector3(0f, 0f, -.070f);
        cuff.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        cuff.transform.localScale = new Vector3(.070f, .020f, .070f);
        RemoveCollider(cuff);
        cuff.GetComponent<Renderer>().sharedMaterial = gloveDetailMat;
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

    Transform[][] leftFingerJoints = new Transform[4][];
    Transform[][] rightFingerJoints = new Transform[4][];
    Transform[] leftThumbJoints = new Transform[2];
    Transform[] rightThumbJoints = new Transform[2];

    void ConfigureFingerRig(Transform hand, bool isLeft)
    {
        Transform[][] sets = isLeft ? leftFingerJoints : rightFingerJoints;
        for (int i = 0; i < 4; i++)
        {
            string prefix = "Finger_" + i;
            sets[i] = new Transform[] {
                hand.Find(prefix + "_proximal"),
                hand.Find(prefix + "_proximal/" + prefix + "_middle"),
                hand.Find(prefix + "_proximal/" + prefix + "_middle/" + prefix + "_curl")
            };
        }

        Transform[] thumb = isLeft ? leftThumbJoints : rightThumbJoints;
        thumb[0] = hand.Find("Thumb_base");
        thumb[1] = hand.Find("Thumb_base/Thumb_curl");
    }

    void AnimateFingerCurl(float curl01, float spread = 0f)
    {
        curl01 = Mathf.Clamp01(curl01);
        AnimateOneHand(leftFingerJoints, leftThumbJoints, curl01, spread, true);
        AnimateOneHand(rightFingerJoints, rightThumbJoints, curl01, spread, false);
    }

    void AnimateOneHand(Transform[][] fingers, Transform[] thumb, float curl01, float spread, bool left)
    {
        if (fingers == null) return;
        float[] curlBias = { .92f, 1f, .96f, .86f };
        for (int i = 0; i < fingers.Length; i++)
        {
            Transform[] joints = fingers[i];
            if (joints == null) continue;
            float curl = curl01 * curlBias[i];
            // Flexion increases from MCP to PIP to DIP, producing a wrapping grip
            // instead of rotating the old static finger meshes in place.
            if (joints.Length > 0 && joints[0] != null)
                joints[0].localRotation = Quaternion.Euler(24f * curl, 0f, (left ? -1f : 1f) * spread);
            if (joints.Length > 1 && joints[1] != null)
                joints[1].localRotation = Quaternion.Euler(48f * curl, 0f, 0f);
            if (joints.Length > 2 && joints[2] != null)
                joints[2].localRotation = Quaternion.Euler(38f * curl, 0f, 0f);
        }

        if (thumb != null)
        {
            float sideYaw = left ? 36f : -36f;
            if (thumb.Length > 0 && thumb[0] != null)
                thumb[0].localRotation = Quaternion.Euler(16f * curl01, sideYaw, 0f);
            if (thumb.Length > 1 && thumb[1] != null)
                thumb[1].localRotation = Quaternion.Euler(42f * curl01, 0f, 0f);
        }
    }

    Transform CreateFingerPivot(Transform parent, string name, Vector3 localPosition)
    {
        GameObject pivot = new GameObject(name);
        pivot.transform.SetParent(parent, false);
        pivot.transform.localPosition = localPosition;
        pivot.transform.localRotation = Quaternion.identity;
        return pivot.transform;
    }

    void CreateFingerSegment(Transform parent, string name, float length, float radius)
    {
        GameObject segment = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        segment.name = name;
        segment.transform.SetParent(parent, false);
        segment.transform.localPosition = new Vector3(0f, 0f, length * .5f);
        segment.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        segment.transform.localScale = new Vector3(radius * 2f, length * .5f, radius * 2f);
        RemoveCollider(segment);
        segment.GetComponent<Renderer>().sharedMaterial = gloveMat;
    }

    // Keep the desktop preview's complete shoulder-to-wrist chain in sync with
    // the animated hands. These helpers were accidentally dropped during the
    // finger-rig refactor, leaving ten unresolved method references.
    void UpdateArms()
    {
        if (heldBox != null)
        {
            AnimateFingerCurl(.78f);
            UpdateArmGeometry();
            return;
        }

        AnimateFingerCurl(0f);
        if (leftGlove != null) leftGlove.localRotation = leftHandRestRotation;
        if (rightGlove != null) rightGlove.localRotation = rightHandRestRotation;
        UpdateArmGeometry();
    }

    void UpdateArmGeometry()
    {
        if (workerCamera == null || leftArm == null || rightArm == null ||
            leftGlove == null || rightGlove == null) return;
        UpdateOneArm(true, leftUpperArm, leftElbow, leftArm, leftGlove);
        UpdateOneArm(false, rightUpperArm, rightElbow, rightArm, rightGlove);
    }

    void UpdateOneArm(bool left, Transform upper, Transform elbow, Transform forearm, Transform glove)
    {
        if (upper == null || elbow == null || forearm == null || glove == null) return;
        Vector3 shoulder = new Vector3(left ? -.19f : .19f, -.16f, .04f);
        Vector3 wrist = workerCamera.transform.InverseTransformPoint(glove.position);
        Vector3 elbowPoint = Vector3.Lerp(shoulder, wrist, .53f) +
            new Vector3(left ? -.045f : .045f, -.025f, -.035f);
        PositionArm(upper, shoulder, elbowPoint, .043f);
        PositionArm(forearm, elbowPoint, wrist, .038f);
        elbow.localPosition = elbowPoint;
    }

    static void PositionArm(Transform arm, Vector3 start, Vector3 end, float radius)
    {
        Vector3 delta = end - start;
        arm.localPosition = (start + end) * .5f;
        if (delta.sqrMagnitude > .000001f)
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
        if (leftUpperArm != null) leftUpperArm.gameObject.SetActive(visible);
        if (rightUpperArm != null) rightUpperArm.gameObject.SetActive(visible);
        if (leftArm != null) leftArm.gameObject.SetActive(visible);
        if (rightArm != null) rightArm.gameObject.SetActive(visible);
        if (leftElbow != null) leftElbow.gameObject.SetActive(visible);
        if (rightElbow != null) rightElbow.gameObject.SetActive(visible);
        if (leftGlove != null) leftGlove.gameObject.SetActive(visible);
        if (rightGlove != null) rightGlove.gameObject.SetActive(visible);
        if (visible) UpdateArmGeometry();
    }

    void ResolveCurrentReturnsCell()
    {
        GameObject a = GameObject.Find("PACK_CELL_A");
        GameObject b = GameObject.Find("PACK_CELL_B");
        if (a == null && b == null) return;
        float da = a != null ? HorizontalDistance(transform.position, a.transform.position) : float.MaxValue;
        float db = b != null ? HorizontalDistance(transform.position, b.transform.position) : float.MaxValue;
        currentCell = da <= db ? a.transform : b.transform;
        tapeDispenser = FindNamedChild(currentCell, "Tape dispenser");
        labelPrinter = FindNamedChild(currentCell, "Label printer output slot");
    }

    static Transform FindNamedChild(Transform parent, string name)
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

    static Material MakeMat(string name, Color c)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit"); if (s == null) s = Shader.Find("Standard");
        var m = new Material(s); m.name=name; m.color=c; return m;
    }
    static void RemoveCollider(GameObject g) { var c=g.GetComponent<Collider>(); if(c!=null) Destroy(c); }
}
