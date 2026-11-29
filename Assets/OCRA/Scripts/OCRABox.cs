using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class OCRABox : MonoBehaviour
{
    [Min(0.1f)] public float massKg = 5f;

    // Only unprocessed items staged in an infeed tote may be picked.
    // Consolidated items remain in the outfeed tote and cannot be picked again.
    public bool availableForPicking = true;
    public bool consolidated;
    public bool held;

    void Awake()
    {
        var rb = GetComponent<Rigidbody>();
        rb.mass = massKg;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
    }
}
