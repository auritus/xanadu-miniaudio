// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Text.Json.Serialization;
using Xanadu.Audio.Miniaudio.Generator.JsonConverters;

namespace Xanadu.Audio.Miniaudio.Generator.Model;

/// <summary>
/// Represents an entry of the catalog: the size or alignment of a type, or the offset of a field.
/// </summary>
/// <param name="Operator">What the entry measures.</param>
/// <param name="TypeName">The C name of the type.</param>
/// <param name="FieldName">The C name of the field; only for <see cref="LayoutOperator.OffsetOf"/>.</param>
[JsonConverter(typeof(LayoutQueryJsonConverter))]
internal sealed record LayoutQuery(
    LayoutOperator Operator,
    CName TypeName,
    CName? FieldName = null)
{
    /// <summary>
    /// Formats the entry as C expression, which is also its name in the catalog.
    /// </summary>
    /// <returns>
    /// <c>sizeof(ma_engine)</c>, <c>alignof(ma_engine)</c> or <c>offsetof(ma_engine, pResourceManager)</c>.
    /// </returns>
    /// <exception cref="InvalidOperationException">An <c>offsetof</c> entry has no field name.</exception>
    public string ToCString() => Operator switch
    {
        LayoutOperator.Sizeof => $"sizeof({TypeName.Value})",
        LayoutOperator.Alignof => $"alignof({TypeName.Value})",
        LayoutOperator.OffsetOf when FieldName is { } fieldName => $"offsetof({TypeName.Value}, {fieldName.Value})",
        LayoutOperator.OffsetOf => throw new InvalidOperationException($"offsetof({TypeName.Value}, ...) has no field name."),
        _ => throw new InvalidOperationException($"Unknown layout operator {Operator}."),
    };
}
