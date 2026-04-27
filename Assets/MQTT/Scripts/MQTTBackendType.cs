namespace MQTT
{
    public enum MQTTBackendType
    {
        Auto = 0,
        AndroidPaho = 1,
        NativeCSharp = 2,
        WebGLJavaScript = 3,
        DesktopStub = NativeCSharp
    }
}
