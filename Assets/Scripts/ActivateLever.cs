using UnityEngine;

public class ActivateLever : MonoBehaviour, IInteractable
{
    [SerializeField] public GameObject lever;

    public void Interact()
    {
        // 1. Move a parte visual da alavanca (RotateX)
        if (lever.TryGetComponent<IInteractable>(out var leverObj))
        {
            leverObj.Interact();
        }

        // 2. Tenta ligar/desligar a luz que está no mesmo objeto que este script
        if (this.TryGetComponent<SwitchLights>(out var lights))
        {
            lights.Interact();
        }
    }
}