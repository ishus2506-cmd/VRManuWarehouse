#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Structural preflight for the generated OCRA warehouse.
/// This checks named route elements, room envelope, pedestrian/column clearance,
/// and the manual carton's destination-tote clearance. It is not a substitute
/// for Play Mode, Unity build, or headset collision testing.
/// </summary>
public static class OCRAWarehouseLayoutDiagnostics
{
    const float InnerWest = -20.87f;
    const float InnerEast = 26.87f;
    const float InnerSouth = -14.87f;
    const float InnerNorth = 14.87f;

    [MenuItem("OCRA Lab/Diagnostics/Validate Warehouse Layout and Packing Clearances")]
    public static void Validate()
    {
        Scene scene=SceneManager.GetActiveScene();
        GameObject factory=GameObject.Find("FACTORY_01_PRODUCTION_AND_PACKING");
        if(!scene.IsValid() || !scene.isLoaded || factory==null)
        {
            EditorUtility.DisplayDialog("Warehouse layout diagnostics",
                "Open the generated OCRA_Manufacturing_Warehouse scene first. No checks were run.",
                "OK");
            return;
        }

        var passes=new List<string>();
        var failures=new List<string>();
        Transform root=factory.transform;

        Check(Find(root,"East insulated wall")!=null,"East wall exists in the extended east bay",passes,failures);
        Check(Find(root,"MAIN_GREEN_PEDESTRIAN_SPINE")!=null,"Continuous south-perimeter pedestrian aisle exists",passes,failures);
        Check(Find(root,"Pedestrian aisle access spur")!=null,"Packing-cell pedestrian access spurs exist",passes,failures);
        Check(Find(root,"Packing merge conveyor continuous belt")!=null,"Packing merge conveyor exists",passes,failures);
        Check(Find(root,"Accepted cartons into palletiser cell continuous belt")!=null,"Guarded palletiser infeed conveyor exists",passes,failures);
        Check(Find(root,"Palletiser transfer guard upper rail")!=null,"Palletiser side-transfer guard exists",passes,failures);
        Check(Find(root,"OCRA_PRODUCTION_LINE_CONTROLLER")!=null,"Independent production-line controller exists",passes,failures);
        Check(Find(root,"Barcode reader crossbar")!=null,"Automatic barcode reader arch exists",passes,failures);

        Check(Find(root,"Barcode terminal")==null && Find(root,"Barcode scanner pedestal")==null,
            "No repetitive handheld barcode station remains at the manual packing bench",passes,failures);
        Check(Find(root,"WIP tote on feed conveyor")==null,
            "No loose solid WIP totes block the powered pack-feed belt",passes,failures);
        Check(Find(root,"Process sequence board backing")==null,
            "No oversized process-sequence wall board is present in the generated scene",passes,failures);

        // Every painted route, hatch, boundary and anti-fatigue mat is visual-only.
        int visualFloorMarkings=0;
        foreach(Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if(!IsVisualFloorMarking(t.name)) continue;
            visualFloorMarkings++;
            if(t.GetComponent<Collider>()!=null)
                failures.Add("Visual floor marking has a physical collider: "+t.name);
        }
        Check(visualFloorMarkings>=20,
            "Floor route markings and standing mats are non-colliding visuals ("+visualFloorMarkings+" objects)",
            passes,failures);

        // Audit the complete equipment envelope, not just conveyors. Structural shell
        // members and loading-dock closures are excluded because they define the boundary.
        int auditedRenderers=0;
        foreach(Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if(IsBuildingShell(t.name)) continue;
            Renderer renderer=t.GetComponent<Renderer>();
            if(renderer==null) continue;
            auditedRenderers++;
            Bounds b=renderer.bounds;
            if(b.min.x<InnerWest-.05f || b.max.x>InnerEast+.05f ||
               b.min.z<InnerSouth-.05f || b.max.z>InnerNorth+.05f ||
               b.min.y<-.34f || b.max.y>9.10f)
                failures.Add("Equipment extends outside the factory shell: "+t.name+" bounds "+b);
        }
        Check(auditedRenderers>0,"Equipment renderer bounds audited against the factory shell ("+auditedRenderers+" objects)",
            passes,failures);

        // All generated continuous belts must remain within the hall's inside faces.
        int belts=0;
        foreach(Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if(!t.name.EndsWith("continuous belt")) continue;
            Renderer renderer=t.GetComponent<Renderer>();
            if(renderer==null) continue;
            belts++;
            Bounds b=renderer.bounds;
            if(b.min.x<InnerWest || b.max.x>InnerEast || b.min.z<InnerSouth || b.max.z>InnerNorth)
                failures.Add("Belt extends beyond the hall envelope: "+t.name+" bounds "+b);
        }
        Check(belts>=8,"Conveyor belt geometry found inside the hall envelope ("+belts+" runs)",passes,failures);

        // The full-length pedestrian spine must not overlap the portal-column row.
        Transform lane=Find(root,"MAIN_GREEN_PEDESTRIAN_SPINE");
        if(lane!=null)
        {
            Renderer laneRenderer=lane.GetComponent<Renderer>();
            bool clear=laneRenderer!=null;
            if(laneRenderer!=null)
            {
                Bounds laneBounds=laneRenderer.bounds;
                foreach(Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if(t.name!="Portal frame column") continue;
                    Renderer r=t.GetComponent<Renderer>();
                    if(r!=null && laneBounds.Intersects(r.bounds)) { clear=false; break; }
                }
            }
            Check(clear,"South pedestrian spine is clear of portal columns",passes,failures);
        }

        Physics.SyncTransforms();
        int cartonCount=0;
        int cellACartons=0;
        int cellBCartons=0;
        foreach(OCRABox carton in root.GetComponentsInChildren<OCRABox>(true))
        {
            if(carton==null || carton.transform.parent==null) continue;
            Transform cell=carton.transform.parent;
            if(!cell.name.StartsWith("PACK_CELL_")) continue;
            cartonCount++;
            if(cell.name=="PACK_CELL_A") cellACartons++;
            if(cell.name=="PACK_CELL_B") cellBCartons++;

            Collider boxCollider=carton.GetComponent<Collider>();
            if(boxCollider==null)
            {
                failures.Add(cell.name+": 5 kg carton has no collider");
                continue;
            }
            Vector3 target=cell.TransformPoint(new Vector3(1.55f,.985f,0f));
            Quaternion targetRotation=Quaternion.Euler(0f,cell.eulerAngles.y,0f);
            Vector3 halfExtents=boxCollider.bounds.extents*.94f;
            Collider[] hits=Physics.OverlapBox(target,halfExtents,targetRotation,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            string obstruction=null;
            foreach(Collider hit in hits)
            {
                if(hit==null) continue;
                if(hit.transform==carton.transform || hit.transform.IsChildOf(carton.transform)) continue;
                if(hit.name.StartsWith("Outfeed tote")) continue; // intended containment surfaces
                if(hit.transform==cell || hit.transform.IsChildOf(cell))
                {
                    obstruction=hit.name;
                    break;
                }
            }
            if(obstruction==null)
                passes.Add(cell.name+": 5 kg carton fits the outfeed tote placement volume");
            else
                failures.Add(cell.name+": destination placement overlaps "+obstruction);
        }
        Check(cartonCount>=4 && cellACartons>=2 && cellBCartons>=2,
            "Both manual packing cells contain two 5 kg study cartons (A="+cellACartons+", B="+cellBCartons+")",
            passes,failures);

        foreach(Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if(t.name!="Outfeed tote base" && t.name!="Packing cell A takeaway spur continuous belt" &&
                t.name!="Packing cell B takeaway spur continuous belt") continue;
            Renderer renderer=t.GetComponent<Renderer>();
            if(renderer==null) continue;
            if(t.name=="Outfeed tote base")
            {
                float toteTop=renderer.bounds.max.y;
                string cellName=t.parent!=null ? t.parent.name : "";
                Transform spur=Find(root,cellName=="PACK_CELL_A"
                    ? "Packing cell A takeaway spur continuous belt"
                    : "Packing cell B takeaway spur continuous belt");
                if(spur!=null)
                {
                    Renderer beltRenderer=spur.GetComponent<Renderer>();
                    float beltTop=beltRenderer.bounds.max.y;
                    Check(Mathf.Abs(toteTop-beltTop)<.015f,
                        cellName+": outfeed tote base is level with its takeaway conveyor",
                        passes,failures);
                }
            }
        }

        string report="Warehouse layout preflight\n\nPASS ("+passes.Count+")\n- "+
            string.Join("\n- ",passes)+"\n\nFAIL ("+failures.Count+")\n- "+
            (failures.Count==0 ? "None" : string.Join("\n- ",failures))+
            "\n\nThis is a structural preflight only. Complete Play Mode, Unity build, headset and real collision testing before relying on the result.";
        Debug.Log(report, factory);
        EditorUtility.DisplayDialog("Warehouse layout preflight",
            "Passed: "+passes.Count+"\nFailed: "+failures.Count+
            (failures.Count==0 ? "\n\nNo structural preflight failures found." : "\n\n"+string.Join("\n",failures)),
            "OK");
    }

    static bool IsVisualFloorMarking(string name)
    {
        return name=="MAIN_GREEN_PEDESTRIAN_SPINE" ||
            name.StartsWith("Pedestrian spine edge") ||
            name.StartsWith("Pedestrian aisle access spur") ||
            name.StartsWith("Pedestrian gate threshold stripe") ||
            name.StartsWith("Pedestrian access spur direction") ||
            name.Contains("floor boundary") ||
            name.Contains("location border") ||
            name.Contains("reach reference") ||
            name.Contains("observation boundary") ||
            name.Contains("calibration grid") ||
            name=="OCRA SOURCE position marker" ||
            name=="OCRA PLACE position marker" ||
            name=="OCRA operator standing mat" ||
            name=="Anti-fatigue mat" ||
            name.Contains("pinch-point hatch") ||
            name=="Pack conveyor portal warning floor line" ||
            name.Contains("process direction marking") ||
            name.Contains("takeaway direction marking") ||
            name.Contains("gate entry marking");
    }

    static bool IsBuildingShell(string name)
    {
        return name=="Continuous sealed factory slab 48x30m" ||
            name=="North insulated wall" || name=="South insulated wall" ||
            name=="West insulated wall" || name=="East insulated wall" ||
            name=="Portal frame column" || name=="Roof truss longitudinal" ||
            name=="Roof purlin" || name=="Rooflight panel" ||
            name=="Dock door opening frame" || name=="Dock shutter slats" ||
            name=="Shutter horizontal rib" || name=="Dock bumper L" || name=="Dock bumper R";
    }

    static Transform Find(Transform root,string exactName)
    {
        foreach(Transform t in root.GetComponentsInChildren<Transform>(true))
            if(t.name==exactName) return t;
        return null;
    }

    static void Check(bool condition,string message,List<string> passes,List<string> failures)
    {
        if(condition) passes.Add(message);
        else failures.Add(message);
    }
}
#endif
