// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xanadu.Audio.Miniaudio.Generator.Extensions;

namespace Xanadu.Audio.Miniaudio.Generator.Writers;

/// <summary>
/// Writes convenience overloads next to the raw pointer signatures of the method class. The hand-maintained table
/// overloads.txt says which parameters of which function change:
/// <list type="bullet">
///     <item>
///         <c>string</c>: <c>const char*</c> becomes <c>string</c>. On Windows the call goes to the <c>...W</c> twin
///         (UTF-16, no copy) when one exists, because miniaudio opens <c>char*</c> paths with the ANSI code page there.
///         Elsewhere the string is encoded to UTF-8 on the stack (pooled array for long strings).
///     </item>
///     <item>
///         <c>in</c>, <c>out</c>, <c>ref</c>: <c>T*</c> becomes <c>in T</c>, <c>out T</c> or <c>ref T</c>.
///     </item>
///     <item>
///         An enum name: <c>ma_uint32 flags</c> becomes that flags enum (<c>MaSoundFlags</c>, ...).
///     </item>
/// </list>
/// Every overload pins and forwards; apart from UTF-8 strings nothing is copied. Span overloads are hand-written (Ma.Spans.cs).
/// </summary>
internal sealed class OverloadWriter : IFileGenerator
{
    /// <summary>
    /// Initializes a new instance of the <see cref="OverloadWriter"/> class and checks the table against the methods.
    /// </summary>
    /// <param name="className">The name of the method class.</param>
    /// <param name="table">The table of the overloads, from overloads.txt.</param>
    /// <param name="methods">The DllImports of the method class.</param>
    /// <param name="enums">The C# names of all enums, for flags parameters.</param>
    /// <exception cref="GeneratorException">The table names an unknown function or parameter, or a change that does not fit.</exception>
    public OverloadWriter(
        string className,
        OverloadTable table,
        IReadOnlyList<MethodDeclarationSyntax> methods,
        IReadOnlySet<string> enums)
    {
        _className = className;

        var byCName = methods.ToDictionary(method => method.GetExportName(), StringComparer.Ordinal);

        if (table.Functions.Keys.FirstOrDefault(function => !byCName.ContainsKey(function)) is { } unknown)
        {
            throw new GeneratorException($"{table.Source}: function {unknown} does not exist.");
        }

        foreach (var method in methods)
        {
            var cName = method.GetExportName();

            if (!table.Functions.TryGetValue(cName, out var changes))
            {
                continue;
            }

            var ps = Classify(method, cName, changes, enums, table.Source);
            var twin = ps.Any(p => p.Kind == ParameterKind.String) ? FindWideTwin(cName, ps, byCName) : null;

            _overloads.Add(new Overload(method, cName, ps, twin));
        }
    }

    /// <summary>
    /// Gets the number of overloads.
    /// </summary>
    public int Count => _overloads.Count;

    /// <summary>
    /// Writes Ma.Overloads.cs.
    /// </summary>
    /// <param name="writer">Receives the file.</param>
    /// <param name="context">The header and namespace of the generated files.</param>
    public void Write(TextWriter writer, IGeneratedFileContext context)
    {
        writer.WriteLine(context.Header);

        // The header marks the file as auto-generated, where "string?" needs an explicit nullable context.
        writer.WriteLine("#nullable enable");
        writer.WriteLine();
        writer.WriteLine("using System;");
        writer.WriteLine("using System.Runtime.CompilerServices;");
        writer.WriteLine();
        writer.WriteLine($"namespace {context.Namespace};");
        writer.WriteLine();
        writer.WriteLine($"public static unsafe partial class {_className}");
        writer.WriteLine("{");

        for (var i = 0; i < _overloads.Count; i++)
        {
            if (i > 0)
            {
                writer.WriteLine();
            }

            WriteOverload(writer, _overloads[i]);
        }

        writer.WriteLine("}");
    }

    #region Implementation
    private readonly string _className;
    private readonly List<Overload> _overloads = [];

    /// <summary>
    /// Represents a function from the table with its classified parameters and, for strings on Windows, its
    /// <c>_w</c> twin.
    /// </summary>
    private sealed record Overload(MethodDeclarationSyntax Method, string CName, Param[] Parameters, MethodDeclarationSyntax? Twin);

