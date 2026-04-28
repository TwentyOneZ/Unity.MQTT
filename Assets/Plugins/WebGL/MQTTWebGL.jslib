mergeInto(LibraryManager.library, {
  MQTTWebGL_Initialize: function (gameObjectNamePtr) {
    var gameObjectName = UTF8ToString(gameObjectNamePtr);

    window.unityMqttBridge = window.unityMqttBridge || {
      gameObjectName: "",
      client: null,
      subscriptions: {},
      automaticReconnect: true
    };

    window.unityMqttBridge.gameObjectName = gameObjectName;
  },

  MQTTWebGL_Connect: function (brokerUrlPtr, clientIdPtr, usernamePtr, passwordPtr, cleanSession, automaticReconnect) {
    var bridge = window.unityMqttBridge || null;
    if (!bridge) {
      console.error("MQTTWebGL: bridge nao inicializado.");
      return;
    }

    if (!window.Paho || !window.Paho.MQTT || !window.Paho.MQTT.Client) {
      SendMessage(bridge.gameObjectName, "OnWebGLError", "Biblioteca Paho JavaScript nao encontrada. Inclua paho-mqtt.js no template WebGL.");
      return;
    }

    var brokerUrl = UTF8ToString(brokerUrlPtr);
    var clientId = UTF8ToString(clientIdPtr);
    var username = UTF8ToString(usernamePtr);
    var password = UTF8ToString(passwordPtr);

    try {
      bridge.automaticReconnect = !!automaticReconnect;
      var parsedUrl = new URL(brokerUrl);
      var port = parsedUrl.port ? parseInt(parsedUrl.port, 10) : (parsedUrl.protocol === "wss:" ? 443 : 80);
      var path = parsedUrl.pathname && parsedUrl.pathname.length > 0 ? parsedUrl.pathname : "/mqtt";
      bridge.client = new window.Paho.MQTT.Client(parsedUrl.hostname, port, path, clientId);

      bridge.client.onConnectionLost = function (responseObject) {
        if (responseObject && responseObject.errorMessage) {
          SendMessage(bridge.gameObjectName, "OnWebGLError", responseObject.errorMessage);
        }

        SendMessage(bridge.gameObjectName, "OnWebGLDisconnected", "");
      };

      bridge.client.onMessageArrived = function (message) {
        var payload = JSON.stringify({
          topic: message.destinationName || "",
          payload: message.payloadString || ""
        });

        SendMessage(bridge.gameObjectName, "OnWebGLMessage", payload);
      };

      bridge.client.connect({
        userName: username || undefined,
        password: password || undefined,
        cleanSession: !!cleanSession,
        reconnect: !!automaticReconnect,
        useSSL: brokerUrl.indexOf("wss://") === 0,
        onSuccess: function () {
          SendMessage(bridge.gameObjectName, "OnWebGLConnected", "");

          Object.keys(bridge.subscriptions).forEach(function (topic) {
            bridge.client.subscribe(topic, { qos: bridge.subscriptions[topic] });
          });
        },
        onFailure: function (responseObject) {
          var errorMessage = responseObject && responseObject.errorMessage
            ? responseObject.errorMessage
            : "Falha desconhecida ao conectar no broker MQTT WebGL.";
          SendMessage(bridge.gameObjectName, "OnWebGLError", errorMessage);
        }
      });
    } catch (error) {
      SendMessage(bridge.gameObjectName, "OnWebGLError", error && error.message ? error.message : String(error));
    }
  },

  MQTTWebGL_Disconnect: function () {
    var bridge = window.unityMqttBridge || null;
    if (!bridge || !bridge.client) {
      return;
    }

    try {
      bridge.client.disconnect();
      SendMessage(bridge.gameObjectName, "OnWebGLDisconnected", "");
    } catch (error) {
      SendMessage(bridge.gameObjectName, "OnWebGLError", error && error.message ? error.message : String(error));
    }
  },

  MQTTWebGL_Subscribe: function (topicPtr, qos) {
    var bridge = window.unityMqttBridge || null;
    if (!bridge) {
      return;
    }

    var topic = UTF8ToString(topicPtr);
    bridge.subscriptions[topic] = qos;

    if (!bridge.client || !bridge.client.isConnected()) {
      return;
    }

    try {
      bridge.client.subscribe(topic, { qos: qos });
    } catch (error) {
      SendMessage(bridge.gameObjectName, "OnWebGLError", error && error.message ? error.message : String(error));
    }
  },

  MQTTWebGL_Unsubscribe: function (topicPtr) {
    var bridge = window.unityMqttBridge || null;
    if (!bridge) {
      return;
    }

    var topic = UTF8ToString(topicPtr);
    delete bridge.subscriptions[topic];

    if (!bridge.client || !bridge.client.isConnected()) {
      return;
    }

    try {
      bridge.client.unsubscribe(topic);
    } catch (error) {
      SendMessage(bridge.gameObjectName, "OnWebGLError", error && error.message ? error.message : String(error));
    }
  },

  MQTTWebGL_Publish: function (topicPtr, payloadPtr, qos, retained) {
    var bridge = window.unityMqttBridge || null;
    if (!bridge || !bridge.client || !bridge.client.isConnected()) {
      return;
    }

    var topic = UTF8ToString(topicPtr);
    var payload = UTF8ToString(payloadPtr);

    try {
      var message = new window.Paho.MQTT.Message(payload);
      message.destinationName = topic;
      message.qos = qos;
      message.retained = !!retained;
      bridge.client.send(message);
    } catch (error) {
      SendMessage(bridge.gameObjectName, "OnWebGLError", error && error.message ? error.message : String(error));
    }
  }
});
