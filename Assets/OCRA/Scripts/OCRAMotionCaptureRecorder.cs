using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Vendor-neutral motion capture recorder for the OCRA warehouse study.
/// Assign transforms driven by the OptiTrack Motive/NatNet skeleton (or another
/// lab tracking provider). This component records measured kinematics; it does
/// not calculate or claim a validated OCRA score.
/// </summary>
public sealed class OCRAMotionCaptureRecorder : MonoBehaviour
{
    [Header("Trial metadata")]
    public string participantCode = "P01";
    public string layoutId = "A";
    public string taskId = "Packing";
    public string trialId = "TRIAL_001";
    [Min(0f)] public float boxMassKg = 5f;

    [Header("Tracking coordinate frame")]
    [Tooltip("Assign the calibrated Motive/Unity tracking origin. If empty, positions are recorded in Unity world coordinates.")]
    public Transform calibrationOrigin;
    [Tooltip("Set to 1 when Motive is already mapped to metres. Use a conversion only if your provider outputs another unit.")]
    [Min(0.0001f)] public float metresPerUnityUnit = 1f;

    [Header("Tracked skeleton transforms - map these to the Motive skeleton")]
    public Transform pelvis;
    public Transform chest;
    public Transform neck;
    public Transform head;
    public Transform leftShoulder;
    public Transform leftElbow;
    public Transform leftWrist;
    public Transform leftHand;
    public Transform rightShoulder;
    public Transform rightElbow;
    public Transform rightWrist;
    public Transform rightHand;

    [Header("Capture")]
    [Range(10f, 120f)] public float sampleRateHz = 60f;
    public bool captureOnPlay;
    public bool isCapturing;

    private StreamWriter writer;
    private string currentFilePath;
    private float nextSampleTime;
    private float trialStartRealtime;
    private int sampleIndex;
    private bool warnedMissingCore;

    public string CurrentFilePath { get { return currentFilePath; } }
    public int SamplesWritten { get { return sampleIndex; } }

    private void Start()
    {
        if (captureOnPlay) BeginTrial();
    }

    private void Update()
    {
        if (!isCapturing || writer == null) return;
        if (Time.unscaledTime < nextSampleTime) return;

        float interval = 1f / Mathf.Max(10f, sampleRateHz);
        nextSampleTime = Time.unscaledTime + interval;
        WriteSample();
    }

    /// <summary>Start a new CSV trial. Call from a UI button or inspector event.</summary>
    public void BeginTrial()
    {
        EndTrial();

        if (string.IsNullOrWhiteSpace(trialId))
            trialId = "TRIAL_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);

        string folder = Path.Combine(Application.persistentDataPath, "OCRA_MotionCapture");
        Directory.CreateDirectory(folder);
        string safeTrial = MakeSafeFilePart(trialId);
        string fileName = safeTrial + "_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".csv";
        currentFilePath = Path.Combine(folder, fileName);

        writer = new StreamWriter(currentFilePath, false, new UTF8Encoding(false));
        writer.WriteLine("utc_timestamp,elapsed_s,participant_code,trial_id,layout_id,task_id,box_mass_kg,sample_index,tracking_valid," +
            "pelvis_x_m,pelvis_y_m,pelvis_z_m,chest_x_m,chest_y_m,chest_z_m,neck_x_m,neck_y_m,neck_z_m,head_x_m,head_y_m,head_z_m," +
            "left_shoulder_x_m,left_shoulder_y_m,left_shoulder_z_m,left_elbow_x_m,left_elbow_y_m,left_elbow_z_m,left_wrist_x_m,left_wrist_y_m,left_wrist_z_m,left_hand_x_m,left_hand_y_m,left_hand_z_m," +
            "right_shoulder_x_m,right_shoulder_y_m,right_shoulder_z_m,right_elbow_x_m,right_elbow_y_m,right_elbow_z_m,right_wrist_x_m,right_wrist_y_m,right_wrist_z_m,right_hand_x_m,right_hand_y_m,right_hand_z_m," +
            "trunk_inclination_deg,neck_inclination_deg,left_elbow_flexion_deg,right_elbow_flexion_deg,left_shoulder_angle_deg,right_shoulder_angle_deg,left_wrist_angle_deg,right_wrist_angle_deg");

        sampleIndex = 0;
        trialStartRealtime = Time.realtimeSinceStartup;
        nextSampleTime = Time.unscaledTime;
        warnedMissingCore = false;
        isCapturing = true;
        Debug.Log("OCRA motion capture started. CSV: " + currentFilePath, this);
    }

    /// <summary>Stop capture and flush the trial file.</summary>
    public void EndTrial()
    {
        isCapturing = false;
        if (writer != null)
        {
            writer.Flush();
            writer.Dispose();
            writer = null;
            Debug.Log("OCRA motion capture saved: " + currentFilePath + " (" + sampleIndex + " samples)", this);
        }
    }

    /// <summary>Update metadata between trials without changing the scene.</summary>
    public void SetTrialContext(string newTrialId, string newLayoutId, string newTaskId, float massKg)
    {
        trialId = newTrialId;
        layoutId = newLayoutId;
        taskId = newTaskId;
        boxMassKg = Mathf.Max(0f, massKg);
    }

