using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;

/// <summary>
/// Renders the real Quest hand skeleton when the OpenXR hand-tracking provider
/// supplies joint poses. This is separate from controller-grip animation:
/// every visible phalanx is placed between two measured anatomical joints.
/// If hand tracking is unavailable, the existing controller glove remains visible.
/// </summary>
[DefaultExecutionOrder(1050)]
[DisallowMultipleComponent]
public sealed class OCRAQuestTrackedHandVisual : MonoBehaviour
{
    [SerializeField] Transform trackingOrigin;
    [SerializeField] bool leftHand;
    [SerializeField, Min(.003f)] float fingerBoneRadius = .009f;
    [SerializeField, Min(.006f)] float palmRadius = .014f;

    static readonly XRHandJointID[][] Chains =
    {
        new[] { XRHandJointID.Wrist, XRHandJointID.Palm },
        new[] { XRHandJointID.ThumbMetacarpal, XRHandJointID.ThumbProximal, XRHandJointID.ThumbDistal, XRHandJointID.ThumbTip },
        new[] { XRHandJointID.IndexMetacarpal, XRHandJointID.IndexProximal, XRHandJointID.IndexIntermediate, XRHandJointID.IndexDistal, XRHandJointID.IndexTip },
        new[] { XRHandJointID.MiddleMetacarpal, XRHandJointID.MiddleProximal, XRHandJointID.MiddleIntermediate, XRHandJointID.MiddleDistal, XRHandJointID.MiddleTip },
        new[] { XRHandJointID.RingMetacarpal, XRHandJointID.RingProximal, XRHandJointID.RingIntermediate, XRHandJointID.RingDistal, XRHandJointID.RingTip },
        new[] { XRHandJointID.LittleMetacarpal, XRHandJointID.LittleProximal, XRHandJointID.LittleIntermediate, XRHandJointID.LittleDistal, XRHandJointID.LittleTip }
    };

    static readonly XRHandJointID[][] PowerGripFingers =
    {
        new[] { XRHandJointID.IndexProximal, XRHandJointID.IndexIntermediate, XRHandJointID.IndexDistal },
        new[] { XRHandJointID.MiddleProximal, XRHandJointID.MiddleIntermediate, XRHandJointID.MiddleDistal },
        new[] { XRHandJointID.RingProximal, XRHandJointID.RingIntermediate, XRHandJointID.RingDistal },
        new[] { XRHandJointID.LittleProximal, XRHandJointID.LittleIntermediate, XRHandJointID.LittleDistal }
    };

    static readonly XRHandJointID[] KeyJoints =
    {
        XRHandJointID.Wrist, XRHandJointID.Palm,
        XRHandJointID.ThumbMetacarpal, XRHandJointID.ThumbProximal, XRHandJointID.ThumbDistal, XRHandJointID.ThumbTip,
        XRHandJointID.IndexMetacarpal, XRHandJointID.IndexProximal, XRHandJointID.IndexIntermediate, XRHandJointID.IndexDistal, XRHandJointID.IndexTip,
        XRHandJointID.MiddleMetacarpal, XRHandJointID.MiddleProximal, XRHandJointID.MiddleIntermediate, XRHandJointID.MiddleDistal, XRHandJointID.MiddleTip,
        XRHandJointID.RingMetacarpal, XRHandJointID.RingProximal, XRHandJointID.RingIntermediate, XRHandJointID.RingDistal, XRHandJointID.RingTip,
        XRHandJointID.LittleMetacarpal, XRHandJointID.LittleProximal, XRHandJointID.LittleIntermediate, XRHandJointID.LittleDistal, XRHandJointID.LittleTip
    };

    readonly List<XRHandSubsystem> subsystems = new List<XRHandSubsystem>();
    static readonly List<XRHandSubsystem> pinchSubsystems = new List<XRHandSubsystem>();
    static XRHandSubsystem pinchSubsystem;
    readonly Dictionary<XRHandJointID, Transform> jointVisuals = new Dictionary<XRHandJointID, Transform>();
    readonly List<Transform> boneVisuals = new List<Transform>();
    readonly Collider[] overlapBuffer = new Collider[32];
    Transform ignoredObjectRoot;
    Material handMaterial;
    Material jointMaterial;
    OCRAQuestHandArticulation procedural;
    bool wasTracked;
    GameObject nativeSkinnedHandRoot;
    XRHand currentTrackedHand;
    bool currentTrackedHandValid;

