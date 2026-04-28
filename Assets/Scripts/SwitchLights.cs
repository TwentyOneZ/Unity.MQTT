using UnityEngine;
using MQTT;

public class SwitchLights : MonoBehaviour, IInteractable
{
    [SerializeField] public GameObject lightObject;
    [SerializeField] private MQTTPublisherRaw mqttPublisher;
    [SerializeField] private string messageActive = "on";
    [SerializeField] private string messageInactive = "off";

    public void Interact()
    {
        if (lightObject != null)
        {
            // Inverte o estado atual da luz
            lightObject.SetActive(!lightObject.activeSelf);

            // Publica mensagem MQTT baseada no estado da luz
            if (mqttPublisher != null)
            {
                string message = lightObject.activeSelf ? messageActive : messageInactive;
                mqttPublisher.Publish(message);
            }
        }
    }
}