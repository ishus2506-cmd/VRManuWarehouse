using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
// XR device types are fully qualified below to avoid InputSystem/XR namespace collisions.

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
    public float mouseSensitivity = 0.18f;
    public float keyboardTurnSpeed = 135f;
    public float walkAcceleration = 9f;
    public float walkDeceleration = 12f;
    public float gravity = -18f;
    public float standingCameraHeight = 1.65f;
    public float crouchedCameraHeight = 1.18f;
    public float bodyRadius = 0.24f;

    [Header("Manual handling")]
    public float pickReach = 1.8f;
    public float pickConeDegrees = 65f;
    public Vector3 carryOffset = new Vector3(0f, -0.28f, 0.72f);
    public float reachDuration = 0.38f;
    public float liftDuration = 0.52f;
    public float placeForwardDistance = 0.82f;
    public float placeReach = 1.65f;

    Rigidbody rigBody;
    CapsuleCollider playerTrigger;
    Vector3 planarVelocity;
    Vector3 cameraBaseLocalPosition;
    float walkCyclePhase;
    float walkBobOffset;
    float handSwingOffset;
    bool mouseLookCaptured = true;
    OCRABox heldBox;
    Rigidbody heldBody;
    Quaternion heldBoxRotationOffset = Quaternion.identity;
    float pitch;
    float verticalVelocity;
    float cameraHeight;
    bool crouchHeld;
    bool xrWasActive;
    bool actionBusy;
    int nextRequiredOrderLine = 1;
    int completedOrdersThisSession;
    Transform leftArm, rightArm, leftUpperArm, rightUpperArm, leftElbow, rightElbow, leftGlove, rightGlove;
    bool itemReorientedForTote;
    int returnsStage; // 0 incoming; 1 inspection; 2 inspected; 3 tested; 4 carry to disposition
    OCRABox activeReturnItem;
    int selectedDisposition = -1;
    int inspectionRotations;
    bool xrRightGripWasPressed;
    bool xrRightPrimaryWasPressed;
    bool xrRightSecondaryWasPressed;
    bool xrLeftTriggerWasPressed;
    bool xrLeftPrimaryWasPressed;
    bool xrLeftSecondaryWasPressed;
    Transform xrHoldingHand;
    Vector3 xrHoldLocalOffset;
    Quaternion xrHoldLocalRotation;
    TextMesh taskHudText;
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
        workCycleRecorder.taskId = "Manual_Returns_Inspection_Test_Disposition";
        workCycleRecorder.condition = "Fixed_Inspection_Workstation";
        if (leftTrackedHand == null || rightTrackedHand == null)
        {
            var q = GetComponent<QuestTrackingRig>();
            if (q != null) { leftTrackedHand = q.leftHand; rightTrackedHand = q.rightHand; }
        }

        // Preserve the existing trigger capsule and kinematic Rigidbody because safety-zone
        // trigger events depend on the Player collider. Movement uses capsule casts instead.
        playerTrigger = GetComponent<CapsuleCollider>();
        rigBody = GetComponent<Rigidbody>();

        // The open source tray presents stock across a 900 mm working width.
        // The checked-in scene serializes the old 1.15 m reach and low carry pose,
        // so raise these legacy overrides to the current packing-cell setup.
        pickReach = Mathf.Max(pickReach, 1.8f);
        if (carryOffset.y < -.45f || carryOffset.z < .55f || carryOffset.z > .90f)
            carryOffset = new Vector3(0f, -.28f, .72f);

        // The warehouse scene was saved with FreezeRotationX/Y/Z (112). That prevents
        // the worker root from yawing. Keep it upright, but explicitly allow Y rotation.
        if (rigBody != null)
        {
            rigBody.constraints =
                (rigBody.constraints & ~RigidbodyConstraints.FreezeRotationY) |
                RigidbodyConstraints.FreezeRotationX |
                RigidbodyConstraints.FreezeRotationZ;
        }

        cameraHeight = standingCameraHeight;
        var lp = workerCamera.transform.localPosition; lp.y = standingCameraHeight; workerCamera.transform.localPosition = lp;
        cameraBaseLocalPosition = workerCamera.transform.localPosition;
        CreateDesktopArms();
        CreateTaskHud();
        // The legacy per-hand grab scripts implement unrestricted pick-and-drop.
        // Disable them so the shared returns task state machine owns Quest releases.
        foreach (XRHandBoxGrab legacyGrab in FindObjectsByType<XRHandBoxGrab>(FindObjectsSortMode.None))
            if (legacyGrab != null) legacyGrab.enabled = false;

        OCRAExposureMonitor exposure = FindFirstObjectByType<OCRAExposureMonitor>();
        if (exposure != null)
        {
            exposure.headOrUpperTrunkProxy = workerCamera.transform;
            bool usingXRHands = UnityEngine.XR.XRSettings.isDeviceActive && UnityEngine.XR.XRSettings.loadedDeviceName != "";
            exposure.leftHand = usingXRHands && leftTrackedHand != null ? leftTrackedHand : leftGlove;
            exposure.rightHand = usingXRHands && rightTrackedHand != null ? rightTrackedHand : rightGlove;
        }
        if (actionRecorder != null)
        {
            actionRecorder.head = workerCamera.transform;
            bool usingXRHands = UnityEngine.XR.XRSettings.isDeviceActive && UnityEngine.XR.XRSettings.loadedDeviceName != "";
            actionRecorder.leftHand = usingXRHands && leftTrackedHand != null ? leftTrackedHand : leftGlove;
            actionRecorder.rightHand = usingXRHands && rightTrackedHand != null ? rightTrackedHand : rightGlove;
        }
        CaptureMouseForLook();
        xrWasActive = UnityEngine.XR.XRSettings.isDeviceActive;
        SetXRProxyVisibility(xrWasActive);
    }

    void Update()
    {
        bool xrActive = UnityEngine.XR.XRSettings.isDeviceActive && UnityEngine.XR.XRSettings.loadedDeviceName != "";
        if (xrActive != xrWasActive)
        {
            SetXRProxyVisibility(xrActive);
            xrWasActive = xrActive;
        }
        // Do not disable desktop locomotion merely because a Quest is connected.
        // Root movement/yaw remain available from keyboard/mouse; XR still owns head
        // and hand poses and the XR grab path when an HMD is active.
        SetDesktopArmsVisible(!xrActive);
        HandleMouseLook();
        HandleMovement();
        UpdateWalkingMotion();
        RefreshTaskHud(xrActive);

        if (xrActive)
        {
            HandleXRTaskInput();
            UpdateXRHeldBox();
        }
        else
        {
            HandleTaskInput();
            UpdateHeldBox();
            UpdateArms();
        }
    }

    // Standard first-person mouse look: the cursor is captured when Play starts.
    // Escape releases it for physical panel clicks; clicking the scene away from a
    // button captures it again. Left-clicking a real machine button never steals focus.
    void CaptureMouseForLook()
    {
        mouseLookCaptured = true;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void ReleaseMouseForControls()
    {
        mouseLookCaptured = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    bool PointerIsOverMachineButton(Vector2 screenPosition)
    {
        if (workerCamera == null) return false;
        Ray ray = workerCamera.ScreenPointToRay(screenPosition);
        if (!Physics.Raycast(ray, out RaycastHit hit, 10f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return false;
        return hit.collider != null && hit.collider.name.StartsWith("OCRA_BUTTON_");
    }

    void HandleMouseLook()
    {
        Mouse mouse = Mouse.current;
        Keyboard keyboard = Keyboard.current;

        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            if (mouseLookCaptured) ReleaseMouseForControls();
            else CaptureMouseForLook();
        }

        if (!mouseLookCaptured && mouse != null && mouse.leftButton.wasPressedThisFrame &&
            !PointerIsOverMachineButton(mouse.position.ReadValue()))
        {
            CaptureMouseForLook();
        }

        float yawDelta = 0f;
        if (mouseLookCaptured && mouse != null)
        {
            if (Cursor.lockState != CursorLockMode.Locked)
                CaptureMouseForLook();

            Vector2 delta = mouse.delta.ReadValue();
            yawDelta += delta.x * mouseSensitivity;
            pitch = Mathf.Clamp(pitch - delta.y * mouseSensitivity, -78f, 78f);
            workerCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        if (keyboard != null)
        {
            if (keyboard.leftArrowKey.isPressed) yawDelta -= keyboardTurnSpeed * Time.deltaTime;
            if (keyboard.rightArrowKey.isPressed) yawDelta += keyboardTurnSpeed * Time.deltaTime;
        }

        if (Mathf.Abs(yawDelta) > 0.0001f)
            RotateWorkerYaw(yawDelta);
    }

    void RotateWorkerYaw(float degrees)
    {
        Quaternion target = Quaternion.Euler(0f, transform.eulerAngles.y + degrees, 0f);
        if (rigBody != null && rigBody.isKinematic)
            rigBody.rotation = target;
        else
            transform.rotation = target;
    }

    void OnDisable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus && mouseLookCaptured) CaptureMouseForLook();
        else if (!hasFocus) ReleaseMouseForControls();
    }

    void HandleMovement()
    {
        var k = Keyboard.current;
        if (k == null) return;
        crouchHeld = k.cKey.isPressed;
        float targetHeight = crouchHeld ? crouchedCameraHeight : (heldBox != null ? 1.48f : standingCameraHeight);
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
        Vector3 desiredVelocity = (transform.forward * input.y + transform.right * input.x) * speed;
        float response = desiredVelocity.sqrMagnitude > 0.0001f ? walkAcceleration : walkDeceleration;
        planarVelocity = Vector3.MoveTowards(planarVelocity, desiredVelocity, response * Time.deltaTime);
        Vector3 displacement = planarVelocity * Time.deltaTime;
        if (displacement.sqrMagnitude > 0.000001f)
        {
            // Lift the sweep capsule off the floor and leave a small clearance.
            // A cast tangent to the slab can return zero-distance floor contacts and
            // prevent consecutive movement frames on some Unity/macOS setups.
            Vector3 bottom = transform.position + Vector3.up * (crouchHeld ? .29f : .30f);
            Vector3 top = transform.position + Vector3.up * (crouchHeld ? 1.12f : 1.50f);
            float sweepRadius = Mathf.Max(.12f, bodyRadius - .02f);
            float distance = displacement.magnitude;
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
                    bottom + resolved, top + resolved, sweepRadius, moveDir,
                    remainingDistance + 0.04f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore);
                foreach (RaycastHit candidateHit in hits)
                {
                    if (candidateHit.collider == null) continue;
                    Transform hitTransform = candidateHit.collider.transform;
                    if (hitTransform == transform || hitTransform.IsChildOf(transform)) continue;
                    if (candidateHit.collider.isTrigger) continue;
                    // The capsule's lower sphere is tangent to the concrete floor.
                    // Ignore upward-facing floor contacts during horizontal movement,
                    // otherwise a zero-distance ground hit can stop the sweep completely.
                    if (Mathf.Abs(moveDir.y) < 0.05f && candidateHit.normal.y > 0.55f)
                        continue;

                    // Painted lane strips and flush floor markings are thin colliders.
                    // They sit inside the lower capsule volume by design and must not
                    // behave like walls. Keep full-height boxes, rails and machinery solid.
                    Bounds hitBounds = candidateHit.collider.bounds;
                    if (hitBounds.size.y <= 0.08f &&
                        hitBounds.max.y <= transform.position.y + 0.10f)
                        continue;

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
            if (rigBody != null && rigBody.isKinematic)
                rigBody.position = next;
            else
                transform.position = next;
        }
    }

    void UpdateWalkingMotion()
    {
        float movementAmount = Mathf.Clamp01(planarVelocity.magnitude / Mathf.Max(0.1f, walkSpeed));
        if (heldBox == null && movementAmount > 0.01f)
            walkCyclePhase += Time.deltaTime * Mathf.Lerp(5.8f, 9.2f, movementAmount);

        float targetBob = heldBox == null ? Mathf.Sin(walkCyclePhase * 2f) * 0.018f * movementAmount : 0f;
        float targetSway = heldBox == null ? Mathf.Sin(walkCyclePhase) * 0.012f * movementAmount : 0f;
        walkBobOffset = Mathf.Lerp(walkBobOffset, targetBob, Time.deltaTime * 10f);
        handSwingOffset = Mathf.Lerp(handSwingOffset, targetSway, Time.deltaTime * 10f);

        Vector3 cameraPosition = workerCamera.transform.localPosition;
        cameraPosition.x = cameraBaseLocalPosition.x + handSwingOffset * 0.35f;
        cameraPosition.y = cameraHeight + walkBobOffset;
        cameraPosition.z = cameraBaseLocalPosition.z;
        workerCamera.transform.localPosition = cameraPosition;

        if (heldBox == null && leftGlove != null && rightGlove != null)
        {
            leftGlove.localPosition = leftHandRestLocal + new Vector3(handSwingOffset, 0f, 0f);
            rightGlove.localPosition = rightHandRestLocal - new Vector3(handSwingOffset, 0f, 0f);
        }
    }

    // No screen-space instructions: task guidance is mounted physically at the
    // workstation so the operator can read it in the same space as the equipment.
    void CreateTaskHud() { }

    void RefreshTaskHud(bool xrActive) { }

    void HandleXRTaskInput()
    {
        UnityEngine.XR.InputDevice right = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.RightHand);
        UnityEngine.XR.InputDevice left = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.LeftHand);

        // Initialize every feature result before the short-circuit device checks.
        // This avoids definite-assignment errors when a controller is disconnected.
        bool gripValue = false;
        bool rightPrimaryValue = false;
        bool rightSecondaryValue = false;
        bool leftTriggerValue = false;
        bool leftPrimaryValue = false;
        bool leftSecondaryValue = false;

        bool grip = right.isValid &&
            right.TryGetFeatureValue(UnityEngine.XR.CommonUsages.gripButton, out gripValue) && gripValue;
        bool rightPrimary = right.isValid &&
            right.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out rightPrimaryValue) && rightPrimaryValue;
        bool rightSecondary = right.isValid &&
            right.TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton, out rightSecondaryValue) && rightSecondaryValue;
        bool leftTrigger = left.isValid &&
            left.TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton, out leftTriggerValue) && leftTriggerValue;
        bool leftPrimary = left.isValid &&
            left.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out leftPrimaryValue) && leftPrimaryValue;
        bool leftSecondary = left.isValid &&
            left.TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton, out leftSecondaryValue) && leftSecondaryValue;

        if (grip && !xrRightGripWasPressed && !actionBusy)
        {
            if (heldBox == null && (returnsStage == 0 || returnsStage == 4))
                TryXRGrab(rightTrackedHand);
            else if (heldBox != null)
                CompleteXRRelease();
        }
        if (rightPrimary && !xrRightPrimaryWasPressed && !actionBusy &&
            activeReturnItem != null && (returnsStage == 1 || returnsStage == 2))
            StartCoroutine(RotateInspectionItem());
        if (rightSecondary && !xrRightSecondaryWasPressed && !actionBusy && returnsStage == 1)
        {
            if (inspectionRotations > 0)
            {
                activeReturnItem.inspectionComplete = true;
                returnsStage = 2;
                workCycleRecorder?.RegisterPhase("VISUAL_CONDITION_INSPECTION_COMPLETE");
            }
        }
        if (leftPrimary && !xrLeftPrimaryWasPressed && !actionBusy && returnsStage == 2)
            StartCoroutine(RunFunctionalTest());
        if (returnsStage == 3)
        {
            if (leftTrigger && !xrLeftTriggerWasPressed) SelectDisposition(0);
            if (leftSecondary && !xrLeftSecondaryWasPressed) SelectDisposition(1);
            if (leftPrimary && !xrLeftPrimaryWasPressed) SelectDisposition(2);
        }

        xrRightGripWasPressed = grip;
        xrRightPrimaryWasPressed = rightPrimary;
        xrRightSecondaryWasPressed = rightSecondary;
        xrLeftTriggerWasPressed = leftTrigger;
        xrLeftPrimaryWasPressed = leftPrimary;
        xrLeftSecondaryWasPressed = leftSecondary;
    }

    void TryXRGrab(Transform hand)
    {
        if (hand == null) return;
        OCRABox candidate = FindNearestReturnProduct(hand.position);
        if (candidate == null) return;
        if (returnsStage == 4 && candidate != activeReturnItem) return;

        if (returnsStage == 0)
        {
            inspectionRotations = 0;
            workCycleRecorder?.RegisterPickStart(candidate);
        }
        else
            workCycleRecorder?.RegisterPhase("REACH_TO_DISPOSITION_TOTE_START");

        heldBox = candidate;
        heldBody = candidate.GetComponent<Rigidbody>();
        if (heldBody != null)
        {
            if (!heldBody.isKinematic)
            {
                heldBody.linearVelocity = Vector3.zero;
                heldBody.angularVelocity = Vector3.zero;
            }
            heldBody.constraints = RigidbodyConstraints.None;
            heldBody.isKinematic = true;
            // Keep the carton collider active while carried. The kinematic body
            // follows the hands but still pushes against totes, tables and other cartons.
            heldBody.detectCollisions = true;
        }
        candidate.held = true;
        candidate.availableForPicking = false;
        actionRecorder?.BeginPick(candidate);
        workCycleRecorder?.RegisterPhase("BILATERAL_GRIP_ESTABLISHED");
        xrHoldingHand = hand;
        xrHoldLocalOffset = hand.InverseTransformPoint(candidate.transform.position);
        xrHoldLocalRotation = Quaternion.identity;
        // Keep the carton upright and aligned to its original warehouse orientation;
        // controller twist is not allowed to spin the load in the operator's hand.
    }

    OCRABox FindNearestReturnProduct(Vector3 handPosition)
    {
        OCRABox[] items = FindObjectsByType<OCRABox>(FindObjectsSortMode.None);
        OCRABox best = null;
        float bestDistance = .24f;
        foreach (OCRABox item in items)
        {
            if (item == null || item.held || !item.availableForPicking || item.processed) continue;
            if (returnsStage == 0 && item.transform.position.x > -5.7f) continue;
            if (returnsStage == 4 && item != activeReturnItem) continue;
            float distance = Vector3.Distance(handPosition,GetBoxBounds(item).ClosestPoint(handPosition));
            if (distance < bestDistance) { bestDistance = distance; best = item; }
        }
        return best;
    }

    void UpdateXRHeldBox()
    {
        if (heldBox == null || xrHoldingHand == null || actionBusy) return;
        Vector3 target = xrHoldingHand.TransformPoint(xrHoldLocalOffset);
        Quaternion rotation = xrHoldingHand.rotation * xrHoldLocalRotation;
        SetHeldPose(target,rotation);
    }

    void CompleteXRRelease()
    {
        if (heldBox == null || xrHoldingHand == null) return;
        Vector3 target = FindPlacementCenter(heldBox);
        if (Vector3.Distance(xrHoldingHand.position,target) > placeReach)
        {
            Debug.Log("[Returns XR] Move the product over the inspection surface or selected output tote before releasing.",this);
            return;
        }

        OCRABox placed = heldBox;
        // Require the carton itself to reach the tote support point. Never snap
        // it through the tote wall, table or another component on release.
        if (Vector3.Distance(placed.transform.position, target) > .045f)
        {
            Debug.LogWarning("[Returns XR] Placement is obstructed or not aligned with the tote opening. Keep holding and reposition the carton.", this);
            return;
        }
        if (heldBody != null)
        {
            heldBody.position = placed.transform.position;
            heldBody.rotation = placed.transform.rotation;
            heldBody.isKinematic = false;
            heldBody.detectCollisions = true;
            heldBody.constraints = RigidbodyConstraints.FreezeRotationX |
                                   RigidbodyConstraints.FreezeRotationY |
                                   RigidbodyConstraints.FreezeRotationZ;
            heldBody.linearVelocity = Vector3.zero;
            heldBody.angularVelocity = Vector3.zero;
        }
        placed.held = false;
        if (returnsStage == 0)
        {
            actionRecorder?.RecordIntermediatePlace(placed,"PLACE_ON_INSPECTION_SURFACE");
            activeReturnItem = placed;
            returnsStage = 1;
            workCycleRecorder?.RegisterPhase("PLACE_ON_INSPECTION_SURFACE");
        }
        else if (returnsStage == 4)
        {
            actionRecorder?.EndPlace(placed);
            OCRAProductionLineController line = FindFirstObjectByType<OCRAProductionLineController>();
            line?.RegisterReturnDisposition(placed,selectedDisposition);
            workCycleRecorder?.RegisterPlaceComplete(placed);
            completedOrdersThisSession++;
            activeReturnItem = null;
            selectedDisposition = -1;
            returnsStage = 0;
        }
        workCycleRecorder?.RegisterPhase("CONTROLLED_PLACE_RELEASE");
        heldBox = null;
        heldBody = null;
        xrHoldingHand = null;
    }

    void HandleTaskInput()
    {
        Keyboard k = Keyboard.current;
        if (k == null || actionBusy) return;

        if (heldBox == null)
        {
            if (k.iKey.wasPressedThisFrame && returnsStage == 1 && activeReturnItem != null)
            {
                if (inspectionRotations < 1)
                {
                    Debug.LogWarning("[Returns] Rotate the product at least once with R to inspect all sides before confirming I.",this);
                }
                else
                {
                    activeReturnItem.inspectionComplete = true;
                    returnsStage = 2;
                    workCycleRecorder?.RegisterPhase("VISUAL_CONDITION_INSPECTION_COMPLETE");
                    Debug.Log("[Returns] Visual inspection recorded. Press T to run the functional test.", this);
                }
            }
            if (k.rKey.wasPressedThisFrame && returnsStage >= 1 && returnsStage <= 2 && activeReturnItem != null)
                StartCoroutine(RotateInspectionItem());
            if (k.tKey.wasPressedThisFrame && returnsStage == 2 && activeReturnItem != null)
                StartCoroutine(RunFunctionalTest());
            if (returnsStage == 3)
            {
                if (k.digit1Key.wasPressedThisFrame) SelectDisposition(0);
                if (k.digit2Key.wasPressedThisFrame) SelectDisposition(1);
                if (k.digit3Key.wasPressedThisFrame) SelectDisposition(2);
            }
        }

        if (k.eKey.wasPressedThisFrame)
        {
            if (heldBox == null && (returnsStage == 0 || returnsStage == 4))
                StartCoroutine(PickSequence());
            else if (heldBox != null)
                StartCoroutine(PlaceSequence());
        }
    }

    void SelectDisposition(int value)
    {
        if (activeReturnItem == null || !activeReturnItem.functionalTestComplete) return;
        if (value == 0 && (!activeReturnItem.functionalTestPass || activeReturnItem.severeDamage))
        {
            Debug.LogWarning("[Returns] Failed or severely damaged products cannot be restocked.", this);
            return;
        }
        if (value == 1 && activeReturnItem.severeDamage)
        {
            Debug.LogWarning("[Returns] Severe damage requires recycling; rework is not permitted for this item.", this);
            return;
        }
        selectedDisposition = value;
        returnsStage = 4;
        activeReturnItem.disposition = value;
        activeReturnItem.availableForPicking = true;
        workCycleRecorder?.RegisterPhase(value == 0 ? "DISPOSITION_RESTOCK" :
            value == 1 ? "DISPOSITION_REWORK" : "DISPOSITION_RECYCLE");
        Debug.Log("[Returns] Disposition selected: " +
            (value == 0 ? "RESTOCK" : value == 1 ? "REWORK" : "RECYCLE") +
            ". Pick the inspected product and place it in the matching output tote.", this);
    }

    IEnumerator RotateInspectionItem()
    {
        if (activeReturnItem == null || actionBusy) yield break;
        actionBusy = true;
        OCRABox item = activeReturnItem;
        Rigidbody body = item.GetComponent<Rigidbody>();
        if (body != null)
        {
            body.constraints = RigidbodyConstraints.None;
            body.isKinematic = true;
            body.detectCollisions = true;
        }

        // The operator physically establishes a two-hand grip before turning
        // the returned product. The hands follow the same rotation every frame.
        Vector3 leftStart = leftGlove.position;
        Vector3 rightStart = rightGlove.position;
        Quaternion leftStartRot = leftGlove.rotation;
        Quaternion rightStartRot = rightGlove.rotation;
        GetSideGripPose(item, true, out Vector3 leftGrip, out Quaternion leftGripRot);
        GetSideGripPose(item, false, out Vector3 rightGrip, out Quaternion rightGripRot);
        float reach = 0f;
        while (reach < 1f)
        {
            reach += Time.deltaTime / .22f;
            float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(reach));
            leftGlove.SetPositionAndRotation(Vector3.Lerp(leftStart, leftGrip, e),
                Quaternion.Slerp(leftStartRot, leftGripRot, e));
            rightGlove.SetPositionAndRotation(Vector3.Lerp(rightStart, rightGrip, e),
                Quaternion.Slerp(rightStartRot, rightGripRot, e));
            UpdateArmGeometry();
            yield return null;
        }

        Quaternion from = item.transform.rotation;
        Quaternion to = from * Quaternion.Euler(0f, 90f, 0f);
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / .42f;
            Quaternion current = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t)));
            if (body != null) body.MoveRotation(current);
            else item.transform.rotation = current;
            GetSideGripPose(item, true, out Vector3 lp, out Quaternion lr);
            GetSideGripPose(item, false, out Vector3 rp, out Quaternion rr);
            leftGlove.SetPositionAndRotation(lp, lr);
            rightGlove.SetPositionAndRotation(rp, rr);
            UpdateArmGeometry();
            yield return null;
        }
        if (body != null)
        {
            body.MoveRotation(to);
            body.constraints = RigidbodyConstraints.FreezeRotationX |
                               RigidbodyConstraints.FreezeRotationY |
                               RigidbodyConstraints.FreezeRotationZ;
        }
        else item.transform.rotation = to;

        inspectionRotations++;
        workCycleRecorder?.RegisterPhase("MANUAL_PRODUCT_REORIENTATION");
        yield return ReturnHandsToRest(.20f);
        actionBusy = false;
    }

    IEnumerator RunFunctionalTest()
    {
        if (activeReturnItem == null || actionBusy) yield break;
        actionBusy = true;
        workCycleRecorder?.RegisterPhase("FUNCTIONAL_TEST_CONNECT_AND_START");
        Vector3 start = activeReturnItem.transform.position;
        Vector3 testPosition = new Vector3(-4.45f, 1.192f, -7.34f);
        Quaternion startRotation = activeReturnItem.transform.rotation;
        Quaternion testRotation = Quaternion.Euler(0f, 90f, 0f);
        Rigidbody body = activeReturnItem.GetComponent<Rigidbody>();
        if (body != null) body.isKinematic = true;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / .28f;
            float e = Mathf.SmoothStep(0f,1f,t);
            activeReturnItem.transform.SetPositionAndRotation(
                Vector3.Lerp(start,testPosition,e), Quaternion.Slerp(startRotation,testRotation,e));
            yield return null;
        }
        yield return new WaitForSeconds(.45f);
        t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / .28f;
            float e = Mathf.SmoothStep(0f,1f,t);
            activeReturnItem.transform.SetPositionAndRotation(
                Vector3.Lerp(testPosition,start,e), Quaternion.Slerp(testRotation,startRotation,e));
            yield return null;
        }
        activeReturnItem.transform.SetPositionAndRotation(start,startRotation);
        activeReturnItem.functionalTestComplete = true;
        GameObject passLamp = GameObject.Find("RETURNS_TEST_PASS_INDICATOR");
        GameObject failLamp = GameObject.Find("RETURNS_TEST_FAIL_INDICATOR");
        if (passLamp != null) passLamp.SetActive(activeReturnItem.functionalTestPass);
        if (failLamp != null) failLamp.SetActive(!activeReturnItem.functionalTestPass);
        returnsStage = 3;
        workCycleRecorder?.RegisterPhase(activeReturnItem.functionalTestPass
            ? "FUNCTIONAL_TEST_PASS" : "FUNCTIONAL_TEST_FAIL");
        Debug.Log("[Returns] Functional test " +
            (activeReturnItem.functionalTestPass ? "PASSED" : "FAILED") +
            ". Choose 1 Restock, 2 Rework or 3 Recycle.", this);
        actionBusy = false;
    }

    IEnumerator PickSequence()
    {
        OCRABox candidate = FindReachableBox();
        if (candidate == null)
        {
            Debug.Log("[Returns] No eligible product in reach. Approach the incoming tote or inspection surface.", this);
            yield break;
        }
        if (returnsStage == 4 && candidate != activeReturnItem) yield break;

        actionBusy = true;
        itemReorientedForTote = false;
        if (returnsStage == 0) inspectionRotations = 0;
        if (returnsStage == 0)
            workCycleRecorder?.RegisterPickStart(candidate);
        else
            workCycleRecorder?.RegisterPhase("REACH_TO_DISPOSITION_TOTE_START");

        yield return MoveHandsToWorldBox(candidate, reachDuration);
        workCycleRecorder?.RegisterPhase("BILATERAL_GRIP_ESTABLISHED");
        heldBox = candidate;
        Quaternion pickYaw = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        heldBoxRotationOffset = Quaternion.Inverse(pickYaw) * candidate.transform.rotation;
        heldBody = heldBox.GetComponent<Rigidbody>();
        if (heldBody != null)
        {
            if (!heldBody.isKinematic)
            {
                heldBody.linearVelocity = Vector3.zero;
                heldBody.angularVelocity = Vector3.zero;
            }
            heldBody.constraints = RigidbodyConstraints.None;
            heldBody.isKinematic = true;
            heldBody.detectCollisions = true;
        }
        heldBox.held = true;
        heldBox.availableForPicking = false;
        actionRecorder?.BeginPick(heldBox);

        Vector3 startPos = heldBox.transform.position;
        Quaternion startRot = heldBox.transform.rotation;
        Vector3 endPos = workerCamera.transform.TransformPoint(carryOffset);
        Quaternion endRot = Quaternion.Euler(0f, transform.eulerAngles.y, 0f) * heldBoxRotationOffset;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(.05f, liftDuration);
            float eased = Mathf.SmoothStep(0f,1f,Mathf.Clamp01(t));
            SetHeldPose(Vector3.Lerp(startPos,endPos,eased), Quaternion.Slerp(startRot,endRot,eased));
            SetHandsForCarry();
            yield return null;
        }
        SetHeldPose(endPos,endRot);
        workCycleRecorder?.RegisterPhase("LIFT_AND_TRANSFER_START");
        yield return ReturnCameraToWorkingHeight(.22f);
        actionBusy = false;
    }

    IEnumerator PlaceSequence()
    {
        actionBusy = true;
        Vector3 start = heldBox.transform.position;
        Vector3 target = FindPlacementCenter(heldBox);
        if (Vector3.Distance(workerCamera.transform.position,target) > placeReach)
        {
            actionBusy = false;
            Debug.Log("[Returns] Walk beside the inspection surface or selected disposition tote before releasing.",this);
            yield break;
        }

        Vector3 aboveTarget = target + Vector3.up * .28f;
        Quaternion startRot = heldBox.transform.rotation;
        Quaternion endRot = Quaternion.Euler(0f, transform.eulerAngles.y, 0f) * heldBoxRotationOffset;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(.3f,liftDuration);
            float e = Mathf.SmoothStep(0f,1f,Mathf.Clamp01(t));
            SetHeldPose(Vector3.Lerp(start,aboveTarget,e),Quaternion.Slerp(startRot,endRot,e));
            SetHandsForCarry();
            yield return null;
        }
        Vector3 lowerStart = heldBox.transform.position;
        t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(.25f,liftDuration*.7f);
            float e = Mathf.SmoothStep(0f,1f,Mathf.Clamp01(t));
            SetHeldPose(Vector3.Lerp(lowerStart,target,e),endRot);
            SetHandsForCarry();
            yield return null;
        }

        OCRABox placed = heldBox;
        // Do not teleport the carton through the tote rim or bench at release.
        // If the swept path could not reach the support point, keep holding it.
        if (Vector3.Distance(placed.transform.position, target) > .045f)
        {
            actionBusy = false;
            Debug.LogWarning("[Returns] Placement is obstructed. Reposition the carton above the clear tote opening before releasing.", this);
            yield break;
        }
        if (heldBody != null)
        {
            heldBody.position = placed.transform.position;
            heldBody.rotation = endRot;
            heldBody.isKinematic = false;
            heldBody.detectCollisions = true;
            heldBody.constraints = RigidbodyConstraints.FreezeRotationX |
                                   RigidbodyConstraints.FreezeRotationY |
                                   RigidbodyConstraints.FreezeRotationZ;
            heldBody.linearVelocity = Vector3.zero;
            heldBody.angularVelocity = Vector3.zero;
        }
        else
            placed.transform.rotation = endRot;
        placed.held = false;
        if (heldBody != null)
        {
            heldBody.linearVelocity = Vector3.zero;
            heldBody.angularVelocity = Vector3.zero;
            heldBody.isKinematic = false;
            heldBody.detectCollisions = true;
        }
        if (returnsStage == 0)
            actionRecorder?.RecordIntermediatePlace(placed,"PLACE_ON_INSPECTION_SURFACE");
        else
            actionRecorder?.EndPlace(placed);
        workCycleRecorder?.RegisterPhase("CONTROLLED_PLACE_RELEASE");

        if (returnsStage == 0)
        {
            activeReturnItem = placed;
            placed.availableForPicking = false;
            returnsStage = 1;
            workCycleRecorder?.RegisterPhase("PLACE_ON_INSPECTION_SURFACE");
            Debug.Log("[Returns] Product on inspection surface. Rotate with R, record visual inspection with I, then run functional test with T.",this);
        }
        else if (returnsStage == 4)
        {
            placed.availableForPicking = false;
            OCRAProductionLineController line = FindFirstObjectByType<OCRAProductionLineController>();
            line?.RegisterReturnDisposition(placed,selectedDisposition);
            workCycleRecorder?.RegisterPlaceComplete(placed);
            completedOrdersThisSession++;
            activeReturnItem = null;
            selectedDisposition = -1;
            returnsStage = 0;
        }

        heldBox = null;
        heldBody = null;
        heldBoxRotationOffset = Quaternion.identity;
        itemReorientedForTote = false;
        yield return ReturnCameraToWorkingHeight(.22f);
        yield return ReturnHandsToRest(.24f);
        actionBusy = false;
    }

    IEnumerator ReturnCameraToWorkingHeight(float duration)
    {
        Vector3 startPosition = workerCamera.transform.localPosition;
        Quaternion startRotation = workerCamera.transform.localRotation;
        Vector3 targetPosition = new Vector3(cameraBaseLocalPosition.x, cameraHeight, cameraBaseLocalPosition.z);
        Quaternion targetRotation = Quaternion.Euler(pitch, 0f, 0f);
        float elapsed = 0f;
        while (elapsed < 1f)
        {
            elapsed += Time.deltaTime / Mathf.Max(0.05f, duration);
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed));
            workerCamera.transform.localPosition = Vector3.Lerp(startPosition, targetPosition, blend);
            workerCamera.transform.localRotation = Quaternion.Slerp(startRotation, targetRotation, blend);
            yield return null;
        }
        workerCamera.transform.localPosition = targetPosition;
        workerCamera.transform.localRotation = targetRotation;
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
        Vector3 cameraStart = workerCamera.transform.localPosition;
        Quaternion cameraStartRotation = workerCamera.transform.localRotation;
        Vector3 cameraReach = cameraStart + new Vector3(0f, -0.105f, 0.055f);
        Quaternion cameraReachRotation = Quaternion.Euler(Mathf.Clamp(pitch + 7f, -78f, 78f), 0f, 0f);
        // A small forward lean and lowered viewpoint make the reach visible without
        // forcing a full-body animation that this first-person rig does not contain.
        // Keep the wrist roll continuous: target poses are derived from the operator
        // frame above, not from the carton yaw. A longer reach blend prevents a snap.
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(.05f, duration * 1.35f);
            float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            leftGlove.SetPositionAndRotation(Vector3.Lerp(startL, targetL, e), Quaternion.Slerp(startRotL, rotL, e));
            rightGlove.SetPositionAndRotation(Vector3.Lerp(startR, targetR, e), Quaternion.Slerp(startRotR, rotR, e));
            workerCamera.transform.localPosition = Vector3.Lerp(cameraStart, cameraReach, e);
            workerCamera.transform.localRotation = Quaternion.Slerp(cameraStartRotation, cameraReachRotation, e);
            UpdateArmGeometry();
            yield return null;
        }
        leftGlove.SetPositionAndRotation(targetL, rotL);
        rightGlove.SetPositionAndRotation(targetR, rotR);
        workerCamera.transform.localPosition = cameraReach;
        workerCamera.transform.localRotation = cameraReachRotation;
    }

    void GetSideGripPose(OCRABox box, bool left, out Vector3 position, out Quaternion rotation)
    {
        Bounds bounds = GetBoxBounds(box);

        // Use the operator's lateral axis for bilateral placement. The carton may have
        // been spawned with a different yaw; using box.forward here caused the first
        // pickup to visibly roll both wrists by roughly 90 degrees.
        // Place the two hands on the worker-left and worker-right carton faces.
        // The source tote is open towards the worker, while the lateral hand path
        // remains inside its 840 mm clear width and does not cross the tote walls.
        // Grip the two opposing side faces of the product itself. Do not use
        // camera-right: looking around must never make the hands slide around or
        // stretch away from the carton.
        Vector3 productRight = Vector3.ProjectOnPlane(box.transform.right, Vector3.up).normalized;
        if (productRight.sqrMagnitude < .001f) productRight = Vector3.right;
        Vector3 outward = productRight * (left ? -1f : 1f);
        Vector3 fingerDirection = Vector3.ProjectOnPlane(box.transform.forward, Vector3.up).normalized;
        if (fingerDirection.sqrMagnitude < .001f) fingerDirection = Vector3.forward;

        // Project the actual carton bounds onto its side and front axes. The
        // palm is 22 mm thick (local Y), so its centre sits 10 mm outside the
        // carton: the palm's inner surface is in contact, not floating 38 mm away.
        float halfWidth = Mathf.Abs(productRight.x) * bounds.extents.x
                        + Mathf.Abs(productRight.z) * bounds.extents.z;
        float halfDepth = Mathf.Abs(fingerDirection.x) * bounds.extents.x
                        + Mathf.Abs(fingerDirection.z) * bounds.extents.z;

        // Place the palm near the leading edge. The existing curved fingers
        // then curl around that edge instead of disappearing into the broad side.
        position = bounds.center
                 + outward * (halfWidth + .010f)
                 + fingerDirection * Mathf.Max(0f, halfDepth - .075f);
        position.y = bounds.center.y;

        // Local +Y is the outward palm normal; local -Y faces and contacts carton.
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

    Vector3 FindPlacementCenter(OCRABox box)
    {
        Bounds itemBounds = GetBoxBounds(box);
        float halfY = itemBounds.extents.y;
        if (returnsStage == 0)
            return new Vector3(-5.45f, 1.06f + halfY + .012f, -7.0f);
        if (returnsStage == 4)
        {
            float z = selectedDisposition == 0 ? -7.48f :
                      selectedDisposition == 1 ? -7.00f : -6.52f;
            return new Vector3(-3.98f, 1.02f + halfY + .012f, z);
        }
        Debug.LogError("[Returns] Invalid placement state.",this);
        return box.transform.position;
    }

    OCRABox FindReachableBox()
    {
        OCRABox[] boxes = FindObjectsByType<OCRABox>(FindObjectsSortMode.None);
        OCRABox best = null;
        float bestScore = float.MaxValue;
        Vector3 origin = workerCamera.transform.position;
        foreach (OCRABox item in boxes)
        {
            if (item == null || item.held || !item.availableForPicking || item.processed) continue;
            if (returnsStage == 0 && item.transform.position.x > -5.7f) continue;
            if (returnsStage == 4 && item != activeReturnItem) continue;
            Bounds bounds = GetBoxBounds(item);
            Vector3 closest = bounds.ClosestPoint(origin + workerCamera.transform.forward * .25f);
            float distance = Vector3.Distance(origin,closest);
            if (distance > pickReach) continue;
            float angle = Vector3.Angle(workerCamera.transform.forward,bounds.center-origin);
            if (angle > pickConeDegrees) continue;
            float score = distance + angle*.012f;
            if (score < bestScore) { bestScore=score; best=item; }
        }
        return best;
    }

    void UpdateHeldBox()
    {
        if (heldBox == null || actionBusy) return;
        Quaternion workerYaw = Quaternion.Euler(0f,transform.eulerAngles.y,0f);
        Quaternion fixedProductRotation = workerYaw * heldBoxRotationOffset;
        SetHeldPose(workerCamera.transform.TransformPoint(carryOffset),fixedProductRotation);
        SetHandsForCarry();
    }

    void SetHeldPose(Vector3 position, Quaternion rotation)
    {
        if (heldBox == null) return;
        // While held, the product is a hand-controlled object. Do not BoxCast it
        // against the bench/tote: the cast used to stop halfway through obstacles,
        // visually slicing the carton and pulling the hands away from it.
        if (heldBody != null)
        {
            if (!heldBody.isKinematic) heldBody.isKinematic = true;
            heldBody.detectCollisions = true;
            heldBody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            Vector3 currentPosition = heldBody.position;
            Vector3 delta = position - currentPosition;
            float distance = delta.magnitude;
            Vector3 safePosition = position;
            if (distance > 0.0005f)
            {
                Vector3 direction = delta / distance;
                if (heldBody.SweepTest(direction, out RaycastHit obstacle,
                    distance + 0.002f, QueryTriggerInteraction.Ignore))
                {
                    float safeDistance = Mathf.Max(0f, obstacle.distance - 0.012f);
                    safePosition = currentPosition + direction * safeDistance;
                }
            }
            heldBody.MovePosition(safePosition);
            heldBody.MoveRotation(rotation);
        }
        else
            heldBox.transform.SetPositionAndRotation(position, rotation);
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

        // The old camera-to-wrist capsules read as metre-long black pipes in the
        // first-person view. Keep compact gloves as the visible hands; the wrist
        // positions still follow the product and both arms remain in the OCRA data.
        leftUpperArm.gameObject.SetActive(false);
        rightUpperArm.gameObject.SetActive(false);
        leftArm.gameObject.SetActive(false);
        rightArm.gameObject.SetActive(false);
        leftElbow.gameObject.SetActive(false);
        rightElbow.gameObject.SetActive(false);
        // CreateGlove already assigns the intended hand dimensions in metres.
        // Do not overwrite them with a uniform 0.72 m scale: that creates
        // enormous camera-filling capsules in the first-person view.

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
        PositionArm(upper, shoulder, elbowPoint, .043f);
        PositionArm(forearm, elbowPoint, wrist, .038f);
        elbow.localPosition = elbowPoint;
    }

    static void PositionArm(Transform arm, Vector3 start, Vector3 end, float radius)
    {
        Vector3 delta = end - start;
        arm.localPosition = (start + end) * .5f;
        arm.localRotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);
        arm.localScale = new Vector3(radius, Mathf.Max(.045f, delta.magnitude * .55f), radius);
    }

    void OnGUI() { }

    void SetXRProxyVisibility(bool visible)
    {
        if (leftTrackedHand != null) leftTrackedHand.gameObject.SetActive(visible);
        if (rightTrackedHand != null) rightTrackedHand.gameObject.SetActive(visible);
    }

    void SetDesktopArmsVisible(bool visible)
    {
        // Never reactivate the old camera-to-wrist capsules: doing so in Update
        // undid the one-time hiding in CreateDesktopArms and produced the long
        // black pipes seen in the Game view. Only compact gloves are rendered.
        if (leftArm != null) leftArm.gameObject.SetActive(false);
        if (rightArm != null) rightArm.gameObject.SetActive(false);
        if (leftUpperArm != null) leftUpperArm.gameObject.SetActive(false);
        if (rightUpperArm != null) rightUpperArm.gameObject.SetActive(false);
        if (leftElbow != null) leftElbow.gameObject.SetActive(false);
        if (rightElbow != null) rightElbow.gameObject.SetActive(false);
        if (leftGlove != null) leftGlove.gameObject.SetActive(visible);
        if (rightGlove != null) rightGlove.gameObject.SetActive(visible);
    }

    static Material MakeMat(string name, Color c)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit"); if (s == null) s = Shader.Find("Standard");
        var m = new Material(s); m.name=name; m.color=c; return m;
    }
    static void RemoveCollider(GameObject g) { var c=g.GetComponent<Collider>(); if(c!=null) Destroy(c); }
}
