using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Maps Quest HMD/controller poses and applies a collision-aware horizontal
/// constraint to room-scale head movement. The body capsule follows the tracked
/// head within a swept volume so the rendered operator cannot walk through static
/// walls, racks or machine guarding in the virtual scene.
/// </summary>
[DisallowMultipleComponent]
public class QuestTrackingRig : MonoBehaviour
{
    public Transform head, leftHand, rightHand;

    [Header("Room-scale body collision")]
    [Min(.1f)] public float bodyRadius = .24f;
    [Min(.01f)] public float wallClearance = .025f;

    Vector3 lastSafeHeadLocalPosition;
    bool hasSafeHeadPosition;

    void LateUpdate()
    {
        UpdateNode(XRNode.Head, head);
        UpdateNode(XRNode.LeftHand, leftHand);
        UpdateNode(XRNode.RightHand, rightHand);
        ConstrainRoomScaleHeadMovement();
    }

    void UpdateNode(XRNode node, Transform target)
    {
        if (target == null) return;
        InputDevice device = InputDevices.GetDeviceAtXRNode(node);
        if (device.isValid &&
            device.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 position) &&
            device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rotation))
        {
            target.localPosition = position;
            target.localRotation = rotation;
        }
    }

    void ConstrainRoomScaleHeadMovement()
    {
        if (head == null) return;
        CapsuleCollider capsule = GetComponent<CapsuleCollider>();
        if (capsule == null || capsule.isTrigger) return;

        Vector3 rawHeadLocal = head.localPosition;
        Vector3 targetLocal = rawHeadLocal;

        if (!hasSafeHeadPosition)
        {
            lastSafeHeadLocalPosition = targetLocal;
            hasSafeHeadPosition = true;
        }

        Vector3 planarDelta = targetLocal - lastSafeHeadLocalPosition;
        planarDelta.y = 0f;
        if (planarDelta.sqrMagnitude > 0.000001f)
        {
            float distance = planarDelta.magnitude;
            Vector3 direction = planarDelta / distance;

            float radius = Mathf.Min(bodyRadius, capsule.radius);
            float halfSegment = Mathf.Max(0f, capsule.height * .5f - radius);
            Vector3 startCentre = new Vector3(lastSafeHeadLocalPosition.x, capsule.height * .5f,
                lastSafeHeadLocalPosition.z);
            Vector3 bottom = transform.TransformPoint(startCentre + Vector3.down * halfSegment);
            Vector3 top = transform.TransformPoint(startCentre + Vector3.up * halfSegment);

            RaycastHit[] hits = Physics.CapsuleCastAll(
                bottom, top, radius, direction, distance + wallClearance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            float allowedDistance = distance;
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider == null || hit.collider == capsule) continue;
                Transform hitTransform = hit.collider.transform;
                if (hitTransform == transform || hitTransform.IsChildOf(transform)) continue;

                // The item held in the operator's hands is part of the operator's
                // carry envelope, not an obstacle that should stop room-scale walking.
                OCRABox box = hit.collider.GetComponentInParent<OCRABox>();
                if (box != null && box.held) continue;

                float safe = Mathf.Max(0f, hit.distance - wallClearance);
                allowedDistance = Mathf.Min(allowedDistance, safe);
            }

            if (allowedDistance < distance)
            {
                Vector3 constrained = lastSafeHeadLocalPosition + direction * allowedDistance;
                targetLocal.x = constrained.x;
                targetLocal.z = constrained.z;
                head.localPosition = targetLocal;
            }
        }

        Vector3 correction = new Vector3(targetLocal.x - rawHeadLocal.x, 0f,
            targetLocal.z - rawHeadLocal.z);
        if (correction.sqrMagnitude > 0.000001f)
        {
            // Keep the tracked hands in the same corrected room-scale frame as the
            // HMD; otherwise they could visually pass through a wall while the body
            // capsule is stopped.
            if (leftHand != null) leftHand.localPosition += correction;
            if (rightHand != null) rightHand.localPosition += correction;
        }

        lastSafeHeadLocalPosition = new Vector3(targetLocal.x, targetLocal.y, targetLocal.z);
        Vector3 centre = capsule.center;
        centre.x = lastSafeHeadLocalPosition.x;
        centre.z = lastSafeHeadLocalPosition.z;
        centre.y = capsule.height * .5f;
        capsule.center = centre;
    }
}
