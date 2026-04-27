using UnityEngine;

namespace MQTT
{
    public class MQTTPublisherRaw : MonoBehaviour
    {
        [Header("MQTT")]
        [SerializeField] private MQTTManager mqttManager;

        [Header("Publication")]
        [SerializeField] private string topic = string.Empty;
        [SerializeField] private string message = string.Empty;
        [SerializeField] private int qos = 0;
        [SerializeField] private bool retained;

        public string Topic => topic;
        public string Message
        {
            get => message;
            set => message = value;
        }

        private void Awake()
        {
            ResolveManager();
        }

        public void Publish(string message)
        {
            ResolveManager();
            if (mqttManager == null)
            {
                Debug.LogError("MQTTPublisherRaw: MQTTManager nao encontrado.");
                return;
            }

            mqttManager.Publish(topic, message, qos, retained);
        }

        private void ResolveManager()
        {
            if (mqttManager == null)
            {
                mqttManager = FindAnyObjectByType<MQTTManager>();
            }
        }
    }
}
