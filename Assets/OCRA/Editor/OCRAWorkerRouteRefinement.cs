#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

/// <summary>
/// Non-destructive layout refinement for the currently open OCRA scene.
/// Replaces only the pedestrian spine/edge markings and adds task wayfinding.
/// Does not rebuild the warehouse or touch production equipment.
/// </summary>
public static class OCRAWorkerRouteRefinement
{
    const string RootName = "OCRA_WORKER_ROUTE_REFINEMENT";
    static Material green, white, yellow, orange;

    [MenuItem("OCRA Lab/Apply Worker Route and Clear Pedestrian Lane")]
    public static void Apply()
    {
        if (!EditorUtility.DisplayDialog("Worker route refinement",
            "This edits only the pedestrian spine markings and adds route arrows for the 5 kg task. " +
            "It does not rebuild the warehouse or move structural columns/equipment. Continue?",
            "Apply", "Cancel")) return;

        var old = GameObject.Find(RootName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        // Remove the old straight spine and its repeated edge marks; preserve all structural columns.
        var oldSpine = GameObject.Find("MAIN_GREEN_PEDESTRIAN_SPINE");
        if (oldSpine != null) Undo.DestroyObjectImmediate(oldSpine);
        var all = Resources.FindObjectsOfTypeAll<GameObject>();
        foreach (var go in all)
        {
            if (go == null || !go.scene.IsValid()) continue;
            if (go.name == "Walkway edge marking") Undo.DestroyObjectImmediate(go);
        }

        green = MakeMaterial("Pedestrian route green", new Color(.035f, .30f, .13f));
        white = MakeMaterial("Pedestrian route white", new Color(.92f, .94f, .90f));
        yellow = MakeMaterial("Pedestrian route safety yellow", new Color(1f, .68f, .02f));
        orange = MakeMaterial("Task route orange", new Color(1f, .32f, .025f));

        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Create OCRA worker route");
        var points = new List<Vector3>();
        points.Add(new Vector3(-20.0f, .055f, -12.0f));
        // The portal columns are at x=-18,-12,...,+18 and z=-12.
        // Each bay gets a shallow north-side bypass; columns remain untouched and visible.
        for (int x = -18; x <= 18; x += 6)
        {
            points.Add(new Vector3(x - .95f, .055f, -12.0f));
            points.Add(new Vector3(x - .82f, .055f, -10.72f));
            points.Add(new Vector3(x + .82f, .055f, -10.72f));
            points.Add(new Vector3(x + .95f, .055f, -12.0f));
        }
        points.Add(new Vector3(20.0f, .055f, -12.0f));

        for (int i = 0; i < points.Count - 1; i++)
        {
            Vector3 a = points[i], b = points[i + 1];
            Vector3 d = b - a;
            var segment = GameObject.CreatePrimitive(PrimitiveType.Cube);
            segment.name = "Pedestrian lane segment " + i.ToString("00");
            segment.transform.SetParent(root.transform, false);
            segment.transform.position = (a + b) * .5f;
            segment.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
            segment.transform.localScale = new Vector3(1.10f, .025f, d.magnitude + .05f);
            segment.GetComponent<Renderer>().sharedMaterial = green;
            Object.DestroyImmediate(segment.GetComponent<Collider>());

            // Broken white centre guide line and direction chevrons help the worker follow the route.
            int ticks = Mathf.Max(1, Mathf.FloorToInt(d.magnitude / 1.0f));
            for (int t = 0; t < ticks; t++)
            {
                float u = (t + .5f) / ticks;
                Vector3 p = Vector3.Lerp(a, b, u) + Vector3.up * .018f;
                var dash = GameObject.CreatePrimitive(PrimitiveType.Cube);
                dash.name = "Pedestrian route centre dash";
                dash.transform.SetParent(root.transform, false);
                dash.transform.position = p;
                dash.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
                dash.transform.localScale = new Vector3(.035f, .012f, .30f);
                dash.GetComponent<Renderer>().sharedMaterial = white;
                Object.DestroyImmediate(dash.GetComponent<Collider>());
            }
        }

        // Column exclusion islands: visible yellow rings at floor level, not raised obstacles.
        for (int x = -18; x <= 18; x += 6)
        {
            var island = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            island.name = "Structural column keep-clear halo";
            island.transform.SetParent(root.transform, false);
            island.transform.position = new Vector3(x, .018f, -12f);
            island.transform.localScale = new Vector3(.78f, .012f, .78f);
            island.GetComponent<Renderer>().sharedMaterial = yellow;
            Object.DestroyImmediate(island.GetComponent<Collider>());
        }

        // Task route from the existing worker spawn (4,-4) to PACK_CELL_A source carton.
        // Route uses the open operator approach aisle, then turns into the source side of the cell.
        Vector3[] taskPath = {
            new Vector3(4f,.075f,-4f),
            new Vector3(4f,.075f,-2.8f),
            new Vector3(3.4f,.075f,-1.9f),
            new Vector3(2.65f,.075f,-1.0f),
            new Vector3(2.65f,.075f,.35f)
        };
        for (int i = 0; i < taskPath.Length - 1; i++)
        {
            Vector3 a = taskPath[i], b = taskPath[i+1], d = b-a;
            int n = Mathf.Max(1, Mathf.CeilToInt(d.magnitude / .55f));
            for (int j=0;j<n;j++)
            {
                Vector3 p = Vector3.Lerp(a,b,(j+.5f)/n);
                var arrow = new GameObject("Worker task route arrow");
                arrow.transform.SetParent(root.transform,false);
                arrow.transform.position = p + Vector3.up * .018f;
                arrow.transform.rotation = Quaternion.LookRotation(Vector3.up, d.normalized);
                var tm = arrow.AddComponent<TextMesh>();
                tm.text = "➜";
                tm.fontSize = 48;
                tm.characterSize = .12f;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Center;
                tm.color = orange.color;
            }
        }

        AddTaskMarker(root.transform, "START / WALK TO PICK", new Vector3(4f,.09f,-4f), yellow);
        AddTaskMarker(root.transform, "5 kg PICK", new Vector3(2.65f,.09f,1f), orange);
        AddTaskMarker(root.transform, "PLACE / PACK", new Vector3(5.35f,.09f,1f), green);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("Worker route applied",
            "The old straight lane was replaced with a marked bypass route around the structural columns. " +
            "The 5 kg task approach arrows and pick/place markers were added. No columns or process equipment were moved.",
            "OK");
    }

    static void AddTaskMarker(Transform parent, string text, Vector3 pos, Material mat)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        g.name = "Worker task marker - " + text;
        g.transform.SetParent(parent,false);
        g.transform.position = pos;
        g.transform.localScale = new Vector3(.42f,.012f,.42f);
        g.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(g.GetComponent<Collider>());
        var label = new GameObject("Task marker label");
        label.transform.SetParent(g.transform,false);
        label.transform.localPosition = new Vector3(0f,2.0f,0f);
        label.transform.localRotation = Quaternion.Euler(-90f,0f,0f);
        var tm = label.AddComponent<TextMesh>();
        tm.text = text; tm.fontSize=48; tm.characterSize=.035f;
        tm.anchor=TextAnchor.MiddleCenter; tm.alignment=TextAlignment.Center; tm.color=Color.white;
    }

    static Material MakeMaterial(string name, Color color)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit");
        if (s == null) s = Shader.Find("Standard");
        var m = new Material(s); m.name=name; m.color=color; return m;
    }
}
#endif
