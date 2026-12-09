// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Xanadu.Audio.Miniaudio.Generator.Model;

namespace Xanadu.Audio.Miniaudio.Generator.JsonConverters;

/// <summary>
/// Converts a <see cref="LayoutQuery"/> to and from the C expression in the catalog's entries:
/// <c>sizeof(ma_engine)</c>, <c>alignof(ma_engine)</c> or <c>offsetof(ma_engine, pResourceManager)</c>.
/// </summary>
internal sealed partial class LayoutQueryJsonConverter : JsonConverter<LayoutQuery>
{
    public override LayoutQuery Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException($"Expected a string for {nameof(LayoutQuery)}, got {reader.TokenType}.");
        }

        var text = reader.GetString()!;
        var match = Expression().Match(text);

        if (!match.Success)
        {
            throw new JsonException($"Invalid layout query '{text}'.");
        }

        var typeName = match.Groups["type"].Value;
        var field = match.Groups["field"];

        return (match.Groups["operator"].Value, field.Success) switch
        {
            ("sizeof", false) => new LayoutQuery(LayoutOperator.Sizeof, new CName(typeName)),
            ("alignof", false) => new LayoutQuery(LayoutOperator.Alignof, new CName(typeName)),
            ("offsetof", true) => new LayoutQuery(LayoutOperator.OffsetOf, new CName(typeName), new CName(field.Value)),
            _ => throw new JsonException($"Invalid layout query '{text}': offsetof needs a field, sizeof and alignof take none."),
        };
    }

    public override void Write(Utf8JsonWriter writer, LayoutQuery value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.ToCString());
    }

    #region Implementation
    [GeneratedRegex(@"^(?<operator>sizeof|alignof|offsetof)\(\s*(?<type>[A-Za-z_][A-Za-z0-9_]*)\s*(?:,\s*(?<field>[A-Za-z_][A-Za-z0-9_]*)\s*)?\)$")]
    private static partial Regex Expression();
    #endregion
}
