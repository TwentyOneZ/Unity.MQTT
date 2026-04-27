using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace MQTT
{
    /// <summary>
    /// Backend WebGL que delega a conexao MQTT over WebSocket para um plugin JavaScript.
    /// </summary>
    public class MQTTWebGLBackend : IMQTTBackend
    {
        private readonly MQTTManager manager;
        private bool initialized;

        [Serializable]
        private class WebGLMessagePayload
        {
            public string topic;
            public string payload;
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void MQTTWebGL_Initialize(string gameObjectName);

        [DllImport("__Internal")]
        private static extern void MQTTWebGL_Connect(
            string brokerUrl,
            string clientId,
            string username,
            string password,
            bool cleanSession,
            bool automaticReconnect);

        [DllImport("__Internal")]
        private static extern void MQTTWebGL_Disconnect();

        [DllImport("__Internal")]
        private static extern void MQTTWebGL_Subscribe(string topic, int qos);

        [DllImport("__Internal")]
        private static extern void MQTTWebGL_Unsubscribe(string topic);

        [DllImport("__Internal")]
        private static extern void MQTTWebGL_Publish(string topic, string payload, int qos, bool retained);
#endif

        public MQTTWebGLBackend(MQTTManager manager)
        {
            this.manager = manager;
        }

        public void Initialize()
        {
            initialized = true;

#if UNITY_WEBGL && !UNITY_EDITOR
            MQTTWebGL_Initialize(manager.gameObject.name);
#else
            Debug.LogWarning("MQTTWebGLBackend: backend WebGL selecionado fora do build WebGL.");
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

#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                MQTTWebGL_Connect(
                    settings.BuildWebSocketUri(),
                    settings.ClientId,
                    settings.Username,
                    settings.Password,
                    settings.CleanSession,
                    settings.AutomaticReconnect);
            }
            catch (Exception ex)
            {
                manager.NotifyError($"Falha ao conectar via backend WebGL: {ex.Message}");
            }
#else
            manager.NotifyError("O backend WebGL foi selecionado, mas a aplicacao nao esta rodando em WebGL.");
#endif
        }

        public void Disconnect()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                MQTTWebGL_Disconnect();
            }
            catch (Exception ex)
            {
                manager.NotifyError($"Falha ao desconectar via backend WebGL: {ex.Message}");
            }
#endif
        }

        public void Subscribe(string topic, int qos)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                MQTTWebGL_Subscribe(topic, qos);
            }
            catch (Exception ex)
            {
                manager.NotifyError($"Falha ao assinar {topic} via WebGL: {ex.Message}");
            }
#endif
        }

        public void Unsubscribe(string topic)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                MQTTWebGL_Unsubscribe(topic);
            }
            catch (Exception ex)
            {
                manager.NotifyError($"Falha ao remover assinatura de {topic} via WebGL: {ex.Message}");
            }
#endif
        }

        public void Publish(string topic, string payload, int qos, bool retained)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                MQTTWebGL_Publish(topic, payload, qos, retained);
            }
            catch (Exception ex)
            {
                manager.NotifyError($"Falha ao publicar em {topic} via WebGL: {ex.Message}");
            }
#endif
        }

        public void Dispose()
        {
            Disconnect();
        }

        public void OnWebGLConnected(string _)
        {
            manager.NotifyConnected();
        }

        public void OnWebGLDisconnected(string _)
        {
            manager.NotifyDisconnected();
        }

        public void OnWebGLError(string errorMessage)
        {
            manager.NotifyError(errorMessage);
        }

        public void OnWebGLMessage(string jsonMessage)
        {
            if (string.IsNullOrWhiteSpace(jsonMessage))
            {
                return;
            }

            try
            {
                WebGLMessagePayload message = JsonUtility.FromJson<WebGLMessagePayload>(jsonMessage);
                if (message == null)
                {
                    manager.NotifyError("Mensagem MQTT nula recebida do plugin WebGL.");
                    return;
                }

                manager.NotifyMessageReceived(message.topic, message.payload);
            }
            catch (Exception ex)
            {
                manager.NotifyError($"Falha ao interpretar mensagem MQTT WebGL: {ex.Message}");
            }
        }
    }
}
