using System;
using UnityEngine;

namespace MQTT
{
    public class MQTTSubscriberRaw : MonoBehaviour
    {
        [Header("MQTT")]
        [SerializeField] private MQTTManager mqttManager;

        [Header("Read")]
        [SerializeField] private string topic = string.Empty;
        [SerializeField] private int qos = 0;
        [SerializeField] private bool subscribeOnEnable = true;

        [Header("Runtime")]
        [SerializeField] private string receivedMessage = string.Empty;
        [SerializeField] public MQTTStringEvent onMQTTReceive = new MQTTStringEvent();

        public string Topic => topic;
        public string ReceivedMessage => receivedMessage;

        private void Awake()
        {
            ResolveManager();
        }

        private void OnEnable()
        {
            ResolveManager();
            if (mqttManager != null)
            {
                mqttManager.MessageReceived += HandleMessageReceived;
            }

            if (subscribeOnEnable)
            {
                Subscribe();
            }
        }

        private void OnDisable()
        {
            if (mqttManager != null)
            {
                mqttManager.MessageReceived -= HandleMessageReceived;
                if (subscribeOnEnable)
                {
                    mqttManager.Unsubscribe(topic);
                }
            }
        }

        public void Subscribe()
        {
            ResolveManager();
            if (mqttManager == null)
            {
                Debug.LogError("MQTTSubscriberRaw: MQTTManager nao encontrado.");
                return;
            }

            mqttManager.Subscribe(topic, qos);
        }

        private void HandleMessageReceived(string receivedTopic, string payload)
        {
            if (!string.Equals(receivedTopic, topic, StringComparison.Ordinal))
            {
                return;
            }

            receivedMessage = payload;
            onMQTTReceive.Invoke(receivedMessage);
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
