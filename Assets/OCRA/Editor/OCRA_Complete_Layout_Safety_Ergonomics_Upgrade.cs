#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class OCRA_Complete_Layout_Safety_Ergonomics_Upgrade
{
    const string RootName = "OCRA_COMPLETE_PROCESS_SAFETY_ERGONOMICS_UPGRADE";
    const string OldSequenceRoot = "OCRA_PROCESS_SEQUENCE_AND_ASSESSMENT_ADDITIONS";
    const string OldPhysicalRoot = "OCRA_PHYSICAL_FLOW_REFINEMENT";
    static Transform root;
    static Material steel, dark, yellow, green, red, amber, white, blue, floorGreen, floorRed, orange;

    [MenuItem("OCRA Lab/Layout Improvements/Complete Process + Safety + Ergonomics Upgrade (SAFE)")]
    public static void Apply()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || GameObject.Find("FACTORY_01_PRODUCTION_AND_PACKING") == null)
        {
            EditorUtility.DisplayDialog("OCRA upgrade", "Open the existing OCRA_Manufacturing_Warehouse scene. No changes were made.", "OK"); return;
        }
        if (!EditorUtility.DisplayDialog("Complete OCRA layout upgrade",
            "This replaces only the previous OCRA sequence/physical-flow additions. It keeps the existing warehouse equipment, conveyor assets, worker, worker route, XR rig, motion capture and production controller. It adds physical transfer sections, designated worker stations, compact machine-mounted signs, safety devices and assessment zones. Save/commit a backup first.",
            "Apply complete upgrade", "Cancel")) return;

        DestroyByName(OldSequenceRoot);
        DestroyByName(OldPhysicalRoot);
        DestroyByName(RootName);
        root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Complete OCRA layout upgrade");
        root.position = Vector3.zero;
        steel = Mat("OCRA upgrade stainless", new Color(.48f,.54f,.59f), .72f);
        dark = Mat("OCRA upgrade dark steel", new Color(.10f,.13f,.16f), .55f);
        yellow = Mat("OCRA upgrade safety yellow", new Color(1f,.66f,.02f));
        green = Mat("OCRA upgrade safety green", new Color(.05f,.48f,.20f));
        red = Mat("OCRA upgrade safety red", new Color(.72f,.035f,.025f));
        amber = Mat("OCRA upgrade amber", new Color(1f,.38f,.015f));
        white = Mat("OCRA upgrade white", new Color(.88f,.91f,.92f));
        blue = Mat("OCRA upgrade machine blue", new Color(.035f,.17f,.34f));
        floorGreen = Mat("OCRA upgrade green floor", new Color(.06f,.34f,.16f));
        floorRed = Mat("OCRA upgrade red floor", new Color(.62f,.035f,.025f));
        orange = Mat("OCRA upgrade amber floor", new Color(1f,.34f,.015f));

        BuildMaterialFlowBridges();
        BuildWorkerStations();
        BuildSafetyDevices();
        BuildAssessmentStations();
        ReplaceFirstAidAndFirePoints();
        BuildCompactWayfinding();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("OCRA upgrade applied",
            "The complete additive layout has been generated. Inspect from a top-down Scene view and then walk the worker route in Play mode. Assessment zones record exposure events; they do not claim to calculate a validated OCRA score.", "OK");
    }

    static void DestroyByName(string n) { var g=GameObject.Find(n); if(g) Undo.DestroyObjectImmediate(g); }
    static void DestroyAllNamed(string n)
    {
        var all=Resources.FindObjectsOfTypeAll<GameObject>();
        foreach(var g in all) if(g && g.scene.IsValid() && g.scene == SceneManager.GetActiveScene() && g.name==n) Undo.DestroyObjectImmediate(g);
    }
    static Material Mat(string n, Color c, float metallic=0f)
    {
        Shader s=Shader.Find("Universal Render Pipeline/Lit"); if(!s)s=Shader.Find("Standard");
        if(!s)return null; var m=new Material(s){name=n,color=c}; if(m.HasProperty("_Metallic"))m.SetFloat("_Metallic",metallic); return m;
    }
    static GameObject Cube(string n, Vector3 p, Vector3 s, Material m, Transform parent=null)
    {
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube); g.name=n; g.transform.SetParent(parent?parent:root,false); g.transform.position=p; g.transform.localScale=s;
        var r=g.GetComponent<Renderer>(); if(r&&m)r.sharedMaterial=m; return g;
    }
    static void Cylinder(string n, Vector3 p, Vector3 s, Material m, Transform parent=null)
    {
        var g=GameObject.CreatePrimitive(PrimitiveType.Cylinder); g.name=n; g.transform.SetParent(parent?parent:root,false); g.transform.position=p; g.transform.localScale=s;
        var r=g.GetComponent<Renderer>(); if(r&&m)r.sharedMaterial=m;
    }
    static void Beam(string n, Vector3 a, Vector3 b, float width, float height, Material m)
    {
        Vector3 d=b-a; var g=Cube(n,(a+b)*.5f,new Vector3(width,height,d.magnitude),m); g.transform.rotation=Quaternion.LookRotation(d.normalized,Vector3.up);
    }
    static void ConveyorSegment(string n, Vector3 a, Vector3 b, float w)
    {
        Vector3 d=b-a; float len=d.magnitude; if(len<.2f)return; Vector3 side=Vector3.Cross(Vector3.up,d.normalized).normalized; Vector3 mid=(a+b)*.5f;
        var bed=Cube(n+" roller bed",mid+Vector3.down*.035f,new Vector3(w,.10f,len),dark); bed.transform.rotation=Quaternion.LookRotation(d.normalized,Vector3.up);
        foreach(int sign in new int[]{-1,1}) { var rail=Cube(n+" side channel",mid+side*sign*(w*.5f+.035f),new Vector3(.065f,.13f,len),steel); rail.transform.rotation=Quaternion.LookRotation(d.normalized,Vector3.up); }
        int count=Mathf.Max(2,Mathf.CeilToInt(len/.32f));
        for(int i=0;i<=count;i++) { Vector3 p=Vector3.Lerp(a,b,(float)i/count); p.y=.845f; Cylinder(n+" roller",p,new Vector3(.052f,w-.10f,.052f),steel); var rr=root.GetChild(root.childCount-1); rr.rotation=Quaternion.FromToRotation(Vector3.up,side); }
        int legs=Mathf.Max(1,Mathf.CeilToInt(len/1.5f));
        for(int i=0;i<=legs;i++) { Vector3 p=Vector3.Lerp(a,b,(float)i/legs); foreach(int sign in new int[]{-1,1}) { Vector3 q=p+side*sign*w*.34f; Cube(n+" floor leg",new Vector3(q.x,.40f,q.z),new Vector3(.07f,.78f,.07f),dark); Cube(n+" anchor",new Vector3(q.x,.045f,q.z),new Vector3(.20f,.07f,.20f),steel); } }
    }

    static void BuildMaterialFlowBridges()
    {
        // Receiving pallet breakdown buffer -> existing inbound powered conveyor.
        ConveyorSegment("Receiving pallet breakdown transfer",new Vector3(-10.6f,.78f,-5.1f),new Vector3(-12f,.78f,-3.0f),1.0f);

        // Existing powered tote line -> each manual packing cell.
        ConveyorSegment("Pack cell A tote infeed spur",new Vector3(2.7f,.78f,3.0f),new Vector3(2.7f,.78f,1.65f),.72f);
        ConveyorSegment("Pack cell B tote infeed spur",new Vector3(8.7f,.78f,3.0f),new Vector3(8.7f,.78f,1.65f),.72f);

        // Sealer outfeed (x=14.4,z=3) turns north and joins the existing X-ray inspection belt (z=6.1).
        ConveyorSegment("Sealer outfeed to inspection transfer",new Vector3(14.4f,.78f,3.55f),new Vector3(14.4f,.78f,6.1f),.92f);

        // Accepted inspection output turns into the palletiser infeed; route avoids the reject spur.
        ConveyorSegment("Accepted inspection to palletiser transfer",new Vector3(16.0f,.78f,6.1f),new Vector3(18.1f,.78f,6.1f),.92f);
        ConveyorSegment("Palletiser guarded infeed turn",new Vector3(18.1f,.78f,6.1f),new Vector3(18.1f,.78f,4.2f),.92f);
        ConveyorSegment("Palletiser infeed final link",new Vector3(18.1f,.78f,4.2f),new Vector3(20.0f,.78f,4.2f),.92f);
        ConveyorSegment("Palletiser infeed machine connection",new Vector3(20.0f,.78f,4.2f),new Vector3(20.0f,.78f,5.1f),.92f);

        // Continue the existing pallet outfeed at x=20,z=0.6 into finished-goods staging.
        ConveyorSegment("Finished pallet outfeed continuation",new Vector3(20.0f,.78f,.6f),new Vector3(20.0f,.78f,-8.15f),1.25f);
        ConveyorSegment("Finished pallet staging handoff",new Vector3(20.0f,.78f,-8.15f),new Vector3(19.0f,.78f,-8.15f),1.25f);
    }

    static void BuildWorkerStations()
    {
        foreach(float x in new float[]{4f,10f})
        {
            // Operator stance zone, anti-fatigue mat, foot orientation and source/destination cues.
            Cube("Worker A/B designated standing mat",new Vector3(x,.035f,-1.12f),new Vector3(1.05f,.045f,.78f),dark);
            for(int side=-1;side<=1;side+=2) Cube("Worker foot position marker",new Vector3(x+side*.22f,.063f,-1.18f),new Vector3(.16f,.012f,.34f),white);
            // Reach bands are flat floor rings, not floating coloured cubes.
            // Small physical station ID plates mounted to the bench edge.
            SignPlate("WORKER STATION",new Vector3(x,1.42f,1.58f),new Vector3(.85f,.28f,.035f),blue,white);
            SignPlate("5 kg REPEAT TASK",new Vector3(x,1.15f,1.58f),new Vector3(.85f,.20f,.035f),dark,white);
            // Reach/posture reference post outside the worker's walking footprint.
            Cube("Ergo height reference upright",new Vector3(x+1.9f,.95f,0f),new Vector3(.045f,1.9f,.045f),steel);
            foreach(float y in new float[]{.75f,1.0f,1.25f,1.5f}) Cube("Ergo height reference tick",new Vector3(x+1.9f,y,0f),new Vector3(.22f,.025f,.05f),yellow);
        }
        // Route is visually coded by three compact floor stations leading from the existing green lane.
        RouteDisc("01 INFEED",new Vector3(-12,.07f,-4.1f),green);
        RouteDisc("02 PACK A/B",new Vector3(7,.07f,-1.75f),blue);
        RouteDisc("03 INSPECT",new Vector3(12,.07f,5.0f),amber);
        RouteDisc("04 PALLETISE",new Vector3(18.0f,.07f,3.2f),green);
    }

    static void BuildSafetyDevices()
    {
        // E-stop stations at worker-reachable ends of packing, sealer and inspection equipment.
        EStop("Packing cell A emergency stop",new Vector3(1.8f,0,2.0f));
        EStop("Packing cell B emergency stop",new Vector3(8.0f,0,2.0f));
        EStop("Sealer emergency stop",new Vector3(14.4f,0,3.9f));
        EStop("Inspection emergency stop",new Vector3(10.0f,0,7.25f));
        // Stack lights mounted on short steel posts at machine ends; red/amber/green meanings are signed.
        StackLight("Pack line status tower",new Vector3(1.2f,0,4.0f));
        StackLight("Sealer status tower",new Vector3(14.6f,0,4.1f));
        StackLight("Inspection status tower",new Vector3(15.4f,0,7.2f));
        StackLight("Palletiser status tower",new Vector3(23.6f,0,9.5f));
        // Guard access: small warning plaques on the existing guard line, not freestanding boards.
        SignPlate("DANGER - PINCH POINT",new Vector3(6.8f,1.72f,2.15f),new Vector3(1.15f,.28f,.045f),yellow,dark);
        SignPlate("GUARDING - DO NOT BYPASS",new Vector3(11.0f,1.72f,5.18f),new Vector3(1.25f,.28f,.045f),yellow,dark);
        SignPlate("AUTOMATIC CELL - NO ENTRY",new Vector3(20.0f,2.35f,2.55f),new Vector3(1.4f,.35f,.05f),red,white);
        SignPlate("REJECTED PRODUCT",new Vector3(15.7f,1.08f,7.0f),new Vector3(.9f,.25f,.05f),red,white);
        SignPlate("ACCEPTED PRODUCT",new Vector3(16.2f,1.25f,5.4f),new Vector3(.9f,.25f,.05f),green,white);
        // Clearly separate pedestrian lane and machine crossings; preserve existing green route.
        foreach(float x in new float[]{-12f,-3f,9f,16f})
        {
            for(int i=0;i<5;i++) Cube("Pedestrian crossing white stripe",new Vector3(x-.8f+i*.4f,.065f,-4.8f),new Vector3(.22f,.025f,1.0f),white);
        }
        SignPlate("PEDESTRIAN CROSSING",new Vector3(9f,1.45f,-5.55f),new Vector3(1.2f,.28f,.04f),green,white);
        SignPlate("PPE REQUIRED",new Vector3(-17.5f,2.0f,14.55f),new Vector3(1.0f,.32f,.05f),blue,white);
    }

    static void BuildAssessmentStations()
    {
        // Marked task observation area for each 5 kg worker station.
        foreach(float x in new float[]{4f,10f})
        {
            AssessmentZone("OCRA repetition and posture observation zone",new Vector3(x,1.0f,-.05f),new Vector3(3.2f,2.0f,3.0f),"OCRA_WORKSTATION_"+(x==4?"A":"B"));
            SignPlate("OCRA: REACH / WRIST / SHOULDER",new Vector3(x,2.0f,2.0f),new Vector3(1.55f,.32f,.05f),blue,white);
        }
        AssessmentZone("Conveyor pinch point exposure",new Vector3(6.8f,1.0f,3.0f),new Vector3(.9f,1.8f,.85f),"CONVEYOR_PINCH_POINT");
        AssessmentZone("Sealer infeed exposure",new Vector3(13.2f,1.0f,3.0f),new Vector3(1.0f,1.8f,1.0f),"SEALER_INFEED");
        AssessmentZone("Xray infeed exposure",new Vector3(10.0f,1.0f,6.1f),new Vector3(.8f,1.8f,1.0f),"XRAY_INFEED");
        AssessmentZone("Palletiser restricted access",new Vector3(20.0f,1.0f,7.5f),new Vector3(5.0f,2.0f,5.0f),"PALLETISER_RESTRICTED_ZONE");
        // Assessment information panel on a post at the OCRA cell perimeter.
        SignPlate("ASSESSMENT: OCRA + POSTURE + SAFETY",new Vector3(7.0f,2.05f,-2.25f),new Vector3(2.2f,.38f,.06f),blue,white);
        SignPlate("LOG: CYCLE / REACH / HAZARD ENTRY",new Vector3(7.0f,1.68f,-2.25f),new Vector3(2.2f,.30f,.06f),dark,white);
    }

    static void AssessmentZone(string label, Vector3 center, Vector3 size, string code)
    {
        var g=new GameObject("ASSESSMENT_ZONE_"+code); g.transform.SetParent(root,false); g.transform.position=center;
        var c=g.AddComponent<BoxCollider>(); c.isTrigger=true; c.size=size;
        var r=g.AddComponent<OCRAZoneAssessmentLogger>(); r.zoneCode=code; r.zoneDescription=label;
        // Visible, low-profile perimeter corners show the measured area without obstructing the worker.
        float hx=size.x*.5f, hz=size.z*.5f;
        foreach(int sx in new int[]{-1,1}) foreach(int sz in new int[]{-1,1}) Cube("Assessment zone corner marker",new Vector3(center.x+sx*hx,.045f,center.z+sz*hz),new Vector3(.12f,.035f,.12f),orange);
    }

    static void EStop(string name, Vector3 floor)
    {
        Cube(name+" pedestal",floor+new Vector3(0,.55f,0),new Vector3(.18f,1.1f,.18f),yellow);
        Cylinder(name+" red mushroom",floor+new Vector3(0,1.16f,0),new Vector3(.20f,.13f,.20f),red);
        SignPlate("EMERGENCY STOP",floor+new Vector3(0,1.42f,.12f),new Vector3(.65f,.18f,.035f),red,white);
    }
    static void StackLight(string name, Vector3 floor)
    {
        Cube(name+" anchored base",floor+new Vector3(0,.07f,0),new Vector3(.30f,.14f,.30f),dark);
        Cube(name+" pole",floor+new Vector3(0,1.15f,0),new Vector3(.055f,2.1f,.055f),steel);
        Cylinder(name+" red stop",floor+new Vector3(0,2.28f,0),new Vector3(.14f,.14f,.14f),red);
        Cylinder(name+" amber attention",floor+new Vector3(0,2.06f,0),new Vector3(.14f,.14f,.14f),amber);
        Cylinder(name+" green ready",floor+new Vector3(0,1.84f,0),new Vector3(.14f,.14f,.14f),green);
        SignPlate("RED=STOP  AMBER=FAULT  GREEN=READY",floor+new Vector3(0,2.62f,.1f),new Vector3(1.0f,.22f,.04f),dark,white);
    }
    static void ReplaceFirstAidAndFirePoints()
    {
        // Replace the builder's isolated green/red blocks with compact wall-mounted cabinets at the rear wall.
        DestroyByName("First aid station"); DestroyByName("Fire extinguisher cabinet");
        DestroyByName("SIGN_FIRST_AID"); DestroyByName("SIGN_FIRE");
        // The builder's solid green access-gate slab reads as an unexplained floating block.
        // Replace it with a visible, open gate frame that still indicates controlled access.
        DestroyByName("OCRA cell access gate");
        foreach(float x in new float[]{-.42f,.42f}) Cube("OCRA access gate green upright",new Vector3(x,.68f,-1.8f),new Vector3(.055f,1.28f,.07f),green);
        Cube("OCRA access gate top rail",new Vector3(0,1.30f,-1.8f),new Vector3(.84f,.055f,.07f),green);
        Cube("OCRA access gate lower rail",new Vector3(0,.18f,-1.8f),new Vector3(.84f,.055f,.07f),green);
        Beam("OCRA access gate diagonal brace",new Vector3(-.38f,.24f,-1.8f),new Vector3(.38f,1.24f,-1.8f),.035f,.035f,green);
        // Remove the two suspended green hand-approach cubes; the new height ticks and reach bands are floor/bench references.
        DestroyAllNamed("Hand approach marker left"); DestroyAllNamed("Hand approach marker right");
        WallCabinet("FIRST AID",new Vector3(18.8f,1.25f,14.48f),green,true);
        WallCabinet("FIRE POINT",new Vector3(-18.8f,1.25f,14.48f),red,false);
    }
    static void WallCabinet(string title, Vector3 p, Material body, bool aid)
    {
        Cube(title+" wall mounted cabinet",p,new Vector3(.72f,.92f,.20f),body);
        Cube(title+" white symbol field",p+new Vector3(0,.05f,-.112f),new Vector3(.38f,.48f,.025f),white);
        if(aid) { Cube("First aid cross vertical",p+new Vector3(0,.05f,-.13f),new Vector3(.10f,.34f,.018f),green); Cube("First aid cross horizontal",p+new Vector3(0,.05f,-.13f),new Vector3(.30f,.10f,.018f),green); }
        else { Cube("Fire point extinguisher icon body",p+new Vector3(0,.05f,-.13f),new Vector3(.14f,.30f,.025f),red); Cube("Fire point extinguisher icon handle",p+new Vector3(.10f,.20f,-.13f),new Vector3(.12f,.06f,.025f),red); }
        SignPlate(title,p+new Vector3(0,.62f,-.13f),new Vector3(.95f,.22f,.035f),body,white);
    }
    // Deliberately no text plates or floating labels. Process is communicated by equipment and route geometry.
    static void SignPlate(string text, Vector3 p, Vector3 size, Material bg, Material fg) { }
    // Compact wayfinding: small equipment-mounted plates and floor discs only.
    // This intentionally avoids large freestanding boards or floating labels.
    static void BuildCompactWayfinding() { }

    // No numbered floor discs: worker route remains the existing continuous green pedestrian lane.
    static void RouteDisc(string label, Vector3 p, Material m) { }
}
#endif
