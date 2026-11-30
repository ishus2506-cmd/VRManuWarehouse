using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Hands;

/// <summary>
/// Tracks the HMD and hand anchors. When Quest hand tracking is available, renders
/// the measured XR Hands joint chain; otherwise renders articulated glove proxies
/// driven by the Touch controller grip analog value.
/// </summary>
[DisallowMultipleComponent]
public sealed class QuestTrackingRig : MonoBehaviour
{
    public Transform head;
    public Transform leftHand;
    public Transform rightHand;

    XRHandSubsystem handSubsystem;
    readonly List<XRHandSubsystem> handSubsystems = new List<XRHandSubsystem>();
    HandVisual leftVisual;
    HandVisual rightVisual;
    InputDevice leftDevice;
    InputDevice rightDevice;
    int subsystemRetryFrame;
    const float HandScale = 1f;
    public bool leftPinching { get; private set; }
    public bool rightPinching { get; private set; }

    static readonly XRHandJointID[][] FingerJointIds =
    {
        new[] { XRHandJointID.ThumbMetacarpal, XRHandJointID.ThumbProximal, XRHandJointID.ThumbDistal, XRHandJointID.ThumbTip },
        new[] { XRHandJointID.IndexMetacarpal, XRHandJointID.IndexProximal, XRHandJointID.IndexIntermediate, XRHandJointID.IndexDistal, XRHandJointID.IndexTip },
        new[] { XRHandJointID.MiddleMetacarpal, XRHandJointID.MiddleProximal, XRHandJointID.MiddleIntermediate, XRHandJointID.MiddleDistal, XRHandJointID.MiddleTip },
        new[] { XRHandJointID.RingMetacarpal, XRHandJointID.RingProximal, XRHandJointID.RingIntermediate, XRHandJointID.RingDistal, XRHandJointID.RingTip },
        new[] { XRHandJointID.LittleMetacarpal, XRHandJointID.LittleProximal, XRHandJointID.LittleIntermediate, XRHandJointID.LittleDistal, XRHandJointID.LittleTip }
    };

    sealed class HandVisual
    {
        public Transform anchor;
        public Transform trackedRoot;
        public Transform fallbackRoot;
        public Transform palm;
        public Transform[][] trackedBones;
        public Transform[][] trackedJoints;
        public Transform[] fallbackFingerRoots = new Transform[5];
        public Transform[,] fallbackMiddleJoints = new Transform[5, 2];
        public Transform[,] fallbackDistalJoints = new Transform[5, 2];
        public bool tracked;
    }

    void Awake()
    {
        PrepareAnchor(leftHand);
        PrepareAnchor(rightHand);
        leftVisual = BuildHandVisual(leftHand, true);
        rightVisual = BuildHandVisual(rightHand, false);
    }

    void OnEnable()
    {
        TryAttachHandSubsystem();
    }

    void OnDisable()
    {
        if (handSubsystem != null)
            handSubsystem.updatedHands -= OnUpdatedHands;
        handSubsystem = null;
    }

    void OnDestroy()
    {
        if (handSubsystem != null)
            handSubsystem.updatedHands -= OnUpdatedHands;
    }

    void Update()
    {
        if (handSubsystem == null && Time.frameCount >= subsystemRetryFrame)
        {
            subsystemRetryFrame = Time.frameCount + 30;
            TryAttachHandSubsystem();
        }
    }

    void LateUpdate()
    {
        UpdateNode(XRNode.Head, head);
        if (leftVisual == null || !leftVisual.tracked)
            UpdateNode(XRNode.LeftHand, leftHand, ref leftDevice);
        if (rightVisual == null || !rightVisual.tracked)
            UpdateNode(XRNode.RightHand, rightHand, ref rightDevice);
        UpdateControllerFallback(leftVisual, leftDevice);
        UpdateControllerFallback(rightVisual, rightDevice);
    }

    void TryAttachHandSubsystem()
    {
        handSubsystems.Clear();
        SubsystemManager.GetSubsystems(handSubsystems);
        for (int i = 0; i < handSubsystems.Count; i++)
        {
            XRHandSubsystem candidate = handSubsystems[i];
            if (candidate == null || !candidate.running)
                continue;
            handSubsystem = candidate;
            handSubsystem.updatedHands += OnUpdatedHands;
            return;
        }
    }

