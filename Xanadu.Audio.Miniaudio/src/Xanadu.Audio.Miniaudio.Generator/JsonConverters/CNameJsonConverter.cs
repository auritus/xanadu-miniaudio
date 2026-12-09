// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using Xanadu.Audio.Miniaudio.Generator.Model;

namespace Xanadu.Audio.Miniaudio.Generator.JsonConverters;

/// <summary>
/// Converts a <see cref="CName"/> to and from a plain JSON string.
/// </summary>
internal sealed class CNameJsonConverter : JsonConverter<CName>
{
    public override CName Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String
            ? new CName(reader.GetString()!)
            : throw new JsonException($"Expected a string for {nameof(CName)}, got {reader.TokenType}.");

    public override void Write(Utf8JsonWriter writer, CName value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.Value);
}
