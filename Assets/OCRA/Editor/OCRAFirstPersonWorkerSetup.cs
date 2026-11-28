#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class OCRAFirstPersonWorkerSetup
{
    [MenuItem("OCRA Lab/Enable First-Person Worker Preview (Preserve Scene)")]
    public static void EnableFirstPersonPreview()
    {
        var rig = GameObject.Find("XR_ORIGIN_QUEST_FIRST_PERSON");
        if (rig == null) rig = GameObject.Find("XR_ORIGIN_QUEST");
        if (rig == null)
        {
            EditorUtility.DisplayDialog("OCRA First-Person Setup", "No existing XR_ORIGIN_QUEST_FIRST_PERSON / XR_ORIGIN_QUEST was found in the open scene. No changes were made.", "OK");
            return;
        }
        var cam = rig.GetComponentInChildren<Camera>(true);
        if (cam == null)
        {
            EditorUtility.DisplayDialog("OCRA First-Person Setup", "The existing worker rig has no child Camera. No changes were made.", "OK");
            return;
        }
        var controller = rig.GetComponent<OCRAFirstPersonWorkerController>();
        if (controller == null) controller = Undo.AddComponent<OCRAFirstPersonWorkerController>(rig);
        controller.workerCamera = cam;
        var tracking = rig.GetComponent<QuestTrackingRig>();
        if (tracking != null) { controller.leftTrackedHand = tracking.leftHand; controller.rightTrackedHand = tracking.rightHand; }
        controller.actionRecorder = Object.FindObjectOfType<OCRAActionRecorder>();
        EditorUtility.SetDirty(controller);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        Selection.activeGameObject = rig;
        EditorUtility.DisplayDialog("OCRA First-Person Setup", "Added desktop first-person walking, mouse look, visible worker forearms/gloves and a light-SKU goods-to-person pick/scan/put preview. The study unit mass is 0.5 kg and the project caps each manual unit at 5.0 kg. Existing scene geometry and XR scripts were preserved.\n\nWASD = walk | Mouse = look (left-click to lock) | E = pick/place | C = crouch | Left Shift = slow walk | Esc = release mouse", "OK");
    }
}
#endif
