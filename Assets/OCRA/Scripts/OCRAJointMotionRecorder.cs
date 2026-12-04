using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.XR.Hands;

/// <summary>
/// Records timestamped upper-limb motion observations for the returns task.
/// Quest hand joints are sampled from XR Hands when tracked. Optional shoulder,
/// elbow and wrist transforms can be assigned from the laboratory mocap rig.
/// Raw observations are exported; this component does NOT calculate an OCRA score.
/// </summary>
[DisallowMultipleComponent]
public sealed class OCRAJointMotionRecorder : MonoBehaviour
{
    [Header("Tracking frame")]
    public Transform trackingOrigin;
    public Transform headOrTrunk;
    public Transform leftHandAnchor;
    public Transform rightHandAnchor;

    [Header("Optional laboratory motion-capture joints")]
    public Transform leftShoulder;
    public Transform leftElbow;
    public Transform leftWrist;
    public Transform rightShoulder;
    public Transform rightElbow;
    public Transform rightWrist;

    [Header("Sampling")]
    [Range(1, 120)] public int samplesPerSecond = 30;
    public bool recordWhenNoXRHandSkeleton = true;

    readonly List<XRHandSubsystem> subsystems = new List<XRHandSubsystem>();
    XRHandSubsystem activeSubsystem;
    StreamWriter writer;
    string outputPath;
    float nextSampleTime;
    int sampleIndex;
    float flushAt;

    static readonly XRHandJointID[] FingerJoints =
    {
        XRHandJointID.ThumbTip,
        XRHandJointID.IndexProximal, XRHandJointID.IndexIntermediate, XRHandJointID.IndexDistal, XRHandJointID.IndexTip,
        XRHandJointID.MiddleProximal, XRHandJointID.MiddleIntermediate, XRHandJointID.MiddleDistal, XRHandJointID.MiddleTip,
        XRHandJointID.RingProximal, XRHandJointID.RingIntermediate, XRHandJointID.RingDistal, XRHandJointID.RingTip,
        XRHandJointID.LittleProximal, XRHandJointID.LittleIntermediate, XRHandJointID.LittleDistal, XRHandJointID.LittleTip
    };

    void Awake()
    {
        string folder = Path.Combine(Application.persistentDataPath, "OCRA_Motion");
        Directory.CreateDirectory(folder);
        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
        outputPath = Path.Combine(folder, "OCRA_JointMotion_" + stamp + ".csv");
        writer = new StreamWriter(outputPath, false);
        writer.WriteLine("sample,elapsed_s,frame,source,left_hand_tracked,right_hand_tracked,joint,x,y,z,rot_x,rot_y,rot_z,rot_w,angle_deg");
        nextSampleTime = Time.realtimeSinceStartup;
        flushAt = Time.realtimeSinceStartup + 2f;
    }

    public void Configure(Transform origin, Transform trunk, Transform leftAnchor, Transform rightAnchor)
    {
        trackingOrigin = origin;
        headOrTrunk = trunk;
        leftHandAnchor = leftAnchor;
        rightHandAnchor = rightAnchor;
    }

    void Update()
    {
        float now = Time.realtimeSinceStartup;
        if (writer == null || now < nextSampleTime) return;
        nextSampleTime = now + 1f / Mathf.Max(1, samplesPerSecond);
        sampleIndex++;

        XRHand left = default;
        XRHand right = default;
        bool leftTracked = false;
        bool rightTracked = false;
        GetTrackedHands(out left, out leftTracked, out right, out rightTracked);

        string source = leftTracked || rightTracked ? "XR_HANDS" : "TRANSFORM_FALLBACK";
        if (!leftTracked && !rightTracked && !recordWhenNoXRHandSkeleton) return;

        if (headOrTrunk != null) WriteTransform("trunk_head_proxy", headOrTrunk, -1f, source, leftTracked, rightTracked);
        WriteBodySide("left", leftShoulder, leftElbow, leftWrist, source, leftTracked, rightTracked);
        WriteBodySide("right", rightShoulder, rightElbow, rightWrist, source, leftTracked, rightTracked);

        if (leftTracked) WriteHand("left", left, source, leftTracked, rightTracked);
        else if (leftHandAnchor != null) WriteTransform("left_hand_anchor", leftHandAnchor, -1f, source, leftTracked, rightTracked);

        if (rightTracked) WriteHand("right", right, source, leftTracked, rightTracked);
        else if (rightHandAnchor != null) WriteTransform("right_hand_anchor", rightHandAnchor, -1f, source, leftTracked, rightTracked);

        if (now >= flushAt)
        {
            writer.Flush();
            flushAt = now + 2f;
        }
    }

