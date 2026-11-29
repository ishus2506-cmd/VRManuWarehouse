using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Desktop commissioning controller for the preliminary OCRA packaging line.
/// Moves cartons along the visible conveyor centreline and branches rejects after
/// the X-ray inspection point. This is a workflow demonstrator, not an X-ray model
/// or a safety-rated PLC/controller.
/// </summary>
public class OCRAProductionLineController : MonoBehaviour
{
    [Header("Commissioning")]
    [Min(0.05f)] public float conveyorSpeed = 0.65f;
    [Min(0.1f)] public float cartonLength = 0.42f;
    [Min(0.1f)] public float spawnInterval = 2.5f;
    [Min(0f)] public float rollerDegreesPerSecond = 420f;
    [Min(0.005f)] public float rollerRadiusMeters = 0.0375f;
    [Min(0.5f)] public float operatorFeedSpeed = 1.25f;
    public bool autoRunOnPlay = false;
    public bool continuousAutoFeed = false;

    [Header("Conveyor datum")]
    public float productCentreY = 1.02f; // 0.845 m belt top + half of 0.35 m carton
    public Vector3 startPoint = new Vector3(5.35f, 1.02f, 3.0f);
    public Vector3 operatorFeedPoint = new Vector3(5.35f, 1.02f, 3.0f);
    public Vector3 xrayPoint = new Vector3(11f, 1.02f, 6.1f);
    public Vector3 rejectPoint = new Vector3(15.55f, 1.02f, 7.55f);
    public Vector3 acceptedPoint = new Vector3(15.55f, 1.02f, 6.1f);

    [Header("Runtime status")]
    public bool lineRunning;
    public bool emergencyStopped;
    public int acceptedCount;
    public int rejectedCount;
    public int inTransitCount;

    class Carton
    {
        public GameObject go;
        public List<Vector3> route;
        public int next;
        public bool reject;
        public bool inspected;
    }

    readonly List<Carton> cartons = new List<Carton>();
    readonly List<Transform> conveyorRollers = new List<Transform>();
    Material cartonMaterial;
    Material passMaterial;
    Material rejectMaterial;
    float nextAutoSpawn;
    Transform controlsRoot;
    Camera controlsCamera;
    Renderer runningLamp, stoppedLamp, emergencyLamp;
    Material lampGreen, lampAmber, lampRed, lampOff;

    void Start()
    {
        cartonMaterial = MakeMaterial("Runtime corrugated carton", new Color(0.55f, 0.34f, 0.18f));
        passMaterial = MakeMaterial("Runtime accepted status", new Color(0.10f, 0.55f, 0.20f));
        rejectMaterial = MakeMaterial("Runtime rejected status", new Color(0.78f, 0.08f, 0.06f));
        // The operator starts each batch from the physical panel. Do not silently
        // begin a remote feed or leave a 3-second gap before the first carton.
        lineRunning = false;
        nextAutoSpawn = Time.time;

        // Derive roller angular speed from the same linear speed used by the carton
        // path. The attached scene's cylindrical rollers have a 37.5 mm radius.
        rollerDegreesPerSecond =
            operatorFeedSpeed / Mathf.Max(0.005f, rollerRadiusMeters) * Mathf.Rad2Deg;

        CacheConveyorRollers();
        SuppressWarehouseText();
        BuildPhysicalOperatorPanel();
        RefreshStatusLamps();
    }

