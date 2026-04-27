using System;

namespace MQTT
{
    public interface IMQTTBackend : IDisposable
    {
        void Initialize();
        void Tick();
        void Connect(MQTTConnectionSettings settings);
        void Disconnect();
        void Subscribe(string topic, int qos);
        void Unsubscribe(string topic);
        void Publish(string topic, string payload, int qos, bool retained);
    }
}
