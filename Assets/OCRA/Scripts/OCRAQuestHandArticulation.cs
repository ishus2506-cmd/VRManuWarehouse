using UnityEngine;

/// <summary>
/// Procedural articulated glove for Quest controller-pose hands.
/// Quest controller transforms provide wrist pose but not finger joints; this
/// component animates visible phalanges from the analogue grip/trigger values.
/// It deliberately adds no colliders and never changes the tracked hand pose.
/// </summary>
[DefaultExecutionOrder(1000)]
[DisallowMultipleComponent]
public sealed class OCRAQuestHandArticulation : MonoBehaviour
{
    [Range(0f, 1f)] public float grip;
    [Min(1f)] public float curlResponse = 16f;

    Transform[] fingerRoots = new Transform[5];
    Transform[][] fingerJoints = new Transform[5][];
    Transform[] fingerTips = new Transform[5];
    static readonly float[] FingerBend = { 20f, 30f, 20f };
    Transform visualRoot;
    bool visualPoseOverride;
    Vector3 visualPosePosition;
    Quaternion visualPoseRotation = Quaternion.identity;
    Transform ignoredObjectRoot;
    readonly Collider[] overlapBuffer = new Collider[24];
    readonly Vector3[] contactDirections = new Vector3[6];
    [Range(.01f, .08f)] public float palmContactRadius = .034f;
    [Range(.004f, .02f)] public float fingertipContactRadius = .010f;
    [Range(.03f, .12f)] public float maximumVisualContactCorrection = .09f;
    Transform palm;
    Transform forearm;
    Transform wristCuff;
    public bool isLeftHand;
    float targetGrip;
    float smoothedGrip;
    Material gloveMaterial;
    Material seamMaterial;

    void Awake()
    {
        BuildHand();
    }

    public void SetHandedness(bool left)
    {
        if (isLeftHand == left && palm != null) return;
        isLeftHand = left;
        // Awake builds before the owning controller can assign handedness.
        // Rebuild once with the correct radial thumb side instead of leaving
        // both Quest hands with mirrored anatomy on the same side.
        if (palm != null)
        {
            for (int i = transform.childCount - 1; i >= 0; --i)
            {
                Transform child = transform.GetChild(i);
                if (child.name.StartsWith("OCRA_QUEST_"))
                    Destroy(child.gameObject);
            }
            if (gloveMaterial != null) Destroy(gloveMaterial);
            if (seamMaterial != null) Destroy(seamMaterial);
            visualRoot = null;
            palm = forearm = wristCuff = null;
            fingerRoots = new Transform[5];
            fingerJoints = new Transform[5][];
            fingerTips = new Transform[5];
        }
        BuildHand();
    }

    public void SetGrip(float value)
    {
        targetGrip = Mathf.Clamp01(value);
    }

    // The visible forearm sleeve is built in the scale-corrected visual frame.
    // Its proximal end lies 247 mm along the anatomical wrist (-Y) axis.
    public Vector3 GetForearmAttachPosition()
    {
        return visualRoot != null
            ? visualRoot.TransformPoint(new Vector3(0f, -.247f, 0f))
            : transform.position;
    }

    public Vector3 GetVisualWorldPosition()
    {
        return visualRoot != null ? visualRoot.position : transform.position;
    }

    public Quaternion GetVisualWorldRotation()
    {
        return visualRoot != null ? visualRoot.rotation : transform.rotation;
    }

    // Inspection uses both hands to support the carton while it is turned.
    // The controller anchors remain tracked; only the rendered glove roots are
    // blended onto the two physical support points and then returned to tracking.
    public void SetVisualPoseWorld(Vector3 position, Quaternion rotation)
    {
        if (visualRoot == null) return;
        visualPoseOverride = true;
        visualPosePosition = position;
        visualPoseRotation = rotation;
        visualRoot.SetPositionAndRotation(position, rotation);
    }

    public void ResetVisualPose()
    {
        visualPoseOverride = false;
        if (visualRoot == null) return;
        visualRoot.localPosition = Vector3.zero;
        visualRoot.localRotation = Quaternion.identity;
    }

    public void SetIgnoredObject(Transform objectRoot)
    {
        ignoredObjectRoot = objectRoot;
    }

