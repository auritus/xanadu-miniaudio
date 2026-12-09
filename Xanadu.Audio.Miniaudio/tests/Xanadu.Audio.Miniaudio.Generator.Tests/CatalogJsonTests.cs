// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Linq;
using System.Text.Json;
using Xanadu.Audio.Miniaudio.Generator.Model;
using Xunit;

namespace Xanadu.Audio.Miniaudio.Generator.Tests;

public class CatalogJsonTests
{
    /// <summary>
    /// A small catalog in the format of xma_catalog.json (indented, LF).
    /// </summary>
    private const string Json =
        """
        {
          "miniaudioVersion": "0.11.25",
          "opaque": {
            "ma_device": [
              "pContext",
              "sampleRate"
            ],
            "ma_mutex": []
          },
          "unavailable": [
            "ma_pthread_mutex_t"
          ],
          "entries": [
            "sizeof(ma_device)",
            "alignof(ma_device)",
            "offsetof(ma_device, pContext)"
          ]
        }
        """;

    /// <summary>
    /// Options that write the format of xma_catalog.json: indented, LF on every OS.
    /// </summary>
    private static JsonSerializerOptions SerializerOptions { get; } = new()
    {
        WriteIndented = true,
        NewLine = "\n"
    };

    [Fact]
    public void CatalogIsReadFromJson()
    {
        var catalog = JsonSerializer.Deserialize<Catalog>(Json)!;

        Assert.Equal(new Version(0, 11, 25), catalog.MiniaudioVersion);
        Assert.Equal([new CName("ma_device"), new CName("ma_mutex")], catalog.OpaqueTypes.Select(type => type.TypeName));
        Assert.Equal([new CName("pContext"), new CName("sampleRate")], catalog.OpaqueTypes[0].MemberNames);
        Assert.Equal([new CName("ma_pthread_mutex_t")], catalog.UnavailableTypeNames);
        Assert.Equal(
            [
                new LayoutQuery(LayoutOperator.Sizeof, new CName("ma_device")),
                new LayoutQuery(LayoutOperator.Alignof, new CName("ma_device")),
                new LayoutQuery(LayoutOperator.OffsetOf, new CName("ma_device"), new CName("pContext")),
            ],
            catalog.LayoutQueries);
    }

    [Fact]
    public void CatalogIsWrittenInTheSameFormat()
    {
        var catalog = JsonSerializer.Deserialize<Catalog>(Json)!;

        Assert.Equal(Json, JsonSerializer.Serialize(catalog, SerializerOptions));
    }

    [Theory]
    [InlineData("0.11")]
    [InlineData("0.11.25.1")]
    [InlineData("latest")]
    public void InvalidVersionIsRejected(string version)
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Catalog>($"{{\"miniaudioVersion\": \"{version}\"}}"));
    }

    [Theory]
    [InlineData("sizeof(ma_device, pContext)")]
    [InlineData("offsetof(ma_device)")]
    [InlineData("lengthof(ma_device)")]
    public void InvalidLayoutQueryIsRejected(string query)
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<LayoutQuery>($"\"{query}\""));
    }

    [Fact]
    public void LayoutQueryFormatsAsCExpression()
    {
        Assert.Equal("sizeof(ma_engine)", new LayoutQuery(LayoutOperator.Sizeof, new CName("ma_engine")).ToCString());
        Assert.Equal("alignof(ma_engine)", new LayoutQuery(LayoutOperator.Alignof, new CName("ma_engine")).ToCString());
        Assert.Equal("offsetof(ma_engine, pDevice)", new LayoutQuery(LayoutOperator.OffsetOf, new CName("ma_engine"), new CName("pDevice")).ToCString());
    }
}
