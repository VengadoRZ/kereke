using UnityEngine;

public static class TestTiltAndWalkCapture2
{
    public static string Run()
    {
        var go = GameObject.Find("PlayerCapsule");
        var camRoot = go.transform.Find("PlayerCameraRoot");
        // Look down 60 degrees
        camRoot.localRotation = Quaternion.Euler(60f, 0f, 0f);

        var soldado = go.transform.Find("SOLDADO OBJ TEXTURAS");
        var anim = soldado.GetComponent<Animator>();
        anim.SetFloat("Speed", 5.0f);
        anim.SetFloat("MoveZ", 1.0f);

        return "Ready";
    }
}