    [ContextMenu("Begin OCRA Motion Trial")]
    private void BeginTrialFromInspector() { BeginTrial(); }

    [ContextMenu("End OCRA Motion Trial")]
    private void EndTrialFromInspector() { EndTrial(); }

    private void WriteSample()
    {
        bool coreValid = pelvis != null && chest != null && leftShoulder != null &&
                         leftElbow != null && leftWrist != null && rightShoulder != null &&
                         rightElbow != null && rightWrist != null;

        if (!coreValid && !warnedMissingCore)
        {
            Debug.LogWarning("OCRA motion capture is missing one or more core skeleton transforms. Missing values will be -1; map the Motive skeleton before collecting study trials.", this);
            warnedMissingCore = true;
        }

        float trunk = SignedSagittalInclination(pelvis, chest);
        float neckAngle = SignedSagittalInclination(chest, neck);
        float leftElbowAngle = JointAngle(leftShoulder, leftElbow, leftWrist);
        float rightElbowAngle = JointAngle(rightShoulder, rightElbow, rightWrist);
        float leftShoulderAngle = JointAngle(chest, leftShoulder, leftElbow);
        float rightShoulderAngle = JointAngle(chest, rightShoulder, rightElbow);
        float leftWristAngle = JointAngle(leftElbow, leftWrist, leftHand);
        float rightWristAngle = JointAngle(rightElbow, rightWrist, rightHand);

        StringBuilder line = new StringBuilder(1024);
        Add(line, DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));
        Add(line, (Time.realtimeSinceStartup - trialStartRealtime).ToString("F4", CultureInfo.InvariantCulture));
        Add(line, Csv(participantCode));
        Add(line, Csv(trialId));
        Add(line, Csv(layoutId));
        Add(line, Csv(taskId));
        Add(line, boxMassKg.ToString("F3", CultureInfo.InvariantCulture));
        Add(line, sampleIndex.ToString(CultureInfo.InvariantCulture));
        Add(line, coreValid ? "1" : "0");

        AddPosition(line, pelvis);
        AddPosition(line, chest);
        AddPosition(line, neck);
        AddPosition(line, head);
        AddPosition(line, leftShoulder);
        AddPosition(line, leftElbow);
        AddPosition(line, leftWrist);
        AddPosition(line, leftHand);
        AddPosition(line, rightShoulder);
        AddPosition(line, rightElbow);
        AddPosition(line, rightWrist);
        AddPosition(line, rightHand);

        Add(line, F(trunk));
        Add(line, F(neckAngle));
        Add(line, F(leftElbowAngle));
        Add(line, F(rightElbowAngle));
        Add(line, F(leftShoulderAngle));
        Add(line, F(rightShoulderAngle));
        Add(line, F(leftWristAngle));
        line.Append(F(rightWristAngle));

        writer.WriteLine(line.ToString());
        sampleIndex++;
        if (sampleIndex % Mathf.Max(1, Mathf.RoundToInt(sampleRateHz)) == 0)
            writer.Flush();
    }

    private void AddPosition(StringBuilder line, Transform t)
    {
        if (t == null)
        {
            Add(line, "-1"); Add(line, "-1"); Add(line, "-1");
            return;
        }

        Vector3 p = calibrationOrigin != null
            ? calibrationOrigin.InverseTransformPoint(t.position)
            : t.position;
        p *= metresPerUnityUnit;
        Add(line, p.x.ToString("F4", CultureInfo.InvariantCulture));
        Add(line, p.y.ToString("F4", CultureInfo.InvariantCulture));
        Add(line, p.z.ToString("F4", CultureInfo.InvariantCulture));
    }

    // Signed sagittal-plane inclination relative to vertical. Positive sign
    // follows the calibrated +Z direction; preserve raw joint positions too.
    private float SignedSagittalInclination(Transform lower, Transform upper)
    {
        if (lower == null || upper == null) return -1f;
        Vector3 delta = ToCalibrationVector(upper.position - lower.position);
        if (delta.sqrMagnitude < 0.000001f) return -1f;
        return Mathf.Atan2(delta.z, delta.y) * Mathf.Rad2Deg;
    }

    private Vector3 ToCalibrationVector(Vector3 worldVector)
    {
        return calibrationOrigin != null
            ? calibrationOrigin.InverseTransformDirection(worldVector)
            : worldVector;
    }

    private static float JointAngle(Transform a, Transform b, Transform c)
    {
        if (a == null || b == null || c == null) return -1f;
        return Vector3.Angle(a.position - b.position, c.position - b.position);
    }

    private static string F(float value)
    {
        return value < 0f ? "-1" : value.ToString("F2", CultureInfo.InvariantCulture);
    }

    private static void Add(StringBuilder builder, string value)
    {
        if (builder.Length > 0) builder.Append(',');
        builder.Append(value);
    }

    private static string Csv(string value)
    {
        if (value == null) return "";
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    private static string MakeSafeFilePart(string value)
    {
        if (string.IsNullOrEmpty(value)) return "trial";
        foreach (char c in Path.GetInvalidFileNameChars())
            value = value.Replace(c, '_');
        return value.Replace(' ', '_');
    }

    private void OnApplicationQuit() { EndTrial(); }
    private void OnDestroy() { EndTrial(); }
}
