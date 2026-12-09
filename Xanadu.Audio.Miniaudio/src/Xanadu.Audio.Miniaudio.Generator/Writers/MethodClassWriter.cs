// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System.IO;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xanadu.Audio.Miniaudio.Generator.Extensions;

namespace Xanadu.Audio.Miniaudio.Generator.Writers;

/// <summary>
/// Writes Ma.cs: the file of the method class, in which each <c>[DllImport] static extern</c> method becomes a public
/// method with the same (renamed) name and parameters. It calls the private field <c>_ma_xxx</c> of the function
/// table (<see cref="FunctionTableWriter"/>), like VkCommands.
/// </summary>
/// <remarks>
/// ClangSharp's own <c>--with-manual-import</c> is not used: its fields lose parameter names and native types, which
/// document the API. The DllImport output keeps them.
/// </remarks>
/// <param name="methodClass">The method class of the run with C# names; its file starts with the header.</param>
internal sealed class MethodClassWriter(ClassDeclarationSyntax methodClass) : IFileGenerator
{
    /// <inheritdoc/>
    public void Write(TextWriter writer, IGeneratedFileContext context)
    {
        var unit = methodClass.SyntaxTree.GetCompilationUnitRoot();
        var options = (CSharpParseOptions)methodClass.SyntaxTree.Options;

        // The wrappers need MethodImpl instead of DllImport.
        var methods = unit.ReplaceNodes(methodClass.GetExternMethods(), (original, _) => ToWrapper(original, options));
        var interop = methods.Usings.FirstOrDefault(u => u.Name?.ToString() == "System.Runtime.InteropServices");

        if (interop is not null)
        {
            methods = methods.ReplaceNode(
                interop,
                interop.WithName(SyntaxFactory.ParseName("System.Runtime.CompilerServices").WithTriviaFrom(interop.Name!)));
        }
        else if (!methods.Usings.Any(u => u.Name?.ToString() == "System.Runtime.CompilerServices"))
        {
            methods = methods.AddUsings(SyntaxFactory.ParseCompilationUnit("using System.Runtime.CompilerServices;\n").Usings[0]);
        }

        methods.WriteTo(writer);
    }

    #region Implementation
    /// <summary>
    /// Creates the public wrapper of a DllImport, which calls the function pointer field.
    /// </summary>
    /// <remarks>
    /// The wrapper is parsed from text, so it is built in a <see cref="StringBuilder"/>; it is not written to a file directly.
    /// </remarks>
    private static MemberDeclarationSyntax ToWrapper(MethodDeclarationSyntax method, CSharpParseOptions options)
    {
        const string Indent = "    ";

        var export = method.GetExportName();
        var isVoid = method.ReturnType.ToString() == "void";
        var arguments = string.Join(", ", method.ParameterList.Parameters.Select(p => p.Identifier.Text));

        // Keep [return: NativeTypeName(...)]; drop [DllImport].
        var attributes = method.AttributeLists
            .Where(l => !l.Attributes.Any(a => a.Name.ToString() == "DllImport"))
            .Select(l => l.ToString());

        var sb = new StringBuilder();

        sb.AppendLine($"{Indent}/// <summary>Calls <c>{export}</c>.</summary>");
        sb.AppendLine($"{Indent}[MethodImpl(MethodImplOptions.AggressiveInlining)]");

        foreach (var attribute in attributes)
        {
            sb.AppendLine(Indent + attribute);
        }

        sb.AppendLine($"{Indent}public static {method.ReturnType} {method.Identifier.Text}{method.ParameterList}");
        sb.AppendLine($"{Indent}{{");
        sb.AppendLine($"{Indent}    var __f = _{export};");
        sb.AppendLine($"{Indent}    if (__f == null)");
        sb.AppendLine($"{Indent}    {{");
        sb.AppendLine($"{Indent}        ThrowNotLoaded(\"{export}\");");
        sb.AppendLine($"{Indent}    }}");
        sb.AppendLine();
        sb.AppendLine($"{Indent}    {(isVoid ? "" : "return ")}__f({arguments});");
        sb.AppendLine($"{Indent}}}");

        // Blank lines before the original method, then the wrapper's own indentation.
        var wrapper = SyntaxFactory.ParseMemberDeclaration(sb.ToString(), options: options)!;

        return wrapper.WithLeadingTrivia(
            method.GetLeadingTrivia()
                .Where(t => t.IsKind(SyntaxKind.EndOfLineTrivia))
                .Concat(wrapper.GetLeadingTrivia()));
    }
    #endregion
}
