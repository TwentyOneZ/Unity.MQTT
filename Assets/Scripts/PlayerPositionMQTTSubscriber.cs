using System.Globalization;
using MQTT;
using UnityEngine;

public class PlayerPositionMQTTSubscriber : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private MQTTSubscriberJSON mqttSubscriber;
    [SerializeField] private Transform targetTransform;

    [Header("Movement")]
    [SerializeField] private float smoothTime = 0.15f;

    // Guarda a proxima posicao recebida via MQTT.
    private Vector3 targetPosition;
    // Velocidade interna usada pelo SmoothDamp para calcular a suavizacao.
    private Vector3 currentVelocity;

    private void Awake()
    {
        if (mqttSubscriber == null)
        {
            mqttSubscriber = GetComponent<MQTTSubscriberJSON>();
        }

        if (targetTransform == null)
        {
            targetTransform = transform;
        }

        // Inicia o alvo com a posicao atual para evitar um deslocamento inicial.
        targetPosition = targetTransform.position;
    }

    private void Update()
    {
        if (targetTransform == null)
        {
            return;
        }

        // Move o objeto suavemente da posicao atual ate a posicao alvo recebida.
        targetTransform.position = Vector3.SmoothDamp(
            targetTransform.position,
            targetPosition,
            ref currentVelocity,
            smoothTime);
    }

    private void OnEnable()
    {
        if (mqttSubscriber != null)
        {
            mqttSubscriber.OnMQTTReceive.AddListener(ApplyReceivedPosition);
        }
    }

    private void OnDisable()
    {
        if (mqttSubscriber != null)
        {
            mqttSubscriber.OnMQTTReceive.RemoveListener(ApplyReceivedPosition);
        }
    }

    private void ApplyReceivedPosition(MQTTFeatureCollection collection)
    {
        if (targetTransform == null || collection == null || collection.Features == null)
        {
            return;
        }

        if (!TryExtractPosition(collection, out Vector3 receivedPosition))
        {
            return;
        }

        // Atualiza apenas a posicao alvo; o movimento real acontece no Update().
        targetPosition = receivedPosition;
    }

    private static bool TryExtractPosition(MQTTFeatureCollection collection, out Vector3 position)
    {
        position = default;

        // Procura a feature "position" dentro do payload JSON ja interpretado pelo subscriber.
        for (int i = 0; i < collection.Features.Length; i++)
        {
            MQTTFeatureData feature = collection.Features[i];
            if (feature == null || feature.FeatureName != "position" || feature.Properties == null)
            {
                continue;
            }

            bool hasX = false;
            bool hasY = false;
            bool hasZ = false;
            float x = 0f;
            float y = 0f;
            float z = 0f;

            // Extrai e converte os valores x, y e z usando cultura invariavel,
            // para manter compatibilidade com numeros no formato JSON.
            for (int j = 0; j < feature.Properties.Length; j++)
            {
                MQTTPropertyData property = feature.Properties[j];
                if (property == null)
                {
                    continue;
                }

                switch (property.Name)
                {
                    case "x":
                        hasX = float.TryParse(property.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out x);
                        break;
                    case "y":
                        hasY = float.TryParse(property.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out y);
                        break;
                    case "z":
                        hasZ = float.TryParse(property.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out z);
                        break;
                }
            }

            if (hasX && hasY && hasZ)
            {
                // So considera valido quando os tres eixos foram lidos com sucesso.
                position = new Vector3(x, y, z);
                return true;
            }
        }

        return false;
    }
}
