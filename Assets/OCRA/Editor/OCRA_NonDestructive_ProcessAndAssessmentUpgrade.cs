#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Additive-only improvement for the existing OCRA warehouse scene.
/// It never clears the scene, moves existing objects, edits project settings,
/// or calls OCRAWarehouseBuilder.Build().
/// Re-running replaces only this script's own generated root.
/// </summary>
public static class OCRA_NonDestructive_ProcessAndAssessmentUpgrade
{
    const string RootName = "OCRA_PROCESS_SEQUENCE_AND_ASSESSMENT_ADDITIONS";
    static Transform root;
    static Material dark, yellow, red, green, white, orange;

    [MenuItem("OCRA Lab/Layout Improvements/Add Process Sequence and Assessment Setups (SAFE)")]
    public static void Apply()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            EditorUtility.DisplayDialog("OCRA additive upgrade", "Open the existing OCRA warehouse scene first.", "OK");
            return;
        }

        // Safety check: refuse to run in an empty/unrelated scene.
        if (GameObject.Find("FACTORY_01_PRODUCTION_AND_PACKING") == null ||
            GameObject.Find("OCRA_PRODUCTION_LINE_CONTROLLER") == null)
        {
            EditorUtility.DisplayDialog("OCRA additive upgrade",
                "The expected OCRA warehouse root and production-line controller were not found. Nothing was changed.",
                "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Additive OCRA upgrade",
            "Adds only a dedicated process/assessment root. Existing equipment, scene objects, worker route, XR rig and controls are not moved or deleted. Continue?",
            "Add safely", "Cancel")) return;

        GameObject old = GameObject.Find(RootName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Add OCRA process and assessment setup");
        root.position = Vector3.zero;

        dark = MakeMat("OCRA addition dark", new Color(.10f,.13f,.15f));
        yellow = MakeMat("OCRA addition safety yellow", new Color(1f,.68f,.02f));
        red = MakeMat("OCRA addition hazard red", new Color(.72f,.035f,.025f));
        green = MakeMat("OCRA addition process green", new Color(.035f,.32f,.14f));
        white = MakeMat("OCRA addition sign white", new Color(.92f,.93f,.89f));
        orange = MakeMat("OCRA addition process orange", new Color(1f,.28f,.02f));

        AddSequenceSigns();
        AddPhysicalHazardCuesAndVolumes();
        AddManualHandlingAssessmentReferences();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("OCRA additive upgrade complete",
            "Added process sequence signs, hazard identification/monitoring volumes and manual-handling assessment references. Existing warehouse objects were preserved. Review the scene before running the simulation.",
            "OK");
    }

    static Material MakeMat(string name, Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) return null;
        Material m = new Material(shader) { name = name, color = color };
        return m;
    }

    static GameObject Cube(string name, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(root, false);
        g.transform.position = pos;
        g.transform.localScale = scale;
        if (mat != null) g.GetComponent<Renderer>().sharedMaterial = mat;
        return g;
    }

    static void AddSequenceSigns()
    {
        // Boards are deliberately positioned above/behind the existing equipment,
        // not in conveyor/product paths or pedestrian aisles.
        Sign("01  RECEIVING + PALLET BREAKDOWN", new Vector3(-14f, 2.35f, -13.45f), "Unload inbound pallet  |  Remove one 5 kg carton");
        Sign("02  INFEED + ORIENTATION", new Vector3(-11.5f, 2.25f, -1.35f), "Place carton on powered roller conveyor");
        Sign("03  MANUAL PACKING / OCRA TASK", new Vector3(4f, 2.35f, -.05f), "Pick 5 kg  ->  orient / pack  ->  place");
        Sign("04  SEALING + LABEL APPLICATION", new Vector3(13.2f, 2.65f, 4.0f), "Automatic process  |  intervene only when required");
        Sign("05  X-RAY / BARCODE INSPECTION", new Vector3(11f, 2.85f, 7.55f), "Accepted product continues  |  rejected product diverts");
        Sign("06  REJECT QUARANTINE", new Vector3(15.7f, 1.55f, 8.65f), "Rejected cartons only  |  do not return to line");
        Sign("07  PALLETISING + OUTBOUND", new Vector3(20f, 2.75f, 11.8f), "Guarded automatic palletising  |  finished goods outfeed");
        // Sequence links on floor, kept outside the existing belt footprints.
        FloorArrow("Flow link receiving to infeed", new Vector3(-12f,.055f,-5.0f), Vector3.right, 1.0f, green);
        FloorArrow("Flow link infeed to packing", new Vector3(-1.0f,.055f,1.45f), Vector3.right, 1.0f, green);
        FloorArrow("Flow link packing to inspection", new Vector3(9.0f,.055f,4.45f), Vector3.forward, .85f, green);
    }

    static void Sign(string title, Vector3 center, string subtitle)
    {
        Cube("Sequence sign post", center + Vector3.down*.72f, new Vector3(.07f,1.44f,.07f), dark);
        Cube("Sequence sign board", center, new Vector3(2.7f,.62f,.10f), dark);
        Text(title, center + new Vector3(0,.10f,-.058f), .105f, Color.white);
        Text(subtitle, center + new Vector3(0,-.14f,-.058f), .070f, new Color(.88f,.90f,.88f));
    }

    static void Text(string value, Vector3 pos, float size, Color color)
    {
        GameObject go = new GameObject("OCRA sequence sign text");
        go.transform.SetParent(root, false);
        go.transform.position = pos;
        TextMesh tm = go.AddComponent<TextMesh>();
        tm.text = value;
        tm.fontSize = 42;
        tm.characterSize = size;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = color;
    }

    static void FloorArrow(string name, Vector3 pos, Vector3 direction, float length, Material mat)
    {
        GameObject shaft = Cube(name + " shaft", pos, new Vector3(.055f,.018f,length), mat);
        shaft.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
        GameObject head = Cube(name + " arrow head", pos + direction.normalized*(length*.42f) + Vector3.up*.006f,
            new Vector3(.20f,.018f,.12f), mat);
        head.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
    }

    static void AddPhysicalHazardCuesAndVolumes()
    {
        // Conveyor nip/pinch points. Existing machine guards remain untouched;
        // these cues identify the residual danger at transfer interfaces.
        Hazard("INFEED_TRANSFER_PINCH", "Conveyor transfer nip / pinch point",
            new Vector3(-3f, .95f, -2.5f), new Vector3(.75f,1.6f,.75f), new Vector3(-3f,.065f,-1.92f));
        Hazard("PACK_FEED_PINCH", "Pack-feed conveyor nip / pinch point",
            new Vector3(9f,.95f,3f), new Vector3(.75f,1.6f,.75f), new Vector3(9f,.065f,2.35f));
        Hazard("SEALER_INFEED_PINCH", "Carton sealer infeed nip / pinch point",
            new Vector3(12.0f,.95f,3f), new Vector3(.65f,1.6f,.7f), new Vector3(12f,.065f,2.35f));
        Hazard("XRAY_INFEED_PINCH", "X-ray conveyor infeed pinch point",
            new Vector3(10f,.95f,6.1f), new Vector3(.65f,1.6f,.7f), new Vector3(10f,.065f,5.48f));

        // Manual handling assessment volumes around the two existing pack cells.
        Hazard("PACK_A_REACH_EXPOSURE", "Manual handling / extended reach envelope - Pack A",
            new Vector3(2.65f,1.0f,1.0f), new Vector3(1.0f,1.8f,1.0f), new Vector3(2.65f,.065f,.35f));
        Hazard("PACK_B_REACH_EXPOSURE", "Manual handling / extended reach envelope - Pack B",
            new Vector3(8.65f,1.0f,1.0f), new Vector3(1.0f,1.8f,1.0f), new Vector3(8.65f,.065f,.35f));

        // Hazard-zone volumes at the automated palletiser are descriptive monitoring
        // volumes only; the existing perimeter fence and guarded transfer tunnel stay.
        Hazard("PALLETISER_RESTRICTED_ZONE", "Restricted automated palletiser cell",
            new Vector3(20f,1.1f,7.5f), new Vector3(7.5f,2.0f,6.5f), new Vector3(24.9f,.065f,7.5f));
    }

    static void Hazard(string code, string description, Vector3 center, Vector3 size, Vector3 floorCue)
    {
        // Visible floor cue is adjacent to, not across, the conveyor or worker lane.
        Cube(code + " floor hazard cue", floorCue, new Vector3(.72f,.025f,.16f), yellow);
        for (int i=-2;i<=2;i++)
            Cube(code + " black hatch " + i, floorCue + new Vector3(i*.13f,.016f,0),
                new Vector3(.045f,.012f,.17f), dark);

        GameObject volume = new GameObject("ASSESSMENT_VOLUME_" + code);
        volume.transform.SetParent(root,false);
        volume.transform.position = center;
        BoxCollider bc = volume.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.size = size;
        // Uses the project's existing hazard monitor, already referenced by the warehouse builder.
        OCRAHazardVolume monitor = volume.AddComponent<OCRAHazardVolume>();
        monitor.hazard = description;
        monitor.eventCode = code + "_ENTRY";
    }

    static void AddManualHandlingAssessmentReferences()
    {
        foreach (float x in new float[] {4f,10f})
        {
            // Source and destination reference posts provide visible spatial anchors
            // for mocap calibration and hand-path/reach analysis without blocking work.
            ReferencePost("SOURCE / PICK REFERENCE", new Vector3(x-1.35f,.05f,1f), green);
            ReferencePost("DESTINATION / PLACE REFERENCE", new Vector3(x+1.35f,.05f,1f), orange);

            // Small floor scale markers: 0.25 m intervals, confined to the existing workcell.
            for (int i=0;i<=4;i++)
            {
                float z = -.75f + i*.25f;
                Cube("OCRA reach measurement tick", new Vector3(x,.042f,z), new Vector3(.42f,.012f,.018f), white);
            }
            // Posture observation reference: neutral working-height datum at 1.0 m.
            Cube("OCRA neutral hand-height datum", new Vector3(x,1.0f,-.62f),
                new Vector3(.72f,.018f,.018f), green);
            Cube("OCRA shoulder-height observation datum", new Vector3(x,1.42f,-.62f),
                new Vector3(.72f,.018f,.018f), yellow);
        }
    }

    static void ReferencePost(string label, Vector3 floor, Material mat)
    {
        Cylinder(label + " floor marker", floor + Vector3.up*.018f, new Vector3(.20f,.025f,.20f), mat);
        Cube(label + " short reference post", floor + new Vector3(0,.28f,0), new Vector3(.035f,.52f,.035f), dark);
    }

    static void Cylinder(string name, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        g.name = name;
        g.transform.SetParent(root,false);
        g.transform.position = pos;
        g.transform.localScale = scale;
        if (mat != null) g.GetComponent<Renderer>().sharedMaterial = mat;
        Collider c = g.GetComponent<Collider>();
        if (c != null) Object.DestroyImmediate(c);
    }
}
#endif
