using System.Text.Json;
using KcfMonitoringSystem.Application.Common.Serialization;

namespace KcfMonitoringSystem.Tests;

public class MqttJsonPayloadSanitizerTests
{
    [Fact]
    public void Sanitize_RemovesRawNewlineInsideString()
    {
        const string payload = """
            {
              "Machine": {
                "REASON": "Perbaikan sensor tran
            sfer finger"
              }
            }
            """;

        var sanitizedPayload = JsonPayloadSanitizer.Sanitize(payload);
        using var document = JsonDocument.Parse(sanitizedPayload);

        Assert.Equal(
            "Perbaikan sensor transfer finger",
            document.RootElement.GetProperty("Machine").GetProperty("REASON").GetString());
    }

    [Fact]
    public void Sanitize_PreservesJsonWhitespaceOutsideStrings()
    {
        const string payload = "{\r\n\t\"Machine\": {\r\n\t\t\"REASON\": \"Sensor\"\r\n\t}\r\n}";

        var sanitizedPayload = JsonPayloadSanitizer.Sanitize(payload);

        Assert.Equal(payload, sanitizedPayload);
    }

    [Fact]
    public void Sanitize_PreservesExistingEscapesAndEscapesRawControlCharacters()
    {
        const string payload = "{\"value\":\"quoted: \\\"ok\\\"; slash: \\\\; tab:\tend\"}";

        var sanitizedPayload = JsonPayloadSanitizer.Sanitize(payload);
        using var document = JsonDocument.Parse(sanitizedPayload);

        Assert.Equal(
            "quoted: \"ok\"; slash: \\; tab:\tend",
            document.RootElement.GetProperty("value").GetString());
    }

    [Fact]
    public void Sanitize_RemovesInvalidControlCharactersOutsideStrings()
    {
        const string payload = "{\"value\":1}\u0001";

        var sanitizedPayload = JsonPayloadSanitizer.Sanitize(payload);

        Assert.Equal("{\"value\":1}", sanitizedPayload);
    }
}