    /// <summary>
    /// Specifies how the overload passes a parameter on.
    /// </summary>
    private enum ParameterKind
    {
        Direct,
        String,
        Flags,
        In,
        Out,
        Ref,
    }

    /// <summary>
    /// Applies the changes of the table to the parameters of a method.
    /// </summary>
    /// <exception cref="GeneratorException">A change names an unknown parameter or does not fit its type.</exception>
    private static Param[] Classify(MethodDeclarationSyntax method, string cName, IReadOnlyDictionary<string, string> changes, IReadOnlySet<string> enums, string source)
    {
        var parameters = method.ParameterList.Parameters;

        if (changes.Keys.FirstOrDefault(name => !parameters.Any(p => p.Identifier.ValueText == name)) is { } unknown)
        {
            throw new GeneratorException($"{source}: {cName} has no parameter {unknown}.");
        }

        return [.. parameters.Select(p =>
        {
            var param = Param.FromParameterSyntax(p);

            if (!changes.TryGetValue(p.Identifier.ValueText, out var change))
            {
                return param;
            }

            var isPointer = p.Type is PointerTypeSyntax { ElementType: not PointerTypeSyntax };

            return change switch
            {
                "string" when param.CSharpType == "sbyte*" => param with { Kind = ParameterKind.String, OverrideCSharpType = "string?" },
                "in" when isPointer => param with { Kind = ParameterKind.In, OverrideCSharpType = "in " + param.ElementType },
                "out" when isPointer => param with { Kind = ParameterKind.Out, OverrideCSharpType = "out " + param.ElementType },
                "ref" when isPointer => param with { Kind = ParameterKind.Ref, OverrideCSharpType = "ref " + param.ElementType },
                _ when enums.Contains(change) && param.CSharpType == "uint" => param with { Kind = ParameterKind.Flags, OverrideCSharpType = change },
                _ => throw new GeneratorException($"{source}: {cName}: {change} does not fit parameter {param.Name} of type {param.CSharpType}."),
            };
        })];
    }

    /// <summary>
    /// Finds the <c>xxx_w</c> function whose parameters equal those of xxx, with <c>wchar_t*</c> in place of every
    /// string.
    /// </summary>
    /// <returns>The twin, or <see langword="null"/> if there is none.</returns>
    private static MethodDeclarationSyntax? FindWideTwin(string cName, Param[] ps, Dictionary<string, MethodDeclarationSyntax> byCName)
    {
        if (!byCName.TryGetValue(cName + "_w", out var twin) || twin.ParameterList.Parameters.Count != ps.Length)
        {
            return null;
        }

        for (var i = 0; i < ps.Length; i++)
        {
            var twinType = twin.ParameterList.Parameters[i].Type!.ToString();

            if (ps[i].Kind == ParameterKind.String ? twinType != "MaWchar*" : twinType != ps[i].CSharpType)
            {
                return null;
            }
        }

        return twin;
    }

    /// <summary>
    /// Writes one overload: it pins the <c>in</c>, <c>out</c> and <c>ref</c> parameters, converts the strings and
    /// calls the raw signature, or the <c>_w</c> twin on Windows.
    /// </summary>
    private static void WriteOverload(TextWriter writer, Overload overload)
    {
        var (method, cName, ps, twin) = overload;
        var returnType = method.ReturnType.ToString();
        var isVoid = returnType == "void";

        writer.WriteLine($"    /// <summary>Calls <c>{cName}</c>.</summary>");
        writer.WriteLine($"    public static {returnType} {method.Identifier.Text}({string.Join(", ", ps.Select(p => $"{p.OverrideCSharpType} {p.Name}"))})");
        writer.WriteLine("    {");

        var body = new CodeBlock(writer, 2);

        foreach (var p in ps.Where(p => p.Kind == ParameterKind.Out))
        {
            body.AppendLine($"{p.Name} = default;");
        }

        foreach (var p in ps)
        {
            switch (p.Kind)
            {
                case ParameterKind.In:
                    body.Open($"fixed ({p.CSharpType} {Local(p)} = &Unsafe.AsRef(in {p.Name}))");
                    break;

                case ParameterKind.Out or ParameterKind.Ref:
                    body.Open($"fixed ({p.CSharpType} {Local(p)} = &{p.Name})");
                    break;
            }
        }

        var strings = ps.Where(p => p.Kind == ParameterKind.String).ToArray();

        if (twin is not null)
        {
            var depth = body.Depth;

            body.Open("if (OperatingSystem.IsWindows())");

            foreach (var p in strings)
            {
                body.Open($"fixed (char* {Local(p)}W = {p.Name})");
            }

            body.AppendLine(Call(twin.Identifier.Text, ps, wide: true, isVoid));

            if (isVoid)
            {
                body.AppendLine("return;");
            }

            body.CloseTo(depth);
            body.AppendLine("");
        }

        foreach (var p in strings)
        {
            body.AppendLine($"using Utf8Buffer {Local(p)}Utf8 = new({p.Name}, stackalloc byte[Utf8Buffer.StackSize]);");
        }

        foreach (var p in strings)
        {
            body.Open($"fixed (byte* {Local(p)} = {Local(p)}Utf8)");
        }

        body.AppendLine(Call(method.Identifier.Text, ps, wide: false, isVoid));
        body.CloseTo(0);
        writer.WriteLine("    }");
    }

