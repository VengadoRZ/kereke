using UnityEngine;

public static class TestJumpAnalysis
{
    public static string Run()
    {
        var go = GameObject.Find("PlayerCapsule");
        if (go == null) return "No PlayerCapsule";
        var soldado = go.transform.Find("SOLDADO OBJ TEXTURAS");
        if (soldado == null) return "No Soldado";
        var anim = soldado.GetComponent<Animator>();
        if (anim == null) return "No Animator";

        var controller = anim.runtimeAnimatorController;
        string s = "Controller: " + (controller != null ? controller.name : "null") + "\n";
        foreach (var p in anim.parameters)
        {
            s += $"Param: {p.name} ({p.type})\n";
        }
        return s;
    }
}
