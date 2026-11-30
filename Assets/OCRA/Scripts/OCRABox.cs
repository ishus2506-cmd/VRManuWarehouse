using UnityEngine;

/// <summary>
/// Tracked handling unit for the OCRA warehouse scenarios. Legacy order fields remain
/// for serialized-scene compatibility; the active study uses return-inspection fields.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public sealed class OCRABox : MonoBehaviour
{
    [Min(0.1f)] public float massKg = 1.2f;

    [Header("Legacy order identity (kept for scene/script compatibility)")]
    public string customerOrderId = "ORD-A-001";
    public string skuCode = "ELEC-01";
    [Min(1)] public int orderLineNumber = 1;
    public bool availableForPicking = true;
    public bool consolidated;

    [Header("Returns inspection")]
    public string returnId = "RET-0001";
    public bool held;
    public bool inspectionComplete;
    public bool functionalTestComplete;
    public bool functionalTestPass = true;
    public bool severeDamage;
    [Range(-1, 2)] public int disposition = -1; // 0 restock, 1 rework, 2 recycle
    public bool processed;

    void Awake()
    {
        Rigidbody body = GetComponent<Rigidbody>();
        body.mass = massKg;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.maxDepenetrationVelocity = 2f;

        // Cartons must collide as solid loads and remain upright during normal
        // handling. The inspection R action explicitly unlocks rotation only
        // while the product is being turned by the operator.
        Collider[] colliders = GetComponentsInChildren<Collider>(true);
        bool hasSolidCollider = false;
        foreach (Collider item in colliders)
        {
            if (item == null) continue;
            item.enabled = true;
            if (!item.isTrigger) hasSolidCollider = true;
        }
        if (!hasSolidCollider)
        {
            BoxCollider solid = GetComponent<BoxCollider>();
            if (solid == null) solid = gameObject.AddComponent<BoxCollider>();
            solid.enabled = true;
            solid.isTrigger = false;
        }
        body.constraints = RigidbodyConstraints.FreezeRotationX |
                           RigidbodyConstraints.FreezeRotationY |
                           RigidbodyConstraints.FreezeRotationZ;
    }
}
