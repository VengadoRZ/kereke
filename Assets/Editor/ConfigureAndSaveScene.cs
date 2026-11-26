using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using StarterAssets;

public static class ConfigureAndSaveScene
{
    public static string Run()
    {
        var go = GameObject.Find("PlayerCapsule");
        if (go != null)
        {
            var fpc = go.GetComponent<FirstPersonController>();
            if (fpc != null)
            {
                fpc.BottomClamp = -65.0f;
                fpc.CameraForwardOffset = 0.16f;
                EditorUtility.SetDirty(fpc);
            }
            EditorSceneManager.SaveOpenScenes();
            return "Saved BottomClamp=" + (fpc != null ? fpc.BottomClamp.ToString() : "null");
        }
        return "PlayerCapsule not found";
    }
}
