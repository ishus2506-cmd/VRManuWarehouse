using UnityEngine;
using UnityEngine.XR;
public class QuestTrackingRig : MonoBehaviour {
 public Transform head,leftHand,rightHand;
 void LateUpdate(){
   UpdateNode(XRNode.Head,head);
   UpdateNode(XRNode.LeftHand,leftHand);
   UpdateNode(XRNode.RightHand,rightHand);
 }
 void UpdateNode(XRNode node,Transform target){
   if(target==null)return; var d=InputDevices.GetDeviceAtXRNode(node);
   if(d.isValid && d.TryGetFeatureValue(CommonUsages.devicePosition,out Vector3 p) && d.TryGetFeatureValue(CommonUsages.deviceRotation,out Quaternion q)){
      target.localPosition=p;target.localRotation=q;
   }
 }
}
