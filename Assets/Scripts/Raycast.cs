using UnityEngine;
using UnityEngine.InputSystem;

public class Raycast : MonoBehaviour
{
    private Camera cam;

    [SerializeField]
    private string objectName;

    void Start()
    {
        // Referência para a câmera com
        // o Tag: MainCamera
        cam = Camera.main;
    }

    void Update()
    {
        if (cam == null) return;

        int width = Screen.width / 2;
        int heigth = Screen.height / 2;
        var ray = cam.ScreenPointToRay(new Vector3(width, heigth, 0));

        RaycastHit hit;

        if (Physics.Raycast(ray, out hit, Mathf.Infinity))
        {
            objectName = hit.collider.name;
        }
        else
        {
            objectName = null;
        }
        // Ver o raio no editor
        Debug.DrawLine(ray.origin, hit.point, Color.red);
    }
}
