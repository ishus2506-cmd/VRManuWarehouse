using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Hands;

/// <summary>
/// Quest glove visuals driven by XR Hands joints when available. Touch-controller
/// analogue grip/trigger drives a synthetic fallback pose when optical hand data
/// is unavailable; that fallback is not presented as measured finger kinematics.
/// </summary>
[DisallowMultipleComponent]
public sealed class XRHandFingerVisual : MonoBehaviour
{
    public XRNode handNode = XRNode.RightHand;
    public Transform trackingOrigin;
    [Range(.004f, .02f)] public float boneRadius = .008f;

    sealed class BoneLink { public XRHandJointID from, to; public Transform visual; }
    readonly List<BoneLink> bones = new List<BoneLink>();
    readonly Dictionary<XRHandJointID, Transform> jointVisuals = new Dictionary<XRHandJointID, Transform>();
    readonly Dictionary<XRHandJointID, Vector3> points = new Dictionary<XRHandJointID, Vector3>();
    readonly List<XRHandSubsystem> subsystems = new List<XRHandSubsystem>();

    XRHandSubsystem handSubsystem;
    bool handTracked;
    Quaternion trackedPalmRotation = Quaternion.identity;
    float pinchDistance = 1f, fallbackGrip, fallbackTrigger;
    Material gloveMaterial, jointMaterial;
    Transform visualRoot;

    public bool IsHandTracked { get { return handTracked; } }
    public float PinchDistance { get { return pinchDistance; } }
    public Vector3 InteractionPosition
    {
        get { return handTracked && points.TryGetValue(XRHandJointID.Palm, out Vector3 p) ? p : transform.position; }
    }
    public Quaternion InteractionRotation
    {
        get { return handTracked ? trackedPalmRotation : transform.rotation; }
    }

    static readonly XRHandJointID[][] Chains =
    {
        new[] { XRHandJointID.Palm, XRHandJointID.ThumbMetacarpal, XRHandJointID.ThumbProximal, XRHandJointID.ThumbDistal, XRHandJointID.ThumbTip },
        new[] { XRHandJointID.Palm, XRHandJointID.IndexMetacarpal, XRHandJointID.IndexProximal, XRHandJointID.IndexIntermediate, XRHandJointID.IndexDistal, XRHandJointID.IndexTip },
        new[] { XRHandJointID.Palm, XRHandJointID.MiddleMetacarpal, XRHandJointID.MiddleProximal, XRHandJointID.MiddleIntermediate, XRHandJointID.MiddleDistal, XRHandJointID.MiddleTip },
        new[] { XRHandJointID.Palm, XRHandJointID.RingMetacarpal, XRHandJointID.RingProximal, XRHandJointID.RingIntermediate, XRHandJointID.RingDistal, XRHandJointID.RingTip },
        new[] { XRHandJointID.Palm, XRHandJointID.LittleMetacarpal, XRHandJointID.LittleProximal, XRHandJointID.LittleIntermediate, XRHandJointID.LittleDistal, XRHandJointID.LittleTip }
    };

    void Awake()
    {
        if (trackingOrigin == null) trackingOrigin = transform.parent;
        GameObject visual = new GameObject("XR_HAND_VISUAL_RIG");
        visualRoot = visual.transform;
        visualRoot.SetParent(transform, false);
        Vector3 parentScale = transform.lossyScale;
        visualRoot.localScale = new Vector3(1f / Mathf.Max(.0001f, parentScale.x), 1f / Mathf.Max(.0001f, parentScale.y), 1f / Mathf.Max(.0001f, parentScale.z));
        Renderer proxy = GetComponent<Renderer>();
        if (proxy != null) proxy.enabled = false;
        gloveMaterial = MakeMaterial("OCRA Quest glove", new Color(.09f, .105f, .12f));
        jointMaterial = MakeMaterial("OCRA Quest glove joints", new Color(.16f, .18f, .19f));
        CreateVisuals();
    }

    void Update()
    {
        RefreshSubsystem();
        handTracked = TryReadHand();
        if (handTracked)
        {
            UpdateVisuals();
            UpdatePinchDistance();
        }
        else
            UpdateControllerFallback();
    }

