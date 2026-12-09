// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xanadu.Audio.Miniaudio.Generator.Extensions;

namespace Xanadu.Audio.Miniaudio.Generator.Writers;

/// <summary>
/// Writes Ma.Functions.cs: one <c>static readonly delegate* unmanaged[Cdecl]</c> field per DllImport, resolved from
/// the library that <c>MaLibrary</c> loads, plus <c>IsLoaded</c>. The wrappers in Ma.cs (<see cref="MethodClassWriter"/>)
/// call these fields.
/// </summary>
/// <remarks>
/// The fields are <c>static readonly</c>: once the class is initialized, the tiered JIT treats each entry point as a
/// constant, so a call is an indirect call through a known address and the null check disappears.
/// </remarks>
/// <param name="methodClass">The method class of the run with C# names.</param>
internal sealed class FunctionTableWriter(ClassDeclarationSyntax methodClass) : IFileGenerator
{
    /// <inheritdoc/>
    public void Write(TextWriter writer, IGeneratedFileContext context)
    {
        var externs = methodClass.GetExternMethods();

        writer.WriteLine(context.Header);
        writer.WriteLine("using System;");
        writer.WriteLine("using System.Diagnostics.CodeAnalysis;");
        writer.WriteLine();
        writer.WriteLine($"namespace {context.Namespace};");
        writer.WriteLine();
        writer.WriteLine($"public static unsafe partial class {methodClass.Identifier.ValueText}");
        writer.WriteLine("{");

        foreach (var method in externs)
        {
            var export = method.GetExportName();
            var type = FunctionPointerType(method);

            writer.WriteLine($"    private static readonly {type} _{export} = ({type})MaLibrary.GetExport(\"{export}\");");
            writer.WriteLine();
        }

        writer.WriteLine("    /// <summary>Whether the native library exports <paramref name=\"function\"/> (C name, e.g. <c>ma_engine_init</c>).</summary>");
        writer.WriteLine("    /// <remarks>Functions can be missing when miniaudio was compiled with <c>MA_NO_*</c> options.</remarks>");
        writer.WriteLine("    public static bool IsLoaded(string function) => function switch");
        writer.WriteLine("    {");

        foreach (var export in externs.Select(method => method.GetExportName()))
        {
            writer.WriteLine($"        \"{export}\" => _{export} != null,");
        }

        writer.WriteLine("        _ => false,");
        writer.WriteLine("    };");
        writer.WriteLine();
        writer.WriteLine("    [DoesNotReturn]");
        writer.WriteLine("    private static void ThrowNotLoaded(string function) =>");
        writer.WriteLine("        throw new EntryPointNotFoundException($\"{function} is not exported by the native library ({MaLibrary.Name}).\");");
        writer.WriteLine("}");
    }

    #region Implementation
    /// <summary>
    /// Gets the function pointer type of a method: <c>R f(A a, B b)</c> becomes
    /// <c>delegate* unmanaged[Cdecl]&lt;A, B, R&gt;</c>.
    /// </summary>
    private static string FunctionPointerType(MethodDeclarationSyntax method) =>
        $"delegate* unmanaged[Cdecl]<{string.Join(", ", method.ParameterList.Parameters.Select(p => p.Type!.ToString()).Append(method.ReturnType.ToString()))}>";
    #endregion
}
