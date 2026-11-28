using UnityEngine;

/// <summary>
/// Simple articulated pose for the tracked XR glove proxy.
/// Fingers flex together on controller grip and reopen on release.
/// </summary>
[DisallowMultipleComponent]
public sealed class OCRAHandPose : MonoBehaviour
{
    public Transform[] fingerJoints;
    public Transform[] thumbJoints;
    [Range(5f,65f)] public float fingerCurlDegrees = 34f;
    [Range(5f,55f)] public float thumbCurlDegrees = 24f;
    public float poseSpeed = 14f;

    Quaternion[] fingerRest;
    Quaternion[] thumbRest;
    bool gripping;

    void Awake()
    {
        CacheRestPoses();
    }

    void CacheRestPoses()
    {
        // The builder assigns finger arrays immediately after AddComponent(), so
        // the first Awake can run before those arrays are supplied. Re-cache once
        // they become available rather than freezing an empty pose.
        if(fingerJoints!=null && (fingerRest==null || fingerRest.Length!=fingerJoints.Length))
            fingerRest=CacheRest(fingerJoints);
        if(thumbJoints!=null && (thumbRest==null || thumbRest.Length!=thumbJoints.Length))
            thumbRest=CacheRest(thumbJoints);
    }

    public void SetGripping(bool value)
    {
        gripping = value;
    }

    void LateUpdate()
    {
        CacheRestPoses();
        ApplyPose(fingerJoints, fingerRest, gripping ? fingerCurlDegrees : 0f);
        ApplyPose(thumbJoints, thumbRest, gripping ? thumbCurlDegrees : 0f);
    }

    static Quaternion[] CacheRest(Transform[] joints)
    {
        if (joints == null) return new Quaternion[0];
        Quaternion[] rest = new Quaternion[joints.Length];
        for (int i=0;i<joints.Length;i++)
            rest[i] = joints[i] != null ? joints[i].localRotation : Quaternion.identity;
        return rest;
    }

    void ApplyPose(Transform[] joints, Quaternion[] rest, float degrees)
    {
        if (joints == null || rest == null) return;
        int count = Mathf.Min(joints.Length, rest.Length);
        for (int i=0;i<count;i++)
        {
            if (joints[i] == null) continue;
            Quaternion target = rest[i] * Quaternion.Euler(degrees,0f,0f);
            joints[i].localRotation = Quaternion.Slerp(joints[i].localRotation,target,
                Time.deltaTime * poseSpeed);
        }
    }
}
