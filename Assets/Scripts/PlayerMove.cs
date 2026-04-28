using UnityEngine;
using UnityEngine.InputSystem;

// Garante a existência do CharacterController no GameObject
[RequireComponent(typeof(CharacterController))]
public class PlayerMove : MonoBehaviour
{
    public float speed = 10.0f;
    public float gravity = -9.81f;
    public float _jumpHeight = 1.5f; // Adicionado da imagem

    private CharacterController _controller;
    private Vector2 _moveInput;
    private Vector3 _velocity = Vector3.zero;
    private bool _isJumpRequested = false; // Adicionado da imagem

    void Awake()
    {
        _controller = GetComponent<CharacterController>();
    }

    void Update()
    {
        var movement = new Vector3(_moveInput.x, 0, _moveInput.y);
        movement = speed * transform.TransformDirection(movement);

        if (_controller.isGrounded && _velocity.y < 0)
        {
            _velocity.y = -2.0f; // força Player ficar no chão
        }

        // Lógica de Pulo adicionada da imagem
        if (_isJumpRequested)
        {
            if (_controller.isGrounded)
            {
                // Fórmula física para calcular a força do pulo
                _velocity.y = Mathf.Sqrt(_jumpHeight * -2.0f * gravity);
                _isJumpRequested = false;
            }
        }

        _velocity.y += gravity * Time.deltaTime;
        _controller.Move(Time.deltaTime * (_velocity + movement));
    }

    void OnMove(InputValue value)
    {
        _moveInput = value.Get<Vector2>();
    }

    // Método de Input para o Pulo adicionado da imagem
    void OnJump(InputValue value)
    {
        if (value.isPressed)
        {
            _isJumpRequested = true;
        }
    }
}