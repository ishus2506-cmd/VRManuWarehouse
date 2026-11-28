using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class OCRABox : MonoBehaviour
{
    [Min(0.1f)] public float massKg = 5f;
    public bool held;
    public bool manualOrientationRecorded;
    public bool manualInspectionRecorded;
    public bool manualCaseClosed;

    Transform[] cartonFlaps;
    Vector3[] closedFlapPositions;
    Quaternion[] closedFlapRotations;
    GameObject tapeStrip;
    bool flapsClosed;
    bool flapsWereRevealed;
    Coroutine flapAnimation;

    Transform leftGripHand;
    Transform rightGripHand;
    Vector3 leftGripLocalOffset;
    Vector3 rightGripLocalOffset;
    Quaternion leftGripLocalRotation;
    Quaternion rightGripLocalRotation;
    Quaternion gripRotationOffset=Quaternion.identity;

    public bool HasTrackedHands { get { return leftGripHand!=null || rightGripHand!=null; } }
    public bool FlapsClosed { get { return cartonFlaps==null || flapsClosed; } }
    public bool FlapsWereRevealed { get { return flapsWereRevealed; } }

    public bool HasOtherTrackedHand(Transform hand)
    {
        return (leftGripHand!=null && leftGripHand!=hand) ||
               (rightGripHand!=null && rightGripHand!=hand);
    }

    public bool CanAttachTrackedHand(Transform hand,bool isLeft)
    {
        if(hand==null) return false;
        return isLeft ? leftGripHand==null || leftGripHand==hand
                      : rightGripHand==null || rightGripHand==hand;
    }

    public bool AttachTrackedHand(Transform hand,bool isLeft)
    {
        if(!CanAttachTrackedHand(hand,isLeft)) return false;
        Vector3 localOffset=transform.InverseTransformPoint(hand.position);
        if(!HasTrackedHands) gripRotationOffset=Quaternion.identity;
        if(isLeft)
        {
            leftGripHand=hand;
            leftGripLocalOffset=localOffset;
            leftGripLocalRotation=Quaternion.Inverse(hand.rotation)*transform.rotation;
        }
        else
        {
            rightGripHand=hand;
            rightGripLocalOffset=localOffset;
            rightGripLocalRotation=Quaternion.Inverse(hand.rotation)*transform.rotation;
        }
        return true;
    }

    public void DetachTrackedHand(Transform hand)
    {
        if(hand==null) return;
        if(leftGripHand==hand) leftGripHand=null;
        if(rightGripHand==hand) rightGripHand=null;
        if(!HasTrackedHands) gripRotationOffset=Quaternion.identity;
    }

    public void RotateGripYaw(float degrees)
    {
        gripRotationOffset=gripRotationOffset*Quaternion.Euler(0f,degrees,0f);
    }

    void FixedUpdate()
    {
        Rigidbody body=GetComponent<Rigidbody>();
        if(body==null || !body.isKinematic || !HasTrackedHands) return;

        Vector3 targetPosition;
        Quaternion targetRotation;

        if(leftGripHand!=null && rightGripHand!=null)
        {
            Vector3 handAxis=Vector3.ProjectOnPlane(rightGripHand.position-leftGripHand.position,Vector3.up);
            if(handAxis.sqrMagnitude<.01f) return;
            handAxis.Normalize();
            Vector3 forwardAxis=Vector3.Cross(handAxis,Vector3.up).normalized;
            targetRotation=Quaternion.LookRotation(forwardAxis,Vector3.up)*gripRotationOffset;
            Vector3 leftAnchor=leftGripHand.position-targetRotation*leftGripLocalOffset;
            Vector3 rightAnchor=rightGripHand.position-targetRotation*rightGripLocalOffset;
            targetPosition=(leftAnchor+rightAnchor)*.5f;
        }
        else
        {
            if(leftGripHand!=null)
            {
                targetRotation=leftGripHand.rotation*leftGripLocalRotation*gripRotationOffset;
                targetPosition=leftGripHand.position-targetRotation*leftGripLocalOffset;
            }
            else
            {
                targetRotation=rightGripHand.rotation*rightGripLocalRotation*gripRotationOffset;
                targetPosition=rightGripHand.position-targetRotation*rightGripLocalOffset;
            }
        }

        // A tracked kinematic carton must not tunnel through a table, tote wall,
        // conveyor frame or guard. Sample both translation and yaw along the path.
        if(!CanMoveTrackedPose(body,targetPosition,targetRotation))
            return;

        body.MovePosition(targetPosition);
        body.MoveRotation(targetRotation);
    }

    bool CanMoveTrackedPose(Rigidbody body,Vector3 targetPosition,Quaternion targetRotation)
    {
        BoxCollider boxCollider=GetComponent<BoxCollider>();
        if(boxCollider==null) return false;
        Vector3 scaled=Vector3.Scale(boxCollider.size,transform.lossyScale);
        Vector3 halfExtents=new Vector3(Mathf.Abs(scaled.x),Mathf.Abs(scaled.y),Mathf.Abs(scaled.z))*.48f;
        const int samples=6;
        for(int i=1;i<=samples;i++)
        {
            float t=(float)i/samples;
            Vector3 samplePosition=Vector3.Lerp(body.position,targetPosition,t);
            Quaternion sampleRotation=Quaternion.Slerp(body.rotation,targetRotation,t);
            Collider[] overlaps=Physics.OverlapBox(samplePosition,halfExtents,sampleRotation,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            foreach(Collider hit in overlaps)
            {
                if(hit==null || hit.isTrigger) continue;
                if(hit.transform==transform || hit.transform.IsChildOf(transform)) continue;
                // The carton starts inside the reusable tote. Its base and retaining
                // cheeks are allowed during the first lift samples; other fixtures
                // (bench, machine, rack, guard, conveyor frame) still block movement.
                if(hit.name.StartsWith("Infeed tote") || hit.name.StartsWith("Outfeed tote")) continue;
                return false;
            }
        }
        return true;
    }

    void Awake()
    {
        var rb=GetComponent<Rigidbody>();
        rb.mass=massKg;
        rb.interpolation=RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
    }

    public void ConfigureCartonFlaps(Transform[] flaps,Vector3[] closedPositions,
        Quaternion[] closedRotations,GameObject tape)
    {
        cartonFlaps=flaps;
        closedFlapPositions=closedPositions;
        closedFlapRotations=closedRotations;
        tapeStrip=tape;
        flapsClosed=false;
        if(tapeStrip!=null) tapeStrip.SetActive(false);
    }

    public void SetStoredFlapVisibility(bool[] visible)
    {
        if(cartonFlaps==null || visible==null) return;
        for(int i=0;i<cartonFlaps.Length && i<visible.Length;i++)
            if(cartonFlaps[i]!=null) cartonFlaps[i].gameObject.SetActive(visible[i]);
    }

    public void ShowOpenCartonFlaps()
    {
        if(cartonFlaps==null || flapsWereRevealed) return;
        for(int i=0;i<cartonFlaps.Length;i++)
            if(cartonFlaps[i]!=null) cartonFlaps[i].gameObject.SetActive(true);
        flapsWereRevealed=true;
    }

    /// <summary>Animate the open carton flaps into a closed case and expose the tape strip.</summary>
    public void CloseCartonFlaps(float duration=.35f)
    {
        if(flapsClosed || cartonFlaps==null || closedFlapPositions==null ||
            closedFlapRotations==null || cartonFlaps.Length!=closedFlapPositions.Length ||
            cartonFlaps.Length!=closedFlapRotations.Length)
            return;

        ShowOpenCartonFlaps();
        if(flapAnimation!=null) StopCoroutine(flapAnimation);
        flapAnimation=StartCoroutine(AnimateFlaps(Mathf.Max(.05f,duration)));
    }

    IEnumerator AnimateFlaps(float duration)
    {
        Vector3[] startPositions=new Vector3[cartonFlaps.Length];
        Quaternion[] startRotations=new Quaternion[cartonFlaps.Length];
        for(int i=0;i<cartonFlaps.Length;i++)
        {
            if(cartonFlaps[i]==null) continue;
            startPositions[i]=cartonFlaps[i].localPosition;
            startRotations[i]=cartonFlaps[i].localRotation;
        }

        float elapsed=0f;
        while(elapsed<duration)
        {
            elapsed+=Time.deltaTime;
            float t=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(elapsed/duration));
            for(int i=0;i<cartonFlaps.Length;i++)
            {
                Transform flap=cartonFlaps[i];
                if(flap==null) continue;
                flap.localPosition=Vector3.Lerp(startPositions[i],closedFlapPositions[i],t);
                flap.localRotation=Quaternion.Slerp(startRotations[i],closedFlapRotations[i],t);
            }
            yield return null;
        }

        for(int i=0;i<cartonFlaps.Length;i++)
        {
            if(cartonFlaps[i]==null) continue;
            cartonFlaps[i].localPosition=closedFlapPositions[i];
            cartonFlaps[i].localRotation=closedFlapRotations[i];
        }
        if(tapeStrip!=null) tapeStrip.SetActive(true);
        flapsClosed=true;
        flapAnimation=null;
    }
}
