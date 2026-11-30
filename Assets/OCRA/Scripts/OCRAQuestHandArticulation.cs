using UnityEngine;

/// <summary>
/// Procedural articulated glove for Quest controller-pose hands.
/// Quest controller transforms provide wrist pose but not finger joints; this
/// component animates visible phalanges from the analogue grip/trigger values.
/// It deliberately adds no colliders and never changes the tracked hand pose.
/// </summary>
[DisallowMultipleComponent]
public sealed class OCRAQuestHandArticulation : MonoBehaviour
{
    [Range(0f, 1f)] public float grip;
    [Min(1f)] public float curlResponse = 16f;

    Transform[] fingerRoots = new Transform[5];
    Transform[][] fingerJoints = new Transform[5][];
    Transform palm;
    float targetGrip;
    float smoothedGrip;
    Material gloveMaterial;
    Material seamMaterial;

    void Awake()
    {
        BuildHand();
    }

    public void SetGrip(float value)
    {
        targetGrip = Mathf.Clamp01(value);
    }

    void Update()
    {
        smoothedGrip = Mathf.MoveTowards(smoothedGrip, targetGrip, Time.deltaTime * curlResponse);
        grip = smoothedGrip;
        ApplyCurl(smoothedGrip);
    }

    void BuildHand()
    {
        if (palm != null) return;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) return;

        gloveMaterial = new Material(shader) { name = "OCRA Quest glove - charcoal", color = new Color(.075f, .09f, .105f) };
        seamMaterial = new Material(shader) { name = "OCRA Quest glove - grip pads", color = new Color(.025f, .032f, .038f) };

        GameObject palmObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        palmObject.name = "OCRA_QUEST_GLOVE_PALM";
        palmObject.transform.SetParent(transform, false);
        palmObject.transform.localPosition = new Vector3(0f, -.006f, .018f);
        palmObject.transform.localRotation = Quaternion.identity;
        palmObject.transform.localScale = new Vector3(.078f, .024f, .095f);
        SetVisual(palmObject, gloveMaterial);
        palm = palmObject.transform;

        float[] x = { -.030f, -.010f, .010f, .030f };
        float[] lengths = { .031f, .029f, .026f, .022f };
        for (int i = 0; i < 4; i++)
        {
            Transform root = new GameObject("OCRA_QUEST_FINGER_" + i).transform;
            root.SetParent(transform, false);
            root.localPosition = new Vector3(x[i], -.006f, .058f);
            fingerRoots[i] = root;
            fingerJoints[i] = BuildFingerChain(root, lengths[i], i == 0 ? .010f : .0085f, 3);
        }

        Transform thumb = new GameObject("OCRA_QUEST_THUMB").transform;
        thumb.SetParent(transform, false);
        thumb.localPosition = new Vector3(transform.localPosition.x < 0f ? -.043f : .043f, -.004f, .012f);
        thumb.localRotation = Quaternion.Euler(0f, transform.localPosition.x < 0f ? -32f : 32f, 0f);
        fingerRoots[4] = thumb;
        fingerJoints[4] = BuildFingerChain(thumb, .030f, .011f, 2);
    }

    Transform[] BuildFingerChain(Transform root, float totalLength, float radius, int segments)
    {
        Transform[] joints = new Transform[segments];
        Transform parent = root;
        float[] fractions = segments == 3 ? new float[] { .40f, .34f, .26f } : new float[] { .58f, .42f };
        float[] bend = segments == 3 ? new float[] { 38f, 48f, 35f } : new float[] { 42f, 48f };
        float previousSegmentLength = 0f;

        for (int i = 0; i < segments; i++)
        {
            float length = totalLength * fractions[i];
            Transform joint = new GameObject("JOINT_" + i).transform;
            joint.SetParent(parent, false);
            joint.localPosition = new Vector3(0f, 0f, previousSegmentLength);
            joint.localRotation = Quaternion.identity;
            joints[i] = joint;

            GameObject segment = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            segment.name = "PHALANX_" + i;
            segment.transform.SetParent(joint, false);
            segment.transform.localPosition = new Vector3(0f, 0f, length * .5f);
            segment.transform.localRotation = Quaternion.FromToRotation(Vector3.up, Vector3.forward);
            segment.transform.localScale = new Vector3(radius * 1.65f, length * .5f + radius * .35f, radius * 1.65f);
            SetVisual(segment, gloveMaterial);

            if (i == segments - 1)
            {
                GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                pad.name = "FINGER_GRIP_PAD";
                pad.transform.SetParent(joint, false);
                pad.transform.localPosition = new Vector3(0f, 0f, length);
                pad.transform.localScale = Vector3.one * radius * 1.35f;
                SetVisual(pad, seamMaterial);
            }

            previousSegmentLength = length;
            parent = joint;
            joint.gameObject.name = "JOINT_" + i;
            // Keep the bend table encoded in each joint's local position-independent
            // metadata via the shared array below; no runtime allocations are needed.
        }
        return joints;
    }

    void ApplyCurl(float amount)
    {
        for (int i = 0; i < 4; i++)
        {
            Transform[] joints = fingerJoints[i];
            if (joints == null) continue;
            float spread = (i - 1.5f) * 1.8f;
            for (int j = 0; j < joints.Length; j++)
            {
                float[] baseBend = { 34f, 48f, 38f };
                joints[j].localRotation = Quaternion.Euler(baseBend[j] * amount, 0f, spread * amount);
            }
        }

        Transform[] thumb = fingerJoints[4];
        if (thumb != null)
        {
            for (int j = 0; j < thumb.Length; j++)
                thumb[j].localRotation = Quaternion.Euler((j == 0 ? 34f : 48f) * amount, 0f, 0f);
        }
    }

    static void SetVisual(GameObject item, Material material)
    {
        Collider collider = item.GetComponent<Collider>();
        if (collider != null) Destroy(collider);
        Renderer renderer = item.GetComponent<Renderer>();
        if (renderer != null) renderer.sharedMaterial = material;
    }

    void OnDestroy()
    {
        if (gloveMaterial != null) Destroy(gloveMaterial);
        if (seamMaterial != null) Destroy(seamMaterial);
    }
}
