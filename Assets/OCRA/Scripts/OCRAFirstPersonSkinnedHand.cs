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
    float targetGrip;
    float grip;
    const float CurlResponse = 15f;

    static readonly XRHandJointID[][] Fingers =
    {
        new[] { XRHandJointID.IndexProximal, XRHandJointID.IndexIntermediate, XRHandJointID.IndexDistal },
        new[] { XRHandJointID.MiddleProximal, XRHandJointID.MiddleIntermediate, XRHandJointID.MiddleDistal },
        new[] { XRHandJointID.RingProximal, XRHandJointID.RingIntermediate, XRHandJointID.RingDistal },
        new[] { XRHandJointID.LittleProximal, XRHandJointID.LittleIntermediate, XRHandJointID.LittleDistal },
        new[] { XRHandJointID.ThumbMetacarpal, XRHandJointID.ThumbProximal, XRHandJointID.ThumbDistal }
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
                if (!joints.ContainsKey(Fingers[i][j]))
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

    public Transform GetJointTransform(XRHandJointID jointId)
    {
        return joints.TryGetValue(jointId, out Transform joint) ? joint : null;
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

    void ApplyGrip(float amount)
    {
        // Moderate MCP/PIP/DIP flexion produces a cupped power grip. Thumb
        // metacarpal opposition is separate from thumb IP flexion.
        float[] proximal = { 24f, 27f, 25f, 20f, 20f };
        float[] middle =   { 38f, 42f, 40f, 34f, 30f };
        float[] distal =   { 28f, 32f, 30f, 26f, 22f };
        for (int i = 0; i < Fingers.Length; i++)
        {
            SetJointRotation(Fingers[i][0], Quaternion.Euler(proximal[i] * amount, 0f, 0f));
            SetJointRotation(Fingers[i][1], Quaternion.Euler(middle[i] * amount, 0f, 0f));
            SetJointRotation(Fingers[i][2], Quaternion.Euler(distal[i] * amount, 0f, 0f));
        }

        // Oppose the thumb across the palm, then flex its two phalanges.
        float opposition = (leftHand ? -1f : 1f) * 24f * amount;
        SetJointRotation(XRHandJointID.ThumbMetacarpal,
            Quaternion.Euler(20f * amount, 0f, opposition));
    }

    void SetJointRotation(XRHandJointID id, Quaternion delta)
    {
        if (joints.TryGetValue(id, out Transform joint) &&
            bindRotations.TryGetValue(id, out Quaternion bind))
            joint.localRotation = bind * delta;
    }
}
