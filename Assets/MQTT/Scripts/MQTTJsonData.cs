using System;
using UnityEngine;
using UnityEngine.Events;

namespace MQTT
{
    [Serializable]
    public class MQTTPropertyData
    {
        public string Name;
        public string Value;
    }

    [Serializable]
    public class MQTTFeatureData
    {
        public string FeatureName;
        public MQTTPropertyData[] Properties = Array.Empty<MQTTPropertyData>();
    }

    [Serializable]
    public class MQTTFeatureCollection
    {
        public MQTTFeatureData[] Features = Array.Empty<MQTTFeatureData>();
    }

    [Serializable]
    public class MQTTFeatureCollectionEvent : UnityEvent<MQTTFeatureCollection> { }

    [Serializable]
    public class MQTTStringEvent : UnityEvent<string> { }
}
