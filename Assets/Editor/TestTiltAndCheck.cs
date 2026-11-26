using UnityEngine;

public static class TestTiltAndCheck
{
    public static string Run()
    {
        var camTarget = GameObject.Find("PlayerCameraRoot");
        if (camTarget != null)
        {
            // Incline camera down by 60 degrees
            camTarget.transform.localRotation = Quaternion.Euler(60f, 0f, 0f);
        }

        var soldado = GameObject.Find("SOLDADO OBJ TEXTURAS");
        string info = "";
        if (soldado != null)
        {
            foreach (var smr in soldado.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                info += $"{smr.name}: cast={smr.shadowCastingMode}, en={smr.enabled} | ";
            }
        }
        return info;
    }
}
