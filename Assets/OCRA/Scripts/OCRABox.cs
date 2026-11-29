using UnityEngine;

/// <summary>
/// One SKU handling unit participating in a customer-order consolidation cycle.
/// Each item keeps its order identity while it is moved from the infeed tote
/// into the matching order's outfeed tote.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class OCRABox : MonoBehaviour
{
    [Min(0.1f)] public float massKg = 5f;

    [Header("Order consolidation identity")]
    public string customerOrderId = "ORD-A-001";
    public string skuCode = "SKU-A-01";
    [Min(1)] public int orderLineNumber = 1;

    // Only unprocessed items staged in an infeed tote may be picked.
    // Consolidated items remain in the matching outfeed tote and cannot be picked again.
    public bool availableForPicking = true;
    public bool consolidated;
    public bool held;

    void Awake()
    {
        var rb = GetComponent<Rigidbody>();
        rb.mass = massKg;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
    }
}