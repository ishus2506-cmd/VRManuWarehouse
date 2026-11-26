#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

/// <summary>
/// Repairs only the worker approach and floor markings in the currently open OCRA scene.
/// No warehouse builder, equipment reconstruction, or project settings changes.
/// </summary>
public static class OCRAIndustrialWorkcellRefinement
{
    const string OldRouteRoot = "OCRA_WORKER_ROUTE_REFINEMENT";
    const string NewRootName = "OCRA_INDUSTRIAL_WORKER_ROUTE";
    static Material laneMat, edgeMat, reachMat, reachWarnMat;

    [MenuItem("OCRA Lab/Apply Industrial Worker Route and Workcell Access")]
    public static void Apply()
    {
        if (!EditorUtility.DisplayDialog("Industrial worker route",
            "This removes the previous zigzag route decorations, opens the worker's approach through the packing-cell barrier, " +
            "replaces filled reach discs with thin ergonomic reference rings, and creates a restrained floor route. " +
            "Structural columns and production equipment are not moved. Continue?",
            "Apply", "Cancel")) return;

        var scene=SceneManager.GetActiveScene();
        var oldRoot=GameObject.Find(OldRouteRoot);
        if(oldRoot!=null) Undo.DestroyObjectImmediate(oldRoot);
        var prior=GameObject.Find(NewRootName);
        if(prior!=null) Undo.DestroyObjectImmediate(prior);

        // Remove the old lane painted directly through the portal-column row.
        DestroyByName("MAIN_GREEN_PEDESTRIAN_SPINE");
        DestroyByName("Walkway edge marking");
        DestroyByName("SIGN_PEDESTRIAN_ONLY_/_KEEP_CLEAR");
        // Remove prior task-route decorations and oversized floor reach discs.
        DestroyByName("OCRA neutral reach reference");
        DestroyByName("OCRA extended reach reference");
        DestroyByName("Keep-clear floor boundary");

        // The original gate rails blocked the direct operator approach at x=4.
        // Remove only the single rail segment spanning x=4; leave all structural posts and guards.
        foreach(GameObject go in SceneObjects())
        {
            if(go==null || go.name!="OCRA cell barrier rail") continue;
            Vector3 p=go.transform.position;
            if(Mathf.Abs(p.x-4f)<.25f && Mathf.Abs(p.z+1.8f)<.25f)
                Undo.DestroyObjectImmediate(go);
        }

        laneMat=Mat("Industrial pedestrian floor coating",new Color(.075f,.20f,.13f),.0f);
        edgeMat=Mat("Pedestrian lane boundary marking",new Color(.88f,.84f,.68f),.0f);
        reachMat=Mat("Neutral reach reference",new Color(.10f,.34f,.22f),.0f);
        reachWarnMat=Mat("Extended reach reference",new Color(.70f,.43f,.09f),.0f);

        GameObject root=new GameObject(NewRootName);
        Undo.RegisterCreatedObjectUndo(root,"Create industrial worker route");

        // Straight, continuous perimeter pedestrian aisle. It is deliberately shifted
        // away from the structural portal columns; it does not weave around them.
        CreateFloorStrip(root.transform,"West perimeter pedestrian aisle",
            new Vector3(-19.55f,.018f,0f),new Vector3(1.10f,.018f,26.0f),laneMat);
        CreateFloorStrip(root.transform,"West aisle edge inner",
            new Vector3(-18.99f,.030f,0f),new Vector3(.025f,.012f,26.0f),edgeMat);
        CreateFloorStrip(root.transform,"West aisle edge wall",
            new Vector3(-20.11f,.030f,0f),new Vector3(.025f,.012f,26.0f),edgeMat);

        // A separate, direct operator approach from the existing spawn to the carton.
        // Smooth ribbon, not a zig-zag, arrow trail or floating text.
        Vector3[] taskPath={
            new Vector3(4f,.026f,-4.8f),
            new Vector3(4f,.026f,-3.7f),
            new Vector3(4f,.026f,-2.4f),
            new Vector3(4f,.026f,-1.8f),
            new Vector3(3.65f,.026f,-.95f),
            new Vector3(3.05f,.026f,-.35f),
            new Vector3(2.65f,.026f,.05f)
        };
        CreateRibbon(root.transform,"Operator approach to 5 kg pick station",taskPath,.82f,laneMat);

        // Reopen the red manual-cell boundary only at the operator gate and mark the crossing.
        CreateFloorStrip(root.transform,"Keep-clear boundary left of operator gate",
            new Vector3(1.95f,.035f,-2.15f),new Vector3(2.9f,.025f,.055f),Mat("Red boundary",new Color(.65f,.08f,.06f)));
        CreateFloorStrip(root.transform,"Keep-clear boundary right of operator gate",
            new Vector3(9.05f,.035f,-2.15f),new Vector3(8.9f,.025f,.055f),Mat("Red boundary",new Color(.65f,.08f,.06f)));
        for(int i=0;i<4;i++)
            CreateFloorStrip(root.transform,"Operator gate crossing stripe "+i,
                new Vector3(4f,.038f,-2.52f+i*.20f),new Vector3(.72f,.018f,.07f),edgeMat);

        // Ergonomic reach indicators become thin, unfilled rings at floor level.
        AddReachRing(root.transform,new Vector3(4f,.032f,-.25f),.50f,.012f,reachMat);
        AddReachRing(root.transform,new Vector3(4f,.034f,-.25f),.82f,.010f,reachWarnMat);
        AddReachRing(root.transform,new Vector3(10f,.032f,-.25f),.50f,.012f,reachMat);
        AddReachRing(root.transform,new Vector3(10f,.034f,-.25f),.82f,.010f,reachWarnMat);

        // Small, flush floor position marks; no giant labels or circles.
        CreateFloorStrip(root.transform,"Worker start position mark",
            new Vector3(4f,.04f,-4.7f),new Vector3(.42f,.018f,.035f),edgeMat);
        CreateFloorStrip(root.transform,"Pick position mark",
            new Vector3(2.65f,.04f,.25f),new Vector3(.42f,.018f,.035f),edgeMat);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorUtility.DisplayDialog("Workcell route refined",
            "The worker approach now has a clear opening through the barrier at x=4. " +
            "The direct route and restrained reach rings are added. Save the scene after reviewing it.",
            "OK");
    }

