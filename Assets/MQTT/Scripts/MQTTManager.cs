using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Events;

namespace MQTT
{
    /// <summary>
    /// Gerenciador unico de MQTT para Unity. A conexao real e delegada para
    /// um backend especifico da plataforma.
    /// </summary>
    public class MQTTManager : MonoBehaviour
    {
        [Header("Broker")]
        [SerializeField] private string address = "broker.hivemq.com";
        [SerializeField] private int port = 1883;
        [SerializeField] private string username = string.Empty;
        [SerializeField] private string password = string.Empty;
        [SerializeField] private string clientId = string.Empty;

        [Header("Connection")]
        [SerializeField] private bool autoConnect = true;
        [SerializeField] private bool disconnectOnDisable = true;
        [SerializeField] private int defaultQos = 0;
        [SerializeField] private bool cleanSession = true;
        [SerializeField] private bool automaticReconnect = true;
        [SerializeField] private bool useSsl = false;

        [Header("Platform")]
        [SerializeField] private MQTTBackendType preferredBackend = MQTTBackendType.Auto;
        [SerializeField] private string androidBridgeClass = "com.company.unitymqtt.PahoUnityBridge";

        [Header("Events")]
        [SerializeField] private BoolEvent onConnectionStateChanged = new BoolEvent();
        [SerializeField] private StringEvent onConnectionError = new StringEvent();
        [SerializeField] private MQTTMessageEvent onMessageReceived = new MQTTMessageEvent();

        private readonly Dictionary<string, SubscriptionEntry> subscribedTopics = new Dictionary<string, SubscriptionEntry>();
        private readonly Queue<Action> mainThreadActions = new Queue<Action>();
        private readonly object queueLock = new object();

        private IMQTTBackend backend;
        private bool isConnected;
        private string runtimeClientId;

        public string Address => address;
        public int Port => port;
        public string Username => username;
        public string Password => password;
        public string ClientId => string.IsNullOrWhiteSpace(clientId) ? GetOrCreateRuntimeClientId() : clientId;
        public int DefaultQos => Mathf.Clamp(defaultQos, 0, 2);
        public bool CleanSession => cleanSession;
        public bool AutomaticReconnect => automaticReconnect;
        public bool UseSsl => useSsl;
        public bool IsConnected => isConnected;
        public string AndroidBridgeClass => androidBridgeClass;
        public MQTTBackendType PreferredBackend => preferredBackend;

        public event Action<bool> ConnectionStateChanged;
        public event Action<string> ConnectionError;
        public event Action<string, string> MessageReceived;

        [Serializable]
        public class BoolEvent : UnityEvent<bool> { }

        [Serializable]
        public class StringEvent : UnityEvent<string> { }

        [Serializable]
        public class MQTTMessageEvent : UnityEvent<string, string> { }

        private sealed class SubscriptionEntry
        {
            public int Qos;
            public int Count;
        }

        private void Awake()
        {
            EnsureGameObjectName();
            backend = MQTTBackendFactory.Create(this);
            backend.Initialize();
        }

        private void OnEnable()
        {
            if (autoConnect)
            {
                Connect();
            }
        }

        private void Update()
        {
            FlushMainThreadActions();
            backend?.Tick();
        }

        private void OnDisable()
        {
            if (disconnectOnDisable)
            {
                Disconnect();
            }
        }

        private void OnDestroy()
        {
            Disconnect();
            backend?.Dispose();
        }

        public void Connect()
        {
            backend?.Connect(BuildSettings());
        }

        public void Disconnect()
        {
            backend?.Disconnect();

            if (isConnected)
            {
                SetConnectionState(false);
            }
        }

        public void Subscribe(string topic)
        {
            Subscribe(topic, DefaultQos);
        }

        public void Subscribe(string topic, int qos)
        {
            if (string.IsNullOrWhiteSpace(topic))
            {
                Debug.LogWarning("MQTTManager: topico de assinatura vazio.");
                return;
            }

            int safeQos = Mathf.Clamp(qos, 0, 2);
            bool shouldSubscribeNow = false;

            if (subscribedTopics.TryGetValue(topic, out SubscriptionEntry entry))
            {
                entry.Count++;
                entry.Qos = Mathf.Max(entry.Qos, safeQos);
            }
            else
            {
                subscribedTopics[topic] = new SubscriptionEntry
                {
                    Count = 1,
                    Qos = safeQos
                };
                shouldSubscribeNow = true;
            }

            if (!IsConnected)
            {
                return;
            }

            if (shouldSubscribeNow)
            {
                backend?.Subscribe(topic, safeQos);
            }
        }

        public void Unsubscribe(string topic)
        {
            if (string.IsNullOrWhiteSpace(topic))
            {
                return;
            }

            if (!subscribedTopics.TryGetValue(topic, out SubscriptionEntry entry))
            {
                return;
            }

            entry.Count--;
            if (entry.Count > 0)
            {
                return;
            }

            subscribedTopics.Remove(topic);

            if (!IsConnected)
            {
                return;
            }

            backend?.Unsubscribe(topic);
        }

        public void Publish(string topic, string payload)
        {
            Publish(topic, payload, DefaultQos, false);
        }

        public void Publish(string topic, string payload, int qos, bool retained)
        {
            if (string.IsNullOrWhiteSpace(topic))
            {
                Debug.LogWarning("MQTTManager: topico de publicacao vazio.");
                return;
            }

            if (!IsConnected)
            {
                Debug.LogWarning("MQTTManager: publicacao ignorada porque nao ha conexao ativa.");
                return;
            }

            backend?.Publish(topic, payload ?? string.Empty, Mathf.Clamp(qos, 0, 2), retained);
        }

