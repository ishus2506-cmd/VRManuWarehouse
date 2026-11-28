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
    public OCRAProductionLineController productionLine;

    [Header("Desktop walking")]
    public float walkSpeed = 1.55f;
    public float slowWalkSpeed = 0.85f;
    public float mouseSensitivity = 0.12f;
    public float gravity = -18f;
    public float standingCameraHeight = 1.65f;
    public float crouchedCameraHeight = 1.18f;
    public float bodyRadius = 0.24f;
    public float walkAcceleration = 7.0f;
    public float walkDeceleration = 10.0f;

    [Header("Manual handling")]
    public float pickReach = 1.15f;
    public float pickConeDegrees = 65f;
    public Vector3 carryOffset = new Vector3(0f,-0.42f,0.58f);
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
    Vector3 cameraRestLocalPosition;
    float walkCyclePhase;
    float walkBob;
    Vector3 horizontalVelocity;
    bool crouchHeld;
    bool xrWasActive;
    bool actionBusy;
    bool cartonPathBlocked;
    Transform leftArm, rightArm, leftUpperArm, rightUpperArm, leftElbow, rightElbow, leftGlove, rightGlove;
    bool cartonOrientedForPacking;
    bool visualQualityInspectionRecorded;
    bool caseClosedAndTaped;
    string taskPrompt = "Walk to the source tote and press E to lift the carton";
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
        if (productionLine == null)
            productionLine = FindFirstObjectByType<OCRAProductionLineController>();
        if (leftTrackedHand == null || rightTrackedHand == null)
        {
            var q = GetComponent<QuestTrackingRig>();
            if (q != null) { leftTrackedHand = q.leftHand; rightTrackedHand = q.rightHand; }
        }

        // Preserve the existing trigger capsule and kinematic Rigidbody because safety-zone
        // trigger events depend on the Player collider. Movement uses capsule casts instead.
        playerTrigger = GetComponent<CapsuleCollider>();
        rigBody = GetComponent<Rigidbody>();

        cameraHeight = standingCameraHeight;
        var lp = workerCamera.transform.localPosition;
        lp.y = standingCameraHeight;
        workerCamera.transform.localPosition = lp;
        cameraRestLocalPosition = workerCamera.transform.localPosition;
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
        UpdateWalkingFeel();
        HandleTaskInput();
        UpdateHeldBox();
        UpdateArms();
    }

    void UpdateWalkingFeel()
    {
        // Small head and hand motion makes keyboard locomotion feel like walking
        // without changing the physical tracking path when a Quest HMD is active.
        float speedFraction = Mathf.Clamp01(horizontalVelocity.magnitude / Mathf.Max(.1f, walkSpeed));
        bool walking = speedFraction > .025f && heldBox == null;
        if (walking)
            walkCyclePhase += Time.deltaTime * Mathf.Lerp(7.5f, 11.0f, speedFraction);

        float targetBob = walking ? Mathf.Sin(walkCyclePhase * 2f) * .018f * speedFraction : 0f;
        walkBob = Mathf.Lerp(walkBob, targetBob, Time.deltaTime * 10f);

        Vector3 cameraPosition = workerCamera.transform.localPosition;
        cameraPosition.x = Mathf.Lerp(cameraPosition.x,
            cameraRestLocalPosition.x + (walking ? Mathf.Sin(walkCyclePhase) * .006f * speedFraction : 0f),
            Time.deltaTime * 10f);
        cameraPosition.y = cameraHeight + walkBob;
        float targetZ = cameraRestLocalPosition.z +
            (walking ? Mathf.Cos(walkCyclePhase * 2f) * .006f * speedFraction : 0f);
        cameraPosition.z = Mathf.Lerp(cameraPosition.z, targetZ, Time.deltaTime * 10f);
        workerCamera.transform.localPosition = cameraPosition;

        if (heldBox == null && leftGlove != null && rightGlove != null)
        {
            float swing = walking ? Mathf.Sin(walkCyclePhase) * .028f * speedFraction : 0f;
            Vector3 leftTarget = leftHandRestLocal + Vector3.forward * swing;
            Vector3 rightTarget = rightHandRestLocal - Vector3.forward * swing;
            leftGlove.localPosition = Vector3.Lerp(leftGlove.localPosition, leftTarget, Time.deltaTime * 12f);
            rightGlove.localPosition = Vector3.Lerp(rightGlove.localPosition, rightTarget, Time.deltaTime * 12f);
            UpdateArmGeometry();
        }
    }

    void HandleMouseLook()
    {
        var mouse = Mouse.current;
        if (mouse == null) return;
        if (mouse.leftButton.wasPressedThisFrame)
        {
            Vector2 mousePosition = mouse.position.ReadValue();
            Vector2 guiPosition = new Vector2(mousePosition.x, Screen.height - mousePosition.y);
            // Do not lock the pointer when the operator is clicking the production-line panel.
            if (!new Rect(12f, 12f, 300f, 300f).Contains(guiPosition))
                Cursor.lockState = CursorLockMode.Locked;
        }
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            Cursor.lockState = CursorLockMode.None;
        if (Cursor.lockState != CursorLockMode.Locked) return;
        Vector2 d = mouse.delta.ReadValue() * mouseSensitivity;
        transform.Rotate(0f, d.x, 0f, Space.World);
        pitch = Mathf.Clamp(pitch - d.y, -78f, 78f);
        workerCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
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
        Vector3 targetVelocity = (transform.forward * input.y + transform.right * input.x) * speed;
        float rate = input.sqrMagnitude > 0.001f ? walkAcceleration : walkDeceleration;
        horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, targetVelocity, rate * Time.deltaTime);
        Vector3 displacement = horizontalVelocity * Time.deltaTime;
        if (displacement.sqrMagnitude > 0.000001f)
        {
            Vector3 bottom=transform.position+Vector3.up*.24f;
            Vector3 top=transform.position+Vector3.up*(crouchHeld ? 1.04f : 1.48f);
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
        var k = Keyboard.current;
        if (k == null) return;

        if(k.tabKey.wasPressedThisFrame) Cursor.lockState=CursorLockMode.None;

        if (actionBusy) return;
        if (heldBox != null && k.rKey.wasPressedThisFrame)
        {
            if (!cartonOrientedForPacking) StartCoroutine(OrientCartonForPacking());
            return;
        }
        if(heldBox!=null && k.qKey.wasPressedThisFrame)
        {
            if(cartonOrientedForPacking && !visualQualityInspectionRecorded)
            {
                visualQualityInspectionRecorded=true;
                heldBox.manualInspectionRecorded=true;
                workCycleRecorder?.RegisterPhase("MANUAL_VISUAL_QUALITY_INSPECTION");
                taskPrompt="Manual visual / go-no-go check recorded — press F to close and tape";
                Debug.Log("[OCRA Task] Manual package/component condition check recorded. Barcode identification remains an automated line function.",this);
            }
            return;
        }
        if(heldBox!=null && k.fKey.wasPressedThisFrame)
        {
            if(!visualQualityInspectionRecorded)
                taskPrompt="Press Q to perform the manual visual / go-no-go check first";
            else if(!caseClosedAndTaped)
            {
                caseClosedAndTaped=true;
                heldBox.manualCaseClosed=true;
                heldBox.CloseCartonFlaps();
                workCycleRecorder?.RegisterPhase("MANUAL_CASE_CLOSURE_AND_TAPE");
                taskPrompt="Carton flaps closing and taped — wait, then press E to place";
                Debug.Log("[OCRA Task] Manual case closure/taping recorded. Barcode identification remains an automated line function.",this);
            }
            return;
        }
        if (!k.eKey.wasPressedThisFrame) return;

        if (heldBox == null)
            StartCoroutine(PickSequence());
        else if (!cartonOrientedForPacking)
        {
            taskPrompt = "Press R to orient the carton for packing";
            Debug.Log("[OCRA Task] Complete carton orientation before closing and placing.", this);
        }
        else if(!visualQualityInspectionRecorded)
        {
            taskPrompt="Press Q to perform the manual visual / go-no-go check";
        }
        else if(!caseClosedAndTaped)
        {
            taskPrompt="Press F to close the carton flaps and apply tape";
            Debug.Log("[OCRA Task] Complete manual case closure/taping before placement.",this);
        }
        else if (!heldBox.FlapsClosed)
        {
            taskPrompt = "Finish closing the carton flaps before placing";
        }
        else
            StartCoroutine(PlaceSequence());
    }

    IEnumerator PickSequence()
    {
        OCRABox candidate = FindReachableBox();
        if (candidate == null)
        {
            Debug.Log("OCRA: no 5 kg carton within reach. Walk closer and face the carton.", this);
            yield break;
        }
        actionBusy = true;
        cartonOrientedForPacking = false;
        visualQualityInspectionRecorded=false;
        caseClosedAndTaped=false;
        taskPrompt = "Lift the carton to waist height; press R to orient for packing";
        workCycleRecorder?.RegisterPickStart(candidate);
        // Hands approach the two side faces; the source tote has a clear front access
        // opening so the operator can reach the carton without reaching through its wall.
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
        heldBox.held=true;
        heldBox.manualOrientationRecorded=false;
        heldBox.manualInspectionRecorded=false;
        heldBox.manualCaseClosed=false;
        actionRecorder?.BeginPick(heldBox);

        Vector3 startPos = heldBox.transform.position;
        Quaternion startRot = heldBox.transform.rotation;
        Quaternion carryRot = Quaternion.Euler(0f, heldBox.transform.eulerAngles.y, 0f);
        Vector3 carryPos = workerCamera.transform.TransformPoint(carryOffset);

        // Lift above the tote rim first, then translate at a height that clears the
        // 900 mm bench and the tote walls. Only then lower to the close-to-body carry pose.
        Vector3 liftClear = new Vector3(startPos.x, Mathf.Max(1.45f, startPos.y + .65f), startPos.z);
        Vector3 transferClear = new Vector3(carryPos.x, liftClear.y, carryPos.z);
        yield return MoveHeldCarton(startPos, liftClear, startRot, startRot, .42f);
        if (cartonPathBlocked) { AbortPick("The carton is obstructed inside the source tote"); yield break; }
        heldBox.ShowOpenCartonFlaps();
        yield return MoveHeldCarton(liftClear, transferClear, startRot, carryRot, liftDuration);
        if (cartonPathBlocked) { AbortPick("The carry path is obstructed"); yield break; }
        yield return MoveHeldCarton(transferClear, carryPos, carryRot, carryRot, .28f);
        if (cartonPathBlocked) { AbortPick("The carry position is obstructed"); yield break; }

        workCycleRecorder?.RegisterPhase("LIFT_AND_TRANSFER_START");
        actionBusy = false;
    }

    IEnumerator OrientCartonForPacking()
    {
        if (heldBox == null) yield break;
        actionBusy = true;
        Quaternion from = heldBox.transform.rotation;
        Quaternion to = from * Quaternion.Euler(0f, 90f, 0f);
        Vector3 pos = heldBox.transform.position;
        float t=0f;
        while(t<1f)
        {
            t+=Time.deltaTime/.55f;
            float e=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(t));
            Quaternion candidate=Quaternion.Slerp(from,to,e);
            if(!IsCartonPoseClear(pos,candidate))
            {
                taskPrompt="Carton rotation is obstructed — clear nearby fixtures before turning";
                actionBusy=false;
                yield break;
            }
            heldBox.transform.SetPositionAndRotation(pos,candidate);
            SetHandsForCarry();
            yield return null;
        }
        if(!IsCartonPoseClear(pos,to))
        {
            taskPrompt="Carton rotation is obstructed — clear nearby fixtures before turning";
            actionBusy=false;
            yield break;
        }
        heldBox.transform.SetPositionAndRotation(pos,to);
        SetHandsForCarry();
        cartonOrientedForPacking = true;
        heldBox.manualOrientationRecorded=true;
        workCycleRecorder?.RegisterPhase("CARTON_ORIENTED_FOR_MANUAL_PACKING");
        taskPrompt="Oriented for packing — press Q for manual visual / go-no-go check";
        actionBusy = false;
    }

    IEnumerator PlaceSequence()
    {
        if (!TryGetDestinationPose(heldBox, out Vector3 target, out Quaternion endRot))
        {
            taskPrompt = "Destination tote is missing — no release performed";
            yield break;
        }
        if (!IsPlacementClear(heldBox, target, endRot))
        {
            taskPrompt = "Destination is obstructed — move the obstruction before placing";
            yield break;
        }

        actionBusy = true;
        Vector3 start = heldBox.transform.position;
        Vector3 hover = target + Vector3.up * .40f;
        Quaternion startRot = heldBox.transform.rotation;

        // First raise the carton vertically at the source, then traverse above the
        // 900 mm bench with the carton bottom clear of its top surface. Finally lower
        // vertically into the destination tote; do not sweep the carton through the bench.
        Vector3 clearance = new Vector3(start.x, Mathf.Max(1.25f, hover.y), start.z);
        yield return MoveHeldCarton(start, clearance, startRot, startRot, .42f);
        if(cartonPathBlocked) { actionBusy=false; taskPrompt="Clear the lift path before placing"; yield break; }
        yield return MoveHeldCarton(clearance, hover, startRot, endRot, liftDuration);
        if(cartonPathBlocked) { actionBusy=false; taskPrompt="Clear the transfer path before placing"; yield break; }
        yield return MoveHeldCarton(hover, target, endRot, endRot, .42f);
        if(cartonPathBlocked) { actionBusy=false; taskPrompt="Clear the tote opening before lowering the carton"; yield break; }

        var placed = heldBox;
        placed.transform.SetPositionAndRotation(target, endRot);
        workCycleRecorder?.RegisterPhase("PLACE_AND_RELEASE");
        placed.held = false;
        if (heldBody != null)
        {
            heldBody.linearVelocity=Vector3.zero;
            heldBody.angularVelocity=Vector3.zero;
            heldBody.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            heldBody.isKinematic=false;
            heldBody.WakeUp();
        }
        actionRecorder?.EndPlace(placed);
        workCycleRecorder?.RegisterPlaceComplete(placed);
        heldBox = null;
        heldBody = null;
        cartonOrientedForPacking=false;
        visualQualityInspectionRecorded=false;
        caseClosedAndTaped=false;
        taskPrompt="Cycle complete — return to the source tote for the next carton";
        yield return ReturnHandsToRest(.24f);
        actionBusy = false;
    }

    IEnumerator MoveHeldCarton(Vector3 from, Vector3 to, Quaternion fromRot, Quaternion toRot, float duration)
    {
        cartonPathBlocked=false;
        float t=0f;
        Vector3 previous=heldBox.transform.position;
        while(t<1f)
        {
            t+=Time.deltaTime/Mathf.Max(.05f,duration);
            float e=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(t));
            Vector3 next=Vector3.Lerp(from,to,e);
            Quaternion nextRotation=Quaternion.Slerp(fromRot,toRot,e);
            if(!CanSweepHeldCarton(previous,next,nextRotation))
            {
                cartonPathBlocked=true;
                yield break;
            }
            heldBox.transform.SetPositionAndRotation(next,nextRotation);
            previous=next;
            SetHandsForCarry();
            yield return null;
        }
        if(CanSweepHeldCarton(previous,to,toRot))
        {
            heldBox.transform.SetPositionAndRotation(to,toRot);
            SetHandsForCarry();
        }
        else cartonPathBlocked=true;
    }

    bool IsCartonPoseClear(Vector3 position,Quaternion rotation)
    {
        if(heldBox==null) return false;
        Vector3 halfExtents=GetBoxLocalHalfExtents(heldBox,.04f);
        Physics.SyncTransforms();
        Collider[] overlaps=Physics.OverlapBox(position,halfExtents,rotation,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        foreach(Collider hit in overlaps)
        {
            if(hit==null || hit.isTrigger) continue;
            if(hit.transform==heldBox.transform || hit.transform.IsChildOf(heldBox.transform)) continue;
            if(hit.transform==transform || hit.transform.IsChildOf(transform)) continue;
            return false;
        }
        return true;
    }

    bool CanSweepHeldCarton(Vector3 from,Vector3 to,Quaternion rotation)
    {
        if(heldBox==null) return false;
        Vector3 delta=to-from;
        float distance=delta.magnitude;
        if(distance<.001f) return true;
        Vector3 halfExtents=GetBoxLocalHalfExtents(heldBox,.06f);
        Physics.SyncTransforms();
        RaycastHit[] hits=Physics.BoxCastAll(from,halfExtents,delta/distance,rotation,distance,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        foreach(RaycastHit hit in hits)
        {
            if(hit.collider==null || hit.collider.isTrigger) continue;
            Transform hitTransform=hit.collider.transform;
            if(hitTransform==heldBox.transform || hitTransform.IsChildOf(heldBox.transform)) continue;
            if(hitTransform==transform || hitTransform.IsChildOf(transform)) continue;
            // Contact with the intended source/destination tote is allowed. Other
            // tables, benches, pillars, rack legs and machines block the carton.
            if(hit.collider.name.StartsWith("Infeed tote") ||
               hit.collider.name.StartsWith("Outfeed tote")) continue;
            return false;
        }
        return true;
    }

    void AbortPick(string reason)
    {
        if(heldBox!=null)
        {
            workCycleRecorder?.CancelCurrentCycle(reason);
            heldBox.held=false;
            if(heldBody!=null)
            {
                heldBody.linearVelocity=Vector3.zero;
                heldBody.angularVelocity=Vector3.zero;
                heldBody.isKinematic=false;
                heldBody.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            }
        }
        heldBox=null;
        heldBody=null;
        taskPrompt=reason+" — grip cancelled";
        actionBusy=false;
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
        // The main carton collider defines the handling envelope. Child labels and
        // decorative flaps must not replace it with a tiny first-child collider.
        Collider bodyCollider=box.GetComponent<Collider>();
        if(bodyCollider!=null) return bodyCollider.bounds;
        Renderer bodyRenderer=box.GetComponent<Renderer>();
        if(bodyRenderer!=null) return bodyRenderer.bounds;
        return new Bounds(box.transform.position,new Vector3(.36f,.28f,.30f));
    }

    Vector3 GetBoxLocalHalfExtents(OCRABox box,float inset=.0f)
    {
        BoxCollider boxCollider=box.GetComponent<BoxCollider>();
        if(boxCollider==null) return GetBoxBounds(box).extents*(1f-inset);
        Vector3 scaled=Vector3.Scale(boxCollider.size,box.transform.lossyScale);
        return new Vector3(Mathf.Abs(scaled.x),Mathf.Abs(scaled.y),Mathf.Abs(scaled.z))*.5f*(1f-inset);
    }

    bool TryGetDestinationPose(OCRABox box, out Vector3 position, out Quaternion rotation)
    {
        position = Vector3.zero;
        rotation = Quaternion.identity;
        if (box == null || box.transform.parent == null) return false;
        Transform cell = box.transform.parent;
        if (!cell.name.StartsWith("PACK_CELL_")) return false;
        // Stack each subsequent carton on the previous outfeed carton. The source
        // cartons are on the negative-X side; only already placed positive-X cartons
        // contribute to the stack height.
        int stackCount=0;
        foreach(OCRABox other in cell.GetComponentsInChildren<OCRABox>(true))
        {
            if(other==null || other==box) continue;
            if(other.transform.localPosition.x>1.2f) stackCount++;
        }
        position = cell.TransformPoint(new Vector3(1.55f,.985f+stackCount*.29f,0f));
        rotation = Quaternion.Euler(0f, cell.eulerAngles.y, 0f);
        return true;
    }

    bool IsPlacementClear(OCRABox box, Vector3 position, Quaternion rotation)
    {
        Vector3 halfExtents=GetBoxLocalHalfExtents(box,.06f);
        Collider[] overlaps = Physics.OverlapBox(position,halfExtents,rotation,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        foreach (Collider hit in overlaps)
        {
            if (hit == null) continue;
            if (hit.transform == box.transform || hit.transform.IsChildOf(box.transform)) continue;
            if (hit.transform == transform || hit.transform.IsChildOf(transform)) continue;
            if (hit.name.StartsWith("Outfeed tote")) continue; // intended container contact
            return false;
        }
        return true;
    }

    OCRABox FindReachableBox()
    {
        OCRABox[] boxes = FindObjectsByType<OCRABox>(FindObjectsSortMode.None);
        OCRABox best = null; float bestScore = float.MaxValue;
        Vector3 origin = workerCamera.transform.position;
        foreach (var b in boxes)
        {
            if (b == null || b.held || b.transform.parent == null) continue;
            if (!b.transform.parent.name.StartsWith("PACK_CELL_")) continue;
            // Only cartons waiting in the source tote are pick candidates.
            if (b.transform.localPosition.x >= 0f) continue;
            Bounds bounds = GetBoxBounds(b);
            Vector3 closest = bounds.ClosestPoint(origin + workerCamera.transform.forward * .25f);
            Vector3 delta = closest - origin;
            float dist = delta.magnitude;
            if (dist > pickReach) continue;
            float angle = Vector3.Angle(workerCamera.transform.forward, bounds.center - origin);
            if (angle > pickConeDegrees) continue;
            Vector3 toBox = bounds.center - origin;
            if (Physics.Raycast(origin, toBox.normalized, out RaycastHit obstruction,
                toBox.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (obstruction.collider.transform != b.transform &&
                    !obstruction.collider.transform.IsChildOf(b.transform)) continue;
            }
            float score = dist + angle * .012f;
            if (score < bestScore) { bestScore = score; best = b; }
        }
        return best;
    }

    void UpdateHeldBox()
    {
        if(heldBox==null || actionBusy) return;
        Vector3 target=workerCamera.transform.TransformPoint(carryOffset);
        Quaternion targetRotation=Quaternion.Euler(0f,heldBox.transform.eulerAngles.y,0f);
        Vector3 current=heldBox.transform.position;
        if(!CanSweepHeldCarton(current,target,targetRotation))
        {
            taskPrompt="Carton movement is obstructed — clear the path before walking";
            horizontalVelocity=Vector3.zero;
            return;
        }
        heldBox.transform.SetPositionAndRotation(target,targetRotation);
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
        PositionArm(upper, shoulder, elbowPoint, .061f);
        PositionArm(forearm, elbowPoint, wrist, .054f);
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
        if (!enabled || (XRSettings.isDeviceActive)) return;
        GUI.Box(new Rect(12, Screen.height - 166, 390, 154), "OCRA — MANUAL PACKING / ORDER CONSOLIDATION");
        GUI.Label(new Rect(24, Screen.height - 136, 366, 20), "WASD: walk   Mouse: look   C: crouch   Shift: slow");
        GUI.Label(new Rect(24,Screen.height-114,366,20),"E: lift/place   R: orient   Q: visual check   F: fold + tape");
        GUI.Label(new Rect(24,Screen.height-92,366,20),"F5 start  F6 stop  F7 PASS  F8 REJECT");
        GUI.Label(new Rect(24,Screen.height-70,366,20),"F9 E-stop  F10 reset   TAB unlock mouse");
        GUI.Label(new Rect(24, Screen.height - 44, 366, 36), taskPrompt);
        if (heldBox != null)
            GUI.Label(new Rect(24, Screen.height - 22, 366, 18),
                "Load: " + (workCycleRecorder != null ? workCycleRecorder.nominalBoxMassKg.ToString("F1") : "5.0") + " kg");
    }

    static Material MakeMat(string name, Color c)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit"); if (s == null) s = Shader.Find("Standard");
        var m = new Material(s); m.name=name; m.color=c; return m;
    }
    static void RemoveCollider(GameObject g) { var c=g.GetComponent<Collider>(); if(c!=null) Destroy(c); }
}
