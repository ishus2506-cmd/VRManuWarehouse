using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
// XR device types are fully qualified below to avoid InputSystem/XR namespace collisions.

/// <summary>
/// Desktop first-person rehearsal for the OCRA worker task, before Quest approval.
/// WASD move, mouse look, E pick/place, Left Shift slow/precise walk, C crouch.
/// Does not replace the XR rig: it yields control when an XR HMD is active.
/// </summary>
[DefaultExecutionOrder(1100)]
[DisallowMultipleComponent]
public sealed class OCRAFirstPersonWorkerController : MonoBehaviour
{
    [Header("Rig references")]
    public Camera workerCamera;
    public Transform leftTrackedHand;
    public Transform rightTrackedHand;
    public OCRAActionRecorder actionRecorder;
    public OCRAWorkCycleRecorder workCycleRecorder;
    public OCRAJointMotionRecorder motionRecorder;
    public OCRAChecklistAssessment ocraChecklistAssessment;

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
    QuestTrackingRig trackingRig;
    bool actionBusy;
    int nextRequiredOrderLine = 1;
    int completedOrdersThisSession;
    Transform leftArm, rightArm, leftUpperArm, rightUpperArm, leftElbow, rightElbow, leftGlove, rightGlove;
    OCRAQuestHandArticulation leftXRHandArticulation, rightXRHandArticulation;
    OCRAFirstPersonSkinnedHand leftDesktopHandRig, rightDesktopHandRig;
    OCRAQuestTrackedHandVisual leftTrackedHandVisual, rightTrackedHandVisual;
    bool itemReorientedForTote;
    int returnsStage; // 0 incoming parcel; 1 condition inspection; 2 inspected; 3 clean/relabel; 4 disposition; 5 carry to output
    bool incomingBarcodeScanned;
    OCRABox activeReturnItem;
    int selectedDisposition = -1;
    int inspectionRotations;
    int reconditioningStep;
    bool xrRightGripWasPressed;
    bool xrLeftGripWasPressed;
    bool xrRightPrimaryWasPressed;
    bool xrRightSecondaryWasPressed;
    bool xrLeftTriggerWasPressed;
    bool xrLeftPrimaryWasPressed;
    bool xrLeftSecondaryWasPressed;
    Transform xrHoldingHand;
    bool xrHoldingLeftHand;
    bool xrBilateralGripActive;
    Quaternion inspectionGrabStartRotation = Quaternion.identity;
    Vector3 xrHoldLocalOffset;
    Quaternion xrHoldLocalRotation;
    TextMesh taskHudText;
    Transform leftFinger1, leftFinger2, leftFinger3, rightFinger1, rightFinger2, rightFinger3;
    Transform[] leftDigitRoots = new Transform[5];
    Transform[] rightDigitRoots = new Transform[5];
    Transform[] leftDigitMiddleJoints = new Transform[5];
    Transform[] rightDigitMiddleJoints = new Transform[5];
    Transform[] leftDigitDistalJoints = new Transform[5];
    Transform[] rightDigitDistalJoints = new Transform[5];
    bool handsGripping = false;
    Vector3 heldBoxFromGripOffsetCameraLocal;
    Vector3 heldLeftHandCameraLocal;
    Vector3 heldRightHandCameraLocal;
    Quaternion heldLeftHandCameraRotation;
    Quaternion heldRightHandCameraRotation;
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
        trackingRig = GetComponent<QuestTrackingRig>();
        if (leftTrackedHand == null || rightTrackedHand == null)
        {
            if (trackingRig != null)
            {
                leftTrackedHand = trackingRig.leftHand;
                rightTrackedHand = trackingRig.rightHand;
            }
        }

        // Quest controller models are not hands: their long controller bodies make
        // the first-person grip look like two black rods. Keep the tracked anchors
        // and input devices, but hide only their pre-existing visual renderers.
        HideTrackedControllerVisuals(leftTrackedHand);
        HideTrackedControllerVisuals(rightTrackedHand);

        // Add visual-only articulated gloves to the tracked anchors. No colliders
        // are created and the tracked transforms used by grabbing remain untouched.
        if (leftTrackedHand != null)
            leftXRHandArticulation = leftTrackedHand.GetComponent<OCRAQuestHandArticulation>() ??
                leftTrackedHand.gameObject.AddComponent<OCRAQuestHandArticulation>();
        if (rightTrackedHand != null)
        {
            rightXRHandArticulation = rightTrackedHand.GetComponent<OCRAQuestHandArticulation>() ??
                rightTrackedHand.gameObject.AddComponent<OCRAQuestHandArticulation>();
            rightXRHandArticulation.SetHandedness(false);
        }
        if (leftXRHandArticulation != null) leftXRHandArticulation.SetHandedness(true);

        // Prefer the measured Quest hand skeleton whenever OpenXR hand tracking
        // is available. Controller-trigger curl remains only as a fallback.
        Transform xrTrackingOrigin = trackingRig != null ? trackingRig.transform : transform;
        if (leftTrackedHand != null)
        {
            leftTrackedHandVisual = leftTrackedHand.GetComponent<OCRAQuestTrackedHandVisual>() ??
                leftTrackedHand.gameObject.AddComponent<OCRAQuestTrackedHandVisual>();
            leftTrackedHandVisual.Configure(xrTrackingOrigin, true);
        }
        if (rightTrackedHand != null)
        {
            rightTrackedHandVisual = rightTrackedHand.GetComponent<OCRAQuestTrackedHandVisual>() ??
                rightTrackedHand.gameObject.AddComponent<OCRAQuestTrackedHandVisual>();
            rightTrackedHandVisual.Configure(xrTrackingOrigin, false);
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

        // Capture actual XR hand-joint poses when available, plus optional
        // laboratory shoulder/elbow/wrist transforms assigned in the Inspector.
        // This records raw kinematics only; it does not claim an OCRA score.
        if (motionRecorder == null) motionRecorder = GetComponent<OCRAJointMotionRecorder>();
        if (motionRecorder == null) motionRecorder = gameObject.AddComponent<OCRAJointMotionRecorder>();
        motionRecorder.Configure(
            trackingRig != null ? trackingRig.transform : transform,
            workerCamera.transform,
            UnityEngine.XR.XRSettings.isDeviceActive && leftTrackedHand != null ? leftTrackedHand : leftGlove,
            UnityEngine.XR.XRSettings.isDeviceActive && rightTrackedHand != null ? rightTrackedHand : rightGlove);
        if (ocraChecklistAssessment == null)
            ocraChecklistAssessment = GetComponent<OCRAChecklistAssessment>();
        if (ocraChecklistAssessment == null)
            ocraChecklistAssessment = gameObject.AddComponent<OCRAChecklistAssessment>();
        // The legacy per-hand grab scripts implement unrestricted pick-and-drop.
        // Disable them so the shared returns task state machine owns Quest releases.
        foreach (XRHandBoxGrab legacyGrab in FindObjectsByType<XRHandBoxGrab>(FindObjectsSortMode.None))
            if (legacyGrab != null) legacyGrab.enabled = false;

        OCRAExposureMonitor exposure = FindFirstObjectByType<OCRAExposureMonitor>();
        if (exposure != null)
        {
            exposure.headOrUpperTrunkProxy = workerCamera.transform;
            // Start with the visible desktop hands. Update switches the
            // assessment references only after both Quest hands are tracked.
            exposure.leftHand = leftGlove;
            exposure.rightHand = rightGlove;
        }
        if (actionRecorder != null)
        {
            actionRecorder.head = workerCamera.transform;
            actionRecorder.leftHand = leftGlove;
            actionRecorder.rightHand = rightGlove;
        }
        CaptureMouseForLook();
        // Do not hide the visible desktop hands just because an HMD is
        // connected. Quest hand visuals become active only after both hand
        // tracking poses have actually arrived.
        xrWasActive = false;
        SetXRProxyVisibility(false);
        SetDesktopArmsVisible(true);
    }

    void Update()
    {
        bool xrSession = UnityEngine.XR.XRSettings.isDeviceActive &&
            UnityEngine.XR.XRSettings.loadedDeviceName != "";
        bool xrHandsActive = xrSession && trackingRig != null &&
            trackingRig.headTracked && trackingRig.leftHandTracked &&
            trackingRig.rightHandTracked;

        // A connected headset is not proof that both controllers/hands are
        // tracked. Fall back to the camera-anchored hands until real poses are
        // available, and restore them immediately if tracking is lost.
        if (xrHandsActive != xrWasActive)
        {
            SetXRProxyVisibility(xrHandsActive);
            SetDesktopArmsVisible(!xrHandsActive);
            xrWasActive = xrHandsActive;
            UpdateAssessmentHandReferences(xrHandsActive);
        }

        // Keyboard locomotion remains available even when a Quest headset and
        // both hand trackers are active. Previously the entire movement path was
        // skipped as soon as XR tracking became valid, leaving no locomotion input.
        if (!xrHandsActive)
            HandleMouseLook();
        HandleMovement();
        UpdateWalkingMotion();
        RefreshTaskHud(xrHandsActive);

        if (xrHandsActive)
        {
            HandleXRTaskInput();
            UpdateXRHeldBox();
            UpdateXRArmGeometry();
        }
        else
        {
            HandleTaskInput();
            UpdateHeldBox();
            UpdateArms();
        }
    }

    // Quest glove contact correction runs at execution order 1000. Rebuild
    // the shared forearm segments after that correction so the visible sleeves
    // terminate at the final collision-safe glove wrist, not last frame's pose.
    void LateUpdate()
    {
        if (xrWasActive)
            UpdateXRArmGeometry();
    }

    void UpdateAssessmentHandReferences(bool useTrackedHands)
    {
        Transform left = useTrackedHands && leftTrackedHand != null ? leftTrackedHand : leftGlove;
        Transform right = useTrackedHands && rightTrackedHand != null ? rightTrackedHand : rightGlove;
        if (actionRecorder != null)
        {
            actionRecorder.leftHand = left;
            actionRecorder.rightHand = right;
        }
        OCRAExposureMonitor exposure = FindFirstObjectByType<OCRAExposureMonitor>();
        if (exposure != null)
        {
            exposure.leftHand = left;
            exposure.rightHand = right;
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
        bool xrActive = xrWasActive;
        Keyboard keyboard = Keyboard.current;
        Vector2 input = Vector2.zero;
        bool slowWalk = false;

        if (xrActive)
        {
            // Quest locomotion: left thumbstick, relative to the HMD's horizontal
            // facing direction. The camera itself remains entirely XR-tracked.
            UnityEngine.XR.InputDevice leftDevice =
                UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.LeftHand);
            if (leftDevice.isValid)
            {
                leftDevice.TryGetFeatureValue(
                    UnityEngine.XR.CommonUsages.primary2DAxis, out input);
                input = Vector2.ClampMagnitude(input, 1f);
                slowWalk = leftDevice.TryGetFeatureValue(
                    UnityEngine.XR.CommonUsages.primary2DAxisClick, out bool stickClicked) && stickClicked;
            }

            // Right thumbstick provides smooth yaw; the HMD still controls pitch
            // and natural head rotation. This avoids forcing the user to physically
            // turn in a confined lab space.
            UnityEngine.XR.InputDevice rightDevice =
                UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.RightHand);
            if (rightDevice.isValid &&
                rightDevice.TryGetFeatureValue(
                    UnityEngine.XR.CommonUsages.primary2DAxis, out Vector2 turnAxis) &&
                Mathf.Abs(turnAxis.x) > .15f)
            {
                RotateWorkerYaw(turnAxis.x * keyboardTurnSpeed * Time.deltaTime);
            }

            // Keyboard remains a fallback when a Quest controller is not present.
            if (input.sqrMagnitude < .0004f && keyboard != null)
            {
                if (keyboard.wKey.isPressed) input.y += 1f;
                if (keyboard.sKey.isPressed) input.y -= 1f;
                if (keyboard.dKey.isPressed) input.x += 1f;
                if (keyboard.aKey.isPressed) input.x -= 1f;
                input = Vector2.ClampMagnitude(input, 1f);
                slowWalk = keyboard.leftShiftKey.isPressed;
            }
        }
        else
        {
            if (keyboard == null || workerCamera == null) return;

            crouchHeld = keyboard.cKey.isPressed;
            float targetHeight = crouchHeld ? crouchedCameraHeight :
                (heldBox != null ? 1.48f : standingCameraHeight);
            cameraHeight = Mathf.MoveTowards(cameraHeight, targetHeight, Time.deltaTime * 2.4f);
            Vector3 cameraLocal = workerCamera.transform.localPosition;
            cameraLocal.y = cameraHeight;
            workerCamera.transform.localPosition = cameraLocal;

            if (playerTrigger != null)
            {
                playerTrigger.height = Mathf.Lerp(playerTrigger.height,
                    crouchHeld ? 1.28f : 1.72f, Time.deltaTime * 5f);
                playerTrigger.center = new Vector3(0f, playerTrigger.height * .5f, 0f);
            }

            if (keyboard.wKey.isPressed) input.y += 1f;
            if (keyboard.sKey.isPressed) input.y -= 1f;
            if (keyboard.dKey.isPressed) input.x += 1f;
            if (keyboard.aKey.isPressed) input.x -= 1f;
            input = Vector2.ClampMagnitude(input, 1f);
            slowWalk = keyboard.leftShiftKey.isPressed;
        }