    void RefreshSubsystem()
    {
        if (handSubsystem != null && handSubsystem.running) return;
        handSubsystem = null;
        subsystems.Clear();
        SubsystemManager.GetSubsystems(subsystems);
        for (int i = 0; i < subsystems.Count; i++)
            if (subsystems[i] != null && subsystems[i].running) { handSubsystem = subsystems[i]; break; }
    }

    bool TryReadHand()
    {
        if (handSubsystem == null || !handSubsystem.running) return false;
        Handedness side = handNode == XRNode.LeftHand ? Handedness.Left : Handedness.Right;
        if (!handSubsystem.TryGetHand(side, out XRHand hand) || !hand.isTracked) return false;

        points.Clear();
        XRHandJoint wrist = hand.GetJoint(XRHandJointID.Wrist);
        if (wrist.TryGetPose(out Pose wristPose)) points[XRHandJointID.Wrist] = ToWorld(wristPose.position);
        foreach (XRHandJointID[] chain in Chains)
        foreach (XRHandJointID id in chain)
        {
            if (points.ContainsKey(id)) continue;
            XRHandJoint joint = hand.GetJoint(id);
            if (joint.TryGetPose(out Pose pose))
            {
                points[id] = ToWorld(pose.position);
                if (id == XRHandJointID.Palm)
                    trackedPalmRotation = trackingOrigin != null
                        ? trackingOrigin.rotation * pose.rotation
                        : pose.rotation;
            }
        }
        return points.ContainsKey(XRHandJointID.Palm);
    }

    Vector3 ToWorld(Vector3 position)
    {
        return trackingOrigin != null ? trackingOrigin.TransformPoint(position) : position;
    }

    void CreateVisuals()
    {
        CreateJoint(XRHandJointID.Wrist, .018f);
        CreateJoint(XRHandJointID.Palm, .030f);
        AddBone(XRHandJointID.Wrist, XRHandJointID.Palm);
        foreach (XRHandJointID[] chain in Chains)
        for (int i = 0; i < chain.Length; i++)
        {
            if (!jointVisuals.ContainsKey(chain[i]))
                CreateJoint(chain[i], i == chain.Length - 1 ? .007f : .009f);
            if (i > 0) AddBone(chain[i - 1], chain[i]);
        }
    }

