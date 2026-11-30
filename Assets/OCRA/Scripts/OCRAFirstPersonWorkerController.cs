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
        transform.Rotate(0f, d.x, 0f, Space.World);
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
        var k = Keyboard.current;
        if (k == null || actionBusy) return;

        if (heldBox != null && k.rKey.wasPressedThisFrame)
        {
            if (!cartonOrientedForScan) StartCoroutine(OrientCartonForScan());
            return;
        }
        if (heldBox != null && k.fKey.wasPressedThisFrame)
        {
            if (!barcodeScanConfirmed)
            {
                barcodeScanConfirmed = true;
                workCycleRecorder?.RegisterPhase("RING_SCAN_CONFIRM");
                taskPrompt = "Ring scan accepted — place the SKU in the illuminated order tote";
                Debug.Log("[OCRA Task] Simulated wearable ring-scan confirmation. No physical scanner SDK is connected.", this);
            }
            return;
        }
        if (!k.eKey.wasPressedThisFrame) return;

        if (heldBox == null)
            StartCoroutine(PickSequence());
        else if (!barcodeScanConfirmed)
        {
            taskPrompt = "Use F to confirm the wearable ring scan before placing";
            Debug.Log("[OCRA Task] Confirm the SKU using the simulated ring scan before placement.", this);
        }
        else
            StartCoroutine(PlaceSequence());
    }

    IEnumerator PickSequence()
    {
        OCRABox candidate = FindReachableBox();
        if (candidate == null)
        {
            Debug.Log("OCRA: no light SKU is within reach. Walk closer and face the source tote.", this);
            yield break;
        }
        actionBusy = true;
        cartonOrientedForScan = false;
        barcodeScanConfirmed = false;
        taskPrompt = "Bilateral grip established — transfer the light SKU to the order tote";
        workCycleRecorder?.RegisterPickStart(candidate);
        // Hands approach the two side faces; fingertips stop at the carton surface.
        yield return MoveHandsToWorldBox(candidate, reachDuration);
        workCycleRecorder?.RegisterPhase("BILATERAL_GRIP_ESTABLISHED");
        heldBox = candidate;
        heldBody = heldBox.GetComponent<Rigidbody>();
        if (heldBody != null) { heldBody.linearVelocity = Vector3.zero; heldBody.angularVelocity = Vector3.zero; heldBody.isKinematic = true; }
        heldBox.held = true;
        actionRecorder?.BeginPick(heldBox);
        Vector3 startPos = heldBox.transform.position;
        Quaternion startRot = heldBox.transform.rotation;
        Vector3 endPos = workerCamera.transform.TransformPoint(carryOffset);
        Quaternion endRot = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        carriedYawOffset = Quaternion.identity;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(.05f, liftDuration);
            float eased = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            heldBox.transform.SetPositionAndRotation(Vector3.Lerp(startPos, endPos, eased), Quaternion.Slerp(startRot, endRot, eased));
            SetHandsForCarry();
            yield return null;
        }
        heldBox.transform.SetPositionAndRotation(endPos, endRot);
        workCycleRecorder?.RegisterPhase("PICK_TRANSFER_START");
        actionBusy = false;
    }

    IEnumerator OrientCartonForScan()
    {
        if (heldBox == null) yield break;
        actionBusy = true;
        Quaternion from = heldBox.transform.rotation;
        Quaternion to = from * Quaternion.Euler(0f, 18f, 0f);
        Vector3 pos = heldBox.transform.position;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / .55f;
            float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            heldBox.transform.SetPositionAndRotation(pos, Quaternion.Slerp(from, to, e));
            SetHandsForCarry();
            yield return null;
        }
        heldBox.transform.rotation = to;
        carriedYawOffset = Quaternion.Inverse(Quaternion.Euler(0f, transform.eulerAngles.y, 0f)) * to;
        SetHandsForCarry();
        cartonOrientedForScan = true;
        workCycleRecorder?.RegisterPhase("CARTON_ORIENTED_FOR_SCAN");
        taskPrompt = "Optional item presentation complete — F ring-scan is still available";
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
        // Explicit tote-to-tote placement. Never raycast to the first arbitrary
        // collider below the carried object (the old method could hit benches,
        // legs, floors or unrelated machinery).
        Transform cell = box != null ? box.transform.parent : null;
        Transform destination = null;
        if (cell != null)
        {
            foreach (Transform child in cell)
                if (child != null && child.name == "Outfeed tote") { destination = child; break; }
        }
        if (destination == null)
        {
            Debug.LogError("[OCRA Task] Destination order tote was not found in the same packing cell. Placement cancelled.", this);
            return box != null ? box.transform.position : transform.position;
        }

        Bounds bounds = GetBoxBounds(box);
        Vector3 slot = destination.TransformPoint(box.outputToteLocalOffset);
        float toteFloorY = destination.position.y - destination.lossyScale.y * .5f + .04f;
        return new Vector3(slot.x,
            toteFloorY + bounds.extents.y + .008f,
            slot.z);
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

    Transform CreateGlove(string name, Transform parent, bool isLeft)
    {
        GameObject hand = new GameObject(name);
        hand.transform.SetParent(parent, false);

        // Palm lies in the local X-Z plane; fingers extend along +Z and wrap
        // down toward the held object along local -Y.
        CreateEllipsoid("Glove_Palm", hand.transform,
            new Vector3(0f, 0f, .004f), new Vector3(.070f, .022f, .080f), gloveMat);

        float[] xOffsets = { -.030f, -.010f, .010f, .030f };
        float[] proximalLengths = { .034f, .038f, .037f, .032f };
        float[] middleLengths = { .026f, .029f, .028f, .024f };
        float[] distalLengths = { .019f, .021f, .020f, .018f };
        for (int i = 0; i < 4; i++)
        {
            string prefix = "Finger_" + i;
            Transform proximal = CreateFingerPivot(hand.transform, prefix + "_proximal",
                new Vector3(xOffsets[i], -.002f, .038f));
            CreateFingerSegment(proximal, prefix + "_proximal_mesh", proximalLengths[i], .0095f);

            Transform middle = CreateFingerPivot(proximal, prefix + "_middle",
                new Vector3(0f, 0f, proximalLengths[i]));
            CreateFingerSegment(middle, prefix + "_middle_mesh", middleLengths[i], .0085f);

            Transform distal = CreateFingerPivot(middle, prefix + "_curl",
                new Vector3(0f, 0f, middleLengths[i]));
            CreateFingerSegment(distal, prefix + "_distal_mesh", distalLengths[i], .007f);

            CreateEllipsoid(prefix + "_grip_pad", distal,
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
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = position;
        g.transform.localScale = scale;
        RemoveCollider(g);
        g.GetComponent<Renderer>().sharedMaterial = material;
        return g;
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
        GUI.Box(new Rect(12, Screen.height - 154, 390, 142), "OCRA — RETURNS INSPECTION & REFURBISHMENT");
        GUI.Label(new Rect(24, Screen.height - 124, 366, 22), "WASD: walk   Hold right mouse: look   C: crouch   Shift: slow");
        GUI.Label(new Rect(24, Screen.height - 102, 366, 22), "E: pick/place  F: scan/grade  R: inspect/turn  T: repack/label");
        GUI.Label(new Rect(24, Screen.height - 74, 366, 38), taskPrompt);
        GUI.Label(new Rect(24, Screen.height - 40, 366, 22), "SKU: 0.5 kg   |   Experimental maximum load: 5.0 kg");
        GUI.Label(new Rect(24, Screen.height - 20, 366, 18), "R: optional small-angle item presentation (not required)");
    }

    static Material MakeMat(string name, Color c)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit"); if (s == null) s = Shader.Find("Standard");
        var m = new Material(s); m.name=name; m.color=c; return m;
    }
    static void RemoveCollider(GameObject g) { var c=g.GetComponent<Collider>(); if(c!=null) Destroy(c); }
}
