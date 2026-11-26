using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using StarterAssets;

public static class UpdateFpcSceneValues
{
    public static string Run()
    {
        var go = GameObject.Find("PlayerCapsule");
        if (go != null)
        {
            var fpc = go.GetComponent<FirstPersonController>();
            if (fpc != null)
            {
                fpc.CameraForwardOffset = 0.22f;
                EditorUtility.SetDirty(fpc);
            }
            EditorSceneManager.SaveOpenScenes();
            return "Saved CameraForwardOffset=" + (fpc != null ? fpc.CameraForwardOffset.ToString() : "null");
        }
        return "Not found";
    }
}
