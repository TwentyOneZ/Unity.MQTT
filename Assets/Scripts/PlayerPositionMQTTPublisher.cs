using System.Collections;
using System.Globalization;
using MQTT;
using UnityEngine;

public class PlayerPositionMQTTPublisher : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform playerTransform;
    [SerializeField] private MQTTPublisherJSON mqttPublisher;

    [Header("Publish Settings")]
    [SerializeField] private float publishIntervalSeconds = 0.1f;
    [SerializeField] private float changeThreshold = 0.001f;

    // Estrutura fixa do payload JSON:
    // { "position": { "x": ..., "y": ..., "z": ... } }
    private readonly MQTTFeatureData[] positionPayload =
    {
        new MQTTFeatureData
        {
            FeatureName = "position",
            Properties = new[]
            {
                new MQTTPropertyData { Name = "x", Value = "0" },
                new MQTTPropertyData { Name = "y", Value = "0" },
                new MQTTPropertyData { Name = "z", Value = "0" }
            }
        }
    };

    private Coroutine publishCoroutine;
    private Vector3 lastSampledPosition;
    private bool hasSampledPosition;

    private void Awake()
    {
        // Se nenhum Transform for informado no Inspector, usa o do proprio GameObject.
        if (playerTransform == null)
        {
            playerTransform = transform;
        }
    }

    private void OnEnable()
    {
        publishCoroutine = StartCoroutine(PublishPositionLoop());
    }

    private void OnDisable()
    {
        if (publishCoroutine != null)
        {
            StopCoroutine(publishCoroutine);
            publishCoroutine = null;
        }
    }

    private IEnumerator PublishPositionLoop()
    {
        WaitForSeconds wait = new WaitForSeconds(publishIntervalSeconds);

        while (true)
        {
            yield return wait;

            if (playerTransform == null || mqttPublisher == null)
            {
                continue;
            }

            Vector3 currentPosition = playerTransform.position;
            if (!hasSampledPosition)
            {
                // A primeira leitura serve como base de comparacao, sem publicar.
                lastSampledPosition = currentPosition;
                hasSampledPosition = true;
                continue;
            }

            // So publica se a posicao mudou acima do limiar configurado
            // desde a ultima amostragem de 100 ms.
            if ((currentPosition - lastSampledPosition).sqrMagnitude < changeThreshold * changeThreshold)
            {
                continue;
            }

            lastSampledPosition = currentPosition;
            UpdatePayload(currentPosition);
            mqttPublisher.Publish(positionPayload);
        }
    }

    private void UpdatePayload(Vector3 position)
    {
        // Converte os eixos para string no formato invariante para o JSON
        // sair com ponto decimal, independentemente da cultura do sistema.
        MQTTPropertyData[] properties = positionPayload[0].Properties;
        properties[0].Value = position.x.ToString("0.###", CultureInfo.InvariantCulture);
        properties[1].Value = position.y.ToString("0.###", CultureInfo.InvariantCulture);
        properties[2].Value = position.z.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
