using UnityEngine;
public class SafetyZoneEvent : MonoBehaviour {
 public string hazardName="Restricted machine zone";
 void OnTriggerEnter(Collider other){if(other.CompareTag("Player")) SafetyEventLog.Record("ZONE_ENTRY",hazardName);}
}
public static class SafetyEventLog {
 public static System.Collections.Generic.List<string> events=new System.Collections.Generic.List<string>();
 public static void Record(string code,string detail){events.Add(Time.time.ToString("F2")+","+code+","+detail);}
}
