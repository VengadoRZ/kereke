using UnityEngine;

public static class TestWalkingLoopAnalysis
{
    public static string Run()
    {
        var go = GameObject.Find("PlayerCapsule");
        var soldado = go.transform.Find("SOLDADO OBJ TEXTURAS");
        var anim = soldado.GetComponent<Animator>();
        var camRoot = go.transform.Find("PlayerCameraRoot");

        var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
        var spine = anim.GetBoneTransform(HumanBodyBones.Spine);
        var spine1 = anim.GetBoneTransform(HumanBodyBones.Chest);
        var spine2 = anim.GetBoneTransform(HumanBodyBones.UpperChest);
        var neck = anim.GetBoneTransform(HumanBodyBones.Neck);

        anim.SetFloat("Speed", 5f);
        anim.SetFloat("MoveZ", 1f);

        string report = "Frame step analysis:\n";
        for (int i = 0; i < 5; i++)
        {
            anim.Update(0.1f);
            Vector3 hLocal = go.transform.InverseTransformPoint(hips.position);
            Vector3 s2Local = go.transform.InverseTransformPoint(spine2.position);
            Vector3 nLocal = go.transform.InverseTransformPoint(neck.position);
            report += $"Step {i}: Hips.x={hLocal.x:F3}, z={hLocal.z:F3} | Spine2.x={s2Local.x:F3}, z={s2Local.z:F3} | Neck.x={nLocal.x:F3}, z={nLocal.z:F3}\n";
        }
        return report;
    }
}
