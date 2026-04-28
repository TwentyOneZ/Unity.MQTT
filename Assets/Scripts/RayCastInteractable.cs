using UnityEngine;
using UnityEngine.InputSystem;
using MQTT;
using Unity.VisualScripting; // Adicionado para acessar MQTTSubscriberJSON

public class RaycastInteractable : MonoBehaviour
{
    public Material highLightMaterial;
    public LayerMask myMask; // Adicionado para filtragem de camadas (Slide 19)

    private Material[] originalMaterials;
    private GameObject lastHitObject;
    private Camera cam;
    private bool isFired = false;
    private MQTTSubscriberJSON currentSubscriber; // Adicionado para armazenar o subscriber atual

    void Start()
    {
        // Refer�ncia para a c�mera com o Tag: MainCamera
        cam = Camera.main;
    }

    void Update()
    {
        if (cam == null) return;

        // Calcula o centro da tela
        int width = Screen.width / 2;
        int height = Screen.height / 2;

        // Cria o raio a partir do centro da tela
        var ray = cam.ScreenPointToRay(new Vector3(width, height, 0));
        RaycastHit hit;

        // Executa o Raycast (incluindo a m�scara de camada opcional do Slide 19)
        if (Physics.Raycast(ray, out hit, Mathf.Infinity, myMask))
        {
            // Se o bot�o de intera��o foi pressionado
            if (isFired)
            {
                // Verifica se o objeto possui o componente de intera��o
                if (hit.collider.TryGetComponent<IInteractable>(out var obj))
                {
                    obj.Interact();
                }
            }

            // Aplica o feedback visual de destaque
            HighlightTarget(hit.collider.gameObject);
        }
        else
        {
            // Se n�o atingir nada, reseta o material do �ltimo objeto
            ResetMaterial();
        }

        // Reseta o estado do clique
        isFired = false;
    }

    private void HighlightTarget(GameObject currentHitObject)
    {
        if (currentHitObject != lastHitObject)
        {
            ResetMaterial();

            if (currentHitObject.TryGetComponent<Renderer>(out var render))
            {
                lastHitObject = currentHitObject;

                // Armazena os materiais originais para restaura��o posterior
                originalMaterials = render.sharedMaterials;

                // Cria um novo array de materiais com espa�o para o HighlightMaterial
                Material[] newMaterials = new Material[originalMaterials.Length + 1];

                for (int i = 0; i < originalMaterials.Length; i++)
                {
                    newMaterials[i] = originalMaterials[i];
                }

                // Adiciona o material de destaque na �ltima posi��o
                newMaterials[newMaterials.Length - 1] = highLightMaterial;
                render.materials = newMaterials;
            }

            // Verifica se o objeto tem MQTTSubscriberJSON
            currentSubscriber = currentHitObject.GetComponent<MQTTSubscriberJSON>();

        }
    }

    private void ResetMaterial()
    {
        if (lastHitObject != null)
        {
            if (lastHitObject.TryGetComponent<Renderer>(out var render))
            {
                // Restaura a lista original de materiais
                render.materials = originalMaterials;
            }
            lastHitObject = null;
            originalMaterials = null;
        }

        // Limpa o subscriber atual
        currentSubscriber = null;
    }

    // Chamado pelo Player Input Component
    void OnFire(InputValue value)
    {
        if (value.isPressed)
        {
            isFired = true;
        }
    }

    void OnGUI()
    {
        float posX = Screen.width / 2f;
        float posY = Screen.height / 2f;

        GUIStyle myStyle = new()
        {
            fontSize = 30,
            alignment = TextAnchor.MiddleCenter
        };

        myStyle.normal.textColor = Color.red;
        GUI.Label(new Rect(posX - 15, posY - 15, 30, 30), "x", myStyle);

        // Exibe dados do MQTTSubscriberJSON se houver
        if (currentSubscriber != null && currentSubscriber.LastReceived != null)
        {
            string dataText = "Dados MQTT:\n";
            foreach (var feature in currentSubscriber.LastReceived.Features)
            {
                dataText += $"{feature.FeatureName}:\n";
                foreach (var property in feature.Properties)
                {
                    dataText += $"  {property.Name}: {property.Value}\n";
                }
            }

            GUIStyle dataStyle = new()
            {
                fontSize = 20,
                alignment = TextAnchor.UpperLeft
            };
            dataStyle.normal.textColor = Color.white;
            GUI.Label(new Rect(10, 10, 400, 300), dataText, dataStyle);
        }
    }
}