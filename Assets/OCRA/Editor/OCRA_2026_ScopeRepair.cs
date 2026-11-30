#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Scope-limited repair for the OCRA warehouse scene.
/// Preserves the existing facility and worker/XR rig while replacing the old SKU task
/// with a physical e-commerce returns inspection, grading and repackaging workcell.
/// Run after opening OCRA_Manufacturing_Warehouse.unity.
/// </summary>
public static class OCRA_2026_ScopeRepair
{
    const string RootName = "OCRA_2026_SCOPE_REPAIR";
    const float EastInsideX = 20.25f;
    const float EastCurrentX = 24f;
    const float ShiftX = EastInsideX - EastCurrentX;
    const float MaxManualLoadKg = 5f;
    static Transform root;
    static Material laneGreen, laneWhite, hazardYellow, processBlue, processGreen, processAmber, processRed, dark;

    [MenuItem("OCRA Lab/2026 Scope Repair/Apply layout, collision, route and wayfinding repair")]
    public static void Apply()
    {
        Scene scene = SceneManager.GetActiveScene();
        GameObject factory = GameObject.Find("FACTORY_01_PRODUCTION_AND_PACKING");
        if (!scene.IsValid() || !scene.isLoaded || factory == null)
        {
            EditorUtility.DisplayDialog("OCRA 2026 repair", "Open OCRA_Manufacturing_Warehouse.unity first. No changes made.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Apply OCRA scope repair",
            "Repairs the current warehouse in place: removes obsolete floating calibration/reach markers, adds supported returns-inspection equipment and three disposition bins, updates the desktop worker, and disables the unrelated conveyor carton spawner. It does not rebuild the warehouse. Save a Git backup first.",
            "Apply repair", "Cancel")) return;

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("OCRA 2026 warehouse scope repair");

        GameObject previous = GameObject.Find(RootName);
        if (previous != null) Undo.DestroyObjectImmediate(previous);
        root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Create OCRA scope repair");
        root.SetParent(factory.transform, false);
        root.localPosition = Vector3.zero;
        root.localRotation = Quaternion.identity;
        root.localScale = Vector3.one;

        laneGreen = Mat("OCRA 2026 pedestrian safe green", new Color(.02f,.34f,.17f));
        laneWhite = Mat("OCRA 2026 route contrast white", new Color(.93f,.95f,.92f));
        hazardYellow = Mat("OCRA 2026 obstacle marking yellow", new Color(1f,.72f,.02f));
        processBlue = Mat("OCRA 2026 process marker blue", new Color(.02f,.18f,.45f));
        processGreen = Mat("OCRA 2026 accepted process green", new Color(.02f,.42f,.18f));
        processAmber = Mat("OCRA 2026 process amber", new Color(1f,.52f,.01f));
        processRed = Mat("OCRA 2026 reject process red", new Color(.68f,.035f,.03f));
        dark = Mat("OCRA 2026 process sign backing", new Color(.075f,.10f,.13f));

        if (!FitEastEndCellInsideHall(factory))
        {
            Undo.DestroyObjectImmediate(root.gameObject);
            EditorUtility.DisplayDialog("OCRA 2026 repair", "The palletiser cell position is neither the known original nor the repaired datum. No geometry was moved. Inspect the current scene before applying this repair.", "OK");
            return;
        }
        ConfigureGuardedCellFeed(factory);
        FixWallMounts(factory);
        ConvertTotesToOpenBins(factory);
        ConfigureLightweightPickItems(factory);
        FixPlayerAndTestCartonPhysics(factory);
        RemoveFloatingAndObsoleteMarkers(factory);
        BuildReturnsWorkcells(factory);
        ReplaceMainPedestrianSpine(factory);
        BuildProcessWayfinding(factory);
        ConfigureProductionLine(factory);
        ConfigureDesktopWorkerPreview(factory);
        OpenOperatorAccessGate(factory);
        RemoveLegacyProcessText(factory);
        AddCollisionAuditComponents(factory);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Undo.CollapseUndoOperations(undoGroup);

        EditorUtility.DisplayDialog("OCRA 2026 repair applied",
            "Returns inspection fixtures and physical disposition routes have been added. No wall instruction boards or auto-spawning commissioning cartons are used. Review the scene and test the desktop and Quest paths. No Unity compilation, headset or lab motion-capture validation is claimed.",
            "OK");
    }

