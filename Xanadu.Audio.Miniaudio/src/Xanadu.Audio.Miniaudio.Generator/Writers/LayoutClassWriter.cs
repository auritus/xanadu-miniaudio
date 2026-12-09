// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System.Collections.Generic;
using System.IO;

namespace Xanadu.Audio.Miniaudio.Generator.Writers;

/// <summary>
/// Writes MaLayout.cs: the sizes, alignments and field offsets that the structs read from the native catalog.
/// </summary>
/// <param name="fields">The fields of <c>MaLayout</c>, in order.</param>
internal sealed class LayoutClassWriter(IEnumerable<LayoutField> fields) : IFileGenerator
{
    /// <inheritdoc/>
    public void Write(TextWriter writer, IGeneratedFileContext context)
    {
        writer.WriteLine(context.Header);
        writer.WriteLine($"namespace {context.Namespace};");
        writer.WriteLine();
        writer.WriteLine("/// <summary>Sizes, alignments and field offsets of the structs, from the native catalog.</summary>");
        writer.WriteLine("/// <remarks>Static readonly fields: after tiering, the JIT folds them into constants.</remarks>");
        writer.WriteLine("internal static class MaLayout");
        writer.WriteLine("{");

        foreach (var field in fields)
        {
            writer.WriteLine($"    internal static readonly nint {field.Key} = (nint)MaCatalog.Get(\"{field.Query.ToCString()}\");");
        }

        writer.WriteLine("}");
    }
}
