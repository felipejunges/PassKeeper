using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using PassKeeper.Models;

namespace PassKeeper.Services;

/// <summary>Moves secrets between JSON and encrypted memory without ever creating a string.</summary>
internal sealed class ProtectedSecretJsonConverter(SecretProtector protector) : JsonConverter<ProtectedSecret>
{
    public override bool HandleNull => true;

    public override ProtectedSecret Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
            throw new JsonException();

        // Unescaping never makes the text longer.
        using var bytes = new SensitiveBuffer(reader.ValueSpan.Length);
        var length = reader.CopyString(bytes.Span);
        return protector.Protect(bytes.Span[..length]);
    }

    public override void Write(Utf8JsonWriter writer, ProtectedSecret value, JsonSerializerOptions options)
    {
        using var bytes = protector.Reveal(value);
        writer.WriteStringValue(bytes.Span);
    }
}
