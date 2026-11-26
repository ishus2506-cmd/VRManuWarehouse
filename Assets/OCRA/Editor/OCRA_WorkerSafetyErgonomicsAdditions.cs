#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Adds only floor-level worker access cues, workstation assessment volumes and
/// compact pictogram safety hardware at verified builder coordinates.
/// Does not move, delete, rename or replace any existing production equipment.
/// </summary>
public static class OCRA_WorkerSafetyErgonomicsAdditions
{
    const string RootName = "OCRA_WORKER_SAFETY_ERGO_ADDITIONS";
    static Transform root;
    static Material green, white, orange, yellow, black, red, blue, steel;

    [MenuItem("OCRA Lab/Improvements/Add Worker Access + Safety + Ergonomics (SAFE)")]
    public static void Apply()
    {
        var scene = SceneManager.GetActiveScene();
        var factory = GameObject.Find("FACTORY_01_PRODUCTION_AND_PACKING");
        if (!scene.IsValid() || !scene.isLoaded || factory == null)
        {
            EditorUtility.DisplayDialog("OCRA additions",
                "Open the existing OCRA_Manufacturing_Warehouse scene first. No changes made.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Add worker access, safety and assessment",
            "Adds floor-level access markings for PACK_CELL_A/B, emergency-stop pedestals, small pictogram plates and assessment trigger volumes. It does NOT alter any existing conveyor, X-ray, sealer, palletiser, rack, guard, worker, XR, motion capture or controller object. Save a backup first.",
            "Apply additions", "Cancel")) return;

        var old = GameObject.Find(RootName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "OCRA worker safety and ergonomics additions");
        root.SetParent(factory.transform, false);
        root.localPosition = Vector3.zero;
        root.localRotation = Quaternion.identity;
        root.localScale = Vector3.one;

        green  = Mat("OCRA worker route green", new Color(.035f,.34f,.16f));
        white  = Mat("OCRA floor marking white", new Color(.92f,.94f,.91f));
        orange = Mat("OCRA destination orange", new Color(1f,.36f,.035f));
        yellow = Mat("OCRA hazard yellow", new Color(1f,.72f,.025f));
        black  = Mat("OCRA sign black", new Color(.025f,.03f,.035f));
        red    = Mat("OCRA emergency red", new Color(.82f,.025f,.02f));
        blue   = Mat("OCRA mandatory blue", new Color(.02f,.20f,.68f));
        steel  = Mat("OCRA pedestal steel", new Color(.25f,.29f,.32f), .55f);

        BuildWorkerAccessAndStations();
        BuildEmergencyStops();
        BuildPictogramSigns();
        BuildAssessmentVolumes(factory);
        AttachLoggerToExistingPinchZones(factory);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("OCRA additions installed",
            "Added worker access markings, two accessible emergency stops, machine pictograms and assessment trigger volumes. Existing production geometry was not moved. Runtime CSV events are written to Application.persistentDataPath/OCRA_Assessment.",
            "OK");
    }

