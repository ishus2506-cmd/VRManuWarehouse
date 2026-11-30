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
    public string taskId = "EcommerceReturns_InspectGradeRepack";
    public string condition = "Manual_Returns_Inspection";
    public float nominalBoxMassKg = 0.65f;

    float pickStartTime = -1f;
    float lastCycleStart = -1f;
    int completedCycles;
    string activeBoxId = "";
    string outputPath;
    string eventPath;
    bool orientationRecorded;
    bool scanRecorded;
    bool weightRecorded;
    int inspectionTurns;
    string selectedGrade = "";
    bool repackRecorded;

    public bool IsReadyForPlacement { get { return scanRecorded && inspectionTurns >= 3 && weightRecorded && !string.IsNullOrEmpty(selectedGrade) && repackRecorded; } }
    public int InspectionTurns { get { return inspectionTurns; } }
    public string SelectedGrade { get { return selectedGrade; } }
    public string DestinationBinName { get { return selectedGrade == "A" ? "Outfeed tote" : selectedGrade == "B" ? "REFURBISHMENT_BIN" : selectedGrade == "C" ? "QUARANTINE_BIN" : ""; } }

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
        scanRecorded = false;
        weightRecorded = false;
        inspectionTurns = 0;
        selectedGrade = "";
        repackRecorded = false;
        RegisterPhase("REACH_TO_SOURCE_START");
        RegisterPhase("PICK_START");
    }

    public void RegisterPhase(string eventName)
    {
        if (eventName == "CARTON_ORIENTED_FOR_SCAN") orientationRecorded = true;
        if (eventName.Contains("SCAN")) scanRecorded = true;
        if (eventName == "INSPECTION_TURN_90")
        {
            if (!scanRecorded)
            {
                Debug.LogWarning("[OCRA Returns] Inspection turn ignored until the return ID is scanned.", this);
                return;
            }
            inspectionTurns++;
        }
        if (eventName == "WEIGHT_CONFIRM")
        {
            if (!scanRecorded || inspectionTurns < 3)
            {
                Debug.LogWarning("[OCRA Returns] Scale confirmation ignored until scan and three inspection turns are complete.", this);
                return;
            }
            weightRecorded = true;
        }
        if (eventName.StartsWith("GRADE_") && eventName.Length >= 7)
        {
            if (repackRecorded || !weightRecorded) return;
            selectedGrade = eventName.Substring(6, 1);
        }
        if (eventName == "REPACK_AND_LABEL_COMPLETE")
        {
            if (!weightRecorded || string.IsNullOrEmpty(selectedGrade)) return;
            repackRecorded = true;
        }

        if (eventName == "PLACE_AND_RELEASE" && !IsReadyForPlacement)
        {
            Debug.LogWarning("[OCRA Returns] Placement blocked. Scan, three inspection turns, scale confirmation, disposition grade and repack/label must be recorded first.", this);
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

    public bool SelectGrade(string grade)
    {
        if (!scanRecorded || inspectionTurns < 3 || !weightRecorded || repackRecorded) return false;
        if (grade != "A" && grade != "B" && grade != "C") return false;
        RegisterPhase("GRADE_" + grade);
        return selectedGrade == grade;
    }

    public void RegisterPickCancelled(string reason)
    {
        if (pickStartTime < 0f) return;
        RegisterPhase(reason);
        pickStartTime = -1f;
        activeBoxId = "";
        orientationRecorded = false;
        scanRecorded = false;
        weightRecorded = false;
        inspectionTurns = 0;
        selectedGrade = "";
        repackRecorded = false;
    }

    public void RegisterPlaceComplete(OCRABox box)
    {
        if (pickStartTime < 0f) return;
        if (!IsReadyForPlacement)
        {
            Debug.LogWarning("[OCRA Returns] Cycle not written: scan, three inspection turns, weighing, grade and repack/label are required.", this);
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
        orientationRecorded = false;
        scanRecorded = false;
        weightRecorded = false;
        inspectionTurns = 0;
        selectedGrade = "";
        repackRecorded = false;
    }

    static string Csv(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    public string GetOutputPath() { return outputPath; }
    public string GetEventPath() { return eventPath; }
}