    public void Configure(Transform origin, bool isLeft)
    {
        trackingOrigin = origin;
        leftHand = isLeft;
        if (Application.isPlaying) EnsureBuilt();
    }

    public void SetIgnoredObject(Transform objectRoot)
    {
        ignoredObjectRoot = objectRoot;
    }

    void Awake()
    {
        procedural = GetComponent<OCRAQuestHandArticulation>();
        // The worker rig calls Configure immediately after adding this component.
        // Defer construction until then so the correct left/right hand and XR
        // tracking-origin parent are known before any visuals are created.
    }

    void EnsureBuilt()
    {
        if (handMaterial != null || nativeSkinnedHandRoot != null || !Application.isPlaying) return;

        // Prefer Unity XR Hands' rigged, skinned anatomical model. It has a
        // continuous palm/skin surface and a real finger bone hierarchy; the
        // old capsule-per-phalanx renderer is only a fallback for projects
        // where the package sample assets have not yet been imported.
        string resourcePath = leftHand
            ? "OCRA/Hands/Prefabs/Left Hand Tracking"
            : "OCRA/Hands/Prefabs/Right Hand Tracking";
        GameObject handPrefab = Resources.Load<GameObject>(resourcePath);
        if (handPrefab != null)
        {
            Transform parent = trackingOrigin != null ? trackingOrigin : transform;
            nativeSkinnedHandRoot = Instantiate(handPrefab, parent, false);
            nativeSkinnedHandRoot.name = leftHand
                ? "OCRA_REAL_SKINNED_LEFT_HAND"
                : "OCRA_REAL_SKINNED_RIGHT_HAND";
            nativeSkinnedHandRoot.transform.localPosition = Vector3.zero;
            nativeSkinnedHandRoot.transform.localRotation = Quaternion.identity;
            nativeSkinnedHandRoot.transform.localScale = Vector3.one;
            nativeSkinnedHandRoot.SetActive(true);
            return;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) return;

        handMaterial = new Material(shader)
        {
            name = leftHand ? "Tracked left hand - blue warehouse glove" : "Tracked right hand - blue warehouse glove",
            color = new Color(.035f, .12f, .22f)
        };
        jointMaterial = new Material(shader)
        {
            name = "Tracked glove continuous joint material",
            // Same blue nitrile/work-glove finish across palm, joints and fingers.
            color = new Color(.035f, .12f, .22f)
        };

        Transform root = new GameObject(leftHand ? "OCRA_TRACKED_LEFT_HAND" : "OCRA_TRACKED_RIGHT_HAND").transform;
        root.SetParent(trackingOrigin != null ? trackingOrigin : transform, false);
        root.localPosition = Vector3.zero;
        root.localRotation = Quaternion.identity;
        root.localScale = Vector3.one;

        foreach (XRHandJointID id in KeyJoints)
        {
            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.name = id.ToString();
            marker.transform.SetParent(root, false);
            marker.transform.localScale = id == XRHandJointID.Palm
                ? new Vector3(.085f, .025f, .10f)
                : Vector3.one * (id == XRHandJointID.Wrist ? palmRadius * 1.35f : fingerBoneRadius * 1.45f);
            MakeVisual(marker, jointMaterial);
            jointVisuals[id] = marker.transform;
        }

        for (int chain = 0; chain < Chains.Length; chain++)
        {
            XRHandJointID[] ids = Chains[chain];
            for (int i = 0; i < ids.Length - 1; i++)
            {
                GameObject bone = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                bone.name = ids[i] + "_TO_" + ids[i + 1];
                bone.transform.SetParent(root, false);
                MakeVisual(bone, handMaterial);
                boneVisuals.Add(bone.transform);
            }
        }
        root.gameObject.SetActive(false);
    }

