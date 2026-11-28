#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Cleanup for the oversized wall-mounted process board created by the legacy repair.
/// Current process flow is identified with compact floor chevrons and workstation markings.
/// Existing signal-light supports are preserved.
/// </summary>
public static class OCRAExistingSceneCarefulRepair
{
    [MenuItem("OCRA Lab/Repairs/Remove Legacy Oversized Wall Sequence Board")]
    public static void Apply()
    {
        var scene=SceneManager.GetActiveScene();
        var factory=GameObject.Find("FACTORY_01_PRODUCTION_AND_PACKING");
        if(!scene.IsValid() || !scene.isLoaded || factory==null)
        {
            EditorUtility.DisplayDialog("Sequence-board cleanup","Open the OCRA warehouse scene first. No changes made.","OK");
            return;
        }

        int removed=0;
        var objects=Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None);
        foreach(GameObject go in objects)
        {
            if(go==null || !go.scene.IsValid() || go.scene!=scene) continue;
            string n=go.name;
            bool oldBoard =
                n=="Process sequence board backing" ||
                n=="Process sequence board top rail" ||
                n=="Process sequence board bottom rail" ||
                n.StartsWith("Process sequence stage panel") ||
                n.StartsWith("Process sequence divider") ||
                n.StartsWith("Process sequence lettering") ||
                n=="Process board wall bracket";
            if(oldBoard)
            {
                Undo.DestroyObjectImmediate(go);
                removed++;
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Sequence-board cleanup complete",
            "Removed "+removed+" oversized legacy wall-board pieces. Existing warehouse equipment and signal-light supports were preserved. Use the compact floor direction chevrons and marked station access routes for process-flow identification.",
            "OK");
    }
}
#endif
