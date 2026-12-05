using System;
using System.Globalization;
using System.IO;
using UnityEngine;

[Serializable]
public sealed class OCRAArmChecklistInputs
{
    [Min(0)] public float pR; // action frequency
    [Min(0)] public float pF; // applied muscular force
    [Min(0)] public float pP; // posture, duration and stereotyping
    [Min(0)] public float pC; // complementary risk factors
    [Min(0)] public float mREC = 1f; // recovery multiplier
    [Min(0)] public float mD = 1f; // repetitive-task duration multiplier
}

[Serializable]
public sealed class OCRAArmChecklistResult
{
    public bool calculated;
    public float checklistScore;
    public string riskBand;
    public string correspondingOcraIndexRange;
}

/// <summary>
/// Transparent OCRA Checklist calculator for expert-entered factor scores.
/// Formula and risk bands follow the INAIL 2017 OCRA Checklist guidance.
/// Kinematic recordings inform expert posture/frequency review but are not
/// silently converted into pR/pF/pP/pC or an OCRA Index.
/// </summary>
[DisallowMultipleComponent]
public sealed class OCRAChecklistAssessment : MonoBehaviour
{
    [Header("Assessment provenance")]
    public string participantCode = "P01";
    public string taskId = "Manual_Returns_Inspection_Test_Disposition";
    public string layoutId = "A";
    public string method = "OCRA Checklist";
    [TextArea] public string assessorNotes =
        "Enter factor scores from the official OCRA Checklist after expert review of the recorded task.";

    [Header("Expert-scored inputs — right upper limb")]
    public OCRAArmChecklistInputs rightArm = new OCRAArmChecklistInputs();

    [Header("Expert-scored inputs — left upper limb")]
    public OCRAArmChecklistInputs leftArm = new OCRAArmChecklistInputs();

    [Header("Validation gate")]
    public bool expertScoringConfirmed;
    public string scoringReference = "INAIL, La Check list OCRA, Conoscere il rischio, 2017";

    [Header("Calculated results (read-only at runtime)")]
    [SerializeField] OCRAArmChecklistResult rightResult = new OCRAArmChecklistResult();
    [SerializeField] OCRAArmChecklistResult leftResult = new OCRAArmChecklistResult();

    string outputPath;

    public OCRAArmChecklistResult RightResult { get { return rightResult; } }
    public OCRAArmChecklistResult LeftResult { get { return leftResult; } }

    void Awake()
    {
        Recalculate();
    }

    public void Recalculate()
    {
        if (!expertScoringConfirmed)
        {
            rightResult = new OCRAArmChecklistResult { calculated = false, riskBand = "PENDING EXPERT SCORING" };
            leftResult = new OCRAArmChecklistResult { calculated = false, riskBand = "PENDING EXPERT SCORING" };
            return;
        }

        rightResult = Calculate(rightArm);
        leftResult = Calculate(leftArm);
    }

    static OCRAArmChecklistResult Calculate(OCRAArmChecklistInputs input)
    {
        if (input == null) return new OCRAArmChecklistResult { calculated = false, riskBand = "INPUT MISSING" };

        // INAIL Checklist equation:
        // Pchecklist = (pR + pF + pP + pC) * mREC * mD
        float score = (input.pR + input.pF + input.pP + input.pC) *
                      input.mREC * input.mD;

        string band;
        string indexRange;
        if (score <= 7.5f) { band = "Acceptable"; indexRange = "<= 2.2"; }
        else if (score <= 11f) { band = "Uncertain / very slight"; indexRange = "2.2–3.5"; }
        else if (score <= 14f) { band = "Slight"; indexRange = "3.5–4.5"; }
        else if (score <= 22.5f) { band = "Medium"; indexRange = "4.5–9.0"; }
        else { band = "High"; indexRange = "> 9.0"; }

        return new OCRAArmChecklistResult
        {
            calculated = true,
            checklistScore = score,
            riskBand = band,
            correspondingOcraIndexRange = indexRange
        };
    }

    [ContextMenu("OCRA / Recalculate Checklist")]
    public void RecalculateFromInspector()
    {
        Recalculate();
        Debug.Log("[OCRA Checklist] Right: " + FormatResult(rightResult) +
                  " | Left: " + FormatResult(leftResult), this);
    }

    [ContextMenu("OCRA / Export Checklist Assessment CSV")]
    public void ExportAssessmentCsv()
    {
        Recalculate();
        if (!expertScoringConfirmed)
        {
            Debug.LogWarning("[OCRA Checklist] Export blocked: confirm expert scoring only after all factor values have been reviewed.", this);
            return;
        }

        string folder = Path.Combine(Application.persistentDataPath, "OCRA_Assessments");
        Directory.CreateDirectory(folder);
        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
        outputPath = Path.Combine(folder, "OCRA_Checklist_" + stamp + ".csv");

        using (StreamWriter file = new StreamWriter(outputPath, false))
        {
            file.WriteLine("participant,task,layout,method,side,pR_frequency,pF_force,pP_posture_stereotypy,pC_complementary,mREC_recovery,mD_duration,checklist_score,risk_band,corresponding_ocra_index_range,assessor_notes,scoring_reference");
            WriteArm(file, "RIGHT", rightArm, rightResult);
            WriteArm(file, "LEFT", leftArm, leftResult);
        }

        Debug.Log("[OCRA Checklist] Expert-reviewed assessment exported: " + outputPath, this);
    }

    void WriteArm(StreamWriter file, string side, OCRAArmChecklistInputs input, OCRAArmChecklistResult result)
    {
        file.WriteLine(string.Join(",",
            Csv(participantCode), Csv(taskId), Csv(layoutId), Csv(method), Csv(side),
            Number(input.pR), Number(input.pF), Number(input.pP), Number(input.pC),
            Number(input.mREC), Number(input.mD), Number(result.checklistScore),
            Csv(result.riskBand), Csv(result.correspondingOcraIndexRange),
            Csv(assessorNotes), Csv(scoringReference)));
    }

    static string FormatResult(OCRAArmChecklistResult result)
    {
        return result != null && result.calculated
            ? result.checklistScore.ToString("F2", CultureInfo.InvariantCulture) + " (" + result.riskBand + ")"
            : "Pending expert scoring";
    }

    static string Number(float value) { return value.ToString("F3", CultureInfo.InvariantCulture); }

    static string Csv(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    public string GetOutputPath() { return outputPath; }
}
