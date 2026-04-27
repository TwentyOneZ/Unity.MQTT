using System;
using UnityEngine;

namespace MQTT
{
    public class MQTTSubscriberJSON : MonoBehaviour
    {
        [Header("MQTT")]
        [SerializeField] private MQTTManager mqttManager;

        [Header("Read")]
        [SerializeField] private string topic = string.Empty;
        [SerializeField] private MQTTFeatureData[] features = Array.Empty<MQTTFeatureData>();
        [SerializeField] private int qos = 0;
        [SerializeField] private bool subscribeOnEnable = true;

        [Header("Runtime")]
        [SerializeField] private MQTTFeatureCollection lastReceived = new MQTTFeatureCollection();
        [SerializeField] private MQTTFeatureCollectionEvent onMQTTReceive = new MQTTFeatureCollectionEvent();
        [SerializeField] private MQTTStringEvent onInvalidPayload = new MQTTStringEvent();

        public string Topic => topic;
        public MQTTFeatureCollection LastReceived => lastReceived;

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
                Debug.LogError("MQTTSubscriberJSON: MQTTManager nao encontrado.");
                return;
            }

            mqttManager.Subscribe(topic, qos);
        }

        public string GetValue(string featureName, string propertyName)
        {
            MQTTFeatureData[] receivedFeatures = lastReceived?.Features ?? Array.Empty<MQTTFeatureData>();
            for (int i = 0; i < receivedFeatures.Length; i++)
            {
                MQTTFeatureData feature = receivedFeatures[i];
                if (feature == null || feature.FeatureName != featureName || feature.Properties == null)
                {
                    continue;
                }

                for (int j = 0; j < feature.Properties.Length; j++)
                {
                    MQTTPropertyData property = feature.Properties[j];
                    if (property != null && property.Name == propertyName)
                    {
                        return property.Value;
                    }
                }
            }

            return string.Empty;
        }

        private void HandleMessageReceived(string receivedTopic, string payload)
        {
            if (!string.Equals(receivedTopic, topic, StringComparison.Ordinal))
            {
                return;
            }

            if (!MQTTJsonUtility.TryParseFeatureCollection(payload, features, out MQTTFeatureCollection collection))
            {
                onInvalidPayload.Invoke(payload);
                return;
            }

            lastReceived = collection;
            features = collection.Features;
            onMQTTReceive.Invoke(collection);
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
