using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.IO;

public static class OCRAWarehouseBuilder {
 const string ScenePath="Assets/OCRA/Scenes/OCRA_Manufacturing_Warehouse.unity";
 static Material mat(string name, Color c, float metallic=0f){
   var m=new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
   m.name=name;m.color=c;m.SetFloat("_Metallic",metallic);return m;
 }
 static GameObject cube(string n, Vector3 p, Vector3 s, Material m, Transform parent=null){
   var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=n;g.transform.SetParent(parent);g.transform.position=p;g.transform.localScale=s;
   if(m)g.GetComponent<Renderer>().sharedMaterial=m;return g;
 }
 static GameObject cyl(string n,Vector3 p,Vector3 s,Material m,Transform parent=null){
   var g=GameObject.CreatePrimitive(PrimitiveType.Cylinder);g.name=n;g.transform.SetParent(parent);g.transform.position=p;g.transform.localScale=s;if(m)g.GetComponent<Renderer>().sharedMaterial=m;return g;
 }
 static void label(string text,Vector3 p,float size,Color c,Transform parent=null){
   var g=new GameObject("SIGN_"+text.Replace(" ","_"));g.transform.SetParent(parent);g.transform.position=p;
   var tm=g.AddComponent<TextMesh>();tm.text=text;tm.fontSize=72;tm.characterSize=size;tm.anchor=TextAnchor.MiddleCenter;tm.alignment=TextAlignment.Center;tm.color=c;
 }
 [MenuItem("OCRA Lab/Build NEW Manufacturing Warehouse")]
 public static void Build(){
   EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
   if(!Directory.Exists("Assets/OCRA/Materials"))Directory.CreateDirectory("Assets/OCRA/Materials");
   var floor=mat("Epoxy concrete",new Color(.34f,.37f,.39f));
   var wall=mat("Insulated factory wall",new Color(.68f,.70f,.70f));
   var steel=mat("Galvanised structural steel",new Color(.32f,.37f,.41f),.72f);
   var orange=mat("Safety orange",new Color(1f,.32f,.025f));
   var blue=mat("Rack blue",new Color(.05f,.20f,.43f));
   var yellow=mat("Safety yellow",new Color(1f,.78f,.03f));
   var green=mat("Pedestrian green",new Color(.06f,.42f,.17f));
   var belt=mat("Conveyor belt",new Color(.09f,.10f,.11f));
   var carton=mat("Corrugated carton",new Color(.55f,.34f,.16f));
   var white=mat("Line marking",new Color(.92f,.92f,.84f));
   var red=mat("Emergency red",new Color(.75f,.025f,.02f));
   var root=new GameObject("OCRA_MANUFACTURING_FACILITY");
   // 36 x 24 m production/warehouse hall; all dimensions explicitly design assumptions pending survey.
   cube("Reinforced epoxy floor",new Vector3(0,-.12f,0),new Vector3(36,.24f,24),floor,root.transform);
   cube("North insulated wall",new Vector3(0,4.5f,12),new Vector3(36,9,.25f),wall,root.transform);
   cube("South insulated wall",new Vector3(0,4.5f,-12),new Vector3(36,9,.25f),wall,root.transform);
   cube("West insulated wall",new Vector3(-18,4.5f,0),new Vector3(.25f,9,24),wall,root.transform);
   cube("East insulated wall",new Vector3(18,4.5f,0),new Vector3(.25f,9,24),wall,root.transform);
   // roof trusses and columns
   for(int x=-15;x<=15;x+=6){
     for(int z=-9;z<=9;z+=6) cube("Steel column",new Vector3(x,3.8f,z),new Vector3(.22f,7.6f,.22f),steel,root.transform);
     cube("Roof truss beam",new Vector3(x,7.65f,0),new Vector3(.18f,.22f,23.5f),steel,root.transform);
   }
   for(int z=-9;z<=9;z+=6) cube("Longitudinal roof beam",new Vector3(0,7.55f,z),new Vector3(35.5f,.18f,.18f),steel,root.transform);
   // high-bay pallet racking: 3 double-sided rows, 4 bays, 3 beam levels
   for(int row=0;row<3;row++){
     float z=-7.5f+row*4.2f;
     for(int side=-1;side<=1;side+=2){
       float zz=z+side*.62f;
       for(int bay=0;bay<=4;bay++){
         float x=-12+bay*6;
         cube("Rack upright",new Vector3(x,2.8f,zz),new Vector3(.12f,5.6f,.12f),blue,root.transform);
         cube("Upright foot plate",new Vector3(x,.08f,zz),new Vector3(.42f,.12f,.42f),steel,root.transform);
       }
       for(int level=0;level<3;level++){
         float y=1.0f+level*1.65f;
         for(int bay=0;bay<4;bay++){
           float x=-9+bay*6;
           cube("Rack load beam",new Vector3(x,y,zz),new Vector3(5.8f,.12f,.12f),orange,root.transform);
           cube("Wire mesh deck",new Vector3(x,y-.10f,z),new Vector3(5.75f,.045f,1.25f),steel,root.transform);
           for(int pallet=0;pallet<2;pallet++){
             float px=x-1.35f+pallet*2.7f;
             cube("Euro pallet 1200x800",new Vector3(px,y+.18f,z),new Vector3(1.2f,.14f,.8f),carton,root.transform);
             for(int tier=0;tier<2;tier++) cube("Stored carton tote",new Vector3(px,y+.55f+tier*.42f,z),new Vector3(.95f,.62f,.68f),carton,root.transform);
           }
         }
       }
     }
   }
   // powered conveyor trunk and accumulation rollers
   for(int x=-13;x<=13;x+=1){
     cube("Conveyor roller",new Vector3(x,.92f,2.2f),new Vector3(.08f,.08f,1.0f),steel,root.transform);
   }
   cube("Powered belt conveyor",new Vector3(0,.78f,2.2f),new Vector3(28,.16f,.92f),belt,root.transform);
   cube("Conveyor side rail L",new Vector3(0,1.02f,1.68f),new Vector3(28,.16f,.08f),steel,root.transform);
   cube("Conveyor side rail R",new Vector3(0,1.02f,2.72f),new Vector3(28,.16f,.08f),steel,root.transform);
   // Manual pick/pack cell
   var station=cube("PACKING_BENCH_900mm",new Vector3(4,.9f,-1.5f),new Vector3(2.4f,.12f,1.2f),steel,root.transform);
   for(int dx=-1;dx<=1;dx+=2)for(int dz=-1;dz<=1;dz+=2)cube("Bench leg",new Vector3(4+dx*1.05f,.44f,-1.5f+dz*.48f),new Vector3(.08f,.9f,.08f),steel,root.transform);
   cube("Packing mat",new Vector3(4,.975f,-1.5f),new Vector3(1.5f,.025f,.85f),green,root.transform);
   cube("Empty carton supply",new Vector3(2.4f,1.2f,-1.5f),new Vector3(.55f,.42f,.45f),carton,root.transform);
   cube("Label printer",new Vector3(5.0f,1.18f,-1.5f),new Vector3(.42f,.42f,.38f),blue,root.transform);
   // source and destination load stands at ergonomic waist height
   cube("Infeed tote stand",new Vector3(1.0f,.72f,-1.5f),new Vector3(.85f,.12f,.85f),steel,root.transform);
   cube("Outfeed tote stand",new Vector3(7.0f,.72f,-1.5f),new Vector3(.85f,.12f,.85f),steel,root.transform);
   // Reusable 5kg carton with rigidbody and box-grab script
   var box=cube("OCRA_TEST_CARTON_5KG",new Vector3(1.0f,1.2f,-1.5f),new Vector3(.38f,.28f,.30f),carton,root.transform);
   box.AddComponent<Rigidbody>().mass=5f;box.AddComponent<OCRABox>();
   // Manual handling origin cage/tote, adjustable-height source pallet
   cube("Source pallet",new Vector3(-1.8f,.12f,-1.5f),new Vector3(1.2f,.14f,1.0f),carton,root.transform);
   cube("Height-adjustable lift table",new Vector3(-1.8f,.55f,-1.5f),new Vector3(1.1f,.12f,.9f),yellow,root.transform);
   for(int i=0;i<4;i++)cube("Lift table scissor leg",new Vector3(-2.15f+i*.23f,.30f,-1.5f),new Vector3(.06f,.48f,.06f),steel,root.transform);
   // Pedestrian lane and crossings
   cube("GREEN_PEDESTRIAN_LANE",new Vector3(0,.012f,-10.1f),new Vector3(33,.025f,1.6f),green,root.transform);
   for(int x=-16;x<=16;x+=2)cube("Lane dashed edge",new Vector3(x,.03f,-9.25f),new Vector3(1,.02f,.07f),white,root.transform);
   for(int x=-16;x<=16;x+=2)cube("Lane dashed edge",new Vector3(x,.03f,-10.95f),new Vector3(1,.02f,.07f),white,root.transform);
   label("PEDESTRIAN WALKWAY",new Vector3(0,.05f,-10.1f),.20f,Color.white,root.transform);
   // safety perimeter guarding around powered conveyor transfer points
   for(int x=-9;x<=9;x+=3){
     cube("Guard post",new Vector3(x,1.0f,3.4f),new Vector3(.08f,2f,.08f),yellow,root.transform);
     cube("Guard rail",new Vector3(x,1.65f,3.4f),new Vector3(3,.08f,.08f),yellow,root.transform);
   }
   // Emergency stop stations
   foreach(float x in new float[]{-8,8}){
     var e=cyl("EMERGENCY_STOP_BUTTON",new Vector3(x,1.2f,3.05f),new Vector3(.18f,.08f,.18f),red,root.transform);
     label("E-STOP",new Vector3(x,1.48f,3.05f),.12f,Color.red,root.transform);
   }
   // safety signage, lights, windows and ventilation
   label("PPE REQUIRED",new Vector3(-16,2.5f,11.82f),.24f,Color.red,root.transform);
   label("5 kg MANUAL HANDLING STUDY",new Vector3(0,3.2f,11.82f),.28f,Color.black,root.transform);
   label("NO FORKLIFT IN ERGONOMIC TEST CELL",new Vector3(12,2.5f,11.82f),.18f,Color.red,root.transform);
   for(int x=-12;x<=12;x+=6){
     cube("LED highbay luminaire",new Vector3(x,7.1f,0),new Vector3(1.2f,.12f,.35f),white,root.transform);
     var l=new GameObject("Highbay LED light");l.transform.position=new Vector3(x,6.9f,0);var light=l.AddComponent<Light>();light.type=LightType.Area;light.intensity=4;light.range=12;
   }
   // OCRA task measurement + player zone
   var task=new GameObject("OCRA_ACTION_RECORDER");task.transform.SetParent(root.transform);task.AddComponent<OCRAActionRecorder>();
   var zone=cube("SAFETY_HAZARD_ZONE_CONVEYOR",new Vector3(0,.1f,3.9f),new Vector3(28,.2f,1.2f),red,root.transform);
   zone.GetComponent<Renderer>().enabled=false;var col=zone.GetComponent<BoxCollider>();col.isTrigger=true;zone.AddComponent<SafetyZoneEvent>();
   // XR tracked origin: one HMD camera, two hand proxies; XR runtime supplies tracked pose.
   var rig=new GameObject("XR_ORIGIN_QUEST");rig.transform.position=new Vector3(4,0,-4.0f);
   var cam=new GameObject("Main Camera");cam.tag="MainCamera";cam.transform.SetParent(rig.transform);cam.transform.localPosition=new Vector3(0,1.65f,0);cam.AddComponent<Camera>();cam.AddComponent<AudioListener>();
   var left=GameObject.CreatePrimitive(PrimitiveType.Sphere);left.name="LeftHandTrackedProxy";left.transform.SetParent(rig.transform);left.transform.localScale=Vector3.one*.09f;left.GetComponent<Collider>().isTrigger=true;
   var right=GameObject.CreatePrimitive(PrimitiveType.Sphere);right.name="RightHandTrackedProxy";right.transform.SetParent(rig.transform);right.transform.localScale=Vector3.one*.09f;right.GetComponent<Collider>().isTrigger=true;
   var tracking=rig.AddComponent<QuestTrackingRig>();tracking.head=cam.transform;tracking.leftHand=left.transform;tracking.rightHand=right.transform;
   var grabL=left.AddComponent<XRHandBoxGrab>();grabL.handNode=UnityEngine.XR.XRNode.LeftHand;grabL.handVisual=left.transform;grabL.recorder=task.GetComponent<OCRAActionRecorder>();
   var grabR=right.AddComponent<XRHandBoxGrab>();grabR.handNode=UnityEngine.XR.XRNode.RightHand;grabR.handVisual=right.transform;grabR.recorder=task.GetComponent<OCRAActionRecorder>();
   // Scene lighting / environment
   RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Trilight;
   RenderSettings.ambientSkyColor=new Color(.48f,.52f,.56f);RenderSettings.ambientEquatorColor=new Color(.32f,.34f,.36f);RenderSettings.ambientGroundColor=new Color(.16f,.17f,.18f);
   var sun=new GameObject("Industrial skylight");sun.transform.rotation=Quaternion.Euler(50,-30,0);var sl=sun.AddComponent<Light>();sl.type=LightType.Directional;sl.intensity=1.0f;
   EditorSceneManager.SaveScene(SceneManager.GetActiveScene(),ScenePath);
   EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
   AssetDatabase.SaveAssets();AssetDatabase.Refresh();
   Debug.Log("New OCRA warehouse scene generated. Geometry dimensions are engineering assumptions pending survey; see README/source register.");
 }
}
