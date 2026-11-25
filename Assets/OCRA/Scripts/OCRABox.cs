using UnityEngine;
[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class OCRABox : MonoBehaviour {
    [Min(0.1f)] public float massKg = 5f;
    public bool held;
    void Awake(){ var rb=GetComponent<Rigidbody>(); rb.mass=massKg; rb.interpolation=RigidbodyInterpolation.Interpolate; }
}
