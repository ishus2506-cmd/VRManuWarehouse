using System;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// Event logger for a human-centric order-consolidation task.
/// It records task events and cycle intervals; it does not calculate OCRA scores.
/// </summary>
[DisallowMultipleComponent]
public sealed class OCRAWorkCycleRecorder : MonoBehaviour
{
    [Header("Scenario metadata")]
    public string participantCode = "P01";
    public string layoutId = "A";
    public string taskId = "HumanCentric_OrderConsolidation";
    public string condition = "Baseline_FixedWorkstation";
    public float nominalBoxMassKg = 5f;

    float pickStartTime = -1f;
    float lastCycleStart = -1f;
    int completedCycles;
    string activeBoxId = "";
    string outputPath;
    string eventPath;
    bool orientationRecorded;
    bool inspectionRecorded;
    bool caseClosureRecorded;

    void Awake()
    {
        string folder = Path.Combine(Application.persistentDataPath, "OCRA_WorkCycles");
        Directory.CreateDirectory(folder);
        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        outputPath = Path.Combine(folder, "OCRA_Cycles_" + stamp + ".csv");
        eventPath = Path.Combine(folder, "OCRA_TaskEvents_" + stamp + ".csv");
        File.WriteAllText(outputPath,
            "participant,layout,condition,task,cycle,box_id,box_mass_kg,cycle_start_s,cycle_end_s,cycle_duration_s,inter_cycle_interval_s\r\n");
        File.WriteAllText(eventPath,
            "participant,layout,condition,task,cycle,box_id,event,event_time_s,elapsed_from_pick_s\r\n");
    }

    public void RegisterPickStart(OCRABox box)
    {
        pickStartTime = Time.realtimeSinceStartup;
        activeBoxId = box != null ? box.name : "UnknownBox";
        orientationRecorded = false;
        inspectionRecorded = false;
        caseClosureRecorded = false;
        RegisterPhase("REACH_TO_SOURCE_START");
        RegisterPhase("PICK_START");
    }

    public void RegisterPhase(string eventName)
    {
        if (eventName == "CARTON_ORIENTED_FOR_MANUAL_PACKING")
            orientationRecorded = true;

        if(eventName=="MANUAL_VISUAL_QUALITY_INSPECTION")
        {
            if(!orientationRecorded)
            {
                Debug.LogWarning("[OCRA Work Cycle] Visual inspection rejected: present the carton first.",this);
                return;
            }
            inspectionRecorded=true;
        }

        if(eventName=="MANUAL_CASE_CLOSURE_AND_TAPE")
        {
            if(!orientationRecorded || !inspectionRecorded)
            {
                Debug.LogWarning("[OCRA Work Cycle] Case closure rejected: orient and visually inspect the carton first.",this);
                return;
            }
            caseClosureRecorded=true;
        }

        if(eventName=="PLACE_AND_RELEASE" &&
            (!orientationRecorded || !inspectionRecorded || !caseClosureRecorded))
        {
            Debug.LogWarning("[OCRA Work Cycle] Placement rejected: orientation, visual inspection and case closure/taping are required.",this);
            return;
        }

        float now = Time.realtimeSinceStartup;
        float elapsed = pickStartTime < 0f ? -1f : now - pickStartTime;
        string row = string.Join(",",
            Csv(participantCode), Csv(layoutId), Csv(condition), Csv(taskId),
            completedCycles + 1,
            Csv(activeBoxId), Csv(eventName),
            now.ToString("F3", CultureInfo.InvariantCulture),
            elapsed.ToString("F3", CultureInfo.InvariantCulture));
        File.AppendAllText(eventPath, row + "\r\n");
    }

    public void CancelCurrentCycle(string reason)
    {
        if(pickStartTime<0f) return;
        RegisterPhase("PICK_ABORTED: "+reason);
        pickStartTime=-1f;
        activeBoxId="";
        orientationRecorded=false;
        inspectionRecorded=false;
        caseClosureRecorded=false;
    }

    public void RegisterPlaceComplete(OCRABox box)
    {
        if (pickStartTime < 0f) return;
        if(!orientationRecorded || !inspectionRecorded || !caseClosureRecorded)
        {
            Debug.LogWarning("[OCRA Work Cycle] Cycle not written: carton orientation, visual inspection and case closure/taping are required.",this);
            return;
        }
        float end = Time.realtimeSinceStartup;
        float duration = Mathf.Max(.001f, end - pickStartTime);
        float interval = lastCycleStart < 0f ? -1f : pickStartTime - lastCycleStart;
        completedCycles++;
        string row = string.Join(",",
            Csv(participantCode), Csv(layoutId), Csv(condition), Csv(taskId),
            completedCycles,
            Csv(activeBoxId),
            nominalBoxMassKg.ToString("F2", CultureInfo.InvariantCulture),
            pickStartTime.ToString("F3", CultureInfo.InvariantCulture),
            end.ToString("F3", CultureInfo.InvariantCulture),
            duration.ToString("F3", CultureInfo.InvariantCulture),
            interval.ToString("F3", CultureInfo.InvariantCulture));
        File.AppendAllText(outputPath, row + "\r\n");
        Debug.Log("[OCRA Work Cycle] Completed task cycle " + completedCycles +
                  ". Event log: " + eventPath, this);
        lastCycleStart = pickStartTime;
        pickStartTime = -1f;
        activeBoxId = "";
    }

    static string Csv(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    public string GetOutputPath() { return outputPath; }
    public string GetEventPath() { return eventPath; }
}
