using System.Text;

namespace KcfMonitoringSystem.Application.Common.Serialization;

public static class JsonPayloadSanitizer
{
    public static string Sanitize(string payload)
    {
        ArgumentNullException.ThrowIfNull(payload);

        var sanitizedPayload = new StringBuilder(payload.Length);
        var isInsideString = false;
        var isEscaped = false;

        foreach (var character in payload)
        {
            if (isInsideString && char.IsControl(character))
            {
                if (character is '\n' or '\r')
                {
                    if (isEscaped)
                    {
                        sanitizedPayload.Length--;
                    }

                    isEscaped = false;
                    continue;
                }

                AppendEscapedControlCharacter(sanitizedPayload, character, isEscaped);
                isEscaped = false;
                continue;
            }

            if (!isInsideString && char.IsControl(character) && !IsJsonWhitespace(character))
            {
                continue;
            }

            sanitizedPayload.Append(character);

            if (!isInsideString)
            {
                if (character == '"')
                {
                    isInsideString = true;
                }

                continue;
            }

            if (isEscaped)
            {
                isEscaped = false;
                continue;
            }

            if (character == '\\')
            {
                isEscaped = true;
            }
            else if (character == '"')
            {
                isInsideString = false;
            }
        }

        return sanitizedPayload.ToString();
    }

    private static void AppendEscapedControlCharacter(
        StringBuilder sanitizedPayload,
        char character,
        bool escapePrefixAlreadyAppended)
    {
        if (!escapePrefixAlreadyAppended)
        {
            sanitizedPayload.Append('\\');
        }

        switch (character)
        {
            case '\t':
                sanitizedPayload.Append('t');
                break;
            case '\b':
                sanitizedPayload.Append('b');
                break;
            case '\f':
                sanitizedPayload.Append('f');
                break;
            default:
                sanitizedPayload.Append('u');
                sanitizedPayload.Append(((int)character).ToString("X4"));
                break;
        }
    }

    private static bool IsJsonWhitespace(char character) =>
        character is ' ' or '\t' or '\n' or '\r';
}
