using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;

/// <summary>
/// Drives the supplied XR Hands skinned anatomical mesh for desktop rehearsal.
/// Finger bend axes are derived from the imported bind pose instead of assuming
/// every finger bone bends around local X (which is not true for mirrored rigs).
/// </summary>
[DisallowMultipleComponent]
public sealed class OCRAFirstPersonSkinnedHand : MonoBehaviour
{
    [SerializeField] bool leftHand;
    readonly Dictionary<XRHandJointID, Transform> joints = new Dictionary<XRHandJointID, Transform>();
    readonly Dictionary<XRHandJointID, Quaternion> bindRotations = new Dictionary<XRHandJointID, Quaternion>();
    readonly Dictionary<XRHandJointID, Vector3> bendAxes = new Dictionary<XRHandJointID, Vector3>();
    float targetGrip;
    float grip;
    const float CurlResponse = 11f;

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

    static readonly float[][] FlexionDegrees =
    {
        new[] { 28f, 42f, 30f },
        new[] { 30f, 46f, 34f },
        new[] { 28f, 44f, 32f },
        new[] { 24f, 38f, 28f },
        new[] { 22f, 38f, 30f }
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
        bendAxes.Clear();
        foreach (JointToTransformReference reference in driver.jointTransformReferences)
        {
            if (reference.jointTransform == null) continue;
            joints[reference.xrHandJointID] = reference.jointTransform;
            bindRotations[reference.xrHandJointID] = reference.jointTransform.localRotation;
        }

        foreach (SkinnedMeshRenderer renderer in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            renderer.enabled = true;

        for (int i = 0; i < Fingers.Length; i++)
            for (int j = 0; j < Fingers[i].Length; j++)
                if (!joints.ContainsKey(Fingers[i][j]) ||
                    !joints.ContainsKey(FingerChildren[i][j]))
                    return false;

        CacheAnatomicalBendAxes();
        ApplyGrip(0f);
        return bendAxes.Count >= 12;
    }

    void CacheAnatomicalBendAxes()
    {
        if (!joints.TryGetValue(XRHandJointID.Wrist, out Transform wrist) ||
            !joints.TryGetValue(XRHandJointID.MiddleProximal, out Transform middle) ||
            !joints.TryGetValue(XRHandJointID.IndexProximal, out Transform index) ||
            !joints.TryGetValue(XRHandJointID.LittleProximal, out Transform little))
            return;

        Vector3 fingerDirection = (middle.position - wrist.position).normalized;
        Vector3 acrossDirection = (leftHand
            ? index.position - little.position
            : little.position - index.position).normalized;
        Vector3 palmNormal = Vector3.Cross(acrossDirection, fingerDirection).normalized;
        if (fingerDirection.sqrMagnitude < .5f || acrossDirection.sqrMagnitude < .5f ||
            palmNormal.sqrMagnitude < .5f)
            return;

        for (int finger = 0; finger < Fingers.Length; finger++)
        {
            for (int segment = 0; segment < Fingers[finger].Length; segment++)
            {
                XRHandJointID jointId = Fingers[finger][segment];
                XRHandJointID childId = FingerChildren[finger][segment];
                Transform joint = joints[jointId];
                Transform child = joints[childId];
                Vector3 boneDirectionLocal = joint.InverseTransformDirection(
                    (child.position - joint.position).normalized).normalized;
                Vector3 palmNormalLocal = joint.InverseTransformDirection(palmNormal).normalized;
                Vector3 axis = Vector3.Cross(boneDirectionLocal, palmNormalLocal).normalized;
                if (axis.sqrMagnitude > .5f)
                    bendAxes[jointId] = axis;
            }
        }
    }

    public Transform GetWristTransform()
    {
        return joints.TryGetValue(XRHandJointID.Wrist, out Transform wrist) ? wrist : null;
    }

    /// <summary>Converts the imported wrist basis to the desktop palm-contact basis.</summary>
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
        for (int finger = 0; finger < Fingers.Length; finger++)
        {
            for (int segment = 0; segment < Fingers[finger].Length; segment++)
            {
                XRHandJointID id = Fingers[finger][segment];
                if (!bendAxes.TryGetValue(id, out Vector3 axis)) continue;
                SetJointRotation(id, Quaternion.AngleAxis(
                    FlexionDegrees[finger][segment] * amount, axis));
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
