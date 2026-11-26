using System;
using System.IO;
using UnityEngine;

/// <summary>Records worker entry/exit exposure events for later analysis. This is event logging, not a validated ergonomic score.</summary>
public class OCRAZoneAssessmentLogger : MonoBehaviour
{
    public string zoneCode = "UNSPECIFIED_ZONE";
    public string zoneDescription = "Assessment zone";
    static string outputPath;
    bool inside;
    float enteredAt;
    string participant = "P01";

    void Awake()
    {
        if (string.IsNullOrEmpty(outputPath))
        {
            string dir=Path.Combine(Application.persistentDataPath,"OCRA_Assessment");
            Directory.CreateDirectory(dir);
            outputPath=Path.Combine(dir,"OCRA_ZoneEvents_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+".csv");
            File.AppendAllText(outputPath,"timestamp,participant,zone_code,event,duration_seconds,description\n");
        }
    }
    void OnTriggerEnter(Collider other)
    {
        if(!IsWorker(other))return;
        inside=true; enteredAt=Time.time;
        Write("ENTER",0f);
    }
    void OnTriggerExit(Collider other)
    {
        if(!inside || !IsWorker(other))return;
        float duration=Mathf.Max(0,Time.time-enteredAt); inside=false;
        Write("EXIT",duration);
    }
    bool IsWorker(Collider c)
    {
        if(c==null)return false;
        Transform t=c.transform;
        while(t!=null)
        {
            string n=t.name.ToLowerInvariant();
            if(n.Contains("xr_origin") || n.Contains("player") || n.Contains("worker") || n.Contains("camera"))return true;
            t=t.parent;
        }
        return false;
    }
    void Write(string evt,float duration)
    {
        if(string.IsNullOrEmpty(outputPath))return;
        string row=string.Format(System.Globalization.CultureInfo.InvariantCulture,"{0},{1},{2},{3},{4:F3},\"{5}\"\n",DateTime.Now.ToString("o"),participant,zoneCode,evt,duration,(zoneDescription??"").Replace("\"","'"));
        try{File.AppendAllText(outputPath,row);}catch(Exception e){Debug.LogWarning("OCRA zone event write failed: "+e.Message);}
    }
    void OnDisable()
    {
        if(inside){Write("EXIT_SCENE_END",Mathf.Max(0,Time.time-enteredAt));inside=false;}
    }
}
