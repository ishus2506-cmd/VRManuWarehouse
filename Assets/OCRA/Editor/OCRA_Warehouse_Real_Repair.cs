#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

/// <summary>
/// Repairs the existing OCRA warehouse in-place. It does not invoke the destructive builder,
/// replace the scene, move the XR rig, or touch the worker route / action recorder.
/// All generated geometry is grouped under one idempotent root.
/// </summary>
public static class OCRA_Warehouse_Real_Repair
{
    const string RootName = "OCRA_REAL_LAYOUT_REPAIR_20261126";
    static Transform root;
    static Material dark, steel, roller, yellow, green, red, white, blue, orange;

    [MenuItem("OCRA Lab/Repairs/Apply Complete Physical Layout + Safety + OCRA Repair")]
    public static void Apply()
    {
        var scene = SceneManager.GetActiveScene();
        var factory = GameObject.Find("FACTORY_01_PRODUCTION_AND_PACKING");
        if (!scene.IsValid() || !scene.isLoaded || factory == null)
        {
            EditorUtility.DisplayDialog("OCRA repair", "Open the existing OCRA_Manufacturing_Warehouse scene first. No changes made.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Complete warehouse repair",
            "This edits the currently open scene in-place. It will remove the floating hand markers / oversized reach discs, correct the green access gate and wall safety cabinets, route product through the sealer before inspection, add the guarded inspection-to-palletiser transfer and extend finished-pallet outfeed. It preserves the XR rig, worker route, motion capture, action recorder and production controller. Save a GitHub commit/backup first.",
            "Apply repair", "Cancel")) return;

        // Remove only prior assistant-generated additions. Never call OCRAWarehouseBuilder.Build().
        DestroyRoot("OCRA_COMPLETE_PROCESS_SAFETY_ERGONOMICS_UPGRADE");
        DestroyRoot("OCRA_PHYSICAL_FLOW_REFINEMENT");
        DestroyRoot("OCRA_PROCESS_SEQUENCE_AND_ASSESSMENT_ADDITIONS");
        DestroyRoot("OCRA_ADDITIVE_PROCESS_FLOW_MARKINGS_V1");
        DestroyRoot(RootName);

        root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "OCRA complete physical layout repair");
        root.position = Vector3.zero;
        dark = MakeMat("OCRA repair dark steel", new Color(.08f,.10f,.12f), .55f);
        steel = MakeMat("OCRA repair galvanised steel", new Color(.43f,.49f,.53f), .65f);
        roller = MakeMat("OCRA repair stainless rollers", new Color(.68f,.72f,.74f), .8f);
        yellow = MakeMat("OCRA repair safety yellow", new Color(1f,.68f,.02f));
        green = MakeMat("OCRA repair safety green", new Color(.03f,.42f,.16f));
        red = MakeMat("OCRA repair emergency red", new Color(.72f,.025f,.02f));
        white = MakeMat("OCRA repair white", new Color(.92f,.93f,.91f));
        blue = MakeMat("OCRA repair machine blue", new Color(.035f,.16f,.32f));
        orange = MakeMat("OCRA repair amber", new Color(1f,.34f,.01f));