    void CreateJoint(XRHandJointID id, float radius)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "HandJoint_" + id;
        go.transform.SetParent(visualRoot, false);
        go.transform.localScale = Vector3.one * radius * 2f;
        Collider c = go.GetComponent<Collider>(); if (c != null) Destroy(c);
        Renderer r = go.GetComponent<Renderer>(); if (r != null && jointMaterial != null) r.sharedMaterial = jointMaterial;
        jointVisuals[id] = go.transform;
    }

    void AddBone(XRHandJointID from, XRHandJointID to)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        go.name = "HandBone_" + from + "_to_" + to;
        go.transform.SetParent(visualRoot, false);
        Collider c = go.GetComponent<Collider>(); if (c != null) Destroy(c);
        Renderer r = go.GetComponent<Renderer>(); if (r != null && gloveMaterial != null) r.sharedMaterial = gloveMaterial;
        bones.Add(new BoneLink { from = from, to = to, visual = go.transform });
    }

    void UpdatePinchDistance()
    {
        if (points.TryGetValue(XRHandJointID.ThumbTip, out Vector3 thumb) &&
            points.TryGetValue(XRHandJointID.IndexTip, out Vector3 index))
            pinchDistance = Vector3.Distance(thumb, index);
        else
            pinchDistance = 1f;
    }

    void UpdateControllerFallback()
    {
        InputDevice device = InputDevices.GetDeviceAtXRNode(handNode);
        float grip = 0f, trigger = 0f;
        bool gripButton = false;
        if (device.isValid)
        {
            device.TryGetFeatureValue(CommonUsages.grip, out grip);
            device.TryGetFeatureValue(CommonUsages.trigger, out trigger);
            device.TryGetFeatureValue(CommonUsages.gripButton, out gripButton);
        }
        fallbackGrip = Mathf.MoveTowards(fallbackGrip, Mathf.Max(grip, gripButton ? 1f : 0f), Time.deltaTime * 12f);
        fallbackTrigger = Mathf.MoveTowards(fallbackTrigger, trigger, Time.deltaTime * 12f);

        points.Clear();
        points[XRHandJointID.Wrist] = transform.position + transform.rotation * new Vector3(0f, -.012f, -.018f);
        points[XRHandJointID.Palm] = transform.position + transform.rotation * new Vector3(0f, 0f, .018f);
        float[] fingerX = { -.030f, -.010f, .010f, .030f };
        XRHandJointID[][] ids =
        {
            null,
            new[] { XRHandJointID.IndexMetacarpal, XRHandJointID.IndexProximal, XRHandJointID.IndexIntermediate, XRHandJointID.IndexDistal, XRHandJointID.IndexTip },
            new[] { XRHandJointID.MiddleMetacarpal, XRHandJointID.MiddleProximal, XRHandJointID.MiddleIntermediate, XRHandJointID.MiddleDistal, XRHandJointID.MiddleTip },
            new[] { XRHandJointID.RingMetacarpal, XRHandJointID.RingProximal, XRHandJointID.RingIntermediate, XRHandJointID.RingDistal, XRHandJointID.RingTip },
            new[] { XRHandJointID.LittleMetacarpal, XRHandJointID.LittleProximal, XRHandJointID.LittleIntermediate, XRHandJointID.LittleDistal, XRHandJointID.LittleTip }
        };
        for (int finger = 1; finger < 5; finger++)
        {
            float curl = Mathf.Clamp01(fallbackGrip + (finger == 1 ? fallbackTrigger * .55f : 0f));
            float[] lengths = { .035f, .030f, .024f, .020f };
            float[] flex = { 36f, 62f, 48f, 30f };
            float angle = 0f;
            Vector3 p = new Vector3(fingerX[finger - 1], 0f, .038f);
            points[ids[finger][0]] = transform.position + transform.rotation * p;
            for (int segment = 0; segment < lengths.Length; segment++)
            {
                angle += curl * flex[segment];
                p += (Quaternion.Euler(angle, 0f, 0f) * Vector3.forward) * lengths[segment];
                points[ids[finger][segment + 1]] = transform.TransformPoint(p);
            }
        }

        float thumbCurl = Mathf.Clamp01(fallbackGrip + fallbackTrigger);
        Vector3 thumbPoint = new Vector3(handNode == XRNode.LeftHand ? -.034f : .034f, 0f, .012f);
        points[XRHandJointID.ThumbMetacarpal] = transform.TransformPoint(thumbPoint);
        thumbPoint += (handNode == XRNode.LeftHand ? Vector3.right : Vector3.left) * .020f + Vector3.forward * .020f;
        thumbPoint += Quaternion.AngleAxis(thumbCurl * 48f, Vector3.up) * Vector3.forward * .012f;
        points[XRHandJointID.ThumbProximal] = transform.TransformPoint(thumbPoint);
        thumbPoint += Quaternion.AngleAxis(thumbCurl * 65f, Vector3.up) * Vector3.forward * .025f;
        points[XRHandJointID.ThumbDistal] = transform.TransformPoint(thumbPoint);
        points[XRHandJointID.ThumbTip] = transform.TransformPoint(thumbPoint + Vector3.forward * .014f);
        UpdateVisuals();
        UpdatePinchDistance();
    }

    void UpdateVisuals()
    {
        foreach (KeyValuePair<XRHandJointID, Transform> joint in jointVisuals)
        {
            if (points.TryGetValue(joint.Key, out Vector3 p))
            { joint.Value.position = p; joint.Value.gameObject.SetActive(true); }
            else joint.Value.gameObject.SetActive(false);
        }
        foreach (BoneLink bone in bones)
        {
            if (!points.TryGetValue(bone.from, out Vector3 a) || !points.TryGetValue(bone.to, out Vector3 b))
            { bone.visual.gameObject.SetActive(false); continue; }
            Vector3 delta = b - a;
            float length = delta.magnitude;
            if (length < .0005f) { bone.visual.gameObject.SetActive(false); continue; }
            bone.visual.gameObject.SetActive(true);
            bone.visual.position = (a + b) * .5f;
            bone.visual.rotation = Quaternion.FromToRotation(Vector3.up, delta / length);
            float radius = Mathf.Max(.004f, boneRadius);
            bone.visual.localScale = new Vector3(radius * 2f, length * .5f, radius * 2f);
        }
    }

    static Material MakeMaterial(string name, Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        return shader != null ? new Material(shader) { name = name, color = color } : null;
    }
}