    static IEnumerable<GameObject> SceneObjects()
    {
        return Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None);
    }

    static void DestroyByName(string exactName)
    {
        foreach(GameObject go in SceneObjects())
            if(go!=null && go.name==exactName) Undo.DestroyObjectImmediate(go);
    }

    static Material Mat(string name,Color color,float metallic=0)
    {
        Shader s=Shader.Find("Universal Render Pipeline/Lit");
        if(s==null)s=Shader.Find("Standard");
        Material m=new Material(s); m.name=name; m.color=color;
        if(m.HasProperty("_Metallic"))m.SetFloat("_Metallic",metallic);
        return m;
    }

    static void CreateFloorStrip(Transform parent,string name,Vector3 center,Vector3 scale,Material mat)
    {
        GameObject g=GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(g,"Create "+name);
        g.name=name; g.transform.SetParent(parent,false);
        g.transform.position=center; g.transform.localScale=scale;
        g.GetComponent<Renderer>().sharedMaterial=mat;
        var c=g.GetComponent<Collider>(); if(c!=null)Undo.DestroyObjectImmediate(c);
    }

    static void CreateRibbon(Transform parent,string name,Vector3[] path,float width,Material mat)
    {
        List<Vector3> verts=new List<Vector3>();
        List<int> tris=new List<int>();
        // Linear interpolation with corner-aware perpendiculars keeps a clean, continuous strip.
        for(int i=0;i<path.Length;i++)
        {
            Vector3 before=path[Mathf.Max(0,i-1)];
            Vector3 after=path[Mathf.Min(path.Length-1,i+1)];
            Vector3 tangent=(after-before).normalized;
            Vector3 side=Vector3.Cross(Vector3.up,tangent).normalized*(width*.5f);
            verts.Add(path[i]-side); verts.Add(path[i]+side);
        }
        for(int i=0;i<path.Length-1;i++)
        {
            int a=i*2,b=a+1,c=a+2,d=a+3;
            tris.Add(a);tris.Add(c);tris.Add(b);
            tris.Add(b);tris.Add(c);tris.Add(d);
        }
        Mesh mesh=new Mesh(); mesh.name=name+" mesh";
        mesh.SetVertices(verts); mesh.SetTriangles(tris,0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        GameObject g=new GameObject(name);
        Undo.RegisterCreatedObjectUndo(g,"Create "+name);
        g.transform.SetParent(parent,false);
        var mf=g.AddComponent<MeshFilter>();mf.sharedMesh=mesh;
        var mr=g.AddComponent<MeshRenderer>();mr.sharedMaterial=mat;
    }

    static void AddReachRing(Transform parent,Vector3 center,float radius,float thickness,Material mat)
    {
        const int n=64;
        List<Vector3> v=new List<Vector3>(); List<int> t=new List<int>();
        float inner=radius-thickness*.5f,outer=radius+thickness*.5f;
        for(int i=0;i<=n;i++)
        {
            float a=(float)i/n*Mathf.PI*2f;
            float x=Mathf.Cos(a),z=Mathf.Sin(a);
            v.Add(new Vector3(x*inner,0,z*inner));
            v.Add(new Vector3(x*outer,0,z*outer));
        }
        for(int i=0;i<n;i++)
        {
            int a=i*2,b=a+1,c=a+2,d=a+3;
            t.Add(a);t.Add(c);t.Add(b);t.Add(b);t.Add(c);t.Add(d);
        }
        Mesh mesh=new Mesh();mesh.name="Ergonomic reach ring";mesh.SetVertices(v);mesh.SetTriangles(t,0);mesh.RecalculateNormals();
        GameObject g=new GameObject("Ergonomic reach ring "+radius.ToString("F2")+"m");
        Undo.RegisterCreatedObjectUndo(g,"Create ergonomic reach ring");
        g.transform.SetParent(parent,false);g.transform.position=center;
        g.AddComponent<MeshFilter>().sharedMesh=mesh;
        g.AddComponent<MeshRenderer>().sharedMaterial=mat;
    }
}
#endif
