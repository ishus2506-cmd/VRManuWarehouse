#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Non-destructive physical flow refinement. Does not rebuild or move existing warehouse equipment.</summary>
public static class OCRA_Physical_ProcessFlow_Refinement
{
    const string AddRoot = "OCRA_PHYSICAL_FLOW_REFINEMENT";
    const string SequenceRoot = "OCRA_PROCESS_SEQUENCE_AND_ASSESSMENT_ADDITIONS";
    static Transform root;
    static Material frame, roller, yellow, belt, blue, dark;

    [MenuItem("OCRA Lab/Layout Improvements/Replace Sequence Labels With Physical Flow (SAFE)")]
    public static void Apply()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || GameObject.Find("FACTORY_01_PRODUCTION_AND_PACKING") == null)
        {
            EditorUtility.DisplayDialog("OCRA flow refinement", "Open the existing OCRA_Manufacturing_Warehouse scene first. Nothing was changed.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Physical process-flow refinement",
            "Removes the previous sequence boards/arrows, hides process TextMesh labels, and adds conveyor connections for receiving, accepted inspection output and pallet outfeed. Existing machinery, worker, route, XR and controllers are not moved or rebuilt.",
            "Apply safely", "Cancel")) return;

        // Remove only the previous sequence-addition root's visual clutter; retain its assessment triggers.
        var oldSequence = GameObject.Find(SequenceRoot);
        if (oldSequence != null)
        {
            for (int i = oldSequence.transform.childCount - 1; i >= 0; --i)
            {
                var child = oldSequence.transform.GetChild(i);
                if (child.name.StartsWith("Sequence sign") || child.name == "OCRA sequence sign text" || child.name.StartsWith("Flow link"))
                    Undo.DestroyObjectImmediate(child.gameObject);
            }
        }
        // Remove only process/sequence labels. Safety-related labels and the rest of the scene stay intact.
        var factory = GameObject.Find("FACTORY_01_PRODUCTION_AND_PACKING");
        foreach (var tm in factory.GetComponentsInChildren<TextMesh>(true))
        {
            string t = (tm.text ?? "").ToUpperInvariant();
            if (t.Contains("MANUAL PACKING") || t.Contains("OCRA TASK") || t.Contains("RECEIVING") ||
                t.Contains("INFEED") || t.Contains("ORIENTATION") || t.Contains("SEALING") ||
                t.Contains("LABEL APPLICATION") || t.Contains("X-RAY") || t.Contains("BARCODE INSPECTION") ||
                t.Contains("REJECT QUARANTINE") || t.Contains("PALLETISING") || t.Contains("OUTBOUND") ||
                t == "PICK" || t == "PLACE" || t.Contains("MOCAP ORIGIN"))
                Undo.DestroyObjectImmediate(tm.gameObject);
        }

        var previous = GameObject.Find(AddRoot);
        if (previous != null) Undo.DestroyObjectImmediate(previous);
        root = new GameObject(AddRoot).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Add physical process flow connections");
        root.position = Vector3.zero;
        frame = Mat("OCRA flow galvanised frame", new Color(.27f,.32f,.35f), .65f);
        roller = Mat("OCRA flow stainless rollers", new Color(.58f,.62f,.64f), .82f);
        yellow = Mat("OCRA flow safety yellow", new Color(1f,.68f,.02f));
        belt = Mat("OCRA flow dark conveyor belt", new Color(.075f,.085f,.09f));
        blue = Mat("OCRA flow machine blue", new Color(.035f,.16f,.31f));
        dark = Mat("OCRA flow dark steel", new Color(.09f,.11f,.13f), .55f);

        // Receiving: connect the nearest inbound pallet buffer to the existing infeed conveyor.
        Conveyor("Receiving pallet transfer spur", new Vector3(-10.6f,.78f,-5.45f), new Vector3(-10.6f,.78f,-2.5f), .92f);
        // Accepted product: extend the inspection mainline into the palletiser's existing guarded transfer tunnel.
        Conveyor("Accepted product turn leg", new Vector3(16f,.78f,6.1f), new Vector3(16f,.78f,4f), .92f);
        Conveyor("Accepted product palletiser feed", new Vector3(16f,.78f,4f), new Vector3(20f,.78f,4f), 1.12f);
        // Pallet outfeed: carry completed loads clear of the guarded tunnel toward finished-goods staging.
        Conveyor("Palletiser finished pallet outfeed", new Vector3(20f,.78f,2.9f), new Vector3(20f,.78f,-7.55f), 1.28f);
        // Low roller accumulation/transfer deck aligns the outfeed with the existing finished-goods buffer.
        Deck("Finished pallet accumulation transfer deck", new Vector3(19.55f,.80f,-7.8f), new Vector3(1.55f,.16f,1.15f));
        // The existing reject spur and collection bin already form a separate reject path; retain them unchanged.

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Physical flow refinement applied",
            "Sequence boards and process labels were removed. New physical conveyor connections were added at receiving, accepted inspection output, palletiser feed and finished-pallet outfeed. Inspect the full layout in Scene view before Play mode.", "OK");
    }

    static Material Mat(string n, Color c, float metallic=0f)
    {
        var s = Shader.Find("Universal Render Pipeline/Lit"); if (s == null) s = Shader.Find("Standard");
        if (s == null) return null;
        var m = new Material(s) { name=n, color=c };
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        return m;
    }
    static GameObject Cube(string n, Vector3 p, Vector3 s, Material m, Transform parent=null)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name=n; g.transform.SetParent(parent ? parent : root, false);
        g.transform.position=p; g.transform.localScale=s; if (m != null) g.GetComponent<Renderer>().sharedMaterial=m; return g;
    }
    static void Conveyor(string name, Vector3 a, Vector3 b, float width)
    {
        Vector3 delta=b-a; float length=delta.magnitude; if (length < .05f) return;
        Vector3 dir=delta.normalized; Vector3 side=Vector3.Cross(Vector3.up,dir).normalized;
        Vector3 mid=(a+b)*.5f;
        // Continuous roller bed and two structural side rails.
        var bed=Cube(name+" roller bed", mid+Vector3.down*.025f, new Vector3(width,.10f,length), belt);
        bed.transform.rotation=Quaternion.LookRotation(dir,Vector3.up);
        for (int s=-1;s<=1;s+=2)
        {
            var rail=Cube(name+" side rail", mid+side*(s*(width*.5f+.035f))+Vector3.down*.005f,
                new Vector3(.07f,.14f,length), frame); rail.transform.rotation=Quaternion.LookRotation(dir,Vector3.up);
        }
        int count=Mathf.Max(2,Mathf.FloorToInt(length/.34f));
        for(int i=0;i<=count;i++)
        {
            float u=(float)i/count; Vector3 p=Vector3.Lerp(a,b,u); p.y=.845f;
            var r=GameObject.CreatePrimitive(PrimitiveType.Cylinder); r.name=name+" roller"; r.transform.SetParent(root,false);
            r.transform.position=p; r.transform.rotation=Quaternion.FromToRotation(Vector3.up,side);
            r.transform.localScale=new Vector3(.055f,width-.10f,.055f);
            if(roller!=null) r.GetComponent<Renderer>().sharedMaterial=roller;
        }
        // Floor-mounted supports at regular intervals.
        int legs=Mathf.Max(1,Mathf.CeilToInt(length/1.6f));
        for(int i=0;i<=legs;i++)
        {
            Vector3 p=Vector3.Lerp(a,b,(float)i/legs); p.y=.40f;
            foreach(int s in new int[]{-1,1})
            {
                Vector3 lp=p+side*(s*(width*.34f));
                Cube(name+" support leg",lp,new Vector3(.075f,.78f,.075f),dark);
                Cube(name+" anchor foot",new Vector3(lp.x,.045f,lp.z),new Vector3(.22f,.07f,.22f),frame);
            }
        }
    }
    static void Deck(string name, Vector3 center, Vector3 size)
    {
        Cube(name+" frame",center+Vector3.down*.10f,new Vector3(size.x,.16f,size.z),frame);
        int n=7;
        for(int i=0;i<n;i++)
        {
            float z=center.z-size.z*.42f+i*(size.z*.84f/(n-1));
            var r=GameObject.CreatePrimitive(PrimitiveType.Cylinder); r.name=name+" roller"; r.transform.SetParent(root,false);
            r.transform.position=new Vector3(center.x,.845f,z); r.transform.rotation=Quaternion.Euler(0,0,90);
            r.transform.localScale=new Vector3(.055f,size.x-.12f,.055f); if(roller!=null)r.GetComponent<Renderer>().sharedMaterial=roller;
        }
        foreach(float x in new float[]{center.x-size.x*.32f,center.x+size.x*.32f})
            foreach(float z in new float[]{center.z-size.z*.32f,center.z+size.z*.32f})
                Cube(name+" leg",new Vector3(x,.40f,z),new Vector3(.08f,.78f,.08f),dark);
    }
}
#endif