        float speed = slowWalk ? slowWalkSpeed : walkSpeed;
        Vector3 forward = xrActive ? workerCamera.transform.forward : transform.forward;
        forward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < .0001f) forward = transform.forward;
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        Vector3 desiredVelocity = (forward * input.y + right * input.x) * speed;
        float response = desiredVelocity.sqrMagnitude > .0001f
            ? walkAcceleration : walkDeceleration;
        planarVelocity = Vector3.MoveTowards(planarVelocity, desiredVelocity,
            response * Time.deltaTime);

        Vector3 displacement = planarVelocity * Time.deltaTime;
        if (displacement.sqrMagnitude < .000001f) return;

        // The worker capsule is a trigger for safety-zone measurement, so solid
        // geometry is resolved with a sweep. A wall blocks forward motion but
        // permits sliding along its surface.
        Vector3 bottom = transform.position + Vector3.up * .30f;
        Vector3 top = transform.position + Vector3.up * 1.50f;
        float radius = Mathf.Max(.12f, bodyRadius - .02f);
        Vector3 resolved = displacement;
        RaycastHit[] hits = Physics.CapsuleCastAll(bottom, top, radius,
            displacement.normalized, displacement.magnitude + .025f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float nearest = float.PositiveInfinity;
        RaycastHit nearestHit = default;
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null || hit.collider.isTrigger) continue;
            Transform hitTransform = hit.collider.transform;
            if (hitTransform == transform || hitTransform.IsChildOf(transform)) continue;
            if (hit.normal.y > .55f && Mathf.Abs(displacement.y) < .001f) continue;
            if (hit.distance < nearest)
            {
                nearest = hit.distance;
                nearestHit = hit;
            }
        }

        if (!float.IsPositiveInfinity(nearest))
        {
            resolved = nearest > .015f
                ? displacement.normalized * Mathf.Max(0f, nearest - .025f)
                : Vector3.zero;

            Vector3 remainder = displacement - resolved;
            Vector3 slide = Vector3.ProjectOnPlane(remainder, nearestHit.normal);
            if (slide.sqrMagnitude > .000001f)
            {
                RaycastHit[] slideHits = Physics.CapsuleCastAll(
                    bottom + resolved, top + resolved, radius, slide.normalized,
                    slide.magnitude + .02f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore);
                bool slideBlocked = false;
                foreach (RaycastHit hit in slideHits)
                {
                    if (hit.collider == null || hit.collider.isTrigger ||
                        hit.collider.transform == transform ||
                        hit.collider.transform.IsChildOf(transform) ||
                        (hit.normal.y > .55f && Mathf.Abs(slide.y) < .001f))
                        continue;
                    slideBlocked = true;
                    break;
                }
                if (!slideBlocked) resolved += slide;
            }
        }

        Vector3 next = transform.position + resolved;
        if (rigBody != null && rigBody.isKinematic)
            rigBody.MovePosition(next);
        else
            transform.position = next;
    }

    void UpdateWalkingMotion()
    {
        // Never overwrite the HMD's tracked camera pose or animate desktop hands in VR.
        if (xrWasActive) return;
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

        // Do not write the relaxed pose while a reach, grasp, carry or place
        // coroutine is animating the hands. Previously this ran every Update
        // and snapped both gloves back to rest, fighting MoveHandsToWorldBox.
        if (!actionBusy && heldBox == null && leftGlove != null && rightGlove != null)
        {
            leftGlove.localPosition = leftHandRestLocal + new Vector3(handSwingOffset, 0f, 0f);
            rightGlove.localPosition = rightHandRestLocal - new Vector3(handSwingOffset, 0f, 0f);
        }
    }

    // No screen-space instructions: task guidance is mounted physically at the
    // workstation so the operator can read it in the same space as the equipment.
    void CreateTaskHud()
    {
        if (taskHudText != null) return;
        GameObject panel = new GameObject("RETURNS_TASK_GUIDANCE");
        panel.transform.SetParent(workerCamera.transform, false);
        panel.transform.localPosition = new Vector3(0f, -.30f, .72f);
        panel.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        taskHudText = panel.AddComponent<TextMesh>();
        taskHudText.anchor = TextAnchor.UpperCenter;
        taskHudText.alignment = TextAlignment.Center;
        taskHudText.fontSize = 42;
        taskHudText.characterSize = .008f;
        taskHudText.color = Color.white;
        taskHudText.text = "RETURNS INSPECTION";
    }

    void RefreshTaskHud(bool xrActive)
    {
        if (taskHudText == null) return;
        string mode = xrActive ? "QUEST" : "DESKTOP";
        string instruction;
        switch (returnsStage)
        {
            case 0: instruction = heldBox == null
                ? "1  PICK INCOMING PARCEL  [E / GRIP]\n2  SCAN BARCODE  [B / RIGHT PRIMARY]"
                : incomingBarcodeScanned
                    ? "PLACE ON INSPECTION SCALE  [E / RELEASE]"
                    : "HOLD BARCODE AT BLUE SCANNER  [B / RIGHT PRIMARY]";
                break;
            case 1: instruction = heldBox == null
                ? "PICK FROM SCALE  [E / GRIP]  •  TURN ALL SIDES  [R]"
                : "ROTATE FOR VISUAL INSPECTION  •  PLACE BACK ON SCALE";
                break;
            case 2: instruction = "FUNCTIONAL TEST AT CONNECTOR  [T / LEFT PRIMARY]";
                break;
            case 3: instruction = reconditioningStep == 0
                ? "CLEAN PRODUCT AT BLUE PAD  [H / RIGHT PRIMARY]"
                : "APPLY FRESH SECURITY LABEL  [J / RIGHT PRIMARY]";
                break;
            case 4: instruction = "SELECT OUTPUT:  1 RESTOCK  •  2 REWORK  •  3 RECYCLE";
                break;
            case 5: instruction = heldBox == null
                ? "PICK PRODUCT  [E / GRIP]  •  PLACE IN SELECTED OUTPUT TOTE"
                : "PLACE IN SELECTED OUTPUT TOTE  [E / RELEASE]";
                break;
            default: instruction = "RETURNS INSPECTION";
                break;
        }
        taskHudText.text = "RETURNS INSPECTION  •  " + mode + "\n" + instruction +
            "\nWASD MOVE  •  MOUSE LOOK  •  ESC CURSOR  •  SHIFT SLOW WALK";
    }

    void HideTrackedControllerVisuals(Transform trackedHand)
    {
        if (trackedHand == null) return;
        Renderer[] visuals = trackedHand.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer visual in visuals)
        {
            if (visual == null) continue;
            // The controller mesh can be on the tracked anchor itself or on a
            // child. Hide both; preserve only the procedural OCRA glove meshes.
            if (visual.transform.name.StartsWith("OCRA_QUEST_")) continue;
            visual.enabled = false;
        }
    }

    void HandleXRTaskInput()
    {
        UnityEngine.XR.InputDevice right = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.RightHand);
        UnityEngine.XR.InputDevice left = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.LeftHand);

        bool gripValue = false, leftGripValue = false;
        bool rightPrimaryValue = false, rightSecondaryValue = false;
        bool leftTriggerValue = false, leftPrimaryValue = false, leftSecondaryValue = false;
        float rightGripAxis = 0f, leftGripAxis = 0f;
        float rightTriggerAxis = 0f, leftTriggerAxis = 0f;

        if (right.isValid)
        {
            right.TryGetFeatureValue(UnityEngine.XR.CommonUsages.grip, out rightGripAxis);
            right.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trigger, out rightTriggerAxis);
        }
        if (left.isValid)
        {
            left.TryGetFeatureValue(UnityEngine.XR.CommonUsages.grip, out leftGripAxis);
            left.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trigger, out leftTriggerAxis);
        }

        // Controller grip axes and real tracked-finger power grips share the same
        // thresholds, so controller and bare-hand Quest use one interaction path.
        rightGripAxis = Mathf.Max(rightGripAxis,
            OCRAQuestTrackedHandVisual.GetPinchAmount(false),
            OCRAQuestTrackedHandVisual.GetPowerGripAmount(false));
        leftGripAxis = Mathf.Max(leftGripAxis,
            OCRAQuestTrackedHandVisual.GetPinchAmount(true),
            OCRAQuestTrackedHandVisual.GetPowerGripAmount(true));
        bool grip = (right.isValid &&
            right.TryGetFeatureValue(UnityEngine.XR.CommonUsages.gripButton, out gripValue) && gripValue) ||
            rightGripAxis >= .72f;
        bool leftGrip = (left.isValid &&
            left.TryGetFeatureValue(UnityEngine.XR.CommonUsages.gripButton, out leftGripValue) && leftGripValue) ||
            leftGripAxis >= .72f;

        float rightCurl = Mathf.Clamp01(Mathf.Max(rightGripAxis, grip ? 1f : 0f, rightTriggerAxis * .72f));
        float leftCurl = Mathf.Clamp01(Mathf.Max(leftGripAxis, leftGrip ? 1f : 0f, leftTriggerAxis * .72f));
        rightXRHandArticulation?.SetGrip(rightCurl);
        leftXRHandArticulation?.SetGrip(leftCurl);
        if (Application.isEditor)
        {
            float previewCurl = Mathf.Max(leftCurl, rightCurl);
            SetFingerCurl(previewCurl > .01f, previewCurl);
        }

        bool rightPrimary = (right.isValid &&
            right.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out rightPrimaryValue) && rightPrimaryValue) ||
            OCRAQuestTrackedHandVisual.GetPinchAmount(false, UnityEngine.XR.Hands.XRHandJointID.MiddleTip) >= .72f;
        bool rightSecondary = (right.isValid &&
            right.TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton, out rightSecondaryValue) && rightSecondaryValue) ||
            OCRAQuestTrackedHandVisual.GetPinchAmount(false, UnityEngine.XR.Hands.XRHandJointID.RingTip) >= .72f;
        bool leftTrigger = (left.isValid &&
            left.TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton, out leftTriggerValue) && leftTriggerValue) ||
            OCRAQuestTrackedHandVisual.GetPinchAmount(true, UnityEngine.XR.Hands.XRHandJointID.IndexTip) >= .72f;
        bool leftPrimary = (left.isValid &&
            left.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out leftPrimaryValue) && leftPrimaryValue) ||
            OCRAQuestTrackedHandVisual.GetPinchAmount(true, UnityEngine.XR.Hands.XRHandJointID.MiddleTip) >= .72f;
        bool leftSecondary = (left.isValid &&
            left.TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton, out leftSecondaryValue) && leftSecondaryValue) ||
            OCRAQuestTrackedHandVisual.GetPinchAmount(true, UnityEngine.XR.Hands.XRHandJointID.RingTip) >= .72f;

        if (heldBox == null && !actionBusy &&
            (returnsStage == 0 || returnsStage == 1 || returnsStage == 2 || returnsStage == 5))
        {
            if (grip && !xrRightGripWasPressed)
                TryXRGrab(rightTrackedHand);
            else if (leftGrip && !xrLeftGripWasPressed)
                TryXRGrab(leftTrackedHand);
        }

        if (heldBox != null && !actionBusy)
        {
            // When the second palm reaches the carton and closes, transfer the
            // carry reference to the midpoint between both hands. The box now
            // follows the real two-hand span instead of being carried by one wrist.
            if (grip && leftGrip && !xrBilateralGripActive)
                TryBeginBilateralGrip();

            // If either hand opens first, smoothly rebase the hold to the hand
            // that remains closed. The carton never detaches during handoff.
            if (xrBilateralGripActive && !grip && leftGrip)
                RebaseXRHoldToHand(leftTrackedHand, true);
            else if (xrBilateralGripActive && grip && !leftGrip)
                RebaseXRHoldToHand(rightTrackedHand, false);
            else if (!xrBilateralGripActive && xrHoldingLeftHand && grip && !leftGrip)
                RebaseXRHoldToHand(rightTrackedHand, false);
            else if (!xrBilateralGripActive && !xrHoldingLeftHand && !grip && leftGrip)
                RebaseXRHoldToHand(leftTrackedHand, true);

            bool released = !grip && !leftGrip &&
                (xrRightGripWasPressed || xrLeftGripWasPressed);
            if (released)
            {
                if (returnsStage == 1 || returnsStage == 2)
                    CompleteXRInspectionRelease();
                else
                    CompleteXRRelease();

                if (heldBox != null)
                {
                    rightXRHandArticulation?.SetGrip(1f);
                    leftXRHandArticulation?.SetGrip(1f);
                }
            }
        }

        // Scan and reconditioning remain separate intentional actions.
        if (rightPrimary && !xrRightPrimaryWasPressed && !actionBusy &&
            returnsStage == 0 && heldBox != null && rightTrackedHand != null)
            TryRegisterBarcodeScan(rightTrackedHand.position, .70f);
        else if (rightPrimary && !xrRightPrimaryWasPressed && !actionBusy &&
            returnsStage == 3 && rightTrackedHand != null)
            TryReconditioningAction(rightTrackedHand.position, .70f);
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
        if (returnsStage == 4)
        {
            if (leftTrigger && !xrLeftTriggerWasPressed) SelectDisposition(0);
            if (leftSecondary && !xrLeftSecondaryWasPressed) SelectDisposition(1);
            if (leftPrimary && !xrLeftPrimaryWasPressed) SelectDisposition(2);
        }

        xrRightGripWasPressed = grip;
        xrLeftGripWasPressed = leftGrip;
        xrRightPrimaryWasPressed = rightPrimary;
        xrRightSecondaryWasPressed = rightSecondary;
        xrLeftTriggerWasPressed = leftTrigger;
        xrLeftPrimaryWasPressed = leftPrimary;
        xrLeftSecondaryWasPressed = leftSecondary;
    }

    void GetXRHandContactPose(bool left, out Vector3 position, out Quaternion rotation)
    {
        Transform hand = left ? leftTrackedHand : rightTrackedHand;
        OCRAQuestTrackedHandVisual visual = left ? leftTrackedHandVisual : rightTrackedHandVisual;
        position = hand != null ? hand.position : Vector3.zero;
        rotation = hand != null ? hand.rotation : Quaternion.identity;
        if (visual != null && visual.TryGetPalmPose(out Vector3 palmPosition, out Quaternion palmRotation))
        {
            position = palmPosition;
            rotation = palmRotation;
        }
    }

    void TryBeginBilateralGrip()
    {
        if (heldBox == null || leftTrackedHand == null || rightTrackedHand == null) return;
        GetXRHandContactPose(true, out Vector3 leftPalm, out _);
        GetXRHandContactPose(false, out Vector3 rightPalm, out Quaternion rightRotation);
        Bounds bounds = GetBoxBounds(heldBox);
        if (Vector3.Distance(bounds.ClosestPoint(leftPalm), leftPalm) > .20f ||
            Vector3.Distance(bounds.ClosestPoint(rightPalm), rightPalm) > .20f)
            return;

        xrHoldingHand = rightTrackedHand;
        xrHoldingLeftHand = false;
        xrBilateralGripActive = true;
        Vector3 palmMidpoint = (leftPalm + rightPalm) * .5f;
        xrHoldLocalOffset = heldBox.transform.InverseTransformPoint(palmMidpoint);
        xrHoldLocalRotation = Quaternion.Inverse(rightRotation) * heldBox.transform.rotation;
    }

    void RebaseXRHoldToHand(Transform hand, bool left)
    {
        if (heldBox == null || hand == null) return;
        GetXRHandContactPose(left, out Vector3 contactPoint, out Quaternion contactRotation);
        xrHoldingHand = hand;
        xrHoldingLeftHand = left;
        xrBilateralGripActive = false;
        xrHoldLocalOffset = heldBox.transform.InverseTransformPoint(contactPoint);
        xrHoldLocalRotation = Quaternion.Inverse(contactRotation) * heldBox.transform.rotation;
    }

    void TryRegisterBarcodeScan(Vector3 handPosition, float reach)
    {
        if (returnsStage != 0 || incomingBarcodeScanned || heldBox == null)
        {
            if (heldBox == null) Debug.Log("[Returns] Pick up an incoming parcel first, then present its barcode to the scanner.", this);
            return;
        }
        Transform label = heldBox.transform.Find("RETURN_BARCODE_LABEL");
        GameObject scannerWindow = GameObject.Find("RETURNS_BARCODE_SCAN_WINDOW");
        if (label == null || scannerWindow == null)
        {
            Debug.LogWarning("[Returns] The parcel barcode label or scanner window is missing.", this);
            return;
        }
        float labelDistance = Vector3.Distance(label.position, scannerWindow.transform.position);
        float handDistance = Vector3.Distance(handPosition, scannerWindow.transform.position);
        if (labelDistance > .24f || handDistance > reach)
        {
            Debug.Log("[Returns] Bring the parcel's barcode label directly over the blue scanner window, then press B.", this);
            return;
        }
        incomingBarcodeScanned = true;
        Renderer scanRenderer = scannerWindow.GetComponent<Renderer>();
        if (scanRenderer != null) scanRenderer.material.color = new Color(.08f, .9f, .22f);
        workCycleRecorder?.RegisterPhase("INCOMING_PARCEL_BARCODE_LABEL_SCANNED");
        Debug.Log("[Returns] Barcode scanned. Carry the parcel to the inspection scale and press E to place it.", this);
    }

    void TryReconditioningAction(Vector3 handPosition, float reach)
    {
        if (returnsStage != 3 || activeReturnItem == null) return;
        string toolName = reconditioningStep == 0
            ? "RETURNS_CLEANING_CLOTH_PAD"
            : "RETURNS_FRESH_LABEL_DISPENSER";
        GameObject tool = GameObject.Find(toolName);
        if (tool == null || Vector3.Distance(handPosition, tool.transform.position) > reach)
        {
            Debug.Log(reconditioningStep == 0
                ? "[Returns] Reach to the cleaning cloth pad to clean the product."
                : "[Returns] Reach to the fresh-label dispenser to relabel the product.", this);
            return;
        }

        if (reconditioningStep == 0)
        {
            // Cleaning is visible: remove the scanned intake label and update
            // the housing finish before the new security label is applied.
            Transform oldLabel = activeReturnItem.transform.Find("RETURN_BARCODE_LABEL");
            if (oldLabel != null) oldLabel.gameObject.SetActive(false);
            Renderer productRenderer = activeReturnItem.GetComponent<Renderer>();
            if (productRenderer != null)
                productRenderer.material.color = new Color(.31f, .38f, .42f);

            reconditioningStep = 1;
            Renderer clothRenderer = tool.GetComponent<Renderer>();
            if (clothRenderer != null) clothRenderer.material.color = new Color(.12f,.62f,.34f);
            workCycleRecorder?.RegisterPhase("SURFACE_CLEANING_AND_OLD_LABEL_RESIDUE_REMOVAL");
            Debug.Log("[Returns] Surface cleaned and old intake label removed. Reach to the fresh-label dispenser.", this);
            return;
        }

        // Apply a new physical security label to the returned product, rather
        // than merely changing the dispenser lamp or recording a button press.
        ApplyFreshSecurityLabel(activeReturnItem);
        reconditioningStep = 2;
        returnsStage = 4;
        GameObject freshLabel = GameObject.Find("RETURNS_FRESH_LABEL_OUTPUT");
        Renderer labelRenderer = freshLabel != null ? freshLabel.GetComponent<Renderer>() : null;
        if (labelRenderer != null) labelRenderer.material.color = new Color(.92f,.92f,.78f);
        workCycleRecorder?.RegisterPhase("FRESH_SECURITY_LABEL_AND_REPACKAGING_COMPLETE");
        Debug.Log("[Returns] Fresh security label applied. Select the appropriate physical disposition tote.", this);
    }

    void ApplyFreshSecurityLabel(OCRABox item)
    {
        if (item == null || item.transform.Find("RETURN_FRESH_SECURITY_LABEL") != null) return;
        Material labelMaterial = MakeMat("Fresh returned-product security label", new Color(.94f,.94f,.90f));
        Material inkMaterial = MakeMat("Fresh returned-product barcode ink", new Color(.025f,.025f,.025f));
        GameObject label = GameObject.CreatePrimitive(PrimitiveType.Cube);
        label.name = "RETURN_FRESH_SECURITY_LABEL";
        label.transform.SetParent(item.transform, false);
        label.transform.localPosition = new Vector3(0f, .0615f, 0f);
        label.transform.localRotation = Quaternion.identity;
        label.transform.localScale = new Vector3(.135f, .002f, .070f);
        label.GetComponent<Renderer>().sharedMaterial = labelMaterial;
        Collider labelCollider = label.GetComponent<Collider>();
        if (labelCollider != null) labelCollider.enabled = false;

        for (int stripe = 0; stripe < 11; stripe++)
        {
            GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = "RETURN_FRESH_SECURITY_BAR";
            bar.transform.SetParent(label.transform, false);
            float x = -.43f + stripe * .086f;
            float width = stripe % 3 == 0 ? .045f : .022f;
            bar.transform.localPosition = new Vector3(x, 1.1f, 0f);
            bar.transform.localScale = new Vector3(width, .25f, .82f);
            bar.GetComponent<Renderer>().sharedMaterial = inkMaterial;
            Collider barCollider = bar.GetComponent<Collider>();
            if (barCollider != null) barCollider.enabled = false;
        }
    }

    void TryXRGrab(Transform hand)
    {
        if (hand == null || heldBox != null) return;
        bool left = hand == leftTrackedHand;
        GetXRHandContactPose(left, out Vector3 contactPoint, out Quaternion contactRotation);

        OCRABox candidate = FindNearestReturnProduct(contactPoint, .12f);
        if (candidate == null) return;
        if (returnsStage == 5 && candidate != activeReturnItem) return;

        if (returnsStage == 0)
        {
            inspectionRotations = 0;
            workCycleRecorder?.RegisterPickStart(candidate);
        }
        else if (returnsStage == 5)
            workCycleRecorder?.RegisterPhase("REACH_TO_DISPOSITION_TOTE_START");
        else
        {
            if (candidate != activeReturnItem) return;
            inspectionGrabStartRotation = candidate.transform.rotation;
            workCycleRecorder?.RegisterPhase("MANUAL_CONDITION_INSPECTION_GRIP_START");
        }

        heldBox = candidate;
        rightXRHandArticulation?.SetIgnoredObject(candidate.transform);
        leftXRHandArticulation?.SetIgnoredObject(candidate.transform);
        rightTrackedHandVisual?.SetIgnoredObject(candidate.transform);
        leftTrackedHandVisual?.SetIgnoredObject(candidate.transform);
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
            heldBody.detectCollisions = true;
        }
        candidate.held = true;
        candidate.availableForPicking = false;
        if (returnsStage == 0 || returnsStage == 5)
            actionRecorder?.BeginPick(candidate);
        workCycleRecorder?.RegisterPhase("BILATERAL_GRIP_ESTABLISHED");

        xrHoldingHand = hand;
        xrHoldingLeftHand = left;
        xrBilateralGripActive = false;

        // Register the grasp at the palm's actual carton-side contact, not at
        // the wrist/palm origin. Keep the palm centre a small distance outside
        // the carton so the tracked fingers can wrap around its side without
        // the box snapping through the hand on the first held frame.
        Bounds graspBounds = GetBoxBounds(candidate);
        Vector3 surfaceContact = graspBounds.ClosestPoint(contactPoint);
        Vector3 outward = contactPoint - surfaceContact;
        if (outward.sqrMagnitude < .000001f)
            outward = contactRotation * Vector3.forward;
        outward.Normalize();
        Vector3 palmAnchor = surfaceContact + outward * .035f;
        xrHoldLocalOffset = candidate.transform.InverseTransformPoint(palmAnchor);
        xrHoldLocalRotation = Quaternion.Inverse(contactRotation) * candidate.transform.rotation;
    }

    OCRABox FindNearestReturnProduct(Vector3 handPosition, float maximumSurfaceDistance)
    {
        OCRABox[] items = FindObjectsByType<OCRABox>(FindObjectsSortMode.None);
        OCRABox best = null;
        // Grabbing is contact-driven: measured thumb/index pinch points must be
        // within 55 mm of the carton surface; controller grip poses get 120 mm.
        // A wrist 30+ cm away can no longer select or magnetically pull a box.
        float bestDistance = maximumSurfaceDistance;
        foreach (OCRABox item in items)
        {
            if (item == null || item.held ||
                (!item.availableForPicking && returnsStage != 1 && returnsStage != 2) ||
                item.processed) continue;
            if ((returnsStage == 1 || returnsStage == 2 || returnsStage == 5) &&
                item != activeReturnItem) continue;
            Vector3 closestPoint = GetBoxBounds(item).ClosestPoint(handPosition);
            float distance = Vector3.Distance(handPosition, closestPoint);
            if (distance >= bestDistance) continue;

            // Do not allow a nearby carton to be selected through a bench,
            // tote wall or another solid part of the workstation. Ignore the
            // worker rig itself, but inspect every other solid hit on the ray.
            if (distance > .001f)
            {
                RaycastHit[] visibilityHits = Physics.RaycastAll(
                    handPosition, (closestPoint - handPosition) / distance, distance + .015f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                bool blockedByWorkstation = false;
                foreach (RaycastHit visibilityHit in visibilityHits)
                {
                    Collider hitCollider = visibilityHit.collider;
                    if (hitCollider == null) continue;
                    Transform hitTransform = hitCollider.transform;
                    if (hitTransform == transform || hitTransform.IsChildOf(transform))
                        continue;
                    bool hitIsCandidate = hitTransform == item.transform ||
                        hitTransform.IsChildOf(item.transform) ||
                        item.transform.IsChildOf(hitTransform);
                    if (!hitIsCandidate)
                    {
                        blockedByWorkstation = true;
                        break;
                    }
                }
                if (blockedByWorkstation) continue;
            }

            bestDistance = distance;
            best = item;
        }
        return best;
    }

    void UpdateXRHeldBox()
    {
        if (heldBox == null || xrHoldingHand == null || actionBusy) return;

        Vector3 contactPoint;
        Quaternion contactRotation;
        if (xrBilateralGripActive)
        {
            GetXRHandContactPose(true, out Vector3 leftPalm, out _);
            GetXRHandContactPose(false, out Vector3 rightPalm, out contactRotation);
            contactPoint = (leftPalm + rightPalm) * .5f;
        }
        else
        {
            GetXRHandContactPose(xrHoldingLeftHand, out contactPoint, out contactRotation);
        }

        Quaternion rotation = contactRotation * xrHoldLocalRotation;
        Vector3 target = contactPoint - rotation * xrHoldLocalOffset;
        SetHeldPose(target, rotation);

        // Both tracked skeletons remain independently driven by their own joints.
        // Only the carton follows the shared palm midpoint during a bilateral grip.
        UpdateXRArmGeometry();
    }

    void CompleteXRInspectionRelease()
    {
        if (heldBox == null || xrHoldingHand == null) return;
        OCRABox inspected = heldBox;

        // Inspection handling is a supported bench operation, not a free drop.
        // Refuse to release if the operator has moved the product beyond the scale.
        if (!IsInsideReturnsDestination(inspected, 0, -1))
        {
            Debug.Log("[Returns XR] Keep the product supported on the inspection scale before opening your grip.", this);
            rightXRHandArticulation?.SetGrip(1f);
            leftXRHandArticulation?.SetGrip(1f);
            return;
        }

        float rotationDegrees = Quaternion.Angle(inspectionGrabStartRotation, inspected.transform.rotation);
        if (heldBody != null)
        {
            heldBody.position = inspected.transform.position;
            heldBody.rotation = inspected.transform.rotation;
            if (!heldBody.isKinematic)
            {
                heldBody.linearVelocity = Vector3.zero;
                heldBody.angularVelocity = Vector3.zero;
            }
            heldBody.constraints = RigidbodyConstraints.FreezeAll;
            heldBody.detectCollisions = true;
            heldBody.isKinematic = true;
            Physics.SyncTransforms();
        }
        inspected.held = false;
        inspected.availableForPicking = false;
        if (rotationDegrees >= 25f)
        {
            inspectionRotations++;
            workCycleRecorder?.RegisterPhase("MANUAL_PRODUCT_REORIENTATION_" +
                Mathf.RoundToInt(rotationDegrees).ToString() + "_DEGREES");
        }
        else
            workCycleRecorder?.RegisterPhase("MANUAL_PRODUCT_REPOSITION_WITHOUT_TURN");

        heldBox = null;
        heldBody = null;
        xrHoldingHand = null;
        xrHoldingLeftHand = false;
        xrBilateralGripActive = false;
        rightXRHandArticulation?.SetIgnoredObject(null);
        leftXRHandArticulation?.SetIgnoredObject(null);
        rightTrackedHandVisual?.SetIgnoredObject(null);
        leftTrackedHandVisual?.SetIgnoredObject(null);
        rightXRHandArticulation?.SetGrip(0f);
        leftXRHandArticulation?.SetGrip(0f);
        rightXRHandArticulation?.ResetVisualPose();
        leftXRHandArticulation?.ResetVisualPose();
        UpdateXRArmGeometry();
    }

    bool IsInsideReturnsDestination(OCRABox box, int stage, int disposition)
    {
        if (box == null) return false;
        Bounds product = GetBoxBounds(box);

        if (stage == 0)
        {
            GameObject scale = GameObject.Find("Industrial weighing scale");
            if (scale == null) return false;
            Renderer renderer = scale.GetComponentInChildren<Renderer>();
            Collider collider = scale.GetComponentInChildren<Collider>();
            Bounds support = collider != null ? collider.bounds :
                renderer != null ? renderer.bounds : new Bounds();
            if (support.size == Vector3.zero) return false;
            return product.min.x >= support.min.x + .005f &&
                   product.max.x <= support.max.x - .005f &&
                   product.min.z >= support.min.z + .005f &&
                   product.max.z <= support.max.z - .005f &&
                   product.min.y >= support.max.y - .035f &&
                   product.min.y <= support.max.y + .10f &&
                   product.max.y <= support.max.y + .28f;
        }

        if (stage == 5)
        {
            string toteName = disposition == 0 ? "RETURNS_RESTOCK_TOTE" :
                              disposition == 1 ? "RETURNS_REWORK_TOTE" :
                              "RETURNS_RECYCLE_TOTE";
            GameObject floor = GameObject.Find(toteName + "_FLOOR");
            if (floor == null) return false;
            Collider floorCollider = floor.GetComponent<Collider>();
            Renderer floorRenderer = floor.GetComponent<Renderer>();
            Bounds support = floorCollider != null ? floorCollider.bounds :
                floorRenderer != null ? floorRenderer.bounds : new Bounds();
            if (support.size == Vector3.zero) return false;
            return product.min.x >= support.min.x + .015f &&
                   product.max.x <= support.max.x - .015f &&
                   product.min.z >= support.min.z + .015f &&
                   product.max.z <= support.max.z - .015f &&
                   product.min.y >= support.max.y - .035f &&
                   product.min.y <= support.max.y + .10f &&
                   product.max.y <= support.max.y + .30f;
        }
        return false;
    }

    void CompleteXRRelease()
    {
        if (heldBox == null || xrHoldingHand == null) return;
        OCRABox placed = heldBox;
        // Release at the exact pose produced by the worker's tracked hand.
        // Never teleport the product to a scripted centre point: validate the
        // actual collider footprint against the scale or selected tote instead.
        Vector3 target = placed.transform.position;
        Quaternion releaseRotation = placed.transform.rotation;
        if (!IsInsideReturnsDestination(placed, returnsStage, selectedDisposition))
        {
            Debug.Log("[Returns XR] The product is not fully supported by the inspection scale or selected output tote. Keep holding it and position it inside the destination.", this);
            return;
        }
        if (!TrySettleHeldBoxAtPlacement(target, releaseRotation))
        {
            Debug.LogWarning("[Returns XR] The destination is obstructed. Keep holding the product and clear the surface before releasing.", this);
            return;
        }
        if (heldBody != null)
        {
            heldBody.position = target;
            heldBody.rotation = releaseRotation;
            if (!heldBody.isKinematic)
            {
                heldBody.linearVelocity = Vector3.zero;
                heldBody.angularVelocity = Vector3.zero;
            }
            heldBody.detectCollisions = true;
            // Keep the inspection-scale item fixed. For an output tote, preserve
            // translation so the conveyor can take ownership without a gravity frame.
            heldBody.constraints = returnsStage == 0
                ? RigidbodyConstraints.FreezeAll
                : RigidbodyConstraints.FreezeRotationX |
                  RigidbodyConstraints.FreezeRotationY |
                  RigidbodyConstraints.FreezeRotationZ;
            heldBody.isKinematic = true;
            Physics.SyncTransforms();
        }
        placed.held = false;
        if (returnsStage == 0)
        {
            actionRecorder?.RecordIntermediatePlace(placed,"PLACE_ON_INSPECTION_SURFACE");
            activeReturnItem = placed;
            returnsStage = 1;
            workCycleRecorder?.RegisterPhase("PLACE_ON_INSPECTION_SURFACE");
        }
        else if (returnsStage == 5)
        {
            actionRecorder?.EndPlace(placed);
            OCRAProductionLineController line = FindFirstObjectByType<OCRAProductionLineController>();
            line?.RegisterReturnDisposition(placed,selectedDisposition);
            workCycleRecorder?.RegisterPlaceComplete(placed);
            completedOrdersThisSession++;
            activeReturnItem = null;
            selectedDisposition = -1;
            reconditioningStep = 0;
            returnsStage = 0;
        }
        workCycleRecorder?.RegisterPhase("CONTROLLED_PLACE_RELEASE");
        heldBox = null;
        heldBody = null;
        xrHoldingHand = null;
        xrHoldingLeftHand = false;
        xrBilateralGripActive = false;
        rightXRHandArticulation?.SetIgnoredObject(null);
        leftXRHandArticulation?.SetIgnoredObject(null);
        rightTrackedHandVisual?.SetIgnoredObject(null);
        leftTrackedHandVisual?.SetIgnoredObject(null);
        rightXRHandArticulation?.ResetVisualPose();
        leftXRHandArticulation?.ResetVisualPose();
        rightXRHandArticulation?.SetGrip(0f);
        leftXRHandArticulation?.SetGrip(0f);
        UpdateXRArmGeometry();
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
                // H = surface cleaning; J = fresh-label / repack action.
                // C remains crouch and L remains conveyor emergency-stop reset.
                if (k.hKey.wasPressedThisFrame && reconditioningStep == 0)
                    TryReconditioningAction(workerCamera.transform.position, 1.35f);
                if (k.jKey.wasPressedThisFrame && reconditioningStep == 1)
                    TryReconditioningAction(workerCamera.transform.position, 1.35f);
            }
            if (returnsStage == 4)
            {
                if (k.digit1Key.wasPressedThisFrame) SelectDisposition(0);
                if (k.digit2Key.wasPressedThisFrame) SelectDisposition(1);
                if (k.digit3Key.wasPressedThisFrame) SelectDisposition(2);
            }
        }

