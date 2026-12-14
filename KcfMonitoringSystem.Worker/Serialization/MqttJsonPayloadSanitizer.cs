using KcfMonitoringSystem.Application.Common.Serialization;

namespace KcfMonitoringSystem.Worker.Serialization;

public static class MqttJsonPayloadSanitizer
{
    public static string Sanitize(string payload) => JsonPayloadSanitizer.Sanitize(payload);
}
