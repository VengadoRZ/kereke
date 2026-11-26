using UnityEngine;

public static class TestSimulateJumpFrames
{
    public static string Run()
    {
        var go = GameObject.Find("PlayerCapsule");
        var fpc = go.GetComponent<StarterAssets.FirstPersonController>();
        var cc = go.GetComponent<CharacterController>();

        float offset = fpc.GroundedOffset;
        float radius = fpc.GroundedRadius;
        LayerMask layers = fpc.GroundLayers;

        Vector3 pos = go.transform.position;
        Vector3 spherePos = new Vector3(pos.x, pos.y - offset, pos.z);
        bool grounded = Physics.CheckSphere(spherePos, radius, layers, QueryTriggerInteraction.Ignore);

        return $"Player Pos: {pos}, SpherePos: {spherePos}, radius: {radius}, Grounded: {grounded}";
    }
}
