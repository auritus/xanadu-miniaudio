// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xanadu.Audio.Miniaudio.Generator.ClangSharp;
using Xanadu.Audio.Miniaudio.Generator.LayoutCatalog;
using Xanadu.Audio.Miniaudio.Generator.Model;
using Xanadu.Audio.Miniaudio.Generator.Services;

namespace Xanadu.Audio.Miniaudio.Generator.Writers;

/// <summary>
/// Writes the test data LayoutData.cs: the managed sizeof and offsetof of the portable structs, by catalog entry
/// name. The tests compare them with the native catalog.
/// </summary>
internal sealed class TestDataWriter : IFileGenerator
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TestDataWriter"/> class and determines the catalog entries of the
    /// structs with the C# expressions that measure them.
    /// </summary>
    /// <param name="output">The output of the primary target, generated with C# names.</param>
    /// <param name="structs">The C# and C names of the portable structs, in the order of the file.</param>
    /// <param name="naming">Gives the C names of the fields, which the catalog entries use.</param>
    /// <exception cref="ArgumentException">The output does not declare one of the structs.</exception>
    public TestDataWriter(ClangSharpOutput output, IEnumerable<(CSharpName Name, CName CType)> structs, INamingService naming)
    {
        foreach (var (name, cType) in structs)
        {
            var typeDecl = output.GetTypeDeclOrDefault(name)
                ?? throw new ArgumentException($"Type '{name}' is not in the output.", nameof(structs));

            _entries.Add(new Entry(new LayoutQuery(LayoutOperator.Sizeof, cType), $"sizeof({name.Value})"));

            foreach (var (field, variable) in CatalogFields.EnumeratePortableFields((StructDeclarationSyntax)typeDecl.Syntax))
            {
                // Relative to a real buffer: the JIT null-checks field addresses with large offsets.
                var member = $"(({name.Value}*)b)->{variable.Identifier.Text}";
                var expression = field.Modifiers.Any(SyntaxKind.FixedKeyword) ? $"(nint){member} - (nint)b" : $"(nint)(&{member}) - (nint)b";

                var cField = naming.GetFieldCName(cType, new CSharpName(variable.Identifier.ValueText));

                _entries.Add(new Entry(new LayoutQuery(LayoutOperator.OffsetOf, cType, cField), expression));
            }
        }

        LayoutQueries = [.. _entries.Select(entry => entry.Query)];
    }

    /// <summary>
    /// Gets the catalog entries that the tests compare, in order.
    /// </summary>
    public IReadOnlyList<LayoutQuery> LayoutQueries { get; }

    /// <inheritdoc/>
    public void Write(TextWriter writer, IGeneratedFileContext context)
    {
        writer.WriteLine(context.Header);
        writer.WriteLine($"namespace {context.Namespace}.Tests;");
        writer.WriteLine();
        writer.WriteLine("/// <summary>Managed sizeof and offsetof of the portable structs, by catalog entry name.</summary>");
        writer.WriteLine("internal static unsafe class LayoutData");
        writer.WriteLine("{");
        writer.WriteLine("    public static readonly string[] Names =");
        writer.WriteLine("    [");

        foreach (var entry in _entries)
        {
            writer.WriteLine($"        \"{entry.Query.ToCString()}\",");
        }

        writer.WriteLine("    ];");
        writer.WriteLine();
        writer.WriteLine("    /// <param name=\"b\">Any readable memory; offsets are measured relative to it and nothing is written.</param>");
        writer.WriteLine("    public static nint[] Managed(byte* b) =>");
        writer.WriteLine("    [");

        foreach (var entry in _entries)
        {
            writer.WriteLine($"        {entry.Expression},");
        }

        writer.WriteLine("    ];");
        writer.WriteLine("}");
    }

    #region Implementation
    private readonly List<Entry> _entries = [];

    /// <summary>
    /// Represents a catalog entry with the C# expression that measures it.
    /// </summary>
    private sealed record Entry(LayoutQuery Query, string Expression);
    #endregion
}
