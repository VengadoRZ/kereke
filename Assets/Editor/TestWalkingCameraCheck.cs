using UnityEngine;
using StarterAssets;

public static class TestWalkingCameraCheck
{
    public static string Run()
    {
        var go = GameObject.Find("PlayerCapsule");
        if (go == null) return "No PlayerCapsule";
        var soldado = go.transform.Find("SOLDADO OBJ TEXTURAS");
        var anim = soldado.GetComponent<Animator>();
        var camRoot = go.transform.Find("PlayerCameraRoot");

        // Simulate walking forward in the animator
        anim.SetFloat("Speed", 5.0f);
        anim.SetFloat("MoveZ", 1.0f);
        anim.Update(1.0f); // advance animation

        var neck = anim.GetBoneTransform(HumanBodyBones.Neck);
        var spine2 = anim.GetBoneTransform(HumanBodyBones.UpperChest);
        var hips = anim.GetBoneTransform(HumanBodyBones.Hips);

        // Convert positions to PlayerCapsule local space
        Vector3 camLocal = go.transform.InverseTransformPoint(camRoot.position);
        Vector3 neckLocal = go.transform.InverseTransformPoint(neck.position);
        Vector3 spine2Local = go.transform.InverseTransformPoint(spine2.position);
        Vector3 hipsLocal = go.transform.InverseTransformPoint(hips.position);

        return $"While Walking:\nCam Local: {camLocal.ToString("F3")}\nNeck Local: {neckLocal.ToString("F3")}\nSpine2 Local: {spine2Local.ToString("F3")}\nHips Local: {hipsLocal.ToString("F3")}\nDiff Z (Cam - Neck): {(camLocal.z - neckLocal.z):F3}\nDiff Y (Cam - Neck): {(camLocal.y - neckLocal.y):F3}";
    }
}
