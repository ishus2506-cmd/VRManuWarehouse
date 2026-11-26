using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Adds only floor-level process-flow and staging markings to the existing conveyor warehouse.
/// Does not clear, move, rename, or rebuild any existing object.
/// </summary>
public static class OCRARealisticFlowAdditions
{
    const string RootName = "OCRA_ADDITIVE_PROCESS_FLOW_MARKINGS_V1";
    static readonly Color SafetyYellow = new Color(1.00f, 0.72f, 0.05f);
    static readonly Color WalkGreen = new Color(0.08f, 0.62f, 0.34f);
    static readonly Color FlowWhite = new Color(0.88f, 0.93f, 0.96f);
    static readonly Color RejectRed = new Color(0.78f, 0.12f, 0.10f);

    [MenuItem("OCRA Lab/Layout Improvements/Add Realistic Process Flow Markings")]
    public static void Add()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            EditorUtility.DisplayDialog("OCRA flow additions", "Open OCRA_Manufacturing_Warehouse.unity first.", "OK");
            return;
        }

        // Rebuild only this script's own markings root. Existing warehouse equipment,
        // conveyors, racks, worker controls and other scene objects remain untouched.
        var existing = GameObject.Find(RootName);
        if (existing != null)
        {
            Undo.DestroyObjectImmediate(existing);
        }

        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Add OCRA process flow markings");
        root.transform.position = Vector3.zero;

        // RECEIVING: two clearly bounded pallet footprints beside the existing inbound pallet load.
        Zone(root.transform, "Receiving pallet staging", new Vector3(-14.0f, 0.035f, -8.35f), 7.0f, 4.2f, SafetyYellow);
        PalletFootprint(root.transform, "Receiving pallet position A", new Vector3(-15.7f, 0.045f, -8.35f));
        PalletFootprint(root.transform, "Receiving pallet position B", new Vector3(-12.3f, 0.045f, -8.35f));

        // PICK / SCAN: a small clear operator approach box at the existing scanner, not across the conveyor.
        Zone(root.transform, "Barcode scan operator clearance", new Vector3(-5.4f, 0.038f, -7.35f), 2.4f, 2.4f, FlowWhite);
        DashedLine(root.transform, "Scanner approach edge", new Vector3(-6.6f, 0.045f, -6.0f), new Vector3(-4.2f, 0.045f, -6.0f), 0.035f, FlowWhite, 5);

        // PACK / CONSOLIDATE: demarcate a single operator work envelope around the existing central bench.
        Zone(root.transform, "Packing operator work envelope", new Vector3(0.0f, 0.04f, 0.0f), 4.2f, 3.4f, SafetyYellow);
        // Keep a clear access strip between the bench and the pack-feed conveyor.
        DashedLine(root.transform, "Packing access clearance", new Vector3(-2.0f, 0.045f, 1.65f), new Vector3(2.0f, 0.045f, 1.65f), 0.035f, FlowWhite, 8);

        // REJECT: red outlined quarantine footprint beside the existing reject spur / collection bin.
        Zone(root.transform, "Reject quarantine footprint", new Vector3(16.8f, 0.04f, 8.0f), 2.6f, 2.0f, RejectRed);

        // FINISHED GOODS: two pallet positions immediately beside the existing finished-goods pallet outfeed.
        Zone(root.transform, "Finished goods staging", new Vector3(16.0f, 0.04f, -9.0f), 7.6f, 3.0f, SafetyYellow);
        PalletFootprint(root.transform, "Finished pallet position A", new Vector3(14.2f, 0.045f, -9.0f));
        PalletFootprint(root.transform, "Finished pallet position B", new Vector3(17.8f, 0.045f, -9.0f));

        // No decorative arrow glyphs: the previous chevrons read as random white symbols
        // and were not reliably aligned with the actual conveyor centreline.

        // Pedestrian crossings at the two material-flow interfaces; no lane is painted through columns.
        Crosswalk(root.transform, "Receiving crossing", new Vector3(-8.0f, 0.052f, -5.7f), 2.2f, 1.0f);
        Crosswalk(root.transform, "Packing crossing", new Vector3(5.6f, 0.052f, 0.9f), 2.2f, 1.0f);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("OCRA additive process-flow markings added. Existing conveyors, racks, worker controls and scene objects were not modified.");
        EditorUtility.DisplayDialog("OCRA flow markings refreshed",
            "Refreshed only the floor staging and crossing markings. Decorative arrow symbols were removed. Existing scene objects were not moved or rebuilt.", "OK");
    }

    static void Zone(Transform parent, string name, Vector3 center, float width, float depth, Color color)
    {
        float t = 0.055f;
        Bar(parent, name + " north", new Vector3(center.x, center.y, center.z + depth * .5f), new Vector3(width, .018f, t), color);
        Bar(parent, name + " south", new Vector3(center.x, center.y, center.z - depth * .5f), new Vector3(width, .018f, t), color);
        Bar(parent, name + " east", new Vector3(center.x + width * .5f, center.y, center.z), new Vector3(t, .018f, depth), color);
        Bar(parent, name + " west", new Vector3(center.x - width * .5f, center.y, center.z), new Vector3(t, .018f, depth), color);
    }

    static void PalletFootprint(Transform parent, string name, Vector3 center)
    {
        Zone(parent, name, center, 1.2f, 1.0f, SafetyYellow);
        // Three short bearer cues distinguish pallet positions from generic floor boxes.
        for (int i = -1; i <= 1; i++)
            Bar(parent, name + " bearer cue " + i, center + new Vector3(i * .34f, .012f, 0), new Vector3(.045f, .012f, .78f), SafetyYellow);
    }

    static void DashedLine(Transform parent, string name, Vector3 a, Vector3 b, float width, Color color, int segments)
    {
        for (int i = 0; i < segments; i++)
        {
            float t0 = (float)i / segments;
            float t1 = (i + .58f) / segments;
            Vector3 p0 = Vector3.Lerp(a, b, t0);
            Vector3 p1 = Vector3.Lerp(a, b, t1);
            Vector3 mid = (p0 + p1) * .5f;
            Vector3 size = Mathf.Abs(p1.x - p0.x) > Mathf.Abs(p1.z - p0.z)
                ? new Vector3(Vector3.Distance(p0, p1), .014f, width)
                : new Vector3(width, .014f, Vector3.Distance(p0, p1));
            Bar(parent, name + " " + i, mid, size, color);
        }
    }

    static void Crosswalk(Transform parent, string name, Vector3 center, float width, float depth)
    {
        int stripes = 6;
        for (int i = 0; i < stripes; i++)
        {
            float x = center.x - width * .5f + (i + .5f) * width / stripes;
            Bar(parent, name + " stripe " + i, new Vector3(x, center.y, center.z), new Vector3(width / stripes * .62f, .014f, depth), FlowWhite);
        }
    }

    static void Bar(Transform parent, string name, Vector3 position, Vector3 scale, Color color, Quaternion? rotation = null)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.localScale = scale;
        if (rotation.HasValue) go.transform.rotation = rotation.Value;
        var col = go.GetComponent<Collider>();
        if (col) Object.DestroyImmediate(col);
        var renderer = go.GetComponent<Renderer>();
        // Keep Unity's primitive material. Do not call Shader.Find or construct a
        // Material: projects with stripped/unavailable shader names return null.
        // A MaterialPropertyBlock applies the colour without changing project assets.
        var block = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(block);
        block.SetColor("_BaseColor", color); // URP
        block.SetColor("_Color", color);     // Built-in pipeline
        renderer.SetPropertyBlock(block);
        go.isStatic = true;
    }
}
