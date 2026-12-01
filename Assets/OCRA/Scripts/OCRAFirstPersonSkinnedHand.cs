using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;

/// <summary>
/// Drives Unity XR Hands' supplied skinned anatomical hand mesh for desktop
/// rehearsal. The XR tracking components are disabled; the same rigged mesh
/// is posed from the desktop pickup/carry grip signal.
/// </summary>
[DisallowMultipleComponent]
public sealed class OCRAFirstPersonSkinnedHand : MonoBehaviour
{
    [SerializeField] bool leftHand;
    readonly Dictionary<XRHandJointID, Transform> joints = new Dictionary<XRHandJointID, Transform>();
    readonly Dictionary<XRHandJointID, Quaternion> bindRotations = new Dictionary<XRHandJointID, Quaternion>();
    readonly Dictionary<XRHandJointID, Vector3> anatomicalBendAxes = new Dictionary<XRHandJointID, Vector3>();
    float targetGrip;
    float grip;
    const float CurlResponse = 10f;

    static readonly XRHandJointID[][] Fingers =
    {
        new[] { XRHandJointID.IndexProximal, XRHandJointID.IndexIntermediate, XRHandJointID.IndexDistal },
        new[] { XRHandJointID.MiddleProximal, XRHandJointID.MiddleIntermediate, XRHandJointID.MiddleDistal },
        new[] { XRHandJointID.RingProximal, XRHandJointID.RingIntermediate, XRHandJointID.RingDistal },
        new[] { XRHandJointID.LittleProximal, XRHandJointID.LittleIntermediate, XRHandJointID.LittleDistal },
        new[] { XRHandJointID.ThumbMetacarpal, XRHandJointID.ThumbProximal, XRHandJointID.ThumbDistal }
    };

    static readonly XRHandJointID[][] FingerChildren =
    {
        new[] { XRHandJointID.IndexIntermediate, XRHandJointID.IndexDistal, XRHandJointID.IndexTip },
        new[] { XRHandJointID.MiddleIntermediate, XRHandJointID.MiddleDistal, XRHandJointID.MiddleTip },
        new[] { XRHandJointID.RingIntermediate, XRHandJointID.RingDistal, XRHandJointID.RingTip },
        new[] { XRHandJointID.LittleIntermediate, XRHandJointID.LittleDistal, XRHandJointID.LittleTip },
        new[] { XRHandJointID.ThumbProximal, XRHandJointID.ThumbDistal, XRHandJointID.ThumbTip }
    };

    // Degrees are deliberately distributed over MCP/PIP/DIP instead of
    // rotating every phalanx by the same amount. The thumb has its own
    // opposition arc and shorter IP flexion.
    static readonly float[][] PowerGripFlexion =
    {
        new[] { 24f, 48f, 32f },
        new[] { 28f, 54f, 36f },
        new[] { 26f, 50f, 34f },
        new[] { 20f, 42f, 30f },
        new[] { 24f, 42f, 30f }
    };

