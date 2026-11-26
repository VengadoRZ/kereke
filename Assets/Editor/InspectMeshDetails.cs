using UnityEngine;
using UnityEditor;

public class InspectMeshDetails
{
    [MenuItem("Tools/Inspect Mesh Details")]
    public static void Run()
    {
        var player = GameObject.Find("PlayerCapsule");
        if (player == null) { Debug.LogError("PlayerCapsule not found"); return; }
        var smrs = player.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        foreach (var smr in smrs)
        {
            Debug.Log($"[SMR] Name: '{smr.name}', Enabled: {smr.enabled}, ShadowMode: {smr.shadowCastingMode}, SharedMesh: {smr.sharedMesh?.name}, Bones: {smr.bones.Length}");
        }
        var renderers = player.GetComponentsInChildren<MeshRenderer>(true);
        foreach (var r in renderers)
        {
            Debug.Log($"[MR] Name: '{r.name}', Enabled: {r.enabled}, ShadowMode: {r.shadowCastingMode}");
        }
    }
}
