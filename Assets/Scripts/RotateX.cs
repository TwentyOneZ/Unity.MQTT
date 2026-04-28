using UnityEngine;

// O script herda de MonoBehaviour e implementa a interface IInteractable
public class RotateX : MonoBehaviour, IInteractable
{
    public float angularSpeed = 60f;
    private readonly float openAngle = -90f;
    private readonly float closeAngle = 0f;
    public bool isopen = false;


    void Update()
    {
        // Define o ângulo de destino baseado no estado da porta
        Quaternion target = isopen ? Quaternion.Euler(openAngle, 0, 0) : Quaternion.Euler(closeAngle, 0, 0);

        // Realiza a rotação suave em direção ao alvo
        transform.localRotation = Quaternion.RotateTowards(
            transform.localRotation,
            target,
            Time.deltaTime * angularSpeed
        );
    }

    // Implementação obrigatória do método da interface
    public void Interact()
    {
        // Inverte o estado entre aberto e fechado
        isopen = !isopen;
    }
}