    public bool Initialize(bool isLeft)
    {
        leftHand = isLeft;
        XRHandSkeletonDriver driver = GetComponentInChildren<XRHandSkeletonDriver>(true);
        if (driver == null || driver.jointTransformReferences == null ||
            driver.jointTransformReferences.Count == 0)
            return false;

        // This is a desktop pose driver, not a second XR tracking source.
        XRHandTrackingEvents events = GetComponentInChildren<XRHandTrackingEvents>(true);
        if (events != null) events.enabled = false;
        XRHandMeshController meshController = GetComponentInChildren<XRHandMeshController>(true);
        if (meshController != null) meshController.enabled = false;
        driver.enabled = false;

        joints.Clear();
        bindRotations.Clear();
        anatomicalBendAxes.Clear();
        foreach (JointToTransformReference reference in driver.jointTransformReferences)
        {
            if (reference.jointTransform == null) continue;
            joints[reference.xrHandJointID] = reference.jointTransform;
            bindRotations[reference.xrHandJointID] = reference.jointTransform.localRotation;
        }

        // Preserve the model's imported bind-pose root and scale. Only make
        // sure the skinned mesh remains visible after disabling XR visibility events.
        foreach (SkinnedMeshRenderer renderer in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            renderer.enabled = true;

        for (int i = 0; i < Fingers.Length; i++)
            for (int j = 0; j < Fingers[i].Length; j++)
                if (!joints.ContainsKey(Fingers[i][j]) ||
                    !joints.ContainsKey(FingerChildren[i][j]))
                    return false;

        CacheAnatomicalBendAxes();
        if (anatomicalBendAxes.Count < 12)
            return false;

        ApplyGrip(0f);
        return true;
    }

    // XR Hands sample skeleton is wrist-rooted. The desktop controller uses
    // a palm-centre pivot, so it can keep the established carton contact pose
    // while the forearm sleeve terminates at the actual wrist joint.
    public Transform GetWristTransform()
    {
        return joints.TryGetValue(XRHandJointID.Wrist, out Transform wrist) ? wrist : null;
    }

    /// <summary>
    /// Rotation that converts this imported skeleton's wrist basis into the
    /// desktop grip basis: +Y along the fingers and +Z out through the palm.
    /// The XR Hands sample FBX wrist axes are not guaranteed to match that
    /// convention, so applying grip rotations without this correction makes
    /// the two hands meet palm-to-palm instead of wrapping opposite carton faces.
    /// </summary>
    public Quaternion GetDesktopPalmFrameCorrection()
    {
        if (!joints.TryGetValue(XRHandJointID.Wrist, out Transform wrist) ||
            !joints.TryGetValue(XRHandJointID.MiddleProximal, out Transform middle) ||
            !joints.TryGetValue(XRHandJointID.IndexProximal, out Transform index) ||
            !joints.TryGetValue(XRHandJointID.LittleProximal, out Transform little))
            return Quaternion.identity;

        Vector3 fingerAxis = wrist.InverseTransformDirection(middle.position - wrist.position).normalized;
        Vector3 acrossAxis = wrist.InverseTransformDirection(
            (leftHand ? index.position - little.position : little.position - index.position)).normalized;
        if (fingerAxis.sqrMagnitude < .5f || acrossAxis.sqrMagnitude < .5f)
            return Quaternion.identity;

        Vector3 palmNormal = Vector3.Cross(acrossAxis, fingerAxis).normalized;
        if (palmNormal.sqrMagnitude < .5f) return Quaternion.identity;
        Quaternion anatomicalFrame = Quaternion.LookRotation(palmNormal, fingerAxis);
        return Quaternion.Inverse(anatomicalFrame);
    }

    public void SetGrip(float value)
    {
        targetGrip = Mathf.Clamp01(value);
    }

    void Update()
    {
        grip = Mathf.MoveTowards(grip, targetGrip, Time.deltaTime * CurlResponse);
        ApplyGrip(grip);
    }

    void CacheAnatomicalBendAxes()
    {
        if (!joints.TryGetValue(XRHandJointID.Wrist, out Transform wrist) ||
            !joints.TryGetValue(XRHandJointID.MiddleProximal, out Transform middle) ||
            !joints.TryGetValue(XRHandJointID.IndexProximal, out Transform index) ||
            !joints.TryGetValue(XRHandJointID.LittleProximal, out Transform little))
            return;

        Vector3 fingerAxis = (middle.position - wrist.position).normalized;
        Vector3 acrossAxis = (leftHand
            ? index.position - little.position
            : little.position - index.position).normalized;
        Vector3 palmNormal = Vector3.Cross(acrossAxis, fingerAxis).normalized;
        if (fingerAxis.sqrMagnitude < .5f || acrossAxis.sqrMagnitude < .5f ||
            palmNormal.sqrMagnitude < .5f)
            return;

        for (int finger = 0; finger < Fingers.Length; finger++)
        {
            for (int segment = 0; segment < Fingers[finger].Length; segment++)
            {
                XRHandJointID jointId = Fingers[finger][segment];
                Transform joint = joints[jointId];
                Transform child = joints[FingerChildren[finger][segment]];
                Vector3 boneAxis = joint.InverseTransformDirection(
                    (child.position - joint.position).normalized).normalized;
                Vector3 localPalmNormal = joint.InverseTransformDirection(palmNormal).normalized;
                // Positive rotation moves the distal bone toward the palm,
                // regardless of mirrored left/right bind-pose axes.
                Vector3 bendAxis = Vector3.Cross(boneAxis, localPalmNormal).normalized;
                if (bendAxis.sqrMagnitude > .5f)
                    anatomicalBendAxes[jointId] = bendAxis;
            }
        }
    }

    void ApplyGrip(float amount)
    {
        for (int finger = 0; finger < Fingers.Length; finger++)
        {
            for (int segment = 0; segment < Fingers[finger].Length; segment++)
            {
                XRHandJointID id = Fingers[finger][segment];
                if (!anatomicalBendAxes.TryGetValue(id, out Vector3 axis))
                    continue;

                float flexion = PowerGripFlexion[finger][segment];
                // The thumb CMC first sweeps across the palm; the remaining
                // two joints then close around the carton edge.
                if (finger == 4 && segment == 0)
                    flexion = 30f;
                SetJointRotation(id, Quaternion.AngleAxis(flexion * amount, axis));
            }
        }
    }

    void SetJointRotation(XRHandJointID id, Quaternion delta)
    {
        if (joints.TryGetValue(id, out Transform joint) &&
            bindRotations.TryGetValue(id, out Quaternion bind))
            joint.localRotation = bind * delta;
    }
}
