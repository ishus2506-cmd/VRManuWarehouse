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
    [Min(0.5f)] public float operatorFeedSpeed = 0.45f;
    [Min(2)] public int itemsPerConsolidatedOrder = 2;


    [Header("Conveyor datum")]
    public float productCentreY = 1.02f; // 0.845 m belt top + half of 0.35 m carton
    public Vector3 startPoint = new Vector3(5.35f, 1.02f, 3.0f);
    public Vector3 operatorFeedPoint = new Vector3(5.65f, 1.02f, 1.60f);
    public Vector3 xrayPoint = new Vector3(11f, 1.02f, 6.1f);
    public Vector3 rejectPoint = new Vector3(15.55f, 1.02f, 7.55f);
    public Vector3 acceptedPoint = new Vector3(15.55f, 1.02f, 6.1f);
    public Vector3 reworkPoint = new Vector3(15.55f, .905f, 4.85f);

    [Header("Runtime status")]
    public bool lineRunning;
    public bool emergencyStopped;
    public int acceptedCount;
    public int rejectedCount;
    public int reworkCount;
    public int inTransitCount;
    public int commissioningTestCount;

    class Carton
    {
        public GameObject go;
        public List<Vector3> route;
        public int next;
        public bool reject;
        public bool inspected;
        public bool commissioningTest;
        public int disposition = -1;
        public bool collisionWarningLogged;
    }

    readonly List<Carton> cartons = new List<Carton>();
    readonly Queue<bool> completedOrderQueue = new Queue<bool>();
    readonly Queue<bool> commissioningTestQueue = new Queue<bool>();
    readonly Dictionary<EntityId, int> workcellOrderCounts = new Dictionary<EntityId, int>();
    readonly Dictionary<EntityId, int> workcellOrderCycles = new Dictionary<EntityId, int>();
    readonly List<Transform> conveyorRollers = new List<Transform>();
    Material cartonMaterial;
    Material returnsProductMaterial;
    Material stainlessMaterialForReturns;
    int returnsProductsCreated;
    const int MaxReturnsProductsPerSession = 24;
    Material passMaterial;
    Material reworkMaterial;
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
        reworkMaterial = MakeMaterial("Runtime rework status", new Color(0.95f, 0.48f, 0.04f));
        rejectMaterial = MakeMaterial("Runtime rejected status", new Color(0.78f, 0.08f, 0.06f));
        // The operator starts each batch from the physical panel. Do not silently
        // begin a remote feed or leave a 3-second gap before the first carton.
        lineRunning = false;
        nextAutoSpawn = Time.time;
        EnsureDesktopWorkerController();
        ConfigureReturnsWorkcell();
        RepairGreenPedestrianSpine();
        RepairWorkcellFixtures();
        RepairInspectionFixtures();
        RepairConveyorBufferTotes();
        RepairAccessGate();

        // Derive roller angular speed from the same linear speed used by the carton
        // path. The attached scene's cylindrical rollers have a 37.5 mm radius.
        rollerDegreesPerSecond =
            operatorFeedSpeed / Mathf.Max(0.005f, rollerRadiusMeters) * Mathf.Rad2Deg;

        CacheConveyorRollers();
        SuppressWarehouseText();
        SuppressCalibrationClutter();
        SeatThinFloorMarkings();
        BuildPhysicalOperatorPanel();
        RefreshStatusLamps();
    }

    void RepairGreenPedestrianSpine()
    {
        // The saved pedestrian spine was centred at z=-12 m, exactly through
        // the structural portal-column row (columns are on z=-12 at 6 m bays).
        // Shift the full-width painted pedestrian strip and its two edge lines
        // 2.5 m into the clear aisle; do not move or delete load-bearing columns.
        GameObject spine = GameObject.Find("MAIN_GREEN_PEDESTRIAN_SPINE");
        if (spine != null)
        {
            Vector3 p = spine.transform.position;
            p.z = -9.5f;
            spine.transform.position = p;
        }
        foreach (Transform item in FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (item == null || item.name != "Walkway edge marking") continue;
            Vector3 p = item.position;
            if (p.z < -11.5f && p.z > -13.5f)
            {
                p.z += 2.5f;
                item.position = p;
            }
        }
    }

    void EnsureDesktopWorkerController()
    {
        // Older saved scenes may predate the builder change that attaches the
        // desktop rehearsal controller. Add it at runtime as well, so the manual
        // consolidation workflow works without destructively rebuilding the scene.
        QuestTrackingRig tracking = FindFirstObjectByType<QuestTrackingRig>();
        if (tracking == null || tracking.head == null) return;

        // Spawn at the open personnel entrance, facing into the packing cell.
        // The old (4,-4) spawn was on the wrong side of the barrier and gave no
        // clear approach to the manual handling station.
        tracking.transform.SetPositionAndRotation(new Vector3(0f, 0f, -3.4f), Quaternion.identity);

        OCRAFirstPersonWorkerController worker =
            FindFirstObjectByType<OCRAFirstPersonWorkerController>();
        if (worker == null)
            worker = tracking.gameObject.AddComponent<OCRAFirstPersonWorkerController>();
        worker.workerCamera = tracking.head.GetComponent<Camera>();
        worker.leftTrackedHand = tracking.leftHand;
        worker.rightTrackedHand = tracking.rightHand;
        worker.actionRecorder = FindFirstObjectByType<OCRAActionRecorder>();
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

        // Real parcels enter only after manual order consolidation. A separate,
        // clearly identified commissioning feed is available to verify the full belt
        // route when no customer order is waiting.
        if (lineRunning && !emergencyStopped &&
            (completedOrderQueue.Count > 0 || commissioningTestQueue.Count > 0) &&
            Time.time >= nextAutoSpawn)
        {
            // Commissioning test cartons use the full visible conveyor route.
            // Real customer parcels are released only after the worker consolidates
            // all SKU lines for that order at the packing cell.
            if (completedOrderQueue.Count > 0)
                SpawnCompletedOrderParcel(completedOrderQueue.Dequeue());
            else
                SpawnConveyorTestCarton(commissioningTestQueue.Dequeue());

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
            Vector3 current = c.go.transform.position;
            Vector3 delta = target - current;
            float remaining = delta.magnitude;
            if (remaining > 0.0005f)
            {
                Vector3 direction = delta / remaining;
                float requestedStep = Mathf.Min(step, remaining);
                Rigidbody movingBody = c.go.GetComponent<Rigidbody>();
                Collider movingCollider = c.go.GetComponent<Collider>();
                float allowedStep = requestedStep;

                // Conveyors may move a parcel, but must never move it through
                // machinery, guards, frames or another parcel. Sweep the actual
                // carton volume before every kinematic belt step.
                if (movingCollider != null)
                {
                    Bounds bounds = movingCollider.bounds;
                    Vector3 halfExtents = Vector3.Max(bounds.extents - Vector3.one * .012f,
                        Vector3.one * .025f);
                    RaycastHit[] hits = Physics.BoxCastAll(bounds.center, halfExtents,
                        direction, c.go.transform.rotation, requestedStep + .002f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    foreach (RaycastHit hit in hits)
                    {
                        Collider obstacle = hit.collider;
                        if (obstacle == null || obstacle.transform == c.go.transform ||
                            obstacle.transform.IsChildOf(c.go.transform) || obstacle.isTrigger)
                            continue;
                        allowedStep = Mathf.Min(allowedStep, Mathf.Max(0f, hit.distance - .012f));
                    }
                }

                if (allowedStep > .0005f)
                {
                    Vector3 nextPosition = current + direction * allowedStep;
                    if (movingBody != null)
                    {
                        movingBody.isKinematic = true;
                        movingBody.detectCollisions = true;
                        movingBody.MovePosition(nextPosition);
                    }
                    else c.go.transform.position = nextPosition;
                    c.collisionWarningLogged = false;
                }
                else if (!c.collisionWarningLogged)
                {
                    c.collisionWarningLogged = true;
                    Debug.LogWarning("[Conveyor] " + c.go.name +
                        " is blocked by a physical obstacle. The carton has stopped instead of passing through it.", c.go);
                }

                Vector3 flat = target - c.go.transform.position; flat.y = 0f;
                if (flat.sqrMagnitude > 0.0001f)
                {
                    Quaternion desiredRotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
                    if (movingBody != null) movingBody.MoveRotation(
                        Quaternion.Slerp(c.go.transform.rotation, desiredRotation, Time.deltaTime * 4f));
                    else c.go.transform.rotation = Quaternion.Slerp(c.go.transform.rotation,
                        desiredRotation, Time.deltaTime * 4f);
                }
            }

            if (Vector3.Distance(c.go.transform.position, target) < 0.025f)
            {
                c.next++;
                // The X-ray point is an inspection decision checkpoint. The result is
                // explicitly selected by the commissioning operator, never fabricated.
                Vector3 targetXZ = new Vector3(target.x,0f,target.z);
                Vector3 xrayXZ = new Vector3(xrayPoint.x,0f,xrayPoint.z);
                if (!c.inspected && Vector3.Distance(targetXZ,xrayXZ) < 0.05f)
                {
                    c.inspected = true;
                    Renderer productRenderer = c.go.GetComponent<Renderer>();
                    if (productRenderer != null)
                    {
                        if (c.disposition == 0) productRenderer.material = passMaterial;
                        else if (c.disposition == 1) productRenderer.material = reworkMaterial;
                        else productRenderer.material = rejectMaterial;
                    }
                }
                if (c.next >= c.route.Count)
                {
                    if (c.commissioningTest)
                        commissioningTestCount++;
                    else if (c.disposition == 0)
                        acceptedCount++;
                    else if (c.disposition == 1)
                        reworkCount++;
                    else if (c.disposition == 2 || c.reject)
                        rejectedCount++;
                    else
                        acceptedCount++;
                }
            }
        }
        inTransitCount = 0;
        foreach (Carton c in cartons) if (c.next < c.route.Count) inTransitCount++;
    }

    public void StartLine()
    {
        if (emergencyStopped) return;
        lineRunning = true;

        // START only runs the belt. It never invents or injects products.
        // Products enter only after the worker completes a returns disposition,
        // or when the operator explicitly requests a commissioning carton.
        nextAutoSpawn = Time.time;
    }

    public void StopLine() { lineRunning = false; }
    public void TriggerEmergencyStop() { emergencyStopped = true; lineRunning = false; }
    public void ResetEmergencyStop() { emergencyStopped = false; lineRunning = false; }

    // Explicit commissioning feed: proves the entire physical conveyor route is
    // moving without pretending that a test carton is a manually consolidated order.
    public void QueueConveyorTestCarton(bool reject = false)
    {
        commissioningTestQueue.Enqueue(reject);
        if (lineRunning && !emergencyStopped && commissioningTestQueue.Count == 1)
            nextAutoSpawn = Time.time;
        Debug.Log("[Conveyor commissioning] Test carton queued. Start the line to run it.", this);
    }

    // Called only after a complete order has been manually consolidated into the
    // output tote. The next available parcel enters the conveyor when the belt runs.
    public void RegisterConsolidatedItem(OCRABox item)
    {
        if (item == null) return;
        Transform workcell = item.transform.parent;
        if (workcell == null) return;

        EntityId key = workcell.GetEntityId();
        int count;
        workcellOrderCounts.TryGetValue(key, out count);
        count++;
        if (count < Mathf.Max(1, itemsPerConsolidatedOrder))
        {
            workcellOrderCounts[key] = count;
            return;
        }

        workcellOrderCounts[key] = 0;
        completedOrderQueue.Enqueue(false);
        if (lineRunning && !emergencyStopped && completedOrderQueue.Count == 1)
            nextAutoSpawn = Time.time;

        // One outbound parcel is released only after every distinct SKU line for
        // this customer order has been transferred into its matching order tote.
        int completedCycle;
        workcellOrderCycles.TryGetValue(key, out completedCycle);
        workcellOrderCycles[key] = completedCycle + 1;
        ReplenishWorkcellInventory(workcell);
    }

    void SpawnConveyorTestCarton(bool reject)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = reject ? "COMMISSIONING_TEST_CARTON_REJECT" : "COMMISSIONING_TEST_CARTON_PASS";
        go.transform.position = startPoint;
        go.transform.localScale = new Vector3(cartonLength, .35f, .34f);
        go.GetComponent<Renderer>().sharedMaterial = cartonMaterial;
        Collider collider = go.GetComponent<Collider>();
        if (collider != null) collider.isTrigger = true;

        // Full upstream-to-outbound route follows the builder's actual conveyor
        // centreline: inbound X run, 90-degree transfer, pack-feed X run,
        // pack merge Z run, X-ray inspection, then accepted/reject discharge.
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
            route.Add(new Vector3(15.5f, productCentreY, 7.5f));
            route.Add(rejectPoint);
        }
        else
        {
            route.Add(acceptedPoint);
        }
        cartons.Add(new Carton
        {
            go = go, route = route, next = 0, reject = reject,
            commissioningTest = true
        });
        Debug.Log("[Conveyor commissioning] Test carton entered the full conveyor route.", this);
    }

    void SpawnCompletedOrderParcel(bool reject)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = reject ? "Completed order parcel - REJECT route" : "Completed order parcel - PASS route";
        go.transform.position = operatorFeedPoint;
        go.transform.localScale = new Vector3(cartonLength, 0.35f, 0.34f);
        go.GetComponent<Renderer>().sharedMaterial = cartonMaterial;
        var collider = go.GetComponent<Collider>();
        if (collider != null) collider.isTrigger = true;

        // The parcel starts at the physical hand-off immediately downstream of the
        // packing cell, then follows the existing guarded conveyor to inspection.
        var route = new List<Vector3>
        {
            new Vector3(5.65f, productCentreY, 3.0f),
            new Vector3(9f, productCentreY, 3f),
            new Vector3(9f, productCentreY, 6.1f),
            xrayPoint,
            new Vector3(14.5f, productCentreY, 6.1f)
        };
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

    void ConfigurePackingWorkcells()
    {
        OCRAWorkCycleRecorder recorder = FindFirstObjectByType<OCRAWorkCycleRecorder>();
        if (recorder != null) recorder.nominalBoxMassKg = 5f;

        // The serialized layout had its two lift platforms/support frames at z=0,
        // while the packing cells and totes are at z=1. Align the platforms with
        // their totes and shift both stands away from the bench edges.
        foreach (Transform sceneObject in FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (sceneObject == null) continue;
            string n = sceneObject.name;
            if (n == "Height adjustable source lift platform")
            {
                sceneObject.position += new Vector3(-.30f, 0f, 1f);
            }
            else if (n == "Height adjustable destination stand")
            {
                sceneObject.position += new Vector3(.30f, 0f, 1f);
            }
            else if (n.StartsWith("Source lift support"))
            {
                sceneObject.position += new Vector3(-.30f, 0f, 1f);
            }
            else if (n.StartsWith("Destination stand support"))
            {
                sceneObject.position += new Vector3(.30f, 0f, 1f);
            }
        }

        ConfigurePackingWorkcell("PACK_CELL_A");
        ConfigurePackingWorkcell("PACK_CELL_B");
        BuildOrderHandoffSpur();
    }

    void BuildOrderHandoffSpur()
    {
        if (GameObject.Find("PACK_CELL_A_ORDER_HANDOFF_SPUR") != null) return;

        GameObject root = new GameObject("PACK_CELL_A_ORDER_HANDOFF_SPUR");
        root.transform.position = Vector3.zero;

        Material frame = MakeMaterial("Order handoff roller frame", new Color(.20f, .24f, .27f));
        Material roller = MakeMaterial("Order handoff stainless rollers", new Color(.62f, .66f, .68f));
        Material dark = MakeMaterial("Order handoff support steel", new Color(.08f, .10f, .12f));

        CreateLinePart(root.transform, "Order handoff roller bed",
            new Vector3(5.65f, .655f, 2.24f), new Vector3(.70f, .08f, 1.60f), frame);

        foreach (int side in new int[] { -1, 1 })
        {
            CreateLinePart(root.transform, "Order handoff side guide",
                new Vector3(5.65f + side * .36f, .93f, 2.24f),
                new Vector3(.055f, .17f, 1.60f), frame);
        }

        // Short rollers bridge the output tote's open rear face to the pack-feed trunk.
        for (int i = 0; i < 6; i++)
        {
            float z = 1.52f + i * .285f;
            GameObject r = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            r.name = "Completed order handoff steel roller";
            r.transform.SetParent(root.transform, false);
            r.transform.localPosition = new Vector3(5.65f, .77f, z);
            r.transform.localRotation = Quaternion.FromToRotation(Vector3.up, Vector3.right);
            r.transform.localScale = new Vector3(.075f, .62f, .075f);
            Renderer rr = r.GetComponent<Renderer>();
            if (rr != null) rr.sharedMaterial = roller;
        }

        foreach (float z in new float[] { 1.68f, 2.18f, 2.68f })
        {
            foreach (int side in new int[] { -1, 1 })
            {
                CreateLinePart(root.transform, "Order handoff support leg",
                    new Vector3(5.65f + side * .27f, .365f, z),
                    new Vector3(.07f, .57f, .07f), dark);
                CreateLinePart(root.transform, "Order handoff anchor foot",
                    new Vector3(5.65f + side * .27f, .045f, z),
                    new Vector3(.18f, .07f, .18f), frame);
            }
        }
    }

    GameObject CreateLinePart(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.position = position;
        part.transform.localScale = scale;
        Renderer renderer = part.GetComponent<Renderer>();
        if (renderer != null) renderer.sharedMaterial = material;
        return part;
    }

    void ConfigurePackingWorkcell(string cellName)
    {
        GameObject cellObject = GameObject.Find(cellName);
        if (cellObject == null) return;
        Transform cell = cellObject.transform;
        Transform sourceTote = FindChildByName(cell, "Infeed tote");
        Transform destinationTote = FindChildByName(cell, "Outfeed tote");
        if (sourceTote == null || destinationTote == null) return;

        BuildOpenTote(sourceTote, "Infeed");
        BuildOpenTote(destinationTote, "Outfeed");

        // The small white face tabs were decorative labels, not grip geometry.
        foreach (Transform child in cell.GetComponentsInChildren<Transform>(true))
        {
            if (child.name.StartsWith("Carton grip label"))
                child.gameObject.SetActive(false);
        }

        OCRABox[] existing = cell.GetComponentsInChildren<OCRABox>(true);
        OCRABox template = existing.Length > 0 ? existing[0] : null;
        if (template == null) return;

        // Remove previously generated runtime stock before creating a two-item batch.
        foreach (OCRABox box in existing)
        {
            if (box != template && box.name.StartsWith("ORDER_ITEM_RUNTIME_"))
                Destroy(box.gameObject);
        }

        // Keep individual cartons visibly separated for reliable hand acquisition.
        // 420 mm centre spacing gives 60 mm clearance across 360 mm cartons
        // and 120 mm clearance across the 300 mm depth.
        float[,] slots = {
            { -.21f, -.19f }, { .21f, -.19f },
            { -.21f, .19f },  { .21f, .19f }
        };
        for (int i = 0; i < itemsPerConsolidatedOrder; i++)
        {
            OCRABox box;
            if (i == 0)
                box = template;
            else
            {
                GameObject clone = Instantiate(template.gameObject, cell, false);
                box = clone.GetComponent<OCRABox>();
                clone.name = "ORDER_ITEM_RUNTIME_" + (i + 1).ToString("00");
            }

            box.transform.SetParent(cell, false);
            box.transform.localScale = new Vector3(.36f, .28f, .30f);
            box.transform.localRotation = Quaternion.identity;
            box.transform.localPosition = new Vector3(
                sourceTote.localPosition.x + slots[i % 4, 0],
                sourceTote.localPosition.y - .22f + .03f + .14f + .006f,
                sourceTote.localPosition.z + slots[i % 4, 1]);
            int cycle;
            workcellOrderCycles.TryGetValue(cell.GetEntityId(), out cycle);
            ConfigureOrderItemIdentity(box, cellName, cycle + 1, i);

            box.availableForPicking = true;
            box.consolidated = false;
            box.held = false;
            box.massKg = 5f;
            Rigidbody body = box.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.mass = 5f;
                body.useGravity = true;
                body.isKinematic = false;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationY | RigidbodyConstraints.FreezeRotationZ;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
        }
        workcellOrderCounts[cell.GetEntityId()] = 0;
        if (!workcellOrderCycles.ContainsKey(cell.GetEntityId()))
            workcellOrderCycles[cell.GetEntityId()] = 0;
    }

    void ConfigureOrderItemIdentity(OCRABox box, string cellName, int cycle, int itemIndex)
    {
        string cellCode = cellName.EndsWith("B") ? "B" : "A";
        box.customerOrderId = "ORD-" + cellCode + "-" + cycle.ToString("000");
        box.orderLineNumber = itemIndex + 1;
        box.skuCode = "SKU-" + cellCode + "-" + (itemIndex + 1).ToString("00");
        box.gameObject.name = "ORDER_" + box.customerOrderId + "_" + box.skuCode;

        // Distinct SKU appearance makes the two order lines visually distinguishable
        // without relying on decorative wall symbols or floating instruction text.
        Renderer itemRenderer = box.GetComponentInChildren<Renderer>();
        if (itemRenderer != null)
        {
            Material itemMaterial = itemRenderer.material;
            itemMaterial.color = itemIndex == 0
                ? new Color(.72f, .48f, .22f)
                : new Color(.24f, .48f, .68f);
        }
    }

    Transform FindChildByName(Transform parent, string childName)
    {
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
            if (child != parent && child.name == childName) return child;
        return null;
    }

    void BuildOpenTote(Transform tote, string role)
    {
        if (FindChildByName(tote, role + " tote open-bin floor") != null) return;

        Renderer sourceRenderer = tote.GetComponent<Renderer>();
        Material toteMaterial = sourceRenderer != null ? sourceRenderer.sharedMaterial : cartonMaterial;
        if (sourceRenderer != null) sourceRenderer.enabled = false;
        Collider originalCollider = tote.GetComponent<Collider>();
        if (originalCollider != null) originalCollider.enabled = false;

        // Dimensions are a modelling adjustment to the existing 780 x 780 mm tote:
        // 900 x 820 mm overall, 60 mm floor/walls, with a 440 mm internal wall height.
        tote.localScale = Vector3.one;
        // Bring the infeed tote 450 mm toward the operator so the carton
        // is inside a natural desktop two-hand reach envelope.
        float x = role == "Infeed" ? -1.20f : 1.65f;
        tote.localPosition = new Vector3(x, .86f, 0f);

        CreateTotePart(tote, role + " tote open-bin floor", new Vector3(0f, -.22f, 0f),
            new Vector3(.90f, .06f, .82f), toteMaterial, true);
        // Both source and destination trays are open at the worker-facing and
        // conveyor-facing ends. Side walls retain the cartons without blocking hands.
        CreateTotePart(tote, role + " tote left wall", new Vector3(-.42f, 0f, 0f),
            new Vector3(.06f, .44f, .82f), toteMaterial, false);
        CreateTotePart(tote, role + " tote right wall", new Vector3(.42f, 0f, 0f),
            new Vector3(.06f, .44f, .82f), toteMaterial, false);
    }

    GameObject CreateTotePart(Transform parent, string name, Vector3 localPosition,
        Vector3 localScale, Material material, bool floor)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localRotation = Quaternion.identity;
        part.transform.localScale = localScale;
        Renderer renderer = part.GetComponent<Renderer>();
        if (renderer != null && material != null) renderer.sharedMaterial = material;
        if (floor)
        {
            Collider collider = part.GetComponent<Collider>();
            if (collider != null) collider.isTrigger = false;
        }
        return part;
    }

    void ReplenishWorkcellInventory(Transform workcell)
    {
        Transform source = FindChildByName(workcell, "Infeed tote");
        if (source == null) return;
        OCRABox[] boxes = workcell.GetComponentsInChildren<OCRABox>(true);
        // Keep individual cartons visibly separated for reliable hand acquisition.
        // 420 mm centre spacing gives 60 mm clearance across 360 mm cartons
        // and 120 mm clearance across the 300 mm depth.
        float[,] slots = {
            { -.21f, -.19f }, { .21f, -.19f },
            { -.21f, .19f },  { .21f, .19f }
        };
        int index = 0;
        foreach (OCRABox box in boxes)
        {
            if (box == null || index >= itemsPerConsolidatedOrder) continue;
            box.transform.SetParent(workcell, false);
            box.transform.localPosition = new Vector3(
                source.localPosition.x + slots[index % 4, 0],
                source.localPosition.y - .22f + .03f + .14f + .006f,
                source.localPosition.z + slots[index % 4, 1]);
            box.transform.localRotation = Quaternion.identity;
            int cycle;
            workcellOrderCycles.TryGetValue(workcell.GetEntityId(), out cycle);
            string cellCode = workcell.name.EndsWith("B") ? "B" : "A";
            ConfigureOrderItemIdentity(box, workcell.name, cycle + 1, index);
            box.availableForPicking = true;
            box.consolidated = false;
            box.held = false;
            Rigidbody body = box.GetComponent<Rigidbody>();
            if (body != null)
            {
                // A carton can arrive here from a kinematic conveyor/inspection
                // state. Switch it to dynamic before writing velocity properties.
                body.isKinematic = false;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.useGravity = true;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            }
            index++;
        }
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
            if (label == null || label.name == "RETURNS_TASK_HUD" ||
                label.name == "RETURNS_PHYSICAL_PROCESS_SIGN_TEXT" ||
                label.name.StartsWith("RETURNS_TOTE_LABEL_")) continue;
            MeshRenderer textRenderer = label.GetComponent<MeshRenderer>();
            if (textRenderer != null) textRenderer.enabled = false;
        }
    }

    // Current manual task: inspect, function-test and disposition returned products.
    // The legacy packing cells are disabled for this experiment; their geometry remains
    // in the saved scene so the layout can be restored without destructive rebuilding.
    void ConfigureReturnsWorkcell()
    {
        DisableObsoleteReturnsFixtures();

        // The saved weighing scale was too far left and physically overlapped
        // the incoming tote. Move it into its own clear work zone between intake
        // and test equipment. Keep its saved height; RepairInspectionFixtures
        // later restores the measured 1.01 m centre / 1.06 m top datum.
        GameObject returnsScale = GameObject.Find("Industrial weighing scale");
        if (returnsScale != null)
        {
            Vector3 scalePosition = returnsScale.transform.position;
            scalePosition.x = -5.0f;
            scalePosition.z = -7.0f;
            returnsScale.transform.position = scalePosition;
        }

        foreach (string legacyCell in new string[] { "PACK_CELL_A", "PACK_CELL_B" })
        {
            GameObject oldCell = GameObject.Find(legacyCell);
            if (oldCell != null) oldCell.SetActive(false);
        }

        OCRAWorkCycleRecorder recorder = FindFirstObjectByType<OCRAWorkCycleRecorder>();
        if (recorder != null)
        {
            recorder.taskId = "Manual_Returns_Inspection_Test_Disposition";
            recorder.condition = "Fixed_Inspection_Workstation";
            recorder.nominalBoxMassKg = 1.2f;
        }

        // Existing inspection bench: top surface is y=0.96 m, work area is kept
        // inside its 3.2 x 1.25 m footprint.
        Material toteBlue = MakeMaterial("Returns tote blue", new Color(.035f,.22f,.39f));
        Material toteGreen = MakeMaterial("Restock tote green", new Color(.05f,.36f,.17f));
        Material toteAmber = MakeMaterial("Rework tote amber", new Color(.88f,.42f,.04f));
        Material toteRed = MakeMaterial("Recycle tote red", new Color(.68f,.06f,.045f));
        // Keep these material references local to this runtime-built station.
        // All fixture and conveyor calls below use these initialized materials.
        Material workSteel = MakeMaterial("Returns inspection stainless", new Color(.58f,.62f,.64f));
        Material darkSteel = MakeMaterial("Returns fixture dark steel", new Color(.12f,.15f,.18f));
        Material stainless = workSteel;
        stainlessMaterialForReturns = workSteel;
        returnsProductMaterial = MakeMaterial("Returned product housing", new Color(.24f,.31f,.37f));
        Material indicatorGreen = MakeMaterial("Functional test pass lamp", new Color(.08f,.8f,.22f));
        Material indicatorRed = MakeMaterial("Functional test fail lamp", new Color(.9f,.05f,.025f));

        // Remove the low legacy task-light frame from the manual reach envelope.
        foreach (string lightPart in new string[] {
            "Inspection task light left foot","Inspection task light right foot",
            "Inspection task light left upright","Inspection task light right upright",
            "Inspection task light crossbar","Inspection task light diffuser"
        })
        {
            GameObject oldLightPart = GameObject.Find(lightPart);
            if (oldLightPart != null) oldLightPart.SetActive(false);
        }

        // Reuse the existing weighing scale as the inspection surface. Remove
        // legacy scanner and reject-bin props that would overlap the new workflow.
        foreach (string obsoletePart in new string[] {
            "Barcode scanner pedestal","Barcode scanner head",
            "Reject tote bottom","Reject tote front wall","Reject tote rear wall",
            "Reject tote left wall","Reject tote right wall"
        })
        {
            GameObject oldPart = GameObject.Find(obsoletePart);
            if (oldPart != null) oldPart.SetActive(false);
        }
        CreateReturnsTote("RETURNS_INCOMING_TOTE", new Vector3(-6.12f,.99f,-7.0f), toteBlue);
        CreateLinePart(transform, "RETURNS_FUNCTION_TEST_BASE",
            new Vector3(-4.45f,1.04f,-7.34f), new Vector3(.42f,.16f,.38f), darkSteel);
        CreateLinePart(transform, "RETURNS_FUNCTION_TEST_CONNECTOR",
            new Vector3(-4.18f,1.17f,-7.34f), new Vector3(.10f,.10f,.10f), stainless);
        GameObject passLamp = CreateLinePart(transform, "RETURNS_TEST_PASS_INDICATOR",
            new Vector3(-4.37f,1.19f,-6.55f), new Vector3(.07f,.05f,.07f), indicatorGreen);
        GameObject failLamp = CreateLinePart(transform, "RETURNS_TEST_FAIL_INDICATOR",
            new Vector3(-4.62f,1.19f,-6.55f), new Vector3(.07f,.05f,.07f), indicatorRed);
        if (passLamp != null) passLamp.SetActive(false);
        if (failLamp != null) failLamp.SetActive(false);

        CreateReturnsTote("RETURNS_RESTOCK_TOTE", new Vector3(-3.98f,.99f,-7.48f), toteGreen);
        CreateReturnsTote("RETURNS_REWORK_TOTE", new Vector3(-3.98f,.99f,-7.00f), toteAmber);
        CreateReturnsTote("RETURNS_RECYCLE_TOTE", new Vector3(-3.98f,.99f,-6.52f), toteRed);
        BuildReturnsPhysicalSignage(darkSteel, workSteel, toteBlue, toteGreen, toteAmber, toteRed);
        BuildReturnsTransferConveyor(workSteel, darkSteel);
        BuildReworkDispositionBranch();

        // Four small electrical/electromechanical returned products. Mass and
        // functional outcome are explicit experimental inputs, not inferred OCRA limits.
        // Runtime reloads in Play Mode must not leave a previous oversized
        // process board in the scene after this revised station is installed.
        foreach (string obsoleteSign in new string[] {
            "RETURNS_PHYSICAL_PROCESS_SIGN",
            "RETURNS_PHYSICAL_PROCESS_SIGN_TEXT"
        })
        {
            GameObject oldSign = GameObject.Find(obsoleteSign);
            if (oldSign != null) oldSign.SetActive(false);
        }
        for (int i = 0; i < 4; i++) SpawnNextReturnProduct();
    }

    void DisableObsoleteReturnsFixtures()
    {
        // Old iterations left a tall scanner gantry, overhead inspection-light
        // frame and monitor standing on the same worktop as the compact station.
        // Match their actual legacy object names (including renamed children)
        // so stale saved-scene objects cannot survive the current workcell build.
        Transform[] sceneTransforms = FindObjectsByType<Transform>(FindObjectsSortMode.None);
        foreach (Transform item in sceneTransforms)
        {
            if (item == null || !item.gameObject.activeSelf) continue;
            string objectName = item.name.ToLowerInvariant();
            bool obsolete =
                objectName == "inspection task light left foot" ||
                objectName == "inspection task light right foot" ||
                objectName == "inspection task light left upright" ||
                objectName == "inspection task light right upright" ||
                objectName == "inspection task light crossbar" ||
                objectName == "inspection task light diffuser" ||
                objectName.StartsWith("returns_test_monitor_") ||
                objectName.StartsWith("returns_inspection_lamp_") ||
                objectName.StartsWith("returns_barcode_scan_post") ||
                objectName.StartsWith("returns_physical_process_sign") ||
                objectName.StartsWith("flow_") ||
                objectName == "barcode scanner pedestal" ||
                objectName == "barcode scanner head";
            if (obsolete) item.gameObject.SetActive(false);
        }
    }


    void BuildReturnsPhysicalSignage(Material darkSteel, Material stainless,
        Material incomingBlue, Material restockGreen, Material reworkAmber, Material recycleRed)
    {
        // Keep only small, equipment-mounted tote ID plaques. No oversized
        // billboard is placed in the operator's sightline or over the bench.
        CreateReturnsToteLabel("INCOMING", new Vector3(-6.12f, 1.06f, -6.66f), incomingBlue);
        CreateReturnsToteLabel("RESTOCK", new Vector3(-3.98f, 1.16f, -7.275f), restockGreen);
        CreateReturnsToteLabel("REWORK", new Vector3(-3.98f, 1.16f, -6.795f), reworkAmber);
        CreateReturnsToteLabel("RECYCLE", new Vector3(-3.98f, 1.16f, -6.315f), recycleRed);

        // The process is communicated by the actual sequence of equipment on
        // the bench. Floor arrows from earlier iterations were visually detached
        // from the workcell and are intentionally not recreated.

        // Physical tools make the current manual returns workflow legible by
        // equipment, not by a floating tutorial: scan the incoming return,
        // inspect its condition under task lighting, test it at the dock,
        // then clean/relabel before selecting a disposition tote.
        BuildManualReturnsTools(darkSteel, stainless, incomingBlue, restockGreen);
    }

    void BuildManualReturnsTools(Material darkSteel, Material stainless,
        Material incomingBlue, Material restockGreen)
    {
        // Compact bench-mounted barcode scanner. No overhead gantry, tall posts
        // or crossbar: the operator brings the parcel's visible top label to
        // the scanner window before moving it to the inspection scale.
        // Compact barcode cradle at the front edge of the bench, between the
        // incoming tote and scale. The cyan glass is visibly distinct from reject
        // indicators and the operator can present the parcel without a tall arch.
        CreateLinePart(transform, "RETURNS_BARCODE_SCAN_BASE",
            new Vector3(-5.48f,.985f,-7.47f), new Vector3(.22f,.035f,.18f), darkSteel);
        CreateLinePart(transform, "RETURNS_BARCODE_SCAN_HEAD",
            new Vector3(-5.48f,1.065f,-7.47f), new Vector3(.18f,.12f,.15f), incomingBlue);
        Material scannerGlass = MakeMaterial("Barcode scanner cyan glass", new Color(.02f,.72f,.92f));
        CreateLinePart(transform, "RETURNS_BARCODE_SCAN_WINDOW",
            new Vector3(-5.48f,1.128f,-7.47f), new Vector3(.13f,.008f,.105f), scannerGlass);
        CreateLinePart(transform, "RETURNS_BARCODE_SCAN_STATUS",
            new Vector3(-5.34f,1.13f,-7.47f), new Vector3(.025f,.018f,.025f), scannerGlass);

        // A compact task light and accessory tray occupy the rear bench row.
        // The lamp is outside the tote and scale footprints, not over the hand path.
        CreateLinePart(transform, "RETURNS_INSPECTION_TASK_LAMP_BASE",
            new Vector3(-5.95f,.985f,-6.55f), new Vector3(.12f,.025f,.12f), darkSteel);
        CreateLinePart(transform, "RETURNS_INSPECTION_TASK_LAMP_STEM",
            new Vector3(-5.95f,1.105f,-6.55f), new Vector3(.025f,.22f,.025f), darkSteel);
        GameObject taskLampHead = CreateLinePart(transform, "RETURNS_INSPECTION_TASK_LAMP_HEAD",
            new Vector3(-5.85f,1.225f,-6.55f), new Vector3(.22f,.035f,.10f), stainless);
        taskLampHead.transform.rotation = Quaternion.Euler(0f,0f,-18f);
        CreateLinePart(transform, "RETURNS_ACCESSORY_CHECK_TRAY",
            new Vector3(-5.45f,.9775f,-6.55f), new Vector3(.36f,.025f,.24f), incomingBlue);

        // Functional test dock is on the rear-right bench row, clear of the scale
        // and all three open disposition totes.
        CreateLinePart(transform, "RETURNS_TEST_DOCK_BASE",
            new Vector3(-4.50f,1.035f,-6.55f), new Vector3(.38f,.12f,.34f), darkSteel);
        CreateLinePart(transform, "RETURNS_FUNCTION_TEST_CONNECTOR",
            new Vector3(-4.25f,1.115f,-6.55f), new Vector3(.08f,.06f,.08f), stainless);
        GameObject status = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        status.name = "RETURNS_TEST_STATUS_INDICATOR";
        status.transform.SetParent(transform, false);
        status.transform.position = new Vector3(-4.50f,1.145f,-6.73f);
        status.transform.localScale = Vector3.one * .055f;
        status.GetComponent<Renderer>().sharedMaterial = passMaterial;
        Collider statusCollider = status.GetComponent<Collider>();
        if (statusCollider != null) statusCollider.enabled = false;

        // Reconditioning tools sit at the front edge of the worktop and remain
        // below elbow height: cloth, solution bottle and fresh-label dispenser.
        CreateLinePart(transform, "RETURNS_CLEANING_CLOTH_PAD",
            new Vector3(-4.95f,.969f,-6.55f), new Vector3(.42f,.018f,.28f), incomingBlue);
        GameObject bottle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        bottle.name = "RETURNS_CLEANING_SOLUTION_BOTTLE";
        bottle.transform.SetParent(transform, false);
        bottle.transform.position = new Vector3(-4.90f,1.075f,-7.47f);
        bottle.transform.localScale = new Vector3(.055f,.075f,.055f);
        bottle.GetComponent<Renderer>().sharedMaterial = restockGreen;
        Collider bottleCollider = bottle.GetComponent<Collider>();
        if (bottleCollider != null) bottleCollider.enabled = false;
        CreateLinePart(transform, "RETURNS_FRESH_LABEL_DISPENSER",
            new Vector3(-4.50f,1.045f,-7.47f), new Vector3(.22f,.12f,.16f), darkSteel);
        CreateLinePart(transform, "RETURNS_FRESH_LABEL_OUTPUT",
            new Vector3(-4.50f,1.11f,-7.36f), new Vector3(.16f,.012f,.06f), stainless);
    }

    void CreateFlowChevron(string name, Vector3 position, Material material)
    {
        if (GameObject.Find(name + "_SHAFT") != null) return;
        // Flat, non-colliding floor marking. The arrow points along +X toward
        // inspection and then toward the matching disposition tote.
        GameObject shaft = CreateLinePart(transform, name + "_SHAFT", position,
            new Vector3(.28f,.012f,.055f), material);
        GameObject upper = CreateLinePart(transform, name + "_HEAD_UPPER",
            position + new Vector3(.105f,.006f,.065f), new Vector3(.14f,.012f,.045f), material);
        upper.transform.rotation = Quaternion.Euler(0f,45f,0f);
        GameObject lower = CreateLinePart(transform, name + "_HEAD_LOWER",
            position + new Vector3(.105f,.006f,-.065f), new Vector3(.14f,.012f,.045f), material);
        lower.transform.rotation = Quaternion.Euler(0f,-45f,0f);

        // These are painted markings, not physical obstacles for the worker capsule
        // or the swept carton collider. Disable the primitive colliders immediately.
        Collider shaftCollider = shaft.GetComponent<Collider>();
        Collider upperCollider = upper.GetComponent<Collider>();
        Collider lowerCollider = lower.GetComponent<Collider>();
        if (shaftCollider != null) shaftCollider.enabled = false;
        if (upperCollider != null) upperCollider.enabled = false;
        if (lowerCollider != null) lowerCollider.enabled = false;
    }

    void CreateReturnsToteLabel(string label, Vector3 position, Material plaqueMaterial)
    {
        string objectName = "RETURNS_TOTE_LABEL_" + label;
        if (GameObject.Find(objectName) != null) return;

        GameObject plaque = CreateLinePart(transform, objectName, position,
            new Vector3(.34f, .075f, .018f), plaqueMaterial);

        GameObject lettering = new GameObject(objectName + "_TEXT");
        lettering.transform.SetParent(plaque.transform, false);
        lettering.transform.localPosition = new Vector3(0f, 0f, -.0105f);
        lettering.transform.localRotation = Quaternion.identity;
        lettering.transform.localScale = Vector3.one;

        TextMesh textMesh = lettering.AddComponent<TextMesh>();
        textMesh.text = label;
        textMesh.anchor = TextAnchor.MiddleCenter;
        textMesh.alignment = TextAlignment.Center;
        textMesh.fontSize = 48;
        textMesh.characterSize = .012f;
        textMesh.color = Color.white;
        textMesh.richText = false;
    }

    void BuildReworkDispositionBranch()
    {
        Material beltSurface = MakeMaterial("Rework disposition conveyor belt", new Color(.055f,.065f,.07f));
        Material frame = MakeMaterial("Rework disposition conveyor frame", new Color(.20f,.24f,.27f));
        CreateLinePart(transform, "Rework disposition branch belt",
            new Vector3(15.55f,.78f,5.375f), new Vector3(.90f,.13f,1.45f), beltSurface);
        foreach (int side in new int[] {-1,1})
            CreateLinePart(transform, "Rework disposition branch side rail",
                new Vector3(15.55f + side*.47f,.90f,5.375f), new Vector3(.05f,.20f,1.45f), frame);
        for (int i = 0; i < 7; i++)
        {
            GameObject roller = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            roller.name = "Rework disposition steel roller";
            roller.transform.position = new Vector3(15.55f,.69f,4.72f+i*.22f);
            roller.transform.rotation = Quaternion.FromToRotation(Vector3.up,Vector3.right);
            roller.transform.localScale = new Vector3(.075f,.42f,.075f);
            roller.GetComponent<Renderer>().sharedMaterial = stainlessMaterialForReturns;
        }
        CreateLinePart(transform,"Rework staging tote support deck",
            new Vector3(15.55f,.73f,4.85f),new Vector3(.72f,.10f,.62f),frame);
        foreach (int sx in new int[] {-1,1})
        foreach (int sz in new int[] {-1,1})
            CreateLinePart(transform,"Rework staging tote support leg",
                new Vector3(15.55f+sx*.28f,.365f,4.85f+sz*.23f),new Vector3(.07f,.73f,.07f),frame);
        CreateReturnsTote("REWORK_DOWNSTREAM_STAGING_TOTE",
            new Vector3(15.55f,.815f,4.85f),
            MakeMaterial("Downstream rework tote amber",new Color(.88f,.42f,.04f)));
    }

    void BuildReturnsTransferConveyor(Material rollerMaterial, Material frameMaterial)
    {
        // Belt top is matched to the existing conveyor datum: 0.845 m.
        // The three tote spurs merge into a common 0.9 m-wide return trunk.
        Material beltSurface = MakeMaterial("Returns conveyor black belt", new Color(.055f,.065f,.07f));

        for (int i = 0; i < 3; i++)
        {
            float z = -7.48f + i * .48f;
            // Keep the tote opening clear. The previous elevated chute and
            // rails overlapped the disposition bins and appeared as a rod inside
            // the green tote. The operator places products into the bins directly.
            // The tote floor is at 1.02 m and the common conveyor top is
            // 0.845 m. Build a real inclined roller transfer between those
            // levels instead of animating the carton through a vertical gap.
            const float rampStartX = -3.72f;
            const float rampEndX = -3.04f;
            const float rampStartTop = 1.02f;
            const float rampEndTop = .845f;
            float rampLength = rampEndX - rampStartX;
            float rampAngle = Mathf.Atan2(rampEndTop - rampStartTop, rampLength) * Mathf.Rad2Deg;
            float rampMidX = (rampStartX + rampEndX) * .5f;
            float rampMidTop = (rampStartTop + rampEndTop) * .5f;
            GameObject rampDeck = CreateLinePart(transform, "Returns disposition inclined spur frame",
                new Vector3(rampMidX, rampMidTop - .075f, z),
                new Vector3(rampLength,.10f,.48f), frameMaterial);
            rampDeck.transform.rotation = Quaternion.Euler(0f,0f,rampAngle);

            foreach (int side in new int[] {-1,1})
            {
                GameObject rail = CreateLinePart(transform, "Returns disposition spur side rail",
                    new Vector3(rampMidX, rampMidTop + .09f, z + side*.25f),
                    new Vector3(rampLength,.18f,.045f), frameMaterial);
                rail.transform.rotation = Quaternion.Euler(0f,0f,rampAngle);
            }

            // Rollers are perpendicular to the +X transfer direction. Their
            // centres follow the ramp gradient so the carton remains supported.
            for (int r = 0; r < 4; r++)
            {
                float t = (r + .5f) / 4f;
                float x = Mathf.Lerp(rampStartX + .035f, rampEndX - .035f, t);
                float top = Mathf.Lerp(rampStartTop, rampEndTop, t);
                GameObject roller = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                roller.name = "Returns disposition spur steel roller";
                roller.transform.position = new Vector3(x, top - .0375f, z);
                roller.transform.rotation = Quaternion.FromToRotation(Vector3.up,Vector3.forward);
                roller.transform.localScale = new Vector3(.075f,.23f,.075f);
                roller.GetComponent<Renderer>().sharedMaterial = rollerMaterial;
            }
        }

        CreateLinePart(transform, "Returns common transfer conveyor belt",
            new Vector3(-3f,.78f,-4.99f), new Vector3(.92f,.13f,4.98f), beltSurface);
        for (int r = 0; r < 18; r++)
        {
            float z = -7.30f + r * .275f;
            GameObject roller = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            roller.name = "Returns common transfer steel roller";
            roller.transform.position = new Vector3(-3f,.69f,z);
            roller.transform.rotation = Quaternion.FromToRotation(Vector3.up,Vector3.right);
            roller.transform.localScale = new Vector3(.075f,.42f,.075f);
            roller.GetComponent<Renderer>().sharedMaterial = rollerMaterial;
        }

        foreach (int side in new int[] {-1,1})
        {
            CreateLinePart(transform, "Returns transfer conveyor side guide",
                new Vector3(-3f + side*.49f,.90f,-4.99f), new Vector3(.05f,.20f,4.98f), frameMaterial);
            for (int support = 0; support < 5; support++)
            {
                float z = -7.2f + support * 1.1f;
                CreateLinePart(transform, "Returns transfer conveyor support leg",
                    new Vector3(-3f + side*.40f,.42f,z), new Vector3(.07f,.84f,.07f), frameMaterial);
                CreateLinePart(transform, "Returns transfer conveyor anchor foot",
                    new Vector3(-3f + side*.40f,.045f,z), new Vector3(.18f,.07f,.18f), frameMaterial);
            }
        }
    }

    void SpawnNextReturnProduct()
    {
        if (returnsProductsCreated >= MaxReturnsProductsPerSession) return;
        int index = returnsProductsCreated++;
        GameObject product = GameObject.CreatePrimitive(PrimitiveType.Cube);
        product.name = "RETURN_PRODUCT_" + (index + 1).ToString("00");
        // Four 200 x 160 mm returned units are presented as a separated 2x2
        // batch. 300 mm X pitch and 260 mm Z pitch leave 100 mm clear gaps,
        // so two hands can reach opposing carton faces without colliding.
        product.transform.position = new Vector3(
            -6.12f + (index % 2 == 0 ? -.15f : .15f),
            1.08f, // tote floor top (1.02 m) + half product height (0.06 m)
            -7.0f + ((index / 2) % 2 == 0 ? -.13f : .13f));
        product.transform.localScale = new Vector3(.20f,.12f,.16f);
        product.GetComponent<Renderer>().sharedMaterial = returnsProductMaterial;

        // A real scannable-looking return label is fixed to the top face of each
        // carton so the operator can orient it toward the bench scanner.
        Material labelWhite = MakeMaterial("Return barcode label white", new Color(.94f,.94f,.90f));
        Material barcodeBlack = MakeMaterial("Return barcode ink", new Color(.025f,.025f,.025f));
        GameObject barcodeLabel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        barcodeLabel.name = "RETURN_BARCODE_LABEL";
        barcodeLabel.transform.SetParent(product.transform, false);
        barcodeLabel.transform.localPosition = new Vector3(0f,.0615f,0f);
        barcodeLabel.transform.localRotation = Quaternion.identity;
        barcodeLabel.transform.localScale = new Vector3(.135f,.002f,.070f);
        barcodeLabel.GetComponent<Renderer>().sharedMaterial = labelWhite;
        Collider labelCollider = barcodeLabel.GetComponent<Collider>();
        if (labelCollider != null) labelCollider.enabled = false;
        for (int stripe = 0; stripe < 11; stripe++)
        {
            GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = "RETURN_BARCODE_STRIPE";
            bar.transform.SetParent(barcodeLabel.transform, false);
            float x = -.43f + stripe * .086f;
            float width = stripe % 3 == 0 ? .045f : .022f;
            bar.transform.localPosition = new Vector3(x,1.1f,0f);
            bar.transform.localScale = new Vector3(width,.25f,.82f);
            bar.GetComponent<Renderer>().sharedMaterial = barcodeBlack;
            Collider barCollider = bar.GetComponent<Collider>();
            if (barCollider != null) barCollider.enabled = false;
        }

        Rigidbody body = product.AddComponent<Rigidbody>();
        body.mass = 1.2f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        OCRABox item = product.AddComponent<OCRABox>();
        item.massKg = 1.2f;
        item.returnId = "RET-" + (1001 + index).ToString();
        item.skuCode = "ELEC-" + ((index % 6) + 1).ToString("00");
        item.customerOrderId = item.returnId;
        item.orderLineNumber = 1;
        item.functionalTestPass = (index % 3 != 2);
        item.severeDamage = (index % 8 == 7);
        item.availableForPicking = true;
        item.disposition = -1;
    }

    void CreateReturnsTote(string name, Vector3 floorCentre, Material material)
    {
        bool incoming = name == "RETURNS_INCOMING_TOTE";
        GameObject existingTote = GameObject.Find(name);
        if (existingTote != null)
        {
            // A previously saved scene may already contain the old closed
            // output tote. Re-open its +X discharge face instead of silently
            // retaining a wall across the roller-transfer path.
            if (!incoming)
            {
                GameObject oldDischargeWall = GameObject.Find(name + "_RIGHT");
                if (oldDischargeWall != null) oldDischargeWall.SetActive(false);
            }
            return;
        }
        float width = incoming ? .82f : .48f;
        float depth = incoming ? .66f : .40f;
        float wallHeight = incoming ? .08f : .24f;
        float wallY = .03f + wallHeight * .5f;
        float sideX = width * .5f - .02f;
        float backZ = depth * .5f - .02f;
        // Incoming tote is an open-top, low-sided presentation tray. The low
        // sides retain cartons but do not block wrist/palm access to their faces.
        CreateLinePart(transform, name + "_FLOOR", floorCentre,
            new Vector3(width,.06f,depth), material);
        CreateLinePart(transform, name + "_LEFT", floorCentre + new Vector3(-sideX,wallY,0),
            new Vector3(.04f,wallHeight,depth), material);
        // Output totes discharge onto the adjacent powered spur toward +X.
        // Leaving the discharge face open prevents the scripted belt hand-off
        // from trying to push a carton through a solid tote wall.
        if (incoming)
            CreateLinePart(transform, name + "_RIGHT", floorCentre + new Vector3(sideX,wallY,0),
                new Vector3(.04f,wallHeight,depth), material);
        CreateLinePart(transform, name + "_BACK", floorCentre + new Vector3(0,wallY,backZ),
            new Vector3(width,wallHeight,.04f), material);
    }

    public void RegisterReturnDisposition(OCRABox item, int disposition)
    {
        if (item == null || item.processed) return;
        item.disposition = disposition;
        item.processed = true;
        item.availableForPicking = false;
        item.consolidated = true;

        // The returned product is handed onto the real inbound conveyor trunk,
        // then follows the existing inspection/sortation route. The disposition
        // determines the final branch and is preserved in the product identity.
        const float returnBeltCentreY = .905f;
        Vector3 entry = new Vector3(-3f, returnBeltCentreY, -2.5f);
        Vector3 xray = new Vector3(xrayPoint.x, returnBeltCentreY, xrayPoint.z);
        Vector3 accepted = new Vector3(acceptedPoint.x, returnBeltCentreY, acceptedPoint.z);
        Vector3 rejected = new Vector3(rejectPoint.x, returnBeltCentreY, rejectPoint.z);
        Vector3 handoff = item.transform.position;
        List<Vector3> route = new List<Vector3>
        {
            // First clear the open outfeed tote while staying on its floor;
            // then follow the inclined powered roller spur down to belt height.
            new Vector3(-3.68f, handoff.y, handoff.z),
            new Vector3(-3f, returnBeltCentreY, handoff.z),
            entry,
            new Vector3(-3f, returnBeltCentreY, 3f),
            new Vector3(9f, returnBeltCentreY, 3f),
            new Vector3(9f, returnBeltCentreY, 6.1f),
            xray,
            new Vector3(14.5f, returnBeltCentreY, 6.1f)
        };
        if (disposition == 2)
        {
            route.Add(new Vector3(15.5f, returnBeltCentreY, 7.5f));
            route.Add(rejected);
        }
        else if (disposition == 1)
        {
            route.Add(new Vector3(15.55f,returnBeltCentreY,6.1f));
            route.Add(reworkPoint);
        }
        else
        {
            route.Add(accepted);
        }

        Rigidbody body = item.GetComponent<Rigidbody>();
        if (body != null)
        {
            // The conveyor owns motion kinematically. Avoid assigning velocity
            // to a Rigidbody that may already be kinematic from inspection.
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            body.isKinematic = true;
            body.detectCollisions = true;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        }
        Collider col = item.GetComponent<Collider>();
        if (col != null) col.isTrigger = false;
        cartons.Add(new Carton
        {
            go = item.gameObject,
            route = route,
            next = 0,
            reject = disposition == 2,
            inspected = false,
            commissioningTest = false,
            disposition = disposition
        });
        SpawnNextReturnProduct();
        Debug.Log("[Returns workflow] " + item.returnId + " disposition=" +
            (disposition == 0 ? "RESTOCK" : disposition == 1 ? "REWORK" : "RECYCLE") +
            " entered outbound conveyor.", this);
    }

    void RepairWorkcellFixtures()
    {
        Material steel = MakeMaterial("Packing fixture support steel", new Color(.16f, .19f, .22f));
        foreach (string cellName in new string[] { "PACK_CELL_A", "PACK_CELL_B" })
        {
            GameObject cellObject = GameObject.Find(cellName);
            if (cellObject == null) continue;
            Transform cell = cellObject.transform;

            // The task-light crossbar was floating. Two uprights now connect it
            // directly to the bench rear edge.
            if (FindChildByName(cell, "Runtime task light upright left") == null)
            {
                CreateLocalPart(cell, "Runtime task light upright left",
                    new Vector3(-.80f, 1.38f, .48f), new Vector3(.055f, .80f, .055f), steel);
                CreateLocalPart(cell, "Runtime task light upright right",
                    new Vector3(.80f, 1.38f, .48f), new Vector3(.055f, .80f, .055f), steel);
            }

            // The barcode terminal had no support and its base was visibly
            // suspended above the bench. This pedestal bridges that gap.
            if (FindChildByName(cell, "Runtime barcode terminal pedestal") == null)
                CreateLocalPart(cell, "Runtime barcode terminal pedestal",
                    new Vector3(-.82f, 1.06f, -.30f), new Vector3(.20f, .16f, .20f), steel);

            Transform tape = FindChildByName(cell, "Tape dispenser");
            if (tape != null)
                tape.localPosition = new Vector3(tape.localPosition.x, 1.10f, tape.localPosition.z);
        }
    }

    GameObject CreateLocalPart(Transform parent, string name, Vector3 localPosition,
        Vector3 localScale, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localRotation = Quaternion.identity;
        part.transform.localScale = localScale;
        Renderer renderer = part.GetComponent<Renderer>();
        if (renderer != null) renderer.sharedMaterial = material;
        return part;
    }

    void RepairInspectionFixtures()
    {
        SetWorldPositionY("Industrial weighing scale", 1.01f);
        SetWorldPositionY("Barcode scanner pedestal", 1.285f);
        SetWorldPositionY("Reject tote bottom", .995f);
        SetWorldPositionY("Reject tote front wall", 1.16f);
        SetWorldPositionY("Reject tote rear wall", 1.16f);
        SetWorldPositionY("Reject tote left wall", 1.16f);
        SetWorldPositionY("Reject tote right wall", 1.16f);
        SetWorldPositionY("Inspection task light left foot", .985f);
        SetWorldPositionY("Inspection task light right foot", .985f);
        SetWorldPositionY("Inspection task light left upright", 1.375f);
        SetWorldPositionY("Inspection task light right upright", 1.375f);
        SetWorldPositionY("Inspection task light crossbar", 1.80f);
        SetWorldPositionY("Inspection task light diffuser", 1.77f);

        // The print-and-apply unit sits on a thin support plinth on the sealer casing.
        if (GameObject.Find("Label print and apply support plinth") == null)
            CreateLinePart(transform, "Label print and apply support plinth",
                new Vector3(13.2f, 1.7625f, 2.4f), new Vector3(.62f, .025f, .52f),
                MakeMaterial("Label printer support steel", new Color(.12f, .15f, .18f)));

        // These cabinets are wall-mounted equipment, not freestanding objects.
        SetWorldPositionZ("Fire extinguisher cabinet", 14.70f);
        SetWorldPositionZ("First aid station", 14.70f);
    }

    void SetWorldPositionY(string objectName, float y)
    {
        GameObject item = GameObject.Find(objectName);
        if (item == null) return;
        Vector3 p = item.transform.position;
        p.y = y;
        item.transform.position = p;
    }

    void SetWorldPositionZ(string objectName, float z)
    {
        GameObject item = GameObject.Find(objectName);
        if (item == null) return;
        Vector3 p = item.transform.position;
        p.z = z;
        item.transform.position = p;
    }

    void RepairConveyorBufferTotes()
    {
        Material toteMaterial = MakeMaterial("Runtime open WIP tote", new Color(.18f, .27f, .31f));
        Material skuA = MakeMaterial("Runtime WIP SKU A", new Color(.72f, .43f, .19f));
        Material skuB = MakeMaterial("Runtime WIP SKU B", new Color(.18f, .39f, .68f));

        foreach (Transform oldTote in FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (oldTote == null || oldTote.name != "WIP tote on feed conveyor") continue;
            Vector3 centre = oldTote.position;
            Vector3 size = oldTote.lossyScale;
            oldTote.gameObject.SetActive(false);

            // Remove the old solid cube "contents" plate that sat on top of the
            // closed tote and looked like a loose floating component.
            foreach (Transform possibleContents in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (possibleContents == null || possibleContents.name != "WIP tote contents") continue;
                if (Vector3.Distance(possibleContents.position, centre) < .55f)
                    possibleContents.gameObject.SetActive(false);
            }

            string prefix = "RUNTIME_OPEN_WIP_" + Mathf.RoundToInt(centre.x * 100f);
            if (GameObject.Find(prefix + "_BASE") != null) continue;

            float width = Mathf.Min(.58f, size.x);
            float depth = Mathf.Min(.68f, size.z);
            float baseY = .87f; // underside sits on the conveyor's .845 m belt surface
            float wallHeight = .32f;
            CreateLinePart(transform, prefix + "_BASE",
                new Vector3(centre.x, baseY, centre.z),
                new Vector3(width, .05f, depth), toteMaterial);
            foreach (int side in new int[] { -1, 1 })
            {
                CreateLinePart(transform, prefix + "_SIDE_X_" + side,
                    new Vector3(centre.x + side * (width * .5f - .025f), baseY + .16f, centre.z),
                    new Vector3(.05f, wallHeight, depth), toteMaterial);
                CreateLinePart(transform, prefix + "_SIDE_Z_" + side,
                    new Vector3(centre.x, baseY + .16f, centre.z + side * (depth * .5f - .025f)),
                    new Vector3(width, wallHeight, .05f), toteMaterial);
            }
            // Two visible SKU cartons sit inside the open tote, not on its rim.
            CreateLinePart(transform, prefix + "_SKU_A",
                new Vector3(centre.x - .13f, .965f, centre.z),
                new Vector3(.20f, .14f, .22f), skuA);
            CreateLinePart(transform, prefix + "_SKU_B",
                new Vector3(centre.x + .13f, .965f, centre.z),
                new Vector3(.20f, .14f, .22f), skuB);
        }
    }

    void SeatThinFloorMarkings()
    {
        foreach (Transform item in FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (item == null) continue;
            string n = item.name.ToLowerInvariant();
            bool isMarking =
                n.Contains("floor boundary") ||
                n.Contains("walkway edge marking") ||
                n.Contains("zebra crossing stripe") ||
                n.Contains("trip hazard floor marker") ||
                n.Contains("yellow hazard hatch") ||
                n.Contains("floor marking") ||
                n.Contains("observation boundary");

            Renderer renderer = item.GetComponent<Renderer>();
            if (renderer == null || renderer.bounds.size.y > .08f) continue;

            float desiredBottom = n.Contains("black stripe") ? .035f : .003f;
            if (!isMarking && !n.Contains("black stripe")) continue;

            float currentBottom = renderer.bounds.min.y;
            if (currentBottom > desiredBottom + .004f)
                item.position += Vector3.up * (desiredBottom - currentBottom);
        }
    }

    void RepairAccessGate()
    {
        GameObject oldGate = GameObject.Find("OCRA cell access gate");
        if (oldGate != null) oldGate.SetActive(false);

        if (GameObject.Find("Runtime OCRA access gate left post") != null) return;
        Material gateMaterial = MakeMaterial("Runtime open access gate green", new Color(.12f, .48f, .22f));
        CreateLinePart(transform, "Runtime OCRA access gate left post",
            new Vector3(-.55f, .70f, -1.8f), new Vector3(.08f, 1.4f, .08f), gateMaterial);
        CreateLinePart(transform, "Runtime OCRA access gate right post",
            new Vector3(.55f, .70f, -1.8f), new Vector3(.08f, 1.4f, .08f), gateMaterial);
    }

    void SuppressCalibrationClutter()
    {
        // These were temporary reach/mocap visual aids, not production equipment.
        // Keep safety zones, conveyor guarding, the green pedestrian lane and all
        // load-bearing structures; hide only the loose calibration props.
        string[] exactNames = {
            "Mocap calibration mast",
            "Mocap calibration target upper",
            "Mocap calibration target lower"
        };
        foreach (Transform item in FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (item == null) continue;
            bool hide = false;
            foreach (string exact in exactNames)
                if (item.name == exact) { hide = true; break; }
            if (item.name.StartsWith("OCRA floor calibration ") ||
                item.name.StartsWith("Hand approach marker ") ||
                item.name.StartsWith("OCRA neutral reach reference") ||
                item.name.StartsWith("OCRA extended reach reference"))
                hide = true;
            if (hide) item.gameObject.SetActive(false);
        }
    }

    void BuildOrderToteLabels()
    {
        foreach (string cellName in new string[] { "PACK_CELL_A", "PACK_CELL_B" })
        {
            GameObject cellObject = GameObject.Find(cellName);
            if (cellObject == null) continue;
            Transform cell = cellObject.transform;
            Transform source = FindChildByName(cell, "Infeed tote");
            Transform destination = FindChildByName(cell, "Outfeed tote");
            if (source != null)
                CreateOrderLabel(cell, cellName + " source tote plaque", "SOURCE TOTE  |  ORDER ITEMS",
                    source.localPosition + new Vector3(0f, .12f, -.44f),
                    new Color(.18f, .27f, .34f));
            if (destination != null)
                CreateOrderLabel(cell, cellName + " customer order plaque", "CUSTOMER ORDER TOTE",
                    destination.localPosition + new Vector3(0f, .12f, -.44f),
                    new Color(.08f, .38f, .20f));
        }
    }

    void CreateOrderLabel(Transform parent, string objectName, string value,
        Vector3 localPosition, Color plaqueColor)
    {
        GameObject plaque = GameObject.CreatePrimitive(PrimitiveType.Cube);
        plaque.name = objectName;
        plaque.transform.SetParent(parent, false);
        plaque.transform.localPosition = localPosition;
        plaque.transform.localScale = new Vector3(.78f, .18f, .035f);
        plaque.transform.localRotation = Quaternion.identity;
        Collider plaqueCollider = plaque.GetComponent<Collider>();
        if (plaqueCollider != null) plaqueCollider.enabled = false;
        Renderer plaqueRenderer = plaque.GetComponent<Renderer>();
        if (plaqueRenderer != null)
            plaqueRenderer.sharedMaterial = MakeMaterial(objectName + " material", plaqueColor);

        GameObject labelObject = new GameObject(objectName + " text");
        labelObject.transform.SetParent(parent, false);
        labelObject.transform.localPosition = localPosition + new Vector3(0f, 0f, -.021f);
        labelObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        TextMesh label = labelObject.AddComponent<TextMesh>();
        label.text = value;
        label.fontSize = 36;
        label.characterSize = .006f;
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.color = Color.white;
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
        controlsRoot.position = new Vector3(6.45f, 1.22f, .25f);
        controlsRoot.rotation = Quaternion.identity;

        Material panelMat = MakeMaterial("Operator panel graphite", new Color(.12f, .15f, .17f));
        Material startMat = MakeMaterial("Operator green pushbutton", new Color(.06f, .72f, .18f));
        Material stopMat = MakeMaterial("Operator amber pushbutton", new Color(.95f, .56f, .04f));
        Material emergencyMat = MakeMaterial("Operator red mushroom button", new Color(.82f, .035f, .025f));
        Material resetMat = MakeMaterial("Operator blue pushbutton", new Color(.035f, .24f, .82f));
        Material testFeedMat = MakeMaterial("Operator test feed pushbutton", new Color(.08f, .62f, .72f));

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
        MakePhysicalButton("OCRA_BUTTON_TEST_FEED", new Vector3(0f, -.22f, -.09f), testFeedMat, .14f);

        MakePanelLabel("START", new Vector3(-.42f, .405f, -.061f));
        MakePanelLabel("STOP", new Vector3(0f, .405f, -.061f));
        MakePanelLabel("E-STOP", new Vector3(.43f, .405f, -.061f));
        MakePanelLabel("RESET", new Vector3(-.42f, -.405f, -.061f));
        MakePanelLabel("TEST FEED", new Vector3(0f, -.405f, -.061f));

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

    void MakePanelLabel(string label, Vector3 localPosition)
    {
        GameObject labelObject = new GameObject("Operator label " + label);
        labelObject.transform.SetParent(controlsRoot, false);
        labelObject.transform.localPosition = localPosition;
        // The panel faces the worker approach (negative Z).
        labelObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        TextMesh text = labelObject.AddComponent<TextMesh>();
        text.text = label;
        text.fontSize = 32;
        text.characterSize = .0045f;
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.color = Color.white;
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
            if (keyboard.oKey.wasPressedThisFrame) TriggerEmergencyStop();
            if (keyboard.lKey.wasPressedThisFrame) ResetEmergencyStop();

            // Function-key aliases for full-size desktop keyboards.
            if (keyboard.f5Key.wasPressedThisFrame)
            {
                if (lineRunning) StopLine(); else StartLine();
            }
            if (keyboard.f8Key.wasPressedThisFrame) TriggerEmergencyStop();
            if (keyboard.f9Key.wasPressedThisFrame) ResetEmergencyStop();

            // F10 feeds one explicit commissioning carton. T is reserved for
            // the worker's manual returned-product functional test.
            if (keyboard.f10Key.wasPressedThisFrame) QueueConveyorTestCarton();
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
            case "OCRA_BUTTON_TEST_FEED": QueueConveyorTestCarton(); break;
            default: return;
        }

        // Short tactile-looking travel feedback; no popup, text, or HUD is shown.
        Vector3 scale = hit.collider.transform.localScale;
        hit.collider.transform.localScale = new Vector3(scale.x, .035f, scale.z);
    }
}
