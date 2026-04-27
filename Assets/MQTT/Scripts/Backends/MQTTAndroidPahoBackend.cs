using System;
using UnityEngine;

namespace MQTT
{
    /// <summary>
    /// Backend Android que conversa com um plugin Java/Android baseado em Eclipse Paho.
    /// </summary>
    public class MQTTAndroidPahoBackend : IMQTTBackend
    {
        private readonly MQTTManager manager;

#if UNITY_ANDROID && !UNITY_EDITOR
        private AndroidJavaObject javaBridge;
#endif
        private bool initialized;

        [Serializable]
        private class JavaMessagePayload
        {
            public string topic;
            public string payload;
        }

        public MQTTAndroidPahoBackend(MQTTManager manager)
        {
            this.manager = manager;
        }

        public void Initialize()
        {
            initialized = true;

#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass bridgeClass = new AndroidJavaClass(manager.AndroidBridgeClass))
                {
                    javaBridge = bridgeClass.CallStatic<AndroidJavaObject>("create", manager.gameObject.name);
                }
            }
            catch (Exception ex)
            {
                manager.NotifyError(
                    "Nao foi possivel inicializar o plugin Java MQTT. " +
                    $"Classe esperada: {manager.AndroidBridgeClass}. " +
                    $"Detalhes: {ex.Message}");
            }
#else
            Debug.LogWarning("MQTTAndroidPahoBackend: backend Android selecionado fora do Android.");
#endif
        }

        public void Tick()
        {
        }

        public void Connect(MQTTConnectionSettings settings)
        {
            if (!initialized)
            {
                Initialize();
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            if (javaBridge == null)
            {
                manager.NotifyError(
                    "O backend Android Paho foi selecionado, mas o plugin Java MQTT nao foi encontrado " +
                    $"na classe {manager.AndroidBridgeClass}.");
                return;
            }

            try
            {
                javaBridge.Call(
                    "connect",
                    settings.BuildBrokerUri(),
                    settings.ClientId,
                    settings.Username,
                    settings.Password,
                    settings.CleanSession,
                    settings.AutomaticReconnect);
            }
            catch (Exception ex)
            {
                manager.NotifyError($"Falha ao conectar via backend Android Paho: {ex.Message}");
            }
#else
            manager.NotifyError("O backend Android Paho foi selecionado, mas a aplicacao nao esta rodando em Android.");
#endif
        }

        public void Disconnect()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                javaBridge?.Call("disconnect");
            }
            catch (Exception ex)
            {
                manager.NotifyError($"Falha ao desconectar via backend Android Paho: {ex.Message}");
            }
#endif
        }

        public void Subscribe(string topic, int qos)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                javaBridge?.Call("subscribe", topic, qos);
            }
            catch (Exception ex)
            {
                manager.NotifyError($"Falha ao assinar {topic}: {ex.Message}");
            }
#endif
        }

        public void Unsubscribe(string topic)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                javaBridge?.Call("unsubscribe", topic);
            }
            catch (Exception ex)
            {
                manager.NotifyError($"Falha ao remover assinatura de {topic}: {ex.Message}");
            }
#endif
        }

        public void Publish(string topic, string payload, int qos, bool retained)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                javaBridge?.Call("publish", topic, payload, qos, retained);
            }
            catch (Exception ex)
            {
                manager.NotifyError($"Falha ao publicar em {topic}: {ex.Message}");
            }
#endif
        }

        public void Dispose()
        {
            Disconnect();

#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                javaBridge?.Dispose();
                javaBridge = null;
            }
            catch
            {
            }
#endif
        }

        public void OnJavaConnected(string _)
        {
            manager.NotifyConnected();
        }

        public void OnJavaDisconnected(string _)
        {
            manager.NotifyDisconnected();
        }

        public void OnJavaError(string errorMessage)
        {
            manager.NotifyError(errorMessage);
        }

        public void OnJavaMessage(string jsonMessage)
        {
            if (string.IsNullOrWhiteSpace(jsonMessage))
            {
                return;
            }

            try
            {
                JavaMessagePayload message = JsonUtility.FromJson<JavaMessagePayload>(jsonMessage);
                if (message == null)
                {
                    manager.NotifyError("Mensagem MQTT nula recebida do plugin Java.");
                    return;
                }

                manager.NotifyMessageReceived(message.topic, message.payload);
            }
            catch (Exception ex)
            {
                manager.NotifyError($"Falha ao interpretar mensagem MQTT: {ex.Message}");
            }
        }
    }
}
