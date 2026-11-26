#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

/// <summary>
/// Non-destructive correction for unsupported OCRA work surfaces.
/// Does not move conveyors, machines, racks, guards, worker/XR objects or process equipment.
/// Rebuilds only the support frames under the two existing packing benches and four lift/stand platforms.
/// Removes only explicitly named obsolete floating ergonomic marker cubes/discs.
/// </summary>
public static class OCRA_WorkstationSupportAndFloatingObjectFix
{
    const string GeneratedRoot = "OCRA_WORKSTATION_SUPPORT_CORRECTION";
    static Transform generated;
    static Material frameMat, footMat;

    [MenuItem("OCRA Lab/Repairs/Fix Floating Workstations + Loose Ergo Blocks (SAFE)")]
    public static void Apply()
    {
        var scene = SceneManager.GetActiveScene();
        var factory = GameObject.Find("FACTORY_01_PRODUCTION_AND_PACKING");
        if (!scene.IsValid() || !scene.isLoaded || factory == null)
        {
            EditorUtility.DisplayDialog("Workstation support repair",
                "Open the existing OCRA_Manufacturing_Warehouse scene first. No changes made.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Fix workstation supports",
            "This repair touches only the two existing packing bench support frames, the source/destination lift-table supports, and obsolete floating ergonomic marker objects. It will not move conveyors, X-ray, palletiser, racks, guards, worker, XR, motion capture or production controls. Save a backup first.",
            "Apply safe repair", "Cancel")) return;

        var old = GameObject.Find(GeneratedRoot);
        if (old != null) Undo.DestroyObjectImmediate(old);

        generated = new GameObject(GeneratedRoot).transform;
        Undo.RegisterCreatedObjectUndo(generated.gameObject, "OCRA workstation support correction");
        generated.SetParent(factory.transform, false);
        generated.localPosition = Vector3.zero;
        generated.localRotation = Quaternion.identity;
        generated.localScale = Vector3.one;

        frameMat = MakeMat("OCRA workstation support frame", new Color(.16f,.19f,.21f), .55f);
        footMat = MakeMat("OCRA workstation support foot", new Color(.38f,.42f,.44f), .7f);

        int benches = 0, platforms = 0;
        Transform[] all = factory.GetComponentsInChildren<Transform>(true);

        // Existing bench tops are the authoritative work-surface geometry.
        foreach (Transform t in all)
        {
            if (t == null || t.name != "Height-adjustable packing bench top") continue;
            Renderer r = t.GetComponent<Renderer>();
            if (r == null) continue;
            RebuildSupportFrame(r.bounds, "Packing bench support", true);
            benches++;
        }

        // The source and destination platforms are distinct from the bench tops.
        foreach (Transform t in all)
        {
            if (t == null) continue;
            if (t.name != "Height adjustable source lift platform" &&
                t.name != "Height adjustable destination stand") continue;
            Renderer r = t.GetComponent<Renderer>();
            if (r == null) continue;
            RebuildSupportFrame(r.bounds,
                t.name == "Height adjustable source lift platform" ? "Source lift support" : "Destination stand support",
                false);
            platforms++;
        }

        RemoveObsoleteFloatingMarkers(factory);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        EditorUtility.DisplayDialog("Workstation support repair applied",
            "Support frames rebuilt under " + benches + " packing benches and " + platforms +
            " source/destination platforms. Obsolete hand-marker cubes and reach discs removed. " +
            "No conveyor or machine geometry was moved. Inspect both workcells in Scene view and test the worker route.",
            "OK");
    }

    static Material MakeMat(string name, Color color, float metallic)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit");
        if (s == null) s = Shader.Find("Standard");
        if (s == null) return null;
        var m = new Material(s);
        m.name = name;
        m.color = color;
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        return m;
    }

    static void RebuildSupportFrame(Bounds b, string prefix, bool bench)
    {
        // Four visible posts terminate exactly at the underside of the existing work surface.
        float bottom = b.min.y;
        float height = Mathf.Max(.12f, bottom - .035f);
        float post = bench ? .075f : .065f;
        float insetX = Mathf.Min(.12f, b.extents.x * .18f);
        float insetZ = Mathf.Min(.12f, b.extents.z * .18f);
        float[] xs = { b.min.x + insetX + post * .5f, b.max.x - insetX - post * .5f };
        float[] zs = { b.min.z + insetZ + post * .5f, b.max.z - insetZ - post * .5f };

        // Add four posts with floor plates. Existing undersurface and equipment remain untouched.
        foreach (float x in xs)
        foreach (float z in zs)
        {
            MakeCube(prefix + " floor post", new Vector3(x, .035f + height * .5f, z),
                new Vector3(post, height, post), frameMat);
            MakeCube(prefix + " anchor foot", new Vector3(x, .025f, z),
                new Vector3(post * 2.2f, .05f, post * 2.2f), footMat);
        }

        // Tie the posts together at the lower third to make the frame read as a real fabricated stand.
        float railY = Mathf.Max(.12f, height * .32f);
        float railH = .045f;
        float spanX = Mathf.Max(.1f, xs[1] - xs[0] - post);
        float spanZ = Mathf.Max(.1f, zs[1] - zs[0] - post);
        foreach (float z in zs)
            MakeCube(prefix + " longitudinal stretcher",
                new Vector3((xs[0] + xs[1]) * .5f, .035f + railY, z),
                new Vector3(spanX, railH, post * .72f), frameMat);
        foreach (float x in xs)
            MakeCube(prefix + " transverse stretcher",
                new Vector3(x, .035f + railY, (zs[0] + zs[1]) * .5f),
                new Vector3(post * .72f, railH, spanZ), frameMat);
    }

    static void MakeCube(string name, Vector3 worldPos, Vector3 size, Material mat)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(generated, true);
        g.transform.position = worldPos;
        g.transform.rotation = Quaternion.identity;
        g.transform.localScale = size;
        var r = g.GetComponent<Renderer>();
        if (r != null && mat != null) r.sharedMaterial = mat;
        Undo.RegisterCreatedObjectUndo(g, "Create workstation support");
    }

    static void RemoveObsoleteFloatingMarkers(GameObject factory)
    {
        var names = new HashSet<string> {
            "Hand approach marker left", "Hand approach marker right",
            "Ergonomic reach ring", "Ergonomic reach ring 0.50m", "Ergonomic reach ring 0.82m",
            "OCRA neutral reach reference", "OCRA extended reach reference",
            "OCRA SOURCE position marker", "OCRA PLACE position marker"
        };
        var all = factory.GetComponentsInChildren<Transform>(true);
        for (int i = all.Length - 1; i >= 0; --i)
        {
            Transform t = all[i];
            if (t == null || !names.Contains(t.name)) continue;
            Undo.DestroyObjectImmediate(t.gameObject);
        }
    }
}
#endif