    Material MakeMaterial(string n, Color c)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material m = new Material(shader); m.name = n; m.color = c; return m;
    }

    void Update()
    {
        HandlePhysicalPanelInput();
        RefreshStatusLamps();

        // The scene contains real mesh rollers, not just a moving carton path.
        // Spin the actual roller cylinders whenever the line is enabled.
        if (lineRunning && !emergencyStopped)
        {
            float rollerStep = rollerDegreesPerSecond * Time.deltaTime;
            for (int i = 0; i < conveyorRollers.Count; i++)
            {
                Transform roller = conveyorRollers[i];
                if (roller != null && roller.gameObject.activeInHierarchy)
                    roller.Rotate(Vector3.up, -rollerStep, Space.Self);
            }
        }

        if (continuousAutoFeed && lineRunning && !emergencyStopped && Time.time >= nextAutoSpawn)
        {
            SpawnCarton(false, false);
            nextAutoSpawn = Time.time + spawnInterval;
        }

        float step = operatorFeedSpeed * Time.deltaTime;
        for (int i = cartons.Count - 1; i >= 0; i--)
        {
            Carton c = cartons[i];
            if (c.go == null) { cartons.RemoveAt(i); continue; }
            if (!lineRunning || emergencyStopped) continue;
            if (c.next >= c.route.Count) continue;

            Vector3 target = c.route[c.next];
            c.go.transform.position = Vector3.MoveTowards(c.go.transform.position, target, step);
            Vector3 flat = target - c.go.transform.position; flat.y = 0f;
            if (flat.sqrMagnitude > 0.0001f)
                c.go.transform.rotation = Quaternion.Slerp(c.go.transform.rotation,
                    Quaternion.LookRotation(flat.normalized, Vector3.up), Time.deltaTime * 8f);

            if (Vector3.Distance(c.go.transform.position, target) < 0.025f)
            {
                c.next++;
                // The X-ray point is an inspection decision checkpoint. The result is
                // explicitly selected by the commissioning operator, never fabricated.
                if (!c.inspected && Vector3.Distance(target, xrayPoint) < 0.05f)
                {
                    c.inspected = true;
                    c.go.GetComponent<Renderer>().material = c.reject ? rejectMaterial : passMaterial;
                }
                if (c.next >= c.route.Count)
                {
                    if (c.reject) rejectedCount++; else acceptedCount++;
                }
            }
        }
        inTransitCount = 0;
        foreach (Carton c in cartons) if (c.next < c.route.Count) inTransitCount++;
    }

    public void StartLine()
    {
        if (emergencyStopped) return;
        bool wasStopped = !lineRunning;
        lineRunning = true;
        nextAutoSpawn = Time.time + spawnInterval;

        // The first carton is launched from the operator's local conveyor hand-off
        // immediately. No timer wait and no journey from a remote inbound dock.
        if (wasStopped && !HasCartonOnOperatorFeed())
            SpawnCarton(false, true);
    }

    public void StopLine() { lineRunning = false; }
    public void TriggerEmergencyStop() { emergencyStopped = true; lineRunning = false; }
    public void ResetEmergencyStop() { emergencyStopped = false; lineRunning = false; }

    public void SpawnAccepted()
    {
        if (emergencyStopped) return;
        lineRunning = true;
        SpawnCarton(false, true);
    }

    public void SpawnRejected()
    {
        if (emergencyStopped) return;
        lineRunning = true;
        SpawnCarton(true, true);
    }

    bool HasCartonOnOperatorFeed()
    {
        foreach (Carton carton in cartons)
        {
            if (carton.go == null || carton.next >= carton.route.Count) continue;
            if (Vector3.Distance(carton.go.transform.position, operatorFeedPoint) < 0.8f)
                return true;
        }
        return false;
    }

    void SpawnCarton(bool reject, bool fromOperatorFeed)
    {
        // Items enter beside the manual consolidation cell and travel immediately
        // along the existing pack-feed conveyor to inspection, then pass/reject outfeed.
        Vector3 origin = fromOperatorFeed ? operatorFeedPoint : startPoint;
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = reject ? "Commissioning carton - REJECT route" : "Commissioning carton - PASS route";
        go.transform.position = origin;
        go.transform.localScale = new Vector3(cartonLength, 0.35f, 0.34f);
        go.GetComponent<Renderer>().sharedMaterial = cartonMaterial;
        go.GetComponent<Collider>().isTrigger = true;

        var route = new List<Vector3>();
        if (fromOperatorFeed)
        {
            route.Add(new Vector3(9f, productCentreY, 3f));
            route.Add(new Vector3(9f, productCentreY, 6.1f));
        }
        else
        {
            route.Add(new Vector3(-3f, productCentreY, -2.5f));
            route.Add(new Vector3(-3f, productCentreY, 3f));
            route.Add(new Vector3(9f, productCentreY, 3f));
            route.Add(new Vector3(9f, productCentreY, 6.1f));
        }

        route.Add(xrayPoint);
        route.Add(new Vector3(14.5f, productCentreY, 6.1f));
        if (reject)
        {
            route.Add(new Vector3(15.5f, productCentreY, 7.5f));
            route.Add(rejectPoint);
        }
        else
        {
            route.Add(acceptedPoint);
        }
        cartons.Add(new Carton { go = go, route = route, next = 0, reject = reject });
    }



    // Remove the scene's TextMesh overlays and world-space instructional labels.
    // Keep all geometry, hazard volumes, machinery, and assessment scripts untouched.
    void CacheConveyorRollers()
    {
        conveyorRollers.Clear();
        Transform[] all = FindObjectsByType<Transform>(FindObjectsSortMode.None);
        foreach (Transform candidate in all)
        {
            if (candidate == null || candidate == transform) continue;
            // This scene names the cylindrical belt elements "… steel roller".
            // Bearings, guards, legs, and structural supports are deliberately excluded.
            if (candidate.name.ToLowerInvariant().EndsWith("steel roller"))
                conveyorRollers.Add(candidate);
        }
    }

    void SuppressWarehouseText()
    {
        // Remove only the added sequence boards/process-marker assemblies. Keep
        // structural guarding, worker route markings, equipment and stack lights.
        Transform[] sceneObjects = FindObjectsByType<Transform>(FindObjectsSortMode.None);
        foreach (Transform sceneObject in sceneObjects)
        {
            if (sceneObject == null) continue;
            string objectName = sceneObject.name;
            if (objectName.StartsWith("Process marker ") ||
                objectName.StartsWith("Process sequence ") ||
                objectName.StartsWith("Process board "))
            {
                sceneObject.gameObject.SetActive(false);
            }
        }

        // Hide all remaining world-space wording (e.g. dock and safety captions).
        foreach (TextMesh label in FindObjectsByType<TextMesh>(FindObjectsSortMode.None))
        {
            if (label == null) continue;
            MeshRenderer textRenderer = label.GetComponent<MeshRenderer>();
            if (textRenderer != null) textRenderer.enabled = false;
        }
    }

    // A compact, text-free 3D operator station. Its controls are physical colliders,
    // so left-click activates equipment without taking control of worker look.
    void BuildPhysicalOperatorPanel()
    {
        if (controlsRoot != null) return;

        OCRAFirstPersonWorkerController worker = FindFirstObjectByType<OCRAFirstPersonWorkerController>();
        controlsCamera = Camera.main != null ? Camera.main : (worker != null ? worker.workerCamera : null);

        controlsRoot = new GameObject("PHYSICAL_OPERATOR_CONTROL_STATION").transform;

        // The panel is fixed beside the manual packing-cell outfeed, not floating
        // in front of the camera. Buttons control the nearby conveyor hand-off.
        controlsRoot.position = new Vector3(5.85f, 1.22f, 1.88f);
        controlsRoot.rotation = Quaternion.identity;

        Material panelMat = MakeMaterial("Operator panel graphite", new Color(.12f, .15f, .17f));
        Material startMat = MakeMaterial("Operator green pushbutton", new Color(.06f, .72f, .18f));
        Material stopMat = MakeMaterial("Operator amber pushbutton", new Color(.95f, .56f, .04f));
        Material emergencyMat = MakeMaterial("Operator red mushroom button", new Color(.82f, .035f, .025f));
        Material resetMat = MakeMaterial("Operator blue pushbutton", new Color(.035f, .24f, .82f));
        Material acceptMat = MakeMaterial("Operator accepted stream button", new Color(.08f, .52f, .20f));
        Material rejectMat = MakeMaterial("Operator rejected stream button", new Color(.72f, .06f, .035f));

        lampGreen = MakeMaterial("Stack light running green", new Color(.035f, .24f, .055f));
        lampAmber = MakeMaterial("Stack light stopped amber", new Color(.24f, .12f, .015f));
        lampRed = MakeMaterial("Stack light emergency red", new Color(.24f, .012f, .008f));
        lampOff = MakeMaterial("Stack light inactive", new Color(.035f, .04f, .045f));

        MakePanelPart("Operator panel backplate", new Vector3(0f, 0f, 0f), new Vector3(1.30f, .88f, .10f), panelMat);
        MakePanelPart("Operator panel pedestal", new Vector3(0f, -.76f, .02f), new Vector3(.10f, .68f, .12f), panelMat);
        MakePanelPart("Operator panel floor base", new Vector3(0f, -1.12f, .02f), new Vector3(.55f, .07f, .42f), panelMat);

        MakePhysicalButton("OCRA_BUTTON_START", new Vector3(-.42f, .22f, -.09f), startMat, .16f);
        MakePhysicalButton("OCRA_BUTTON_STOP", new Vector3(0f, .22f, -.09f), stopMat, .16f);
        MakePhysicalButton("OCRA_BUTTON_ESTOP", new Vector3(.43f, .22f, -.10f), emergencyMat, .21f);
        MakePhysicalButton("OCRA_BUTTON_RESET", new Vector3(-.42f, -.22f, -.09f), resetMat, .14f);
        MakePhysicalButton("OCRA_BUTTON_ACCEPT", new Vector3(0f, -.22f, -.09f), acceptMat, .14f);
        MakePhysicalButton("OCRA_BUTTON_REJECT", new Vector3(.42f, -.22f, -.09f), rejectMat, .14f);

        MakePanelPart("Status tower stem", new Vector3(.80f, .02f, .02f), new Vector3(.055f, .56f, .055f), panelMat);
        runningLamp = MakeLamp("Status running lamp", new Vector3(.80f, .25f, -.045f));
        stoppedLamp = MakeLamp("Status stopped lamp", new Vector3(.80f, .02f, -.045f));
        emergencyLamp = MakeLamp("Status emergency lamp", new Vector3(.80f, -.21f, -.045f));
    }

    GameObject MakePanelPart(string name, Vector3 localPosition, Vector3 scale, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = name;
        part.transform.SetParent(controlsRoot, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = scale;
        Renderer renderer = part.GetComponent<Renderer>();
        if (renderer != null) renderer.sharedMaterial = material;
        Collider collider = part.GetComponent<Collider>();
        if (collider != null) collider.enabled = false;
        return part;
    }

    void MakePhysicalButton(string name, Vector3 localPosition, Material material, float diameter)
    {
        GameObject button = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        button.name = name;
        button.transform.SetParent(controlsRoot, false);
        button.transform.localPosition = localPosition;
        button.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        button.transform.localScale = new Vector3(diameter, .055f, diameter);
        Renderer renderer = button.GetComponent<Renderer>();
        if (renderer != null) renderer.sharedMaterial = material;
        // The cylinder collider intentionally remains enabled for physical pointer selection.
    }

    Renderer MakeLamp(string name, Vector3 localPosition)
    {
        GameObject lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        lamp.name = name;
        lamp.transform.SetParent(controlsRoot, false);
        lamp.transform.localPosition = localPosition;
        lamp.transform.localScale = Vector3.one * .13f;
        Collider collider = lamp.GetComponent<Collider>();
        if (collider != null) collider.enabled = false;
        Renderer renderer = lamp.GetComponent<Renderer>();
        if (renderer != null) renderer.sharedMaterial = lampOff;
        return renderer;
    }

    void RefreshStatusLamps()
    {
        if (runningLamp == null || stoppedLamp == null || emergencyLamp == null) return;
        runningLamp.sharedMaterial = lineRunning && !emergencyStopped ? lampGreen : lampOff;
        stoppedLamp.sharedMaterial = !lineRunning && !emergencyStopped ? lampAmber : lampOff;
        emergencyLamp.sharedMaterial = emergencyStopped ? lampRed : lampOff;
    }

    void HandlePhysicalPanelInput()
    {
        // Keyboard fallback keeps commissioning controls operable even if the pointer
        // is not over the physical panel. No screen overlay or written UI is created.
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            // Letter/number controls work on compact Mac keyboards without requiring
            // function-layer keys. The colored physical buttons remain available too.
            if (keyboard.pKey.wasPressedThisFrame)
            {
                if (lineRunning) StopLine(); else StartLine();
            }
            if (keyboard.digit1Key.wasPressedThisFrame) SpawnAccepted();
            if (keyboard.digit2Key.wasPressedThisFrame) SpawnRejected();
            if (keyboard.oKey.wasPressedThisFrame) TriggerEmergencyStop();
            if (keyboard.lKey.wasPressedThisFrame) ResetEmergencyStop();

            // Function-key aliases for full-size desktop keyboards.
            if (keyboard.f5Key.wasPressedThisFrame)
            {
                if (lineRunning) StopLine(); else StartLine();
            }
            if (keyboard.f6Key.wasPressedThisFrame) SpawnAccepted();
            if (keyboard.f7Key.wasPressedThisFrame) SpawnRejected();
            if (keyboard.f8Key.wasPressedThisFrame) TriggerEmergencyStop();
            if (keyboard.f9Key.wasPressedThisFrame) ResetEmergencyStop();
        }

        Mouse mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return;

        if (controlsCamera == null)
        {
            OCRAFirstPersonWorkerController worker = FindFirstObjectByType<OCRAFirstPersonWorkerController>();
            controlsCamera = Camera.main != null ? Camera.main : (worker != null ? worker.workerCamera : null);
        }
        if (controlsCamera == null) return;

        Ray ray = controlsCamera.ScreenPointToRay(mouse.position.ReadValue());
        if (!Physics.Raycast(ray, out RaycastHit hit, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return;

        switch (hit.collider.gameObject.name)
        {
            case "OCRA_BUTTON_START": StartLine(); break;
            case "OCRA_BUTTON_STOP": StopLine(); break;
            case "OCRA_BUTTON_ESTOP": TriggerEmergencyStop(); break;
            case "OCRA_BUTTON_RESET": ResetEmergencyStop(); break;
            case "OCRA_BUTTON_ACCEPT": SpawnAccepted(); break;
            case "OCRA_BUTTON_REJECT": SpawnRejected(); break;
            default: return;
        }

        // Short tactile-looking travel feedback; no popup, text, or HUD is shown.
        Vector3 scale = hit.collider.transform.localScale;
        hit.collider.transform.localScale = new Vector3(scale.x, .035f, scale.z);
    }
}
