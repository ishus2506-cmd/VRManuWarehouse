using UnityEngine;
using System;
using System.Collections.Generic;

[Serializable] public class OCRAEvent {
 public string action; public float time; public float massKg; public Vector3 position;
}
public class OCRAActionRecorder : MonoBehaviour {
 public Transform leftHand,rightHand,head;
 public float taskStartTime;
 public int completedCycles;
 public List<OCRAEvent> events=new List<OCRAEvent>();
 OCRABox active; float pickTime;
 void Start(){taskStartTime=Time.time;}
 public void BeginPick(OCRABox box){active=box;pickTime=Time.time;Log("GRIP_PICK",box);}
 public void EndPlace(OCRABox box){Log("RELEASE_PLACE",box);completedCycles++;active=null;}
 public void CancelPick(OCRABox box){if(box!=null)Log("PICK_RETURNED_TO_SOURCE",box);active=null;}
 void Log(string name,OCRABox b){events.Add(new OCRAEvent{action=name,time=Time.time-taskStartTime,massKg=b.massKg,position=b.transform.position});}
 public float CyclesPerMinute { get {float t=Mathf.Max(1f,Time.time-taskStartTime);return completedCycles*60f/t;} }
 public string ExportJson(){return JsonUtility.ToJson(new Wrapper{items=events.ToArray()},true);}
 [Serializable] class Wrapper{public OCRAEvent[] items;}
}
