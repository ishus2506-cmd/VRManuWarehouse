#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Adds a physically arranged reverse-logistics returns workcell to the open
/// warehouse scene. It is additive and idempotent: running it again replaces
/// only the generated OCRA_REAL_RETURNS_WORKCELL root.
/// </summary>
public static class OCRARealReturnsWorkcellBuilder
{
    const string RootName = "OCRA_REAL_RETURNS_WORKCELL";

    [MenuItem("OCRA Lab/Build Real Returns Workcell (SAFE, additive)")]
    public static void Build()
    {
        GameObject factory = GameObject.Find("FACTORY_01_PRODUCTION_AND_PACKING");
        if (factory == null)
        {
            EditorUtility.DisplayDialog("Returns workcell",
                "Open the existing OCRA warehouse scene first. No scene was changed.", "OK");
            return;
        }

        GameObject previous = GameObject.Find(RootName);
        if (previous != null) Undo.DestroyObjectImmediate(previous);

        GameObject rootObject = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(rootObject, "Build real returns workcell");
        Transform root = rootObject.transform;
        root.SetParent(factory.transform, false);

        Material steel = Mat("Returns cell stainless", new Color(.52f, .57f, .60f), .72f);
        Material dark = Mat("Returns cell graphite", new Color(.10f, .13f, .15f), .25f);
        Material blue = Mat("Returns reusable blue tote", new Color(.035f, .22f, .39f));
        Material green = Mat("Returns resale green", new Color(.08f, .42f, .20f));
        Material amber = Mat("Returns rework amber", new Color(.92f, .48f, .035f));
        Material red = Mat("Returns reject red", new Color(.68f, .045f, .035f));
        Material kraft = Mat("Returns corrugated kraft", new Color(.57f, .37f, .20f));
        Material mat = Mat("Returns anti static mat", new Color(.045f, .12f, .13f));
        Material white = Mat("Returns label stock", new Color(.92f, .93f, .88f));
        Material screen = Mat("Returns HMI glass", new Color(.025f, .16f, .19f), .1f);

        // A short gravity-fed roller infeed meets the first bench at belt height.
        BuildRollerInfeed(root, steel, dark, kraft);

        // Four linked work positions form a visible left-to-right material route.
        BuildBench(root, "01 DECANT / VERIFY", new Vector3(-5.4f, 0f, -7.0f), steel, dark);
        BuildBench(root, "02 CONDITION INSPECTION", new Vector3(-1.7f, 0f, -7.0f), steel, dark);
        BuildBench(root, "03 FUNCTION TEST", new Vector3(2.0f, 0f, -7.0f), steel, dark);
        BuildBench(root, "04 CLEAN / RELABEL / REPACK", new Vector3(5.7f, 0f, -7.0f), steel, dark);

        // Decant: incoming parcel, scanner, open carton, reusable accessory tray.
        Box(root, "Incoming return parcel", new Vector3(-6.0f, 1.08f, -7.0f),
            new Vector3(.48f, .25f, .38f), kraft);
        Box(root, "Parcel shipping label", new Vector3(-6.0f, 1.212f, -6.805f),
            new Vector3(.18f, .085f, .008f), white);
        Box(root, "Decant reusable accessory tote floor", new Vector3(-4.75f, 1.00f, -7.0f),
            new Vector3(.52f, .06f, .40f), blue);
        ToteWalls(root, new Vector3(-4.75f, 1.0f, -7.0f), .52f, .40f, .22f, blue);
        Box(root, "Decant scanner pedestal", new Vector3(-5.25f, 1.20f, -7.45f),
            new Vector3(.10f, .38f, .10f), dark);
        Box(root, "Decant handheld barcode scanner", new Vector3(-5.25f, 1.42f, -7.45f),
            new Vector3(.18f, .11f, .22f), red);
        Box(root, "Decant parcel opening mat", new Vector3(-5.95f, 1.005f, -7.0f),
            new Vector3(.90f, .018f, .72f), mat);

        // Inspection: anti-static mat, directional task light, magnifier and grading card.
        Box(root, "Condition inspection mat", new Vector3(-1.7f, 1.005f, -7.0f),
            new Vector3(1.25f, .018f, .78f), mat);
        Box(root, "Inspection lamp upright", new Vector3(-2.35f, 1.52f, -7.48f),
            new Vector3(.045f, 1.0f, .045f), dark);
        Box(root, "Inspection lamp arm", new Vector3(-1.92f, 2.0f, -7.48f),
            new Vector3(.82f, .045f, .045f), dark);
        Cylinder(root, "Inspection magnifier lens", new Vector3(-1.55f, 1.96f, -7.48f),
            new Vector3(.22f, .035f, .22f), steel);
        Box(root, "Condition grading reference card", new Vector3(-1.1f, 1.02f, -7.45f),
            new Vector3(.38f, .025f, .26f), white);

        // Electronics test: ESD mat, supported test dock, cable and monitor.
        Box(root, "Electronics ESD test mat", new Vector3(2.0f, 1.005f, -7.0f),
            new Vector3(1.30f, .018f, .80f), mat);
        Box(root, "Device test dock base", new Vector3(1.85f, 1.08f, -7.0f),
            new Vector3(.55f, .12f, .34f), dark);
        Box(root, "Device test cradle", new Vector3(1.85f, 1.17f, -7.0f),
            new Vector3(.48f, .045f, .30f), steel);
        Box(root, "Device test monitor stand", new Vector3(2.55f, 1.42f, -7.42f),
            new Vector3(.08f, .68f, .08f), dark);
        Box(root, "Device test monitor", new Vector3(2.55f, 1.82f, -7.42f),
            new Vector3(.62f, .38f, .07f), dark);
        Box(root, "Device test monitor screen", new Vector3(2.55f, 1.82f, -7.377f),
            new Vector3(.55f, .30f, .012f), screen);
        Cylinder(root, "Test lead cable coil", new Vector3(1.30f, 1.07f, -7.42f),
            new Vector3(.20f, .035f, .20f), dark);

        // Preparation: cleaning bottle, cloth pad, label printer, fresh label roll and sealer.
        Box(root, "Cleaning cloth pad", new Vector3(5.20f, 1.005f, -7.0f),
            new Vector3(.55f, .018f, .48f), blue);
        Cylinder(root, "Cleaning solution bottle", new Vector3(5.0f, 1.18f, -7.42f),
            new Vector3(.11f, .32f, .11f), green);
        Box(root, "Label printer base", new Vector3(6.10f, 1.14f, -7.42f),
            new Vector3(.48f, .22f, .38f), dark);
        Box(root, "Label printer output slot", new Vector3(6.10f, 1.25f, -7.22f),
            new Vector3(.32f, .025f, .02f), white);
        Cylinder(root, "Fresh label roll", new Vector3(6.52f, 1.08f, -7.43f),
            new Vector3(.13f, .08f, .13f), white);
        Box(root, "Reseal tape dispenser base", new Vector3(5.25f, 1.09f, -6.65f),
            new Vector3(.30f, .12f, .22f), red);
        Cylinder(root, "Reseal tape roll", new Vector3(5.25f, 1.22f, -6.65f),
            new Vector3(.15f, .07f, .15f), white);

        // Three physically distinct destinations. Each tote has a base and four walls,
        // with a clear open top so items are not placed into a solid cube.
        BuildDispositionTote(root, "RESALE / RESTOCK", new Vector3(9.25f, .06f, -8.0f), green);
        BuildDispositionTote(root, "REPAIR / REWORK", new Vector3(9.25f, .06f, -7.0f), amber);
        BuildDispositionTote(root, "RECYCLE / UNSAFE", new Vector3(9.25f, .06f, -6.0f), red);

        // Floor route markings connect the four benches to the disposition rack.
        for (int i = 0; i < 3; i++)
            Box(root, "Returns material-flow arrow shaft " + i,
                new Vector3(-3.55f + i * 3.7f, .012f, -8.05f),
                new Vector3(2.25f, .018f, .045f), amber);
        Box(root, "Returns destination transfer arrow",
            new Vector3(7.7f, .012f, -7.0f), new Vector3(1.25f, .018f, .045f), green);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Returns workcell added",
            "A four-position manual returns route has been added to the open warehouse scene: decant and verify, condition inspection, functional testing, then clean/relabel/repack and three disposition totes. The existing factory, conveyors, worker rig and other scene objects were preserved.",
            "OK");
    }

    static void BuildRollerInfeed(Transform root, Material steel, Material dark, Material kraft)
    {
        Vector3 centre = new Vector3(-8.1f, .80f, -7.0f);
        Box(root, "Returns infeed roller frame", centre, new Vector3(2.6f, .16f, .90f), dark);
        for (int i = 0; i < 15; i++)
        {
            float x = centre.x - 1.2f + i * .17f;
            GameObject roller = Cylinder(root, "Returns infeed roller", new Vector3(x, .91f, -7.0f),
                new Vector3(.045f, .84f, .045f), steel);
            roller.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }
        foreach (float x in new[] { -9.25f, -6.95f })
        {
            for (int z = -1; z <= 1; z += 2)
            {
                float zz = -7.0f + z * .42f;
                Box(root, "Returns conveyor support leg", new Vector3(x, .40f, zz),
                    new Vector3(.08f, .80f, .08f), dark);
                Box(root, "Returns conveyor anchor foot", new Vector3(x, .045f, zz),
                    new Vector3(.18f, .07f, .18f), steel);
            }
        }
        Box(root, "Returns infeed carton", new Vector3(-8.1f, 1.13f, -7.0f),
            new Vector3(.42f, .30f, .36f), kraft);
    }

    static void BuildBench(Transform root, string name, Vector3 p, Material steel, Material dark)
    {
        Box(root, name + " worktop", p + new Vector3(0f, .94f, 0f),
            new Vector3(3.0f, .10f, 1.10f), steel);
        foreach (float x in new[] { -1.32f, 1.32f })
        foreach (float z in new[] { -.42f, .42f })
        {
            Vector3 leg = p + new Vector3(x, .46f, z);
            Box(root, name + " floor leg", leg, new Vector3(.075f, .92f, .075f), dark);
            Box(root, name + " anchor foot", new Vector3(leg.x, .045f, leg.z),
                new Vector3(.18f, .07f, .18f), steel);
        }
        Box(root, name + " lower stretcher", p + new Vector3(0f, .20f, 0f),
            new Vector3(2.55f, .07f, .80f), dark);
    }

    static void BuildDispositionTote(Transform root, string label, Vector3 p, Material material)
    {
        Box(root, label + " tote floor", p + new Vector3(0f, .10f, 0f),
            new Vector3(.78f, .08f, .72f), material);
        ToteWalls(root, p + new Vector3(0f, .14f, 0f), .78f, .72f, .42f, material);
        Box(root, label + " label plate", p + new Vector3(0f, .39f, -.37f),
            new Vector3(.68f, .12f, .025f), whiteMaterial);
    }

    static Material whiteMaterial;

    static void ToteWalls(Transform root, Vector3 p, float width, float depth, float height, Material material)
    {
        Box(root, "Reusable tote front wall", p + new Vector3(0f, height * .5f, -depth * .5f),
            new Vector3(width, height, .035f), material);
        Box(root, "Reusable tote rear wall", p + new Vector3(0f, height * .5f, depth * .5f),
            new Vector3(width, height, .035f), material);
        Box(root, "Reusable tote left wall", p + new Vector3(-width * .5f, height * .5f, 0f),
            new Vector3(.035f, height, depth), material);
        Box(root, "Reusable tote right wall", p + new Vector3(width * .5f, height * .5f, 0f),
            new Vector3(.035f, height, depth), material);
    }

    static Material Mat(string name, Color color, float metallic = 0f)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material material = new Material(shader) { name = name, color = color };
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
        if (name == "Returns label stock") whiteMaterial = material;
        return material;
    }

    static GameObject Box(Transform parent, string name, Vector3 p, Vector3 s, Material material)
    {
        GameObject item = GameObject.CreatePrimitive(PrimitiveType.Cube);
        item.name = name;
        item.transform.SetParent(parent, false);
        item.transform.localPosition = p;
        item.transform.localScale = s;
        item.GetComponent<Renderer>().sharedMaterial = material;
        return item;
    }

    static GameObject Cylinder(Transform parent, string name, Vector3 p, Vector3 s, Material material)
    {
        GameObject item = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        item.name = name;
        item.transform.SetParent(parent, false);
        item.transform.localPosition = p;
        item.transform.localScale = s;
        item.GetComponent<Renderer>().sharedMaterial = material;
        Collider collider = item.GetComponent<Collider>();
        if (collider != null) Object.DestroyImmediate(collider);
        return item;
    }
}
#endif