        RemoveFloatingErgoMarkers(factory);
        ReplaceAccessGate(factory);
        CorrectSafetyCabinets(factory);
        ReRoutePackingThroughSealer(factory);
        BuildGuardedInspectionTransfer(factory);
        ExtendFinishedPalletOutfeed();
        AddPhysicalSafetyPictograms();
        AddAssessmentVolumes();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("OCRA repair applied",
            "The in-place repair has been generated. Review the full line from a top-down Scene view, then test the existing worker route and conveyor/controller behaviour in Play mode. No validated OCRA score is claimed; the added zones log exposure events for later analysis.", "OK");
    }

    static Material MakeMat(string name, Color color, float metallic = 0f)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit");
        if (s == null) s = Shader.Find("Standard");
        if (s == null) return null;
        var m = new Material(s) { name = name, color = color };
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        return m;
    }

    static void DestroyRoot(string name)
    {
        var g = GameObject.Find(name);
        if (g != null) Undo.DestroyObjectImmediate(g);
    }

    static void RemoveFloatingErgoMarkers(GameObject factory)
    {
        // These are the exact unsupported cubes/discs created by earlier builder iterations.
        var removeNames = new HashSet<string> {
            "Hand approach marker left", "Hand approach marker right",
            "Ergonomic reach ring", "Ergonomic reach ring 0.50m", "Ergonomic reach ring 0.82m",
            "OCRA neutral reach reference", "OCRA extended reach reference",
            "OCRA SOURCE position marker", "OCRA PLACE position marker"
        };
        var all = factory.GetComponentsInChildren<Transform>(true);
        for (int i = all.Length - 1; i >= 0; --i)
        {
            var t = all[i];
            if (t != null && removeNames.Contains(t.name)) Undo.DestroyObjectImmediate(t.gameObject);
        }
        // Remove only obsolete text labels from the original process floor; retain safety labels.
        var texts = factory.GetComponentsInChildren<TextMesh>(true);
        foreach (var tm in texts)
        {
            string s = (tm.text ?? string.Empty).ToUpperInvariant();
            if (s.Contains("PICK") || s.Contains("PLACE") || s.Contains("MOCAP ORIGIN") ||
                s.Contains("MANUAL PACKING") || s.Contains("RECEIVING / INBOUND") ||
                s.Contains("QUALITY INSPECTION") || s.Contains("PICK / COMPONENT FEED") ||
                s.Contains("FINISHED GOODS / OUTBOUND"))
                Undo.DestroyObjectImmediate(tm.gameObject);
        }
    }

    static void ReplaceAccessGate(GameObject factory)
    {
        var gate = FindChild(factory.transform, "OCRA cell access gate");
        if (gate != null)
        {
            Vector3 p = gate.transform.position;
            Undo.DestroyObjectImmediate(gate.gameObject);
            // Open, floor-supported gate frame. No solid green slab across the worker route.
            Cube("OCRA open gate left post", p + new Vector3(-.42f,.66f,0), new Vector3(.07f,1.32f,.08f), green);
            Cube("OCRA open gate right post", p + new Vector3(.42f,.66f,0), new Vector3(.07f,1.32f,.08f), green);
            Cube("OCRA open gate top rail", p + new Vector3(0,1.29f,0), new Vector3(.84f,.07f,.08f), green);
            Cube("OCRA open gate lower kick rail", p + new Vector3(0,.12f,0), new Vector3(.84f,.12f,.08f), green);
        }
    }

    static void CorrectSafetyCabinets(GameObject factory)
    {
        // The builder put these in the open floor. Mount them against the north wall instead.
        MoveAndResize(factory, "First aid station", new Vector3(18.6f,1.05f,14.72f), new Vector3(.68f,1.05f,.18f));
        MoveAndResize(factory, "Fire extinguisher cabinet", new Vector3(-18.6f,1.05f,14.72f), new Vector3(.62f,1.05f,.18f));
    }

    static void MoveAndResize(GameObject rootObject, string name, Vector3 pos, Vector3 scale)
    {
        var t = FindChild(rootObject.transform, name);
        if (t == null) return;
        Undo.RecordObject(t, "Mount safety cabinet on wall");
        t.position = pos;
        t.localScale = scale;
    }

    static void ReRoutePackingThroughSealer(GameObject factory)
    {
        // The existing pack-feed line ends at x=9,z=3. The sealer infeed/outfeed rollers
        // are at x=12.0 and x=14.4,z=3. The old merge conveyor bypassed the sealer.
        // Hide (do not destroy) that bypass and the unrelated dangling pack-outfeed branch.
        SetFamilyVisible(factory.transform, "Packing merge conveyor", false);
        SetFamilyVisible(factory.transform, "Pack outfeed conveyor", false);

        // Feed from the existing pack conveyor into the sealer infeed.
        Conveyor("Pack-to-sealer transfer", new Vector3(9.0f,.78f,3.0f), new Vector3(11.48f,.78f,3.0f), .96f);
        // Sealer outfeed turns diagonally into the inspection mainline at x=9,z=6.1.
        // This makes the sealer part of the product route rather than an isolated side prop.
        Conveyor("Sealer-to-inspection merge", new Vector3(14.92f,.78f,3.0f), new Vector3(9.0f,.78f,6.1f), .96f);
        // Existing X-ray/barcode mainline continues east from x=9 to x=16 at z=6.1.
    }

    static void BuildGuardedInspectionTransfer(GameObject factory)
    {
        // Open a controlled product-transfer aperture in the palletiser west-side fence.
        // Remove only west-side fence elements in the conveyor aperture (x=16, z=5.25..6.95).
        var all = factory.GetComponentsInChildren<Transform>(true);
        for (int i = all.Length - 1; i >= 0; --i)
        {
            var t = all[i]; if (t == null) continue;
            if (t.name == "Palletizer perimeter fence post" && Mathf.Abs(t.position.x - 16f) < .08f && t.position.z >= 5f && t.position.z <= 7.1f)
                Undo.DestroyObjectImmediate(t.gameObject);
            else if (t.name == "Palletizer left side mesh vertical wire" && Mathf.Abs(t.position.x - 16f) < .08f && t.position.z >= 5.15f && t.position.z <= 7.05f)
                Undo.DestroyObjectImmediate(t.gameObject);
            else if (t.name == "Palletizer left side horizontal mesh" && Mathf.Abs(t.position.x - 16f) < .08f)
                Undo.DestroyObjectImmediate(t.gameObject);
        }
        // Transfer conveyor crosses the fence plane inside a side-guarded tunnel.
        Conveyor("Accepted inspection palletiser feed", new Vector3(16.0f,.78f,6.1f), new Vector3(19.15f,.78f,6.1f), 1.0f);
        // Side guards and roof mesh run along X; ends stay open for product flow.
        foreach (float z in new float[] { 5.48f, 6.72f })
        {
            Cube("Accepted transfer tunnel side lower rail", new Vector3(17.55f,.20f,z), new Vector3(3.1f,.12f,.07f), yellow);
            Cube("Accepted transfer tunnel side upper rail", new Vector3(17.55f,2.08f,z), new Vector3(3.1f,.10f,.07f), yellow);
            for (float x=16.1f; x<=19.0f; x+=.22f)
                Cube("Accepted transfer tunnel mesh upright", new Vector3(x,1.12f,z), new Vector3(.012f,1.72f,.012f), dark);
            for (float y=.38f; y<=1.95f; y+=.18f)
                Cube("Accepted transfer tunnel mesh rail", new Vector3(17.55f,y,z), new Vector3(3.0f,.012f,.012f), dark);
        }
        Cube("Accepted transfer tunnel roof rail left", new Vector3(17.55f,2.12f,5.48f), new Vector3(3.1f,.08f,.08f), yellow);
        Cube("Accepted transfer tunnel roof rail right", new Vector3(17.55f,2.12f,6.72f), new Vector3(3.1f,.08f,.08f), yellow);
        for (float x=16.1f; x<=19.0f; x+=.16f)
            Cube("Accepted transfer tunnel roof mesh", new Vector3(x,2.08f,6.1f), new Vector3(.012f,.012f,1.18f), dark);
        // Turn the accepted carton stream toward the palletiser turntable.
        Conveyor("Accepted product turntable approach", new Vector3(19.15f,.78f,6.1f), new Vector3(20.0f,.78f,5.1f), 1.0f);
    }

    static void ExtendFinishedPalletOutfeed()
    {
        // Existing guarded outfeed ends at z=0.6; continue it to the actual finished-pallet buffer.
        Conveyor("Finished pallet outfeed extension", new Vector3(20.0f,.78f,.62f), new Vector3(20.0f,.78f,-7.55f), 1.28f);
        Conveyor("Finished pallet staging transfer", new Vector3(20.0f,.78f,-7.55f), new Vector3(17.4f,.78f,-8.35f), 1.28f);
        // Floor-anchored stop rails align pallets with the existing four pallet positions.
        Cube("Finished pallet stop left", new Vector3(16.65f,.18f,-8.65f), new Vector3(.08f,.30f,1.2f), yellow);
        Cube("Finished pallet stop right", new Vector3(18.15f,.18f,-8.65f), new Vector3(.08f,.30f,1.2f), yellow);
    }

    static void AddPhysicalSafetyPictograms()
    {
        // Compact pictograms only: no floating labels, TextMesh or giant boards.
        // Yellow hazard triangles mounted to existing equipment-side guard locations.
        HazardPictogram("Packing pinch hazard pictogram", new Vector3(6.8f,1.55f,2.12f));
        HazardPictogram("Sealer pinch hazard pictogram", new Vector3(13.2f,1.85f,2.36f));
        HazardPictogram("Xray restricted access pictogram", new Vector3(11.0f,2.12f,5.18f));
        // First-aid and fire cabinets retain their red/green body colour as a visible cue.
        // Existing red/amber/green stack lights and E-stops remain in place; do not duplicate them.
    }

    static void HazardPictogram(string name, Vector3 p)
    {
        Cube(name+" yellow plate", p, new Vector3(.32f,.28f,.035f), yellow);
        // Black exclamation mark pictogram, built from simple geometry, not text.
        Cube(name+" black stem", p+new Vector3(0,.025f,-.022f), new Vector3(.035f,.12f,.012f), dark);
        Cube(name+" black dot", p+new Vector3(0,-.075f,-.022f), new Vector3(.04f,.035f,.012f), dark);
    }

    static void AddAssessmentVolumes()
    {
        // Trigger boxes are invisible; they log entries/exits and exposure duration for the XR worker.
        Assessment("OCRA_WORKSTATION_A", "5 kg repetitive manual handling, station A", new Vector3(4f,1.0f,.8f), new Vector3(3.6f,2.0f,3.2f));
        Assessment("OCRA_WORKSTATION_B", "5 kg repetitive manual handling, station B", new Vector3(10f,1.0f,.8f), new Vector3(3.6f,2.0f,3.2f));
        Assessment("PACK_FEED_PINCH", "Packing conveyor transfer nip point", new Vector3(6.8f,1.0f,2.9f), new Vector3(.85f,1.8f,.8f));
        Assessment("SEALER_INFEED_PINCH", "Carton sealer infeed nip point", new Vector3(12.0f,1.0f,3.0f), new Vector3(.8f,1.8f,1.0f));
        Assessment("XRAY_INFEED_PINCH", "X-ray inspection infeed hazard", new Vector3(10.0f,1.0f,6.1f), new Vector3(.8f,1.8f,1.0f));
        Assessment("PALLETISER_RESTRICTED", "Guarded palletiser restricted zone", new Vector3(20f,1.0f,7.5f), new Vector3(7.4f,2.0f,6.4f));
    }

    static void Assessment(string code, string description, Vector3 center, Vector3 size)
    {
        var go = new GameObject("OCRA_ASSESSMENT_ZONE_"+code);
        go.transform.SetParent(root,false); go.transform.position=center;
        var c = go.AddComponent<BoxCollider>(); c.isTrigger=true; c.size=size;
        var log = go.AddComponent<OCRAZoneAssessmentLogger>();
        log.zoneCode=code; log.zoneDescription=description;
    }

    static void Conveyor(string name, Vector3 a, Vector3 b, float width)
    {
        Vector3 d=b-a; float length=d.magnitude; if(length<.15f)return;
        Vector3 dir=d.normalized; Vector3 side=Vector3.Cross(Vector3.up,dir).normalized; Vector3 mid=(a+b)*.5f;
        var bed=Cube(name+" continuous dark roller bed",mid+Vector3.down*.035f,new Vector3(width,.12f,length),dark);
        bed.transform.rotation=Quaternion.LookRotation(dir,Vector3.up);
        foreach(int s in new int[]{-1,1})
        {
            var rail=Cube(name+" stainless side channel",mid+side*s*(width*.5f+.035f),new Vector3(.07f,.16f,length),steel);
            rail.transform.rotation=Quaternion.LookRotation(dir,Vector3.up);
        }
        int rollers=Mathf.Max(3,Mathf.CeilToInt(length/.30f));
        for(int i=0;i<=rollers;i++)
        {
            Vector3 p=Vector3.Lerp(a,b,(float)i/rollers); p.y=.845f;
            var r=GameObject.CreatePrimitive(PrimitiveType.Cylinder); r.name=name+" stainless roller"; r.transform.SetParent(root,false);
            r.transform.position=p; r.transform.rotation=Quaternion.FromToRotation(Vector3.up,side);
            r.transform.localScale=new Vector3(.052f,width-.10f,.052f);
            if(roller)r.GetComponent<Renderer>().sharedMaterial=roller;
        }
        int legs=Mathf.Max(1,Mathf.CeilToInt(length/1.35f));
        for(int i=0;i<=legs;i++)
        {
            Vector3 p=Vector3.Lerp(a,b,(float)i/legs);
            foreach(int s in new int[]{-1,1})
            {
                Vector3 q=p+side*s*width*.34f;
                Cube(name+" floor anchored leg",new Vector3(q.x,.40f,q.z),new Vector3(.075f,.78f,.075f),dark);
                Cube(name+" bolted foot plate",new Vector3(q.x,.045f,q.z),new Vector3(.20f,.07f,.20f),steel);
            }
        }
    }

    static GameObject Cube(string name, Vector3 p, Vector3 scale, Material mat)
    {
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube); g.name=name; g.transform.SetParent(root,false);
        g.transform.position=p; g.transform.localScale=scale;
        var r=g.GetComponent<Renderer>(); if(r && mat)r.sharedMaterial=mat;
        return g;
    }

    static void SetFamilyVisible(Transform parent, string prefix, bool visible)
    {
        var all=parent.GetComponentsInChildren<Transform>(true);
        foreach(var t in all)
        {
            if(t==null || !t.name.StartsWith(prefix))continue;
            var r=t.GetComponent<Renderer>(); if(r)r.enabled=visible;
            var c=t.GetComponent<Collider>(); if(c)c.enabled=visible;
        }
    }

    static Transform FindChild(Transform parent, string name)
    {
        foreach(var t in parent.GetComponentsInChildren<Transform>(true)) if(t.name==name)return t;
        return null;
    }
}
#endif