    static Material Mat(string name, Color colour)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material m = new Material(shader) { name = name, color = colour };
        return m;
    }

    static bool FitEastEndCellInsideHall(GameObject factory)
    {
        // Detect whether this is the original builder layout or the already repaired
        // datum. This prevents a second menu run from shifting the cell twice.
        bool atOriginalDatum = false;
        bool atRepairedDatum = false;
        foreach (Transform t in factory.GetComponentsInChildren<Transform>(true))
        {
            if (t == null || t.name != "Palletizer perimeter fence post") continue;
            if (Mathf.Abs(t.position.x - 24f) < .08f) atOriginalDatum = true;
            if (Mathf.Abs(t.position.x - EastInsideX) < .08f) atRepairedDatum = true;
        }
        if (atOriginalDatum && atRepairedDatum) return false;
        if (!atOriginalDatum && !atRepairedDatum) return false;
        bool translateCell = atOriginalDatum;

        // The original 42 m hall is x=[-21,21]. The east cell is moved only once
        // from x=24 to x=20.25, preserving all relative equipment geometry.
        var names = new HashSet<string> {
            "Palletizer perimeter fence post", "Palletizer front lower rail left",
            "Palletizer front lower rail right", "Palletizer front upper rail left",
            "Palletizer front upper rail right", "Palletizer front mesh vertical wire",
            "Palletizer rear mesh vertical wire", "Palletizer rear horizontal mesh", "Palletizer left side mesh vertical wire",
            "Palletizer rear cross mesh wire", "Palletizer front mesh horizontal left",
            "Palletizer front mesh horizontal right", "Palletizer left side horizontal mesh",
            "Palletizer right side horizontal mesh", "Palletizer left side upper rail",
            "Palletizer left side lower rail", "Palletizer right side upper rail",
            "Palletizer right side lower rail", "Palletizer rear upper rail",
            "Palletizer rear lower rail", "Outfeed tunnel yellow side upright",
            "Outfeed tunnel top side rail", "Outfeed tunnel lower toe kick",
            "Outfeed tunnel side mesh vertical", "Outfeed tunnel side mesh horizontal",
            "Outfeed tunnel roof side rail left", "Outfeed tunnel roof side rail right",
            "Outfeed tunnel roof mesh wire", "Palletizer interlocked personnel gate frame",
            "Palletizer personnel gate mesh wire", "Palletizer gate interlock switch",
            "Palletizer robot base", "Palletizer robot pedestal", "Palletizer robot shoulder",
            "Palletizer robot upper arm", "Palletizer robot elbow", "Palletizer robot forearm",
            "Palletizer vacuum gripper", "Palletizer suction cup", "Empty pallet magazine deck",
            "Empty pallet magazine stringer", "Palletizer turntable",
            "Palletizer safety scanner left pedestal", "Palletizer safety scanner right pedestal",
            "Palletizer safety scanner left head", "Palletizer safety scanner right head",
            "Palletizer E-stop pedestal", "Palletizer emergency stop mushroom",
            "Palletizer safety stack light mast", "Palletizer stack light segment",
            "ROBOT CELL EXCLUSION floor boundary front", "ROBOT CELL EXCLUSION floor boundary rear",
            "ROBOT CELL EXCLUSION floor boundary left", "ROBOT CELL EXCLUSION floor boundary right"
        };
        foreach (Transform t in factory.GetComponentsInChildren<Transform>(true))
        {
            if (!translateCell || t == null || !names.Contains(t.name)) continue;
            if (t.position.x < 14.8f || t.position.x > 27.1f) continue;
            Undo.RecordObject(t, "Bring east palletiser cell inside shell");
            t.position += new Vector3(ShiftX, 0f, 0f);
        }

        // The eastern rack row and all of its loads are one contiguous family at z=6.
        // It intrudes into the guarded robot envelope, so keep it in the scene but disabled.
        var rackNames = new HashSet<string> {
            "Selective rack upright", "Rack base plate", "Rack orange beam", "Rack mesh deck",
            "Rack stored carton", "Rack rear load stop", "Rack end-of-aisle guard"
        };
        foreach (Transform t in factory.GetComponentsInChildren<Transform>(true))
        {
            if (t == null || !rackNames.Contains(t.name)) continue;
            if (t.position.x >= 15.8f && t.position.x <= 27.0f && Mathf.Abs(t.position.z - 6f) < 1.2f)
            {
                // This row is inside the guarded robot-cell footprint. Move the
                // inactive geometry inside the shell for spatial cleanliness, then
                // disable it so it cannot collide with the robot or transfer tunnel.
                if (translateCell)
                {
                    Undo.RecordObject(t, "Move unused rack geometry inside warehouse shell");
                    t.position += new Vector3(-5.7f, 0f, 0f);
                }
                Undo.RecordObject(t.gameObject, "Clear rack row from guarded palletiser cell");
                t.gameObject.SetActive(false);
            }
        }

        // Outfeed and pallet magazine conveyor families include motors/trestles at x=21.2.
        // Translate by the same datum so the outfeed still meets its guarded transfer tunnel.
        string[] conveyorPrefixes = {
            "Empty pallet magazine roller conveyor",
            "Finished pallet outfeed rollers"
        };
        foreach (Transform t in factory.GetComponentsInChildren<Transform>(true))
        {
            if (t == null) continue;
            bool family = false;
            foreach (string prefix in conveyorPrefixes)
                if (t.name.StartsWith(prefix)) { family = true; break; }
            if (!translateCell || !family) continue;
            Undo.RecordObject(t, "Fit east conveyor assemblies inside shell");
            t.position += new Vector3(ShiftX, 0f, 0f);
        }

        // Existing east wall remains fixed; nothing is moved beyond x=20.25.
        return true;
    }

    static void ConfigureGuardedCellFeed(GameObject factory)
    {
        // The original inspection belt ends at x=16,z=6.1. With the palletiser
        // moved west, the west fence is now x=12.25. Open only the belt-width
        // aperture and enclose the full conveyor section with a guarded tunnel.
        float fenceX = EastInsideX - 8f; // west side of the 8 m palletiser frame
        foreach (Transform t in factory.GetComponentsInChildren<Transform>(true))
        {
            if (t == null) continue;
            if (t.name == "Palletizer perimeter fence post" &&
                Mathf.Abs(t.position.x-fenceX)<.08f && Mathf.Abs(t.position.z-6f)<.08f)
            {
                Undo.RecordObject(t.gameObject, "Open guarded palletiser product aperture");
                t.gameObject.SetActive(false);
            }
            else if (t.name == "Palletizer left side mesh vertical wire" &&
                Mathf.Abs(t.position.x-fenceX)<.08f && t.position.z>5.05f && t.position.z<7.0f)
            {
                Undo.RecordObject(t.gameObject, "Open guarded palletiser product aperture");
                t.gameObject.SetActive(false);
            }
            else if (t.name == "Palletizer left side horizontal mesh" &&
                Mathf.Abs(t.position.x-fenceX)<.08f)
            {
                Undo.RecordObject(t.gameObject, "Split palletiser west-side mesh at product aperture");
                t.gameObject.SetActive(false);
            }
        }

        // Replace the removed mesh field with two intact mesh panels above and below
        // the belt opening, retaining the original fence jambs at z=5 and z=7.
        for (float y=.30f; y<2.0f; y+=.18f)
        {
            Cube("Palletiser west fence lower mesh segment", new Vector3(fenceX,y,4.74f),
                new Vector3(.012f,.012f,1.48f), dark);
            Cube("Palletiser west fence upper mesh segment", new Vector3(fenceX,y,8.86f),
                new Vector3(.012f,.012f,4.28f), dark);
        }

        // The existing inspection conveyor remains in place and feeds through this
        // 1.0 m clear product path. Side mesh and roof mesh prevent hand access.
        float tunnelStart = fenceX;
        float tunnelEnd = 19.05f;
        float zNear = 5.48f, zFar = 6.72f;
        foreach (float z in new float[] { zNear, zFar })
        {
            Cube("Inspection transfer tunnel lower rail", new Vector3((tunnelStart+tunnelEnd)*.5f,.20f,z),
                new Vector3(tunnelEnd-tunnelStart,.10f,.07f), hazardYellow);
            Cube("Inspection transfer tunnel upper rail", new Vector3((tunnelStart+tunnelEnd)*.5f,2.08f,z),
                new Vector3(tunnelEnd-tunnelStart,.10f,.07f), hazardYellow);
            for (float x=tunnelStart;x<tunnelEnd;x+=.22f)
                Cube("Inspection transfer tunnel mesh upright", new Vector3(x,1.12f,z),
                    new Vector3(.012f,1.72f,.012f), dark);
            for (float y=.38f;y<2.0f;y+=.16f)
                Cube("Inspection transfer tunnel mesh rail", new Vector3((tunnelStart+tunnelEnd)*.5f,y,z),
                    new Vector3(tunnelEnd-tunnelStart,.012f,.012f), dark);
        }
        Cube("Inspection transfer tunnel roof rail near", new Vector3((tunnelStart+tunnelEnd)*.5f,2.12f,zNear),
            new Vector3(tunnelEnd-tunnelStart,.08f,.08f), hazardYellow);
        Cube("Inspection transfer tunnel roof rail far", new Vector3((tunnelStart+tunnelEnd)*.5f,2.12f,zFar),
            new Vector3(tunnelEnd-tunnelStart,.08f,.08f), hazardYellow);
        for (float x=tunnelStart;x<tunnelEnd;x+=.16f)
            Cube("Inspection transfer tunnel roof mesh", new Vector3(x,2.08f,(zNear+zFar)*.5f),
                new Vector3(.012f,.012f,zFar-zNear), dark);
    }

    static void FixWallMounts(GameObject factory)
    {
        // North-wall cabinets are not embedded in the wall panel and face the hall.
        MountWallCabinet(factory, "First aid station", new Vector3(18.4f,1.12f,14.785f), new Vector3(.68f,1.05f,.18f));
        MountWallCabinet(factory, "Fire extinguisher cabinet", new Vector3(-18.4f,1.12f,14.785f), new Vector3(.62f,1.05f,.18f));
        PlaceTextNear(factory, "FIRST AID", new Vector3(18.4f,1.78f,14.66f), Quaternion.Euler(0,180,0));
        PlaceTextNear(factory, "FIRE", new Vector3(-18.4f,1.78f,14.66f), Quaternion.Euler(0,180,0));
        PlaceTextNear(factory, "PPE REQUIRED", new Vector3(-18f,3.4f,14.72f), Quaternion.Euler(0,180,0));
        PlaceTextNear(factory, "NO VEHICLE ROUTE THROUGH OCRA CELL", new Vector3(17f,3.4f,14.72f), Quaternion.Euler(0,180,0));
    }

    static void MountWallCabinet(GameObject factory, string name, Vector3 position, Vector3 scale)
    {
        Transform t = FindChild(factory.transform, name);
        if (t == null) return;
        Undo.RecordObject(t, "Mount " + name + " correctly on wall");
        t.position = position;
        t.localScale = scale;
        Collider c = t.GetComponent<Collider>();
        if (c != null) { Undo.RecordObject(c, "Keep wall cabinet collision"); c.enabled = true; }
    }

    static void PlaceTextNear(GameObject factory, string exactText, Vector3 p, Quaternion rotation)
    {
        foreach (TextMesh tm in factory.GetComponentsInChildren<TextMesh>(true))
        {
            if (tm == null || tm.text != exactText) continue;
            Undo.RecordObject(tm.transform, "Mount wall sign");
            tm.transform.position = p;
            tm.transform.rotation = rotation;
        }
    }


    static void ConvertTotesToOpenBins(GameObject factory)
    {
        Material toteMat = Mat("OCRA open tote polymer blue", new Color(.035f,.23f,.39f));
        foreach (Transform tote in factory.GetComponentsInChildren<Transform>(true))
        {
            if (tote == null || (tote.name != "Infeed tote" && tote.name != "Outfeed tote")) continue;
            Renderer shell = tote.GetComponent<Renderer>();
            if (shell != null) { Undo.RecordObject(shell, "Replace solid tote shell"); shell.enabled = false; }
            Collider solid = tote.GetComponent<Collider>();
            if (solid != null) { Undo.RecordObject(solid, "Replace solid tote collision"); solid.enabled = false; }

            Vector3 p = tote.position;
            p.y = 1.06f; // tote base at 0.81 m to meet the raised lift-table top
            Undo.RecordObject(tote, "Set ergonomic tote working height");
            tote.position = p;
            Vector3 s = tote.lossyScale;
            const float wall = .035f;
            const float baseThickness = .04f;
            float innerX = Mathf.Max(.1f, s.x - wall * 2f);
            float innerZ = Mathf.Max(.1f, s.z - wall * 2f);
            MakeTotePanel(tote.name + " open-bin floor", new Vector3(p.x, p.y - s.y*.5f + baseThickness*.5f, p.z),
                new Vector3(s.x, baseThickness, s.z), toteMat);
            MakeTotePanel(tote.name + " open-bin left wall", new Vector3(p.x-s.x*.5f+wall*.5f,p.y,p.z),
                new Vector3(wall,s.y,innerZ), toteMat);
            MakeTotePanel(tote.name + " open-bin right wall", new Vector3(p.x+s.x*.5f-wall*.5f,p.y,p.z),
                new Vector3(wall,s.y,innerZ), toteMat);
            MakeTotePanel(tote.name + " open-bin near wall", new Vector3(p.x,p.y,p.z-s.z*.5f+wall*.5f),
                new Vector3(innerX,s.y,wall), toteMat);
            MakeTotePanel(tote.name + " open-bin far wall", new Vector3(p.x,p.y,p.z+s.z*.5f-wall*.5f),
                new Vector3(innerX,s.y,wall), toteMat);

            Transform platform = FindNearestNamedChild(factory.transform,
                tote.name == "Infeed tote" ? "Height adjustable source lift platform" : "Height adjustable destination stand",
                p.x, .35f);
            if (platform != null)
            {
                Undo.RecordObject(platform, "Raise adjustable tote lift");
                platform.position = new Vector3(platform.position.x,.76f,platform.position.z);
            }
            // Tote geometry is now rebuilt at the new working height.
        }

        // The old carton side labels are no longer meaningful on a small SKU pick unit.
        foreach (Transform t in factory.GetComponentsInChildren<Transform>(true))
            if (t != null && (t.name == "Carton grip label left" || t.name == "Carton grip label right"))
            {
                Undo.RecordObject(t.gameObject, "Remove obsolete carton grip label");
                t.gameObject.SetActive(false);
            }
    }

    static void MakeTotePanel(string name, Vector3 position, Vector3 size, Material material)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(root, false);
        g.transform.position = position;
        g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = material;
    }

    static void ConfigureLightweightPickItems(GameObject factory)
    {
        // Convert the two original single-box placeholders before building each
        // source tote's repeatable light-SKU stock.
        foreach (Transform item in factory.GetComponentsInChildren<Transform>(true))
        {
            if (item == null || item.name != "5KG_OCRA_TEST_CARTON") continue;
            Undo.RecordObject(item, "Convert 5 kg carton placeholder to light SKU");
            item.name = "RETURNS_ITEM_0_65KG";
        }

        Transform[] cells = factory.GetComponentsInChildren<Transform>(true);
        foreach (Transform cell in cells)
        {
            if (cell == null || (cell.name != "PACK_CELL_A" && cell.name != "PACK_CELL_B")) continue;
            Transform sourceTote = FindChild(cell, "Infeed tote");
            if (sourceTote == null) continue;

            List<Transform> stock = new List<Transform>();
            foreach (Transform child in cell.GetComponentsInChildren<Transform>(true))
                if (child != null && child.name.StartsWith("RETURNS_ITEM_0_65KG"))
                    stock.Add(child);

            if (stock.Count == 0) continue;
            GameObject template = stock[0].gameObject;

            // A 4 x 3 grid of individually collidable 0.65 kg units leaves clearance
            // between items and fits inside the 780 mm x 780 mm open source/order totes.
            for (int i = 0; i < 12; i++)
            {
                GameObject item;
                if (i < stock.Count)
                {
                    item = stock[i].gameObject;
                }
                else
                {
                    item = Object.Instantiate(template, cell);
                    Undo.RegisterCreatedObjectUndo(item, "Stock lightweight OCRA SKU");
                }

                int column = i % 4;
                int row = i / 4;
                Vector3 worldSlot = new Vector3((column - 1.5f) * .17f, 0f, (row - 1f) * .18f);
                Vector3 localSlot = new Vector3(
                    worldSlot.x / Mathf.Max(.01f, sourceTote.lossyScale.x),
                    0f,
                    worldSlot.z / Mathf.Max(.01f, sourceTote.lossyScale.z));

                Undo.RecordObject(item.transform, "Position SKU in source tote grid");
                item.name = "RETURNS_ITEM_0_65KG_" + (i + 1).ToString("00");
                item.transform.SetParent(cell, true);
                item.transform.localScale = new Vector3(.16f,.10f,.12f);
                Vector3 sourcePosition = sourceTote.TransformPoint(localSlot);
                // Tote floor top = centre - half-height + 40 mm base.
                // Seat the 100 mm SKU with its bottom exactly on that surface.
                sourcePosition.y = sourceTote.position.y - sourceTote.lossyScale.y * .5f + .04f + .05f;
                item.transform.position = sourcePosition;

                BoxCollider collider = item.GetComponent<BoxCollider>();
                if (collider == null) collider = Undo.AddComponent<BoxCollider>(item);
                Undo.RecordObject(collider, "Set SKU collision box");
                collider.enabled = true;
                collider.isTrigger = false;
                collider.center = Vector3.zero;
                collider.size = Vector3.one;

                Rigidbody body = item.GetComponent<Rigidbody>();
                if (body == null) body = Undo.AddComponent<Rigidbody>(item);
                Undo.RecordObject(body, "Set lightweight SKU Rigidbody");
                body.mass = .65f;
                body.useGravity = true;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

                OCRABox box = item.GetComponent<OCRABox>();
                if (box == null) box = Undo.AddComponent<OCRABox>(item);
                Undo.RecordObject(box, "Set SKU OCRA mass and destination slot");
                box.massKg = .65f;
                box.outputToteLocalOffset = localSlot;
                box.held = false;
            }

            // A leftover object from an older/expanded batch is disabled rather than
            // left overlapping the twelve defined source and destination positions.
            for (int i = 12; i < stock.Count; i++)
            {
                Undo.RecordObject(stock[i].gameObject, "Disable surplus SKU stock object");
                stock[i].gameObject.SetActive(false);
            }
        }

        // Put the cycle logger on the existing recorder object so desktop and Quest
        // interactions write to the same returns-task event stream.
        Transform actionRoot = FindChild(factory.transform, "OCRA_ACTION_RECORDER");
        GameObject loggerObject = actionRoot != null ? actionRoot.gameObject : root.gameObject;
        OCRAWorkCycleRecorder cycles = loggerObject.GetComponent<OCRAWorkCycleRecorder>();
        if (cycles == null) cycles = Undo.AddComponent<OCRAWorkCycleRecorder>(loggerObject);
        Undo.RecordObject(cycles, "Set returns inspection OCRA metadata");
        cycles.nominalBoxMassKg = .65f;
        cycles.taskId = "EcommerceReturns_InspectGradeRepack";
        cycles.condition = "Manual_Returns_Inspection";

        OCRAMotionCaptureRecorder mocap = Object.FindFirstObjectByType<OCRAMotionCaptureRecorder>();
        if (mocap != null)
        {
            Undo.RecordObject(mocap, "Set returns inspection motion-capture metadata");
            mocap.boxMassKg = .65f;
            mocap.taskId = "EcommerceReturns_InspectGradeRepack";
        }
    }

    static void FixPlayerAndTestCartonPhysics(GameObject factory)
    {
        Transform player = FindChild(factory.transform, "XR_ORIGIN_QUEST_FIRST_PERSON");
        if (player != null)
        {
            CapsuleCollider capsule = player.GetComponent<CapsuleCollider>();
            if (capsule != null)
            {
                Undo.RecordObject(capsule, "Make worker body collider physical");
                capsule.isTrigger = false;
                capsule.direction = 1;
                capsule.radius = .24f;
                capsule.height = 1.72f;
                capsule.center = new Vector3(0f,.86f,0f);
            }
            Rigidbody body = player.GetComponent<Rigidbody>();
            if (body != null)
            {
                Undo.RecordObject(body, "Configure stable kinematic worker body");
                body.isKinematic = true;
                body.useGravity = false;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                body.constraints = RigidbodyConstraints.FreezeRotation;
            }
        }

        // Configure each returns SKU as a separate collidable 0.65 kg study item.
        // The 5 kg value remains only the user-defined maximum handling-unit constraint.
        foreach (Transform t in factory.GetComponentsInChildren<Transform>(true))
        {
            if (t == null || !t.name.StartsWith("RETURNS_ITEM_0_65KG")) continue;
            BoxCollider box = t.GetComponent<BoxCollider>();
            if (box == null) box = Undo.AddComponent<BoxCollider>(t.gameObject);
            Undo.RecordObject(box, "Configure carton collision");
            box.enabled = true;
            box.isTrigger = false;
            box.center = Vector3.zero;
            box.size = Vector3.one;

            Rigidbody rb = t.GetComponent<Rigidbody>();
            if (rb == null) rb = Undo.AddComponent<Rigidbody>(t.gameObject);
            Undo.RecordObject(rb, "Set bounded carton mass and stable collision");
            rb.mass = .65f;
            rb.useGravity = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

            OCRABox ocra = t.GetComponent<OCRABox>();
            if (ocra == null) ocra = Undo.AddComponent<OCRABox>(t.gameObject);
            Undo.RecordObject(ocra, "Set OCRA carton limit");
            ocra.massKg = .65f;
        }
    }

    static void ReplaceMainPedestrianSpine(GameObject factory)
    {
        Transform old = FindChild(factory.transform, "MAIN_GREEN_PEDESTRIAN_SPINE");
        if (old != null)
        {
            Undo.RecordObject(old.gameObject, "Remove pedestrian lane through columns");
            old.gameObject.SetActive(false);
        }
        foreach (Transform t in factory.GetComponentsInChildren<Transform>(true))
        {
            if (t == null || t.name != "Walkway edge marking") continue;
            Undo.RecordObject(t.gameObject, "Remove obsolete lane edges");
            t.gameObject.SetActive(false);
        }

        // Hall columns are at x=-18,-12,-6,0,6,12,18 and z=-12,0,12.
        // New continuous aisle sits on the north interior side of the south-wall column line.
        // At z=-9.1 the aisle is 2.9 m clear of the south row of columns and has no posts.
        FloorStrip("Pedestrian route safe aisle", new Vector3(0f,.012f,-9.15f), new Vector3(38f,.02f,1.35f), laneGreen);
        FloorStrip("Pedestrian route edge north", new Vector3(0f,.012f,-8.46f), new Vector3(38f,.02f,.035f), laneWhite);
        FloorStrip("Pedestrian route edge south", new Vector3(0f,.012f,-9.84f), new Vector3(38f,.02f,.035f), laneWhite);

        // Obstacle keep-clear islands use yellow/black bands, never green path under a pillar.
        for (int x = -18; x <= 18; x += 6)
        {
            FloorStrip("Pillar keep-clear hazard yellow", new Vector3(x,.012f,-12f), new Vector3(.62f,.02f,.62f), hazardYellow);
            for (int band = -1; band <= 1; band++)
                FloorStrip("Pillar keep-clear black band", new Vector3(x + band*.17f,.022f,-12f), new Vector3(.055f,.012f,.62f), dark);
        }

        // Crossing to the OCRA cells is routed at the gate, not through the column row or conveyors.
        foreach (float x in new float[] {4f,10f})
        {
            string station = x == 4f ? "A" : "B";
            FloorStrip("OCRA worker aisle spur " + station,
                new Vector3(x,.012f,-5.0f), new Vector3(1.0f,.02f,6.5f), laneGreen);
            FloorStrip("OCRA worker gate threshold " + station,
                new Vector3(x,.012f,-1.85f), new Vector3(1.0f,.02f,.07f), laneWhite);
            FloorArrow("OCRA worker direction arrow " + station,
                new Vector3(x,.014f,-4.35f), Vector3.forward, .70f, laneWhite);
        }

        // Separate yellow floor hatching around column footplates, not a painted path.
        EditorUtility.SetDirty(old != null ? old.gameObject : factory);
    }

    static void BuildProcessWayfinding(GameObject factory)
    {
        // No wall-mounted instruction boards. The worker reads the operation from
        // the actual bench equipment, A/B/C disposition bins and directional paths.
        Transform[] cells = factory.GetComponentsInChildren<Transform>(true);
        foreach (Transform cell in cells)
        {
            if (cell == null || (cell.name != "PACK_CELL_A" && cell.name != "PACK_CELL_B"))
                continue;

            Vector3 scan = cell.TransformPoint(new Vector3(-.82f, .986f, -.30f));
            Vector3 inspect = cell.TransformPoint(new Vector3(0f, .986f, 0f));
            Vector3 weigh = cell.TransformPoint(new Vector3(.48f, .986f, -.27f));
            Vector3 route = cell.TransformPoint(new Vector3(1.02f, .986f, 0f));
            FloorArrow(cell.name + " scan-to-inspection flow", Vector3.Lerp(scan, inspect, .5f),
                cell.right, .26f, laneWhite);
            FloorArrow(cell.name + " inspection-to-weigh flow", Vector3.Lerp(inspect, weigh, .5f),
                cell.right, .24f, laneWhite);
            FloorArrow(cell.name + " weigh-to-disposition flow", Vector3.Lerp(weigh, route, .5f),
                cell.right, .24f, laneWhite);

            FloorArrow(cell.name + " A restock route", cell.TransformPoint(new Vector3(1.08f, .986f, -.05f)),
                cell.forward, .22f, processGreen);
            FloorArrow(cell.name + " B refurbishment route", cell.TransformPoint(new Vector3(1.08f, .986f, .20f)),
                cell.forward, .22f, processAmber);
            FloorArrow(cell.name + " C quarantine route", cell.TransformPoint(new Vector3(1.08f, .986f, -.30f)),
                -cell.forward, .22f, processRed);
        }
    }

    static void OpenOperatorAccessGate(GameObject factory)
    {
        // The original barrier rail centred at x=4 blocks the direct approach from
        // the pedestrian spur to PACK_CELL_A. Remove that single rail only; retain
        // both support posts and the rest of the controlled-access barrier.
        foreach (Transform t in factory.GetComponentsInChildren<Transform>(true))
        {
            if (t == null || t.name != "OCRA cell barrier rail") continue;
            Vector3 p = t.position;
            if ((Mathf.Abs(p.x - 4f) < .08f || Mathf.Abs(p.x - 10f) < .08f) &&
                Mathf.Abs(p.z + 1.8f) < .08f)
            {
                Undo.RecordObject(t.gameObject, "Open worker access gate");
                t.gameObject.SetActive(false);
            }
        }
    }

    static void RemoveLegacyProcessText(GameObject factory)
    {
        // The legacy safe-repair command created a separate wall-mounted board with
        // multi-line TextMeshes. Disable only that named process-sequence root so it
        // cannot be displayed alongside the new pictogram-only board.
        Transform oldSequenceBoard = FindChild(factory.transform,
            "OCRA_SAFE_REPAIR_SIGNAL_SUPPORT_AND_SEQUENCE_BOARD");
        if (oldSequenceBoard != null)
        {
            Undo.RecordObject(oldSequenceBoard.gameObject, "Hide legacy text process sequence board");
            oldSequenceBoard.gameObject.SetActive(false);
        }

        // Disable only superseded process TextMeshes. Keep certified safety labels and equipment labels.
        string[] legacyExact = {
            "RECEIVING / INBOUND", "QUALITY INSPECTION", "PICK / COMPONENT FEED",
            "FINISHED GOODS / OUTBOUND", "MANUAL HANDLING CELL  /  5 kg TEST LOAD",
            "MOCAP ORIGIN / CALIBRATION", "PICK", "PLACE"
        };
        foreach (TextMesh text in factory.GetComponentsInChildren<TextMesh>(true))
        {
            if (text == null) continue;
            string value = (text.text ?? "").Trim();
            foreach (string legacy in legacyExact)
            {
                if (string.Equals(value, legacy, System.StringComparison.OrdinalIgnoreCase))
                {
                    Undo.RecordObject(text.gameObject, "Remove superseded process text");
                    text.gameObject.SetActive(false);
                    break;
                }
            }
        }
    }

    static void RemoveFloatingAndObsoleteMarkers(GameObject factory)
    {
        var removeNames = new HashSet<string> {
            "Hand approach marker left", "Hand approach marker right",
            "OCRA neutral reach reference", "OCRA extended reach reference",
            "OCRA SOURCE position marker", "OCRA PLACE position marker",
            "Ergonomic reach ring", "Ergonomic reach ring 0.50m", "Ergonomic reach ring 0.82m",
            "OCRA floor calibration longitudinal", "OCRA floor calibration transverse"
        };

        Transform[] all = factory.GetComponentsInChildren<Transform>(true);
        for (int i = all.Length - 1; i >= 0; i--)
        {
            Transform t = all[i];
            if (t == null) continue;
            if (removeNames.Contains(t.name))
            {
                Undo.DestroyObjectImmediate(t.gameObject);
                continue;
            }
            if (t.name == "Lift table scissor support")
            {
                Undo.DestroyObjectImmediate(t.gameObject);
                continue;
            }
            if (t.name == "Packing parts tray left" || t.name == "Packing dunnage tray right")
            {
                Undo.RecordObject(t, "Seat packing consumables tray on bench");
                Vector3 trayPosition = t.position;
                trayPosition.y = 1.105f; // tray bottom rests on the 0.98 m bench surface
                t.position = trayPosition;
                continue;
            }

            // Existing measurement boundaries and hazard strips were raised 3–6 cm
            // above the slab. Convert them into flush floor tape instead of hovering.
            bool floorBoundary = t.name.IndexOf("floor boundary", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 t.name.StartsWith("OCRA workcell observation boundary");
            bool floorTape = floorBoundary || t.name == "Trip hazard floor marker" ||
                             t.name == "Conveyor pinch hazard yellow black floor marking" ||
                             t.name == "Zebra crossing stripe" || t.name == "Yellow hazard hatch" ||
                             t.name == "Pack conveyor portal warning floor line" ||
                             t.name == "OCRA operator standing mat" ||
                             t.name == "Conveyor pinch hazard black stripe";
            if (floorTape)
            {
                Undo.RecordObject(t, "Seat floor marking flush with slab");
                Vector3 p = t.position;
                Vector3 scale = t.localScale;
                if (t.name == "OCRA operator standing mat")
                {
                    p.y = .02f;
                    scale.y = .04f;
                }
                else if (t.name == "Conveyor pinch hazard black stripe")
                {
                    // Black stripe sits just above the yellow floor tape as a thin overlay.
                    p.y = .018f;
                    scale.y = .004f;
                }
                else
                {
                    p.y = .008f;
                    scale.y = Mathf.Min(scale.y, .016f);
                }
                t.position = p;
                t.localScale = scale;
            }
        }
    }

    static void BuildReturnsWorkcells(GameObject factory)
    {
        Material scanMat = Mat("Returns scanner pad blue", new Color(.035f,.20f,.43f));
        Material inspectMat = Mat("Returns inspection platform stainless", new Color(.50f,.55f,.58f));
        Material scaleMat = Mat("Returns scale platform", new Color(.20f,.23f,.25f));
        Material amberMat = Mat("Disposition B refurbishment amber", new Color(.95f,.48f,.025f));
        Material redMat = Mat("Disposition C quarantine red", new Color(.66f,.035f,.025f));
        Material lightMat = Mat("Returns station white label", new Color(.94f,.94f,.90f));

        Transform[] cells = factory.GetComponentsInChildren<Transform>(true);
        foreach (Transform cell in cells)
        {
            if (cell == null || (cell.name != "PACK_CELL_A" && cell.name != "PACK_CELL_B"))
                continue;

            Transform oldRoot = cell.Find("OCRA_RETURNS_FIXTURES");
            if (oldRoot != null) Undo.DestroyObjectImmediate(oldRoot.gameObject);
            Transform oldRefurbishment = cell.Find("REFURBISHMENT_BIN");
            if (oldRefurbishment != null) Undo.DestroyObjectImmediate(oldRefurbishment.gameObject);
            Transform oldQuarantine = cell.Find("QUARANTINE_BIN");
            if (oldQuarantine != null) Undo.DestroyObjectImmediate(oldQuarantine.gameObject);
            GameObject fixtureRootObject = new GameObject("OCRA_RETURNS_FIXTURES");
            Undo.RegisterCreatedObjectUndo(fixtureRootObject, "Create returns workcell fixtures");
            Transform fixtureRoot = fixtureRootObject.transform;
            fixtureRoot.SetParent(cell, false);
            fixtureRoot.localPosition = Vector3.zero;

            // Scanner pad and return-ID target sit on the bench in front of the terminal.
            CreateCellBox(cell, "Return ID scan pad", new Vector3(-.82f,1.002f,-.30f),
                new Vector3(.48f,.035f,.34f), scanMat, fixtureRoot);
            CreateCellBox(cell, "Return ID scan target", new Vector3(-.82f,1.0225f,-.30f),
                new Vector3(.18f,.006f,.18f), lightMat, fixtureRoot);

            // Manual visual inspection uses a real turntable, not an animated forced carton twist.
            CreateCellCylinder(cell, "Returns inspection turntable base",
                new Vector3(0f,.994f,0f), new Vector3(.46f,.014f,.46f), dark, fixtureRoot);
            CreateCellCylinder(cell, "Returns inspection turntable top",
                new Vector3(0f,1.020f,0f), new Vector3(.38f,.012f,.38f), inspectMat, fixtureRoot);
            CreateCellCylinder(cell, "Returns inspection turntable centre",
                new Vector3(0f,1.026f,0f), new Vector3(.10f,.006f,.10f), processBlue, fixtureRoot);
            CreateCellBox(cell, "Inspection label support post", new Vector3(0f,1.07f,.24f),
                new Vector3(.025f,.18f,.025f), dark, fixtureRoot);

            // Weighing pad and display; the device is physically located between
            // inspection and the disposition bins so the hand route reads naturally.
            CreateCellBox(cell, "Returns digital scale base", new Vector3(.48f,1.002f,-.27f),
                new Vector3(.48f,.035f,.38f), scaleMat, fixtureRoot);
            CreateCellBox(cell, "Returns digital scale weighing plate", new Vector3(.48f,1.025f,-.27f),
                new Vector3(.34f,.012f,.27f), inspectMat, fixtureRoot);
            CreateCellBox(cell, "Returns scale display mounting pedestal", new Vector3(.48f,1.08f,-.43f),
                new Vector3(.10f,.12f,.08f), dark, fixtureRoot);
            CreateCellBox(cell, "Returns scale display housing", new Vector3(.48f,1.15f,-.43f),
                new Vector3(.28f,.18f,.06f), dark, fixtureRoot);
            CreateCellLabel(cell, fixtureRoot, "kg", new Vector3(.48f,1.16f,-.465f),
                Quaternion.Euler(0f,180f,0f), .08f, Color.green);

            // Existing task-light crossbar is now supported by two uprights bolted
            // to the workbench, eliminating a visually unsupported floating rail.
            foreach (float x in new float[] { -.76f, .76f })
            {
                CreateCellBox(cell, "Returns task light support foot", new Vector3(x,.992f,.48f),
                    new Vector3(.14f,.025f,.14f), dark, fixtureRoot);
                CreateCellBox(cell, "Returns task light support upright", new Vector3(x,1.39f,.48f),
                    new Vector3(.045f,.78f,.045f), inspectMat, fixtureRoot);
            }

            // Existing scanner terminal and tape dispenser bases are supported from the bench.
            CreateCellBox(cell, "Barcode terminal mounting pedestal", new Vector3(-.82f,1.06f,-.30f),
                new Vector3(.12f,.16f,.08f), dark, fixtureRoot);
            CreateCellBox(cell, "Tape dispenser mounting pedestal", new Vector3(.82f,1.02f,-.25f),
                new Vector3(.12f,.08f,.12f), dark, fixtureRoot);

            // Tape and label consumables are mounted directly to their existing stations.
            CreateCellCylinder(cell, "Tape roll mounted on dispenser",
                new Vector3(.82f,1.34f,-.25f), new Vector3(.105f,.06f,.105f), amberMat, fixtureRoot);
            // Dedicated label printer: pedestal touches the bench, printer body sits
            // on the pedestal, and the label-stock roll rests on the printer housing.
            CreateCellBox(cell, "Label printer mounting pedestal", new Vector3(-.35f,1.10f,-.40f),
                new Vector3(.12f,.24f,.12f), dark, fixtureRoot);
            CreateCellBox(cell, "Label printer housing", new Vector3(-.35f,1.34f,-.40f),
                new Vector3(.34f,.24f,.24f), inspectMat, fixtureRoot);
            CreateCellBox(cell, "Label printer output slot", new Vector3(-.35f,1.22f,-.27f),
                new Vector3(.24f,.025f,.01f), dark, fixtureRoot);
            CreateCellCylinder(cell, "Label stock roll mounted on printer",
                new Vector3(-.35f,1.515f,-.40f), new Vector3(.065f,.055f,.065f), lightMat, fixtureRoot);

            // Raised source and A-restock stands are supported all the way to the slab.
            // Remove the obsolete single scissor prop (handled in marker cleanup) and use
            // four grounded legs per stand so there is no visible unsupported gap.
            foreach (float standX in new float[] { -1.35f, 1.35f })
            {
                foreach (float dx in new float[] { -.34f, .34f })
                foreach (float dz in new float[] { -.34f, .34f })
                {
                    CreateCellBox(cell, "Returns lift stand support leg",
                        new Vector3(standX + dx, .355f, dz),
                        new Vector3(.065f, .71f, .065f), inspectMat, fixtureRoot);
                    CreateCellBox(cell, "Returns lift stand anchor foot",
                        new Vector3(standX + dx, .025f, dz),
                        new Vector3(.14f, .05f, .14f), dark, fixtureRoot);
                }
            }

            // Grade B/C trays stand on a raised side return rack. Their dimensions and
            // scale preserve the same 4 x 3 SKU slot grid as the restock tote (grade A).
            foreach (int grade in new int[] { 1, 2 })
            {
                float z = grade == 1 ? .72f : -.72f;
                Material trayMaterial = grade == 1 ? amberMat : redMat;
                string trayName = grade == 1 ? "REFURBISHMENT_BIN" : "QUARANTINE_BIN";
                string gradeLabel = grade == 1 ? "B" : "C";

                CreateCellBox(cell, trayName + " sorting shelf", new Vector3(1.35f,1.02f,z),
                    new Vector3(.82f,.08f,.70f), dark, fixtureRoot);
                foreach (float dx in new float[] { -.34f, .34f })
                foreach (float dz in new float[] { -.28f, .28f })
                {
                    CreateCellBox(cell, trayName + " shelf support", new Vector3(1.35f+dx,.52f,z+dz),
                        new Vector3(.055f,1.0f,.055f), inspectMat, fixtureRoot);
                    CreateCellBox(cell, trayName + " anchor foot", new Vector3(1.35f+dx,.025f,z+dz),
                        new Vector3(.12f,.05f,.12f), dark, fixtureRoot);
                }

                GameObject bin = new GameObject(trayName);
                Undo.RegisterCreatedObjectUndo(bin, "Create returns disposition bin " + gradeLabel);
                bin.transform.SetParent(cell, false);
                bin.transform.localPosition = new Vector3(1.35f,1.06f,z);
                bin.transform.localScale = new Vector3(.78f,.5f,.78f);
                BoxCollider binFloor = bin.AddComponent<BoxCollider>();
                binFloor.center = new Vector3(0f,-.04f,0f);
                binFloor.size = new Vector3(.90f,.08f,.77f);

                CreateChildBox(bin.transform, trayName + " open floor", new Vector3(0f,-.04f,0f),
                    new Vector3(.90f,.08f,.77f), trayMaterial);
                CreateChildBox(bin.transform, trayName + " front wall", new Vector3(0f,.24f,-.365f),
                    new Vector3(.90f,.48f,.04f), trayMaterial);
                CreateChildBox(bin.transform, trayName + " rear wall", new Vector3(0f,.24f,.365f),
                    new Vector3(.90f,.48f,.04f), trayMaterial);
                CreateChildBox(bin.transform, trayName + " left wall", new Vector3(-.43f,.24f,0f),
                    new Vector3(.04f,.48f,.73f), trayMaterial);
                CreateChildBox(bin.transform, trayName + " right wall", new Vector3(.43f,.24f,0f),
                    new Vector3(.04f,.48f,.73f), trayMaterial);
                CreateCellLabel(cell, fixtureRoot, "GRADE " + gradeLabel,
                    new Vector3(1.35f,1.18f,z-.308f), Quaternion.Euler(0f,180f,0f),
                    .10f, Color.white);
            }

            // Numbered physical station plaques and raised directional arrows make the
            // manual workflow readable from the operator position without a tutorial panel.
            CreateCellLabel(cell, fixtureRoot, "01 SCAN", new Vector3(-.82f,1.35f,-.366f),
                Quaternion.Euler(0f,180f,0f), .045f, Color.white);
            CreateCellLabel(cell, fixtureRoot, "02 INSPECT", new Vector3(0f,1.16f,.24f),
                Quaternion.Euler(0f,180f,0f), .045f, Color.white);
            CreateCellLabel(cell, fixtureRoot, "03 WEIGH", new Vector3(.48f,1.27f,-.465f),
                Quaternion.Euler(0f,180f,0f), .045f, Color.white);
            CreateCellBox(cell, "Disposition stage plaque support", new Vector3(1.02f,1.16f,0f),
                new Vector3(.025f,.36f,.025f), dark, fixtureRoot);
            CreateCellLabel(cell, fixtureRoot, "04 GRADE", new Vector3(1.02f,1.35f,-.018f),
                Quaternion.Euler(0f,180f,0f), .045f, Color.white);
            CreateCellBox(cell, "Sealing stage plaque support", new Vector3(.82f,1.18f,-.42f),
                new Vector3(.025f,.36f,.025f), dark, fixtureRoot);
            CreateCellLabel(cell, fixtureRoot, "05 SEAL", new Vector3(.82f,1.38f,-.42f),
                Quaternion.Euler(0f,180f,0f), .045f, Color.white);

            // Inlaid arrows on the clear front strip of the bench show the process
            // direction. They are flat, collider-free visual markings, not floating props.
            CreateCellArrow(cell, fixtureRoot, "01 to 02", new Vector3(-.57f,.983f,.34f),
                new Vector3(-.20f,.983f,.34f), processBlue);
            CreateCellArrow(cell, fixtureRoot, "02 to 03", new Vector3(.18f,.983f,.34f),
                new Vector3(.34f,.983f,.34f), processBlue);
            CreateCellArrow(cell, fixtureRoot, "03 to 04", new Vector3(.72f,.983f,.34f),
                new Vector3(1.05f,.983f,.34f), processBlue);
            CreateCellArrow(cell, fixtureRoot, "04 to 05", new Vector3(1.08f,.983f,.26f),
                new Vector3(.90f,.983f,-.08f), amberMat);

            // Grade A is the existing order/outfeed tote. Keep its destination marker
            // compact enough to fit the physical plaque and distinguish it from B/C.
            CreateCellLabel(cell, fixtureRoot, "GRADE A / RESTOCK",
                new Vector3(1.35f,1.16f,-.405f), Quaternion.Euler(0f,180f,0f),
                .045f, Color.green);
        }
    }

    static void CreateCellArrow(Transform cell, Transform fixtureRoot, string label,
        Vector3 localStart, Vector3 localEnd, Material material)
    {
        Vector3 delta = localEnd - localStart;
        delta.y = 0f;
        if (delta.sqrMagnitude < .0001f) return;
        Vector3 direction = delta.normalized;
        Vector3 side = Vector3.Cross(Vector3.up, direction).normalized;
        Vector3 tip = localEnd;
        Vector3 basePoint = localEnd - direction * .075f;
        Quaternion rotation = cell.rotation * Quaternion.LookRotation(direction, Vector3.up);

        GameObject shaft = CreateCellBox(cell, "Process arrow " + label + " shaft",
            (localStart + basePoint) * .5f, new Vector3(.025f,.006f,Vector3.Distance(localStart,basePoint)),
            material, fixtureRoot);
        shaft.transform.rotation = rotation;
        GameObject wingA = CreateCellBox(cell, "Process arrow " + label + " left wing",
            (basePoint + tip) * .5f - side * .035f, new Vector3(.025f,.006f,.085f),
            material, fixtureRoot);
        wingA.transform.rotation = cell.rotation * Quaternion.LookRotation(tip - (basePoint - side * .035f), Vector3.up);
        GameObject wingB = CreateCellBox(cell, "Process arrow " + label + " right wing",
            (basePoint + tip) * .5f + side * .035f, new Vector3(.025f,.006f,.085f),
            material, fixtureRoot);
        wingB.transform.rotation = cell.rotation * Quaternion.LookRotation(tip - (basePoint + side * .035f), Vector3.up);

        foreach (GameObject part in new[] { shaft, wingA, wingB })
        {
            Collider c = part.GetComponent<Collider>();
            if (c != null) Object.DestroyImmediate(c);
        }
    }

    static GameObject CreateCellBox(Transform cell, string name, Vector3 localPosition,
        Vector3 localScale, Material material, Transform fixtureRoot)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(fixtureRoot, false);
        g.transform.position = cell.TransformPoint(localPosition);
        g.transform.localScale = localScale;
        if (material != null) g.GetComponent<Renderer>().sharedMaterial = material;
        return g;
    }

    static GameObject CreateCellCylinder(Transform cell, string name, Vector3 localPosition,
        Vector3 localScale, Material material, Transform fixtureRoot)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        g.name = name;
        g.transform.SetParent(fixtureRoot, false);
        g.transform.position = cell.TransformPoint(localPosition);
        g.transform.localScale = localScale;
        if (material != null) g.GetComponent<Renderer>().sharedMaterial = material;
        return g;
    }

    static void CreateCellLabel(Transform cell, Transform fixtureRoot, string value,
        Vector3 localPosition, Quaternion localRotation, float size, Color colour)
    {
        Quaternion worldRotation = cell.rotation * localRotation;
        Vector3 worldPosition = cell.TransformPoint(localPosition);
        float plaqueWidth = Mathf.Clamp(value.Length * size * .72f, .16f, .66f);
        GameObject plaque = GameObject.CreatePrimitive(PrimitiveType.Cube);
        plaque.name = "Mounted equipment plaque - " + value;
        plaque.transform.SetParent(fixtureRoot, false);
        plaque.transform.SetPositionAndRotation(worldPosition, worldRotation);
        plaque.transform.localScale = new Vector3(plaqueWidth, .085f, .012f);
        if (dark != null) plaque.GetComponent<Renderer>().sharedMaterial = dark;
        Collider plaqueCollider = plaque.GetComponent<Collider>();
        if (plaqueCollider != null) Object.DestroyImmediate(plaqueCollider);

        GameObject go = new GameObject("Returns equipment label - " + value);
        go.transform.SetParent(fixtureRoot, false);
        go.transform.SetPositionAndRotation(worldPosition + worldRotation * Vector3.forward * .008f, worldRotation);
        TextMesh text = go.AddComponent<TextMesh>();
        text.text = value;
        text.fontSize = 48;
        text.characterSize = size;
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.color = colour;
    }

    static GameObject CreateChildBox(Transform parent, string name, Vector3 localPosition,
        Vector3 localScale, Material material)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = localPosition;
        g.transform.localScale = localScale;
        if (material != null) g.GetComponent<Renderer>().sharedMaterial = material;
        return g;
    }

    static void ConfigureProductionLine(GameObject factory)
    {
        OCRAProductionLineController line = factory.GetComponentInChildren<OCRAProductionLineController>(true);
        if (line == null)
        {
            GameObject lineObject = new GameObject("OCRA_PRODUCTION_LINE_CONTROLLER");
            Undo.RegisterCreatedObjectUndo(lineObject, "Create OCRA production line controller");
            lineObject.transform.SetParent(factory.transform, false);
            line = Undo.AddComponent<OCRAProductionLineController>(lineObject);
        }

        Undo.RecordObject(line, "Configure conveyor commissioning controls");
        line.autoRunOnPlay = false;
        line.enabled = false; // the old commissioning spawner/UI is not part of the returns task
        line.rollerDegreesPerSecond = 420f;
        line.conveyorSpeed = Mathf.Max(.35f, line.conveyorSpeed);
        line.spawnInterval = Mathf.Max(2.5f, line.spawnInterval);
        EditorUtility.SetDirty(line);
    }

    static void ConfigureDesktopWorkerPreview(GameObject factory)
    {
        Transform rig = FindChild(factory.transform, "XR_ORIGIN_QUEST_FIRST_PERSON");
        if (rig == null) return;
        Camera workerCamera = rig.GetComponentInChildren<Camera>(true);
        if (workerCamera == null)
        {
            Debug.LogError("[OCRA Returns] Desktop preview setup skipped: worker camera is missing.", rig);
            return;
        }

        OCRAFirstPersonWorkerController controller = rig.GetComponent<OCRAFirstPersonWorkerController>();
        if (controller == null)
            controller = Undo.AddComponent<OCRAFirstPersonWorkerController>(rig.gameObject);
        Undo.RecordObject(controller, "Configure desktop returns task worker");
        controller.workerCamera = workerCamera;
        QuestTrackingRig tracking = rig.GetComponent<QuestTrackingRig>();
        if (tracking != null)
        {
            controller.leftTrackedHand = tracking.leftHand;
            controller.rightTrackedHand = tracking.rightHand;
        }
        controller.actionRecorder = Object.FindFirstObjectByType<OCRAActionRecorder>();
        controller.workCycleRecorder = Object.FindFirstObjectByType<OCRAWorkCycleRecorder>();
        EditorUtility.SetDirty(controller);
    }

    static void AddCollisionAuditComponents(GameObject factory)
    {
        // Non-invasive audit markers only; collision configuration remains on original equipment.
        foreach (Transform t in factory.GetComponentsInChildren<Transform>(true))
        {
            if (t == null || !t.name.StartsWith("RETURNS_ITEM_0_65KG")) continue;
            Collider c = t.GetComponent<Collider>();
            Rigidbody rb = t.GetComponent<Rigidbody>();
            if (c == null || rb == null)
                Debug.LogWarning("[OCRA 2026] Returns item missing collider or Rigidbody: " + t.name, t);
            else if (rb.mass > MaxManualLoadKg + .001f)
                Debug.LogWarning("[OCRA 2026] Pick unit exceeds the 5 kg manual-load maximum.", t);
            else if (Mathf.Abs(rb.mass - .65f) > .001f)
                Debug.LogWarning("[OCRA 2026] Returns study item differs from its 0.65 kg modelling mass.", t);
        }
    }

    static GameObject Cube(string name, Vector3 position, Vector3 size, Material material)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(root, false);
        g.transform.position = position;
        g.transform.localScale = size;
        if (material != null) g.GetComponent<Renderer>().sharedMaterial = material;
        return g;
    }

    static void FloorStrip(string name, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(root, false);
        g.transform.position = pos;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = mat;
        Collider c = g.GetComponent<Collider>();
        if (c != null) Object.DestroyImmediate(c);
    }

    static void FloorArrow(string name, Vector3 pos, Vector3 direction, float length, Material mat)
    {
        Vector3 forward = direction.normalized;
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        Vector3 tip = pos + forward * (length * .43f);
        Vector3 baseCentre = pos - forward * (length * .02f);
        Vector3 leftBase = baseCentre - right * .13f;
        Vector3 rightBase = baseCentre + right * .13f;
        FloorSegment(name + " shaft", pos - forward*(length*.20f), pos + forward*(length*.18f), .045f, mat);
        FloorSegment(name + " arrowhead left", leftBase, tip, .045f, mat);
        FloorSegment(name + " arrowhead right", rightBase, tip, .045f, mat);
    }

    static void FloorSegment(string name, Vector3 a, Vector3 b, float width, Material mat)
    {
        Vector3 delta = b - a;
        if (delta.sqrMagnitude < .0001f) return;
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(root, false);
        g.transform.position = (a + b) * .5f;
        g.transform.rotation = Quaternion.LookRotation(delta.normalized, Vector3.up);
        g.transform.localScale = new Vector3(width,.012f,delta.magnitude);
        if (mat != null) g.GetComponent<Renderer>().sharedMaterial = mat;
        Collider collider = g.GetComponent<Collider>();
        if (collider != null) Object.DestroyImmediate(collider);
    }

    static void Text(string name, Vector3 p, string value, float size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.position = p;
        TextMesh tm = go.AddComponent<TextMesh>();
        tm.text = value;
        tm.fontSize = 42;
        tm.characterSize = size;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = Color.white;
        go.transform.rotation = Quaternion.Euler(0f,180f,0f);
    }

    static GameObject Cylinder(string name, Vector3 position, Vector3 size, Material mat)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        g.name = name;
        g.transform.SetParent(root, false);
        g.transform.position = position;
        g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = mat;
        Collider collider = g.GetComponent<Collider>();
        if (collider != null) Object.DestroyImmediate(collider);
        return g;
    }

    static Transform FindChild(Transform parent, string name)
    {
        foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    static Transform FindNearestNamedChild(Transform parent, string name, float x, float maximumDistance)
    {
        Transform best = null;
        float bestDistance = maximumDistance;
        foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
        {
            if (t == null || t.name != name) continue;
            float distance = Mathf.Abs(t.position.x - x);
            if (distance <= bestDistance)
            {
                best = t;
                bestDistance = distance;
            }
        }
        return best;
    }
}
#endif