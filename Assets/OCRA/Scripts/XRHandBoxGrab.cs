using UnityEngine;
using UnityEngine.XR;
using System.Collections.Generic;

public class XRHandBoxGrab : MonoBehaviour {
    [Header("Tracked hand input (Quest controller grip; hand tracking can drive the same grip state through Meta integration)")]
    public XRNode handNode = XRNode.RightHand;
    public Transform handVisual;
    public float grabRadius = 0.16f;
    public LayerMask grabbableMask = ~0;
    public OCRAActionRecorder recorder;
    InputDevice device;
    OCRABox held;
    Rigidbody heldBody;
    Vector3 localHoldOffset;
    Quaternion localHoldRotation;
    bool wasPressed;

    void Update(){
        if(!device.isValid) device=InputDevices.GetDeviceAtXRNode(handNode);
        if(device.isValid && device.TryGetFeatureValue(CommonUsages.gripButton,out bool pressed)){
            if(pressed && !wasPressed && held==null) TryGrab();
            if(!pressed && wasPressed && held!=null) Release();
            wasPressed=pressed;
        }
        if(held!=null && handVisual!=null){
            held.transform.position=handVisual.TransformPoint(localHoldOffset);
            held.transform.rotation=handVisual.rotation*localHoldRotation;
        }
    }
    void TryGrab(){
        if(handVisual==null)return;
        var hits=Physics.OverlapSphere(handVisual.position,grabRadius,grabbableMask);
        float best=float.MaxValue; OCRABox candidate=null;
        foreach(var h in hits){var b=h.GetComponentInParent<OCRABox>(); if(b==null||b.held)continue; float d=(b.transform.position-handVisual.position).sqrMagnitude;if(d<best){best=d;candidate=b;}}
        if(candidate==null)return;
        held=candidate; held.held=true; heldBody=held.GetComponent<Rigidbody>();
        heldBody.isKinematic=true; localHoldOffset=handVisual.InverseTransformPoint(held.transform.position);
        localHoldRotation=Quaternion.Inverse(handVisual.rotation)*held.transform.rotation;
        recorder?.BeginPick(held);
    }
    void Release(){
        if(held==null)return;
        var box=held; box.held=false; heldBody.isKinematic=false;
        recorder?.EndPlace(box); held=null;heldBody=null;
    }
}