    void LateUpdate()
    {
        if (visualRoot == null) return;
        if (visualPoseOverride)
            visualRoot.SetPositionAndRotation(visualPosePosition, visualPoseRotation);
        else
        {
            visualRoot.localPosition = Vector3.zero;
            // The controller's +Z finger axis is mapped to anatomical +Y; anatomical
            // +Z remains the palm normal. The wrist offset is visual-only.
            visualRoot.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }

        // Tracked controllers can move through solid geometry. Keep the
        // rendered palm and fingertips on the accessible side of tables,
        // shelves and tote walls while leaving the tracked input anchor intact.
        ResolveVisualContact();
    }

    void ResolveVisualContact()
    {
        Vector3 origin = visualRoot.position;
        Quaternion orientation = visualRoot.rotation;
        if (!PoseBlocked(origin, orientation)) return;

        contactDirections[0] = -visualRoot.up;
        contactDirections[1] = visualRoot.forward;
        contactDirections[2] = -visualRoot.forward;
        contactDirections[3] = visualRoot.right;
        contactDirections[4] = -visualRoot.right;
        contactDirections[5] = visualRoot.up;

        int steps = Mathf.CeilToInt(maximumVisualContactCorrection / .03f);
        for (int step = 1; step <= steps; step++)
        {
            float distance = step * .03f;
            for (int d = 0; d < contactDirections.Length; d++)
            {
                Vector3 candidate = origin + contactDirections[d] * distance;
                if (PoseBlocked(candidate, orientation)) continue;

                visualRoot.SetPositionAndRotation(candidate, orientation);
                if (visualPoseOverride) visualPosePosition = candidate;
                return;
            }
        }
        // If every small correction is blocked, pull the hand back toward
        // the operator rather than rendering it buried in the obstacle.
        Vector3 fallback = origin - visualRoot.up * maximumVisualContactCorrection;
        visualRoot.SetPositionAndRotation(fallback, orientation);
        if (visualPoseOverride) visualPosePosition = fallback;
    }

    bool PoseBlocked(Vector3 rootPosition, Quaternion rootRotation)
    {
        Vector3 palmCenterLocal = visualRoot.InverseTransformPoint(palm.position);
        if (SphereBlocked(rootPosition + rootRotation * palmCenterLocal, palmContactRadius))
            return true;

        for (int i = 0; i < fingerTips.Length; i++)
        {
            Transform tip = fingerTips[i];
            Transform[] joints = fingerJoints[i];
            if (tip == null || joints == null) continue;

            // Check each distal contact pad. The articulated finger chains
            // remain visible and collider-free; these checks keep their tips
            // outside tables, tote walls and other fixed equipment.
            Vector3 localTip = visualRoot.InverseTransformPoint(tip.position);
            if (SphereBlocked(rootPosition + rootRotation * localTip, fingertipContactRadius))
                return true;

            // Check the whole finger, not just its fingertip. Tip-only checks
            // allowed the phalanges to pass through bench tops and tote walls
            // while the tip happened to remain on the clear side.
            Transform fingerRoot = fingerRoots[i];
            if (fingerRoot != null)
            {
                Vector3 localStart = visualRoot.InverseTransformPoint(fingerRoot.position);
                for (int segment = 0; segment < joints.Length; segment++)
                {
                    Vector3 localEnd = segment + 1 < joints.Length
                        ? visualRoot.InverseTransformPoint(joints[segment + 1].position)
                        : localTip;
                    if (FingerSegmentBlocked(
                        rootPosition + rootRotation * localStart,
                        rootPosition + rootRotation * localEnd,
                        fingertipContactRadius * 0.82f))
                        return true;
                    localStart = localEnd;
                }
            }
        }
        return false;
    }

    bool FingerSegmentBlocked(Vector3 start, Vector3 end, float radius)
    {
        // Sample along each phalanx with overlapping spheres. The visual hand
        // has no physical colliders, so this prevents its rendered bones from
        // clipping through solid workstation geometry without disturbing the
        // tracked controller pose.
        float length = Vector3.Distance(start, end);
        int samples = Mathf.Max(2, Mathf.CeilToInt(length / Mathf.Max(.006f, radius)));
        for (int i = 0; i <= samples; i++)
        {
            Vector3 point = Vector3.Lerp(start, end, i / (float)samples);
            if (SphereBlocked(point, radius)) return true;
        }
        return false;
    }

