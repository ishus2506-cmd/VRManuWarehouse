using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Maps Quest tracking-space device poses into the worker rig.
/// Hand anchors must remain unit scale: OpenXR devicePosition values are
/// already expressed in metres and must not be multiplied by the old 0.09
/// controller-mesh scale stored in the scene.
/// </summary>
[DefaultExecutionOrder(-100)]
public sealed class QuestTrackingRig : MonoBehaviour
{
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

    void LateUpdate()
    {
        headTracked = UpdateNode(XRNode.Head, head);
        leftHandTracked = UpdateNode(XRNode.LeftHand, leftHand);
        rightHandTracked = UpdateNode(XRNode.RightHand, rightHand);
    }

    static bool UpdateNode(XRNode node, Transform target)
    {
        if (target == null) return false;

        InputDevice device = InputDevices.GetDeviceAtXRNode(node);
        if (!device.isValid ||
            !device.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 position) ||
            !device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rotation))
            return false;

        target.localPosition = position;
        target.localRotation = rotation;
        return true;
    }
}
