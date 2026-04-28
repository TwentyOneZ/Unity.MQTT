using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Composites;
using UnityEngine.InputSystem.Controls;

[RequireComponent(typeof(PlayerInput))]
public class CameraZoom : MonoBehaviour
{
    public float zoomSensibility = 5f;
    public float zoomSmoothness = 10f;
    public float minFov = 15f;
    public float maxFov = 80f;

    private Camera cam;
    private float targetFov;

    void Awake()
    {
        cam = GetComponent<PlayerInput>().camera;
        targetFov = cam.fieldOfView;
    }

    // Update is called once per frame
    void Update()
    {
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov,
            Time.deltaTime * zoomSmoothness);
    }

    void OnZoom(InputValue value)
    {
        // Usando o Control type como Vector 2
        float scrollValue = value.Get<Vector2>().y;

        // Se usar o control type como Axis, descomente abaixo
        //float scrollValue = value.Get<float>();

        targetFov -= scrollValue * zoomSensibility;
        targetFov = Mathf.Clamp(targetFov, minFov, maxFov);
    }
}
