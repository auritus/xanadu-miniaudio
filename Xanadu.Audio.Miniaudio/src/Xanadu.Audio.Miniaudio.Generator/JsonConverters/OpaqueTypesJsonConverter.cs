// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Xanadu.Audio.Miniaudio.Generator.Model;

namespace Xanadu.Audio.Miniaudio.Generator.JsonConverters;

/// <summary>
/// Converts the opaque types to and from the catalog's "opaque" object: one property per type, named after the C
/// type, whose value lists the member names, e.g. <c>"ma_context": ["callbacks", "backend"]</c>.
/// </summary>
/// <remarks>
/// The type name is the property name, so this converts the whole collection: a converter for a single
/// <see cref="OpaqueType"/> only sees the array. Types are written in ordinal order, members in their given order.
/// </remarks>
internal sealed class OpaqueTypesJsonConverter : JsonConverter<OpaqueType[]>
{
    public override OpaqueType[] Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        Expect(ref reader, JsonTokenType.StartObject);

        var types = new List<OpaqueType>();
        var names = new HashSet<CName>();

        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            Expect(ref reader, JsonTokenType.PropertyName);

            var typeName = new CName(reader.GetString()!);

            if (!names.Add(typeName))
            {
                throw new JsonException($"Opaque type '{typeName}' is listed twice.");
            }

            reader.Read();
            Expect(ref reader, JsonTokenType.StartArray);

            var memberNames = new List<CName>();

            while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            {
                Expect(ref reader, JsonTokenType.String);
                memberNames.Add(new CName(reader.GetString()!));
            }

            types.Add(new OpaqueType(typeName, [.. memberNames]));
        }

        return [.. types];
    }

    public override void Write(Utf8JsonWriter writer, OpaqueType[] value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();

        foreach (var type in value.OrderBy(t => t.TypeName))
        {
            writer.WriteStartArray(type.TypeName.Value);

            foreach (var memberName in type.MemberNames)
            {
                writer.WriteStringValue(memberName.Value);
            }

            writer.WriteEndArray();
        }

        writer.WriteEndObject();
    }

    #region Implementation
    /// <summary>
    /// Ensures that the reader is at a token of the expected type.
    /// </summary>
    /// <exception cref="JsonException">The reader is at another token.</exception>
    private static void Expect(ref Utf8JsonReader reader, JsonTokenType tokenType)
    {
        if (reader.TokenType != tokenType)
        {
            throw new JsonException($"Expected {tokenType} in the opaque types, got {reader.TokenType}.");
        }
    }
    #endregion
}
