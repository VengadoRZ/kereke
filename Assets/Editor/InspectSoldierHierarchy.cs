using UnityEngine;
using StarterAssets;

public static class InspectSoldierHierarchy
{
    public static string Run()
    {
        var go = GameObject.Find("PlayerCapsule");
        if (go == null) return "No PlayerCapsule";
        var soldado = go.transform.Find("SOLDADO OBJ TEXTURAS");
        if (soldado == null) return "No Soldado";

        string res = "Soldado pos: " + soldado.localPosition.ToString("F3") + "\n";
        var anim = soldado.GetComponent<Animator>();
        if (anim != null)
        {
            var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            var spine = anim.GetBoneTransform(HumanBodyBones.Spine);
            var chest = anim.GetBoneTransform(HumanBodyBones.Chest);
            var upperChest = anim.GetBoneTransform(HumanBodyBones.UpperChest);
            var neck = anim.GetBoneTransform(HumanBodyBones.Neck);
            var head = anim.GetBoneTransform(HumanBodyBones.Head);

            res += $"Hips: {(hips != null ? hips.name : "null")} pos: {(hips != null ? hips.localPosition.ToString("F3") : "")}\n";
            res += $"Spine: {(spine != null ? spine.name : "null")}\n";
            res += $"Chest: {(chest != null ? chest.name : "null")}\n";
            res += $"UpperChest: {(upperChest != null ? upperChest.name : "null")}\n";
            res += $"Neck: {(neck != null ? neck.name : "null")}\n";
            res += $"Head: {(head != null ? head.name : "null")}\n";
        }
        var camRoot = go.transform.Find("PlayerCameraRoot");
        if (camRoot != null)
        {
            res += "PlayerCameraRoot pos: " + camRoot.localPosition.ToString("F3") + "\n";
        }
        return res;
    }
}
