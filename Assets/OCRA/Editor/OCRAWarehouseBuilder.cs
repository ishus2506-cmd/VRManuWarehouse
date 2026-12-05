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
        BuildReturnsInspectionCell();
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
    // Warehouse presentation is deliberately text-free. Communicate the process
    // through equipment layout, conveyor movement, physical controls and status lights.
    static void Label(string text, Vector3 p, Vector3 euler, float size, Color c)
    {
        GameObject label = new GameObject("SIGN_" + text.Replace(" ", "_"));
        label.transform.SetParent(root, false);
        label.transform.localPosition = p;
        label.transform.localRotation = Quaternion.Euler(euler);
        TextMesh mesh = label.AddComponent<TextMesh>();
        mesh.text = text;
        mesh.anchor = TextAnchor.MiddleCenter;
        mesh.alignment = TextAlignment.Center;
        mesh.fontSize = 64;
        mesh.characterSize = size;
        mesh.color = c;
        mesh.richText = false;
    }
    static void BuildArchitecture()
    {
        // 42 m x 30 m x 9 m factory shell. Design envelope only, not a surveyed existing facility.
        Box("Continuous sealed factory slab 42x30m",new Vector3(0,-.16f,0),new Vector3(42,.32f,30),concrete);
        Box("North insulated wall",new Vector3(0,4.5f,15),new Vector3(42,9,.25f),wall);
        Box("South insulated wall",new Vector3(0,4.5f,-15),new Vector3(42,9,.25f),wall);
        Box("West insulated wall",new Vector3(-21,4.5f,0),new Vector3(.25f,9,30),wall);
        Box("East insulated wall",new Vector3(21,4.5f,0),new Vector3(.25f,9,30),wall);
        // Portal frame columns and roof trusses at 6 m bays.
        for(int x=-18;x<=18;x+=6)
        {
            for(int z=-12;z<=12;z+=12) Box("Portal frame column",new Vector3(x,4.35f,z),new Vector3(.28f,8.7f,.28f),steel);
            Box("Roof truss longitudinal",new Vector3(x,8.75f,0),new Vector3(.22f,.28f,29.5f),steel);
        }
        for(int z=-12;z<=12;z+=6) Box("Roof purlin",new Vector3(0,8.55f,z),new Vector3(41.5f,.16f,.16f),steel);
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
        ZoneBoundary("FINISHED_GOODS", new Vector3(15, .026f, -8), 9.5f, 9.5f, safetyYellow);
        Label("RECEIVING / INBOUND",new Vector3(-14,.04f,-8),new Vector3(90,0,0),.28f,Color.white);
        Label("QUALITY INSPECTION",new Vector3(-5,.05f,-7),new Vector3(90,0,0),.22f,Color.black);
        Label("PICK / COMPONENT FEED",new Vector3(-8,.05f,2),new Vector3(90,0,0),.22f,Color.white);
        Label("MANUAL PACKING",new Vector3(7,.05f,1),new Vector3(90,0,0),.28f,Color.black);
        Label("FINISHED GOODS / OUTBOUND",new Vector3(15,.05f,-8),new Vector3(90,0,0),.20f,Color.white);
    }


    static void ZoneBoundary(string name, Vector3 center, float width, float depth, Material marking)
    {
        float y = .009f;
        Box(name + " floor boundary front", new Vector3(center.x, y, center.z - depth * .5f),
            new Vector3(width, .018f, .045f), marking);
        Box(name + " floor boundary rear", new Vector3(center.x, y, center.z + depth * .5f),
            new Vector3(width, .018f, .045f), marking);
        Box(name + " floor boundary left", new Vector3(center.x - width * .5f, y, center.z),
            new Vector3(.045f, .018f, depth), marking);
        Box(name + " floor boundary right", new Vector3(center.x + width * .5f, y, center.z),
            new Vector3(.045f, .018f, depth), marking);
    }

    static void BuildProcessFlow()
    {
        // Inbound pallet buffer with palletised cartons, stretch wrap and dock-side staging.
        for(int row=0;row<2;row++) for(int col=0;col<3;col++)
        {
            float x=-17+col*3.2f, z=-10+row*3.1f;
            PalletLoad("Inbound pallet load",new Vector3(x,.08f,z),1.2f,1.0f,1.35f,3,2);
            Box("Inbound pallet location border",new Vector3(x,.025f,z),new Vector3(1.45f,.03f,1.25f),safetyYellow);
        }
        // Inspection bench with scale, scan post, reject chute and quality status lights.
        Bench("Inspection bench",new Vector3(-5,.9f,-7),new Vector3(3.2f,.12f,1.25f));
        Box("Industrial weighing scale",new Vector3(-5.45f,1.01f,-7),new Vector3(.72f,.10f,.65f),stainless);
        Box("Barcode scanner pedestal",new Vector3(-4.0f,1.285f,-7.35f),new Vector3(.12f,.65f,.12f),darkSteel);
        Box("Barcode scanner head",new Vector3(-4.0f,1.68f,-7.35f),new Vector3(.28f,.16f,.22f),red);
        // Open-top reject tote rests directly on the inspection bench; its floor is
        // aligned with the bench top rather than being a solid floating red block.
        Box("Reject tote bottom",new Vector3(-5.9f,.995f,-7.65f),new Vector3(.65f,.07f,.55f),red);
        Box("Reject tote front wall",new Vector3(-5.9f,1.16f,-7.91f),new Vector3(.65f,.33f,.035f),red);
        Box("Reject tote rear wall",new Vector3(-5.9f,1.16f,-7.39f),new Vector3(.65f,.33f,.035f),red);
        Box("Reject tote left wall",new Vector3(-6.2075f,1.16f,-7.65f),new Vector3(.035f,.33f,.49f),red);
        Box("Reject tote right wall",new Vector3(-5.5925f,1.16f,-7.65f),new Vector3(.035f,.33f,.49f),red);

        // Task light is now a real bench-mounted fixture: two uprights bolted to
        // the rear edge of the bench carry the crossbar. No unsupported white rod.
        Box("Inspection task light left foot",new Vector3(-6.12f,.985f,-7.52f),new Vector3(.16f,.05f,.16f),darkSteel);
        Box("Inspection task light right foot",new Vector3(-3.88f,.985f,-7.52f),new Vector3(.16f,.05f,.16f),darkSteel);
        Box("Inspection task light left upright",new Vector3(-6.12f,1.375f,-7.52f),new Vector3(.055f,.78f,.055f),steel);
        Box("Inspection task light right upright",new Vector3(-3.88f,1.375f,-7.52f),new Vector3(.055f,.78f,.055f),steel);
        Box("Inspection task light crossbar",new Vector3(-5.0f,1.80f,-7.52f),new Vector3(2.32f,.07f,.10f),darkSteel);
        Box("Inspection task light diffuser",new Vector3(-5.0f,1.77f,-7.52f),new Vector3(2.12f,.035f,.075f),white);
        // Powered roller conveyor path: inbound transfer to feed buffer, then pack line.
        ConveyorRun("Inbound powered roller conveyor",new Vector3(-12,.78f,-2.5f),new Vector3(9,0,0),1.0f);
        ConveyorRun("Transfer conveyor",new Vector3(-3,.78f,-2.5f),new Vector3(0,0,5.5f),1.0f);
        ConveyorRun("Pack feed conveyor",new Vector3(-3,.78f,3),new Vector3(12,0,0),1.0f);
        ConveyorRun("Pack outfeed conveyor",new Vector3(9,.78f,3),new Vector3(0,0,-7),1.0f);
        // Reinforced square transfer decks bridge each 90-degree conveyor junction.
        Box("Inbound 90 degree transfer plate",new Vector3(-3,.83f,-2.5f),new Vector3(1.12f,.08f,1.12f),stainless);
        Box("Pack feed 90 degree transfer plate",new Vector3(9,.83f,3),new Vector3(1.12f,.08f,1.12f),stainless);
        // Work-in-process accumulation lane, side guides, roller details.
        for(int i=0;i<8;i++)
        {
            float x=-1.9f+i*.75f;
            WipTote("WIP_BUFFER_" + (i + 1).ToString("00"), x);
        }
        // Packing equipment and two packing stations, sealer, label printer, scale.
        PackingStation("PACK_CELL_A",new Vector3(4.0f,0,1.0f));
        PackingStation("PACK_CELL_B",new Vector3(10.0f,0,1.0f));
        Box("Automatic carton taper / sealer",new Vector3(13.2f,1.15f,3),new Vector3(1.8f,1.2f,1.1f),blue);
        // Four floor-anchored machine legs meet the casing underside (y=.55 m).
        for(int sx=-1;sx<=1;sx+=2) for(int sz=-1;sz<=1;sz+=2)
        {
            float lx=13.2f+sx*.72f, lz=3f+sz*.40f;
            Box("Carton sealer floor support leg",new Vector3(lx,.295f,lz),
                new Vector3(.10f,.51f,.10f),darkSteel);
            Box("Carton sealer anchor foot",new Vector3(lx,.045f,lz),
                new Vector3(.22f,.07f,.22f),steel);
        }
        Box("Sealer infeed roller",new Vector3(12.0f,.78f,3),new Vector3(1.0f,.12f,1.1f),darkSteel);
        Box("Sealer outfeed roller",new Vector3(14.4f,.78f,3),new Vector3(1.0f,.12f,1.1f),darkSteel);
        Box("Label print and apply support plinth",new Vector3(13.2f,1.7625f,2.4f),new Vector3(.62f,.025f,.52f),darkSteel);
        Box("Label print and apply",new Vector3(13.2f,2.0f,2.4f),new Vector3(.55f,.45f,.45f),stainless);
        // Finished pallet staging and outbound buffer.
        for(int i=0;i<4;i++)
        {
            float x=13+i*2.0f;
            PalletLoad("Finished goods pallet",new Vector3(x,.08f,-9),1.2f,1.0f,1.2f,3,2);
            Box("Finished pallet floor boundary",new Vector3(x,.025f,-9),new Vector3(1.45f,.03f,1.25f),safetyYellow);
        }
        // Selective pallet racking only in finished goods/overstock, not the whole scene.
        BuildRackRow(new Vector3(16,0,6),4,3);
        BuildRackRow(new Vector3(-15,0,6),3,2);
    }



    // Dedicated returns-inspection workcell required by OCRAFirstPersonWorkerController.
    // The operator starts directly in front of this cell; all task objects are physical scene objects.
    static void BuildReturnsInspectionCell()
    {
        // Incoming returned unit, on a low source platform beside the inspection bench.
        Box("RETURNS_INCOMING_SOURCE_PLATFORM", new Vector3(-6.55f,.78f,-7.0f), new Vector3(.82f,.12f,.82f), stainless);
        var parcel = Box("RETURNS_INCOMING_PARCEL", new Vector3(-6.55f,1.00f,-7.0f),
            new Vector3(.34f,.30f,.30f), carton);
        Rigidbody parcelBody = parcel.AddComponent<Rigidbody>();
        parcelBody.mass = 5f;
        parcelBody.interpolation = RigidbodyInterpolation.Interpolate;
        OCRABox trackedParcel = parcel.AddComponent<OCRABox>();
        trackedParcel.massKg = 5f;
        trackedParcel.returnId = "RET-2026-001";
        trackedParcel.functionalTestPass = true;
        trackedParcel.severeDamage = false;
        trackedParcel.availableForPicking = true;

        // High-contrast incoming barcode fixed to the front face.
        GameObject barcode = GameObject.CreatePrimitive(PrimitiveType.Cube);
        barcode.name = "RETURN_BARCODE_LABEL";
        barcode.transform.SetParent(parcel.transform, false);
        barcode.transform.localPosition = new Vector3(0f,0f,-.152f);
        barcode.transform.localScale = new Vector3(.18f,.12f,.004f);
        barcode.GetComponent<Renderer>().sharedMaterial = white;
        Collider barcodeCollider = barcode.GetComponent<Collider>();
        if (barcodeCollider != null) barcodeCollider.enabled = false;
        for (int i=0;i<13;i++)
        {
            GameObject stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stripe.name = "RETURN_BARCODE_STRIPE";
            stripe.transform.SetParent(barcode.transform,false);
            stripe.transform.localPosition = new Vector3(-.43f+i*.071f,0f,-.55f);
            stripe.transform.localScale = new Vector3(i%3==0?.045f:.022f,.72f,.08f);
            stripe.GetComponent<Renderer>().sharedMaterial = darkSteel;
            Collider stripeCollider = stripe.GetComponent<Collider>();
            if (stripeCollider != null) stripeCollider.enabled = false;
        }

        // Scanner window is aligned to the scanner head already built at x=-4,z=-7.35.
        Box("RETURNS_BARCODE_SCAN_WINDOW", new Vector3(-4.0f,1.02f,-7.35f),
            new Vector3(.34f,.025f,.30f), blue);
        Label("SCAN BARCODE  [B]", new Vector3(-4.0f,1.28f,-7.35f),
            new Vector3(0,0,0), .075f, Color.black);

        // Functional test connector and status indicators, all within one step of the scale.
        Box("RETURNS_FUNCTION_TEST_CONNECTOR", new Vector3(-4.35f,1.10f,-6.75f),
            new Vector3(.18f,.12f,.18f), safetyOrange);
        Box("RETURNS_TEST_STATUS_INDICATOR", new Vector3(-4.35f,1.42f,-6.75f),
            new Vector3(.12f,.12f,.12f), safetyYellow);
        Box("RETURNS_TEST_PASS_INDICATOR", new Vector3(-4.65f,1.42f,-6.75f),
            new Vector3(.10f,.10f,.10f), green);
        GameObject fail = Box("RETURNS_TEST_FAIL_INDICATOR", new Vector3(-4.05f,1.42f,-6.75f),
            new Vector3(.10f,.10f,.10f), red);
        fail.SetActive(false);

        // Reconditioning tools are mounted at the front edge of the bench.
        Box("RETURNS_CLEANING_CLOTH_PAD", new Vector3(-5.0f,1.02f,-6.48f),
            new Vector3(.28f,.035f,.22f), blue);
        Box("RETURNS_FRESH_LABEL_DISPENSER", new Vector3(-4.55f,1.12f,-6.48f),
            new Vector3(.16f,.22f,.16f), stainless);
        Box("RETURNS_FRESH_LABEL_OUTPUT", new Vector3(-4.55f,1.25f,-6.36f),
            new Vector3(.12f,.015f,.08f), white);

        // Three separated, open-top destination totes. Their named floors are the
        // exact supports used by the placement validation code.
        BuildReturnsTote("RETURNS_RESTOCK_TOTE", new Vector3(-7.2f,0f,-4.8f), green);
        BuildReturnsTote("RETURNS_REWORK_TOTE", new Vector3(-5.0f,0f,-4.8f), safetyOrange);
        BuildReturnsTote("RETURNS_RECYCLE_TOTE", new Vector3(-2.8f,0f,-4.8f), red);

        Label("RETURNS INSPECTION  |  5 kg STUDY UNIT", new Vector3(-5.0f,2.25f,-6.25f),
            new Vector3(0,0,0), .13f, Color.black);
        Label("1 SCAN  B     2 PLACE ON SCALE  E", new Vector3(-5.0f,2.05f,-6.25f),
            new Vector3(0,0,0), .085f, Color.black);
        Label("3 TURN  R / CONFIRM  I     4 TEST  T", new Vector3(-5.0f,1.88f,-6.25f),
            new Vector3(0,0,0), .078f, Color.black);
        Label("5 CLEAN  H / RELABEL  J", new Vector3(-5.0f,1.72f,-6.25f),
            new Vector3(0,0,0), .078f, Color.black);
        Label("6 OUTPUT: RESTOCK / REWORK / RECYCLE  [1/2/3]", new Vector3(-5.0f,1.56f,-6.25f),
            new Vector3(0,0,0), .065f, Color.black);
        Label("RESTOCK", new Vector3(-7.2f,.55f,-4.8f), new Vector3(0,0,0), .10f, Color.black);
        Label("REWORK", new Vector3(-5.0f,.55f,-4.8f), new Vector3(0,0,0), .10f, Color.black);
        Label("RECYCLE", new Vector3(-2.8f,.55f,-4.8f), new Vector3(0,0,0), .10f, Color.black);
    }

    static void BuildReturnsTote(string name, Vector3 origin, Material toteMaterial)
    {
        // Floor top is 0.12 m; tote walls leave a clear 0.70 x 0.70 m opening.
        Box(name + "_FLOOR", new Vector3(origin.x,.08f,origin.z),
            new Vector3(.82f,.16f,.82f), toteMaterial);
        Box(name + " FRONT WALL", new Vector3(origin.x,.27f,origin.z-.39f),
            new Vector3(.82f,.30f,.04f), toteMaterial);
        Box(name + " REAR WALL", new Vector3(origin.x,.27f,origin.z+.39f),
            new Vector3(.82f,.30f,.04f), toteMaterial);
        Box(name + " LEFT WALL", new Vector3(origin.x-.39f,.27f,origin.z),
            new Vector3(.04f,.30f,.74f), toteMaterial);
        Box(name + " RIGHT WALL", new Vector3(origin.x+.39f,.27f,origin.z),
            new Vector3(.04f,.30f,.74f), toteMaterial);
    }

    static void BuildReferencePackagingLine()
    {
        // Reference: AppliedMfg / Wolverine food packaging conveyance and robotic palletizing.
        // The video shows operator packing tables feeding a common conveyor, inspection,
        // barcode sortation, robotic palletizing, stretch wrapping and automatic pallet feed.
        // This is a spatial reconstruction of the visible process sequence, not a surveyed plant.

        // A continuous powered roller trunk takes packed cartons from the manual cells
        // to inspection and barcode sortation before the guarded palletizer.
        ConveyorRun("Packing merge conveyor", new Vector3(9.0f, .78f, 3.0f),
            new Vector3(0, 0, 3.1f), 1.0f);
        ConveyorRun("Inspection and sortation mainline", new Vector3(9.0f, .78f, 6.1f),
            new Vector3(7.0f, 0, 0), 1.0f);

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
        Box("Barcode reader arch left", new Vector3(13.1f, 1.75f, 6.1f),
            new Vector3(.07f, 1.2f, .07f), darkSteel);
        Box("Barcode reader arch right", new Vector3(14.1f, 1.75f, 6.1f),
            new Vector3(.07f, 1.2f, .07f), darkSteel);
        Box("Barcode reader crossbar", new Vector3(13.6f, 2.34f, 6.1f),
            new Vector3(1.05f, .07f, .07f), darkSteel);
        Box("Barcode scan head", new Vector3(13.6f, 2.22f, 6.1f),
            new Vector3(.22f, .14f, .18f), red);
        Box("Photoeye sensor left", new Vector3(13.0f, .98f, 5.55f),
            new Vector3(.08f, .12f, .08f), safetyYellow);
        Box("Photoeye sensor right", new Vector3(14.2f, .98f, 5.55f),
            new Vector3(.08f, .12f, .08f), safetyYellow);
        Box("Xray infeed pinch guard", new Vector3(10.0f, .90f, 5.56f),
            new Vector3(.55f, .16f, .08f), safetyYellow);
        Box("Xray outfeed pinch guard", new Vector3(12.0f, .90f, 5.56f),
            new Vector3(.55f, .16f, .08f), safetyYellow);
        Box("Xray emergency stop pedestal", new Vector3(10.0f, .55f, 7.35f),
            new Vector3(.16f, 1.1f, .16f), safetyYellow);
        Cylinder("Xray emergency stop mushroom", new Vector3(10.0f, 1.15f, 7.35f),
            new Vector3(.16f, .12f, .16f), red);

        // Reject spur and reject bin: non-conforming packages do not continue to palletizing.
        ConveyorRun("Reject spur conveyor", new Vector3(14.5f, .78f, 6.1f),
            new Vector3(1.0f, 0, 1.4f), .72f);
        // Open reject tote at the spur discharge; the carton can drop into the bin.
        Box("Reject collection bin floor", new Vector3(15.7f, .08f, 7.55f),
            new Vector3(.9f, .12f, .9f), darkSteel);
        Box("Reject collection bin front wall", new Vector3(15.7f, .53f, 7.10f),
            new Vector3(.9f, .9f, .06f), red);
        Box("Reject collection bin rear wall", new Vector3(15.7f, .53f, 8.00f),
            new Vector3(.9f, .9f, .06f), red);
        Box("Reject collection bin left wall", new Vector3(15.25f, .53f, 7.55f),
            new Vector3(.06f, .9f, .9f), red);
        Box("Reject collection bin right wall", new Vector3(16.15f, .53f, 7.55f),
            new Vector3(.06f, .9f, .9f), red);
        Box("Reject bin label plate", new Vector3(15.7f, 1.02f, 7.08f),
            new Vector3(.55f, .12f, .025f), white);

        // Guarded robotic palletizer cell with mesh-like repeated uprights and rails.
        float gx0 = 16.0f, gx1 = 24.0f, gz0 = 4.0f, gz1 = 11.0f, fenceH = 2.2f;
        foreach (float x in new float[] { gx0, gx1 })
        for (float z = gz0; z <= gz1; z += 1.0f)
        {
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
            Box("Palletizer left side horizontal mesh", new Vector3(gx0, y, 7.5f),
                new Vector3(.012f, .012f, 6.9f), darkSteel);
            Box("Palletizer right side horizontal mesh", new Vector3(gx1, y, 7.5f),
                new Vector3(.012f, .012f, 6.9f), darkSteel);
            Box("Palletizer rear horizontal mesh", new Vector3(20, y, gz1),
                new Vector3(7.9f, .012f, .012f), darkSteel);
        }

        // Guarded conveyor transfer tunnel through the front fence.
        // Belt is 1.35 m wide; the mesh tunnel provides 1.65 m clear internal width.
        // Its 1.55 m clear height allows pallet loads to pass while preventing hand access.
        float transferX = 20.0f;
        float tunnelZCenter = 4.0f;
        float tunnelZLength = 2.2f;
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
            for (float z = tunnelZCenter - .98f; z <= tunnelZCenter + .98f; z += .14f)
                Box("Outfeed tunnel side mesh vertical",
                    new Vector3(sx, 1.18f, z), new Vector3(.012f, 1.65f, .012f), darkSteel);
            for (float y = .42f; y <= 1.95f; y += .16f)
                Box("Outfeed tunnel side mesh horizontal",
                    new Vector3(sx, y, tunnelZCenter), new Vector3(.012f, .012f, 2.05f), darkSteel);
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
        ConveyorRun("Empty pallet magazine roller conveyor", new Vector3(16.2f, .78f, 10.0f),
            new Vector3(5.0f, 0, 0), 1.35f);
        for (int n = 0; n < 4; n++)
        {
            float px = 17.0f + n * .75f;
            Box("Empty pallet magazine deck", new Vector3(px, .17f, 10.0f),
                new Vector3(1.2f, .12f, 1.0f), carton);
            for (int k = -1; k <= 1; k++)
                Box("Empty pallet magazine stringer", new Vector3(px, .09f, 10.0f + k * .34f),
                    new Vector3(1.0f, .08f, .12f), darkSteel);
        }
        Cylinder("Palletizer turntable", new Vector3(20, .20f, 5.1f),
            new Vector3(2.0f, .30f, 2.0f), darkSteel);
        // Pallet outfeed now crosses the fence at 90 degrees through the guarded tunnel.
        ConveyorRun("Finished pallet outfeed rollers", new Vector3(20, .78f, 5.1f),
            new Vector3(0, 0, -4.5f), 1.35f);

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
        ZoneBoundary("ROBOT CELL EXCLUSION", new Vector3(20, .025f, 7.5f), 8.5f, 7.5f, safetyYellow);
    }

    static void ConveyorRun(string name, Vector3 start, Vector3 delta, float width)
    {
        // Common datum: conveyor top = 0.845 m, support frame bottom = floor.
        bool alongX = Mathf.Abs(delta.x) > Mathf.Abs(delta.z);
        float length = delta.magnitude;
        Vector3 center = start + delta * .5f;
        center.y = .78f;

        // Continuous belt and structural side channels.
        Box(name + " continuous belt", center,
            new Vector3(alongX ? length + .08f : width, .13f, alongX ? width : length + .08f), belt);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 railPos = center + (alongX
                ? new Vector3(0, 0f, side * (width * .53f))
                : new Vector3(side * (width * .53f), 0f, 0));
            Box(name + " steel side channel", railPos,
                new Vector3(alongX ? length + .08f : .08f, .20f, alongX ? .08f : length + .08f), steel);
        }

        // Closely spaced steel rollers under the belt; their axes run across the belt width.
        int rollerCount = Mathf.Max(3, Mathf.CeilToInt(length / .22f));
        for (int i = 0; i <= rollerCount; i++)
        {
            float t = (float)i / rollerCount;
            Vector3 p = start + delta * t;
            p.y = .69f;
            var roller = Cylinder(name + " steel roller", p,
                new Vector3(.075f, width * .94f, .075f), stainless);
            roller.transform.localRotation = alongX ? Quaternion.Euler(90, 0, 0) : Quaternion.Euler(0, 0, 90);
            // Bearing blocks at both ends of every roller.
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 bearingOffset = alongX ? new Vector3(0, 0, side * width * .48f)
                                               : new Vector3(side * width * .48f, 0, 0);
                Box(name + " roller bearing", p + bearingOffset,
                    new Vector3(.11f, .11f, .11f), darkSteel);
            }
        }

        // Floor-anchored structural trestles. The former 0.40 m legs stopped
        // halfway up the gap and made the entire conveyor visibly float.
        int supports = Mathf.Max(2, Mathf.CeilToInt(length / 1.25f));
        for (int i = 0; i <= supports; i++)
        {
            float t = (float)i / supports;
            Vector3 p = start + delta * t;
            // Full-width cross member directly under the conveyor side frame.
            Box(name + " structural cross member", new Vector3(p.x, .665f, p.z),
                alongX ? new Vector3(.10f, .10f, width + .24f) : new Vector3(width + .24f, .10f, .10f), darkSteel);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 leg = p + (alongX ? new Vector3(0, 0, side * width * .43f)
                                          : new Vector3(side * width * .43f, 0, 0));
                // 650 mm legs rise from the floor to the underside of the conveyor frame.
                Box(name + " full height floor anchored leg", new Vector3(leg.x, .355f, leg.z),
                    new Vector3(.09f, .65f, .09f), darkSteel);
                Box(name + " welded foot plate", new Vector3(leg.x, .035f, leg.z),
                    new Vector3(.24f, .07f, .24f), steel);
                Box(name + " anchor bolt", new Vector3(leg.x, .078f, leg.z),
                    new Vector3(.035f, .035f, .035f), stainless);
            }
            // Diagonal bracing prevents a spindly toy-like four-leg appearance.
            if (i % 2 == 0)
            {
                // Brace across the conveyor width, not along its travel direction.
                Vector3 braceA = alongX
                    ? new Vector3(p.x, .18f, p.z - width * .43f)
                    : new Vector3(p.x - width * .43f, .18f, p.z);
                Vector3 braceB = alongX
                    ? new Vector3(p.x, .61f, p.z + width * .43f)
                    : new Vector3(p.x + width * .43f, .61f, p.z);
                var brace = Box(name + " diagonal trestle brace", (braceA + braceB) * .5f,
                    new Vector3(.055f, Vector3.Distance(braceA, braceB), .055f), steel);
                brace.transform.rotation = Quaternion.FromToRotation(Vector3.up, braceB - braceA);
            }
        }

        // Emergency-stop pull-cord support posts and cable along the operator-facing edge.
        int cordPosts = Mathf.Max(2, Mathf.CeilToInt(length / 2.0f));
        for (int i = 0; i <= cordPosts; i++)
        {
            float t = (float)i / cordPosts;
            Vector3 p = start + delta * t;
            Vector3 edge = p + (alongX ? new Vector3(0, 0, -width * .68f)
                                       : new Vector3(-width * .68f, 0, 0));
            Box(name + " pull cord stanchion", new Vector3(edge.x, .52f, edge.z),
                new Vector3(.035f, 1.0f, .035f), red);
            Cylinder(name + " pull cord guide", new Vector3(edge.x, 1.02f, edge.z),
                new Vector3(.045f, .045f, .045f), safetyYellow);
        }

        // Drive package: motor, reduction gearbox, coupling and guarded chain drive.
        Vector3 drive = center + (alongX ? new Vector3(-length * .28f, -.30f, width * .72f)
                                         : new Vector3(width * .72f, -.30f, -length * .28f));
        Box(name + " electric motor body", drive, new Vector3(.34f, .28f, .28f), blue);
        Cylinder(name + " motor fan cover", drive + new Vector3(0, 0, .17f),
            new Vector3(.18f, .08f, .18f), darkSteel);
        Box(name + " reduction gearbox", drive + new Vector3(.28f, .02f, 0),
            new Vector3(.22f, .24f, .22f), steel);
        Box(name + " drive chain guard", drive + new Vector3(.14f, .08f, -.17f),
            new Vector3(.42f, .30f, .055f), safetyYellow);
        Box(name + " motor junction box", drive + new Vector3(-.20f, .10f, 0),
            new Vector3(.12f, .16f, .12f), darkSteel);

        // End drums and guards close the belt ends instead of leaving an open-looking cut.
        foreach (int end in new int[] { 0, 1 })
        {
            Vector3 p = end == 0 ? start : start + delta;
            p.y = .70f;
            var drum = Cylinder(name + " end drum", p,
                new Vector3(.16f, width * .92f, .16f), darkSteel);
            drum.transform.localRotation = alongX ? Quaternion.Euler(90, 0, 0) : Quaternion.Euler(0, 0, 90);
            // Compact end nip guard mounted at the conveyor sides; keep the transfer deck clear.
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 guardPos = alongX ? new Vector3(p.x, .82f, p.z + side * (width * .52f))
                                          : new Vector3(p.x + side * (width * .52f), .82f, p.z);
                Box(name + " end nip guard", guardPos,
                    alongX ? new Vector3(.16f, .20f, .10f) : new Vector3(.10f, .20f, .16f), safetyYellow);
            }
        }
    }

    static void WipTote(string prefix, float x)
    {
        // Open tote rides on the 0.845 m conveyor top. All contents sit inside
        // the tote walls; no solid cube or loose plate floats above the belt.
        Box(prefix + " base", new Vector3(x, .87f, 3f), new Vector3(.58f, .05f, .68f), plastic);
        foreach (int side in new int[] { -1, 1 })
        {
            Box(prefix + " side wall X " + side,
                new Vector3(x + side * .265f, 1.05f, 3f), new Vector3(.05f, .32f, .68f), plastic);
            Box(prefix + " side wall Z " + side,
                new Vector3(x, 1.05f, 3f + side * .315f), new Vector3(.58f, .32f, .05f), plastic);
        }
        Box(prefix + " SKU A carton", new Vector3(x - .13f, .965f, 3f),
            new Vector3(.20f, .14f, .22f), carton);
        Box(prefix + " SKU B carton", new Vector3(x + .13f, .965f, 3f),
            new Vector3(.20f, .14f, .22f), blue);
    }

    static void PackingStation(string name, Vector3 origin)
    {
        Transform cell=new GameObject(name).transform; cell.SetParent(root,false); cell.localPosition=origin;
        Box("Height-adjustable packing bench top",new Vector3(0,.92f,0),new Vector3(2.2f,.12f,1.1f),stainless,cell);
        for(int x=-1;x<=1;x+=2) for(int z=-1;z<=1;z+=2)
            Box("Bench leg",new Vector3(x*.92f,.45f,z*.42f),new Vector3(.08f,.9f,.08f),darkSteel,cell);
        Box("Anti-fatigue mat",new Vector3(0,.025f,-1.05f),new Vector3(2.4f,.04f,1.0f),darkSteel,cell);
        Box("Packing parts tray left",new Vector3(-.72f,1.12f,.05f),new Vector3(.42f,.25f,.45f),plastic,cell);
        Box("Packing dunnage tray right",new Vector3(.72f,1.12f,.05f),new Vector3(.42f,.25f,.45f),plastic,cell);
        Box("Tape dispenser",new Vector3(.82f,1.10f,-.25f),new Vector3(.28f,.24f,.3f),red,cell);
        Box("Barcode terminal pedestal",new Vector3(-.82f,1.06f,-.3f),new Vector3(.20f,.16f,.20f),darkSteel,cell);
        Box("Barcode terminal",new Vector3(-.82f,1.35f,-.3f),new Vector3(.30f,.42f,.12f),darkSteel,cell);
        Box("Runtime task light upright left",new Vector3(-.80f,1.38f,.48f),new Vector3(.055f,.80f,.055f),steel,cell);
        Box("Runtime task light upright right",new Vector3(.80f,1.38f,.48f),new Vector3(.055f,.80f,.055f),steel,cell);
        Box("Task light arm",new Vector3(0,1.8f,.48f),new Vector3(1.7f,.06f,.06f),steel,cell);
        Box("LED task luminaire",new Vector3(0,1.75f,.48f),new Vector3(.65f,.06f,.28f),white,cell);
        // Infeed tote at waist-level reach distance; dedicated repeatable 5 kg study carton.
        Box("Infeed tote",new Vector3(-1.35f,.78f,0),new Vector3(.78f,.5f,.78f),plastic,cell);
        Box("Outfeed tote",new Vector3(1.35f,.78f,0),new Vector3(.78f,.5f,.78f),plastic,cell);
        var test=Box("5KG_OCRA_TEST_CARTON",new Vector3(-1.35f,1.12f,0),new Vector3(.36f,.28f,.30f),carton,cell);
        var rb=test.AddComponent<Rigidbody>(); rb.mass=5f; rb.interpolation=RigidbodyInterpolation.Interpolate;
        test.AddComponent<OCRABox>();
        Box("Carton grip label left",new Vector3(-1.35f,1.12f,-.153f),new Vector3(.12f,.08f,.006f),white,cell);
        Box("Carton grip label right",new Vector3(-1.35f,1.12f,.153f),new Vector3(.12f,.08f,.006f),white,cell);
        Label(name+"  /  5 kg HANDLING STUDY",origin+new Vector3(0,2.35f,.65f),new Vector3(0,0,0),.15f,Color.black);
    }
    static void Bench(string name, Vector3 p, Vector3 size)
    {
        Box(name+" top",p,size,stainless);
        for(int x=-1;x<=1;x+=2) for(int z=-1;z<=1;z+=2)
            Box(name+" leg",new Vector3(p.x+x*(size.x*.42f),p.y-.45f,p.z+z*(size.z*.4f)),new Vector3(.08f,.9f,.08f),darkSteel);
    }
    static void PalletLoad(string name,Vector3 p,float sx,float sz,float h,int rows,int cols)
    {
        Box(name+" timber pallet deck",new Vector3(p.x,.09f,p.z),new Vector3(sx,.16f,sz),carton);
        for(int i=0;i<3;i++) Box(name+" pallet bearer",new Vector3(p.x-sx*.34f+i*sx*.34f,.035f,p.z),new Vector3(.12f,.07f,sz*.92f),darkSteel);
        float cw = sx / cols * .94f, cd = sz / rows * .94f, ch = h / 2f;
        float palletTop = .17f; // pallet deck top: centre .09 m + half thickness .08 m
        for (int layer = 0; layer < 2; layer++)
        for (int r = 0; r < rows; r++)
        for (int c = 0; c < cols; c++)
        {
            float px = p.x - sx * .5f + cw * .5f + c * (sx / cols);
            float pz = p.z - sz * .5f + cd * .5f + r * (sz / rows);
            float py = palletTop + ch * .5f + layer * ch;
            Box(name + " carton L" + layer + " R" + r + " C" + c,
                new Vector3(px, py, pz), new Vector3(cw, ch, cd), carton);
        }
        // Four thin transparent wrap faces run from pallet deck to top of load.
        for (int x = -1; x <= 1; x += 2)
        for (int z = -1; z <= 1; z += 2)
            Box(name + " stretch wrap corner",
                new Vector3(p.x + x * sx * .485f, palletTop + h * .5f, p.z + z * sz * .485f),
                new Vector3(.012f, h, .012f), glass);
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
        Box("OCRA workcell observation boundary front", new Vector3(7, .0175f, -2.35f), new Vector3(14.5f, .035f, .06f), safetyYellow);
        Box("OCRA workcell observation boundary rear", new Vector3(7, .0175f, 4.55f), new Vector3(14.5f, .035f, .06f), safetyYellow);
        Box("OCRA workcell observation boundary left", new Vector3(-.25f, .0175f, 1.1f), new Vector3(.06f, .035f, 6.9f), safetyYellow);
        Box("OCRA workcell observation boundary right", new Vector3(14.25f, .0175f, 1.1f), new Vector3(.06f, .035f, 6.9f), safetyYellow);

        // Floor reference grid at 0.5 m spacing for camera/mocap calibration and reach analysis.
        for (int i = 0; i <= 12; i++)
        {
            float x = .5f + i * 1.0f;
            Box("OCRA floor calibration longitudinal", new Vector3(x, .006f, 1.1f),
                new Vector3(.012f, .012f, 5.8f), white);
        }
        for (int j = 0; j <= 6; j++)
        {
            float z = -1.8f + j * 1.0f;
            Box("OCRA floor calibration transverse", new Vector3(7f, .006f, z),
                new Vector3(13.0f, .012f, .012f), white);
        }

        // Source, hand-transfer and destination markers at each packing cell.
        foreach (float x in new float[] { 4f, 10f })
        {
            Cylinder("OCRA SOURCE position marker", new Vector3(x - 1.35f, .07f, 1f),
                new Vector3(.22f, .04f, .22f), green);
            Cylinder("OCRA PLACE position marker", new Vector3(x + 1.35f, .07f, 1f),
                new Vector3(.22f, .04f, .22f), safetyOrange);
            Label("PICK", new Vector3(x - 1.35f, .10f, .72f), new Vector3(90, 0, 0), .10f, Color.white);
            Label("PLACE", new Vector3(x + 1.35f, .10f, .72f), new Vector3(90, 0, 0), .10f, Color.black);
        }

        // A calibration mast and reference spheres for external motion-capture alignment.
        Box("Mocap calibration mast", new Vector3(-.1f, 1.4f, 4.0f),
            new Vector3(.06f, 2.8f, .06f), darkSteel);
        Cylinder("Mocap calibration target upper", new Vector3(-.1f, 2.75f, 4.0f),
            new Vector3(.12f, .12f, .12f), red);
        Cylinder("Mocap calibration target lower", new Vector3(-.1f, .25f, 4.0f),
            new Vector3(.12f, .12f, .12f), green);
        Label("MOCAP ORIGIN / CALIBRATION", new Vector3(-.1f, 3.0f, 4.0f),
            new Vector3(0, 90, 0), .10f, Color.black);
    }


    static void BuildErgonomicAndSafetyInstrumentation()
    {
        // Clear, separated observation cell with visual reach bands rather than large floating text.
        foreach (float x in new float[] { 4f, 10f })
        {
            // Floor reach-distance bands around the operator's standing position.
            Cylinder("OCRA neutral reach reference", new Vector3(x, .018f, -.25f),
                new Vector3(1.0f, .018f, 1.0f), green);
            Cylinder("OCRA extended reach reference", new Vector3(x, .018f, -.25f),
                new Vector3(1.65f, .018f, 1.65f), safetyYellow);
            Box("OCRA operator standing mat", new Vector3(x, .0175f, -1.15f),
                new Vector3(.85f, .035f, .65f), darkSteel);
            // Adjustable lift table / source tote platform to reduce low-level pickup.
            Box("Height adjustable source lift platform", new Vector3(x - 1.35f, .56f, 0f),
                new Vector3(.88f, .10f, .88f), stainless);
            Box("Lift table scissor support", new Vector3(x - 1.35f, .30f, 0f),
                new Vector3(.55f, .42f, .08f), darkSteel);
            Box("Height adjustable destination stand", new Vector3(x + 1.35f, .56f, 0f),
                new Vector3(.88f, .10f, .88f), stainless);
            // Hand-level approach indicators, not simulated hand paths.
            Box("Hand approach marker left", new Vector3(x - .28f, 1.02f, -.55f),
                new Vector3(.06f, .06f, .06f), green);
            Box("Hand approach marker right", new Vector3(x + .28f, 1.02f, -.55f),
                new Vector3(.06f, .06f, .06f), green);
        }

        // Distinct visible pinch / crush hazard locations at conveyor transfers.
        foreach (float x in new float[] { -3f, 9f, 13.2f })
        {
            Box("Conveyor pinch hazard yellow black floor marking", new Vector3(x, .0175f, 2.45f),
                new Vector3(.9f, .035f, .22f), safetyYellow);
            Box("Conveyor pinch hazard black stripe", new Vector3(x, .045f, 2.45f),
                new Vector3(.12f, .02f, .24f), darkSteel);
            var hz = new GameObject("HAZARD_VOLUME_CONVEYOR_PINCH");
            hz.transform.SetParent(root, false);
            hz.transform.localPosition = new Vector3(x, 1.0f, 2.45f);
            var bc = hz.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.size = new Vector3(.9f, 1.8f, .8f);
            var monitor = hz.AddComponent<OCRAHazardVolume>();
            monitor.hazard = "Conveyor transfer nip / pinch point";
            monitor.eventCode = "CONVEYOR_PINCH_ZONE_ENTRY";
        }

        // Slip/trip and manual-handling boundary markers around the pack-cell approach.
        Box("Keep-clear floor boundary", new Vector3(7f, .0125f, -2.15f), new Vector3(13f, .025f, .08f), red);
        Box("Keep-clear floor boundary", new Vector3(7f, .0125f, 4.5f), new Vector3(13f, .025f, .08f), red);
        Box("Trip hazard floor marker", new Vector3(-5f, .0125f, -4.0f), new Vector3(1.1f, .025f, .16f), safetyYellow);
        Box("Trip hazard floor marker", new Vector3(15.8f, .0125f, -4.0f), new Vector3(1.1f, .025f, .16f), safetyYellow);

        // Runtime exposure monitor samples hand height and reach proxy; not a validated OCRA score.
        var monitorRoot = new GameObject("OCRA_EXPOSURE_MONITOR");
        monitorRoot.transform.SetParent(root, false);
        var exposure = monitorRoot.AddComponent<OCRAExposureMonitor>();
        exposure.headOrUpperTrunkProxy = null; // assigned to XR camera in BuildQuestStation
    }

    static void BuildSafetyAndSignage()
    {
        // Continuous green pedestrian spine, zebra crossings and protected pedestrian route.
        Box("MAIN_GREEN_PEDESTRIAN_SPINE",new Vector3(0,.025f,-12.0f),new Vector3(39,.05f,1.6f),green);
        for(int x=-19;x<=19;x+=2)
        {
            Box("Walkway edge marking",new Vector3(x,.0155f,-11.12f),new Vector3(1.1f,.025f,.07f),white);
            Box("Walkway edge marking",new Vector3(x,.0155f,-12.88f),new Vector3(1.1f,.025f,.07f),white);
        }
        Label("PEDESTRIAN ONLY  /  KEEP CLEAR",new Vector3(0,.08f,-12),new Vector3(90,0,0),.18f,Color.white);
        // Marked pedestrian crossings across conveyor transfer route.
        for(int i=0;i<7;i++) Box("Zebra crossing stripe",new Vector3(-1.5f+i*.5f,.0125f,-4.8f),new Vector3(.22f,.025f,1.4f),white);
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

        for (float x = guardStartX; x <= guardEndX + .001f; x += guardPanelPitch)
        {
            foreach (float z in new float[] { guardNearZ, guardFarZ })
            {
                Box("Pack conveyor guard upright",
                    new Vector3(x, guardHeight * .5f, z),
                    new Vector3(.07f, guardHeight, .07f), safetyYellow);
                Box("Pack conveyor guard foot plate",
                    new Vector3(x, .045f, z),
                    new Vector3(.20f, .07f, .20f), steel);
            }
        }

        // Parallel top and mid rails on both sides; no rail crosses the belt.
        foreach (float z in new float[] { guardNearZ, guardFarZ })
        {
            Box("Pack conveyor guard top rail",
                new Vector3((guardStartX + guardEndX) * .5f, 2.02f, z),
                new Vector3(guardEndX - guardStartX, .08f, .08f), safetyYellow);
            Box("Pack conveyor guard mid rail",
                new Vector3((guardStartX + guardEndX) * .5f, 1.02f, z),
                new Vector3(guardEndX - guardStartX, .06f, .06f), safetyYellow);

            // Mesh panels are parallel to product travel, not across it.
            for (float x = guardStartX + .12f; x < guardEndX; x += .12f)
                Box("Pack conveyor guard vertical mesh wire",
                    new Vector3(x, 1.48f, z),
                    new Vector3(.012f, .88f, .018f), darkSteel);
            for (float y = 1.12f; y <= 1.88f; y += .12f)
                Box("Pack conveyor guard horizontal mesh wire",
                    new Vector3((guardStartX + guardEndX) * .5f, y, z),
                    new Vector3(guardEndX - guardStartX - .08f, .012f, .018f), darkSteel);

            // Toe-kick remains outside the roller/belt footprint.
            Box("Pack conveyor guard toe kick",
                new Vector3((guardStartX + guardEndX) * .5f, .16f, z),
                new Vector3(guardEndX - guardStartX - .08f, .22f, .06f), steel);
        }

        // Clearly marked open infeed and outfeed portals: no mesh, posts or crossbar
        // across the belt at x=-2 or x=8.
        foreach (float xPortal in new float[] { guardStartX, guardEndX })
        {
            Box("Pack conveyor portal warning floor line",
                new Vector3(xPortal, .025f, 3.0f),
                new Vector3(.06f, .025f, 1.35f), safetyYellow);
        }

        // Emergency stop stations and visual warning stacks.
        foreach(float x in new float[]{2.5f,8.5f,13.0f})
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
        for(int i=0;i<18;i++) Box("Yellow hazard hatch",new Vector3(-1+i*.75f,.0125f,5.15f),new Vector3(.28f,.025f,.08f),safetyYellow);
        Label("PPE REQUIRED",new Vector3(-18,3.4f,14.82f),new Vector3(0,180,0),.25f,Color.red);
        Label("MANUAL HANDLING CELL  /  5 kg TEST LOAD",new Vector3(7,3.4f,14.82f),new Vector3(0,180,0),.22f,Color.black);
        Label("NO VEHICLE ROUTE THROUGH OCRA CELL",new Vector3(17,3.4f,14.82f),new Vector3(0,180,0),.18f,Color.red);
        // Safety boundary around the manual OCRA cell, with gated access.
        for(int x=1;x<=13;x+=2)
        {
            Box("OCRA cell barrier post",new Vector3(x,.7f,-1.8f),new Vector3(.07f,1.4f,.07f),safetyYellow);
            if(x<12) Box("OCRA cell barrier rail",new Vector3(x+1,.9f,-1.8f),new Vector3(2,.06f,.06f),safetyYellow);
        }
        // Keep a clear 1.1 m personnel opening. The previous solid green gate
        // blocked the only route into the manual workcell.
        Box("Runtime OCRA access gate left post",new Vector3(-.55f,.70f,-1.8f),new Vector3(.08f,1.4f,.08f),green);
        Box("Runtime OCRA access gate right post",new Vector3(.55f,.70f,-1.8f),new Vector3(.08f,1.4f,.08f),green);
        Label("CONTROLLED ACCESS",new Vector3(7,1.8f,-1.8f),new Vector3(0,0,0),.13f,Color.black);
        // Fire extinguishers and first-aid station.
        Box("Fire extinguisher cabinet",new Vector3(-19,1.0f,14.70f),new Vector3(.65f,1.4f,.3f),red);
        Label("FIRE",new Vector3(-19,1.85f,12.6f),new Vector3(0,0,0),.12f,Color.red);
        Box("First aid station",new Vector3(19,1.0f,14.70f),new Vector3(.75f,1.3f,.3f),green);
        Label("FIRST AID",new Vector3(19,1.8f,12.6f),new Vector3(0,0,0),.12f,Color.green);
    }
    static void BuildLighting()
    {
        for(int x=-15;x<=15;x+=6) for(int z=-9;z<=9;z+=9)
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
        // Runtime order-consolidation controls are additive: they do not alter
        // the warehouse structure, guarding, conveyor geometry or XR rig.
        var controls = new GameObject("OCRA_PRODUCTION_LINE_CONTROLLER");
        controls.transform.SetParent(root, false);
        var controller = controls.AddComponent<OCRAProductionLineController>();
        controller.conveyorSpeed = .65f;
        controller.spawnInterval = 3.0f;
        controller.itemsPerConsolidatedOrder = 4;
        // The runtime line starts stopped; the operator explicitly starts it
        // from the physical control station.
        controller.productCentreY = 1.02f;
        controller.xrayPoint = new Vector3(11f, 1.02f, 6.1f);
        controller.rejectPoint = new Vector3(15.7f, .255f, 7.55f);
        controller.acceptedPoint = new Vector3(15.55f, 1.02f, 6.1f);
    }

    static void BuildQuestStation()
    {
        // One HMD camera and two hand proxies; no spectator camera.
        var rig=new GameObject("XR_ORIGIN_QUEST_FIRST_PERSON"); rig.transform.SetParent(root,false); rig.transform.localPosition=new Vector3(-6.55f,0,-8.5f);
        rig.tag = "Player";
        var playerCapsule = rig.AddComponent<CapsuleCollider>(); playerCapsule.isTrigger = true; playerCapsule.height = 1.7f; playerCapsule.radius = .22f;
        var playerBody = rig.AddComponent<Rigidbody>(); playerBody.isKinematic = true; playerBody.useGravity = false;
        var cam=new GameObject("Main Camera"); cam.tag="MainCamera"; cam.transform.SetParent(rig.transform,false); cam.transform.localPosition=new Vector3(0,1.65f,0);
        cam.AddComponent<Camera>(); cam.AddComponent<AudioListener>();
        var left=HandProxy("LEFT_HAND_TRACKED_PROXY",rig.transform);
        var right=HandProxy("RIGHT_HAND_TRACKED_PROXY",rig.transform);
        var tracking=rig.AddComponent<QuestTrackingRig>(); tracking.head=cam.transform; tracking.leftHand=left.transform; tracking.rightHand=right.transform;
        var task=new GameObject("OCRA_ACTION_RECORDER"); task.transform.SetParent(root,false); var recorder=task.AddComponent<OCRAActionRecorder>();
        var gl=left.AddComponent<XRHandBoxGrab>(); gl.handNode=UnityEngine.XR.XRNode.LeftHand; gl.handVisual=left.transform; gl.recorder=recorder;
        var gr=right.AddComponent<XRHandBoxGrab>(); gr.handNode=UnityEngine.XR.XRNode.RightHand; gr.handVisual=right.transform; gr.recorder=recorder;

        // The desktop rehearsal rig must own the same camera, hands and action
        // recorder. Without this component the operator cannot perform the manual
        // order-consolidation step, so the production line's real-order queue stays empty.
        var desktopWorker = rig.AddComponent<OCRAFirstPersonWorkerController>();
        desktopWorker.workerCamera = cam.GetComponent<Camera>();
        desktopWorker.leftTrackedHand = left.transform;
        desktopWorker.rightTrackedHand = right.transform;
        desktopWorker.actionRecorder = recorder;

        var exposure = root.Find("OCRA_EXPOSURE_MONITOR").GetComponent<OCRAExposureMonitor>();
        exposure.headOrUpperTrunkProxy = cam.transform;
        exposure.leftHand = left.transform; exposure.rightHand = right.transform;
        exposure.actionRecorder = recorder;
    }
    static GameObject HandProxy(string name,Transform parent)
    {
        var h=GameObject.CreatePrimitive(PrimitiveType.Sphere); h.name=name; h.transform.SetParent(parent,false);
        h.transform.localScale=Vector3.one*.09f; h.GetComponent<Collider>().isTrigger=true;
        return h;
    }
}