    /// <summary>
    /// Gets the statement that calls <paramref name="target"/> with the pinned or converted arguments.
    /// </summary>
    private static string Call(string target, Param[] ps, bool wide, bool isVoid)
    {
        var args = ps.Select(p => p.Kind switch
        {
            ParameterKind.String => wide ? $"(MaWchar*){Local(p)}W" : $"(sbyte*){Local(p)}",
            ParameterKind.Flags => $"({p.CSharpType}){p.Name}",
            ParameterKind.In or ParameterKind.Out or ParameterKind.Ref => Local(p),
            _ => p.Name,
        });

        return $"{(isVoid ? "" : "return ")}{target}({string.Join(", ", args)});";
    }

    /// <summary>
    /// Gets the name of the local variable that holds the pinned or converted parameter.
    /// </summary>
    private static string Local(Param p) => "__" + p.Name.TrimStart('@');
    #endregion

    #region CodeBlock
    /// <summary>
    /// Writes nested blocks with consistent indentation.
    /// </summary>
    /// <param name="writer">Receives the code.</param>
    /// <param name="baseIndent">The indentation level of depth 0.</param>
    private sealed class CodeBlock(TextWriter writer, int baseIndent)
    {
        /// <summary>
        /// Gets the number of open blocks.
        /// </summary>
        public int Depth { get; private set; }

        /// <summary>
        /// Writes a line at the current depth; an empty line gets no indentation.
        /// </summary>
        public void AppendLine(string text)
        {
            if (text.Length > 0)
            {
                writer.Write(new string(' ', (baseIndent + Depth) * 4));
            }

            writer.WriteLine(text);
        }

        /// <summary>
        /// Writes <paramref name="header"/> and opens a block.
        /// </summary>
        public void Open(string header)
        {
            AppendLine(header);
            AppendLine("{");
            Depth++;
        }

        /// <summary>
        /// Closes blocks until <see cref="Depth"/> equals <paramref name="depth"/>.
        /// </summary>
        public void CloseTo(int depth)
        {
            while (Depth > depth)
            {
                Depth--;
                AppendLine("}");
            }
        }
    }
    #endregion

    #region Param
    /// <summary>
    /// Represents a parameter of an overload.
    /// </summary>
    /// <param name="Name">The parameter name.</param>
    /// <param name="CSharpType">The type in the raw signature.</param>
    /// <param name="Kind">How the overload passes the parameter on.</param>
    /// <param name="OverrideCSharpType">The type in the overload, with <c>in</c>, <c>out</c> or <c>ref</c>.</param>
    private sealed record Param(string Name, string CSharpType, ParameterKind Kind, string OverrideCSharpType)
    {
        /// <summary>
        /// Gets the type that a pointer parameter points to.
        /// </summary>
        public string ElementType => CSharpType.TrimEnd('*');

        /// <summary>
        /// Creates a parameter that the overload passes on unchanged.
        /// </summary>
        public static Param FromParameterSyntax(ParameterSyntax ps) =>
            new(Name: ps.Identifier.Text,
                CSharpType: ps.Type!.ToString(),
                Kind: ParameterKind.Direct,
                OverrideCSharpType: ps.Type!.ToString());
    }
    #endregion
}
