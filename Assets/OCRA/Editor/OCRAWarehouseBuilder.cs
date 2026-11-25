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
        BuildOCRAWorkcell();
        BuildErgonomicAndSafetyInstrumentation();
        BuildSafetyAndSignage();
        BuildLighting();
        BuildQuestStation();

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
        // Process area floor zones
        Box("RECEIVING zone floor",new Vector3(-14,.012f,-8),new Vector3(12,.025f,10),floorBlue);
        Box("INSPECTION zone floor",new Vector3(-5,.014f,-7),new Vector3(6,.028f,8),new Material(white));
        Box("PICK AND FEED zone floor",new Vector3(-8,.013f,2),new Vector3(12,.026f,9),floorBlue);
        Box("PACKING zone floor",new Vector3(7,.015f,1),new Vector3(15,.03f,12),new Material(concrete));
        Box("FINISHED GOODS zone floor",new Vector3(15,.013f,-8),new Vector3(10,.026f,10),floorBlue);
        Label("RECEIVING / INBOUND",new Vector3(-14,.04f,-8),new Vector3(90,0,0),.28f,Color.white);
        Label("QUALITY INSPECTION",new Vector3(-5,.05f,-7),new Vector3(90,0,0),.22f,Color.black);
        Label("PICK / COMPONENT FEED",new Vector3(-8,.05f,2),new Vector3(90,0,0),.22f,Color.white);
        Label("MANUAL PACKING",new Vector3(7,.05f,1),new Vector3(90,0,0),.28f,Color.black);
        Label("FINISHED GOODS / OUTBOUND",new Vector3(15,.05f,-8),new Vector3(90,0,0),.20f,Color.white);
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
        Box("Industrial weighing scale",new Vector3(-5.45f,1.04f,-7),new Vector3(.72f,.10f,.65f),stainless);
        Box("Barcode scanner pedestal",new Vector3(-4.0f,1.35f,-7.35f),new Vector3(.12f,.65f,.12f),darkSteel);
        Box("Barcode scanner head",new Vector3(-4.0f,1.68f,-7.35f),new Vector3(.28f,.16f,.22f),red);
        Box("Reject tote",new Vector3(-5.9f,1.18f,-7.65f),new Vector3(.65f,.35f,.55f),red);
        Box("Inspection task light",new Vector3(-5,1.85f,-7),new Vector3(2.4f,.08f,.08f),white);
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
            // Belt top is y=.845 m. Tote bottom is aligned exactly to that surface.
            Box("WIP tote on feed conveyor",new Vector3(x,1.055f,3),new Vector3(.58f,.42f,.68f),plastic);
            Box("WIP tote contents",new Vector3(x,1.305f,3),new Vector3(.38f,.08f,.35f),carton);
        }
        // Packing equipment and two packing stations, sealer, label printer, scale.
        PackingStation("PACK_CELL_A",new Vector3(4.0f,0,1.0f));
        PackingStation("PACK_CELL_B",new Vector3(10.0f,0,1.0f));
        Box("Automatic carton taper / sealer",new Vector3(13.2f,1.15f,3),new Vector3(1.8f,1.2f,1.1f),blue);
        Box("Sealer infeed roller",new Vector3(12.0f,.78f,3),new Vector3(1.0f,.12f,1.1f),darkSteel);
        Box("Sealer outfeed roller",new Vector3(14.4f,.78f,3),new Vector3(1.0f,.12f,1.1f),darkSteel);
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
                ? new Vector3(0, .19f, side * (width * .53f))
                : new Vector3(side * (width * .53f), .19f, 0));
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

        // Welded support portal frames at 1.5 m pitch.
        int supports = Mathf.Max(2, Mathf.CeilToInt(length / 1.5f));
        for (int i = 0; i <= supports; i++)
        {
            float t = (float)i / supports;
            Vector3 p = start + delta * t;
            Box(name + " cross support", new Vector3(p.x, .39f, p.z),
                alongX ? new Vector3(.09f, .09f, width + .22f) : new Vector3(width + .22f, .09f, .09f), darkSteel);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 leg = p + (alongX ? new Vector3(0, 0, side * width * .43f)
                                          : new Vector3(side * width * .43f, 0, 0));
                Box(name + " adjustable support leg", new Vector3(leg.x, .20f, leg.z),
                    new Vector3(.075f, .40f, .075f), darkSteel);
                Box(name + " bolted foot plate", new Vector3(leg.x, .035f, leg.z),
                    new Vector3(.24f, .07f, .24f), steel);
            }
        }

        // End drums and guards close the belt ends instead of leaving an open-looking cut.
        foreach (int end in new int[] { 0, 1 })
        {
            Vector3 p = end == 0 ? start : start + delta;
            p.y = .70f;
            var drum = Cylinder(name + " end drum", p,
                new Vector3(.16f, width * .92f, .16f), darkSteel);
            drum.transform.localRotation = alongX ? Quaternion.Euler(90, 0, 0) : Quaternion.Euler(0, 0, 90);
            Box(name + " end safety cover", new Vector3(p.x, .82f, p.z),
                alongX ? new Vector3(.16f, .28f, width + .12f) : new Vector3(width + .12f, .28f, .16f), safetyYellow);
        }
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
        Box("Tape dispenser",new Vector3(.82f,1.18f,-.25f),new Vector3(.28f,.24f,.3f),red,cell);
        Box("Barcode terminal",new Vector3(-.82f,1.35f,-.3f),new Vector3(.30f,.42f,.12f),darkSteel,cell);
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
        float cw=sx/cols*.88f, cd=sz/rows*.88f, ch=h/2f;
        for(int y=0;y<2;y++) for(int r=0;r<rows;r++) for(int c=0;c<cols;c++)
            Box(name+" carton",new Vector3(p.x-sx*.42f+c*sx*.42f,.22f+ch*.5f+y*ch,p.z-sz*.34f+r*sz*.68f),new Vector3(cw,ch*.92f,cd),carton);
        // wrap-film corner strips
        for(int x=-1;x<=1;x+=2) for(int z=-1;z<=1;z+=2)
            Box(name+" stretch wrap corner",new Vector3(p.x+x*sx*.47f,.22f+h*.5f,p.z+z*sz*.47f),new Vector3(.025f,h,.025f),glass);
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
                Box("Rack mesh deck",new Vector3(x,y-.09f,origin.z),new Vector3(2.45f,.045f,1.0f),steel);
                Box("Rack stored carton",new Vector3(x,y+.42f,origin.z),new Vector3(1.0f,.72f,.78f),carton);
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
        Box("OCRA workcell observation boundary front", new Vector3(7, .045f, -2.35f), new Vector3(14.5f, .035f, .06f), safetyYellow);
        Box("OCRA workcell observation boundary rear", new Vector3(7, .045f, 4.55f), new Vector3(14.5f, .035f, .06f), safetyYellow);
        Box("OCRA workcell observation boundary left", new Vector3(-.25f, .045f, 1.1f), new Vector3(.06f, .035f, 6.9f), safetyYellow);
        Box("OCRA workcell observation boundary right", new Vector3(14.25f, .045f, 1.1f), new Vector3(.06f, .035f, 6.9f), safetyYellow);

        // Floor reference grid at 0.5 m spacing for camera/mocap calibration and reach analysis.
        for (int i = 0; i <= 12; i++)
        {
            float x = .5f + i * 1.0f;
            Box("OCRA floor calibration longitudinal", new Vector3(x, .035f, 1.1f),
                new Vector3(.012f, .012f, 5.8f), white);
        }
        for (int j = 0; j <= 6; j++)
        {
            float z = -1.8f + j * 1.0f;
            Box("OCRA floor calibration transverse", new Vector3(7f, .036f, z),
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
            Cylinder("OCRA neutral reach reference", new Vector3(x, .045f, -.25f),
                new Vector3(1.0f, .018f, 1.0f), green);
            Cylinder("OCRA extended reach reference", new Vector3(x, .048f, -.25f),
                new Vector3(1.65f, .018f, 1.65f), safetyYellow);
            Box("OCRA operator standing mat", new Vector3(x, .055f, -1.15f),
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
            Box("Conveyor pinch hazard yellow black floor marking", new Vector3(x, .075f, 2.45f),
                new Vector3(.9f, .035f, .22f), safetyYellow);
            Box("Conveyor pinch hazard black stripe", new Vector3(x, .098f, 2.45f),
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
        Box("Keep-clear floor boundary", new Vector3(7f, .07f, -2.15f), new Vector3(13f, .025f, .08f), red);
        Box("Keep-clear floor boundary", new Vector3(7f, .07f, 4.5f), new Vector3(13f, .025f, .08f), red);
        Box("Trip hazard floor marker", new Vector3(-5f, .065f, -4.0f), new Vector3(1.1f, .025f, .16f), safetyYellow);
        Box("Trip hazard floor marker", new Vector3(15.8f, .065f, -4.0f), new Vector3(1.1f, .025f, .16f), safetyYellow);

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
            Box("Walkway edge marking",new Vector3(x,.06f,-11.12f),new Vector3(1.1f,.025f,.07f),white);
            Box("Walkway edge marking",new Vector3(x,.06f,-12.88f),new Vector3(1.1f,.025f,.07f),white);
        }
        Label("PEDESTRIAN ONLY  /  KEEP CLEAR",new Vector3(0,.08f,-12),new Vector3(90,0,0),.18f,Color.white);
        // Marked pedestrian crossings across conveyor transfer route.
        for(int i=0;i<7;i++) Box("Zebra crossing stripe",new Vector3(-1.5f+i*.5f,.065f,-4.8f),new Vector3(.22f,.025f,1.4f),white);
        // Guarded conveyor pinch points with mesh infill, posts, kick plates.
        for(int x=-2;x<=12;x+=2)
        {
            Box("Machine guard post",new Vector3(x,1.05f,4.35f),new Vector3(.08f,2.1f,.08f),safetyYellow);
            Box("Machine guard top rail",new Vector3(x+1,2.0f,4.35f),new Vector3(2,.08f,.08f),safetyYellow);
            Box("Machine guard mid rail",new Vector3(x+1,1.0f,4.35f),new Vector3(2,.06f,.06f),safetyYellow);
            Box("Machine mesh panel",new Vector3(x+1,1.48f,4.35f),new Vector3(1.8f,.85f,.035f),glass);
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
        for(int i=0;i<18;i++) Box("Yellow hazard hatch",new Vector3(-1+i*.75f,.07f,5.15f),new Vector3(.28f,.025f,.08f),safetyYellow);
        Label("PPE REQUIRED",new Vector3(-18,3.4f,14.82f),new Vector3(0,180,0),.25f,Color.red);
        Label("MANUAL HANDLING CELL  /  5 kg TEST LOAD",new Vector3(7,3.4f,14.82f),new Vector3(0,180,0),.22f,Color.black);
        Label("NO VEHICLE ROUTE THROUGH OCRA CELL",new Vector3(17,3.4f,14.82f),new Vector3(0,180,0),.18f,Color.red);
        // Safety boundary around the manual OCRA cell, with gated access.
        for(int x=1;x<=13;x+=2)
        {
            Box("OCRA cell barrier post",new Vector3(x,.7f,-1.8f),new Vector3(.07f,1.4f,.07f),safetyYellow);
            if(x<12) Box("OCRA cell barrier rail",new Vector3(x+1,.9f,-1.8f),new Vector3(2,.06f,.06f),safetyYellow);
        }
        Box("OCRA cell access gate",new Vector3(0,.65f,-1.8f),new Vector3(.9f,1.3f,.06f),green);
        Label("CONTROLLED ACCESS",new Vector3(7,1.8f,-1.8f),new Vector3(0,0,0),.13f,Color.black);
        // Fire extinguishers and first-aid station.
        Box("Fire extinguisher cabinet",new Vector3(-19,1.0f,12.8f),new Vector3(.65f,1.4f,.3f),red);
        Label("FIRE",new Vector3(-19,1.85f,12.6f),new Vector3(0,0,0),.12f,Color.red);
        Box("First aid station",new Vector3(19,1.0f,12.8f),new Vector3(.75f,1.3f,.3f),green);
        Label("FIRST AID",new Vector3(19,1.8f,12.6f),new Vector3(0,0,0),.12f,Color.green);
    }
    static void BuildLighting()
    {
        for(int x=-15;x<=15;x+=6) for(int z=-9;z<=9;z+=9)
        {
            Box("LED industrial highbay housing",new Vector3(x,8.15f,z),new Vector3(1.5f,.12f,.65f),white);
            var go=new GameObject("Industrial highbay point light"); go.transform.SetParent(root,false); go.transform.localPosition=new Vector3(x,7.8f,z);
            var l=go.AddComponent<Light>(); l.type=LightType.Point; l.range=13; l.intensity=2.2f;
        }
        // Task lighting over both manual packing benches.
        foreach(float x in new float[]{4,10})
        {
            var go=new GameObject("Packing cell task light"); go.transform.SetParent(root,false); go.transform.localPosition=new Vector3(x,2.4f,1.4f);
            var l=go.AddComponent<Light>(); l.type=LightType.Spot; l.range=4; l.spotAngle=70; l.intensity=3;
        }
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
        var tracking=rig.AddComponent<QuestTrackingRig>(); tracking.head=cam.transform; tracking.leftHand=left.transform; tracking.rightHand=right.transform;
        var task=new GameObject("OCRA_ACTION_RECORDER"); task.transform.SetParent(root,false); var recorder=task.AddComponent<OCRAActionRecorder>();
        var gl=left.AddComponent<XRHandBoxGrab>(); gl.handNode=UnityEngine.XR.XRNode.LeftHand; gl.handVisual=left.transform; gl.recorder=recorder;
        var gr=right.AddComponent<XRHandBoxGrab>(); gr.handNode=UnityEngine.XR.XRNode.RightHand; gr.handVisual=right.transform; gr.recorder=recorder;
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