    void OnUpdatedHands(XRHandSubsystem subsystem,
        XRHandSubsystem.UpdateSuccessFlags updateSuccessFlags,
        XRHandSubsystem.UpdateType updateType)
    {
        if (updateType != XRHandSubsystem.UpdateType.BeforeRender &&
            updateType != XRHandSubsystem.UpdateType.Dynamic)
            return;

        bool leftUpdated = (updateSuccessFlags & XRHandSubsystem.UpdateSuccessFlags.LeftHandJoints) != 0;
        bool rightUpdated = (updateSuccessFlags & XRHandSubsystem.UpdateSuccessFlags.RightHandJoints) != 0;
        UpdateTrackedHand(subsystem.leftHand, leftVisual, leftUpdated, true);
        UpdateTrackedHand(subsystem.rightHand, rightVisual, rightUpdated, false);
    }

    void UpdateTrackedHand(XRHand hand, HandVisual visual, bool jointsUpdated, bool isLeft)
    {
        if (visual == null || !hand.isTracked)
        {
            if (isLeft) leftPinching = false; else rightPinching = false;
            if (visual != null)
            {
                visual.tracked = false;
                if (visual.trackedRoot != null) visual.trackedRoot.gameObject.SetActive(false);
                if (visual.fallbackRoot != null) visual.fallbackRoot.gameObject.SetActive(true);
            }
            return;
        }

        if (!hand.GetJoint(XRHandJointID.Wrist).TryGetPose(out Pose wristPose))
            return;

        visual.tracked = true;
        visual.anchor.localPosition = wristPose.position;
        visual.anchor.localRotation = wristPose.rotation;
        Pose thumbTipPose, indexTipPose;
        bool hasPinch = hand.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out thumbTipPose) &&
                        hand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out indexTipPose);
        bool pinching = hasPinch && Vector3.Distance(thumbTipPose.position, indexTipPose.position) <= 0.028f;
        if (isLeft) leftPinching = pinching; else rightPinching = pinching;
        if (visual.trackedRoot != null) visual.trackedRoot.gameObject.SetActive(true);
        if (visual.fallbackRoot != null) visual.fallbackRoot.gameObject.SetActive(false);
        Quaternion inverseWrist = Quaternion.Inverse(wristPose.rotation);
        Vector3[] palmBases = new Vector3[5];
        int palmBaseCount = 0;

        for (int finger = 0; finger < FingerJointIds.Length; finger++)
        {
            XRHandJointID[] ids = FingerJointIds[finger];
            Pose[] poses = new Pose[ids.Length];
            bool[] valid = new bool[ids.Length];
            for (int j = 0; j < ids.Length; j++)
            {
                valid[j] = hand.GetJoint(ids[j]).TryGetPose(out poses[j]);
                if (valid[j] && j == 0 && finger > 0)
                {
                    palmBases[palmBaseCount++] = inverseWrist * (poses[j].position - wristPose.position);
                }
            }

            for (int j = 0; j < ids.Length; j++)
            {
                if (visual.trackedJoints[finger][j] == null)
                    continue;
                if (valid[j])
                {
                    Vector3 local = inverseWrist * (poses[j].position - wristPose.position);
                    visual.trackedJoints[finger][j].localPosition = local;
                    visual.trackedJoints[finger][j].gameObject.SetActive(true);
                }
                else
                {
                    visual.trackedJoints[finger][j].gameObject.SetActive(false);
                }
            }

            for (int j = 0; j < ids.Length - 1; j++)
            {
                Transform bone = visual.trackedBones[finger][j];
                if (bone == null)
                    continue;
                if (valid[j] && valid[j + 1])
                    SetBoneLocal(bone,
                        inverseWrist * (poses[j].position - wristPose.position),
                        inverseWrist * (poses[j + 1].position - wristPose.position));
                else
                    bone.gameObject.SetActive(false);
            }
        }

        if (palmBaseCount > 0 && visual.palm != null)
        {
            Vector3 centre = Vector3.zero;
            for (int i = 0; i < palmBaseCount; i++) centre += palmBases[i];
            visual.palm.localPosition = centre / palmBaseCount * .48f;
        }
    }

    void UpdateControllerFallback(HandVisual visual, InputDevice device)
    {
        if (visual == null || visual.tracked || visual.fallbackRoot == null)
            return;

        bool active = device.isValid && XRSettings.isDeviceActive;
        visual.fallbackRoot.gameObject.SetActive(active);
        if (!active)
            return;

        float grip = 0f;
        if (!device.TryGetFeatureValue(CommonUsages.grip, out grip))
        {
            if (device.TryGetFeatureValue(CommonUsages.gripButton, out bool pressed))
                grip = pressed ? 1f : 0f;
        }
        ApplyFallbackCurl(visual, Mathf.Clamp01(grip));
    }

    static void ApplyFallbackCurl(HandVisual visual, float amount)
    {
        for (int finger = 0; finger < 5; finger++)
        {
            Transform root = visual.fallbackFingerRoots[finger];
            if (root == null) continue;
            float spread = finger == 0 ? -9f : finger == 4 ? 9f : 0f;
            root.localRotation = Quaternion.Euler(4f + amount * (finger == 0 ? 42f : 58f), spread, 0f);
            Transform middle = visual.fallbackMiddleJoints[finger, 0];
            Transform distal = visual.fallbackDistalJoints[finger, 0];
            if (middle != null)
                middle.localRotation = Quaternion.Euler(amount * (finger == 0 ? 22f : 48f), 0f, 0f);
            if (distal != null)
                distal.localRotation = Quaternion.Euler(amount * (finger == 0 ? 18f : 30f), 0f, 0f);
        }
    }

    HandVisual BuildHandVisual(Transform anchor, bool isLeft)
    {
        if (anchor == null) return null;
        HandVisual visual = new HandVisual { anchor = anchor };
        Material glove = MakeMaterial("Quest tracked hand glove", new Color(.12f, .14f, .15f));
        Material detail = MakeMaterial("Quest hand grip pads", new Color(.035f, .045f, .05f));

        visual.trackedRoot = new GameObject(isLeft ? "LEFT_TRACKED_HAND_SKELETON" : "RIGHT_TRACKED_HAND_SKELETON").transform;
        visual.trackedRoot.SetParent(anchor, false);
        visual.trackedRoot.localPosition = Vector3.zero;
        visual.trackedRoot.localRotation = Quaternion.identity;
        visual.trackedRoot.localScale = Vector3.one;
        visual.palm = CreatePrimitive("Tracked palm", PrimitiveType.Sphere, visual.trackedRoot, glove).transform;
        visual.palm.localScale = new Vector3(.075f, .018f, .085f);

        visual.trackedBones = new Transform[5][];
        visual.trackedJoints = new Transform[5][];
        for (int f = 0; f < 5; f++)
        {
            int count = FingerJointIds[f].Length;
            visual.trackedBones[f] = new Transform[count - 1];
            visual.trackedJoints[f] = new Transform[count];
            for (int j = 0; j < count; j++)
            {
                GameObject joint = CreatePrimitive("Joint " + f + " " + j, PrimitiveType.Sphere, visual.trackedRoot, detail);
                joint.transform.localScale = Vector3.one * (f == 0 ? .011f : .009f);
                visual.trackedJoints[f][j] = joint.transform;
                if (j < count - 1)
                {
                    GameObject bone = CreatePrimitive("Phalanx " + f + " " + j, PrimitiveType.Capsule, visual.trackedRoot, glove);
                    visual.trackedBones[f][j] = bone.transform;
                }
            }
        }

        visual.fallbackRoot = new GameObject(isLeft ? "LEFT_CONTROLLER_GLOVE" : "RIGHT_CONTROLLER_GLOVE").transform;
        visual.fallbackRoot.SetParent(anchor, false);
        visual.fallbackRoot.localPosition = new Vector3(0f, 0f, .012f);
        visual.fallbackRoot.localRotation = Quaternion.identity;
        visual.fallbackRoot.localScale = Vector3.one;
        CreatePrimitive("Controller glove palm", PrimitiveType.Sphere, visual.fallbackRoot, glove).transform.localScale =
            new Vector3(.075f, .025f, .09f);

        for (int f = 0; f < 5; f++)
        {
            float x = (f - 2) * .016f;
            float first = f == 0 ? .032f : .040f;
            float second = f == 0 ? .028f : .030f;
            float third = f == 0 ? .023f : .025f;
            Transform root = new GameObject("Finger " + f + " MCP").transform;
            root.SetParent(visual.fallbackRoot, false);
            root.localPosition = new Vector3(x, 0f, .035f);
            visual.fallbackFingerRoots[f] = root;
            CreateCapsuleBone(root, "Proximal phalanx", Vector3.zero, new Vector3(0f, 0f, first), f == 0 ? .009f : .007f, glove);
            Transform pip = new GameObject("PIP joint").transform;
            pip.SetParent(root, false);
            pip.localPosition = new Vector3(0f, 0f, first);
            visual.fallbackMiddleJoints[f, 0] = pip;
            CreateCapsuleBone(pip, "Middle phalanx", Vector3.zero, new Vector3(0f, 0f, second), .006f, glove);
            Transform dip = new GameObject("DIP joint").transform;
            dip.SetParent(pip, false);
            dip.localPosition = new Vector3(0f, 0f, second);
            visual.fallbackDistalJoints[f, 0] = dip;
            CreateCapsuleBone(dip, "Distal phalanx", Vector3.zero, new Vector3(0f, 0f, third), .005f, glove);
        }

        if (visual.trackedRoot != null) visual.trackedRoot.gameObject.SetActive(false);
        return visual;
    }

    void PrepareAnchor(Transform anchor)
    {
        if (anchor == null) return;
        anchor.localScale = Vector3.one * HandScale;
        Collider[] colliders = anchor.GetComponents<Collider>();
        foreach (Collider collider in colliders) collider.enabled = false;
        Renderer[] renderers = anchor.GetComponents<Renderer>();
        foreach (Renderer renderer in renderers) renderer.enabled = false;
    }

    void UpdateNode(XRNode node, Transform target)
    {
        if (target == null) return;
        InputDevice device = InputDevices.GetDeviceAtXRNode(node);
        UpdateNode(device, target);
    }

    void UpdateNode(XRNode node, Transform target, ref InputDevice cached)
    {
        if (!cached.isValid) cached = InputDevices.GetDeviceAtXRNode(node);
        UpdateNode(cached, target);
        if (!cached.isValid)
            cached = InputDevices.GetDeviceAtXRNode(node);
    }

    static void UpdateNode(InputDevice device, Transform target)
    {
        if (target == null || !device.isValid) return;
        if (device.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 position) &&
            device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rotation))
        {
            target.localPosition = position;
            target.localRotation = rotation;
        }
    }

    static GameObject CreatePrimitive(string name, PrimitiveType type, Transform parent, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        Collider collider = go.GetComponent<Collider>();
        if (collider != null) collider.enabled = false;
        Renderer renderer = go.GetComponent<Renderer>();
        if (renderer != null) renderer.sharedMaterial = material;
        return go;
    }

    static void CreateCapsuleBone(Transform parent, string name, Vector3 a, Vector3 b,
        float radius, Material material)
    {
        GameObject bone = CreatePrimitive(name, PrimitiveType.Capsule, parent, material);
        SetBoneLocal(bone.transform, a, b, radius);
    }

    static void SetBoneLocal(Transform bone, Vector3 a, Vector3 b, float radius = .006f)
    {
        Vector3 delta = b - a;
        float length = Mathf.Max(.001f, delta.magnitude);
        bone.gameObject.SetActive(true);
        bone.localPosition = (a + b) * .5f;
        bone.localRotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);
        bone.localScale = new Vector3(radius * 2f, length * .5f + radius, radius * 2f);
    }

    static Material MakeMaterial(string name, Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material material = new Material(shader);
        material.name = name;
        material.color = color;
        return material;
    }
}