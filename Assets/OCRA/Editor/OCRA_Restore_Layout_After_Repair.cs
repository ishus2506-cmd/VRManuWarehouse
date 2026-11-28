#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using System;

/// <summary>Reverses only the 26-Nov real-repair geometry that damaged the existing line.</summary>
public static class OCRA_Restore_Layout_After_Repair
{
    const string RepairRoot = "OCRA_REAL_LAYOUT_REPAIR_20261126";

    [MenuItem("OCRA Lab/Repairs/RESTORE Conveyor + Palletiser Guard + Rack (Undo Last Repair)")]
    public static void Restore()
    {
        var scene = SceneManager.GetActiveScene();
        var factory = GameObject.Find("FACTORY_01_PRODUCTION_AND_PACKING");
        if (!scene.IsValid() || !scene.isLoaded || factory == null)
        {
            EditorUtility.DisplayDialog("Restore layout", "Open the existing OCRA warehouse scene first. No changes made.", "OK");
            return;
        }
        // This legacy recovery action resets the gate and wall cabinets to the old
        // builder coordinates. Do not let it silently undo the newer 2026 repair pass.
        if (GameObject.Find("OCRA_2026_SCOPE_REPAIR") != null)
        {
            EditorUtility.DisplayDialog("Restore blocked",
                "The OCRA 2026 scope repair is active. This legacy restore would undo its worker gate and wall-mounted cabinet corrections. No changes were made.",
                "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Undo the last repair geometry",
            "This removes the bad diagonal/added conveyor geometry, restores the original packing merge and pack outfeed, rebuilds the deleted palletiser left-side mesh, restores the original green access gate and cabinet positions, and removes the storage rack row placed inside the palletiser cage. It does not touch the worker, XR rig, route, recorder, controller, X-ray machine, or original conveyor objects.",
            "Restore original layout", "Cancel")) return;

        // Remove only geometry created by the failed repair.
        var repairRoot = GameObject.Find(RepairRoot);
        if (repairRoot) Undo.DestroyObjectImmediate(repairRoot);

        // The failed repair disabled these original conveyors by disabling their renderers/colliders.
        RestoreFamily(factory.transform, "Packing merge conveyor");
        RestoreFamily(factory.transform, "Pack outfeed conveyor");

        // Restore the palletiser's west-side fence elements deleted by the prior repair.
        RestorePalletiserWestFence(factory.transform);

        // Restore exact original builder positions/scales for the access gate and safety cabinets.
        RestoreTransform(factory.transform, "OCRA cell access gate", new Vector3(0f,.65f,-1.8f), new Vector3(.9f,1.3f,.06f));
        RestoreTransform(factory.transform, "First aid station", new Vector3(19f,1f,12.8f), new Vector3(.75f,1.3f,.3f));
        RestoreTransform(factory.transform, "Fire extinguisher cabinet", new Vector3(-19f,1f,12.8f), new Vector3(.65f,1.4f,.3f));

        // This original rack row was authored inside the palletiser's guarded footprint (x=16..24,z=4..11).
        // Remove only that row; retain the separate rack row on the west side of the warehouse.
        RemoveRackRowInsidePalletiser(factory.transform);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        EditorUtility.DisplayDialog("Layout restored",
            "The failed repair geometry has been removed and the original conveyor paths and palletiser guard restored. The rack row inside the palletiser cell has been removed. Review the scene before making any further layout changes.", "OK");
    }

    static void RestoreFamily(Transform parent, string prefix)
    {
        foreach (var t in parent.GetComponentsInChildren<Transform>(true))
        {
            if (t == null || !t.name.StartsWith(prefix, StringComparison.Ordinal)) continue;
            var r = t.GetComponent<Renderer>(); if (r) r.enabled = true;
            var c = t.GetComponent<Collider>(); if (c) c.enabled = true;
        }
    }

    static void RestoreTransform(Transform parent, string objectName, Vector3 worldPos, Vector3 localScale)
    {
        var t = Find(parent, objectName);
        if (!t) return;
        Undo.RecordObject(t, "Restore original warehouse object transform");
        t.position = worldPos;
        t.localScale = localScale;
        t.gameObject.SetActive(true);
    }

    static void RestorePalletiserWestFence(Transform parent)
    {
        // Clone adjacent intact original components so the original mesh/materials/colliders are retained.
        // West side is x=16; the intact east side is x=24.
        var postTemplate = FindAt(parent, "Palletizer perimeter fence post", new Vector3(16f,1.1f,4f), .15f);
        if (postTemplate)
        {
            foreach (float z in new float[] {5f,6f,7f})
                CloneAt(postTemplate, new Vector3(16f,1.1f,z));
        }

        // Recreate the west-side vertical mesh wires removed in the transfer aperture.
        for (float z=5.2f; z<=7.001f; z+=.25f)
        {
            var template = FindAt(parent, "Palletizer right side mesh vertical wire", new Vector3(24f,1.1f,z), .16f);
            if (template) CloneAt(template, new Vector3(16f,1.1f,z));
        }

        // The previous script accidentally deleted ALL west-side horizontal mesh wires.
        for (float y=.30f; y<2.0f; y+=.18f)
        {
            var template = FindAt(parent, "Palletizer right side horizontal mesh", new Vector3(24f,y,7.5f), .16f);
            if (template) CloneAt(template, new Vector3(16f,y,7.5f));
        }
    }

    static void RemoveRackRowInsidePalletiser(Transform parent)
    {
        string[] names = {"Selective rack upright", "Rack base plate", "Rack orange beam", "Rack mesh deck", "Rack stored carton", "Rack rear load stop", "Rack end-of-aisle guard"};
        var all = parent.GetComponentsInChildren<Transform>(true);
        for (int i=all.Length-1; i>=0; --i)
        {
            var t=all[i]; if (!t) continue;
            bool match=false;
            foreach (var n in names) if (t.name == n) { match=true; break; }
            if (!match) continue;
            Vector3 p=t.position;
            if (p.x>=15.4f && p.x<=24.6f && p.z>=5.2f && p.z<=6.8f)
                Undo.DestroyObjectImmediate(t.gameObject);
        }
    }

    static Transform Find(Transform parent, string name)
    {
        foreach (var t in parent.GetComponentsInChildren<Transform>(true)) if (t && t.name==name) return t;
        return null;
    }

    static Transform FindAt(Transform parent, string name, Vector3 target, float tolerance)
    {
        Transform best=null; float bestD=float.MaxValue;
        foreach (var t in parent.GetComponentsInChildren<Transform>(true))
        {
            if (!t || t.name!=name) continue;
            float d=Vector3.Distance(t.position,target);
            if (d<bestD) {bestD=d; best=t;}
        }
        return bestD<=tolerance ? best : null;
    }

    static void CloneAt(Transform template, Vector3 worldPos)
    {
        // Avoid duplicates if this recovery menu is run again.
        foreach (var t in template.parent.GetComponentsInChildren<Transform>(true))
            if (t && t.name==template.name && Vector3.Distance(t.position,worldPos)<.035f) return;
        var clone=UnityEngine.Object.Instantiate(template.gameObject, template.parent);
        clone.name=template.name;
        clone.transform.position=worldPos;
        Undo.RegisterCreatedObjectUndo(clone, "Restore palletiser safety mesh");
    }
}
#endif
