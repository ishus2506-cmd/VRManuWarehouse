#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class OCRAExistingSceneCarefulRepair
{
    const string RootName = "OCRA_SAFE_REPAIR_SIGNAL_SUPPORT_AND_SEQUENCE_BOARD";

    [MenuItem("OCRA Lab/Repairs/Repair Stack-Light Stands + Show Process Sequence (SAFE)")]
    public static void Apply()
    {
        var factory = GameObject.Find("FACTORY_01_PRODUCTION_AND_PACKING");
        if (factory == null)
        {
            EditorUtility.DisplayDialog("OCRA safe repair",
                "The expected warehouse root was not found. No changes were made.", "OK");
            return;
        }

        var old = GameObject.Find(RootName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "OCRA safe repair additions");
        root.transform.SetParent(factory.transform, false);

        var steel = MakeMat("OCRA repair dark steel", new Color(.12f,.15f,.17f));
        var yellow = MakeMat("OCRA repair safety yellow", new Color(1f,.70f,.02f));
        var board = MakeMat("OCRA sequence board", new Color(.10f,.15f,.19f));
        var panel = MakeMat("OCRA sequence panel", new Color(.22f,.29f,.33f));
        var white = MakeMat("OCRA sequence lettering", new Color(.94f,.95f,.91f));

        // The three existing signal stacks at x=2.5, 8.5 and 13 m are mounted
        // around y=2.3-2.7 m. Their original short poles stop at y=1.95 m.
        // Add only the missing lower support, down to the concrete slab.
        float[] signalX = { 2.5f, 8.5f, 13.0f };
        foreach (float x in signalX)
        {
            AddBox(root.transform, "Stack-light lower support mast",
                new Vector3(x, .99f, 4.2f), new Vector3(.055f, 1.92f, .055f), steel);
            AddBox(root.transform, "Stack-light floor anchor plate",
                new Vector3(x, .045f, 4.2f), new Vector3(.22f, .07f, .22f), yellow);
            AddBox(root.transform, "Stack-light mast foot collar",
                new Vector3(x, .12f, 4.2f), new Vector3(.11f, .10f, .11f), steel);
        }

        // One wall-mounted process-sequence board makes the intended material
        // route readable without adding floor blocks, changing conveyors or
        // moving any existing equipment. Mounted to the north wall (z=15).
        AddBox(root.transform, "Process sequence board backing",
            new Vector3(0f, 3.55f, 14.72f), new Vector3(35.0f, 1.55f, .16f), board);
        AddBox(root.transform, "Process sequence board top rail",
            new Vector3(0f, 4.34f, 14.61f), new Vector3(35.0f, .055f, .08f), yellow);
        AddBox(root.transform, "Process sequence board bottom rail",
            new Vector3(0f, 2.76f, 14.61f), new Vector3(35.0f, .055f, .08f), yellow);

        string[] stages =
        {
            "01  RECEIVING\nPallet unload",
            "02  INFEED\nPallet breakdown",
            "03  MANUAL PACK\n5 kg pick / place",
            "04  SEAL + LABEL\nClose / identify",
            "05  INSPECTION\nX-ray + barcode",
            "06  SORT\nPASS / REJECT",
            "07  PALLETISE\nOutbound staging"
        };

        float startX = -15f;
        float pitch = 4.9f;
        for (int i = 0; i < stages.Length; i++)
        {
            float x = startX + i * pitch;
            AddBox(root.transform, "Process sequence stage panel " + (i + 1),
                new Vector3(x, 3.55f, 14.60f), new Vector3(4.55f, 1.20f, .055f), panel);
            AddText(root.transform, stages[i],
                new Vector3(x, 3.55f, 14.555f), new Vector3(0f, 180f, 0f), white);
            if (i < stages.Length - 1)
            {
                AddBox(root.transform, "Process sequence divider " + (i + 1),
                    new Vector3(x + pitch * .5f, 3.55f, 14.53f),
                    new Vector3(.045f, 1.18f, .035f), yellow);
            }
        }

        // Brackets physically tie the board to the wall; it is not a floating sign.
        foreach (float x in new float[] { -14f, -7f, 0f, 7f, 14f })
        {
            AddBox(root.transform, "Process board wall bracket",
                new Vector3(x, 3.55f, 14.88f), new Vector3(.10f, .18f, .34f), steel);
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("OCRA safe repair complete",
            "Added floor-reaching supports to the existing signal stacks and a wall-mounted process-sequence board. Existing conveyors, X-ray geometry, racks, guarding, worker rig, controllers and scene objects were not moved or rebuilt.",
            "OK");
    }

    static Material MakeMat(string name, Color color)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit");
        if (s == null) s = Shader.Find("Standard");
        if (s == null) return null;
        var m = new Material(s) { name = name, color = color };
        return m;
    }

    static void AddBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = scale;
        var r = g.GetComponent<Renderer>();
        if (r != null && mat != null) r.sharedMaterial = mat;
        var c = g.GetComponent<Collider>();
        if (c != null) Object.DestroyImmediate(c);
    }

    static void AddText(Transform parent, string value, Vector3 pos, Vector3 rotation, Material mat)
    {
        var go = new GameObject("Process sequence lettering");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = rotation;
        var tm = go.AddComponent<TextMesh>();
        tm.text = value;
        tm.fontSize = 42;
        tm.characterSize = .105f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = new Color(.96f,.97f,.94f);
    }
}
#endif
