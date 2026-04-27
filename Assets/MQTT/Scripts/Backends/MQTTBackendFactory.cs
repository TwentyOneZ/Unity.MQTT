namespace MQTT
{
    public static class MQTTBackendFactory
    {
        public static IMQTTBackend Create(MQTTManager manager)
        {
            MQTTBackendType backendType = ResolveBackendType(manager.PreferredBackend);

            switch (backendType)
            {
                case MQTTBackendType.AndroidPaho:
                    return new MQTTAndroidPahoBackend(manager);
                case MQTTBackendType.WebGLJavaScript:
                    return new MQTTWebGLBackend(manager);
                case MQTTBackendType.NativeCSharp:
                default:
                    return new MQTTNativeBackend(manager);
            }
        }

        private static MQTTBackendType ResolveBackendType(MQTTBackendType preferredBackend)
        {
            if (preferredBackend != MQTTBackendType.Auto)
            {
                return preferredBackend;
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            return MQTTBackendType.WebGLJavaScript;
#else
            return MQTTBackendType.NativeCSharp;
#endif
        }
    }
}