    void GetTrackedHands(out XRHand left, out bool leftTracked, out XRHand right, out bool rightTracked)
    {
        left = default;
        right = default;
        leftTracked = false;
        rightTracked = false;

        if (activeSubsystem == null || !activeSubsystem.running)
        {
            activeSubsystem = null;
            subsystems.Clear();
            SubsystemManager.GetSubsystems(subsystems);
            for (int i = 0; i < subsystems.Count; i++)
            {
                if (subsystems[i] != null && subsystems[i].running)
                {
                    activeSubsystem = subsystems[i];
                    break;
                }
            }
        }

        if (activeSubsystem == null) return;
        left = activeSubsystem.leftHand;
        right = activeSubsystem.rightHand;
        leftTracked = left.isTracked;
        rightTracked = right.isTracked;
    }

    void WriteBodySide(string side, Transform shoulder, Transform elbow, Transform wrist,
        string source, bool leftTracked, bool rightTracked)
    {
        if (shoulder != null) WriteTransform(side + "_shoulder", shoulder, -1f, source, leftTracked, rightTracked);
        if (elbow != null) WriteTransform(side + "_elbow", elbow, -1f, source, leftTracked, rightTracked);
        if (wrist != null) WriteTransform(side + "_wrist", wrist, -1f, source, leftTracked, rightTracked);

        if (shoulder != null && elbow != null && wrist != null)
        {
            Vector3 upper = (shoulder.position - elbow.position).normalized;
            Vector3 forearm = (wrist.position - elbow.position).normalized;
            float elbowFlexion = Vector3.Angle(upper, forearm);
            WriteAngle(side + "_elbow_included_angle", elbowFlexion, source, leftTracked, rightTracked);
        }

        if (headOrTrunk != null && shoulder != null && elbow != null)
        {
            Vector3 trunkDown = -headOrTrunk.up;
            Vector3 upperArm = (elbow.position - shoulder.position).normalized;
            float shoulderElevationProxy = Vector3.Angle(trunkDown, upperArm);
            WriteAngle(side + "_shoulder_elevation_proxy", shoulderElevationProxy, source, leftTracked, rightTracked);
        }
    }

    void WriteHand(string side, XRHand hand, string source, bool leftTracked, bool rightTracked)
    {
        for (int i = 0; i < FingerJoints.Length; i++)
        {
            XRHandJoint joint = hand.GetJoint(FingerJoints[i]);
            if (!joint.TryGetPose(out Pose pose)) continue;
            Vector3 worldPosition = trackingOrigin != null ? trackingOrigin.TransformPoint(pose.position) : pose.position;
            Quaternion worldRotation = trackingOrigin != null ? trackingOrigin.rotation * pose.rotation : pose.rotation;
            WritePose(side + "_" + FingerJoints[i], worldPosition, worldRotation, -1f, source, leftTracked, rightTracked);
        }

        WriteFingerAngle(side, hand, XRHandJointID.IndexProximal, XRHandJointID.IndexIntermediate, XRHandJointID.IndexDistal, XRHandJointID.IndexTip, source, leftTracked, rightTracked);
        WriteFingerAngle(side, hand, XRHandJointID.MiddleProximal, XRHandJointID.MiddleIntermediate, XRHandJointID.MiddleDistal, XRHandJointID.MiddleTip, source, leftTracked, rightTracked);
        WriteFingerAngle(side, hand, XRHandJointID.RingProximal, XRHandJointID.RingIntermediate, XRHandJointID.RingDistal, XRHandJointID.RingTip, source, leftTracked, rightTracked);
        WriteFingerAngle(side, hand, XRHandJointID.LittleProximal, XRHandJointID.LittleIntermediate, XRHandJointID.LittleDistal, XRHandJointID.LittleTip, source, leftTracked, rightTracked);
    }

