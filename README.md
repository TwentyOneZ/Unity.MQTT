# Unity.MQTT

Biblioteca MQTT para Unity, compilável em múltiplas plataformas, com suporte a:

- Desktop/Editor via backend MQTT nativo em C#
- WebGL via backend JavaScript/WebSocket
- Android via backend Android Paho ou backend nativo C# (Auto seleciona o backend apropriado)

## Recursos

- Conexão MQTT gerenciada com `MQTTManager`
- Publicação de mensagens brutas com `MQTTPublisherRaw`
- Publicação de mensagens JSON estruturadas com `MQTTPublisherJSON`
- Assinatura de tópicos brutos com `MQTTSubscriberRaw`
- Assinatura de tópicos JSON com `MQTTSubscriberJSON`
- Eventos de conexão, erro e recebimento de mensagem

## Instalação

1. Copie a pasta `Assets/MQTT` e `Assets/Plugins` para o seu projeto Unity.
2. Adicione o prefab ou crie um `GameObject` vazio e anexe o componente `MQTTManager`.
3. Configure o endereço do broker, porta, usuário/senha, `clientId` e opções de conexão.

## Uso básico

### 1. `MQTTManager`

O `MQTTManager` é o núcleo do sistema MQTT. Ele conecta, publica, assina e envia eventos para os outros componentes.

Exemplo simples:

```csharp
using UnityEngine;
using MQTT;

public class Example : MonoBehaviour
{
    [SerializeField] private MQTTManager mqttManager;

    private void Start()
    {
        if (mqttManager != null)
        {
            mqttManager.Connect();
            mqttManager.ConnectionStateChanged += OnConnectionStateChanged;
            mqttManager.ConnectionError += OnConnectionError;
            mqttManager.MessageReceived += OnMessageReceived;
        }
    }

    private void OnDestroy()
    {
        if (mqttManager != null)
        {
            mqttManager.ConnectionStateChanged -= OnConnectionStateChanged;
            mqttManager.ConnectionError -= OnConnectionError;
            mqttManager.MessageReceived -= OnMessageReceived;
            mqttManager.Disconnect();
        }
    }

    private void OnConnectionStateChanged(bool isConnected)
    {
        Debug.Log("MQTT conectado: " + isConnected);
    }

    private void OnConnectionError(string error)
    {
        Debug.LogError("MQTT erro: " + error);
    }

    private void OnMessageReceived(string topic, string payload)
    {
        Debug.Log($"Recebido {topic}: {payload}");
    }
}
```

### 2. `MQTTPublisherRaw`

Use `MQTTPublisherRaw` para publicar payloads MQTT como texto simples.

Exemplo:

```csharp
using UnityEngine;
using MQTT;

public class RawPublisherExample : MonoBehaviour
{
    [SerializeField] private MQTTPublisherRaw publisher;

    private void Start()
    {
        if (publisher != null)
        {
            publisher.Publish("Olá MQTT do Unity!");
        }
    }
}
```

No Inspector, defina:

- `MQTT Manager`: referência ao `MQTTManager`
- `Topic`: tópico MQTT para publicar
- `QoS`: qualidade de serviço (0, 1 ou 2)
- `Retained`: mensagem retida ou não

### 3. `MQTTPublisherJSON`

Use `MQTTPublisherJSON` para enviar objetos JSON montados pelo `MQTTJsonUtility`.

Exemplo:

```csharp
using UnityEngine;
using MQTT;

public class JsonPublisherExample : MonoBehaviour
{
    [SerializeField] private MQTTPublisherJSON publisher;

    private void Start()
    {
        if (publisher != null)
        {
            publisher.SetPropertyValue("device", "status", "online");
            publisher.SetPropertyValue("device", "temperature", "32.5");
            publisher.Publish(publisher.Features);
        }
    }
}
```

No Inspector, crie e configure uma lista de `MQTTFeatureData` com propriedades `MQTTPropertyData`.

### 4. `MQTTSubscriberRaw`

Use `MQTTSubscriberRaw` para assinar um tópico e receber mensagens como texto simples.

Exemplo:

```csharp
using UnityEngine;
using MQTT;

public class RawSubscriberExample : MonoBehaviour
{
    [SerializeField] private MQTTSubscriberRaw subscriber;

    private void OnEnable()
    {
        if (subscriber != null)
        {
            subscriber.onMQTTReceive.AddListener(OnMessageReceived);
            subscriber.Subscribe();
        }
    }

    private void OnDisable()
    {
        if (subscriber != null)
        {
            subscriber.onMQTTReceive.RemoveListener(OnMessageReceived);
        }
    }

    private void OnMessageReceived(string payload)
    {
        Debug.Log("Mensagem MQTT bruta recebida: " + payload);
    }
}
```

No Inspector, defina:

- `Topic`: tópico MQTT a ser assinado
- `QoS`: qualidade de serviço
- `Subscribe On Enable`: se assina automaticamente ao habilitar o GameObject

### 5. `MQTTSubscriberJSON`

Use `MQTTSubscriberJSON` para receber mensagens JSON e convertê-las em `MQTTFeatureCollection`.

Exemplo:

```csharp
using UnityEngine;
using MQTT;

public class JsonSubscriberExample : MonoBehaviour
{
    [SerializeField] private MQTTSubscriberJSON subscriber;

    private void OnEnable()
    {
        if (subscriber != null)
        {
            subscriber.onMQTTReceive.AddListener(OnFeatureCollectionReceived);
            subscriber.onInvalidPayload.AddListener(OnInvalidPayload);
            subscriber.Subscribe();
        }
    }

    private void OnDisable()
    {
        if (subscriber != null)
        {
            subscriber.onMQTTReceive.RemoveListener(OnFeatureCollectionReceived);
            subscriber.onInvalidPayload.RemoveListener(OnInvalidPayload);
        }
    }

    private void OnFeatureCollectionReceived(MQTTFeatureCollection collection)
    {
        Debug.Log("JSON MQTT recebido com " + collection.Features.Length + " features.");
        string value = subscriber.GetValue("device", "status");
        Debug.Log("Status do dispositivo: " + value);
    }

    private void OnInvalidPayload(string payload)
    {
        Debug.LogWarning("Payload JSON inválido: " + payload);
    }
}
```

No Inspector, configure o tópico e a lista de features esperadas para análise de JSON.

## Observações

- `MQTTManager` tenta conectar automaticamente se `Auto Connect` estiver habilitado.
- `MQTTManager` reconecta e re-subscreve automaticamente aos tópicos registrados após reconexão.
- Se `Preferred Backend` estiver em `Auto`, o backend correto será escolhido com base na plataforma de build.
- Para WebGL, o broker deve suportar MQTT sobre WebSocket (`ws://` ou `wss://`).

## Backend suportados

- `NativeCSharp`: Editor, Windows, Linux, Android e outros builds nativos.
- `WebGLJavaScript`: WebGL via WebSocket.
- `AndroidPaho`: Android via plugin Paho Java.

## Como usar no Unity

1. Adicione `MQTTManager` a um GameObject.
2. Configure parâmetros de broker e plataforma.
3. Adicione componentes `MQTTPublisherRaw`, `MQTTPublisherJSON`, `MQTTSubscriberRaw` ou `MQTTSubscriberJSON` a outros GameObjects.
4. Conecte referências `MQTT Manager` no Inspector ou deixe o componente resolver automaticamente o `MQTTManager` no Awake.

## Scripts de exemplo

Scripts de exemplo podem ser encontrados em `Assets/Scripts`.

## Licença

Este projeto é licenciado sob a [MIT License](https://opensource.org/licenses/MIT).
