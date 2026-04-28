using UnityEngine;
using MQTT;

public class ActivateLeverMQTT : MonoBehaviour
{
    [SerializeField] private MQTTSubscriberRaw mqttSubscriber;
    [SerializeField] private RotateX rotateObject;
    [SerializeField] private SwitchLights switchLightsObject;
    [SerializeField] private string onMessage;
    [SerializeField] private string offMessage;

    private void Awake()
    {
        if (mqttSubscriber != null)
        {
            mqttSubscriber.onMQTTReceive.AddListener(OnMessageReceived);
        }
    }

    private void OnDestroy()
    {
        if (mqttSubscriber != null)
        {
            mqttSubscriber.onMQTTReceive.RemoveListener(OnMessageReceived);
        }
    }

    private void OnMessageReceived(string message)
    {
        if (message == onMessage)
        {
            if (rotateObject != null)
            {
                rotateObject.isopen = true;
            }
            if (switchLightsObject != null && switchLightsObject.lightObject != null)
            {
                switchLightsObject.lightObject.SetActive(true);
            }
        }
        else if (message == offMessage)
        {
            if (rotateObject != null)
            {
                rotateObject.isopen = false;
            }
            if (switchLightsObject != null && switchLightsObject.lightObject != null)
            {
                switchLightsObject.lightObject.SetActive(false);
            }
        }
    }
}