    bool SphereBlocked(Vector3 center, float radius)
    {
        int overlapCount = Physics.OverlapSphereNonAlloc(center, radius, overlapBuffer,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        Transform rigRoot = transform.parent;
        for (int i = 0; i < overlapCount; i++)
        {
            Collider obstacle = overlapBuffer[i];
            if (obstacle == null || obstacle.isTrigger) continue;
            Transform obstacleTransform = obstacle.transform;
            if (obstacleTransform == transform || obstacleTransform.IsChildOf(transform))
                continue;
            if (rigRoot != null &&
                (obstacleTransform == rigRoot || obstacleTransform.IsChildOf(rigRoot)))
                continue;
            if (ignoredObjectRoot != null &&
                (obstacleTransform == ignoredObjectRoot || obstacleTransform.IsChildOf(ignoredObjectRoot)))
                continue;
            return true;
        }
        return false;
    }

    void Update()
    {
        smoothedGrip = Mathf.MoveTowards(smoothedGrip, targetGrip, Time.deltaTime * curlResponse);
        grip = smoothedGrip;
        ApplyCurl(smoothedGrip);
    }

    void BuildHand()
    {
        if (palm != null) return;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) return;

        gloveMaterial = new Material(shader) { name = "OCRA Quest glove - charcoal", color = new Color(.075f, .09f, .105f) };
        seamMaterial = new Material(shader) { name = "OCRA Quest glove - grip pads", color = new Color(.025f, .032f, .038f) };

        // The serialized Quest hand anchors in the warehouse scene are scaled
        // to 0.09 for the old controller proxy meshes. Parenting a metre-sized
        // glove directly to that transform shrinks it to 9%: the visible result
        // is the tiny floating hand in the Game view. Cancel only that inherited
        // scale on a dedicated visual root; never change the tracked anchor.
        // The tracking anchor is unit scale (QuestTrackingRig normalizes it).
        // Keep the entire anatomical mesh in metres beneath a visual-only root.
        GameObject visualRootObject = new GameObject("OCRA_QUEST_HAND_VISUAL_ROOT");
        visualRoot = visualRootObject.transform;
        visualRoot.SetParent(transform, false);
        Vector3 inheritedScale = transform.lossyScale;
        visualRoot.localScale = new Vector3(
            1f / Mathf.Max(.0001f, Mathf.Abs(inheritedScale.x)),
            1f / Mathf.Max(.0001f, Mathf.Abs(inheritedScale.y)),
            1f / Mathf.Max(.0001f, Mathf.Abs(inheritedScale.z)));
        visualRoot.localRotation = Quaternion.Euler(90f, 0f, 0f);

        // Anatomical convention matches the desktop hand: palm lies in XY,
        // four fingers extend +Y, and the gripping surface faces +Z.
        // The visual root's wrist offset maps this onto the Quest controller
        // pose (+Z toward the fingertips, -Z back toward the forearm).
        GameObject sleeve = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        sleeve.name = "OCRA_QUEST_FOREARM_SLEEVE";
        sleeve.transform.SetParent(visualRoot, false);
        sleeve.transform.localPosition = new Vector3(0f, -.155f, 0f);
        sleeve.transform.localRotation = Quaternion.identity;
        sleeve.transform.localScale = new Vector3(.064f, .092f, .064f);
        SetVisual(sleeve, gloveMaterial);
        forearm = sleeve.transform;

        GameObject cuff = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cuff.name = "OCRA_QUEST_WRIST_CUFF";
        cuff.transform.SetParent(visualRoot, false);
        cuff.transform.localPosition = new Vector3(0f, -.070f, 0f);
        cuff.transform.localRotation = Quaternion.identity;
        cuff.transform.localScale = new Vector3(.067f, .010f, .067f);
        SetVisual(cuff, seamMaterial);
        wristCuff = cuff.transform;

        GameObject palmObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        palmObject.name = "OCRA_QUEST_GLOVE_PALM";
        palmObject.transform.SetParent(visualRoot, false);
        palmObject.transform.localPosition = Vector3.zero;
        palmObject.transform.localRotation = Quaternion.identity;
        palmObject.transform.localScale = new Vector3(.082f, .088f, .026f);
        SetVisual(palmObject, gloveMaterial);
        palm = palmObject.transform;

        // Four adult-proportion fingers emerge from the distal palm edge.
        // Their three separate phalanges curl toward the palm's +Z grip face.
        float[] x = { -.030f, -.010f, .010f, .030f };
        float[] lengths = { .067f, .075f, .073f, .064f };
        float[] splay = { -9f, -3f, 3f, 9f };
        for (int i = 0; i < 4; i++)
        {
            Transform root = new GameObject("OCRA_QUEST_FINGER_" + i).transform;
            root.SetParent(visualRoot, false);
            root.localPosition = new Vector3(x[i], .040f, 0f);
            root.localRotation = Quaternion.Euler(0f, 0f, splay[i]);
            fingerRoots[i] = root;
            fingerJoints[i] = BuildFingerChain(root, lengths[i],
                i == 0 ? .010f : .0085f, 3, i);
        }

        // The thumb begins on the radial edge and opposes the index finger
        // across the palm; its two joints flex independently.
        Transform thumb = new GameObject("OCRA_QUEST_THUMB").transform;
        thumb.SetParent(visualRoot, false);
        thumb.localPosition = new Vector3(isLeftHand ? -.040f : .040f, -.012f, 0f);
        thumb.localRotation = Quaternion.Euler(0f, 0f, isLeftHand ? -45f : 45f);
        fingerRoots[4] = thumb;
        fingerJoints[4] = BuildFingerChain(thumb, .060f, .011f, 2, 4);
    }

