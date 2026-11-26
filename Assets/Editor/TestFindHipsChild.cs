using UnityEngine;

public static class TestFindHipsChild
{
    public static string Run()
    {
        var soldado = GameObject.Find("SOLDADO OBJ TEXTURAS");
        if (soldado == null) return "No Soldado";
        var directHips = soldado.transform.Find("mixamorig:Hips");
        var anim = soldado.GetComponent<Animator>();
        Transform animHips = null;
        if (anim != null) animHips = anim.GetBoneTransform(HumanBodyBones.Hips);

        string s = "directHips is null? " + (directHips == null) + "\n";
        s += "animHips is null? " + (animHips == null) + "\n";
        if (animHips != null)
        {
            s += "animHips parent: " + animHips.parent.name + "\n";
            s += "animHips path: " + GetPath(animHips) + "\n";
        }
        return s;
    }

    static string GetPath(Transform t)
    {
        if (t.parent == null) return t.name;
        return GetPath(t.parent) + "/" + t.name;
    }
}