    static void MakeVisual(GameObject item, Material material)
    {
        Collider c = item.GetComponent<Collider>();
        if (c != null) c.enabled = false;
        Renderer r = item.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = material;
    }

    /// <summary>
    /// Returns a normalized pinch/grip signal from measured thumb-index distance.
    /// 1 means the fingertips are touching; 0 means the hand is open.
    /// </summary>
    public static float GetPinchAmount(bool left)
    {
        return GetPinchAmount(left, XRHandJointID.IndexTip);
    }

    public static float GetPinchAmount(bool left, XRHandJointID fingerTip)
    {
        if (pinchSubsystem == null || !pinchSubsystem.running)
        {
            pinchSubsystem = null;
            pinchSubsystems.Clear();
            SubsystemManager.GetSubsystems(pinchSubsystems);
            foreach (XRHandSubsystem candidate in pinchSubsystems)
            {
                if (candidate != null && candidate.running)
                {
                    pinchSubsystem = candidate;
                    break;
                }
            }
        }
        if (pinchSubsystem == null) return 0f;
        XRHand hand = left ? pinchSubsystem.leftHand : pinchSubsystem.rightHand;
        if (!hand.isTracked) return 0f;
        if (!hand.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out Pose thumb) ||
            !hand.GetJoint(fingerTip).TryGetPose(out Pose finger))
            return 0f;
        float distance = Vector3.Distance(thumb.position, finger.position);
        return 1f - Mathf.InverseLerp(.025f, .085f, distance);
    }

    // Run before OCRAFirstPersonWorkerController (execution order 1100), so
    // pickup and carry read this frame's measured XR joints rather than a
    // one-frame-old wrist/pinch pose.
    void Update()
    {
        subsystems.Clear();
        SubsystemManager.GetSubsystems(subsystems);
        currentTrackedHand = default;
        currentTrackedHandValid = false;
        foreach (XRHandSubsystem subsystem in subsystems)
        {
            if (subsystem == null || !subsystem.running) continue;
            XRHand candidate = leftHand ? subsystem.leftHand : subsystem.rightHand;
            if (!candidate.isTracked) continue;
            currentTrackedHand = candidate;
            currentTrackedHandValid = true;
            break;
        }
    }

    public bool TryGetPinchContact(out Vector3 worldContact, out Quaternion worldPalmRotation)
    {
        worldContact = transform.position;
        worldPalmRotation = transform.rotation;
        if (!currentTrackedHandValid) return false;

        if (!currentTrackedHand.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out Pose thumb) ||
            !currentTrackedHand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out Pose index))
            return false;

        Vector3 thumbWorld = trackingOrigin != null ? trackingOrigin.TransformPoint(thumb.position) : thumb.position;
        Vector3 indexWorld = trackingOrigin != null ? trackingOrigin.TransformPoint(index.position) : index.position;
        worldContact = (thumbWorld + indexWorld) * .5f;

        if (currentTrackedHand.GetJoint(XRHandJointID.Palm).TryGetPose(out Pose palm))
            worldPalmRotation = trackingOrigin != null
                ? trackingOrigin.rotation * palm.rotation
                : palm.rotation;
        return true;
    }

    /// <summary>
    /// Measures actual finger flexion from tracked proximal/intermediate/distal
    /// joints. Unlike thumb-tip pinch distance, this recognizes a human power
    /// grip around a carton using all four fingers.
    /// </summary>
    public static float GetPowerGripAmount(bool left)
    {
        pinchSubsystems.Clear();
        SubsystemManager.GetSubsystems(pinchSubsystems);
        XRHand hand = default;
        bool found = false;
        foreach (XRHandSubsystem subsystem in pinchSubsystems)
        {
            if (subsystem == null || !subsystem.running) continue;
            XRHand candidate = left ? subsystem.leftHand : subsystem.rightHand;
            if (!candidate.isTracked) continue;
            hand = candidate;
            found = true;
            break;
        }
        if (!found) return 0f;

        float totalCurl = 0f;
        int validFingers = 0;
        foreach (XRHandJointID[] ids in PowerGripFingers)
        {
            if (!hand.GetJoint(ids[0]).TryGetPose(out Pose proximal) ||
                !hand.GetJoint(ids[1]).TryGetPose(out Pose intermediate) ||
                !hand.GetJoint(ids[2]).TryGetPose(out Pose distal))
                continue;

            Vector3 first = (intermediate.position - proximal.position).normalized;
            Vector3 second = (distal.position - intermediate.position).normalized;
            float pipFlexion = Vector3.Angle(first, second);
            totalCurl += Mathf.InverseLerp(12f, 62f, pipFlexion);
            validFingers++;
        }
        return validFingers >= 3 ? totalCurl / validFingers : 0f;
    }

    public bool TryGetPalmPose(out Vector3 worldPosition, out Quaternion worldRotation)
    {
        worldPosition = transform.position;
        worldRotation = transform.rotation;
        if (!currentTrackedHandValid ||
            !currentTrackedHand.GetJoint(XRHandJointID.Palm).TryGetPose(out Pose palm))
            return false;

        worldPosition = trackingOrigin != null
            ? trackingOrigin.TransformPoint(palm.position)
            : palm.position;
        worldRotation = trackingOrigin != null
            ? trackingOrigin.rotation * palm.rotation
            : palm.rotation;
        return true;
    }

    void LateUpdate()
    {
        // The imported XR Hands prefab owns its SkinnedMeshRenderer and
        // XRHandSkeletonDriver. Never replace its bone-driven mesh with
        // independent capsules or move either hand to a scripted box-side pose.
        if (nativeSkinnedHandRoot != null)
        {
            bool trackedNow = currentTrackedHandValid;
            if (trackedNow != wasTracked)
                procedural?.SetProceduralVisualsVisible(!trackedNow);
            wasTracked = trackedNow;
            return;
        }

        if (handMaterial == null) return;
        XRHand hand = currentTrackedHand;
        bool tracked = currentTrackedHandValid;

        Transform root = jointVisuals[XRHandJointID.Palm].parent;
        if (!tracked)
        {
            if (wasTracked)
            {
                root.gameObject.SetActive(false);
                procedural?.SetProceduralVisualsVisible(true);
                wasTracked = false;
            }
            return;
        }

        if (!wasTracked)
        {
            root.gameObject.SetActive(true);
            procedural?.SetProceduralVisualsVisible(false);
            wasTracked = true;
        }

        foreach (KeyValuePair<XRHandJointID, Transform> entry in jointVisuals)
        {
            XRHandJoint joint = hand.GetJoint(entry.Key);
            if (!joint.TryGetPose(out Pose pose))
            {
                entry.Value.gameObject.SetActive(false);
                continue;
            }
            entry.Value.gameObject.SetActive(true);
            entry.Value.SetPositionAndRotation(
                trackingOrigin != null ? trackingOrigin.TransformPoint(pose.position) : pose.position,
                trackingOrigin != null ? trackingOrigin.rotation * pose.rotation : pose.rotation);
        }

        int boneIndex = 0;
        foreach (XRHandJointID[] chain in Chains)
        {
            for (int i = 0; i < chain.Length - 1; i++)
            {
                Transform bone = boneVisuals[boneIndex++];
                XRHandJoint a = hand.GetJoint(chain[i]);
                XRHandJoint b = hand.GetJoint(chain[i + 1]);
                if (!a.TryGetPose(out Pose poseA) || !b.TryGetPose(out Pose poseB))
                {
                    bone.gameObject.SetActive(false);
                    continue;
                }

                Vector3 p0 = trackingOrigin != null ? trackingOrigin.TransformPoint(poseA.position) : poseA.position;
                Vector3 p1 = trackingOrigin != null ? trackingOrigin.TransformPoint(poseB.position) : poseB.position;
                Vector3 delta = p1 - p0;
                float length = delta.magnitude;
                if (length < .001f)
                {
                    bone.gameObject.SetActive(false);
                    continue;
                }
                bone.gameObject.SetActive(true);
                bone.SetPositionAndRotation((p0 + p1) * .5f, Quaternion.FromToRotation(Vector3.up, delta / length));
                bone.localScale = new Vector3(fingerBoneRadius * 1.9f, length * .5f + fingerBoneRadius * .35f, fingerBoneRadius * 1.9f);
            }
        }
        ResolveJointPenetration();
    }

    void ResolveJointPenetration()
    {
        // Keep measured fingers from rendering through solid benches, totes and
        // equipment. A tiny whole-hand correction preserves joint spacing; the
        // currently held product is ignored so the fingers can visibly wrap it.
        Vector3 bestCorrection = Vector3.zero;
        float bestMagnitude = 0f;
        foreach (KeyValuePair<XRHandJointID, Transform> entry in jointVisuals)
        {
            Transform joint = entry.Value;
            if (joint == null || !joint.gameObject.activeSelf) continue;
            float radius = entry.Key == XRHandJointID.Palm ? .026f :
                           entry.Key == XRHandJointID.Wrist ? .018f : .010f;
            int count = Physics.OverlapSphereNonAlloc(joint.position, radius, overlapBuffer,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider obstacle = overlapBuffer[i];
                if (obstacle == null || obstacle.isTrigger) continue;
                Transform t = obstacle.transform;
                if (t == transform || t.IsChildOf(transform) ||
                    (trackingOrigin != null && (t == trackingOrigin || t.IsChildOf(trackingOrigin))) ||
                    (ignoredObjectRoot != null && (t == ignoredObjectRoot || t.IsChildOf(ignoredObjectRoot))))
                    continue;

                Vector3 closest = obstacle.ClosestPoint(joint.position);
                Vector3 away = joint.position - closest;
                float distance = away.magnitude;
                Vector3 correction;
                if (distance > .0001f)
                    correction = away / distance * (radius - distance + .002f);
                else
                {
                    Bounds b = obstacle.bounds;
                    Vector3 p = joint.position;
                    float dx = Mathf.Min(Mathf.Abs(p.x - b.min.x), Mathf.Abs(b.max.x - p.x));
                    float dy = Mathf.Min(Mathf.Abs(p.y - b.min.y), Mathf.Abs(b.max.y - p.y));
                    float dz = Mathf.Min(Mathf.Abs(p.z - b.min.z), Mathf.Abs(b.max.z - p.z));
                    Vector3 normal;
                    float faceDistance;
                    if (dx <= dy && dx <= dz)
                    {
                        bool positive = Mathf.Abs(b.max.x - p.x) < Mathf.Abs(p.x - b.min.x);
                        normal = positive ? Vector3.right : Vector3.left;
                        faceDistance = dx;
                    }
                    else if (dy <= dz)
                    {
                        bool positive = Mathf.Abs(b.max.y - p.y) < Mathf.Abs(p.y - b.min.y);
                        normal = positive ? Vector3.up : Vector3.down;
                        faceDistance = dy;
                    }
                    else
                    {
                        bool positive = Mathf.Abs(b.max.z - p.z) < Mathf.Abs(p.z - b.min.z);
                        normal = positive ? Vector3.forward : Vector3.back;
                        faceDistance = dz;
                    }
                    correction = normal * (faceDistance + radius + .002f);
                }

                float magnitude = correction.magnitude;
                if (magnitude > bestMagnitude)
                {
                    bestMagnitude = magnitude;
                    bestCorrection = correction;
                }
            }
        }

        if (bestMagnitude < .0005f) return;
        bestCorrection = Vector3.ClampMagnitude(bestCorrection, .045f);
        foreach (Transform joint in jointVisuals.Values)
            if (joint != null) joint.position += bestCorrection;
        foreach (Transform bone in boneVisuals)
            if (bone != null) bone.position += bestCorrection;
    }

    void OnDestroy()
    {
        if (handMaterial != null) Destroy(handMaterial);
        if (jointMaterial != null) Destroy(jointMaterial);
    }
}