    Transform[] BuildFingerChain(Transform root, float totalLength, float radius, int segments, int digitIndex)
    {
        Transform[] joints = new Transform[segments];
        Transform parent = root;
        float[] fractions = segments == 3 ? new float[] { .40f, .34f, .26f } : new float[] { .58f, .42f };
        float previousSegmentLength = 0f;

        for (int i = 0; i < segments; i++)
        {
            float length = totalLength * fractions[i];
            Transform joint = new GameObject("JOINT_" + i).transform;
            joint.SetParent(parent, false);
            joint.localPosition = new Vector3(0f, previousSegmentLength, 0f);
            joint.localRotation = Quaternion.identity;
            joints[i] = joint;

            GameObject segment = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            segment.name = "PHALANX_" + i;
            segment.transform.SetParent(joint, false);
            // Unity capsules are already aligned to local Y; do not rotate
            // each phalanx sideways into the palm-normal axis.
            segment.transform.localPosition = new Vector3(0f, length * .5f, 0f);
            segment.transform.localRotation = Quaternion.identity;
            segment.transform.localScale = new Vector3(radius * 1.65f, length * .5f + radius * .35f, radius * 1.65f);
            SetVisual(segment, gloveMaterial);

            if (i == segments - 1)
            {
                GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                pad.name = "FINGER_GRIP_PAD";
                pad.transform.SetParent(joint, false);
                pad.transform.localPosition = new Vector3(0f, length, 0f);
                pad.transform.localScale = Vector3.one * radius * 1.35f;
                SetVisual(pad, seamMaterial);
                fingerTips[digitIndex] = pad.transform;
            }

            previousSegmentLength = length;
            parent = joint;
            joint.gameObject.name = "JOINT_" + i;
            // Keep the bend table encoded in each joint's local position-independent
            // metadata via the shared array below; no runtime allocations are needed.
        }
        return joints;
    }

    void ApplyCurl(float amount)
    {
        for (int i = 0; i < 4; i++)
        {
            Transform[] joints = fingerJoints[i];
            if (joints == null) continue;
            float spread = (i - 1.5f) * 1.8f;
            for (int j = 0; j < joints.Length; j++)
            {
                joints[j].localRotation = Quaternion.Euler(FingerBend[j] * amount, 0f, spread * amount);
            }
        }

        Transform[] thumb = fingerJoints[4];
        if (thumb != null)
        {
            for (int j = 0; j < thumb.Length; j++)
                thumb[j].localRotation = Quaternion.Euler((j == 0 ? 28f : 38f) * amount, 0f, 0f);
        }
    }

    static void SetVisual(GameObject item, Material material)
    {
        Collider collider = item.GetComponent<Collider>();
        if (collider != null) collider.enabled = false;
        Renderer renderer = item.GetComponent<Renderer>();
        if (renderer != null) renderer.sharedMaterial = material;
    }

    void OnDestroy()
    {
        if (gloveMaterial != null) Destroy(gloveMaterial);
        if (seamMaterial != null) Destroy(seamMaterial);
    }
}