        public void EnqueueMainThread(Action action)
        {
            if (action == null)
            {
                return;
            }

            lock (queueLock)
            {
                mainThreadActions.Enqueue(action);
            }
        }

        public void NotifyConnected()
        {
            EnqueueMainThread(() =>
            {
                if (!SetConnectionState(true))
                {
                    return;
                }

                foreach (KeyValuePair<string, SubscriptionEntry> entry in subscribedTopics)
                {
                    backend?.Subscribe(entry.Key, entry.Value.Qos);
                }
            });
        }

        public void NotifyDisconnected()
        {
            EnqueueMainThread(() => SetConnectionState(false));
        }

        public void NotifyError(string errorMessage)
        {
            EnqueueMainThread(() => RaiseConnectionError(errorMessage));
        }

        public void NotifyMessageReceived(string topic, string payload)
        {
            EnqueueMainThread(() =>
            {
                onMessageReceived.Invoke(topic, payload);
                MessageReceived?.Invoke(topic, payload);
            });
        }

        // Callback destinados ao UnitySendMessage do backend Android.
        public void OnJavaConnected(string payload)
        {
            if (backend is MQTTAndroidPahoBackend androidBackend)
            {
                androidBackend.OnJavaConnected(payload);
            }
        }

        public void OnJavaDisconnected(string payload)
        {
            if (backend is MQTTAndroidPahoBackend androidBackend)
            {
                androidBackend.OnJavaDisconnected(payload);
            }
        }

        public void OnJavaError(string payload)
        {
            if (backend is MQTTAndroidPahoBackend androidBackend)
            {
                androidBackend.OnJavaError(payload);
            }
        }

        public void OnJavaMessage(string payload)
        {
            if (backend is MQTTAndroidPahoBackend androidBackend)
            {
                androidBackend.OnJavaMessage(payload);
            }
        }

        public void OnWebGLConnected(string payload)
        {
            if (backend is MQTTWebGLBackend webglBackend)
            {
                webglBackend.OnWebGLConnected(payload);
            }
        }

        public void OnWebGLDisconnected(string payload)
        {
            if (backend is MQTTWebGLBackend webglBackend)
            {
                webglBackend.OnWebGLDisconnected(payload);
            }
        }

        public void OnWebGLError(string payload)
        {
            if (backend is MQTTWebGLBackend webglBackend)
            {
                webglBackend.OnWebGLError(payload);
            }
        }

        public void OnWebGLMessage(string payload)
        {
            if (backend is MQTTWebGLBackend webglBackend)
            {
                webglBackend.OnWebGLMessage(payload);
            }
        }

        private MQTTConnectionSettings BuildSettings()
        {
            return new MQTTConnectionSettings(
                address,
                port,
                username,
                password,
                ClientId,
                CleanSession,
                AutomaticReconnect,
                UseSsl);
        }

        private string GenerateClientId()
        {
            string baseId = SystemInfo.deviceUniqueIdentifier;
            if (string.IsNullOrWhiteSpace(baseId))
            {
                baseId = Application.platform.ToString();
            }

            const string prefix = "unity-";
            string sanitizedBaseId = SanitizeClientIdSegment(baseId);
            string uniqueSuffix = Guid.NewGuid().ToString("N");
            int maxBaseLength = Mathf.Max(1, 64 - prefix.Length - 1 - uniqueSuffix.Length);
            if (sanitizedBaseId.Length > maxBaseLength)
            {
                sanitizedBaseId = sanitizedBaseId.Substring(0, maxBaseLength);
            }

            return $"{prefix}{sanitizedBaseId}-{uniqueSuffix}";
        }

        private void EnsureGameObjectName()
        {
            if (preferredBackend == MQTTBackendType.AndroidPaho && gameObject.name != "MQTTManager")
            {
                Debug.LogWarning(
                    $"MQTTManager: o GameObject esta nomeado como '{gameObject.name}'. " +
                    "Se o backend Android usar UnitySendMessage, o nome recomendado e 'MQTTManager'.");
            }
        }

        private void FlushMainThreadActions()
        {
            while (true)
            {
                Action action = null;

                lock (queueLock)
                {
                    if (mainThreadActions.Count == 0)
                    {
                        return;
                    }

                    action = mainThreadActions.Dequeue();
                }

                action?.Invoke();
            }
        }

        private bool SetConnectionState(bool connected)
        {
            if (isConnected == connected)
            {
                return false;
            }

            isConnected = connected;
            onConnectionStateChanged.Invoke(connected);
            ConnectionStateChanged?.Invoke(connected);
            return true;
        }

        private void RaiseConnectionError(string errorMessage)
        {
            Debug.LogError($"MQTTManager: {errorMessage}");
            onConnectionError.Invoke(errorMessage);
            ConnectionError?.Invoke(errorMessage);
        }

        private string GetOrCreateRuntimeClientId()
        {
            if (!string.IsNullOrEmpty(runtimeClientId))
            {
                return runtimeClientId;
            }

            runtimeClientId = GenerateClientId();
            return runtimeClientId;
        }

        private static string SanitizeClientIdSegment(string value)
        {
            StringBuilder builder = new StringBuilder(value.Length);

            for (int i = 0; i < value.Length; i++)
            {
                char character = value[i];
                if (char.IsLetterOrDigit(character))
                {
                    builder.Append(char.ToLowerInvariant(character));
                }
                else if (character == '-' || character == '_')
                {
                    builder.Append(character);
                }
            }

            return builder.Length > 0 ? builder.ToString() : "client";
        }
    }
}
