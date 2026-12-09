// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xanadu.Audio.Miniaudio.Generator.Model;

namespace Xanadu.Audio.Miniaudio.Generator.Writers;

/// <summary>
/// Writes the members of <see cref="StructMemoryMembers"/> for all portable structs into one file, as a second part
/// of each partial struct. Opaque and portable structs are then allocated the same way.
/// </summary>
/// <remarks>
/// <c>SizeOf</c> is the managed <c>sizeof</c>, which the tests compare with the native one. The alignment has no
/// managed counterpart, so <c>AlignOf</c> reads it from the catalog (<see cref="LayoutFields"/>).
/// </remarks>
internal sealed class PortableStructsWriter : IFileGenerator
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PortableStructsWriter"/> class.
    /// </summary>
    /// <param name="structs">The C# and C names of the top-level portable structs, in the order of the file.</param>
    public PortableStructsWriter(IEnumerable<(CSharpName Name, CName CType)> structs)
    {
        _structs = [.. structs];
        LayoutFields = [.. _structs.Select(s => new LayoutField(AlignKey(s.Name), new LayoutQuery(LayoutOperator.Alignof, s.CType)))];
    }

    /// <summary>
    /// Gets the <c>MaLayout</c> fields that the structs read, in order.
    /// </summary>
    public IReadOnlyList<LayoutField> LayoutFields { get; }

    /// <inheritdoc/>
    public void Write(TextWriter writer, IGeneratedFileContext context)
    {
        writer.WriteLine(context.Header);
        writer.WriteLine("using System.Runtime.InteropServices;");
        writer.WriteLine();
        writer.WriteLine($"namespace {context.Namespace};");

        foreach (var (name, cType) in _structs)
        {
            writer.WriteLine();
            writer.WriteLine($"public unsafe partial struct {name.Value}");
            writer.WriteLine("{");
            StructMemoryMembers.Write(writer, name.Value, cType.Value, $"(nuint)sizeof({name.Value})", $"(nuint)MaLayout.{AlignKey(name)}");
            writer.WriteLine("}");
        }
    }

    #region Implementation
    private readonly (CSharpName Name, CName CType)[] _structs;

    private static string AlignKey(CSharpName name) => $"{name.Value}__alignof";
    #endregion
}