    static Material Mat(string name, Color color, float metallic = 0f)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) return null;
        var m = new Material(shader) { name = name, color = color };
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        return m;
    }

    static void BuildWorkerAccessAndStations()
    {
        // The two operator standing mats already exist at (4,-1.15) and (10,-1.15).
        // This adds only narrow floor outlines around those existing positions.
        foreach (float x in new float[] { 4f, 10f })
        {
            FloorRect("Operator standing area outline", new Vector3(x,.058f,-1.15f), 1.18f,.88f, white);
            FloorRect("Source tote handling footprint", new Vector3(x-1.35f,.058f,0f), 1.02f,1.02f, green);
            FloorRect("Destination tote handling footprint", new Vector3(x+1.35f,.058f,0f), 1.02f,1.02f, orange);
            // Short access spur from the aisle to the operator mat; narrow and flush to floor.
            FloorSegment("Worker station access spur", new Vector3(x,.062f,-2.05f),
                new Vector3(x,.062f,-1.62f), .055f, green);
            // Simple reach boundary on the rear edge of the mat, not a raised ring/disc.
            FloorSegment("Operator neutral reach boundary", new Vector3(x-.48f,.059f,-.60f),
                new Vector3(x+.48f,.059f,-.60f), .025f, white);
        }

        // Connect the existing spawn-side approach to both workstations with a narrow,
        // floor-flush route line. It runs in the open aisle in front of both operator mats.
        FloorSegment("Worker route approach", new Vector3(4f,.061f,-3.85f),
            new Vector3(4f,.061f,-2.25f), .07f, green);
        FloorSegment("Worker route between stations", new Vector3(4f,.061f,-2.25f),
            new Vector3(10f,.061f,-2.25f), .07f, green);
        FloorSegment("Worker route to station B", new Vector3(10f,.061f,-2.25f),
            new Vector3(10f,.061f,-1.62f), .07f, green);

        // Broken white centre marks make direction legible without arrows, text or raised props.
        DashedCentre(new Vector3(4f,.064f,-3.75f), new Vector3(4f,.064f,-2.30f), 5);
        DashedCentre(new Vector3(4.1f,.064f,-2.25f), new Vector3(9.9f,.064f,-2.25f), 12);
    }

    static void FloorRect(string name, Vector3 c, float width, float depth, Material mat)
    {
        float t = .035f;
        FloorSegment(name+" front", new Vector3(c.x-width*.5f,c.y,c.z-depth*.5f),
            new Vector3(c.x+width*.5f,c.y,c.z-depth*.5f),t,mat);
        FloorSegment(name+" rear", new Vector3(c.x-width*.5f,c.y,c.z+depth*.5f),
            new Vector3(c.x+width*.5f,c.y,c.z+depth*.5f),t,mat);
        FloorSegment(name+" left", new Vector3(c.x-width*.5f,c.y,c.z-depth*.5f),
            new Vector3(c.x-width*.5f,c.y,c.z+depth*.5f),t,mat);
        FloorSegment(name+" right", new Vector3(c.x+width*.5f,c.y,c.z-depth*.5f),
            new Vector3(c.x+width*.5f,c.y,c.z+depth*.5f),t,mat);
    }

    static void FloorSegment(string name, Vector3 a, Vector3 b, float width, Material mat)
    {
        Vector3 d = b-a;
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(root, true);
        g.transform.position = (a+b)*.5f;
        g.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        g.transform.localScale = new Vector3(width,.012f,d.magnitude);
        var col = g.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);
        var r = g.GetComponent<Renderer>();
        if (r != null && mat != null) r.sharedMaterial = mat;
        Undo.RegisterCreatedObjectUndo(g, "Add worker access floor marking");
    }

    static void DashedCentre(Vector3 a, Vector3 b, int count)
    {
        for (int i=0;i<count;i++)
        {
            float t0=(i+.20f)/count, t1=(i+.62f)/count;
            Vector3 p0=Vector3.Lerp(a,b,t0), p1=Vector3.Lerp(a,b,t1);
            FloorSegment("Worker route centre dash",p0,p1,.018f,white);
        }
    }

    static void BuildEmergencyStops()
    {
        // Accessible from the front/aisle side of each manual cell; clear of bench and conveyor.
        MakeEStop(new Vector3(2.55f,0f,-1.12f), "Packing cell A emergency stop");
        MakeEStop(new Vector3(8.55f,0f,-1.12f), "Packing cell B emergency stop");
    }

    static void MakeEStop(Vector3 p, string name)
    {
        var post = Cube(name+" pedestal",p+new Vector3(0,.48f,0),new Vector3(.14f,.96f,.14f),steel);
        Cube(name+" base plate",p+new Vector3(0,.035f,0),new Vector3(.30f,.07f,.30f),black);
        Cylinder(name+" black collar",p+new Vector3(0,.99f,0),new Vector3(.20f,.07f,.20f),black);
        Cylinder(name+" red mushroom button",p+new Vector3(0,1.08f,0),new Vector3(.18f,.13f,.18f),red);
        // White circular centre gives the stop a clear visual target without text.
        Cylinder(name+" button centre",p+new Vector3(0,1.151f,0),new Vector3(.075f,.012f,.075f),white);
        // Compact red/white ID plate mounted on the post, not floating.
        Cube(name+" pictogram plate",p+new Vector3(0,.79f,.078f),new Vector3(.20f,.20f,.025f),red);
        Cube(name+" pictogram white bar",p+new Vector3(0,.79f,.094f),new Vector3(.11f,.025f,.008f),white);
    }

    static void BuildPictogramSigns()
    {
        // Hazard triangle at the carton sealer outboard face.
        TriangleSign("Sealer pinch hazard pictogram", new Vector3(14.16f,1.48f,3.0f),
            Quaternion.Euler(0,90,0), yellow, black, 0);
        // X-ray warning plate on the control cabinet front (facing the open operator aisle).
        TriangleSign("X-ray warning pictogram", new Vector3(12.55f,1.65f,7.055f),
            Quaternion.identity, yellow, black, 1);
        // Robot hazard pictogram on the front fence, outside the guarded product opening.
        TriangleSign("Palletiser robot hazard pictogram", new Vector3(17.75f,1.68f,3.94f),
            Quaternion.identity, yellow, black, 2);
        // Mandatory PPE pictogram near the manual work cells, mounted on an independent short post.
        MakePpeSign(new Vector3(1.95f,0f,-2.25f));
    }

    static void TriangleSign(string name, Vector3 pos, Quaternion rot, Material face, Material ink, int symbol)
    {
        var board=Cube(name+" plate",pos,new Vector3(.36f,.36f,.035f),face);
        board.transform.rotation=rot;
        // Raised black triangle, assembled from three thin bars on the visible face.
        Vector3 normal=rot*Vector3.forward;
        Vector3 up=rot*Vector3.up;
        Vector3 right=rot*Vector3.right;
        Vector3 centre=pos+normal*.022f;
        SignBar(name+" triangle left",centre-up*.005f-right*.085f,centre+up*.105f, .026f, ink);
        SignBar(name+" triangle right",centre+up*.105f,centre-up*.005f+right*.085f,.026f,ink);
        SignBar(name+" triangle base",centre-up*.005f-right*.085f,centre-up*.005f+right*.085f,.026f,ink);
        if(symbol==0)
        {
            Cube(name+" pinch pictogram palm",centre+up*.025f+normal*.012f,new Vector3(.055f,.075f,.018f),ink).transform.rotation=rot;
            for(int i=-1;i<=1;i++)
                Cube(name+" pinch pictogram finger",centre+right*(i*.035f)+up*.085f+normal*.012f,
                    new Vector3(.018f,.055f,.018f),ink).transform.rotation=rot;
        }
        else if(symbol==1)
        {
            Cylinder(name+" radiation centre",centre+normal*.018f,new Vector3(.035f,.012f,.035f),ink);
            for(int i=0;i<3;i++)
            {
                float a=i*120f;
                var blade=Cube(name+" radiation blade",centre+normal*.018f+Quaternion.AngleAxis(a,normal)*up*.060f,
                    new Vector3(.035f,.07f,.018f),ink);
                blade.transform.rotation=Quaternion.AngleAxis(a,normal)*rot;
            }
        }
        else
        {
            var arm=Cube(name+" robot arm pictogram",centre+up*.015f+normal*.018f,
                new Vector3(.025f,.13f,.018f),ink); arm.transform.rotation=rot*Quaternion.Euler(0,0,-35);
            var joint=Cube(name+" robot joint pictogram",centre+right*.025f+up*.04f+normal*.022f,
                new Vector3(.045f,.045f,.018f),ink); joint.transform.rotation=rot;
        }
    }

    static void SignBar(string name, Vector3 a, Vector3 b, float thickness, Material mat)
    {
        Vector3 d=b-a;
        var g=Cube(name,(a+b)*.5f,new Vector3(thickness,d.magnitude,thickness),mat);
        g.transform.rotation=Quaternion.FromToRotation(Vector3.up,d.normalized);
    }

    static void MakePpeSign(Vector3 p)
    {
        Cube("PPE mandatory sign post",p+new Vector3(0,.82f,0),new Vector3(.07f,1.64f,.07f),steel);
        Cube("PPE mandatory sign board",p+new Vector3(0,1.62f,0),new Vector3(.34f,.34f,.06f),blue);
        // White hard-hat silhouette: crown and brim.
        Cylinder("PPE hardhat crown",p+new Vector3(0,1.66f,.04f),new Vector3(.17f,.11f,.02f),white);
        Cube("PPE hardhat brim",p+new Vector3(0,1.59f,.055f),new Vector3(.22f,.025f,.025f),white);
    }

    static void BuildAssessmentVolumes(GameObject factory)
    {
        // Workstation exposure zones correspond to the existing bench, source and destination
        // platforms at x=4 and x=10. Volumes are invisible triggers and do not obstruct movement.
        foreach (float x in new float[] { 4f, 10f })
        {
            AddTrigger("OCRA_STATION_"+(x==4f?"A":"B")+"_EXPOSURE",
                new Vector3(x,1.05f,.0f),new Vector3(4.7f,2.1f,3.2f),
                "MANUAL_PACKING_STATION_"+(x==4f?"A":"B"),
                "Worker exposure at manual packing station "+(x==4f?"A":"B"));
            AddTrigger("OCRA_STATION_"+(x==4f?"A":"B")+"_OPERATOR_STANCE",
                new Vector3(x,1.0f,-1.15f),new Vector3(1.25f,2.0f,.95f),
                "OPERATOR_STANCE_"+(x==4f?"A":"B"),
                "Operator standing and task posture zone "+(x==4f?"A":"B"));
            AddTrigger("OCRA_STATION_"+(x==4f?"A":"B")+"_SOURCE_HANDLING",
                new Vector3(x-1.35f,.95f,0f),new Vector3(1.05f,1.8f,1.05f),
                "SOURCE_PICK_"+(x==4f?"A":"B"),
                "Source tote pickup and 5 kg carton handling "+(x==4f?"A":"B"));
            AddTrigger("OCRA_STATION_"+(x==4f?"A":"B")+"_DESTINATION_HANDLING",
                new Vector3(x+1.35f,.95f,0f),new Vector3(1.05f,1.8f,1.05f),
                "DESTINATION_PLACE_"+(x==4f?"A":"B"),
                "Destination tote placement "+(x==4f?"A":"B"));
        }

        // Machine access exposure zones are outside the product path and record unintended entry.
        AddTrigger("OCRA_SEALER_SERVICE_ACCESS",new Vector3(13.2f,1.0f,4.05f),
            new Vector3(2.0f,2.0f,.9f),"SEALER_SERVICE_ACCESS","Sealer service-side access zone");
        AddTrigger("OCRA_XRAY_SERVICE_ACCESS",new Vector3(12.55f,1.0f,7.35f),
            new Vector3(1.25f,2.0f,1.25f),"XRAY_SERVICE_ACCESS","X-ray control and service access zone");
        AddTrigger("OCRA_PALLETISER_RESTRICTED_ZONE",new Vector3(20f,1.0f,7.5f),
            new Vector3(7.5f,2.0f,6.4f),"PALLETISER_RESTRICTED_ENTRY","Entry into guarded palletiser operating envelope");
    }

    static void AddTrigger(string name, Vector3 centre, Vector3 size, string code, string description)
    {
        var g=new GameObject(name);
        g.transform.SetParent(root,false);
        g.transform.position=centre;
        var box=g.AddComponent<BoxCollider>();
        box.isTrigger=true;
        box.size=size;
        var rb=g.AddComponent<Rigidbody>();
        rb.isKinematic=true;
        rb.useGravity=false;
        rb.detectCollisions=true;
        var logger=g.AddComponent<OCRAWorkstationZoneEventLogger>();
        logger.zoneCode=code;
        logger.zoneDescription=description;
        Undo.RegisterCreatedObjectUndo(g,"Add OCRA assessment trigger");
    }

    static void AttachLoggerToExistingPinchZones(GameObject factory)
    {
        // Do not replace or resize existing builder hazard volumes. Add only the CSV event logger.
        var all=factory.GetComponentsInChildren<Transform>(true);
        foreach(var t in all)
        {
            if(t==null || t.name!="HAZARD_VOLUME_CONVEYOR_PINCH") continue;
            if(t.GetComponent<OCRAWorkstationZoneEventLogger>()!=null) continue;
            var logger=Undo.AddComponent<OCRAWorkstationZoneEventLogger>(t.gameObject);
            logger.zoneCode="CONVEYOR_PINCH_ENTRY";
            logger.zoneDescription="Existing conveyor transfer nip/pinch hazard";
        }
    }

    static GameObject Cube(string name, Vector3 pos, Vector3 size, Material mat)
    {
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name=name; g.transform.SetParent(root,true); g.transform.position=pos; g.transform.localScale=size;
        var r=g.GetComponent<Renderer>(); if(r!=null && mat!=null) r.sharedMaterial=mat;
        Undo.RegisterCreatedObjectUndo(g,"Create OCRA safety object");
        return g;
    }

    static GameObject Cylinder(string name, Vector3 pos, Vector3 size, Material mat)
    {
        var g=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        g.name=name; g.transform.SetParent(root,true); g.transform.position=pos; g.transform.localScale=size;
        var r=g.GetComponent<Renderer>(); if(r!=null && mat!=null) r.sharedMaterial=mat;
        Undo.RegisterCreatedObjectUndo(g,"Create OCRA safety object");
        return g;
    }
}
#endif
