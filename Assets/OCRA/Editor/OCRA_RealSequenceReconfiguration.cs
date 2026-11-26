#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

public static class OCRA_RealSequenceReconfiguration
{
    const string ROOT = "OCRA_REAL_SEQUENCE_RECONFIGURATION";
    static Transform root;
    static Material dark, steel, rollerMat, yellow, blue, concrete, green;

    [MenuItem("OCRA Lab/Repairs/Reconfigure Real Production Sequence (Preserve Existing Equipment)")]
    public static void Apply()
    {
        var scene = SceneManager.GetActiveScene();
        var factory = GameObject.Find("FACTORY_01_PRODUCTION_AND_PACKING");
        if (!scene.IsValid() || !scene.isLoaded || factory == null)
        {
            EditorUtility.DisplayDialog("OCRA sequence", "Open the existing OCRA_Manufacturing_Warehouse scene first. No changes made.", "OK");
            return;
        }

        // Strict preflight: do not guess if the key equipment is missing or already moved unexpectedly.
        string[] required = {
            "Packing merge conveyor continuous belt",
            "Inspection and sortation mainline continuous belt",
            "Automatic carton taper / sealer",
            "Sealer infeed roller",
            "Sealer outfeed roller",
            "Xray tunnel left side cabinet",
            "Barcode reader crossbar",
            "Palletizer left side upper rail",
            "Finished pallet outfeed rollers continuous belt"
        };
        var missing = new List<string>();
        foreach (var n in required) if (FindNamed(factory.transform, n) == null) missing.Add(n);
        if (missing.Count > 0)
        {
            EditorUtility.DisplayDialog("Sequence repair stopped",
                "The current scene does not match the expected warehouse baseline. No changes were made.\n\nMissing objects:\n- " +
                string.Join("\n- ", missing), "OK");
            return;
        }

        // Validate every sealer transform before any scene mutation. A mismatch aborts cleanly.
        if (!CanMoveExact(factory.transform, "Automatic carton taper / sealer", new Vector3(13.2f,1.15f,3f), new Vector3(7.4f,1.15f,6.1f)) ||
            !CanMoveExact(factory.transform, "Sealer infeed roller", new Vector3(12f,.78f,3f), new Vector3(6.2f,.78f,6.1f)) ||
            !CanMoveExact(factory.transform, "Sealer outfeed roller", new Vector3(14.4f,.78f,3f), new Vector3(8.6f,.78f,6.1f)) ||
            !CanMoveExact(factory.transform, "Label print and apply", new Vector3(13.2f,2f,2.4f), new Vector3(7.4f,2f,5.48f)))
        {
            EditorUtility.DisplayDialog("Sequence repair stopped",
                "The sealer or one of its associated parts is no longer at the known baseline position. No changes were made. This is a safety check to avoid moving an object that has already been modified.", "OK");
            return;
        }
        if (!CanMoveSet(factory.transform, "Carton sealer floor support leg", new Vector3(-5.8f,0f,3.1f),
            p => (Mathf.Abs(p.x-12.48f)<.03f || Mathf.Abs(p.x-13.92f)<.03f) && (Mathf.Abs(p.z-2.6f)<.03f || Mathf.Abs(p.z-3.4f)<.03f)) ||
            !CanMoveSet(factory.transform, "Carton sealer anchor foot", new Vector3(-5.8f,0f,3.1f),
            p => (Mathf.Abs(p.x-12.48f)<.03f || Mathf.Abs(p.x-13.92f)<.03f) && (Mathf.Abs(p.z-2.6f)<.03f || Mathf.Abs(p.z-3.4f)<.03f)))
        {
            EditorUtility.DisplayDialog("Sequence repair stopped",
                "The sealer support legs or anchor feet do not match the known four-point layout. No changes were made.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Reconfigure real production sequence",
            "This is a targeted physical layout reconfiguration. It moves only the existing sealer and its supports to the inspection conveyor line, reuses the existing pack-merge conveyor as the feed into the sealer, replaces the overlapping inspection conveyor section, adds a guarded carton transfer into the palletiser, removes only the rack row inside the robot cell, and adds a pallet lowering/outfeed transfer to finished-goods staging.\n\nIt does NOT rebuild the scene or touch the worker, XR, motion capture, packing benches, X-ray, barcode reader, reject spur, worker route, or safety logger. Save a GitHub commit/scene backup first.",
            "Apply sequence repair", "Cancel")) return;

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("OCRA real production sequence reconfiguration");

        DestroyOwnRoot();
        root = new GameObject(ROOT).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Create OCRA sequence reconfiguration");
        root.SetParent(factory.transform, false);
        root.localPosition = Vector3.zero;
        root.localRotation = Quaternion.identity;
        root.localScale = Vector3.one;

        dark = Mat("OCRA sequence dark steel", new Color(.10f,.12f,.14f), .55f);
        steel = Mat("OCRA sequence galvanised steel", new Color(.42f,.48f,.52f), .65f);
        rollerMat = Mat("OCRA sequence stainless rollers", new Color(.72f,.76f,.78f), .8f);
        yellow = Mat("OCRA sequence safety yellow", new Color(1f,.67f,.02f));
        blue = Mat("OCRA sequence machine blue", new Color(.035f,.16f,.32f));
        concrete = Mat("OCRA sequence dark concrete", new Color(.22f,.25f,.27f));
        green = Mat("OCRA sequence safety green", new Color(.04f,.40f,.17f));

        // 1) Both manual packing cells discharge to the shared pack conveyor.
        // The short roller spurs start at the rear edge of each existing outfeed tote.
        // Cell A joins the existing trunk; Cell B returns to the trunk from its east end.
        BuildConveyor("Packing cell A takeaway spur", new Vector3(5.35f,.78f,1.40f), new Vector3(5.35f,.78f,3.0f), .72f, .78f);
        BuildBallTransfer("Packing cell A takeaway merge", new Vector3(5.35f,.80f,3.0f), .72f);
        BuildConveyor("Packing cell B takeaway spur", new Vector3(11.35f,.78f,1.40f), new Vector3(11.35f,.78f,3.0f), .72f, .78f);
        BuildConveyor("Packing cell B return merge", new Vector3(11.35f,.78f,3.0f), new Vector3(9.0f,.78f,3.0f), .72f, .78f);
        BuildBallTransfer("Packing cell B merge transfer", new Vector3(9.0f,.80f,3.0f), .90f);

        // The existing vertical Packing merge conveyor remains in place and now feeds the sealer.
        // Hide the old direct-to-inspection bypass branch only; do not delete it.
        SetPrefixActive(factory.transform, "Pack outfeed conveyor", false);

        // Move the actual sealer assembly to the clear upstream position on the inspection line.
        // This creates a single straight process: sealer -> X-ray -> barcode -> accepted/reject split.
        MoveExact(factory.transform, "Automatic carton taper / sealer",
            new Vector3(13.2f,1.15f,3f), new Vector3(7.4f,1.15f,6.1f));
        MoveSetByDelta(factory.transform, "Carton sealer floor support leg", new Vector3(-5.8f,0f,3.1f),
            p => (Mathf.Abs(p.x-12.48f)<.03f || Mathf.Abs(p.x-13.92f)<.03f) && (Mathf.Abs(p.z-2.6f)<.03f || Mathf.Abs(p.z-3.4f)<.03f));
        MoveSetByDelta(factory.transform, "Carton sealer anchor foot", new Vector3(-5.8f,0f,3.1f),
            p => (Mathf.Abs(p.x-12.48f)<.03f || Mathf.Abs(p.x-13.92f)<.03f) && (Mathf.Abs(p.z-2.6f)<.03f || Mathf.Abs(p.z-3.4f)<.03f));
        MoveExact(factory.transform, "Sealer infeed roller", new Vector3(12f,.78f,3f), new Vector3(6.2f,.78f,6.1f));
        MoveExact(factory.transform, "Sealer outfeed roller", new Vector3(14.4f,.78f,3f), new Vector3(8.6f,.78f,6.1f));
        MoveExact(factory.transform, "Label print and apply", new Vector3(13.2f,2f,2.4f), new Vector3(7.4f,2f,5.48f));

        // The existing pack-merge conveyor ends at (9, 6.1). Extend it west to the moved sealer.
        BuildConveyor("Pack merge to sealer infeed", new Vector3(9f,.78f,6.1f), new Vector3(6.7f,.78f,6.1f), 1.0f, .78f);
        BuildBallTransfer("Pack merge 90 degree transfer", new Vector3(9f,.80f,6.1f), 1.0f);
        // Sealer outfeed roller ends at x=9.1; the mainline begins at x=9.1. No overlap.
        SetPrefixActive(factory.transform, "Inspection and sortation mainline", false);
        BuildConveyor("Sealer outfeed to Xray mainline", new Vector3(9.1f,.78f,6.1f), new Vector3(16f,.78f,6.1f), 1.0f, .78f);

        // 2) Open a controlled west-side product aperture into the palletiser.
        // Keep the existing fence rails and the posts at z=5 and z=7 as aperture jambs.
        CreatePalletiserSideAperture(factory.transform);
        BuildConveyor("Accepted cartons into palletiser cell", new Vector3(16f,.78f,6.1f), new Vector3(19.0f,.78f,6.1f), 1.0f, .78f);
        BuildGuardedCartonTunnel();

        // 3) Remove only the racking row that occupies the guarded palletiser footprint.
        DisableRackRowInsideCell(factory.transform);

        // 4) Extend the elevated pallet conveyor into the finished-goods staging row.
        // Pallet loads are raised onto the roller crown so the physical surfaces meet.
        BuildPalletOutfeedToStaging(factory.transform);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Undo.CollapseUndoOperations(undoGroup);

        EditorUtility.DisplayDialog("Production sequence reconfigured",
            "The physical sequence is now:\n\nPacking feed → merge transfer → carton sealer → X-ray → barcode → reject spur OR accepted transfer → guarded palletiser → pallet outfeed → elevated finished-goods staging rollers.\n\nThe sealer has been moved onto the inspection line. The rack row inside the palletiser cell has been disabled. Review from a top-down Scene view, then test product clearances and the worker route in Play mode.",
            "OK");
    }

