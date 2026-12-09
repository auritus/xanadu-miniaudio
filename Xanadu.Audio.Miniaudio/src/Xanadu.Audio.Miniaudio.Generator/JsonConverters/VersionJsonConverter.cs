// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Xanadu.Audio.Miniaudio.Generator.JsonConverters;

/// <summary>
/// Converts a <see cref="Version"/> to and from a string with three parts, as miniaudio numbers its releases:
/// <c>major.minor.revision</c>, e.g. <c>"0.11.25"</c>.
/// </summary>
internal sealed class VersionJsonConverter : JsonConverter<Version>
{
    public override Version Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException($"Expected a string for {nameof(Version)}, got {reader.TokenType}.");
        }

        var text = reader.GetString()!;

        return Version.TryParse(text, out var version) && version is { Build: >= 0, Revision: < 0 }
            ? version
            : throw new JsonException($"Invalid version '{text}': expected major.minor.revision, e.g. 0.11.25.");
    }

    public override void Write(Utf8JsonWriter writer, Version value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString(fieldCount: 3));
}
