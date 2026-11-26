using UnityEngine;
using StarterAssets;

public static class TestSimulateLateUpdate
{
    public static string Run()
    {
        var go = GameObject.Find("PlayerCapsule");
        var fpc = go.GetComponent<FirstPersonController>();
        var soldado = go.transform.Find("SOLDADO OBJ TEXTURAS");
        var anim = soldado.GetComponent<Animator>();
        var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
        var spine2 = anim.GetBoneTransform(HumanBodyBones.UpperChest);
        var neck = anim.GetBoneTransform(HumanBodyBones.Neck);

        anim.SetFloat("Speed", 5f);
        anim.SetFloat("MoveZ", 1f);

        string res = "";
        for (int i = 0; i < 4; i++)
        {
            anim.Update(0.1f);
            // Simulate what LateUpdate does:
            Vector3 hPos = hips.localPosition;
            hPos.x = 0f;
            hPos.z = 0f;
            hips.localPosition = hPos;

            Vector3 hRot = hips.localEulerAngles;
            hRot.y = 0f;
            hRot.z = 0f;
            hips.localEulerAngles = hRot;

            Vector3 nLocal = go.transform.InverseTransformPoint(neck.position);
            Vector3 s2Local = go.transform.InverseTransformPoint(spine2.position);
            res += $"Frame {i}: Neck local to Player=({nLocal.x:F3}, {nLocal.y:F3}, {nLocal.z:F3}) | Spine2=({s2Local.x:F3}, {s2Local.y:F3}, {s2Local.z:F3})\n";
        }
        return res;
    }
}
