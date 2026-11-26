using UnityEngine;

public static class TestFindAllSpineBones
{
    public static string Run()
    {
        var soldado = GameObject.Find("SOLDADO OBJ TEXTURAS");
        if (soldado == null) return "No Soldado";
        var anim = soldado.GetComponent<Animator>();
        string res = "";
        foreach (var t in soldado.GetComponentsInChildren<Transform>())
        {
            if (t.name.Contains("Spine") || t.name.Contains("Neck") || t.name.Contains("Head") || t.name.Contains("Hips"))
            {
                res += t.name + " (parent: " + (t.parent != null ? t.parent.name : "null") + ")\n";
            }
        }
        return res;
    }
}
