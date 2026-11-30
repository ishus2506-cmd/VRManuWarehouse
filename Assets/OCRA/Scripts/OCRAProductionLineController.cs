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
    [Min(1f)] public float rollerDegreesPerSecond = 420f;
    public bool autoRunOnPlay = false;

    [Header("Conveyor datum")]
    public float productCentreY = 1.02f; // 0.845 m belt top + half of 0.35 m carton
    public Vector3 startPoint = new Vector3(-12f, 1.02f, -2.5f);
    public Vector3 xrayPoint = new Vector3(11f, 1.02f, 6.1f);
    public Vector3 rejectPoint = new Vector3(15.55f, 1.02f, 7.55f);
    public Vector3 acceptedPoint = new Vector3(15.55f, 1.02f, 6.1f);

    [Header("Runtime status")]
    public bool lineRunning;
    public bool emergencyStopped;
    public int acceptedCount;
    public int rejectedCount;
    public int inTransitCount;

    class ConveyorRoller
    {
        public Transform transform;
        public Quaternion baseLocalRotation;
    }

    class Carton
    {
        public GameObject go;
        public List<Vector3> route;
        public int next;
        public bool reject;
        public bool inspected;
    }

    readonly List<Carton> cartons = new List<Carton>();
    readonly List<ConveyorRoller> conveyorRollers = new List<ConveyorRoller>();
    float rollerPhase;
    Material cartonMaterial;
    Material passMaterial;
    Material rejectMaterial;
    float nextAutoSpawn;
    GUIStyle panelStyle, headingStyle, bodyStyle;

    void Start()
    {
        cartonMaterial = MakeMaterial("Runtime corrugated carton", new Color(0.55f, 0.34f, 0.18f));
        passMaterial = MakeMaterial("Runtime accepted status", new Color(0.10f, 0.55f, 0.20f));
        rejectMaterial = MakeMaterial("Runtime rejected status", new Color(0.78f, 0.08f, 0.06f));
        CacheConveyorRollers();
        lineRunning = autoRunOnPlay && !emergencyStopped;
        nextAutoSpawn = Time.time + spawnInterval;
    }

    Material MakeMaterial(string n, Color c)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material m = new Material(shader); m.name = n; m.color = c; return m;
    }

    void CacheConveyorRollers()
    {
        conveyorRollers.Clear();
        GameObject factory = GameObject.Find("FACTORY_01_PRODUCTION_AND_PACKING");
        Transform searchRoot = factory != null ? factory.transform : transform.root;

        foreach (Transform candidate in searchRoot.GetComponentsInChildren<Transform>(true))
        {
            if (candidate == null || !candidate.gameObject.activeInHierarchy) continue;
            string objectName = candidate.name.ToLowerInvariant();
            // Bearings and decorative guards stay static; only actual steel rollers
            // and powered end drums rotate around their own axles.
            if (!objectName.Contains("steel roller") && !objectName.Contains("end drum"))
                continue;

            conveyorRollers.Add(new ConveyorRoller
            {
                transform = candidate,
                baseLocalRotation = candidate.localRotation
            });
        }

        if (conveyorRollers.Count == 0)
            Debug.LogWarning("[OCRA Line] No conveyor steel rollers or end drums were found to animate.", this);
        else
            Debug.Log("[OCRA Line] Conveyor animation connected to " + conveyorRollers.Count + " rollers / drums.", this);
    }

    void AnimateConveyorRollers()
    {
        rollerPhase = Mathf.Repeat(rollerPhase + rollerDegreesPerSecond * Time.deltaTime, 360f);
        Quaternion spin = Quaternion.AngleAxis(rollerPhase, Vector3.up);
        for (int i = 0; i < conveyorRollers.Count; i++)
        {
            ConveyorRoller roller = conveyorRollers[i];
            if (roller.transform == null) continue;
            roller.transform.localRotation = roller.baseLocalRotation * spin;
        }
    }

    void Update()
    {
        HandleKeyboardControls();
        bool running = lineRunning && !emergencyStopped;
        if (running)
            AnimateConveyorRollers();

        if (running && Time.time >= nextAutoSpawn)
        {
            SpawnCarton(false);
            nextAutoSpawn = Time.time + spawnInterval;
        }

        float step = conveyorSpeed * Time.deltaTime;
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

    void HandleKeyboardControls()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (keyboard.pKey.wasPressedThisFrame || keyboard.f5Key.wasPressedThisFrame)
        {
            if (lineRunning) StopLine();
            else StartLine();
        }
        if (keyboard.oKey.wasPressedThisFrame || keyboard.f8Key.wasPressedThisFrame)
            TriggerEmergencyStop();
        if (keyboard.lKey.wasPressedThisFrame || keyboard.f9Key.wasPressedThisFrame)
            ResetEmergencyStop();
        if (keyboard.f10Key.wasPressedThisFrame && !emergencyStopped)
            SpawnAccepted();
    }

    public void StartLine()
    {
        if (emergencyStopped) return;
        lineRunning = true;
        nextAutoSpawn = Time.time + spawnInterval;
    }

    public void StopLine() { lineRunning = false; }
    public void TriggerEmergencyStop() { emergencyStopped = true; lineRunning = false; }
    public void ResetEmergencyStop() { emergencyStopped = false; lineRunning = false; }

    public void SpawnAccepted() { SpawnCarton(false); }
    public void SpawnRejected() { SpawnCarton(true); }

    void SpawnCarton(bool reject)
    {
        // Existing conveyors: inbound (-12,-2.5) -> transfer (-3,3) -> pack feed
        // (9,3) -> merge (9,6.1) -> X-ray (11,6.1) -> reject/pass endpoint.
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = reject ? "Commissioning carton - REJECT route" : "Commissioning carton - PASS route";
        go.transform.position = startPoint;
        go.transform.localScale = new Vector3(cartonLength, 0.35f, 0.34f);
        go.GetComponent<Renderer>().sharedMaterial = cartonMaterial;
        go.GetComponent<Collider>().isTrigger = true;

        var route = new List<Vector3>
        {
            new Vector3(-3f, productCentreY, -2.5f),
            new Vector3(-3f, productCentreY, 3f),
            new Vector3(9f, productCentreY, 3f),
            new Vector3(9f, productCentreY, 6.1f),
            xrayPoint,
            new Vector3(14.5f, productCentreY, 6.1f)
        };
        if (reject)
        {
            route.Add(new Vector3(15.5f, productCentreY, 7.5f)); // spur discharge above open reject tote
            route.Add(rejectPoint); // controlled drop into the tote
        }
        else route.Add(acceptedPoint); // accepted carton waits at downstream palletising infeed
        cartons.Add(new Carton { go = go, route = route, next = 0, reject = reject });
    }

    void OnGUI()
    {
        if (panelStyle == null)
        {
            panelStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(10, 10, 8, 8) };
            headingStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };
            bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                normal = { textColor = Color.white }
            };
        }

        GUILayout.BeginArea(new Rect(12, 12, 260, 190), panelStyle);
        GUILayout.Label("CONVEYOR", headingStyle);
        GUILayout.Label(emergencyStopped ? "EMERGENCY STOP" :
            (lineRunning ? "RUNNING" : "STOPPED"), bodyStyle);
        GUILayout.Label("In transit: " + inTransitCount +
            "   Accepted: " + acceptedCount + "   Rejected: " + rejectedCount, bodyStyle);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("START", GUILayout.Height(27))) StartLine();
        if (GUILayout.Button("STOP", GUILayout.Height(27))) StopLine();
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("E-STOP", GUILayout.Height(27))) TriggerEmergencyStop();
        if (GUILayout.Button("RESET", GUILayout.Height(27))) ResetEmergencyStop();
        GUILayout.EndHorizontal();

        GUILayout.Label("P: run / stop   O: E-stop   L: reset   F10: test carton", bodyStyle);
        GUILayout.EndArea();
    }

}
