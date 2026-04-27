using UnityEngine;

namespace MQTT
{
    public class MQTTPublisherJSON : MonoBehaviour
    {
        [Header("MQTT")]
        [SerializeField] private MQTTManager mqttManager;

        [Header("Publication")]
        [SerializeField] private string topic = string.Empty;
        [SerializeField] private MQTTFeatureData[] features = System.Array.Empty<MQTTFeatureData>();
        [SerializeField] private int qos = 0;
        [SerializeField] private bool retained;

        public string Topic => topic;
        public MQTTFeatureData[] Features => features;

        private void Awake()
        {
            ResolveManager();
        }

        public void Publish(MQTTFeatureData[] Features)
        {
            ResolveManager();
            if (mqttManager == null)
            {
                Debug.LogError("MQTTPublisherJSON: MQTTManager nao encontrado.");
                return;
            }

            string payload = MQTTJsonUtility.BuildJson(features);
            mqttManager.Publish(topic, payload, qos, retained);
        }

        public void SetPropertyValue(string featureName, string propertyName, string value)
        {
            if (features == null)
            {
                return;
            }

            for (int i = 0; i < features.Length; i++)
            {
                MQTTFeatureData feature = features[i];
                if (feature == null || feature.FeatureName != featureName || feature.Properties == null)
                {
                    continue;
                }

                for (int j = 0; j < feature.Properties.Length; j++)
                {
                    MQTTPropertyData property = feature.Properties[j];
                    if (property != null && property.Name == propertyName)
                    {
                        property.Value = value;
                        return;
                    }
                }
            }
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
