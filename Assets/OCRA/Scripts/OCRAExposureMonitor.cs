using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[Serializable]
public class OCRAExposureSample
{
    public float elapsedSeconds;
    public float leftHandHeight;
    public float rightHandHeight;
    public float leftReachFromHead;
    public float rightReachFromHead;
}

public class OCRAExposureMonitor : MonoBehaviour
{
    [Header("Tracked references")]
    public Transform headOrUpperTrunkProxy;
    public Transform leftHand;
    public Transform rightHand;
    public OCRAActionRecorder actionRecorder;

    [Header("Manual OCRA assessment inputs — enter from task observation")]
    [Range(0,10)] public int perceivedForceRating = 0;
    [Min(0)] public float taskDurationMinutes = 0;
    [Min(0)] public float recoveryMinutesPerHour = 0;
    [Min(0)] public float cyclesPerMinuteObserved = 0;
    [TextArea] public string postureObservation = "Record shoulder, elbow, wrist and trunk posture from calibrated motion capture/video.";

    [Header("Sampling")]
    [Range(1,30)] public int samplesPerSecond = 10;
    public List<OCRAExposureSample> samples = new List<OCRAExposureSample>();
    float nextSample;
    float startedAt;

    void Start()
    {
        startedAt = Time.time;
        nextSample = Time.time;
    }

    void Update()
    {
        if (Time.time < nextSample) return;
        nextSample = Time.time + 1f / Mathf.Max(1, samplesPerSecond);
        if (headOrUpperTrunkProxy == null) return;

        var s = new OCRAExposureSample { elapsedSeconds = Time.time - startedAt };
        if (leftHand != null)
        {
            s.leftHandHeight = leftHand.position.y;
            s.leftReachFromHead = Vector3.Distance(leftHand.position, headOrUpperTrunkProxy.position);
        }
        if (rightHand != null)
        {
            s.rightHandHeight = rightHand.position.y;
            s.rightReachFromHead = Vector3.Distance(rightHand.position, headOrUpperTrunkProxy.position);
        }
        samples.Add(s);
    }

    public string ExportJson()
    {
        return JsonUtility.ToJson(new ExportBundle {
            forceRating = perceivedForceRating,
            taskDurationMinutes = taskDurationMinutes,
            recoveryMinutesPerHour = recoveryMinutesPerHour,
            cyclesPerMinuteObserved = cyclesPerMinuteObserved,
            postureObservation = postureObservation,
            samples = samples.ToArray()
        }, true);
    }

    [Serializable]
    class ExportBundle
    {
        public int forceRating;
        public float taskDurationMinutes;
        public float recoveryMinutesPerHour;
        public float cyclesPerMinuteObserved;
        public string postureObservation;
        public OCRAExposureSample[] samples;
    }
}