    void WriteFingerAngle(string side, XRHand hand, XRHandJointID proximalId,
        XRHandJointID intermediateId, XRHandJointID distalId, XRHandJointID tipId,
        string source, bool leftTracked, bool rightTracked)
    {
        if (!hand.GetJoint(proximalId).TryGetPose(out Pose proximal) ||
            !hand.GetJoint(intermediateId).TryGetPose(out Pose intermediate) ||
            !hand.GetJoint(distalId).TryGetPose(out Pose distal) ||
            !hand.GetJoint(tipId).TryGetPose(out Pose tip)) return;

        Vector3 p = trackingOrigin != null ? trackingOrigin.TransformPoint(proximal.position) : proximal.position;
        Vector3 m = trackingOrigin != null ? trackingOrigin.TransformPoint(intermediate.position) : intermediate.position;
        Vector3 d = trackingOrigin != null ? trackingOrigin.TransformPoint(distal.position) : distal.position;
        Vector3 t = trackingOrigin != null ? trackingOrigin.TransformPoint(tip.position) : tip.position;

        float pip = 180f - Vector3.Angle((p - m).normalized, (d - m).normalized);
        float dip = 180f - Vector3.Angle((m - d).normalized, (t - d).normalized);
        WriteAngle(side + "_" + proximalId + "_flexion_proxy", pip, source, leftTracked, rightTracked);
        WriteAngle(side + "_" + distalId + "_flexion_proxy", dip, source, leftTracked, rightTracked);
    }

    void WriteTransform(string joint, Transform value, float angle,
        string source, bool leftTracked, bool rightTracked)
    {
        if (value == null) return;
        WritePose(joint, value.position, value.rotation, angle, source, leftTracked, rightTracked);
    }

    void WriteAngle(string joint, float angle, string source, bool leftTracked, bool rightTracked)
    {
        WritePose(joint, Vector3.zero, Quaternion.identity, angle, source, leftTracked, rightTracked);
    }

    void WritePose(string joint, Vector3 p, Quaternion q, float angle,
        string source, bool leftTracked, bool rightTracked)
    {
        if (writer == null) return;
        writer.Write(sampleIndex.ToString(CultureInfo.InvariantCulture)); writer.Write(',');
        writer.Write((Time.realtimeSinceStartup).ToString("F4", CultureInfo.InvariantCulture)); writer.Write(',');
        writer.Write(Time.frameCount.ToString(CultureInfo.InvariantCulture)); writer.Write(',');
        writer.Write(source); writer.Write(',');
        writer.Write(leftTracked ? "1" : "0"); writer.Write(',');
        writer.Write(rightTracked ? "1" : "0"); writer.Write(',');
        writer.Write(joint); writer.Write(',');
        writer.Write(p.x.ToString("F5", CultureInfo.InvariantCulture)); writer.Write(',');
        writer.Write(p.y.ToString("F5", CultureInfo.InvariantCulture)); writer.Write(',');
        writer.Write(p.z.ToString("F5", CultureInfo.InvariantCulture)); writer.Write(',');
        writer.Write(q.x.ToString("F5", CultureInfo.InvariantCulture)); writer.Write(',');
        writer.Write(q.y.ToString("F5", CultureInfo.InvariantCulture)); writer.Write(',');
        writer.Write(q.z.ToString("F5", CultureInfo.InvariantCulture)); writer.Write(',');
        writer.Write(q.w.ToString("F5", CultureInfo.InvariantCulture)); writer.Write(',');
        writer.WriteLine(angle.ToString("F3", CultureInfo.InvariantCulture));
    }

    void OnDisable()
    {
        if (writer == null) return;
        writer.Flush();
        writer.Dispose();
        writer = null;
    }

    public string GetOutputPath() { return outputPath; }
}
