using UnityEngine;
using StarterAssets;

public static class SimulateJumpInPlay
{
    public static string Run()
    {
        var go = GameObject.Find("PlayerCapsule");
        if (go == null) return "No PlayerCapsule";
        var fpc = go.GetComponent<FirstPersonController>();
        var anim = go.transform.Find("SOLDADO OBJ TEXTURAS").GetComponent<Animator>();

        // Trigger jump
        var input = go.GetComponent<StarterAssetsInputs>();
        if (input != null) input.jump = true;

        return "Jump pressed";
    }
}
