using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Quest controller-grip interaction for the warehouse study cartons.
/// Either hand can pick up a carton; the second hand can join for a bilateral
/// lift. OCRABox owns the shared kinematic pose while one or both hands hold it.
/// </summary>
[DisallowMultipleComponent]
public sealed class XRHandBoxGrab : MonoBehaviour
{
    [Header("Tracked hand input")]
    public XRNode handNode = XRNode.RightHand;
    public Transform handVisual;
    [Min(0.03f)] public float grabRadius = 0.16f;
    public LayerMask grabbableMask = ~0;
    public OCRAActionRecorder recorder;
    public OCRAWorkCycleRecorder workCycleRecorder;
    public OCRAHandPose handPose;

    InputDevice device;
    OCRABox held;
    Rigidbody heldBody;
    bool wasPressed;
    bool wasPrimaryPressed;
    bool wasSecondaryPressed;
    bool wasTriggerPressed;
    bool pendingRelease;

    void Awake()
    {
        if(handPose==null)
            handPose=GetComponent<OCRAHandPose>();
    }

    void Update()
    {
        if(!device.isValid)
            device=InputDevices.GetDeviceAtXRNode(handNode);

        if(!device.isValid)
        {
            if(held!=null) Release(false);
            ResetButtonEdges();
            return;
        }

        if(!device.TryGetFeatureValue(CommonUsages.gripButton,out bool pressed))
        {
            if(held!=null) Release(false);
            ResetButtonEdges();
            return;
        }

        bool primary=device.TryGetFeatureValue(CommonUsages.primaryButton,out bool primaryValue) && primaryValue;
        bool secondary=device.TryGetFeatureValue(CommonUsages.secondaryButton,out bool secondaryValue) && secondaryValue;
        bool trigger=device.TryGetFeatureValue(CommonUsages.triggerButton,out float triggerValue) && triggerValue>.65f;

        if(pressed && !wasPressed && held==null)
            TryGrab();

        // Reveal the open carton flaps only after the tracked hand has lifted the
        // carton above the reusable tote rim, so the neighbouring stored carton is clear.
        if(held!=null && !held.FlapsWereRevealed && held.transform.position.y>1.50f)
            held.ShowOpenCartonFlaps();

        if(held!=null && primary && !wasPrimaryPressed && !held.manualOrientationRecorded)
        {
            held.RotateGripYaw(90f);
            held.manualOrientationRecorded=true;
            workCycleRecorder?.RegisterPhase("CARTON_ORIENTED_FOR_MANUAL_PACKING");
        }

        if(held!=null && secondary && !wasSecondaryPressed &&
            held.manualOrientationRecorded && !held.manualInspectionRecorded)
        {
            held.manualInspectionRecorded=true;
            workCycleRecorder?.RegisterPhase("MANUAL_VISUAL_QUALITY_INSPECTION");
        }

        if(held!=null && trigger && !wasTriggerPressed &&
            held.manualOrientationRecorded && held.manualInspectionRecorded && !held.manualCaseClosed)
        {
            held.manualCaseClosed=true;
            held.CloseCartonFlaps();
            workCycleRecorder?.RegisterPhase("MANUAL_CASE_CLOSURE_AND_TAPE");
        }

        if(!pressed && wasPressed && held!=null)
        {
            // A hand may detach while the other hand continues the bilateral lift.
            // The final hand holds the carton until orientation and flap closure are complete.
            if(held.HasOtherTrackedHand(handVisual))
                Release();
            else
                pendingRelease=true;
        }

        if(pendingRelease && !pressed && held!=null &&
            held.manualOrientationRecorded && held.manualInspectionRecorded &&
            held.manualCaseClosed && held.FlapsClosed)
        {
            pendingRelease=false;
            Release();
        }

        wasPressed=pressed;
        wasPrimaryPressed=primary;
        wasSecondaryPressed=secondary;
        wasTriggerPressed=trigger;
    }

    void ResetButtonEdges()
    {
        wasPressed=false;
        wasPrimaryPressed=false;
        wasSecondaryPressed=false;
        wasTriggerPressed=false;
        pendingRelease=false;
    }

    void TryGrab()
    {
        if(handVisual==null)
            return;

        bool isLeft=handNode==XRNode.LeftHand;
        Collider[] hits=Physics.OverlapSphere(handVisual.position,grabRadius,
            grabbableMask,QueryTriggerInteraction.Ignore);

        float bestDistance=float.MaxValue;
        OCRABox candidate=null;

        foreach(Collider hit in hits)
        {
            if(hit==null) continue;
            OCRABox box=hit.GetComponentInParent<OCRABox>();
            if(box==null || !box.CanAttachTrackedHand(handVisual,isLeft)) continue;

            Rigidbody body=box.GetComponent<Rigidbody>();
            if(body==null) continue;

            Vector3 toBox=box.transform.position-handVisual.position;
            float distance=toBox.sqrMagnitude;
            if(distance>.0001f && Physics.Raycast(handVisual.position,toBox.normalized,
                out RaycastHit obstruction,toBox.magnitude,Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore))
            {
                if(obstruction.collider.transform!=box.transform &&
                    !obstruction.collider.transform.IsChildOf(box.transform)) continue;
            }

            if(distance<bestDistance)
            {
                bestDistance=distance;
                candidate=box;
            }
        }

        if(candidate==null)
            return;

        bool alreadyHeld=candidate.held;
        if(!candidate.AttachTrackedHand(handVisual,isLeft))
            return;

        held=candidate;
        pendingRelease=false;
        heldBody=held.GetComponent<Rigidbody>();

        if(heldBody==null)
        {
            held.DetachTrackedHand(handVisual);
            held=null;
            return;
        }

        if(!alreadyHeld)
        {
            heldBody.linearVelocity=Vector3.zero;
            heldBody.angularVelocity=Vector3.zero;
            heldBody.isKinematic=true;
            held.held=true;
            held.manualOrientationRecorded=false;
            held.manualInspectionRecorded=false;
            held.manualCaseClosed=false;
            workCycleRecorder?.RegisterPickStart(held);
            recorder?.BeginPick(held);
        }
        else
        {
            // The other controller has joined the lift: record a true bilateral grip.
            workCycleRecorder?.RegisterPhase("BILATERAL_GRIP_ESTABLISHED");
        }

        handPose?.SetGripping(true);
    }

    void Release(bool recordPlace=true)
    {
        if(held==null)
            return;

        OCRABox released=held;
        Rigidbody body=heldBody;
        held=null;
        heldBody=null;

        released.DetachTrackedHand(handVisual);
        handPose?.SetGripping(false);

        // If the other hand still holds the carton, keep it kinematic and do not
        // write a place event yet. The final hand release completes the cycle.
        if(released.HasTrackedHands)
            return;

        released.held=false;
        if(body!=null)
        {
            body.linearVelocity=Vector3.zero;
            body.angularVelocity=Vector3.zero;
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            body.isKinematic=false;
            body.WakeUp();
        }

        if(recordPlace)
        {
            workCycleRecorder?.RegisterPhase("PLACE_AND_RELEASE");
            workCycleRecorder?.RegisterPlaceComplete(released);
            recorder?.EndPlace(released);
        }
    }

    void OnDisable()
    {
        // Do not leave the carton kinematic if a tracked hand component is disabled.
        if(held!=null)
            Release(false);
    }
}
