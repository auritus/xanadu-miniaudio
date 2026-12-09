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
/// Represents the layout catalog, as stored in xma_catalog.json.
/// </summary>
internal sealed class Catalog
{
    /// <summary>
    /// Gets the version of the miniaudio.h that the catalog was created from.
    /// </summary>
    [JsonPropertyName("miniaudioVersion")]
    [JsonConverter(typeof(VersionJsonConverter))]
    public Version MiniaudioVersion { get; init; } = new(0, 0, 0);

    /// <summary>
    /// Gets the structs whose layout differs between platforms, with the fields that the catalog lists for them.
    /// </summary>
    [JsonPropertyName("opaque")]
    [JsonConverter(typeof(OpaqueTypesJsonConverter))]
    public OpaqueType[] OpaqueTypes { get; init; } = [];

    /// <summary>
    /// Gets the structs that are not declared on every target, so native code cannot measure them everywhere.
    /// </summary>
    [JsonPropertyName("unavailable")]
    public CName[] UnavailableTypeNames { get; init; } = [];

    /// <summary>
    /// Gets all entries of the catalog, in the order of xma_catalog.c.
    /// </summary>
    [JsonPropertyName("entries")]
    public LayoutQuery[] LayoutQueries { get; init; } = [];
}
