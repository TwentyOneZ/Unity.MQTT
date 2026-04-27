using System;

namespace MQTT
{
    public struct MQTTConnectionSettings
    {
        public MQTTConnectionSettings(
            string address,
            int port,
            string username,
            string password,
            string clientId,
            bool cleanSession,
            bool automaticReconnect,
            bool useSsl)
        {
            Address = address ?? string.Empty;
            Port = port;
            Username = username ?? string.Empty;
            Password = password ?? string.Empty;
            ClientId = clientId ?? string.Empty;
            CleanSession = cleanSession;
            AutomaticReconnect = automaticReconnect;
            UseSsl = useSsl;
        }

        public string Address { get; }
        public int Port { get; }
        public string Username { get; }
        public string Password { get; }
        public string ClientId { get; }
        public bool CleanSession { get; }
        public bool AutomaticReconnect { get; }
        public bool UseSsl { get; }

        public string BuildBrokerUri()
        {
            string trimmedAddress = (Address ?? string.Empty).Trim().TrimEnd('/');
            if (trimmedAddress.Contains("://"))
            {
                return trimmedAddress;
            }

            string protocol = UseSsl ? "ssl" : "tcp";
            return $"{protocol}://{trimmedAddress}:{Port}";
        }

        public string BuildWebSocketUri()
        {
            string trimmedAddress = (Address ?? string.Empty).Trim().TrimEnd('/');
            if (trimmedAddress.Contains("://"))
            {
                return trimmedAddress;
            }

            string protocol = UseSsl ? "wss" : "ws";
            return $"{protocol}://{trimmedAddress}:{Port}/mqtt";
        }

        public bool TryGetNativeEndpoint(out string host, out int port, out bool useSsl, out string errorMessage)
        {
            host = string.Empty;
            port = Port > 0 ? Port : (UseSsl ? 8883 : 1883);
            useSsl = UseSsl;
            errorMessage = string.Empty;

            string trimmedAddress = (Address ?? string.Empty).Trim().TrimEnd('/');
            if (string.IsNullOrWhiteSpace(trimmedAddress))
            {
                errorMessage = "O endereco do broker MQTT esta vazio.";
                return false;
            }

            if (!trimmedAddress.Contains("://"))
            {
                host = NormalizeHost(trimmedAddress);
                return true;
            }

            if (!Uri.TryCreate(trimmedAddress, UriKind.Absolute, out Uri brokerUri) ||
                string.IsNullOrWhiteSpace(brokerUri.Host))
            {
                errorMessage = $"Endereco MQTT invalido: {trimmedAddress}";
                return false;
            }

            switch (brokerUri.Scheme.ToLowerInvariant())
            {
                case "tcp":
                case "mqtt":
                    host = brokerUri.Host;
                    port = brokerUri.IsDefaultPort ? 1883 : brokerUri.Port;
                    useSsl = false;
                    return true;
                case "ssl":
                case "mqtts":
                    host = brokerUri.Host;
                    port = brokerUri.IsDefaultPort ? 8883 : brokerUri.Port;
                    useSsl = true;
                    return true;
                default:
                    errorMessage =
                        $"O protocolo '{brokerUri.Scheme}' nao e suportado pelo backend MQTT nativo. " +
                        "Use tcp://, ssl://, mqtt:// ou mqtts://.";
                    return false;
            }
        }

        private static string NormalizeHost(string value)
        {
            if (value.Length > 1 && value[0] == '[' && value[value.Length - 1] == ']')
            {
                return value.Substring(1, value.Length - 2);
            }

            return value;
        }
    }
}
