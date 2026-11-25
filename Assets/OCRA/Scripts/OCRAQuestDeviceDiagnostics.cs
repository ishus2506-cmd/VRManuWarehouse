using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Runtime diagnostic for Quest 3 / Quest 3S. Uses Unity XR APIs only so it
/// does not introduce a compile-time dependency on Meta XR SDK assemblies.
/// Attach to an active scene object and inspect the Unity Player log on device.
/// </summary>
public sealed class OCRAQuestDeviceDiagnostics : MonoBehaviour
{
    [Min(1f)] public float logIntervalSeconds = 5f;
    private float nextLogTime;

    private void Update()
    {
        if (Time.unscaledTime < nextLogTime) return;
        nextLogTime = Time.unscaledTime + Mathf.Max(1f, logIntervalSeconds);
        LogXRStatus();
    }

    [ContextMenu("Log XR Device Status Now")]
    public void LogXRStatus()
    {
        var sb = new StringBuilder(1024);
        sb.AppendLine("[OCRA Quest Diagnostics]");
        sb.AppendLine("XR device present: " + XRSettings.isDeviceActive);
        sb.AppendLine("XR loaded device: " + XRSettings.loadedDeviceName);
        sb.AppendLine("XR render scale: " + XRSettings.eyeTextureResolutionScale.ToString("F2"));

        List<InputDevice> devices = new List<InputDevice>();
        InputDevices.GetDevices(devices);
        sb.AppendLine("Input devices found: " + devices.Count);

        foreach (InputDevice device in devices)
        {
            sb.AppendLine("- " + device.name + " | " + device.characteristics +
                          " | valid=" + device.isValid);

            List<InputFeatureUsage> features = new List<InputFeatureUsage>();
            if (device.isValid && device.TryGetFeatureUsages(features))
            {
                StringBuilder names = new StringBuilder();
                for (int i = 0; i < features.Count; i++)
                {
                    if (i > 0) names.Append(", ");
                    names.Append(features[i].name);
                }
                sb.AppendLine("  features: " + names);
            }
        }

        Debug.Log(sb.ToString(), this);
    }
}
