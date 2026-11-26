using UnityEngine;

public static class TestPlayBonesPositions
{
    public static string Run()
    {
        var go = GameObject.Find("PlayerCapsule");
        if (go == null) return "No PlayerCapsule";
        var soldado = go.transform.Find("SOLDADO OBJ TEXTURAS");
        if (soldado == null) return "No Soldado";
        var anim = soldado.GetComponent<Animator>();
        var camRoot = go.transform.Find("PlayerCameraRoot");

        var neck = anim.GetBoneTransform(HumanBodyBones.Neck);
        var head = anim.GetBoneTransform(HumanBodyBones.Head);
        var spine2 = anim.GetBoneTransform(HumanBodyBones.UpperChest);
        var hips = anim.GetBoneTransform(HumanBodyBones.Hips);

        string s = $"CamRoot World: {camRoot.position.ToString("F3")}\n";
        s += $"CamRoot Local to Player: {camRoot.localPosition.ToString("F3")}\n";
        s += $"Soldado Local to Player: {soldado.localPosition.ToString("F3")}\n";
        s += $"Hips World: {hips.position.ToString("F3")}\n";
        s += $"Spine2 World: {spine2.position.ToString("F3")}\n";
        s += $"Neck World: {neck.position.ToString("F3")}\n";
        s += $"Head World: {head.position.ToString("F3")}\n";
        s += $"Neck scale: {neck.localScale.ToString("F3")}, Head scale: {head.localScale.ToString("F3")}\n";
        return s;
    }
}