if (k.bKey.wasPressedThisFrame && returnsStage == 0 && heldBox != null)
            TryRegisterBarcodeScan(workerCamera.transform.position, 1.35f);

        if (k.eKey.wasPressedThisFrame && !actionBusy)
        {
            if (heldBox == null && (returnsStage == 0 || returnsStage == 5))
                StartCoroutine(PickSequence());
            else if (heldBox != null)
                StartCoroutine(PlaceSequence());
        }
    }

    void SelectDisposition(int value)
    {
        if (returnsStage != 4 || reconditioningStep < 2 ||
            activeReturnItem == null || !activeReturnItem.functionalTestComplete) return;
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
        returnsStage = 5;
        activeReturnItem.disposition = value;
        activeReturnItem.availableForPicking = true;
        workCycleRecorder?.RegisterPhase(value == 0 ? "DISPOSITION_RESTOCK" :
            value == 1 ? "DISPOSITION_REWORK" : "DISPOSITION_RECYCLE");
        Debug.Log("[Returns] Disposition selected: " +
            (value == 0 ? "RESTOCK" : value == 1 ? "REWORK" : "RECYCLE") +
            ". Pick the reconditioned product and place it in the matching output tote.", this);
    }

    IEnumerator RotateInspectionItem()
    {
        if (activeReturnItem == null || actionBusy) yield break;
        actionBusy = true;
        OCRABox item = activeReturnItem;
        rightXRHandArticulation?.SetIgnoredObject(item.transform);
        leftXRHandArticulation?.SetIgnoredObject(item.transform);
        Rigidbody body = item.GetComponent<Rigidbody>();
        if (body != null)
        {
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            body.constraints = RigidbodyConstraints.None;
            body.isKinematic = true;
            body.detectCollisions = true;
        }

        // Reach to the two support points first. The wrists remain body-oriented;
        // the hands move around the carton as it is turned, rather than inheriting
        // the carton's rotation as their own wrist rotation.
        GetSideGripPose(item, true, out Vector3 leftTarget, out Quaternion leftRotation);
        GetSideGripPose(item, false, out Vector3 rightTarget, out Quaternion rightRotation);
        bool useXRHands = UnityEngine.XR.XRSettings.isDeviceActive &&
            UnityEngine.XR.XRSettings.loadedDeviceName != "" &&
            leftXRHandArticulation != null && rightXRHandArticulation != null;
        Vector3 leftStart = useXRHands
            ? leftXRHandArticulation.GetVisualWorldPosition() : leftGlove.position;
        Vector3 rightStart = useXRHands
            ? rightXRHandArticulation.GetVisualWorldPosition() : rightGlove.position;
        Quaternion leftStartRotation = useXRHands
            ? leftXRHandArticulation.GetVisualWorldRotation() : leftGlove.rotation;
        Quaternion rightStartRotation = useXRHands
            ? rightXRHandArticulation.GetVisualWorldRotation() : rightGlove.rotation;
        float reachT = 0f;
        while (reachT < 1f)
        {
            reachT += Time.deltaTime / .25f;
            float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(reachT));
            Vector3 leftPose = Vector3.Lerp(leftStart, leftTarget, e);
            Vector3 rightPose = Vector3.Lerp(rightStart, rightTarget, e);
            Quaternion leftPoseRotation = Quaternion.Slerp(leftStartRotation, leftRotation, e);
            Quaternion rightPoseRotation = Quaternion.Slerp(rightStartRotation, rightRotation, e);
            float curl = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.45f, 1f, e));
            if (useXRHands)
            {
                leftXRHandArticulation.SetVisualPoseWorld(leftPose, leftPoseRotation);
                rightXRHandArticulation.SetVisualPoseWorld(rightPose, rightPoseRotation);
                leftXRHandArticulation.SetGrip(curl);
                rightXRHandArticulation.SetGrip(curl);
                UpdateXRArmGeometry();
            }
            else
            {
                leftGlove.SetPositionAndRotation(leftPose, leftPoseRotation);
                rightGlove.SetPositionAndRotation(rightPose, rightPoseRotation);
                SetFingerCurl(true, curl);
                UpdateArmGeometry();
            }
            yield return null;
        }

        Quaternion from = item.transform.rotation;
        Quaternion to = from * Quaternion.Euler(0f, 90f, 0f);
        Vector3 pivot = item.transform.position;
        float turnT = 0f;
        while (turnT < 1f)
        {
            turnT += Time.deltaTime / .65f;
            float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(turnT));
            Quaternion current = Quaternion.Slerp(from, to, e);
            // Apply the kinematic pose immediately. MoveRotation is deferred
            // to the next physics step and the original OCRABox constraints
            // froze all three rotation axes, so the hands previously animated
            // around a product that never actually turned.
            item.transform.SetPositionAndRotation(pivot, current);
            if (body != null)
            {
                body.position = pivot;
                body.rotation = current;
            }
            Physics.SyncTransforms();

            // Recompute the underhand cradle from the product's new orientation.
            GetSideGripPose(item, true, out Vector3 lp, out Quaternion lr);
            GetSideGripPose(item, false, out Vector3 rp, out Quaternion rr);
            if (useXRHands)
            {
                leftXRHandArticulation.SetVisualPoseWorld(lp, lr);
                rightXRHandArticulation.SetVisualPoseWorld(rp, rr);
                leftXRHandArticulation.SetGrip(1f);
                rightXRHandArticulation.SetGrip(1f);
                UpdateXRArmGeometry();
            }
            else
            {
                leftGlove.SetPositionAndRotation(lp, lr);
                rightGlove.SetPositionAndRotation(rp, rr);
                SetFingerCurl(true, 1f);
                UpdateArmGeometry();
            }
            yield return null;
        }

        if (body != null)
        {
            body.position = pivot;
            body.rotation = to;
            body.constraints = RigidbodyConstraints.FreezeRotationX |
                               RigidbodyConstraints.FreezeRotationY |
                               RigidbodyConstraints.FreezeRotationZ;
        }
        else item.transform.rotation = to;

        inspectionRotations++;
        workCycleRecorder?.RegisterPhase("MANUAL_PRODUCT_REORIENTATION");
        yield return ReturnHandsToRest(.20f);
        rightXRHandArticulation?.SetIgnoredObject(null);
        leftXRHandArticulation?.SetIgnoredObject(null);
        rightTrackedHandVisual?.SetIgnoredObject(null);
        leftTrackedHandVisual?.SetIgnoredObject(null);
        actionBusy = false;
    }

    bool IsAtFunctionalTestDock()
    {
        GameObject connector = GameObject.Find("RETURNS_FUNCTION_TEST_CONNECTOR");
        if (connector == null) return false;

        Vector3 operatorPoint = workerCamera != null ? workerCamera.transform.position : transform.position;
        float reach = 1.35f;
        if (xrWasActive)
        {
            GetXRHandContactPose(true, out operatorPoint, out _);
            reach = .70f;
        }
        return Vector3.Distance(operatorPoint, connector.transform.position) <= reach;
    }

    IEnumerator RunFunctionalTest()
    {
        if (activeReturnItem == null || actionBusy) yield break;
        if (!IsAtFunctionalTestDock())
        {
            Debug.Log(xrWasActive
                ? "[Returns] Reach your left hand to the functional-test connector before starting the test."
                : "[Returns] Move beside the functional-test connector before pressing T.", this);
            yield break;
        }

        GameObject connector = GameObject.Find("RETURNS_FUNCTION_TEST_CONNECTOR");
        Renderer connectorRenderer = connector != null ? connector.GetComponent<Renderer>() : null;
        GameObject testStatus = GameObject.Find("RETURNS_TEST_STATUS_INDICATOR");
        Renderer testStatusRenderer = testStatus != null ? testStatus.GetComponent<Renderer>() : null;

        actionBusy = true;
        workCycleRecorder?.RegisterPhase("FUNCTIONAL_TEST_CONNECT_AND_START");
        if (connectorRenderer != null) connectorRenderer.material.color = new Color(.95f,.58f,.08f);
        if (testStatusRenderer != null) testStatusRenderer.material.color = new Color(.95f,.58f,.08f);

        Rigidbody body = activeReturnItem.GetComponent<Rigidbody>();
        if (body != null)
        {
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            body.constraints = RigidbodyConstraints.FreezeAll;
            body.isKinematic = true;
        }

        // Keep the product supported on the scale while the test dock completes
        // its cycle. The result is displayed on the physical pass/fail indicators.
        yield return new WaitForSeconds(1.0f);

        if (activeReturnItem == null)
        {
            actionBusy = false;
            yield break;
        }

        activeReturnItem.functionalTestComplete = true;
        GameObject passLamp = GameObject.Find("RETURNS_TEST_PASS_INDICATOR");
        GameObject failLamp = GameObject.Find("RETURNS_TEST_FAIL_INDICATOR");
        if (passLamp != null) passLamp.SetActive(activeReturnItem.functionalTestPass);
        if (failLamp != null) failLamp.SetActive(!activeReturnItem.functionalTestPass);
        if (connectorRenderer != null)
            connectorRenderer.material.color = activeReturnItem.functionalTestPass
                ? new Color(.08f,.65f,.22f) : new Color(.82f,.06f,.025f);
        if (testStatusRenderer != null)
            testStatusRenderer.material.color = activeReturnItem.functionalTestPass
                ? new Color(.08f,.85f,.24f) : new Color(.9f,.06f,.025f);

        returnsStage = 3;
        workCycleRecorder?.RegisterPhase(activeReturnItem.functionalTestPass
            ? "FUNCTIONAL_TEST_PASS" : "FUNCTIONAL_TEST_FAIL");
        Debug.Log("[Returns] Functional test " +
            (activeReturnItem.functionalTestPass ? "PASSED" : "FAILED") +
            ". Clean the surface, then apply a fresh security label before disposition.", this);
        actionBusy = false;
    }

    IEnumerator PickSequence()
    {
        OCRABox candidate = FindReachableBox();
        if (candidate == null || (returnsStage == 5 && candidate != activeReturnItem)) yield break;
        actionBusy = true;
        itemReorientedForTote = false;
        if (returnsStage == 0) inspectionRotations = 0;
        if (returnsStage == 0) workCycleRecorder?.RegisterPickStart(candidate);
        else workCycleRecorder?.RegisterPhase("REACH_TO_DISPOSITION_TOTE_START");

        Vector3 startPosition = candidate.transform.position;
        Quaternion startRotation = candidate.transform.rotation;
        yield return MoveHandsToWorldBox(candidate, reachDuration);

        SetFingerCurl(true, .25f);
        yield return new WaitForSeconds(.08f);
        SetFingerCurl(true, .65f);
        yield return new WaitForSeconds(.08f);
        SetFingerCurl(true, 1f);

        heldBox = candidate;
        heldBody = candidate.GetComponent<Rigidbody>();
        heldBoxRotationOffset = Quaternion.Inverse(Quaternion.Euler(0f, transform.eulerAngles.y, 0f)) * startRotation;
        if (heldBody != null)
        {
            if (!heldBody.isKinematic) { heldBody.linearVelocity = Vector3.zero; heldBody.angularVelocity = Vector3.zero; }
            heldBody.constraints = RigidbodyConstraints.None;
            heldBody.isKinematic = true;
            // Keep the item's colliders active while held. SetHeldPose performs
            // swept-volume checks against the bench, tote walls and other loads;
            // disabling collisions here allowed visual and physical tunnelling.
            heldBody.detectCollisions = true;
        }
        heldBox.held = true;
        heldBox.availableForPicking = false;
        actionRecorder?.BeginPick(heldBox);
        workCycleRecorder?.RegisterPhase("BILATERAL_GRIP_ESTABLISHED");

        // Lift the product and keep both palms registered to its side faces.
        // Do not move the hands independently and then rebase the box offset:
        // that creates a second displacement on the first UpdateHeldBox frame.
        // The carton is the grasp reference throughout the lift; hand poses are
        // recomputed from its actual collider bounds every frame.
        // Clear the tote/bench support by only 40 mm. The previous 120 mm
        // forced lift made the product visibly rise away from the fingertips
        // before it was established as a stable two-hand carry.
        Vector3 liftStart = candidate.transform.position;
        Vector3 liftEnd = liftStart + Vector3.up * .04f;
        float liftT = 0f;
        while (liftT < 1f)
        {
            liftT += Time.deltaTime / .28f;
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(liftT));
            SetHeldPose(Vector3.Lerp(liftStart, liftEnd, blend), startRotation);
            SetHandsForCarry(Mathf.Lerp(.9f, 1f, blend));
            yield return null;
        }
        SetHeldPose(liftEnd, startRotation);
        SetHandsForCarry(1f);

        // Capture the exact final relationship used by UpdateHeldBox. This
        // makes its first frame position-continuous instead of snapping the
        // product relative to the already-raised wrists.
        heldLeftHandCameraLocal = workerCamera.transform.InverseTransformPoint(leftGlove.position);
        heldRightHandCameraLocal = workerCamera.transform.InverseTransformPoint(rightGlove.position);
        heldLeftHandCameraRotation = Quaternion.Inverse(workerCamera.transform.rotation) * leftGlove.rotation;
        heldRightHandCameraRotation = Quaternion.Inverse(workerCamera.transform.rotation) * rightGlove.rotation;
        Vector3 finalPalmMidpoint = (leftGlove.position + rightGlove.position) * .5f;
        heldBoxFromGripOffsetCameraLocal =
            workerCamera.transform.InverseTransformVector(heldBox.transform.position - finalPalmMidpoint);
        actionBusy = false;
        workCycleRecorder?.RegisterPhase("LIFT_FROM_SUPPORT_SURFACE");
    }

    IEnumerator PlaceSequence()
    {
        if (returnsStage == 0 && !incomingBarcodeScanned)
        {
            Debug.Log("[Returns] Scan the parcel barcode first: hold the parcel over the blue scanner and press B, then place it on the inspection scale.", this);
            yield break;
        }
        actionBusy = true;
        Vector3 start = heldBox.transform.position;
        Vector3 target = FindPlacementCenter(heldBox);
        if (Vector3.Distance(workerCamera.transform.position,target) > placeReach)
        {
            actionBusy = false;
            Debug.Log("[Returns] Walk beside the inspection surface or selected disposition tote before releasing.",this);
            yield break;
        }

        // Carry only a small clearance above the destination before lowering.
        Vector3 aboveTarget = target + Vector3.up * .08f;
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
            SetHeldPose(Vector3.Lerp(lowerStart,target,e),endRot, true);
            // Maintain a closed grasp while lowering, then progressively
            // extend the fingers as the carton makes contact with the surface.
            SetHandsForCarry(1f - e);
            yield return null;
        }

        OCRABox placed = heldBox;
        // Do not teleport a carton through a tote rim or bench after the
        // collision-aware lowering animation. Permit only the tiny final
        // numerical settling tolerance; otherwise keep it in the operator's grip.
        if (Vector3.Distance(heldBox.transform.position, target) > .03f)
        {
            actionBusy = false;
            Debug.LogWarning("[Returns] Placement path is obstructed. Keep holding the product and clear the tote/bench opening.", this);
            yield break;
        }
        if (!TrySettleHeldBoxAtPlacement(target, endRot))
        {
            actionBusy = false;
            Debug.LogWarning("[Returns] Target tote/bench is occupied; move the existing carton before placing another.", this);
            yield break;
        }
        if (heldBody != null)
        {
            // The inspection scale is a fixed weighing surface. Keep its parcel
            // kinematic after the controlled placement so contact errors cannot
            // make it fall or bounce. Do not write velocity properties while
            // the body is kinematic (Unity logs a warning for those writes).
            heldBody.position = target;
            heldBody.rotation = endRot;
            heldBody.detectCollisions = true;
            if (returnsStage == 0)
            {
                if (!heldBody.isKinematic)
                {
                    heldBody.linearVelocity = Vector3.zero;
                    heldBody.angularVelocity = Vector3.zero;
                }
                heldBody.constraints = RigidbodyConstraints.FreezeAll;
                heldBody.isKinematic = true;
            }
            else
            {
                // Hand the carton to the conveyor as a settled kinematic load.
                // A one-frame dynamic release made cartons fall through or bounce
                // out of the open disposition tote before the belt took ownership.
                if (!heldBody.isKinematic)
                {
                    heldBody.linearVelocity = Vector3.zero;
                    heldBody.angularVelocity = Vector3.zero;
                }
                heldBody.constraints = RigidbodyConstraints.None;
                heldBody.isKinematic = true;
            }
            Physics.SyncTransforms();
        }
        else
            placed.transform.rotation = endRot;
        placed.held = false;
        if (heldBody != null)
        {
            heldBody.detectCollisions = true;
            Physics.SyncTransforms();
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
            incomingBarcodeScanned = false;
            returnsStage = 1;
            workCycleRecorder?.RegisterPhase("PLACE_ON_INSPECTION_SURFACE");
            Debug.Log("[Returns] Product on inspection surface. Rotate with R, record visual inspection with I, then run functional test with T.",this);
        }
        else if (returnsStage == 5)
        {
            placed.availableForPicking = false;
            OCRAProductionLineController line = FindFirstObjectByType<OCRAProductionLineController>();
            line?.RegisterReturnDisposition(placed,selectedDisposition);
            workCycleRecorder?.RegisterPlaceComplete(placed);
            completedOrdersThisSession++;
            activeReturnItem = null;
            selectedDisposition = -1;
            incomingBarcodeScanned = false;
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
        bool useXRHands = UnityEngine.XR.XRSettings.isDeviceActive &&
            UnityEngine.XR.XRSettings.loadedDeviceName != "" &&
            leftXRHandArticulation != null && rightXRHandArticulation != null;
        if (useXRHands)
        {
            Vector3 leftStart = leftXRHandArticulation.GetVisualWorldPosition();
            Vector3 rightStart = rightXRHandArticulation.GetVisualWorldPosition();
            Quaternion leftStartRotation = leftXRHandArticulation.GetVisualWorldRotation();
            Quaternion rightStartRotation = rightXRHandArticulation.GetVisualWorldRotation();
            float xrT = 0f;
            while (xrT < 1f)
            {
                xrT += Time.deltaTime / Mathf.Max(.05f, duration);
                float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(xrT));
                Vector3 leftTarget = leftTrackedHand != null ? leftTrackedHand.position : leftStart;
                Vector3 rightTarget = rightTrackedHand != null ? rightTrackedHand.position : rightStart;
                Quaternion wristToPalm = Quaternion.Euler(90f, 0f, 0f);
                Quaternion leftTargetRotation = leftTrackedHand != null
                    ? leftTrackedHand.rotation * wristToPalm : leftStartRotation;
                Quaternion rightTargetRotation = rightTrackedHand != null
                    ? rightTrackedHand.rotation * wristToPalm : rightStartRotation;
                leftXRHandArticulation.SetVisualPoseWorld(
                    Vector3.Lerp(leftStart, leftTarget, e),
                    Quaternion.Slerp(leftStartRotation, leftTargetRotation, e));
                rightXRHandArticulation.SetVisualPoseWorld(
                    Vector3.Lerp(rightStart, rightTarget, e),
                    Quaternion.Slerp(rightStartRotation, rightTargetRotation, e));
                leftXRHandArticulation.SetGrip(1f - e);
                rightXRHandArticulation.SetGrip(1f - e);
                UpdateXRArmGeometry();
                yield return null;
            }
            leftXRHandArticulation.ResetVisualPose();
            rightXRHandArticulation.ResetVisualPose();
            leftXRHandArticulation.SetGrip(0f);
            rightXRHandArticulation.SetGrip(0f);
            leftXRHandArticulation.SetIgnoredObject(null);
            rightXRHandArticulation.SetIgnoredObject(null);
            UpdateXRArmGeometry();
            yield break;
        }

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
            SetFingerCurl(false, 1f - e);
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
        // Keep the operator's viewpoint stable. The previous scripted camera
        // lean moved the whole world while the hands were reaching, then restored
        // only part of the view during later actions. Reach with the arms, not by
        // translating the camera and making the carton appear to float.
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(.05f, duration * 1.35f);
            float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            leftGlove.SetPositionAndRotation(Vector3.Lerp(startL, targetL, e), Quaternion.Slerp(startRotL, rotL, e));
            rightGlove.SetPositionAndRotation(Vector3.Lerp(startR, targetR, e), Quaternion.Slerp(startRotR, rotR, e));
            // Keep the fingers relaxed during the reach; closing before the
            // palms contact the carton makes the hand look like a claw.
            SetFingerCurl(false, 0f);
            UpdateArmGeometry();
            yield return null;
        }
        leftGlove.SetPositionAndRotation(targetL, rotL);
        rightGlove.SetPositionAndRotation(targetR, rotR);
        // Close only after both palms have reached the opposing carton faces.
        float close = 0f;
        while (close < 1f)
        {
            close += Time.deltaTime / .22f;
            SetFingerCurl(true, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(close)));
            UpdateArmGeometry();
            yield return null;
        }
    }

    void GetSideGripPose(OCRABox box, bool left, out Vector3 position, out Quaternion rotation)
    {
        Bounds bounds = GetBoxBounds(box);
        // The hands approach the two opposing vertical faces of the carton.
        // The palm normal is local +Z, the fingers extend along local +Y,
        // and the wrist exits local -Z (the same frame used by CreateGlove).
        Vector3 sideAxis = Vector3.ProjectOnPlane(box.transform.right, Vector3.up).normalized;
        if (sideAxis.sqrMagnitude < .001f) sideAxis = Vector3.right;

        Vector3 outward = sideAxis * (left ? -1f : 1f);
        float halfWidth = Mathf.Abs(sideAxis.x) * bounds.extents.x
                        + Mathf.Abs(sideAxis.z) * bounds.extents.z;
        // Keep the palm outside the carton and raise the wrist/palm centre so the
        // articulated fingers approach the side face from above the support
        // plane. The previous low palm target sent the fingertips through the
        // inspection bench and tote floor during the closing animation.
        // Put the padded palm against (not 56 mm away from) the carton.
        // Fingers extend down the side face and curl inward; a large palm
        // offset made the hand float beside the carton while fingertips crossed
        // its volume.
        const float palmClearance = .014f;
        // Grip the upper third of the carton. A centre-height palm made the
        // long fingers extend below the carton bottom and into the table/tote
        // floor. Raising the palm keeps the fingertips on the side wall with
        // clearance above the support surface.
        float palmInset = Mathf.Min(.018f, bounds.extents.y * .22f);
        float palmHeight = Mathf.Max(0f, bounds.extents.y - palmInset);
        position = bounds.center + outward * (halfWidth + palmClearance)
                 + Vector3.up * palmHeight;

        // Local +Z is the gripping surface and faces inward at the carton.
        // Local +Y points down the carton side; the wrist heel (-Y) points up
        // to the elbow. This makes the hand a vertical side power-grip, not a
        // horizontal claw hidden behind the carton.
        rotation = Quaternion.LookRotation(-outward, Vector3.down);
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
        Quaternion targetRotation =
            Quaternion.Euler(0f, transform.eulerAngles.y, 0f) * heldBoxRotationOffset;

        // Resolve the support from the actual scene object. Never send a carton
        // to a duplicated hard-coded coordinate if the scale/tote is repositioned
        // or a different saved warehouse scene is loaded.
        GameObject supportObject = null;
        if (returnsStage == 0)
            supportObject = GameObject.Find("Industrial weighing scale");
        else if (returnsStage == 5)
        {
            string toteName = selectedDisposition == 0 ? "RETURNS_RESTOCK_TOTE" :
                              selectedDisposition == 1 ? "RETURNS_REWORK_TOTE" :
                              "RETURNS_RECYCLE_TOTE";
            supportObject = GameObject.Find(toteName + "_FLOOR");
        }

        if (supportObject == null)
        {
            Debug.LogError("[Returns] The required placement support is missing. Product remains held.", this);
            return box.transform.position;
        }

        Collider supportCollider = supportObject.GetComponentInChildren<Collider>();
        Renderer supportRenderer = supportObject.GetComponentInChildren<Renderer>();
        Bounds supportBounds = supportCollider != null ? supportCollider.bounds :
            supportRenderer != null ? supportRenderer.bounds : new Bounds();

        if (supportBounds.size == Vector3.zero)
        {
            Debug.LogError("[Returns] The placement support has no measurable collider or renderer. Product remains held.", this);
            return box.transform.position;
        }

        float lowestOffset = GetLowestColliderOffsetAtRotation(box, targetRotation);
        float clearance = .008f;
        Vector3 targetXZ = supportBounds.center;
        return new Vector3(targetXZ.x,
            supportBounds.max.y + clearance - lowestOffset,
            targetXZ.z);
    }

    float GetLowestColliderOffsetAtRotation(OCRABox box, Quaternion targetRotation)
    {
        Collider[] colliders = box.GetComponentsInChildren<Collider>(true);
        float lowest = 0f;
        bool found = false;
        foreach (Collider collider in colliders)
        {
            if (collider == null || !collider.enabled || collider.isTrigger) continue;
            if (collider is BoxCollider boxCollider)
            {
                Vector3 half = boxCollider.size * .5f;
                Vector3 centre = boxCollider.center;
                for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    Vector3 localCorner = centre + Vector3.Scale(half, new Vector3(x,y,z));
                    Vector3 worldCorner = boxCollider.transform.TransformPoint(localCorner);
                    Vector3 rootLocalCorner = box.transform.InverseTransformPoint(worldCorner);
                    float offsetY = (targetRotation * rootLocalCorner).y;
                    if (!found || offsetY < lowest) lowest = offsetY;
                    found = true;
                }
            }
            else
            {
                Bounds bounds = collider.bounds;
                for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    Vector3 worldCorner = bounds.center + Vector3.Scale(bounds.extents, new Vector3(x,y,z));
                    Vector3 rootLocalCorner = box.transform.InverseTransformPoint(worldCorner);
                    float offsetY = (targetRotation * rootLocalCorner).y;
                    if (!found || offsetY < lowest) lowest = offsetY;
                    found = true;
                }
            }
        }
        if (!found)
        {
            Bounds fallback = GetBoxBounds(box);
            lowest = (targetRotation * box.transform.InverseTransformPoint(
                fallback.center - Vector3.up * fallback.extents.y)).y;
        }
        return lowest;
    }

    OCRABox FindReachableBox()
    {
        if (workerCamera == null) return null;

        // Only actual OCRABox study cartons are pickable. The generated 5 kg
        // cartons live in the two manual packing-cell infeed totes (x about
        // 2.65 m and 8.65 m); they are NOT the pallet cartons at x < -5.7 m.
        // Do not filter by receiving-area coordinates: that excluded every
        // instrumented carton in the active workstation.
        Vector3 origin = workerCamera.transform.position;
        Vector3 forward = workerCamera.transform.forward;
        OCRABox[] candidates = FindObjectsByType<OCRABox>(FindObjectsSortMode.None);
        OCRABox best = null;
        float bestScore = float.PositiveInfinity;

        foreach (OCRABox item in candidates)
        {
            if (item == null || !item.gameObject.activeInHierarchy ||
                item.held || !item.availableForPicking || item.processed)
                continue;
            if (returnsStage == 5 && item != activeReturnItem) continue;
            if (returnsStage != 0 && returnsStage != 5) continue;

            Bounds bounds = GetBoxBounds(item);
            Vector3 closest = bounds.ClosestPoint(origin);
            Vector3 toItem = closest - origin;
            float distance = toItem.magnitude;
            if (distance < .12f || distance > pickReach) continue;

            float angle = Vector3.Angle(forward, toItem);
            if (angle > pickConeDegrees * .5f) continue;

            // A carton must be visually and physically reachable. Reject a
            // candidate hidden behind a tote wall, table edge or machine part.
            if (distance > .01f)
            {
                RaycastHit[] hits = Physics.RaycastAll(origin, toItem / distance,
                    distance + .02f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                bool obstructed = false;
                foreach (RaycastHit hit in hits)
                {
                    if (hit.collider == null) continue;
                    Transform hitTransform = hit.collider.transform;
                    if (hitTransform == transform || hitTransform.IsChildOf(transform)) continue;
                    bool belongsToItem = hitTransform == item.transform ||
                        hitTransform.IsChildOf(item.transform) ||
                        item.transform.IsChildOf(hitTransform);
                    if (!belongsToItem) { obstructed = true; break; }
                }
                if (obstructed) continue;
            }

            // Prefer the item closest to the centre of view, while allowing
            // a little aiming tolerance so the carton is reliably selectable.
            float score = distance + angle * .0125f;
            if (score < bestScore)
            {
                bestScore = score;
                best = item;
            }
        }
        return best;
    }

    void UpdateHeldBox()
    {
        if (heldBox == null || actionBusy || workerCamera == null) return;

        // The carried carton is driven by the worker's two wrist anchors.
        // Once its collision-safe pose is updated, both hands are re-seated on
        // the opposing carton faces every frame. Previously the hands were left
        // at fixed camera points while the carton moved independently, producing
        // the visible "box teleports / hands do not grip it" failure.
        Transform frame = workerCamera.transform;
        Vector3 wristMidpointLocal = (heldLeftHandCameraLocal + heldRightHandCameraLocal) * .5f;
        Vector3 midpoint = frame.TransformPoint(wristMidpointLocal);
        Vector3 boxPosition = midpoint + frame.TransformVector(heldBoxFromGripOffsetCameraLocal);
        Quaternion boxRotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f) * heldBoxRotationOffset;
        SetHeldPose(boxPosition, boxRotation);
        SetHandsForCarry();
        SetFingerCurl(true);
        UpdateArmGeometry();
    }

    bool TrySettleHeldBoxAtPlacement(Vector3 target, Quaternion rotation)
    {
        if (heldBox == null) return false;

        Collider ownCollider = heldBox.GetComponentInChildren<Collider>();
        if (ownCollider == null)
        {
            heldBox.transform.SetPositionAndRotation(target, rotation);
            return true;
        }

        // Calculate the actual box volume in the requested orientation. The
        // destination check ignores the carried item, triggers and the worker,
        // but not other cartons, tote walls or equipment.
        Bounds bounds = ownCollider.bounds;
        Vector3 offset = bounds.center - heldBox.transform.position;
        Vector3 orientedOffset = rotation * (Quaternion.Inverse(heldBox.transform.rotation) * offset);
        Vector3 center = target + orientedOffset;
        // OverlapBox expects half-extents in the box's own oriented frame,
        // not world-AABB extents combined with a second rotation. The old
        // mixed frame made cartons appear to collide with empty space or pass
        // through tote walls after a yaw change.
        Vector3 extents = bounds.extents;
        Quaternion queryRotation = rotation;
        if (ownCollider is BoxCollider ownBox)
        {
            Vector3 localHalf = ownBox.size * .5f;
            Vector3 scale = ownBox.transform.lossyScale;
            extents = Vector3.Scale(localHalf, scale) * .985f;
            Quaternion childToRoot = Quaternion.Inverse(heldBox.transform.rotation) * ownBox.transform.rotation;
            queryRotation = rotation * childToRoot;
        }
        Collider[] overlaps = Physics.OverlapBox(center, extents, queryRotation,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        foreach (Collider obstacle in overlaps)
        {
            if (obstacle == null ||
                obstacle.transform == heldBox.transform ||
                obstacle.transform.IsChildOf(heldBox.transform) ||
                heldBox.transform.IsChildOf(obstacle.transform) ||
                obstacle.transform.IsChildOf(transform))
                continue;
            // A support surface is allowed to touch the box bottom. Only
            // reject objects occupying the box's interior.
            Bounds obstacleBounds = obstacle.bounds;
            if (obstacleBounds.max.y <= center.y - extents.y + .025f)
                continue;
            return false;
        }

        if (heldBody != null)
        {
            heldBody.position = target;
            heldBody.rotation = rotation;
        }
        else heldBox.transform.SetPositionAndRotation(target, rotation);
        Physics.SyncTransforms();
        return true;
    }

    void SetHeldPose(Vector3 position, Quaternion rotation, bool allowSupportContact = false)
    {
        if (heldBox == null) return;
        if (heldBody == null)
        {
            heldBox.transform.SetPositionAndRotation(position, rotation);
            return;
        }

        // Keep the carried product collision-aware. Sweep its real box volume
        // from the previous pose to the requested pose; this prevents it passing
        // through tote walls, benches and neighbouring cartons while held.
        // A support surface touching the carton at the start of a lift is allowed.
        Collider own = heldBox.GetComponentInChildren<Collider>();
        Vector3 safePosition = position;
        if (own is BoxCollider boxCollider)
        {
            Bounds b = boxCollider.bounds;
            Vector3 localCentre = heldBox.transform.InverseTransformPoint(b.center);
            Vector3 targetCentre = position + rotation * localCentre;
            Vector3 delta = targetCentre - b.center;
            float distance = delta.magnitude;
            Vector3 half = Vector3.Scale(boxCollider.size * .5f, boxCollider.transform.lossyScale) * .96f;
            Quaternion childToRoot = Quaternion.Inverse(heldBox.transform.rotation) * boxCollider.transform.rotation;
            Quaternion castRotation = rotation * childToRoot;
            if (distance > .0005f)
            {
                RaycastHit[] hits = Physics.BoxCastAll(b.center, half, delta / distance,
                    castRotation, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                float allowed = distance;
                foreach (RaycastHit hit in hits)
                {
                    Collider obstacle = hit.collider;
                    if (obstacle == null ||
                        obstacle.transform == heldBox.transform ||
                        obstacle.transform.IsChildOf(heldBox.transform) ||
                        heldBox.transform.IsChildOf(obstacle.transform) ||
                        obstacle.transform.IsChildOf(transform)) continue;
                    // Ignore a support surface only when the requested pose
                    // places the carton bottom on/above that surface. This is
                    // needed for a controlled final lowering onto the scale or
                    // tote floor; side walls and other cartons still block it.
                    if (allowSupportContact &&
                        obstacle.bounds.max.y <= targetCentre.y - half.y + .025f)
                        continue;
                    if (obstacle.bounds.max.y <= b.min.y + .018f && delta.y > 0f) continue;
                    allowed = Mathf.Min(allowed, Mathf.Max(0f, hit.distance - .012f));
                }
                if (allowed < distance) safePosition = Vector3.Lerp(
                    heldBox.transform.position, position, allowed / distance);
            }

            // A wrist can rotate a held product without translating its centre.
            // BoxCast does not detect that rotation-only sweep, so test the final
            // oriented volume as well; reject a turn that would enter the scale,
            // tote wall or neighbouring load.
            Collider[] targetOverlaps = Physics.OverlapBox(targetCentre, half * .96f,
                castRotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foreach (Collider obstacle in targetOverlaps)
            {
                if (obstacle == null || obstacle.isTrigger ||
                    obstacle.transform == heldBox.transform ||
                    obstacle.transform.IsChildOf(heldBox.transform) ||
                    heldBox.transform.IsChildOf(obstacle.transform) ||
                    obstacle.transform.IsChildOf(transform)) continue;
                if (allowSupportContact &&
                    obstacle.bounds.max.y <= targetCentre.y - half.y + .025f) continue;
                if (obstacle.bounds.max.y <= targetCentre.y - half.y + .025f) continue;
                safePosition = heldBox.transform.position;
                rotation = heldBox.transform.rotation;
                break;
            }
        }
        if (!heldBody.isKinematic) heldBody.isKinematic = true;
        heldBody.detectCollisions = true;
        heldBody.position = safePosition;
        heldBody.rotation = rotation;
        heldBox.transform.SetPositionAndRotation(safePosition, rotation);
    }

    void SetFingerCurl(bool gripping, float amount = 1f)
    {
        handsGripping = gripping;
        float curl = gripping ? Mathf.Clamp01(amount) : 0f;
        if (leftDesktopHandRig != null && rightDesktopHandRig != null)
        {
            leftDesktopHandRig.SetGrip(curl);
            rightDesktopHandRig.SetGrip(curl);
            return;
        }

        // Compatibility fallback only when the XR Hands sample rig is absent.
        for (int i = 0; i < 5; i++)
        {
            float proximal = i == 4 ? 26f : 20f;
            float middle = i == 4 ? 36f : 30f;
            float distal = i == 4 ? 22f : 20f;
            float fingerSplay = i == 0 ? -9f : i == 1 ? -3f : i == 2 ? 3f : 9f;
            if (leftDigitRoots[i] != null)
                leftDigitRoots[i].localRotation = i == 4
                    ? Quaternion.Euler(0f, 0f, -38f - proximal * curl)
                    : Quaternion.Euler(proximal * curl, 0f, fingerSplay);
            if (rightDigitRoots[i] != null)
                rightDigitRoots[i].localRotation = i == 4
                    ? Quaternion.Euler(0f, 0f, 38f + proximal * curl)
                    : Quaternion.Euler(proximal * curl, 0f, fingerSplay);
            if (leftDigitMiddleJoints[i] != null)
                leftDigitMiddleJoints[i].localRotation = Quaternion.Euler(middle * curl, 0f, 0f);
            if (rightDigitMiddleJoints[i] != null)
                rightDigitMiddleJoints[i].localRotation = Quaternion.Euler(middle * curl, 0f, 0f);
            if (leftDigitDistalJoints[i] != null)
                leftDigitDistalJoints[i].localRotation = Quaternion.Euler(distal * curl, 0f, 0f);
            if (rightDigitDistalJoints[i] != null)
                rightDigitDistalJoints[i].localRotation = Quaternion.Euler(distal * curl, 0f, 0f);
        }
    }

    void SetHandsForCarry(float curlAmount = 1f)
    {
        if (heldBox == null || leftGlove == null || rightGlove == null) return;
        GetSideGripPose(heldBox, true, out Vector3 leftPos, out Quaternion leftRot);
        GetSideGripPose(heldBox, false, out Vector3 rightPos, out Quaternion rightRot);
        // The carton pose is already smoothed by the worker/camera motion.
        // Keep the wrists rigidly registered to its faces; a second lagging
        // filter made the fingers visibly slide off the carton during carry.
        leftGlove.SetPositionAndRotation(leftPos, leftRot);
        rightGlove.SetPositionAndRotation(rightPos, rightRot);
        SetFingerCurl(curlAmount > .001f, curlAmount);
        UpdateArmGeometry();
    }

    void CreateDesktopArms()
    {
        // Restrained industrial PPE palette: charcoal nitrile gloves and navy work sleeves.
        sleeveMat = MakeMat("OCRA navy workwear", new Color(.10f, .14f, .20f));
        gloveMat = MakeMat("OCRA matte blue-grey nitrile glove", new Color(.12f, .16f, .19f));
        gloveDetailMat = MakeMat("OCRA matte glove grip coating", new Color(.045f, .060f, .070f));
        Transform root = workerCamera.transform;

        leftUpperArm = CreateArm("LEFT_UPPER_ARM", root, new Vector3(-.19f,-.16f,.04f));
        rightUpperArm = CreateArm("RIGHT_UPPER_ARM", root, new Vector3(.19f,-.16f,.04f));
        leftArm = CreateArm("LEFT_FOREARM", root, new Vector3(-.22f,-.22f,.12f));
        rightArm = CreateArm("RIGHT_FOREARM", root, new Vector3(.22f,-.22f,.12f));
        leftElbow = CreateEllipsoid("LEFT_ELBOW", root, new Vector3(-.22f,-.22f,.12f), new Vector3(.042f,.042f,.042f), sleeveMat).transform;
        rightElbow = CreateEllipsoid("RIGHT_ELBOW", root, new Vector3(.22f,-.22f,.12f), new Vector3(.042f,.042f,.042f), sleeveMat).transform;
        leftGlove = CreateGlove("LEFT_GLOVE", root, true);
        rightGlove = CreateGlove("RIGHT_GLOVE", root, false);

        // First-person view shows only the forearms and hands. Upper-arm
        // capsules and elbow spheres started behind the camera and stretched
        // across the view as two exposed poles. The proximal forearm end is
        // intentionally clipped below the Game-view frame instead.
        leftUpperArm.gameObject.SetActive(false);
        rightUpperArm.gameObject.SetActive(false);
        leftArm.gameObject.SetActive(true);
        rightArm.gameObject.SetActive(true);
        leftElbow.gameObject.SetActive(false);
        rightElbow.gameObject.SetActive(false);
        // CreateGlove already assigns the intended hand dimensions in metres.
        // Do not overwrite them with a uniform 0.72 m scale: that creates
        // enormous camera-filling capsules in the first-person view.

        // Keep both relaxed hands inside the visible lower working field.
        // Fingers hang down at rest instead of pointing vertically out of frame.
        // Resting wrists sit within a natural first-person working envelope.
        // The previous 0.56 m reach stretched both visible sleeves across the
        // whole workbench even before the operator touched a carton.
        leftGlove.localPosition = new Vector3(-.14f,-.22f,.40f);
        rightGlove.localPosition = new Vector3(.14f,-.22f,.40f);
        // XR Hands sample rig uses the anatomical wrist frame: local +Z
        // is the palm normal and local +Y follows the fingers. Face both palms
        // forward at rest and let the fingers hang down into the lower view.
        // Euler(90,0,0) tipped the palm downward and aimed fingers out of view.
        Quaternion relaxedHandPose = Quaternion.LookRotation(Vector3.forward, Vector3.down);
        leftGlove.localRotation = relaxedHandPose;
        rightGlove.localRotation = relaxedHandPose;
        leftHandRestLocal = leftGlove.localPosition;
        rightHandRestLocal = rightGlove.localPosition;
        leftHandRestRotation = leftGlove.localRotation;
        rightHandRestRotation = rightGlove.localRotation;
        UpdateArmGeometry();
    }

    Transform CreateArm(string name, Transform parent, Vector3 shoulder)
    {
        // A tapered cloth sleeve, wider at the elbow and narrower at the
        // wrist. A primitive capsule reads as a rigid grey pole in first-person
        // view and its rounded end visibly crowds the hand mesh.
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent, false);
        MeshFilter filter = g.AddComponent<MeshFilter>();
        MeshRenderer renderer = g.AddComponent<MeshRenderer>();
        filter.sharedMesh = CreateForearmSleeveMesh();
        renderer.sharedMaterial = sleeveMat;
        g.transform.localPosition = shoulder;
        g.transform.localScale = new Vector3(.032f, .12f, .032f);
        return g.transform;
    }

    static Mesh CreateForearmSleeveMesh()
    {
        const int sides = 16;
        float[] ringY = { -1f, -.55f, .10f, .72f, 1f };
        // Mesh radius is 0.5 at the elbow and 0.30 at the wrist;
        // PositionArm applies the overall sleeve radius and exact length.
        float[] ringRadius = { .50f, .48f, .41f, .34f, .30f };
        Vector3[] vertices = new Vector3[ringY.Length * sides];
        int[] triangles = new int[(ringY.Length - 1) * sides * 6];
        for (int ring = 0; ring < ringY.Length; ring++)
        {
            for (int side = 0; side < sides; side++)
            {
                float angle = 2f * Mathf.PI * side / sides;
                vertices[ring * sides + side] = new Vector3(
                    Mathf.Cos(angle) * ringRadius[ring],
                    ringY[ring],
                    Mathf.Sin(angle) * ringRadius[ring]);
            }
        }

        int t = 0;
        for (int ring = 0; ring < ringY.Length - 1; ring++)
        {
            for (int side = 0; side < sides; side++)
            {
                int next = (side + 1) % sides;
                int a = ring * sides + side;
                int b = ring * sides + next;
                int c = (ring + 1) * sides + side;
                int d = (ring + 1) * sides + next;
                triangles[t++] = a; triangles[t++] = c; triangles[t++] = b;
                triangles[t++] = b; triangles[t++] = c; triangles[t++] = d;
            }
        }

        Mesh mesh = new Mesh { name = "OCRA_Tapered_Forearm_Sleeve" };
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    Transform CreateGlove(string name, Transform parent, bool isLeft)
    {
        // Prefer Unity XR Hands' supplied skinned anatomical model. It is
        // imported by OCRAImportRiggedXRHands into this Resources path.
        string resourcePath = isLeft
            ? "OCRA/Hands/Prefabs/Left Hand Tracking"
            : "OCRA/Hands/Prefabs/Right Hand Tracking";
        GameObject handPrefab = Resources.Load<GameObject>(resourcePath);
        if (handPrefab != null)
        {
            GameObject riggedHand = Instantiate(handPrefab, parent, false);
            riggedHand.name = name;
            riggedHand.transform.localPosition = Vector3.zero;
            riggedHand.transform.localRotation = Quaternion.identity;
            riggedHand.transform.localScale = Vector3.one;
            OCRAFirstPersonSkinnedHand handRig = riggedHand.GetComponent<OCRAFirstPersonSkinnedHand>();
            if (handRig == null) handRig = riggedHand.AddComponent<OCRAFirstPersonSkinnedHand>();
            if (handRig.Initialize(isLeft))
            {
                Transform wrist = handRig.GetWristTransform();
                if (wrist != null)
                {
                    // The XR Hands sample prefab is NOT rooted at its wrist:
                    // its wrist joint is offset inside the prefab (the sample
                    // places the tracked hand proxy at x=+/-0.2, z=0.5 and
                    // rotates it -60 degrees). Parenting the prefab with
                    // worldPositionStays=true preserves that proxy offset, so
                    // the visible mesh floats near the camera centre while the
                    // desktop palm pivot and forearm remain down at the wrists.
                    //
                    // Rebase the imported rig mathematically: after this, the
                    // model's wrist joint is exactly 66 mm behind the palm
                    // pivot and has the same orientation as the pivot. This
                    // makes GetSideGripPose and UpdateOneArm share one frame.
                    // Joint transforms are nested several bones below the
                    // prefab root. wrist.localPosition is relative to its
                    // immediate parent (not the prefab root), which caused
                    // the previous correction to leave the mesh displaced.
                    // Convert the wrist pose into the prefab-root frame first.
                    Transform prefabRoot = riggedHand.transform;
                    Vector3 wristInPrefab = prefabRoot.InverseTransformPoint(wrist.position);
                    Quaternion wristRotationInPrefab =
                        Quaternion.Inverse(prefabRoot.rotation) * wrist.rotation;

                    GameObject palmPivot = new GameObject(name + "_PALM_PIVOT");
                    palmPivot.transform.SetParent(parent, false);
                    riggedHand.transform.SetParent(palmPivot.transform, false);
                    riggedHand.transform.localScale = Vector3.one;
                    Quaternion palmFrameCorrection = handRig.GetDesktopPalmFrameCorrection();
                    riggedHand.transform.localRotation =
                        palmFrameCorrection * Quaternion.Inverse(wristRotationInPrefab);
                    riggedHand.transform.localPosition =
                        new Vector3(0f, -.066f, 0f) -
                        riggedHand.transform.localRotation * wristInPrefab;
                    if (isLeft) leftDesktopHandRig = handRig;
                    else rightDesktopHandRig = handRig;
                    return palmPivot.transform;
                }
            }
            Debug.LogWarning("[OCRA Hands] Skinned hand prefab was found but its joint map is incomplete; using the procedural fallback for this hand.", riggedHand);
            Destroy(riggedHand);
        }
        else
        {
            Debug.LogWarning("[OCRA Hands] Rigged hand prefab is missing. Run OCRA > Repair > Import Rigged XR Hand Models; procedural fallback is active.");
        }

        // Procedural compatibility fallback. The normal desktop path uses the
        // skinned model above rather than these disconnected primitive digits.
        GameObject hand = new GameObject(name);
        hand.transform.SetParent(parent, false);
        CreateEllipsoid("Glove_Palm", hand.transform, Vector3.zero,
            new Vector3(.050f, .068f, .016f), gloveMat);
        CreateEllipsoid("Thenar_Thumb_Web", hand.transform,
            new Vector3(isLeft ? -.027f : .027f, -.006f, -.001f),
            new Vector3(.014f, .027f, .010f), gloveMat);

        Transform[] roots = isLeft ? leftDigitRoots : rightDigitRoots;
        Transform[] middle = isLeft ? leftDigitMiddleJoints : rightDigitMiddleJoints;
        Transform[] distal = isLeft ? leftDigitDistalJoints : rightDigitDistalJoints;
        float[] xOffsets = { -.027f, -.009f, .009f, .027f };
        float[] lengths = { .078f, .092f, .088f, .076f };
        float[] splay = { -9f, -3f, 3f, 9f };
        for (int i = 0; i < 4; i++)
        {
            Transform root = new GameObject("Finger_" + i + "_ROOT").transform;
            root.SetParent(hand.transform, false);
            root.localPosition = new Vector3(xOffsets[i], .034f, 0f);
            root.localRotation = Quaternion.Euler(0f, 0f, splay[i]);
            roots[i] = root;
            float proximalLength = lengths[i] * .42f;
            float middleLength = lengths[i] * .33f;
            float distalLength = lengths[i] * .25f;
            CreateTaperedFinger(root, "Proximal", Vector3.zero, Vector3.up * proximalLength, .008f, .0072f, gloveMat);
            middle[i] = new GameObject("MIDDLE_JOINT").transform;
            middle[i].SetParent(root, false);
            middle[i].localPosition = Vector3.up * proximalLength;
            CreateTaperedFinger(middle[i], "Middle", Vector3.zero, Vector3.up * middleLength, .0072f, .0062f, gloveMat);
            distal[i] = new GameObject("DISTAL_JOINT").transform;
            distal[i].SetParent(middle[i], false);
            distal[i].localPosition = Vector3.up * middleLength;
            CreateTaperedFinger(distal[i], "Distal", Vector3.zero, Vector3.up * distalLength, .0062f, .0052f, gloveMat);
            CreateEllipsoid("Rounded_Fingertip", distal[i], Vector3.up * distalLength,
                new Vector3(.0052f, .0062f, .0048f), gloveMat);
        }
        roots[4] = new GameObject("Thumb_ROOT").transform;
        roots[4].SetParent(hand.transform, false);
        roots[4].localPosition = new Vector3(isLeft ? -.030f : .030f, -.012f, 0f);
        roots[4].localRotation = Quaternion.Euler(0f, 0f, isLeft ? -38f : 38f);
        Vector3 thumbBase = new Vector3(isLeft ? .020f : -.020f, .040f, 0f);
        Vector3 thumbTip = new Vector3(isLeft ? .015f : -.015f, .032f, 0f);
        CreateEllipsoid("Thumb_CMC_Mound", roots[4], Vector3.zero, new Vector3(.010f, .013f, .008f), gloveMat);
        CreateTaperedFinger(roots[4], "Thumb_Base", Vector3.zero, thumbBase, .009f, .0075f, gloveMat);
        middle[4] = new GameObject("THUMB_JOINT").transform;
        middle[4].SetParent(roots[4], false);
        middle[4].localPosition = thumbBase;
        CreateEllipsoid("Thumb_IP_Knuckle", middle[4], Vector3.zero, new Vector3(.0075f, .008f, .006f), gloveMat);
        CreateTaperedFinger(middle[4], "Thumb_Tip", Vector3.zero, thumbTip, .0075f, .0058f, gloveMat);
        CreateEllipsoid("Thumb_Rounded_Tip", middle[4], thumbTip, new Vector3(.0065f, .008f, .0055f), gloveMat);
        distal[4] = null;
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
        // Coroutines own the hand transforms during reach, grasp and placement.
        // Re-applying the idle pose here used to overwrite their positions every
        // frame, so the fingers never actually arrived at the carton.
        if (actionBusy)
        {
            UpdateArmGeometry();
            return;
        }

        if (heldBox != null)
        {
            SetFingerCurl(true);
            UpdateArmGeometry();
            return;
        }

        SetFingerCurl(false);
        if (leftGlove != null) leftGlove.localRotation = leftHandRestRotation;
        if (rightGlove != null) rightGlove.localRotation = rightHandRestRotation;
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
        if (glove == null) return;
        // Desktop glove wrist is at the palm heel (local -Y).
        Vector3 wristWorld = glove.TransformPoint(new Vector3(0f, -.066f, 0f));
        UpdateArmToTrackedWrist(left, upper, elbow, forearm, wristWorld);
    }

    void UpdateXRArmGeometry()
    {
        if (workerCamera == null) return;
        // The XR hand visual root cancels the 0.09 controller-proxy scale.
        // Its forearm sleeve runs from local Z -0.063 to -0.247 m, so the
        // upper-arm/forearm chain terminates at the sleeve's proximal end.
        if (leftTrackedHand != null)
            UpdateArmToTrackedWrist(true, leftUpperArm, leftElbow, leftArm,
                leftXRHandArticulation != null
                    ? leftXRHandArticulation.GetForearmAttachPosition()
                    : leftTrackedHand.position);
        if (rightTrackedHand != null)
            UpdateArmToTrackedWrist(false, rightUpperArm, rightElbow, rightArm,
                rightXRHandArticulation != null
                    ? rightXRHandArticulation.GetForearmAttachPosition()
                    : rightTrackedHand.position);
    }

    void UpdateArmToTrackedWrist(bool left, Transform upper, Transform elbow,
        Transform forearm, Vector3 wristWorld)
    {
        if (forearm == null || workerCamera == null) return;

        // A first-person camera does not need a visible shoulder-to-elbow
        // model. The previous two-capsule chain rendered the entire shoulder
        // span as long straight poles from the lower corners of the screen.
        // Render only a forearm sleeve; its proximal end is clipped below the
        // view, like the operator's real forearm entering the field of view.
        if (upper != null) upper.gameObject.SetActive(false);
        if (elbow != null) elbow.gameObject.SetActive(false);
        forearm.gameObject.SetActive(true);

        Transform view = workerCamera.transform;
        Vector3 proximalReference = view.TransformPoint(
            new Vector3(left ? -.24f : .24f, -.43f, .35f));
        Vector3 wristToReference = proximalReference - wristWorld;
        float reach = wristToReference.magnitude;
        if (reach < .001f)
        {
            forearm.gameObject.SetActive(false);
            return;
        }

        // Keep a believable wrist-to-elbow sleeve length. When the operator
        // reaches farther than a natural forearm length, the upper arm remains
        // outside the first-person view instead of becoming another visible rod.
        const float maximumVisibleForearmLength = .32f;
        Vector3 proximalWorld = reach > maximumVisibleForearmLength
            ? wristWorld + wristToReference / reach * maximumVisibleForearmLength
            : proximalReference;

        Vector3 start = view.InverseTransformPoint(proximalWorld);
        Vector3 wrist = view.InverseTransformPoint(wristWorld);
        // Human forearms are broad and softly tapered, not narrow metal rods.
        // Keep a PPE sleeve diameter close to the wrist/forearm proportions.
        PositionArm(forearm, start, wrist, .038f);
    }

    static void PositionArm(Transform arm, Vector3 start, Vector3 end, float radius)
    {
        Vector3 delta = end - start;
        arm.localPosition = (start + end) * .5f;
        arm.localRotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);
        // Primitive cylinders are exactly 2 units tall. Half the endpoint
        // distance makes the sleeve terminate precisely at shoulder/elbow/
        // wrist instead of protruding through the palm or elbow joint.
        // Unity's capsule is two units high; half-distance makes its
        // rounded sleeve terminate at the shoulder/elbow/wrist anchors.
        // Unity primitive capsules are 2 units tall. A Y scale of half the
        // endpoint distance makes each sleeve meet its shoulder, elbow and
        // palm anchors exactly; the previous 0.43 factor left visible gaps.
        arm.localScale = new Vector3(radius, Mathf.Max(.01f, delta.magnitude * .5f), radius);
    }

    void OnGUI() { }

    void SetXRProxyVisibility(bool visible)
    {
        if (leftTrackedHand != null) leftTrackedHand.gameObject.SetActive(visible);
        if (rightTrackedHand != null) rightTrackedHand.gameObject.SetActive(visible);
    }

    void SetDesktopArmsVisible(bool visible)
    {
        // Reuse the same sleeve/elbow meshes in both modes, but show exactly
        // one pair of hands. Desktop mode uses camera-anchored gloves; XR mode
        // uses the scaled-normalized tracked Quest hands and joins the same
        // forearm chain to their real wrist positions.
        if (leftUpperArm != null) leftUpperArm.gameObject.SetActive(false);
        if (rightUpperArm != null) rightUpperArm.gameObject.SetActive(false);
        if (leftArm != null) leftArm.gameObject.SetActive(true);
        if (rightArm != null) rightArm.gameObject.SetActive(true);
        if (leftElbow != null) leftElbow.gameObject.SetActive(false);
        if (rightElbow != null) rightElbow.gameObject.SetActive(false);
        if (leftGlove != null) leftGlove.gameObject.SetActive(visible);
        if (rightGlove != null) rightGlove.gameObject.SetActive(visible);
        if (visible) UpdateArmGeometry();
        else UpdateXRArmGeometry();
    }

    static Material MakeMat(string name, Color c)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit"); if (s == null) s = Shader.Find("Standard");
        var m = new Material(s); m.name=name; m.color=c;
        // Workwear and nitrile PPE are matte, not metallic or glossy plastic.
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", .16f);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", .16f);
        return m;
    }
    static void RemoveCollider(GameObject g) { var c=g.GetComponent<Collider>(); if(c!=null) Destroy(c); }
}
