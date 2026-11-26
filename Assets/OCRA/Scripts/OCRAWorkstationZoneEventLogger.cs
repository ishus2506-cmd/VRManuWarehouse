using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// Logs worker entry/exit duration for an assessment zone.
/// This is exposure/event data, not an automatic OCRA score.
/// </summary>
public class OCRAWorkstationZoneEventLogger : MonoBehaviour
{
    public string zoneCode = "UNSPECIFIED";
    public string zoneDescription = "Assessment zone";
    public string participantCode = "P01";

    static string outputPath;
    readonly HashSet<Collider> occupants = new HashSet<Collider>();
    float enteredAt;

    void Awake()
    {
        EnsureFile();
    }

    static void EnsureFile()
    {
        if (!string.IsNullOrEmpty(outputPath)) return;
        string dir=Path.Combine(Application.persistentDataPath,"OCRA_Assessment");
        Directory.CreateDirectory(dir);
        outputPath=Path.Combine(dir,"OCRA_WorkerZoneEvents_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+".csv");
        File.AppendAllText(outputPath,"timestamp,participant,zone_code,event,duration_seconds,description\n");
    }

    void OnTriggerEnter(Collider other)
    {
        if (!IsWorker(other)) return;
        bool wasEmpty=occupants.Count==0;
        occupants.Add(other);
        if(wasEmpty && occupants.Count>0)
        {
            enteredAt=Time.time;
            Write("ENTER",0f);
        }
    }

    void OnTriggerExit(Collider other)
    {
        if(!occupants.Remove(other) || occupants.Count>0) return;
        Write("EXIT",Mathf.Max(0f,Time.time-enteredAt));
    }

    bool IsWorker(Collider c)
    {
        if(c==null) return false;
        Transform t=c.transform;
        while(t!=null)
        {
            string n=t.name.ToLowerInvariant();
            if(n.Contains("xr_origin") || n.Contains("player") || n.Contains("worker") ||
               n.Contains("camera") || n.Contains("charactercontroller")) return true;
            t=t.parent;
        }
        return false;
    }

    void Write(string evt,float duration)
    {
        try
        {
            EnsureFile();
            string desc=(zoneDescription??"").Replace("\"","'");
            string row=string.Format(CultureInfo.InvariantCulture,
                "{0},{1},{2},{3},{4:F3},\"{5}\"\n",
                DateTime.Now.ToString("o"),participantCode,zoneCode,evt,duration,desc);
            File.AppendAllText(outputPath,row);
        }
        catch(Exception e){ Debug.LogWarning("OCRA zone event logging failed: "+e.Message); }
    }

    void OnDisable()
    {
        if(occupants.Count>0)
        {
            Write("EXIT_SCENE_END",Mathf.Max(0f,Time.time-enteredAt));
            occupants.Clear();
        }
    }
}