    static Material Mat(string n, Color c, float metallic = 0f)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit");
        if (s == null) s = Shader.Find("Standard");
        if (s == null) return null;
        var m = new Material(s) { name=n, color=c };
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        return m;
    }

    static Transform FindNamed(Transform parent, string name)
    {
        foreach (var t in parent.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    static List<Transform> FindAllNamed(Transform parent, string name)
    {
        var list = new List<Transform>();
        foreach (var t in parent.GetComponentsInChildren<Transform>(true))
            if (t.name == name) list.Add(t);
        return list;
    }

    static void DestroyOwnRoot()
    {
        var old = GameObject.Find(ROOT);
        if (old != null) Undo.DestroyObjectImmediate(old);
    }

    static void SetPrefixActive(Transform parent, string prefix, bool active)
    {
        foreach (var t in parent.GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith(prefix))
            {
                Undo.RecordObject(t.gameObject, "Toggle old conveyor branch");
                t.gameObject.SetActive(active);
            }
    }

    static bool CanMoveExact(Transform parent, string name, Vector3 expected, Vector3 target)
    {
        var t=FindNamed(parent,name);
        return t!=null && (Vector3.Distance(t.position,expected)<.08f || Vector3.Distance(t.position,target)<.02f);
    }

    static bool CanMoveSet(Transform parent, string name, Vector3 delta, System.Predicate<Vector3> expectedPredicate)
    {
        var list=FindAllNamed(parent,name);
        if(list.Count!=4)return false;
        foreach(var t in list)
        {
            Vector3 p=t.position;
            if(!expectedPredicate(p) && !expectedPredicate(p-delta))return false;
        }
        return true;
    }

    static void MoveExact(Transform parent, string name, Vector3 expected, Vector3 target)
    {
        var t = FindNamed(parent, name);
        if (t == null) throw new System.Exception("Required object missing: " + name);
        if (Vector3.Distance(t.position, target) < .02f) return; // idempotent
        if (Vector3.Distance(t.position, expected) > .08f)
            throw new System.Exception("Object " + name + " is not at its expected baseline position. No safe automatic move is possible.");
        Undo.RecordObject(t, "Move existing sealer equipment");
        t.position = target;
    }

    static void MoveSetByDelta(Transform parent, string name, Vector3 delta, System.Predicate<Vector3> expectedPredicate)
    {
        var list = FindAllNamed(parent, name);
        if (list.Count != 4) throw new System.Exception("Expected four " + name + " objects; found " + list.Count + ".");
        foreach (var t in list)
        {
            Vector3 p = t.position;
            Vector3 target = p + delta;
            bool alreadyTarget = expectedPredicate(p - delta);
            if (alreadyTarget) continue;
            if (!expectedPredicate(p))
                throw new System.Exception("Unexpected transform on " + name + ". Aborting to protect the current scene.");
            Undo.RecordObject(t, "Move existing sealer support");
            t.position = target;
        }
    }

    static void CreatePalletiserSideAperture(Transform factory)
    {
        // Disable only the central post at z=6 and the vertical wires inside the transfer aperture.
        foreach (var t in factory.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Palletizer perimeter fence post" &&
                Mathf.Abs(t.position.x-16f)<.08f && Mathf.Abs(t.position.z-6f)<.08f)
            {
                Undo.RecordObject(t.gameObject, "Open palletiser transfer aperture");
                t.gameObject.SetActive(false);
            }
            if (t.name == "Palletizer left side mesh vertical wire" &&
                Mathf.Abs(t.position.x-16f)<.08f && t.position.z>5.05f && t.position.z<7.0f)
            {
                Undo.RecordObject(t.gameObject, "Open palletiser transfer aperture");
                t.gameObject.SetActive(false);
            }
            // The original full-length horizontal wires are replaced by two intact mesh panels,
            // leaving a 1.6 m-high guarded product aperture instead of deleting the whole side.
            if (t.name == "Palletizer left side horizontal mesh" && Mathf.Abs(t.position.x-16f)<.08f)
            {
                Undo.RecordObject(t.gameObject, "Split palletiser side mesh around transfer");
                t.gameObject.SetActive(false);
            }
        }

        for (float y=.30f; y<2.0f; y+=.18f)
        {
            Cube("Palletiser west fence mesh lower segment", new Vector3(16f,y,4.62f), new Vector3(.012f,.012f,1.20f), dark);
            Cube("Palletiser west fence mesh upper segment", new Vector3(16f,y,8.92f), new Vector3(.012f,.012f,4.10f), dark);
        }
    }

    static void BuildGuardedCartonTunnel()
    {
        float x0=16.05f, x1=19.0f, zL=5.43f, zR=6.77f;
        foreach (float z in new float[]{zL,zR})
        {
            Cube("Carton transfer tunnel lower yellow rail", new Vector3((x0+x1)*.5f,.20f,z), new Vector3(x1-x0,.10f,.07f), yellow);
            Cube("Carton transfer tunnel upper yellow rail", new Vector3((x0+x1)*.5f,2.08f,z), new Vector3(x1-x0,.10f,.07f), yellow);
            for (float x=x0+.08f; x<x1; x+=.22f)
                Cube("Carton transfer tunnel mesh upright", new Vector3(x,1.12f,z), new Vector3(.012f,1.72f,.012f), dark);
            for (float y=.38f; y<2.0f; y+=.16f)
                Cube("Carton transfer tunnel mesh rail", new Vector3((x0+x1)*.5f,y,z), new Vector3(x1-x0,.012f,.012f), dark);
        }
        Cube("Carton transfer tunnel roof rail left", new Vector3((x0+x1)*.5f,2.12f,zL), new Vector3(x1-x0,.08f,.08f), yellow);
        Cube("Carton transfer tunnel roof rail right", new Vector3((x0+x1)*.5f,2.12f,zR), new Vector3(x1-x0,.08f,.08f), yellow);
        for (float x=x0+.08f; x<x1; x+=.16f)
            Cube("Carton transfer tunnel roof mesh", new Vector3(x,2.08f,(zL+zR)*.5f), new Vector3(.012f,.012f,zR-zL), dark);
    }

    static void DisableRackRowInsideCell(Transform factory)
    {
        var rackNames = new HashSet<string> {
            "Selective rack upright","Rack base plate","Rack orange beam","Rack mesh deck",
            "Rack stored carton","Rack rear load stop","Rack end-of-aisle guard"
        };
        foreach (var t in factory.GetComponentsInChildren<Transform>(true))
        {
            if (!rackNames.Contains(t.name)) continue;
            Vector3 p=t.position;
            // The right rack row begins at x=16,z=6 and intrudes into the palletiser guard.
            if (p.x>=15.8f && p.x<=27.0f && p.z>=4.9f && p.z<=7.1f)
            {
                Undo.RecordObject(t.gameObject, "Remove rack row from palletiser cell");
                t.gameObject.SetActive(false);
            }
        }
    }

    static void BuildPalletOutfeedToStaging(Transform factory)
    {
        // Existing elevated pallet outfeed ends at z=0.6. Extend it to the finished-goods
        // staging row at z=-9, then use a transverse roller lane to serve all four pallet slots.
        BuildConveyor("Finished pallet outfeed extension", new Vector3(20f,.78f,.60f), new Vector3(20f,.78f,-8.9f), 1.35f, .78f);
        BuildBallTransfer("Finished pallet 90 degree staging transfer", new Vector3(20f,.80f,-8.9f), 1.35f);
        BuildConveyor("Finished goods pallet staging roller lane", new Vector3(20f,.78f,-8.9f), new Vector3(12.5f,.78f,-8.9f), 1.35f, .78f);

        // Raise only the four existing finished-goods pallet loads so their pallet bearers
        // sit on the 0.78 m roller crown. The yellow floor boundaries remain on the slab.
        foreach(var t in factory.GetComponentsInChildren<Transform>(true))
        {
            if(!t.name.StartsWith("Finished goods pallet")) continue;
            if(t.position.y<.50f)
            {
                Undo.RecordObject(t,"Place finished-goods pallet on roller staging lane");
                t.position += new Vector3(0,.77f,0);
            }
        }
        // Leave the discharge end open; the first pallet position begins immediately beyond it.
    }

    static void BuildBallTransfer(string name, Vector3 center, float width)
    {
        Cube(name+" transfer deck", center+Vector3.down*.07f, new Vector3(width,.12f,width), steel);
        int n=3;
        for(int x=0;x<n;x++) for(int z=0;z<n;z++)
        {
            Vector3 p=center+new Vector3((x-1)*.30f,.015f,(z-1)*.30f);
            var ball=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name=name+" stainless ball unit";
            ball.transform.SetParent(root,false);
            ball.transform.position=p;
            ball.transform.localScale=Vector3.one*.085f;
            var r=ball.GetComponent<Renderer>(); if(r!=null && rollerMat!=null)r.sharedMaterial=rollerMat;
            Undo.RegisterCreatedObjectUndo(ball,"Create roller transfer ball");
        }
    }

    static void BuildConveyor(string name, Vector3 start, Vector3 end, float width, float topY)
    {
        Vector3 delta=end-start;
        bool alongX=Mathf.Abs(delta.x)>=Mathf.Abs(delta.z);
        float len=delta.magnitude;
        if(len<.12f)return;
        Vector3 mid=(start+end)*.5f;
        float bedY=topY-.065f;
        Cube(name+" roller bed",new Vector3(mid.x,bedY,mid.z),
            alongX?new Vector3(len,.13f,width):new Vector3(width,.13f,len),dark);
        for(int side=-1;side<=1;side+=2)
        {
            Vector3 p=mid+(alongX?new Vector3(0,.015f,side*(width*.5f+.035f)):new Vector3(side*(width*.5f+.035f),.015f,0));
            Cube(name+" side rail",p,alongX?new Vector3(len,.18f,.07f):new Vector3(.07f,.18f,len),steel);
        }
        int count=Mathf.Max(3,Mathf.CeilToInt(len/.22f));
        for(int i=0;i<=count;i++)
        {
            float t=(float)i/count;
            Vector3 p=Vector3.Lerp(start,end,t); p.y=topY-.09f;
            var r=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            r.name=name+" stainless roller";
            r.transform.SetParent(root,false);
            r.transform.position=p;
            r.transform.localScale=new Vector3(.075f,width*.94f,.075f);
            r.transform.rotation=alongX?Quaternion.Euler(90,0,0):Quaternion.Euler(0,0,90);
            var rr=r.GetComponent<Renderer>(); if(rr!=null&&rollerMat!=null)rr.sharedMaterial=rollerMat;
            Undo.RegisterCreatedObjectUndo(r,"Create conveyor roller");
        }
        // Full-height legs, cross members and anchor plates. The lower pallet conveyor uses short plinths.
        int supports=Mathf.Max(2,Mathf.CeilToInt(len/1.15f));
        for(int i=0;i<=supports;i++)
        {
            Vector3 p=Vector3.Lerp(start,end,(float)i/supports);
            if(topY>.4f)
            {
                foreach(int side in new int[]{-1,1})
                {
                    Vector3 q=p+(alongX?new Vector3(0,0,side*width*.40f):new Vector3(side*width*.40f,0,0));
                    Cube(name+" floor support leg",new Vector3(q.x,(topY-.10f)*.5f,q.z),new Vector3(.09f,topY-.10f,.09f),dark);
                    Cube(name+" foot plate",new Vector3(q.x,.035f,q.z),new Vector3(.22f,.07f,.22f),steel);
                }
                Cube(name+" cross member",new Vector3(p.x,topY-.17f,p.z),
                    alongX?new Vector3(.10f,.10f,width+.18f):new Vector3(width+.18f,.10f,.10f),steel);
            }
            else
            {
                Cube(name+" low roller plinth",new Vector3(p.x,.07f,p.z),
                    alongX?new Vector3(.12f,.14f,width+.12f):new Vector3(width+.12f,.14f,.12f),steel);
            }
        }
    }

    static GameObject Cube(string name, Vector3 pos, Vector3 size, Material mat)
    {
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name=name; g.transform.SetParent(root,false);
        g.transform.position=pos; g.transform.localScale=size;
        var r=g.GetComponent<Renderer>(); if(r!=null&&mat!=null)r.sharedMaterial=mat;
        Undo.RegisterCreatedObjectUndo(g,"Create OCRA process equipment");
        return g;
    }
}
#endif
