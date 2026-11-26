using UnityEngine;

public static class TestPlayerGroundedSettings
{
    public static string Run()
    {
        var go = GameObject.Find("PlayerCapsule");
        if (go == null) return "No PlayerCapsule";
        var fpc = go.GetComponent<StarterAssets.FirstPersonController>();
        var cc = go.GetComponent<CharacterController>();

        string s = $"FPC Settings:\n";
        s += $"GroundedOffset: {fpc.GroundedOffset}\n";
        s += $"GroundedRadius: {fpc.GroundedRadius}\n";
        s += $"GroundLayers: {fpc.GroundLayers.value}\n";
        s += $"JumpHeight: {fpc.JumpHeight}\n";
        s += $"Gravity: {fpc.Gravity}\n";
        s += $"JumpTimeout: {fpc.JumpTimeout}\n";
        s += $"FallTimeout: {fpc.FallTimeout}\n";
        s += $"CC Height: {cc.height}, CC Radius: {cc.radius}, CC Center: {cc.center}\n";
        return s;
    }
}
