using UnityEngine;

/// <summary>
/// Individually tracked returned product used by the manual returns-inspection study.
/// Mass, test outcome and damage class are controlled scenario parameters, not OCRA thresholds.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public sealed class OCRABox : MonoBehaviour
{
    [Min(0.1f)] public float massKg = 1.2f;
    public string returnId = "RET-0001";
    public string skuCode = "ELEC-01";
    public bool availableForPicking = true;
    public bool held;
    public bool inspectionComplete;
    public bool functionalTestComplete;
    public bool functionalTestPass = true;
    public bool severeDamage;
    [Range(0, 2)] public int disposition = -1; // 0 restock, 1 rework, 2 recycle
    public bool processed;

    void Awake()
    {
        Rigidbody body = GetComponent<Rigidbody>();
        body.mass = massKg;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.maxDepenetrationVelocity = 2f;
    }
}
