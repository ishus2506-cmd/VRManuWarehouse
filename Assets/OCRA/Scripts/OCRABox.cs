using UnityEngine;

/// <summary>Mass-tagged handling unit for the OCRA warehouse task.</summary>
[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class OCRABox : MonoBehaviour
{
    public const float MaximumManualHandlingMassKg = 5f;

    [Min(0.1f)] public float massKg = 0.5f;
    [Tooltip("Horizontal destination slot offset in the matching Outfeed tote's local coordinates.")]
    public Vector3 outputToteLocalOffset;
    public bool held;

    void OnValidate()
    {
        massKg = Mathf.Clamp(massKg, 0.1f, MaximumManualHandlingMassKg);
    }

    void Awake()
    {
        massKg = Mathf.Clamp(massKg, 0.1f, MaximumManualHandlingMassKg);
        Rigidbody body = GetComponent<Rigidbody>();
        body.mass = massKg;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
    }
}
