using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.IO;

public static class OCRAWarehouseBuilder
{
    const string ScenePath = "Assets/OCRA/Scenes/OCRA_Manufacturing_Warehouse.unity";
    static Transform root;
    static Material concrete, wall, steel, darkSteel, safetyYellow, safetyOrange, blue, green, red, white, belt, carton, plastic, glass, stainless, floorBlue;

    [MenuItem("OCRA Lab/Build NEW Manufacturing Warehouse")]
    public static void Build()
    {
        // This is a clean rebuild of this generated scene only. No existing project scenes/assets are deleted.
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Directory.CreateDirectory("Assets/OCRA/Scenes");
        Directory.CreateDirectory("Assets/OCRA/Materials");
        root = new GameObject("FACTORY_01_PRODUCTION_AND_PACKING").transform;

        CreateMaterials();
        BuildArchitecture();
        BuildProcessFlow();
        BuildReferencePackagingLine();
        BuildOCRAWorkcell();
        BuildErgonomicAndSafetyInstrumentation();
        BuildSafetyAndSignage();
        BuildLighting();
        BuildQuestStation();
        BuildProductionLineControls();

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.48f,.55f,.62f);
        RenderSettings.ambientEquatorColor = new Color(.34f,.37f,.40f);
        RenderSettings.ambientGroundColor = new Color(.16f,.17f,.18f);
        var sun = new GameObject("Factory skylight / ambient key");
        sun.transform.rotation = Quaternion.Euler(48,-28,0);
        var dl = sun.AddComponent<Light>(); dl.type = LightType.Directional; dl.intensity = 1.0f;

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("OCRA factory scene rebuilt and saved to " + ScenePath + ". Dimensions are declared in the source register; values marked assumptions are not surveyed site measurements.");
    }

    static void CreateMaterials()
    {
        concrete = Mat("Industrial sealed concrete", new Color(.29f,.32f,.34f), .12f);
        wall = Mat("Insulated wall panels", new Color(.66f,.70f,.72f));
        steel = Mat("Galvanised structural steel", new Color(.36f,.41f,.45f), .72f);
        darkSteel = Mat("Machine dark steel", new Color(.10f,.13f,.15f), .65f);
        safetyYellow = Mat("Safety yellow", new Color(1f,.72f,.02f));
        safetyOrange = Mat("Rack safety orange", new Color(1f,.27f,.02f));
        blue = Mat("Rack blue", new Color(.04f,.19f,.39f), .35f);
        green = Mat("Pedestrian route green", new Color(.04f,.34f,.15f));
        red = Mat("Emergency red", new Color(.78f,.025f,.02f));
        white = Mat("Line marking white", new Color(.92f,.92f,.87f));
        belt = Mat("Black conveyor belt", new Color(.055f,.065f,.07f));
        carton = Mat("Corrugated kraft carton", new Color(.53f,.32f,.15f));
        plastic = Mat("Blue reusable tote", new Color(.04f,.24f,.42f));
        glass = Mat("Safety glazing", new Color(.18f,.36f,.43f), .2f);
        stainless = Mat("Brushed stainless steel", new Color(.58f,.62f,.64f), .8f);
        floorBlue = Mat("Process zone blue", new Color(.08f,.17f,.25f));
    }

    static Material Mat(string n, Color c, float metal=0)
    {
        var s = Shader.Find("Universal Render Pipeline/Lit");
        if (s == null) s = Shader.Find("Standard");
        var m = new Material(s); m.name=n; m.color=c;
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic",metal);
        return m;
    }
    static GameObject Box(string n, Vector3 p, Vector3 s, Material m, Transform parent=null)
    {
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube); g.name=n;
        g.transform.SetParent(parent ? parent : root, false); g.transform.localPosition=p; g.transform.localScale=s;
        if(m) g.GetComponent<Renderer>().sharedMaterial=m;
        return g;
    }
    static GameObject Cylinder(string n, Vector3 p, Vector3 s, Material m, Transform parent=null)
    {
        var g=GameObject.CreatePrimitive(PrimitiveType.Cylinder); g.name=n;
        g.transform.SetParent(parent ? parent : root, false); g.transform.localPosition=p; g.transform.localScale=s;
        if(m) g.GetComponent<Renderer>().sharedMaterial=m;
        return g;
    }
    static void Label(string text, Vector3 p, Vector3 euler, float size, Color c)
    {
        var g=new GameObject("SIGN_"+text.Replace(" ","_")); g.transform.SetParent(root,false);
        g.transform.localPosition=p; g.transform.localEulerAngles=euler;
        var t=g.AddComponent<TextMesh>(); t.text=text; t.fontSize=36;
        // TextMesh characterSize is in world units; keep all labels small and subordinate to the scene.
        t.characterSize=Mathf.Clamp(size * 0.12f, 0.012f, 0.035f);
        t.anchor=TextAnchor.MiddleCenter; t.alignment=TextAlignment.Center; t.color=c;
    }
    static GameObject FloorMarkingBox(string name,Vector3 position,Vector3 size,Material material,Transform parent=null)
    {
        GameObject g=Box(name,position,size,material,parent);
        Collider collider=g.GetComponent<Collider>();
        if(collider!=null) Object.DestroyImmediate(collider);
        return g;
    }

    static GameObject FloorMarkingCylinder(string name,Vector3 position,Vector3 size,Material material,Transform parent=null)
    {
        GameObject g=Cylinder(name,position,size,material,parent);
        Collider collider=g.GetComponent<Collider>();
        if(collider!=null) Object.DestroyImmediate(collider);
        return g;
    }

    static void BuildArchitecture()
    {
        // 48 m x 30 m x 9 m hall; the east bay contains the complete palletiser
        // and its service/transfer envelope inside the factory walls.
        Box("Continuous sealed factory slab 48x30m",new Vector3(3f,-.16f,0),new Vector3(48,.32f,30),concrete);
        Box("North insulated wall",new Vector3(3f,4.5f,15),new Vector3(48,9,.25f),wall);
        Box("South insulated wall",new Vector3(3f,4.5f,-15),new Vector3(48,9,.25f),wall);
        Box("West insulated wall",new Vector3(-21,4.5f,0),new Vector3(.25f,9,30),wall);
        Box("East insulated wall",new Vector3(27f,4.5f,0),new Vector3(.25f,9,30),wall);
        // Portal frame columns and roof trusses at 6 m bays, extended east.
        for(int x=-18;x<=24;x+=6)
        {
            for(int z=-12;z<=12;z+=12) Box("Portal frame column",new Vector3(x,4.35f,z),new Vector3(.28f,8.7f,.28f),steel);
            Box("Roof truss longitudinal",new Vector3(x,8.75f,0),new Vector3(.22f,.28f,29.5f),steel);
        }
        for(int z=-12;z<=12;z+=6) Box("Roof purlin",new Vector3(3f,8.55f,z),new Vector3(47.5f,.16f,.16f),steel);
        // Translucent clerestory strips and roof lights.
        for(int x=-15;x<=15;x+=10) Box("Rooflight panel",new Vector3(x,8.93f,0),new Vector3(3.2f,.04f,8f),glass);
        // Loading dock wall, four dock doors, bumpers and dock aprons.
        for(int i=0;i<4;i++)
        {
            float x=-15+i*10;
            Box("Dock door opening frame",new Vector3(x,2.1f,-14.82f),new Vector3(3.4f,4.2f,.18f),darkSteel);
            Box("Dock shutter slats",new Vector3(x,2.1f,-14.68f),new Vector3(3.05f,3.8f,.08f),steel);
            for(int k=0;k<9;k++) Box("Shutter horizontal rib",new Vector3(x,0.35f+k*.42f,-14.61f),new Vector3(3.0f,.035f,.035f),darkSteel);
            Box("Dock bumper L",new Vector3(x-1.85f,.45f,-14.35f),new Vector3(.22f,.9f,.35f),darkSteel);
            Box("Dock bumper R",new Vector3(x+1.85f,.45f,-14.35f),new Vector3(.22f,.9f,.35f),darkSteel);
            Label("DOCK "+(i+1),new Vector3(x,4.5f,-14.78f),new Vector3(0,0,0),.28f,Color.black);
        }
        // Keep one continuous concrete slab. Use thin painted zone boundaries instead
        // of large raised/contrasting floor panels that looked like floating white platforms.
        ZoneBoundary("RECEIVING", new Vector3(-14, .025f, -8), 11.5f, 9.5f, safetyYellow);
        ZoneBoundary("INSPECTION", new Vector3(-5, .026f, -7), 5.5f, 7.5f, white);
        ZoneBoundary("PICK_FEED", new Vector3(-8, .026f, 2), 11.5f, 8.5f, safetyYellow);
        ZoneBoundary("PACKING", new Vector3(7, .026f, 1), 14.5f, 11.5f, safetyYellow);
        // Finished pallet staging has a clear transfer opening where the outfeed rollers arrive.
        FloorMarkingBox("FINISHED_GOODS rear boundary",new Vector3(17f,.006f,-11.75f),new Vector3(12.5f,.006f,.045f),safetyYellow);
        FloorMarkingBox("FINISHED_GOODS front boundary west",new Vector3(14.875f,.006f,-4.25f),new Vector3(8.25f,.006f,.045f),safetyYellow);
        FloorMarkingBox("FINISHED_GOODS front boundary east",new Vector3(22.125f,.006f,-4.25f),new Vector3(2.25f,.006f,.045f),safetyYellow);
        FloorMarkingBox("FINISHED_GOODS left boundary",new Vector3(10.75f,.006f,-8f),new Vector3(.045f,.006f,7.5f),safetyYellow);
        FloorMarkingBox("FINISHED_GOODS right boundary",new Vector3(23.25f,.006f,-8f),new Vector3(.045f,.006f,7.5f),safetyYellow);
        Label("RECEIVING / INBOUND",new Vector3(-14,.04f,-8),new Vector3(90,0,0),.28f,Color.white);
        Label("QUALITY INSPECTION",new Vector3(-5,.05f,-7),new Vector3(90,0,0),.22f,Color.black);
        Label("PICK / COMPONENT FEED",new Vector3(-8,.05f,2),new Vector3(90,0,0),.22f,Color.white);
        Label("MANUAL PACKING",new Vector3(7,.05f,1),new Vector3(90,0,0),.28f,Color.black);
        Label("FINISHED GOODS / OUTBOUND",new Vector3(15,.05f,-8),new Vector3(90,0,0),.20f,Color.white);
    }


    static void ZoneBoundary(string name, Vector3 center, float width, float depth, Material marking)
    {
        float y=.006f;
        FloorMarkingBox(name+" floor boundary front",new Vector3(center.x,y,center.z-depth*.5f),
            new Vector3(width,.006f,.045f),marking);
        FloorMarkingBox(name+" floor boundary rear",new Vector3(center.x,y,center.z+depth*.5f),
            new Vector3(width,.006f,.045f),marking);
        FloorMarkingBox(name+" floor boundary left",new Vector3(center.x-width*.5f,y,center.z),
            new Vector3(.045f,.006f,depth),marking);
        FloorMarkingBox(name+" floor boundary right",new Vector3(center.x+width*.5f,y,center.z),
            new Vector3(.045f,.006f,depth),marking);
    }

    static void BuildProcessFlow()
    {
        // Inbound pallet buffer with palletised cartons, stretch wrap and dock-side staging.
        for(int row=0;row<2;row++) for(int col=0;col<3;col++)
        {
            float x=-17+col*3.2f, z=-10+row*3.1f;
            PalletLoad("Inbound pallet load",new Vector3(x,0f,z),1.2f,1.0f,1.35f,3,2);
            FloorMarkingBox("Inbound pallet location border",new Vector3(x,.006f,z),new Vector3(1.45f,.008f,1.25f),safetyYellow);
        }
        // Manual sample/exception inspection bench. Barcode reading is handled by
        // the automatic reader arch downstream, not by a repeated handheld scan.
        Bench("Inspection bench",new Vector3(-5,.9f,-7),new Vector3(3.2f,.12f,1.25f));
        Box("Industrial weighing scale",new Vector3(-5.45f,1.01f,-7),new Vector3(.72f,.10f,.65f),stainless);
        Box("Manual component go-no-go inspection fixture",new Vector3(-4.0f,1.04f,-7.35f),new Vector3(.34f,.16f,.28f),darkSteel);
        Box("Manual sample inspection gauge",new Vector3(-4.0f,1.14f,-7.35f),new Vector3(.22f,.04f,.18f),safetyYellow);
        // Open-top reject tote is on the far-left portion of the bench, clear of the
        // weighing scale and inspection fixture. Its base is flush with the bench top.
        Box("Reject tote bottom",new Vector3(-6.25f,.995f,-7.1f),new Vector3(.65f,.07f,.55f),red);
        Box("Reject tote front wall",new Vector3(-6.25f,1.195f,-7.36f),new Vector3(.65f,.33f,.035f),red);
        Box("Reject tote rear wall",new Vector3(-6.25f,1.195f,-6.84f),new Vector3(.65f,.33f,.035f),red);
        Box("Reject tote left wall",new Vector3(-6.5575f,1.195f,-7.1f),new Vector3(.035f,.33f,.49f),red);
        Box("Reject tote right wall",new Vector3(-5.9425f,1.195f,-7.1f),new Vector3(.035f,.33f,.49f),red);

        // Rear-edge inspection luminaire: feet meet the bench surface, uprights meet
        // the feet, and the crossbar rests directly on the uprights.
        Box("Inspection task light left foot",new Vector3(-6.12f,.985f,-6.48f),new Vector3(.16f,.05f,.16f),darkSteel);
        Box("Inspection task light right foot",new Vector3(-3.88f,.985f,-6.48f),new Vector3(.16f,.05f,.16f),darkSteel);
        Box("Inspection task light left upright",new Vector3(-6.12f,1.39f,-6.48f),new Vector3(.055f,.80f,.055f),steel);
        Box("Inspection task light right upright",new Vector3(-3.88f,1.39f,-6.48f),new Vector3(.055f,.80f,.055f),steel);
        Box("Inspection task light crossbar",new Vector3(-5.0f,1.825f,-6.48f),new Vector3(2.32f,.07f,.10f),darkSteel);
        Box("Inspection task light diffuser",new Vector3(-5.0f,1.79f,-6.48f),new Vector3(2.12f,.035f,.075f),white);
        // Powered roller conveyor path: inbound transfer to feed buffer, then pack line.
        ConveyorRun("Inbound powered roller conveyor",new Vector3(-12,.78f,-2.5f),new Vector3(9,0,0),1.0f);
        ConveyorRun("Transfer conveyor",new Vector3(-3,.78f,-2.5f),new Vector3(0,0,5.5f),1.0f);
        ConveyorRun("Pack feed conveyor",new Vector3(-3,.78f,3),new Vector3(12,0,0),1.0f);
        // Cell discharge spurs connect the actual outfeed tote positions to the feed line.
        // Cell A transfers directly to the near edge of the main pack-feed belt.
        ConveyorRun("Packing cell A takeaway spur",new Vector3(5.55f,.78f,1.39f),new Vector3(0,0,.75f),.72f);
        // Cell B reaches the same line via a short perpendicular return section.
        ConveyorRun("Packing cell B takeaway spur",new Vector3(11.55f,.78f,1.39f),new Vector3(0,0,.39f),.72f);
        ConveyorRun("Packing cell B return merge",new Vector3(11.91f,.78f,2.14f),new Vector3(-2.55f,0,0),.72f);
        // Ball-transfer units sit at the physical tote-to-spur and spur-to-mainline datums.
        BuildBallTransferUnit("Packing cell A takeaway transfer",new Vector3(5.55f,.78f,2.5f),.72f);
        BuildBallTransferUnit("Packing cell B takeaway transfer",new Vector3(11.55f,.78f,2.14f),.72f);
        BuildBallTransferUnit("Packing cell B merge transfer",new Vector3(9f,.78f,2.14f),.72f);
        BuildBallTransferUnit("Inbound 90 degree ball transfer",new Vector3(-3,.78f,-2.5f),1.0f);
        BuildBallTransferUnit("Pack-feed to merge transfer",new Vector3(9,.78f,3.5f),1.0f);
        // The conveyor itself is the WIP buffer; remove the former row of eight
        // solid totes that obstructed the belt and moving carton path.
        PackingStation("PACK_CELL_A",new Vector3(4.0f,0,1.0f));
        PackingStation("PACK_CELL_B",new Vector3(10.0f,0,1.0f));
        BuildOpenPortalSealer(new Vector3(9.0f,0f,4.55f));
        // Finished pallet staging and outbound buffer.
        for(int i=0;i<4;i++)
        {
            float x=14+i*2.0f;
            // Finished loads are staged at the 845 mm roller-conveyor transfer height.
            PalletLoad("Finished goods pallet",new Vector3(x,.845f,-8.5f),1.2f,1.0f,1.2f,3,2);
            FloorMarkingBox("Finished pallet floor boundary",new Vector3(x,.006f,-8.5f),new Vector3(1.45f,.008f,1.25f),safetyYellow);
        }
        // Retain racking only in the west overstock aisle. The former east rack row
        // was inside the guarded palletiser envelope.
        BuildRackRow(new Vector3(-15,0,6),3,2);
    }


    static void BuildReferencePackagingLine()
    {
        // Reference: AppliedMfg / Wolverine food packaging conveyance and robotic palletizing.
        // The video shows operator packing tables feeding a common conveyor, inspection,
        // barcode sortation, robotic palletizing, stretch wrapping and automatic pallet feed.
        // This is a spatial reconstruction of the visible process sequence, not a surveyed plant.

        // The vertical merge passes through the open sealer portal, then turns east
        // through X-ray/barcode inspection and a guarded side aperture into palletising.
        ConveyorRun("Packing merge conveyor",new Vector3(9.0f,.78f,3.5f),
            new Vector3(0,0,2.6f),1.0f);
        // Inspection line terminates at a defined pass/reject diverter table. The
        // accepted route starts beyond the diverter; the reject spur leaves diagonally.
        ConveyorRun("Inspection and sortation mainline",new Vector3(9.0f,.78f,6.1f),
            new Vector3(5.5f,0,0),1.0f);
        BuildBallTransferUnit("Inspection pass reject diverter transfer",new Vector3(14.5f,.78f,6.1f),1.0f);
        ConveyorRun("Accepted cartons into palletiser cell",new Vector3(14.5f,.78f,6.1f),
            new Vector3(4.5f,0,0),.92f);
        BuildPalletiserSideTransferGuard();

        // Inline X-ray inspection tunnel: OPEN portal around the existing conveyor.
        // Conveyor runs along X at belt top y=0.845 m. Keep the belt/product path clear.
        float tunnelX = 11.0f;
        float tunnelZ = 6.1f;
        float tunnelLength = 2.2f;
        float tunnelWidth = 1.65f;
        float beltTop = .845f;
        float tunnelClearHeight = 1.45f;
        float sideCabinetHeight = 1.35f;
        float sideCabinetCenterY = beltTop + sideCabinetHeight * .5f;

        // Side cabinets are outside the 1.0 m belt width.
        Box("Xray tunnel left side cabinet",
            new Vector3(tunnelX, sideCabinetCenterY, tunnelZ - .70f),
            new Vector3(tunnelLength, sideCabinetHeight, .24f), stainless);
        Box("Xray tunnel right side cabinet",
            new Vector3(tunnelX, sideCabinetCenterY, tunnelZ + .70f),
            new Vector3(tunnelLength, sideCabinetHeight, .24f), stainless);

        // Overhead bridge and portal headers; no solid geometry crosses the belt opening.
        Box("Xray tunnel overhead bridge",
            new Vector3(tunnelX, beltTop + tunnelClearHeight + .12f, tunnelZ),
            new Vector3(tunnelLength, .24f, tunnelWidth + .10f), stainless);
        foreach (float xFace in new float[] { tunnelX - tunnelLength * .5f, tunnelX + tunnelLength * .5f })
        {
            Box("Xray tunnel portal header",
                new Vector3(xFace, beltTop + tunnelClearHeight + .015f, tunnelZ),
                new Vector3(.10f, .12f, 1.12f), darkSteel);
            Box("Xray tunnel warning plate",
                new Vector3(xFace, 1.95f, tunnelZ - .91f),
                new Vector3(.10f, .18f, .035f), safetyYellow);
        }

        // Inner side liners only.
        Box("Xray tunnel inner left liner",
            new Vector3(tunnelX, 1.40f, tunnelZ - .565f),
            new Vector3(1.75f, .78f, .025f), darkSteel);
        Box("Xray tunnel inner right liner",
            new Vector3(tunnelX, 1.40f, tunnelZ + .565f),
            new Vector3(1.75f, .78f, .025f), darkSteel);

        // Machine frame is supported from the floor with anchor plates.
        for (int sx = -1; sx <= 1; sx += 2)
        for (int sz = -1; sz <= 1; sz += 2)
        {
            // Cabinet underside is exactly beltTop (.845 m). Support columns now
            // rise from the slab to that underside; the former 0.78 m columns
            // left a visible 65 mm unsupported gap.
            Vector3 foot = new Vector3(tunnelX + sx * .88f, .4225f, tunnelZ + sz * .70f);
            Box("Xray machine floor support leg", foot,
                new Vector3(.12f, .845f, .12f), darkSteel);
            Box("Xray machine anchor foot", new Vector3(foot.x, .045f, foot.z),
                new Vector3(.26f, .07f, .26f), steel);
            Box("Xray machine cabinet bearing cap", new Vector3(foot.x, .835f, foot.z),
                new Vector3(.20f, .06f, .20f), steel);
        }

        // Continuous base rails tie the four columns together beneath the X-ray
        // side cabinets. This removes the unsupported, floating-machine appearance.
        for (int side = -1; side <= 1; side += 2)
            Box("Xray machine longitudinal base rail",
                new Vector3(tunnelX, .095f, tunnelZ + side * .70f),
                new Vector3(2.05f, .19f, .12f), steel);
        for (int sx = -1; sx <= 1; sx += 2)
            Box("Xray machine transverse base tie",
                new Vector3(tunnelX + sx * .88f, .095f, tunnelZ),
                new Vector3(.12f, .19f, 1.40f), steel);

        // Control cabinet and HMI are offset from the conveyor.
        Box("Xray control cabinet", new Vector3(12.55f, 1.0f, 7.35f),
            new Vector3(.55f, 1.7f, .55f), blue);
        Box("Xray control cabinet floor plinth", new Vector3(12.55f, .08f, 7.35f),
            new Vector3(.66f, .16f, .66f), darkSteel);
        Box("Xray HMI screen", new Vector3(12.25f, 1.55f, 7.05f),
            new Vector3(.28f, .32f, .035f), darkSteel);
        Box("Xray tunnel status tower base", new Vector3(12.15f, 2.48f, 6.1f),
            new Vector3(.12f, .18f, .12f), darkSteel);
        Cylinder("Xray tunnel red beacon", new Vector3(12.15f, 2.64f, 6.1f),
            new Vector3(.09f, .09f, .09f), red);

        // Barcode read arch and photoelectric sensors before sortation.
        // Barcode reader is a proper portal across the conveyor width: its uprights
        // sit outside the 1.0 m belt, with a transverse header and scan head above.
        Box("Barcode reader arch left",new Vector3(13.6f,1.75f,5.55f),
            new Vector3(.07f,1.2f,.07f),darkSteel);
        Box("Barcode reader arch right",new Vector3(13.6f,1.75f,6.65f),
            new Vector3(.07f,1.2f,.07f),darkSteel);
        Box("Barcode reader crossbar",new Vector3(13.6f,2.34f,6.1f),
            new Vector3(.07f,.07f,1.18f),darkSteel);
        Box("Barcode scan head",new Vector3(13.6f,2.22f,6.1f),
            new Vector3(.22f,.14f,.18f),red);
        Box("Photoeye infeed left",new Vector3(13.0f,.98f,5.55f),new Vector3(.08f,.12f,.08f),safetyYellow);
        Box("Photoeye infeed right",new Vector3(13.0f,.98f,6.65f),new Vector3(.08f,.12f,.08f),safetyYellow);
        Box("Photoeye outfeed left",new Vector3(14.2f,.98f,5.55f),new Vector3(.08f,.12f,.08f),safetyYellow);
        Box("Photoeye outfeed right",new Vector3(14.2f,.98f,6.65f),new Vector3(.08f,.12f,.08f),safetyYellow);
        Box("Xray infeed pinch guard", new Vector3(10.0f, .90f, 5.56f),
            new Vector3(.55f, .16f, .08f), safetyYellow);
        Box("Xray outfeed pinch guard", new Vector3(12.0f, .90f, 5.56f),
            new Vector3(.55f, .16f, .08f), safetyYellow);
        Box("Xray emergency stop pedestal", new Vector3(10.0f, .55f, 7.35f),
            new Vector3(.16f, 1.1f, .16f), safetyYellow);
        Cylinder("Xray emergency stop mushroom", new Vector3(10.0f, 1.15f, 7.35f),
            new Vector3(.16f, .12f, .16f), red);

        // Reject spur and reject bin: non-conforming packages do not continue to palletizing.
        ConveyorRun("Reject spur conveyor",new Vector3(14.5f,.78f,6.1f),
            new Vector3(1.0f,0,1.4f),.72f);
        // Open reject tote at the spur discharge; the carton can drop into the bin.
        // Reject tote is contained entirely outside the palletiser fence (x<16 m).
        // The 720 mm reject spur enters the open top with clearance to the tote walls.
        Box("Reject collection bin floor", new Vector3(15.35f, .08f, 7.55f),
            new Vector3(1.1f, .12f, 1.0f), darkSteel);
        Box("Reject collection bin front wall", new Vector3(15.35f, .59f, 7.05f),
            new Vector3(1.1f, .9f, .06f), red);
        Box("Reject collection bin rear wall", new Vector3(15.35f, .59f, 8.05f),
            new Vector3(1.1f, .9f, .06f), red);
        Box("Reject collection bin left wall", new Vector3(14.80f, .59f, 7.55f),
            new Vector3(.06f, .9f, 1.0f), red);
        Box("Reject collection bin right wall", new Vector3(15.90f, .59f, 7.55f),
            new Vector3(.06f, .9f, 1.0f), red);
        Box("Reject bin label plate", new Vector3(15.35f, 1.02f, 7.03f),
            new Vector3(.55f, .12f, .025f), white);

        // Guarded robotic palletizer cell with mesh-like repeated uprights and rails.
        float gx0 = 16.0f, gx1 = 24.0f, gz0 = 4.0f, gz1 = 11.0f, fenceH = 2.2f;
        foreach (float x in new float[] { gx0, gx1 })
        for (float z = gz0; z <= gz1; z += 1.0f)
        {
            // West transfer aperture spans z=5.35..6.85 m. Keep its two jambs
            // at z=5 and z=7, but remove the centre post at z=6.
            if (Mathf.Abs(x-gx0)<.01f && Mathf.Abs(z-6f)<.01f) continue;
            Box("Palletizer perimeter fence post", new Vector3(x, fenceH * .5f, z),
                new Vector3(.07f, fenceH, .07f), safetyYellow);
        }
        // Front fence (z=gz0) is split around a guarded pallet outfeed tunnel.
        // The opening is a deliberate product-transfer aperture, not an unguarded gap.
        Box("Palletizer front lower rail left", new Vector3(17.5f, .18f, gz0),
            new Vector3(3.0f, .08f, .08f), safetyYellow);
        Box("Palletizer front lower rail right", new Vector3(22.5f, .18f, gz0),
            new Vector3(3.0f, .08f, .08f), safetyYellow);
        Box("Palletizer front upper rail left", new Vector3(17.5f, 2.12f, gz0),
            new Vector3(3.0f, .08f, .08f), safetyYellow);
        Box("Palletizer front upper rail right", new Vector3(22.5f, 2.12f, gz0),
            new Vector3(3.0f, .08f, .08f), safetyYellow);

        // Front fence mesh only on the solid sections; keep x=19.1..20.9 clear.
        for (float x = gx0 + .2f; x < gx1; x += .25f)
        {
            if (x > 19.05f && x < 20.95f) continue;
            Box("Palletizer front mesh vertical wire", new Vector3(x, 1.1f, gz0),
                new Vector3(.012f, 1.85f, .012f), darkSteel);
        }
        // Side and rear mesh infill.
        for (float z = gz0 + .2f; z < gz1; z += .25f)
        {
            // Retain a guarded transfer aperture through the west side at z=6.1.
            if (z < 5.35f || z > 6.85f)
                Box("Palletizer left side mesh vertical wire", new Vector3(gx0, 1.1f, z),
                    new Vector3(.012f, 1.85f, .012f), darkSteel);
            Box("Palletizer rear mesh vertical wire", new Vector3(gx1, 1.1f, z),
                new Vector3(.012f, 1.85f, .012f), darkSteel);
        }
        for (float x = gx0 + .2f; x < gx1; x += .25f)
            Box("Palletizer rear cross mesh wire", new Vector3(x, 1.1f, gz1),
                new Vector3(.012f, 1.85f, .012f), darkSteel);

        // Horizontal mesh wires across the front solid sections.
        for (float y = .30f; y < 2.0f; y += .18f)
        {
            Box("Palletizer front mesh horizontal left", new Vector3(17.5f, y, gz0),
                new Vector3(2.95f, .012f, .012f), darkSteel);
            Box("Palletizer front mesh horizontal right", new Vector3(22.5f, y, gz0),
                new Vector3(2.95f, .012f, .012f), darkSteel);
        }

        // Side/rear structural rails.
        Box("Palletizer left side upper rail", new Vector3(gx0, 2.12f, 7.5f),
            new Vector3(.08f, .08f, 7.0f), safetyYellow);
        Box("Palletizer left side lower rail", new Vector3(gx0, .18f, 7.5f),
            new Vector3(.08f, .08f, 7.0f), safetyYellow);
        Box("Palletizer right side upper rail", new Vector3(gx1, 2.12f, 7.5f),
            new Vector3(.08f, .08f, 7.0f), safetyYellow);
        Box("Palletizer right side lower rail", new Vector3(gx1, .18f, 7.5f),
            new Vector3(.08f, .08f, 7.0f), safetyYellow);
        Box("Palletizer rear upper rail", new Vector3(20, 2.12f, gz1),
            new Vector3(8.0f, .08f, .08f), safetyYellow);
        Box("Palletizer rear lower rail", new Vector3(20, .18f, gz1),
            new Vector3(8.0f, .08f, .08f), safetyYellow);

        // Side/rear mesh horizontal wires.
        for (float y = .30f; y < 2.0f; y += .18f)
        {
            if (y < .76f || y > 1.35f)
                Box("Palletizer left side horizontal mesh", new Vector3(gx0, y, 7.5f),
                    new Vector3(.012f, .012f, 6.9f), darkSteel);
            else
            {
                Box("Palletizer left side horizontal mesh lower", new Vector3(gx0, y, 4.675f),
                    new Vector3(.012f, .012f, 1.35f), darkSteel);
                Box("Palletizer left side horizontal mesh upper", new Vector3(gx0, y, 8.925f),
                    new Vector3(.012f, .012f, 4.15f), darkSteel);
            }
            Box("Palletizer right side horizontal mesh", new Vector3(gx1, y, 7.5f),
                new Vector3(.012f, .012f, 6.9f), darkSteel);
            Box("Palletizer rear horizontal mesh", new Vector3(20, y, gz1),
                new Vector3(7.9f, .012f, .012f), darkSteel);
        }

        // Guarded conveyor transfer tunnel through the front fence.
        // Belt is 1.35 m wide; the mesh tunnel provides 1.65 m clear internal width.
        // Its 1.55 m clear height allows pallet loads to pass while preventing hand access.
        float transferX = 20.0f;
        float tunnelZCenter=3.5f;
        float tunnelZLength=1.2f;
        float tunnelSideX = .84f; // 1.68 m clear width around the 1.35 m roller conveyor.
        foreach (int side in new int[] { -1, 1 })
        {
            float sx = transferX + side * tunnelSideX;
            // Continuous side frames run parallel to the outfeed rollers.
            for (float z = tunnelZCenter - tunnelZLength * .5f; z <= tunnelZCenter + tunnelZLength * .5f + .001f; z += 1.1f)
                Box("Outfeed tunnel yellow side upright",
                    new Vector3(sx, 1.12f, z), new Vector3(.06f, 2.24f, .06f), safetyYellow);
            Box("Outfeed tunnel top side rail",
                new Vector3(sx, 2.18f, tunnelZCenter),
                new Vector3(.06f, .08f, tunnelZLength), safetyYellow);
            Box("Outfeed tunnel lower toe kick",
                new Vector3(sx, .20f, tunnelZCenter),
                new Vector3(.06f, .32f, tunnelZLength), steel);
            // Mesh infill stays on the side planes; both end faces remain fully open.
            for(float z=tunnelZCenter-tunnelZLength*.5f+.12f;
                z<=tunnelZCenter+tunnelZLength*.5f-.12f;z+=.14f)
                Box("Outfeed tunnel side mesh vertical",
                    new Vector3(sx, 1.18f, z), new Vector3(.012f, 1.65f, .012f), darkSteel);
            for (float y = .42f; y <= 1.95f; y += .16f)
                Box("Outfeed tunnel side mesh horizontal",
                    new Vector3(sx, y, tunnelZCenter), new Vector3(.012f,.012f,tunnelZLength-.12f),darkSteel);
        }
        // Roof mesh is above the load path and open at both conveyor ends.
        Box("Outfeed tunnel roof side rail left",
            new Vector3(transferX - .84f, 2.18f, tunnelZCenter),
            new Vector3(.06f, .08f, tunnelZLength), safetyYellow);
        Box("Outfeed tunnel roof side rail right",
            new Vector3(transferX + .84f, 2.18f, tunnelZCenter),
            new Vector3(.06f, .08f, tunnelZLength), safetyYellow);
        for (float x = transferX - .78f; x <= transferX + .78f; x += .16f)
            Box("Outfeed tunnel roof mesh wire",
                new Vector3(x, 2.12f, tunnelZCenter),
                new Vector3(.012f, .012f, tunnelZLength), darkSteel);

        // A separate interlocked personnel gate is placed on the left fence section,
        // away from the conveyor transfer opening.
        Box("Palletizer interlocked personnel gate frame",
            new Vector3(17.35f, 1.1f, gz0), new Vector3(1.25f, 2.1f, .07f), safetyYellow);
        for (float x = 16.8f; x <= 17.9f; x += .16f)
            Box("Palletizer personnel gate mesh wire",
                new Vector3(x, 1.1f, gz0 - .04f), new Vector3(.012f, 1.8f, .012f), darkSteel);
        Box("Palletizer gate interlock switch",
            new Vector3(17.92f, 1.1f, gz0 - .08f), new Vector3(.10f, .22f, .12f), darkSteel);

        // Industrial robot base, pedestal, shoulder, arm links and wrist.
        Cylinder("Palletizer robot base", new Vector3(20, .18f, 7.5f),
            new Vector3(.95f, .36f, .95f), darkSteel);
        Cylinder("Palletizer robot pedestal", new Vector3(20, .75f, 7.5f),
            new Vector3(.48f, 1.0f, .48f), blue);
        Cylinder("Palletizer robot shoulder", new Vector3(20, 1.45f, 7.5f),
            new Vector3(.62f, .38f, .62f), safetyOrange);
        Box("Palletizer robot upper arm", new Vector3(20.9f, 1.75f, 7.5f),
            new Vector3(1.9f, .28f, .34f), safetyOrange);
        Cylinder("Palletizer robot elbow", new Vector3(21.8f, 1.75f, 7.5f),
            new Vector3(.42f, .42f, .42f), darkSteel);
        Box("Palletizer robot forearm", new Vector3(22.35f, 1.45f, 7.5f),
            new Vector3(.28f, .85f, .28f), safetyOrange);
        Box("Palletizer vacuum gripper", new Vector3(22.35f, .98f, 7.5f),
            new Vector3(.8f, .12f, .6f), darkSteel);
        for (int i = -1; i <= 1; i++)
        for (int j = -1; j <= 1; j++)
            Cylinder("Palletizer suction cup", new Vector3(22.35f + i * .25f, .88f, 7.5f + j * .18f),
                new Vector3(.10f, .06f, .10f), darkSteel);

        // Pallet magazine, pallet roller infeed, pallet turntable and finished pallet outfeed.
        ConveyorRun("Empty pallet magazine roller conveyor",new Vector3(16.2f,.78f,10.0f),
            new Vector3(5.0f,0,0),1.35f);
        // Three real pallet assemblies rest on the roller crown; remove the detached
        // low-level decks/stringers that previously sat 600 mm below this conveyor.
        for(int n=0;n<3;n++)
            BuildEmptyPalletOnRoller(new Vector3(17.0f+n*1.5f,.845f,10.0f));
        // Turntable top is level with the 845 mm pallet outfeed roller surface.
        Cylinder("Palletizer turntable support plinth",new Vector3(20,.1225f,5.1f),
            new Vector3(2.1f,.1225f,2.1f),steel);
        Cylinder("Palletizer turntable",new Vector3(20,.545f,5.1f),
            new Vector3(2.0f,.30f,2.0f),darkSteel);
        // Pallet outfeed now crosses the fence at 90 degrees through the guarded tunnel.
        ConveyorRun("Finished pallet outfeed rollers",new Vector3(20,.78f,4.1f),
            new Vector3(0,0,-3.5f),1.35f);
        ConveyorRun("Finished pallet outfeed to staging",new Vector3(20,.78f,.6f),
            new Vector3(0,0,-9.1f),1.35f);
        // A 90-degree ball transfer table turns the complete pallet onto a staging
        // roller line. All four finished-pallet positions sit directly on that line.
        BuildBallTransferUnit("Finished pallet outfeed 90 degree transfer",new Vector3(20,.78f,-8.5f),1.35f);
        ConveyorRun("Finished pallet staging conveyor",new Vector3(20,.78f,-8.5f),
            new Vector3(-6.0f,0,0),1.35f);

        // Safety devices remain outside the product path; do not place a light curtain beam
        // across the conveyor opening. Presence sensing is represented by side-mounted scanners.
        Box("Palletizer safety scanner left pedestal", new Vector3(18.8f, .55f, 2.55f),
            new Vector3(.16f, 1.1f, .16f), safetyYellow);
        Box("Palletizer safety scanner right pedestal", new Vector3(21.2f, .55f, 2.55f),
            new Vector3(.16f, 1.1f, .16f), safetyYellow);
        Box("Palletizer safety scanner left head", new Vector3(18.8f, 1.15f, 2.55f),
            new Vector3(.18f, .12f, .18f), red);
        Box("Palletizer safety scanner right head", new Vector3(21.2f, 1.15f, 2.55f),
            new Vector3(.18f, .12f, .18f), red);
        Box("Palletizer E-stop pedestal", new Vector3(15.2f, .55f, 3.3f),
            new Vector3(.20f, 1.1f, .20f), safetyYellow);
        Cylinder("Palletizer emergency stop mushroom", new Vector3(15.2f, 1.15f, 3.3f),
            new Vector3(.16f, .12f, .16f), red);
        Box("Palletizer safety stack light mast", new Vector3(24.5f, 1.5f, 10.8f),
            new Vector3(.06f, 2.7f, .06f), darkSteel);
        foreach (var item in new object[] { new Vector3(24.5f, 2.65f, 10.8f), new Vector3(24.5f, 2.45f, 10.8f), new Vector3(24.5f, 2.25f, 10.8f) })
            Cylinder("Palletizer stack light segment", (Vector3)item, new Vector3(.12f, .12f, .12f), red);

        // Physical floor marking defines the robot exclusion zone and operator access route.
        // Robot-cell boundary is interrupted only where the guarded pallet outfeed crosses it.
        FloorMarkingBox("ROBOT CELL EXCLUSION front west",new Vector3(17.375f,.006f,3.75f),new Vector3(3.25f,.006f,.045f),safetyYellow);
        FloorMarkingBox("ROBOT CELL EXCLUSION front east",new Vector3(22.625f,.006f,3.75f),new Vector3(3.25f,.006f,.045f),safetyYellow);
        FloorMarkingBox("ROBOT CELL EXCLUSION rear",new Vector3(20f,.006f,11.25f),new Vector3(8.5f,.006f,.045f),safetyYellow);
        FloorMarkingBox("ROBOT CELL EXCLUSION west",new Vector3(15.75f,.006f,7.5f),new Vector3(.045f,.006f,7.5f),safetyYellow);
        FloorMarkingBox("ROBOT CELL EXCLUSION east",new Vector3(24.25f,.006f,7.5f),new Vector3(.045f,.006f,7.5f),safetyYellow);
    }

    static void ConveyorRun(string name, Vector3 start, Vector3 delta, float width)
    {
        // All conveyor parts share one centreline and frame. This also aligns the
        // diagonal reject spur correctly instead of rendering it as an axis-aligned box.
        Vector3 travel=new Vector3(delta.x,0f,delta.z);
        float length=travel.magnitude;
        if(length<.12f)return;
        Vector3 direction=travel.normalized;
        Vector3 sideAxis=Vector3.Cross(Vector3.up,direction).normalized;
        Quaternion along=Quaternion.LookRotation(direction,Vector3.up);
        Quaternion across=Quaternion.LookRotation(sideAxis,Vector3.up);
        Vector3 centre=start+delta*.5f; centre.y=.78f;

        // Exact end-to-end length removes the former 80 mm overlap between runs.
        var bed=Box(name+" continuous belt",centre,new Vector3(width,.13f,length),belt);
        bed.transform.rotation=along;
        foreach(int sign in new int[]{-1,1})
        {
            var rail=Box(name+" steel side channel",centre+sideAxis*(sign*(width*.5f+.04f)),
                new Vector3(.08f,.20f,length),steel);
            rail.transform.rotation=along;
        }

        int rollerCount=Mathf.Max(3,Mathf.CeilToInt(length/.22f));
        float rollerMargin=Mathf.Min(.12f,length*.18f);
        Vector3 rollerStart=start+direction*rollerMargin;
        Vector3 rollerEnd=start+delta-direction*rollerMargin;
        for(int i=0;i<=rollerCount;i++)
        {
            Vector3 p=Vector3.Lerp(rollerStart,rollerEnd,(float)i/rollerCount);
            p.y=.6775f; // roller crown touches the belt underside at y=.715 m
            var roller=Cylinder(name+" steel roller",p,new Vector3(.075f,width*.94f,.075f),stainless);
            roller.transform.rotation=Quaternion.FromToRotation(Vector3.up,sideAxis);
            foreach(int sign in new int[]{-1,1})
            {
                var bearing=Box(name+" roller bearing",p+sideAxis*(sign*width*.48f),
                    new Vector3(.04f,.11f,.11f),darkSteel);
                bearing.transform.rotation=along;
            }
        }

        int supports=Mathf.Max(2,Mathf.CeilToInt(length/1.25f));
        for(int i=0;i<=supports;i++)
        {
            Vector3 p=Vector3.Lerp(start,start+delta,(float)i/supports);
            Vector3 left=p+sideAxis*(width*.43f), right=p-sideAxis*(width*.43f);
            var cross=Box(name+" structural cross member",new Vector3(p.x,.665f,p.z),
                new Vector3(width+.24f,.10f,.10f),steel);
            cross.transform.rotation=along;
            foreach(Vector3 leg in new Vector3[]{left,right})
            {
                Box(name+" full height floor anchored leg",new Vector3(leg.x,.355f,leg.z),
                    new Vector3(.09f,.65f,.09f),darkSteel);
                Box(name+" welded foot plate",new Vector3(leg.x,.035f,leg.z),
                    new Vector3(.24f,.07f,.24f),steel);
                Box(name+" anchor bolt",new Vector3(leg.x,.078f,leg.z),
                    new Vector3(.035f,.035f,.035f),stainless);
            }
            if(i%2==0)
            {
                Vector3 a=new Vector3(left.x,.18f,left.z), b=new Vector3(right.x,.61f,right.z);
                var brace=Box(name+" diagonal trestle brace",(a+b)*.5f,
                    new Vector3(.055f,Vector3.Distance(a,b),.055f),steel);
                brace.transform.rotation=Quaternion.FromToRotation(Vector3.up,b-a);
            }
        }

        // Pull-cord devices follow the operator-facing outside edge, not the belt top.
        int cordPosts=Mathf.Max(2,Mathf.CeilToInt(length/2f));
        for(int i=0;i<=cordPosts;i++)
        {
            Vector3 p=Vector3.Lerp(start,start+delta,(float)i/cordPosts);
            Vector3 edge=p-sideAxis*(width*.68f);
            Box(name+" pull cord stanchion foot",new Vector3(edge.x,.035f,edge.z),new Vector3(.16f,.07f,.16f),steel);
            Box(name+" pull cord stanchion",new Vector3(edge.x,.52f,edge.z),new Vector3(.035f,1f,.035f),red);
            Cylinder(name+" pull cord guide",new Vector3(edge.x,1.02f,edge.z),new Vector3(.045f,.045f,.045f),safetyYellow);
            if(i>0)
            {
                Vector3 previous=Vector3.Lerp(start,start+delta,(float)(i-1)/cordPosts);
                Vector3 previousEdge=previous-sideAxis*(width*.68f)+Vector3.up*1.02f;
                Vector3 currentEdge=edge+Vector3.up*1.02f;
                Vector3 cord=currentEdge-previousEdge;
                var cable=Cylinder(name+" emergency stop pull cord",(currentEdge+previousEdge)*.5f,
                    new Vector3(.018f,cord.magnitude*.5f,.018f),red);
                cable.transform.rotation=Quaternion.FromToRotation(Vector3.up,cord.normalized);
            }
        }

        // A compact side-mounted drive exists only on long powered runs.
        // The sealer merge has its own integrated drive, and the accepted
        // palletiser transfer has guarded service-side drives outside this opening.
        // Do not generate generic side motors where they would intrude into those envelopes.
        bool integratedDrive=name=="Packing merge conveyor" ||
                             name=="Accepted cartons into palletiser cell" ||
                             name=="Packing cell B return merge";
        if(length>1.8f && !integratedDrive)
        {
            Vector3 drive=centre-direction*(length*.28f)+sideAxis*(width*.82f)+Vector3.down*.30f;
            // The motor hangs from an adapter plate that reaches back to the side channel.
            var motorMount=Box(name+" motor mounting plate",drive+Vector3.up*.18f,
                new Vector3(.50f,.08f,.36f),darkSteel);
            motorMount.transform.rotation=along;
            var motor=Box(name+" electric motor body",drive,new Vector3(.34f,.28f,.28f),blue);
            motor.transform.rotation=along;
            var fan=Cylinder(name+" motor fan cover",drive+sideAxis*.17f,new Vector3(.18f,.08f,.18f),darkSteel);
            fan.transform.rotation=Quaternion.FromToRotation(Vector3.up,sideAxis);
            var gear=Box(name+" reduction gearbox",drive+sideAxis*.28f,new Vector3(.22f,.24f,.22f),steel);
            gear.transform.rotation=along;
            var chain=Box(name+" drive chain guard",drive+sideAxis*.14f+Vector3.down*.08f,
                new Vector3(.42f,.30f,.055f),safetyYellow);
            chain.transform.rotation=along;
            var junction=Box(name+" motor junction box",drive-direction*.20f+Vector3.up*.10f,
                new Vector3(.12f,.16f,.12f),darkSteel);
            junction.transform.rotation=along;
        }

        // Belt ends meet the transfer/next conveyor datum directly; no duplicated
        // end drum is placed inside a perpendicular joint.
    }

    static void BuildBallTransferUnit(string name,Vector3 centre,float width)
    {
        // Shallow flush transfer table with a compact ball grid at belt crown height.
        var deck=Box(name+" support deck",new Vector3(centre.x,.70f,centre.z),
            new Vector3(width+.12f,.10f,width+.12f),darkSteel);
        Collider deckCollider=deck.GetComponent<Collider>();
        if(deckCollider!=null)Object.DestroyImmediate(deckCollider);
        const int count=5;
        for(int x=0;x<count;x++)for(int z=0;z<count;z++)
        {
            Vector3 p=centre+new Vector3((x-(count-1)*.5f)*.18f,.80f,(z-(count-1)*.5f)*.18f);
            var ball=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name=name+" stainless ball transfer unit";
            ball.transform.SetParent(root,false);
            ball.transform.position=p;
            ball.transform.localScale=Vector3.one*.09f;
            ball.GetComponent<Renderer>().sharedMaterial=stainless;
            Collider col=ball.GetComponent<Collider>();
            if(col!=null)Object.DestroyImmediate(col);
        }
    }

    static void BuildPalletiserSideTransferGuard()
    {
        float x0=16f,x1=19f,nearZ=5.45f,farZ=6.75f;
        foreach(float z in new float[]{nearZ,farZ})
        {
            Box("Palletiser transfer guard lower rail",new Vector3((x0+x1)*.5f,.20f,z),
                new Vector3(x1-x0,.10f,.07f),safetyYellow);
            Box("Palletiser transfer guard upper rail",new Vector3((x0+x1)*.5f,2.12f,z),
                new Vector3(x1-x0,.10f,.07f),safetyYellow);
            for(float x=x0+.10f;x<x1;x+=.22f)
                Box("Palletiser transfer guard mesh upright",new Vector3(x,1.12f,z),
                    new Vector3(.012f,1.72f,.012f),darkSteel);
            for(float y=.38f;y<2f;y+=.16f)
                Box("Palletiser transfer guard mesh rail",new Vector3((x0+x1)*.5f,y,z),
                    new Vector3(x1-x0,.012f,.012f),darkSteel);
        }
    }

    static void PackingStation(string name, Vector3 origin)
    {
        Transform cell=new GameObject(name).transform;
        cell.SetParent(root,false);
        cell.localPosition=origin;

        Box("Height-adjustable packing bench top",new Vector3(0,.92f,0),new Vector3(2.2f,.12f,1.1f),stainless,cell);
        for(int x=-1;x<=1;x+=2) for(int z=-1;z<=1;z+=2)
            Box("Bench leg",new Vector3(x*.92f,.45f,z*.42f),new Vector3(.08f,.9f,.08f),darkSteel,cell);
        FloorMarkingBox("Anti-fatigue mat",new Vector3(0,.025f,-1.05f),new Vector3(2.4f,.04f,1.0f),darkSteel,cell);

        // Defined manual packing work: component checking, carton blank handling,
        // flap folding and hand-tape application. Identification remains automatic.
        Box("Packing parts tray left",new Vector3(-.72f,1.105f,.05f),new Vector3(.42f,.25f,.45f),plastic,cell);
        Box("Packing dunnage tray right",new Vector3(.72f,1.105f,.05f),new Vector3(.42f,.25f,.45f),plastic,cell);
        Box("Hand tape dispenser",new Vector3(.82f,1.10f,-.25f),new Vector3(.28f,.24f,.3f),red,cell);
        Box("Manual component go-no-go inspection fixture",new Vector3(-.82f,1.06f,-.3f),new Vector3(.30f,.16f,.22f),darkSteel,cell);
        Box("Flat-pack carton blank stack",new Vector3(-.30f,1.03f,.22f),new Vector3(.48f,.10f,.36f),carton,cell);
        Box("Carton flap-folding gauge",new Vector3(.30f,1.02f,.18f),new Vector3(.30f,.08f,.28f),stainless,cell);
        // Task illumination is supplied by the mounted spotlights in BuildLighting;
        // remove the old unsupported arm and luminaire bars that floated above the bench.

        // The same open tote geometry is used at source and destination. The base rests
        // on the adjustable lift platform; the carton sits on the base without clipping.
        BuildOpenTote("Infeed tote",new Vector3(-1.55f,.805f,0f),plastic,cell,false);
        BuildOpenTote("Outfeed tote",new Vector3(1.55f,.805f,0f),plastic,cell,true);
        // Two discrete 5 kg cartons support repeated pick/pack/place cycles.
        for(int cartonIndex=0;cartonIndex<2;cartonIndex++)
        {
            // Two 360 x 300 mm cartons fit side-by-side in the 680 mm internal
            // tote length. This avoids an open carton flap intersecting the next load.
            float cartonZ=cartonIndex==0 ? -.16f : .16f;
            var test=Box("5KG_OCRA_TEST_CARTON_"+(cartonIndex+1),
                new Vector3(-1.55f,.985f,cartonZ),new Vector3(.36f,.28f,.30f),carton,cell);
            var rb=test.AddComponent<Rigidbody>();
            rb.mass=5f;
            rb.interpolation=RigidbodyInterpolation.Interpolate;
            var boxData=test.AddComponent<OCRABox>();
            BuildCartonFlaps(test,boxData,carton);
            // The two cartons are stored front-to-back. Hide only the two flap faces
            // which would intersect the neighbouring carton while both are in the tote.
            boxData.SetStoredFlapVisibility(cartonIndex==0
                ? new bool[]{false,true,true,true}
                : new bool[]{true,false,true,true});
            FloorMarkingBox("Carton grip label left",new Vector3(0f,0f,-.153f),
                new Vector3(.12f,.08f,.006f),white,test.transform);
            FloorMarkingBox("Carton grip label right",new Vector3(0f,0f,.153f),
                new Vector3(.12f,.08f,.006f),white,test.transform);
        }
        // Workcell is identified by its compact floor boundary and task setup, not a floating wall/text banner.
    }

    static void BuildOpenTote(string name,Vector3 centre,Material toteMaterial,Transform parent,bool openRear)
    {
        // Internal opening is 680 x 680 mm and the source cartons are 360 x 280 mm.
        // The bottom face is at y=.69 m, matching the top of the lift table platform.
        Box(name+" base",centre,new Vector3(.78f,.08f,.78f),toteMaterial,parent);
        float wallY=centre.y+.35f;
        // A 620 mm central access aperture lets the operator grip the carton from
        // the front without the glove mesh clipping the tote cheeks.
        Box(name+" front wall left cheek",new Vector3(centre.x-.35f,wallY,centre.z-.365f),new Vector3(.08f,.62f,.05f),toteMaterial,parent);
        Box(name+" front wall right cheek",new Vector3(centre.x+.35f,wallY,centre.z-.365f),new Vector3(.08f,.62f,.05f),toteMaterial,parent);
        // The source retains a rear stop; the outfeed is fully open toward its conveyor spur.
        if(!openRear)
            Box(name+" rear retaining wall",new Vector3(centre.x,wallY,centre.z+.365f),
                new Vector3(.78f,.62f,.05f),toteMaterial,parent);
        Box(name+" left wall",new Vector3(centre.x-.365f,wallY,centre.z),new Vector3(.05f,.62f,.68f),toteMaterial,parent);
        Box(name+" right wall",new Vector3(centre.x+.365f,wallY,centre.z),new Vector3(.05f,.62f,.68f),toteMaterial,parent);
    }

    static void BuildCartonFlaps(GameObject cartonObject,OCRABox boxData,Material cartonMaterial)
    {
        Transform parent=cartonObject.transform;
        Transform[] flaps=new Transform[4];
        Vector3[] closedPositions={
            new Vector3(0f,.147f,.075f),
            new Vector3(0f,.147f,-.075f),
            new Vector3(.075f,.147f,0f),
            new Vector3(-.075f,.147f,0f)
        };
        Quaternion[] closedRotations={
            Quaternion.Euler(90f,0f,0f),
            Quaternion.Euler(-90f,0f,0f),
            Quaternion.Euler(0f,0f,90f),
            Quaternion.Euler(0f,0f,-90f)
        };
        flaps[0]=Box("Carton flap rear",new Vector3(0f,.215f,.15f),
            new Vector3(.36f,.15f,.015f),cartonMaterial,parent).transform;
        flaps[1]=Box("Carton flap front",new Vector3(0f,.215f,-.15f),
            new Vector3(.36f,.15f,.015f),cartonMaterial,parent).transform;
        flaps[2]=Box("Carton flap right",new Vector3(.18f,.215f,0f),
            new Vector3(.015f,.15f,.30f),cartonMaterial,parent).transform;
        flaps[3]=Box("Carton flap left",new Vector3(-.18f,.215f,0f),
            new Vector3(.015f,.15f,.30f),cartonMaterial,parent).transform;
        foreach(Transform flap in flaps)
        {
            Collider col=flap.GetComponent<Collider>();
            if(col!=null) Object.DestroyImmediate(col);
        }
        Material tape=Mat("Industrial carton sealing tape",new Color(.78f,.70f,.48f));
        var tapeStrip=Box("Applied carton sealing tape",new Vector3(0f,.156f,0f),
            new Vector3(.055f,.004f,.30f),tape,parent);
        Collider tapeCollider=tapeStrip.GetComponent<Collider>();
        if(tapeCollider!=null) Object.DestroyImmediate(tapeCollider);
        boxData.ConfigureCartonFlaps(flaps,closedPositions,closedRotations,tapeStrip);
    }

    static void BuildOpenPortalSealer(Vector3 origin)
    {
        float x=origin.x,z=origin.z;
        // Powered rollers pass through the centre aperture. Cabinets sit outside the
        // 1.0 m product width; the overhead bridge maintains about 1.2 m clear height.
        foreach(int side in new int[]{-1,1})
            Box("Automatic carton taper / sealer side cabinet",new Vector3(x+side*.68f,1.42f,z),
                new Vector3(.24f,1.16f,1.80f),blue);
        Box("Automatic carton taper / sealer overhead bridge",new Vector3(x,2.12f,z),
            new Vector3(1.55f,.24f,1.92f),blue);
        foreach(int side in new int[]{-1,1})
        foreach(int end in new int[]{-1,1})
        {
            // Leg top touches the cabinet underside at y=.84 without penetrating it.
            Vector3 p=new Vector3(x+side*.68f,.42f,z+end*.68f);
            Box("Carton sealer floor support leg",p,new Vector3(.10f,.84f,.10f),darkSteel);
            Box("Carton sealer anchor foot",new Vector3(p.x,.045f,p.z),new Vector3(.22f,.07f,.22f),steel);
        }
        Box("Sealer automatic vision and tape head",new Vector3(x-.88f,1.42f,z),
            new Vector3(.16f,.28f,.22f),stainless);
        Box("Sealer infeed sensor",new Vector3(x,1.94f,z-.92f),new Vector3(1.15f,.08f,.06f),darkSteel);
        Box("Sealer outfeed sensor",new Vector3(x,1.94f,z+.92f),new Vector3(1.15f,.08f,.06f),darkSteel);
    }
    static void Bench(string name, Vector3 p, Vector3 size)
    {
        Box(name+" top",p,size,stainless);
        for(int x=-1;x<=1;x+=2) for(int z=-1;z<=1;z+=2)
            Box(name+" leg",new Vector3(p.x+x*(size.x*.42f),p.y-.45f,p.z+z*(size.z*.4f)),new Vector3(.08f,.9f,.08f),darkSteel);
    }
    static void PalletLoad(string name,Vector3 p,float sx,float sz,float h,int rows,int cols)
    {
        // p.y is the actual pallet underside datum. Stringers and deck are stacked
        // edge-to-edge rather than intersecting; the same helper supports floor and
        // roller-conveyor staging heights.
        float palletTop=p.y+.16f;
        for(int i=0;i<3;i++)
            Box(name+" pallet bearer",new Vector3(p.x-sx*.34f+i*sx*.34f,p.y+.045f,p.z),
                new Vector3(.12f,.09f,sz*.92f),darkSteel);
        Box(name+" timber pallet deck",new Vector3(p.x,p.y+.125f,p.z),
            new Vector3(sx,.07f,sz),carton);

        float cw=sx/cols*.94f,cd=sz/rows*.94f,ch=h/2f;
        for(int layer=0;layer<2;layer++)
        for(int r=0;r<rows;r++)
        for(int col=0;col<cols;col++)
        {
            float px=p.x-sx*.5f+cw*.5f+col*(sx/cols);
            float pz=p.z-sz*.5f+cd*.5f+r*(sz/rows);
            float py=palletTop+ch*.5f+layer*ch;
            Box(name+" carton L"+layer+" R"+r+" C"+col,
                new Vector3(px,py,pz),new Vector3(cw,ch,cd),carton);
        }
        for(int x=-1;x<=1;x+=2)
        for(int z=-1;z<=1;z+=2)
            Box(name+" stretch wrap corner",
                new Vector3(p.x+x*sx*.485f,palletTop+h*.5f,p.z+z*sz*.485f),
                new Vector3(.012f,h,.012f),glass);
    }

    static void BuildEmptyPalletOnRoller(Vector3 underside)
    {
        const float sx=1.2f,sz=1.0f;
        for(int i=0;i<3;i++)
            Box("Empty pallet magazine stringer",
                new Vector3(underside.x-sx*.34f+i*sx*.34f,underside.y+.045f,underside.z),
                new Vector3(.12f,.09f,sz*.92f),darkSteel);
        Box("Empty pallet magazine deck",new Vector3(underside.x,underside.y+.125f,underside.z),
            new Vector3(sx,.07f,sz),carton);
    }
    static void BuildRackRow(Vector3 origin,int bays,int levels)
    {
        for(int b=0;b<=bays;b++)
        {
            float x=origin.x+b*2.6f;
            Box("Selective rack upright",new Vector3(x,2.7f,origin.z),new Vector3(.12f,5.4f,.12f),blue);
            Box("Rack base plate",new Vector3(x,.08f,origin.z),new Vector3(.38f,.12f,.38f),steel);
        }
        for(int lev=0;lev<levels;lev++)
        {
            float y=1.1f+lev*1.65f;
            for(int b=0;b<bays;b++)
            {
                float x=origin.x+1.3f+b*2.6f;
                Box("Rack orange beam",new Vector3(x,y,origin.z),new Vector3(2.5f,.12f,.12f),safetyOrange);
                float deckTop = y - .09f + .0225f;
                Box("Rack mesh deck",new Vector3(x,y-.09f,origin.z),new Vector3(2.45f,.045f,1.0f),steel);
                // Carton base is exactly on the deck; no visible 15 cm floating gap.
                Box("Rack stored carton",new Vector3(x,deckTop + .36f,origin.z),new Vector3(1.0f,.72f,.78f),carton);
                // Rear stop and pallet support beams make the load placement legible.
                Box("Rack rear load stop",new Vector3(x,deckTop + .12f,origin.z+.47f),new Vector3(2.35f,.24f,.05f),darkSteel);
            }
        }
        for(int b=0;b<bays;b++)
        {
            float x=origin.x+1.3f+b*2.6f;
            Box("Rack end-of-aisle guard",new Vector3(x,.55f,origin.z-0.72f),new Vector3(.14f,1.1f,.14f),safetyYellow);
        }
    }

    static void BuildOCRAWorkcell()
    {
        // Dedicated OCRA observation envelope around the two manual packing cells.
        // The workbenches and 5 kg test cartons are created by BuildProcessFlow/PackingStation.
        // This method adds measurable reference geometry and task-location markers only.
        FloorMarkingBox("OCRA workcell observation boundary front west",new Vector3(1.625f,.008f,-2.35f),new Vector3(3.75f,.006f,.06f),safetyYellow);
        FloorMarkingBox("OCRA workcell observation boundary front centre",new Vector3(7f,.008f,-2.35f),new Vector3(5f,.006f,.06f),safetyYellow);
        FloorMarkingBox("OCRA workcell observation boundary front east",new Vector3(12.375f,.008f,-2.35f),new Vector3(3.75f,.006f,.06f),safetyYellow);
        // Split the rear observation boundary around the powered merge conveyor at x=9.
        FloorMarkingBox("OCRA workcell observation boundary rear west",new Vector3(4.075f,.008f,4.55f),new Vector3(8.65f,.006f,.06f),safetyYellow);
        FloorMarkingBox("OCRA workcell observation boundary rear east",new Vector3(11.925f,.008f,4.55f),new Vector3(4.65f,.006f,.06f),safetyYellow);
        FloorMarkingBox("OCRA workcell observation boundary left",new Vector3(-.25f,.008f,1.1f),new Vector3(.06f,.006f,6.9f),safetyYellow);
        FloorMarkingBox("OCRA workcell observation boundary right",new Vector3(14.25f,.008f,1.1f),new Vector3(.06f,.006f,6.9f),safetyYellow);

        // Compact 2 m x 2 m calibration square is kept in the clear west-side
        // survey pocket, not beneath the conveyors or packing benches.
        for(int i=0;i<=4;i++)
        {
            float x=-20f+i*.5f;
            FloorMarkingBox("Mocap calibration grid longitudinal",new Vector3(x,.006f,3f),
                new Vector3(.012f,.004f,2f),white);
        }
        for(int j=0;j<=4;j++)
        {
            float z=2f+j*.5f;
            FloorMarkingBox("Mocap calibration grid transverse",new Vector3(-19f,.006f,z),
                new Vector3(2f,.004f,.012f),white);
        }

        // Source and destination reference markers align with the actual tote centres.
        foreach(float x in new float[]{4f,10f})
        {
            FloorMarkingFloorMarkingCylinder("OCRA SOURCE position marker",new Vector3(x-1.55f,.006f,.48f),
                new Vector3(.22f,.006f,.22f),green);
            FloorMarkingFloorMarkingCylinder("OCRA PLACE position marker",new Vector3(x+1.55f,.006f,.48f),
                new Vector3(.22f,.006f,.22f),safetyOrange);
        }

        // External motion-capture reference mast stays inside the calibration pocket.
        Box("Mocap calibration mast",new Vector3(-19f,1.4f,3f),
            new Vector3(.06f,2.8f,.06f),darkSteel);
        Cylinder("Mocap calibration target upper",new Vector3(-19f,2.75f,3f),
            new Vector3(.12f,.12f,.12f),red);
        Cylinder("Mocap calibration target lower",new Vector3(-19f,.25f,3f),
            new Vector3(.12f,.12f,.12f),green);
    }


    static void BuildErgonomicAndSafetyInstrumentation()
    {
        // Clear, separated observation cell with visual reach bands rather than large floating text.
        foreach (float x in new float[] { 4f, 10f })
        {
            // Floor reach-distance bands around the operator's standing position.
            FloorMarkingCylinder("OCRA neutral reach reference",new Vector3(x,.009f,-1.15f),
                new Vector3(1.0f,.006f,1.0f),green);
            FloorMarkingCylinder("OCRA extended reach reference",new Vector3(x,.009f,-1.15f),
                new Vector3(1.65f,.006f,1.65f),safetyYellow);
            FloorMarkingBox("OCRA operator standing mat",new Vector3(x,.012f,-1.15f),
                new Vector3(.85f,.020f,.65f),darkSteel);
            // Adjustable lift table / source tote platform to reduce low-level pickup.
            Box("Height adjustable source lift platform",new Vector3(x-1.55f,.715f,0f),
                new Vector3(.88f,.10f,.88f),stainless);
            Box("Lift table scissor support",new Vector3(x-1.55f,.505f,0f),
                new Vector3(.55f,.42f,.08f),darkSteel);
            Box("Height adjustable destination stand",new Vector3(x+1.55f,.715f,0f),
                new Vector3(.88f,.10f,.88f),stainless);
            // Runtime hand poses come from the worker rig; no static floating hand markers.
        }

        // Distinct visible pinch / crush hazard locations at conveyor transfers.
        Vector3[] pinchPoints = {
            new Vector3(-3f,0f,-2.5f),   // inbound-to-transfer elbow
            new Vector3(9f,0f,3f),      // pack-feed-to-merge elbow
            new Vector3(14.5f,0f,6.1f)  // inspection/reject diverter
        };
        // High-contrast diagonal hatch pads sit beside (not on top of) the belts.
        BuildHazardHatching("Inbound transfer pinch-point hatch",new Vector3(-1.9f,.008f,-2.5f),.90f,.48f);
        BuildHazardHatching("Pack merge pinch-point hatch",new Vector3(9.85f,.008f,3.0f),.90f,.48f);
        BuildHazardHatching("Inspection reject-diverter hatch",new Vector3(14.5f,.008f,5.05f),.90f,.48f);
        foreach(Vector3 point in pinchPoints)
        {
            var hz=new GameObject("HAZARD_VOLUME_CONVEYOR_PINCH");
            hz.transform.SetParent(root,false);
            hz.transform.localPosition=new Vector3(point.x,1.0f,point.z);
            var bc=hz.AddComponent<BoxCollider>();
            bc.isTrigger=true;
            bc.size=new Vector3(.9f,1.8f,.8f);
            var monitor=hz.AddComponent<OCRAHazardVolume>();
            monitor.hazard="Conveyor transfer nip / pinch point";
            monitor.eventCode="CONVEYOR_PINCH_ZONE_ENTRY";
        }

        // Slip/trip and manual-handling boundary markers around the pack-cell approach.
        // Pinch-point warning hatching is localized beside the conveyor transfers.
        // Remove the old long red bars that crossed process flow and pedestrian access.
        AddFloorDirectionArrow("Pedestrian gate entry marking A",new Vector3(4f,0,-1.25f),Vector3.forward,.40f,.20f,white);
        AddFloorDirectionArrow("Pedestrian gate entry marking B",new Vector3(10f,0,-1.25f),Vector3.forward,.40f,.20f,white);

        // Runtime exposure monitor samples hand height and reach proxy; not a validated OCRA score.
        var monitorRoot = new GameObject("OCRA_EXPOSURE_MONITOR");
        monitorRoot.transform.SetParent(root, false);
        var exposure = monitorRoot.AddComponent<OCRAExposureMonitor>();
        exposure.headOrUpperTrunkProxy = null; // assigned to XR camera in BuildQuestStation
    }

    static void BuildHazardHatching(string name,Vector3 centre,float length,float width)
    {
        // Alternate yellow/black diagonal bars form a compact machinery boundary pad.
        const int count=7;
        float pitch=length/count;
        for(int i=0;i<count;i++)
        {
            Material stripe=(i%2==0) ? safetyYellow : darkSteel;
            GameObject bar=FloorMarkingBox(name+" diagonal safety stripe",
                new Vector3(centre.x-length*.5f+pitch*(i+.5f),centre.y,centre.z),
                new Vector3(pitch*.58f,.006f,width),stripe);
            bar.transform.rotation=Quaternion.Euler(0f,35f,0f);
        }
    }

    static void AddFloorDirectionArrow(string name,Vector3 centre,Vector3 direction,float length,float width,Material material)
    {
        direction=Vector3.ProjectOnPlane(direction,Vector3.up).normalized;
        if(direction.sqrMagnitude<.001f)return;
        GameObject arrow=new GameObject(name);
        arrow.transform.SetParent(root,false);
        arrow.transform.position=new Vector3(centre.x,.004f,centre.z);
        arrow.transform.rotation=Quaternion.LookRotation(direction,Vector3.up);
        float halfW=width*.5f, halfL=length*.5f;
        Vector3[] vertices={
            new Vector3(-halfW,0,-halfL), new Vector3(halfW,0,-halfL),
            new Vector3(halfW,0,length*.12f), new Vector3(width*.95f,0,length*.12f),
            new Vector3(0,0,halfL), new Vector3(-width*.95f,0,length*.12f),
            new Vector3(-halfW,0,length*.12f)
        };
        int[] triangles={0,2,1,0,6,2,6,3,2,6,4,3,6,5,4};
        Mesh mesh=new Mesh(); mesh.name=name+" marking mesh";
        mesh.vertices=vertices; mesh.triangles=triangles; mesh.RecalculateNormals(); mesh.RecalculateBounds();
        arrow.AddComponent<MeshFilter>().sharedMesh=mesh;
        arrow.AddComponent<MeshRenderer>().sharedMaterial=material;
    }

    static void BuildSafetyAndSignage()
    {
        // Main pedestrian aisle sits between the south wall and south portal-column row.
        // Direct access spurs lead to the two manual cells via dedicated barrier gates.
        FloorMarkingBox("MAIN_GREEN_PEDESTRIAN_SPINE",new Vector3(0,.004f,-13.25f),new Vector3(39,.008f,1.2f),green);
        // Continuous 50 mm white lines contain the walkway between the dock bumpers
        // and the south portal-column row; neither is crossed by the route.
        FloorMarkingBox("Pedestrian spine edge north",new Vector3(0,.034f,-12.65f),new Vector3(39f,.012f,.05f),white);
        FloorMarkingBox("Pedestrian spine edge south",new Vector3(0,.034f,-13.85f),new Vector3(39f,.012f,.05f),white);
        foreach(float stationX in new float[]{4f,10f})
        {
            // 1 m clear pedestrian spurs run from the perimeter spine through the
            // designated gates to the operator standing mats at the workcells.
            FloorMarkingBox("Pedestrian aisle access spur",new Vector3(stationX,.004f,-7.10f),new Vector3(1.0f,.008f,12.8f),green);
            for(int i=0;i<5;i++)
                FloorMarkingBox("Pedestrian gate threshold stripe",new Vector3(stationX-.36f+i*.18f,.01f,-1.82f),new Vector3(.10f,.006f,.58f),white);
            AddFloorDirectionArrow("Pedestrian access spur direction",new Vector3(stationX,0f,-6.0f),Vector3.forward,.52f,.24f,white);
        }
        // Small direction chevrons identify the actual material sequence. No oversized
        // wall text: arrows sit beside the relevant conveyor, transfer and work zone.
        AddFloorDirectionArrow("Inbound process direction marking",new Vector3(-8f,0,-3.28f),Vector3.right,.62f,.28f,white);
        AddFloorDirectionArrow("Transfer process direction marking",new Vector3(-3.78f,0,.20f),Vector3.forward,.62f,.28f,white);
        AddFloorDirectionArrow("Pack feed process direction marking",new Vector3(1f,0,4.12f),Vector3.right,.62f,.28f,white);
        AddFloorDirectionArrow("Cell A takeaway direction marking",new Vector3(6.15f,0,.70f),Vector3.forward,.54f,.24f,white);
        AddFloorDirectionArrow("Cell B takeaway direction marking",new Vector3(12.15f,0,.70f),Vector3.forward,.54f,.24f,white);
        AddFloorDirectionArrow("Sealer merge direction marking",new Vector3(9.82f,0,4.8f),Vector3.forward,.62f,.28f,white);
        AddFloorDirectionArrow("Inspection line direction marking",new Vector3(12.4f,0,7.12f),Vector3.right,.62f,.28f,white);
        AddFloorDirectionArrow("Reject spur direction marking",new Vector3(15.53f,0,6.42f),new Vector3(1f,0f,1.4f),.48f,.22f,safetyYellow);
        AddFloorDirectionArrow("Palletiser infeed direction marking",new Vector3(17.45f,0,7.18f),Vector3.right,.62f,.28f,white);
        AddFloorDirectionArrow("Palletiser outfeed direction marking",new Vector3(21.05f,0,2.85f),Vector3.back,.62f,.28f,white);
        // No zebra stripes are painted across a conveyor where there is no pedestrian crossing.
        // Fixed conveyor guard arranged PARALLEL to the pack-feed belt.
        // The previous single transverse fence visually cut across the production route.
        // The belt centreline is z=3.0 m; belt width is 1.0 m. Guard panels sit outside
        // the product envelope, leaving both ends open for cartons to enter/leave.
        float guardStartX = -2.0f;
        float guardEndX = 8.0f;
        float guardNearZ = 2.18f;
        float guardFarZ = 3.82f;
        float guardHeight = 2.05f;
        float guardPanelPitch = 1.0f;

        for(float x=guardStartX;x<=guardEndX+.001f;x+=guardPanelPitch)
        {
            foreach(float z in new float[]{guardNearZ,guardFarZ})
            {
                // The Cell A takeaway spur crosses the near-side guard at x=5.55.
                // Omit the two standard posts only on that side and install exact
                // jamb posts outside the 720 mm conveyor/side-channel envelope.
                bool insideCellATransfer=Mathf.Abs(z-guardNearZ)<.01f &&
                    (Mathf.Abs(x-5f)<.01f || Mathf.Abs(x-6f)<.01f);
                if(insideCellATransfer) continue;
                Box("Pack conveyor guard upright",new Vector3(x,guardHeight*.5f,z),
                    new Vector3(.07f,guardHeight,.07f),safetyYellow);
                Box("Pack conveyor guard foot plate",new Vector3(x,.045f,z),
                    new Vector3(.20f,.07f,.20f),steel);
            }
        }
        foreach(float x in new float[]{5.05f,6.05f})
        {
            Box("Pack conveyor spur transfer gate jamb",new Vector3(x,guardHeight*.5f,guardNearZ),
                new Vector3(.07f,guardHeight,.07f),safetyYellow);
            Box("Pack conveyor spur transfer gate jamb foot",new Vector3(x,.045f,guardNearZ),
                new Vector3(.20f,.07f,.20f),steel);
        }

        // Parallel rails and mesh stay on the two guard planes. On the near side,
        // the rail/mesh/toe-kick is split to leave a clear transfer portal over the
        // Cell A spur; the far side remains continuously guarded.
        foreach(float z in new float[]{guardNearZ,guardFarZ})
        {
            bool transferSide=Mathf.Abs(z-guardNearZ)<.01f;
            if(transferSide)
            {
                BuildGuardRailSegment("Pack conveyor guard top rail west",guardStartX,5.05f,2.02f,z,.08f,.08f,safetyYellow);
                BuildGuardRailSegment("Pack conveyor guard top rail east",6.05f,guardEndX,2.02f,z,.08f,.08f,safetyYellow);
                BuildGuardRailSegment("Pack conveyor guard mid rail west",guardStartX,5.05f,1.02f,z,.06f,.06f,safetyYellow);
                BuildGuardRailSegment("Pack conveyor guard mid rail east",6.05f,guardEndX,1.02f,z,.06f,.06f,safetyYellow);
            }
            else
            {
                BuildGuardRailSegment("Pack conveyor guard top rail",guardStartX,guardEndX,2.02f,z,.08f,.08f,safetyYellow);
                BuildGuardRailSegment("Pack conveyor guard mid rail",guardStartX,guardEndX,1.02f,z,.06f,.06f,safetyYellow);
            }

            for(float x=guardStartX+.12f;x<guardEndX;x+=.12f)
            {
                if(transferSide && x>5.00f && x<6.10f) continue;
                Box("Pack conveyor guard vertical mesh wire",new Vector3(x,1.48f,z),
                    new Vector3(.012f,.88f,.018f),darkSteel);
            }

            for(float y=1.12f;y<=1.88f;y+=.12f)
            {
                if(transferSide)
                {
                    BuildGuardRailSegment("Pack conveyor guard horizontal mesh west",guardStartX,5.05f,y,z,.012f,.018f,darkSteel);
                    BuildGuardRailSegment("Pack conveyor guard horizontal mesh east",6.05f,guardEndX,y,z,.012f,.018f,darkSteel);
                }
                else
                    BuildGuardRailSegment("Pack conveyor guard horizontal mesh",guardStartX,guardEndX,y,z,.012f,.018f,darkSteel);
            }

            if(transferSide)
            {
                BuildGuardRailSegment("Pack conveyor guard toe kick west",guardStartX,5.05f,.16f,z,.22f,.06f,steel);
                BuildGuardRailSegment("Pack conveyor guard toe kick east",6.05f,guardEndX,.16f,z,.22f,.06f,steel);
            }
            else
                BuildGuardRailSegment("Pack conveyor guard toe kick",guardStartX,guardEndX,.16f,z,.22f,.06f,steel);
        }

        // Clearly marked open infeed and outfeed portals: no mesh, posts or crossbar
        // across the belt at x=-2 or x=8.
        foreach (float xPortal in new float[] { guardStartX, guardEndX })
        {
            FloorMarkingBox("Pack conveyor portal warning floor line",new Vector3(xPortal,.006f,3.0f),
                new Vector3(.06f,.012f,1.35f),safetyYellow);
        }

        // Emergency stop stations and visual warning stacks.
        foreach(float x in new float[]{2.5f,6.5f,13.0f})
        {
            Cylinder("Emergency stop mushroom red",new Vector3(x,1.2f,4.05f),new Vector3(.18f,.12f,.18f),red);
            Box("Emergency stop yellow backing",new Vector3(x,1.05f,4.05f),new Vector3(.38f,.10f,.38f),safetyYellow);
            Label("E-STOP",new Vector3(x,1.48f,4.05f),new Vector3(0,0,0),.11f,Color.red);
            Box("Stack light pole",new Vector3(x,2.35f,4.2f),new Vector3(.05f,.8f,.05f),darkSteel);
            Cylinder("Stack light red",new Vector3(x,2.68f,4.2f),new Vector3(.12f,.12f,.12f),red);
            Cylinder("Stack light amber",new Vector3(x,2.48f,4.2f),new Vector3(.12f,.12f,.12f),safetyYellow);
            Cylinder("Stack light green",new Vector3(x,2.28f,4.2f),new Vector3(.12f,.12f,.12f),green);
        }
        // Hazard floor hatching around machinery; visually distinct from the pedestrian lane.
        // Hazard hatch pads are generated beside the actual transfer and diverter points.
        Label("PPE REQUIRED",new Vector3(-18,3.4f,14.82f),new Vector3(0,180,0),.25f,Color.red);
        Label("MANUAL HANDLING CELL  /  5 kg TEST LOAD",new Vector3(7,3.4f,14.82f),new Vector3(0,180,0),.22f,Color.black);
        Label("NO VEHICLE ROUTE THROUGH OCRA CELL",new Vector3(17,3.4f,14.82f),new Vector3(0,180,0),.18f,Color.red);
        // Safety boundary around the manual OCRA cell, with gated access.
        for(int x=1;x<=13;x+=2)
        {
            Box("OCRA cell barrier post",new Vector3(x,.7f,-1.8f),new Vector3(.07f,1.4f,.07f),safetyYellow);
            int railCentre=x+1;
            // Purpose-built access openings align with the pedestrian spurs.
            if(x<12 && railCentre!=4 && railCentre!=10)
                Box("OCRA cell barrier rail",new Vector3(railCentre,.9f,-1.8f),new Vector3(2,.06f,.06f),safetyYellow);
        }
        // Fire extinguishers and first-aid station.
        Box("Fire extinguisher cabinet",new Vector3(-19,1.0f,12.8f),new Vector3(.65f,1.4f,.3f),red);
        Label("FIRE",new Vector3(-19,1.85f,12.6f),new Vector3(0,0,0),.12f,Color.red);
        Box("First aid station",new Vector3(19,1.0f,12.8f),new Vector3(.75f,1.3f,.3f),green);
        Label("FIRST AID",new Vector3(19,1.8f,12.6f),new Vector3(0,0,0),.12f,Color.green);
    }
    static void BuildGuardRailSegment(string name,float startX,float endX,float y,float z,
        float height,float depth,Material material)
    {
        float length=endX-startX;
        if(length<.02f) return;
        Box(name,new Vector3((startX+endX)*.5f,y,z),
            new Vector3(length,height,depth),material);
    }

    static void BuildLighting()
    {
        for(int x=-15;x<=25;x+=6) for(int z=-9;z<=9;z+=9)
        {
            // Suspended high-bay luminaire with visible roof mounting hardware.
            Box("LED highbay roof mounting crossbar",new Vector3(x,8.46f,z),
                new Vector3(1.05f,.08f,.10f),darkSteel);
            for(int side=-1;side<=1;side+=2)
            {
                Box("LED highbay suspension drop rod",new Vector3(x+side*.48f,8.32f,z),
                    new Vector3(.035f,.24f,.035f),steel);
                Box("LED highbay purlin clamp",new Vector3(x+side*.48f,8.49f,z),
                    new Vector3(.12f,.06f,.16f),darkSteel);
            }
            Box("LED industrial highbay housing",new Vector3(x,8.18f,z),
                new Vector3(1.5f,.12f,.65f),darkSteel);
            Box("LED highbay diffuser",new Vector3(x,8.112f,z),
                new Vector3(1.38f,.018f,.56f),white);
            var go=new GameObject("Industrial highbay point light");
            go.transform.SetParent(root,false);
            go.transform.localPosition=new Vector3(x,7.95f,z);
            var l=go.AddComponent<Light>(); l.type=LightType.Point; l.range=13; l.intensity=2.2f;
        }
        // Task lighting over both manual packing benches.
        foreach(float x in new float[]{4,10})
        {
            var go=new GameObject("Packing cell task light"); go.transform.SetParent(root,false); go.transform.localPosition=new Vector3(x,2.4f,1.4f);
            var l=go.AddComponent<Light>(); l.type=LightType.Spot; l.range=4; l.spotAngle=70; l.intensity=3;
        }
    }
    static void BuildProductionLineControls()
    {
        // Runtime commissioning controls are additive: they do not alter the
        // preliminary layout, guarding, conveyor geometry or XR rig.
        var controls = new GameObject("OCRA_PRODUCTION_LINE_CONTROLLER");
        controls.transform.SetParent(root, false);
        var controller = controls.AddComponent<OCRAProductionLineController>();
        controller.conveyorSpeed = .65f;
        controller.spawnInterval = 3.0f;
        controller.autoRunOnPlay = false; // operator explicitly starts the line
        controller.productCentreY = 1.02f;
        controller.startPoint = new Vector3(-12f, 1.02f, -2.5f);
        controller.xrayPoint = new Vector3(11f, 1.02f, 6.1f);
        // 120 mm-deep bin floor top is 0.14 m; a 350 mm carton rests at y=.315 m.
        controller.rejectPoint = new Vector3(15.35f, .315f, 7.55f);
        controller.acceptedPoint = new Vector3(19.0f, 1.02f, 6.1f);
        var workerRig=GameObject.Find("XR_ORIGIN_QUEST_FIRST_PERSON");
        var worker=workerRig!=null ? workerRig.GetComponent<OCRAFirstPersonWorkerController>() : null;
        if(worker!=null) worker.productionLine=controller;
    }

    static void BuildQuestStation()
    {
        // One HMD camera and two hand proxies; no spectator camera.
        var rig=new GameObject("XR_ORIGIN_QUEST_FIRST_PERSON"); rig.transform.SetParent(root,false); rig.transform.localPosition=new Vector3(4,0,-4);
        rig.tag = "Player";
        var playerCapsule = rig.AddComponent<CapsuleCollider>(); playerCapsule.isTrigger = true; playerCapsule.height = 1.7f; playerCapsule.radius = .22f;
        var playerBody = rig.AddComponent<Rigidbody>(); playerBody.isKinematic = true; playerBody.useGravity = false;
        var cam=new GameObject("Main Camera"); cam.tag="MainCamera"; cam.transform.SetParent(rig.transform,false); cam.transform.localPosition=new Vector3(0,1.65f,0);
        cam.AddComponent<Camera>(); cam.AddComponent<AudioListener>();
        var left=HandProxy("LEFT_HAND_TRACKED_PROXY",rig.transform);
        var right=HandProxy("RIGHT_HAND_TRACKED_PROXY",rig.transform);
        AddTrackedGloveVisual(left,true);
        AddTrackedGloveVisual(right,false);
        var tracking=rig.AddComponent<QuestTrackingRig>(); tracking.head=cam.transform; tracking.leftHand=left.transform; tracking.rightHand=right.transform;
        var task=new GameObject("OCRA_ACTION_RECORDER");
        task.transform.SetParent(root,false);
        var recorder=task.AddComponent<OCRAActionRecorder>();
        var cycleRecorder=task.AddComponent<OCRAWorkCycleRecorder>();
        recorder.leftHand=left.transform;
        recorder.rightHand=right.transform;
        recorder.head=cam.transform;

        // The desktop rehearsal controller is always present. It yields when Quest
        // XR is active, leaving the tracked HMD and controller hands in charge.
        var worker=rig.AddComponent<OCRAFirstPersonWorkerController>();
        worker.workerCamera=cam.GetComponent<Camera>();
        worker.leftTrackedHand=left.transform;
        worker.rightTrackedHand=right.transform;
        worker.actionRecorder=recorder;
        worker.workCycleRecorder=cycleRecorder;

        var gl=left.AddComponent<XRHandBoxGrab>();
        gl.handNode=UnityEngine.XR.XRNode.LeftHand;
        gl.handVisual=left.transform;
        gl.recorder=recorder;
        gl.workCycleRecorder=cycleRecorder;
        var gr=right.AddComponent<XRHandBoxGrab>();
        gr.handNode=UnityEngine.XR.XRNode.RightHand;
        gr.handVisual=right.transform;
        gr.recorder=recorder;
        gr.workCycleRecorder=cycleRecorder;
        var exposure = root.Find("OCRA_EXPOSURE_MONITOR").GetComponent<OCRAExposureMonitor>();
        exposure.headOrUpperTrunkProxy = cam.transform;
        exposure.leftHand = left.transform; exposure.rightHand = right.transform;
        exposure.actionRecorder = recorder;
    }
    static GameObject HandProxy(string name,Transform parent)
    {
        var h=GameObject.CreatePrimitive(PrimitiveType.Sphere);
        h.name=name;
        h.transform.SetParent(parent,false);
        h.transform.localScale=Vector3.one*.09f;
        h.GetComponent<Collider>().isTrigger=true;
        // The tracked sphere remains as a non-rendered interaction proxy.
        h.GetComponent<Renderer>().enabled=false;
        return h;
    }

    static void AddTrackedGloveVisual(GameObject hand,bool left)
    {
        Material glove=Mat("OCRA XR charcoal nitrile glove",new Color(.075f,.09f,.10f));
        Material cuff=Mat("OCRA XR navy workwear cuff",new Color(.06f,.10f,.15f));

        // Palm is positioned around the tracking origin; fingers extend along local +Z.
        CreateHandPart(hand.transform,"Glove palm",PrimitiveType.Sphere,
            new Vector3(0f,0f,.025f),new Vector3(.105f,.045f,.105f),Quaternion.identity,glove);
        CreateHandPart(hand.transform,"Wrist cuff",PrimitiveType.Cylinder,
            new Vector3(0f,0f,-.065f),new Vector3(.075f,.018f,.075f),
            Quaternion.Euler(90f,0f,0f),cuff);

        float[] spread={-.038f,-.013f,.013f,.038f};
        float[] lengths={.095f,.112f,.108f,.088f};
        Transform[] fingerJoints=new Transform[8];
        for(int i=0;i<4;i++)
        {
            float x=spread[i],len=lengths[i];
            fingerJoints[i*2]=CreateHandPart(hand.transform,"Glove finger "+i,PrimitiveType.Capsule,
                new Vector3(x,.002f,.105f+len*.25f),
                new Vector3(.020f,len*.72f,.020f),Quaternion.Euler(90f,0f,0f),glove);
            fingerJoints[i*2+1]=CreateHandPart(hand.transform,"Glove fingertip "+i,PrimitiveType.Sphere,
                new Vector3(x,.002f,.105f+len*.62f),
                new Vector3(.021f,.021f,.024f),Quaternion.identity,glove);
        }

        float thumbSide=left?-1f:1f;
        Transform[] thumbJoints=new Transform[2];
        thumbJoints[0]=CreateHandPart(hand.transform,"Glove thumb base",PrimitiveType.Capsule,
            new Vector3(thumbSide*.064f,-.002f,.045f),
            new Vector3(.026f,.075f,.026f),
            Quaternion.Euler(90f,0f,thumbSide*28f),glove);
        thumbJoints[1]=CreateHandPart(hand.transform,"Glove thumb tip",PrimitiveType.Sphere,
            new Vector3(thumbSide*.071f,-.002f,.085f),
            new Vector3(.027f,.027f,.030f),Quaternion.identity,glove);

        var handPose=hand.AddComponent<OCRAHandPose>();
        handPose.fingerJoints=fingerJoints;
        handPose.thumbJoints=thumbJoints;
    }

    static Transform CreateHandPart(Transform parent,string name,PrimitiveType type,
        Vector3 localPosition,Vector3 localScale,Quaternion localRotation,Material material)
    {
        GameObject part=GameObject.CreatePrimitive(type);
        part.name=name;
        part.transform.SetParent(parent,false);
        part.transform.localPosition=localPosition;
        part.transform.localScale=localScale;
        part.transform.localRotation=localRotation;
        Renderer renderer=part.GetComponent<Renderer>();
        if(renderer!=null) renderer.sharedMaterial=material;
        Collider collider=part.GetComponent<Collider>();
        if(collider!=null) Object.DestroyImmediate(collider);
        return part.transform;
    }
}
