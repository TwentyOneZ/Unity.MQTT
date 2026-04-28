using UnityEngine;
using UnityEngine.InputSystem;

// Garante a existência do PlayerInput
[RequireComponent(typeof(PlayerInput))]
public class MouseLook : MonoBehaviour
{
    public float sensitivity = 100.0f;
    public float maxViewAngle = 60.0f;

    private Vector2 _lookInput;
    private Transform _cameraTransf;
    private Transform _bodyTransf;

    private float _xRotation = 0;
    private float _yRotation = 0;

    void Awake()
    {
        var playerInput = GetComponent<PlayerInput>();
        if (playerInput && playerInput.camera)
        {
            _cameraTransf = playerInput.camera.transform;
            _bodyTransf = _cameraTransf.parent;
        }
        else
        {
            Debug.LogWarning("Camera not assigned in PlayerInput component!");
        }

        Cursor.lockState = CursorLockMode.Locked;
    }

    // Last Update called. Normally used to rotate camera
    void LateUpdate()
    {
        if (!_cameraTransf) return;

        _yRotation += _lookInput.x * sensitivity * Time.deltaTime;
        _xRotation -= _lookInput.y * sensitivity * Time.deltaTime;
        _xRotation = Mathf.Clamp(_xRotation, -maxViewAngle, maxViewAngle);

        if (_bodyTransf)
        {
            _bodyTransf.localRotation = Quaternion.Euler(Vector3.up * _yRotation);
        }

        _cameraTransf.localRotation = Quaternion.Euler(_xRotation, 0f, 0f);

        _lookInput = Vector2.zero;
    }

    void OnLook(InputValue value)
    {
        // Adding to avoid missing a movement if device is faster than 60fps
        _lookInput += value.Get<Vector2>();
    }
}
