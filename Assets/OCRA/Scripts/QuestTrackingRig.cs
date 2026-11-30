using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Hands;
using System.Collections.Generic;

/// <summary>
/// Maps Quest tracking-space device poses into the worker rig.
/// Hand anchors must remain unit scale: OpenXR devicePosition values are
/// already expressed in metres and must not be multiplied by the old 0.09
/// controller-mesh scale stored in the scene.
/// </summary>
[DefaultExecutionOrder(-100)]
public sealed class QuestTrackingRig : MonoBehaviour
{
    // Cached XR Hands subsystem used when Quest is running without controllers.
    readonly List<XRHandSubsystem> handSubsystems = new List<XRHandSubsystem>();
    XRHandSubsystem cachedHandSubsystem;

    public Transform head;
    public Transform leftHand;
    public Transform rightHand;

    [System.NonSerialized] public bool headTracked;
    [System.NonSerialized] public bool leftHandTracked;
    [System.NonSerialized] public bool rightHandTracked;

    void Awake()
    {
        NormalizeHandAnchors();
    }

    void OnEnable()
    {
        NormalizeHandAnchors();
    }

    /// <summary>
    /// The two scene hand anchors inherited a 0.09 scale from old controller
    /// proxy meshes. Those meshes are hidden; the anchor transforms now carry
    /// tracking poses only and must be unit scale for metre-accurate tracking.
    /// </summary>
    public void NormalizeHandAnchors()
    {
        if (leftHand != null) leftHand.localScale = Vector3.one;
        if (rightHand != null) rightHand.localScale = Vector3.one;
    }

    // Device and hand-root poses must be current before the worker controller's
    // Update reads them for contact-based grabbing and held-object motion.
    void Update()
    {
        headTracked = UpdateNode(XRNode.Head, head, false);
        leftHandTracked = UpdateNode(XRNode.LeftHand, leftHand, true);
        rightHandTracked = UpdateNode(XRNode.RightHand, rightHand, false);
    }

    bool UpdateNode(XRNode node, Transform target, bool left)
    {
        if (target == null) return false;

        InputDevice device = InputDevices.GetDeviceAtXRNode(node);
        if (device.isValid &&
            device.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 position) &&
            device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rotation))
        {
            target.localPosition = position;
            target.localRotation = rotation;
            return true;
        }

        // Hand-tracking-only Quest sessions may not expose controller InputDevices.
        // Fall back to the XR Hands subsystem root pose so grab-distance checks,
        // forearm placement and the worker's tracked wrist anchors remain valid.
        if (node == XRNode.Head) return false;
        if (cachedHandSubsystem == null || !cachedHandSubsystem.running)
        {
            cachedHandSubsystem = null;
            handSubsystems.Clear();
            SubsystemManager.GetSubsystems(handSubsystems);
            foreach (XRHandSubsystem subsystem in handSubsystems)
            {
                if (subsystem != null && subsystem.running)
                {
                    cachedHandSubsystem = subsystem;
                    break;
                }
            }
        }
        if (cachedHandSubsystem == null) return false;
        XRHand hand = left ? cachedHandSubsystem.leftHand : cachedHandSubsystem.rightHand;
        if (!hand.isTracked) return false;
        Pose pose = hand.rootPose;
        target.localPosition = pose.position;
        target.localRotation = pose.rotation;
        return true;
    }
}
