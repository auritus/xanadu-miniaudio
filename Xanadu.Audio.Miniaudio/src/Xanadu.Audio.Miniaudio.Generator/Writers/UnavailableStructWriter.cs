// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System.IO;
using Xanadu.Audio.Miniaudio.Generator.Model;

namespace Xanadu.Audio.Miniaudio.Generator.Writers;

/// <summary>
/// Writes a struct without layout, because it does not exist on every platform, e.g. one that exists only on Windows.
/// It can be used only through pointers.
/// </summary>
/// <param name="name">The C# name of the struct.</param>
internal sealed class UnavailableStructWriter(CSharpName name) : IFileGenerator
{
    /// <inheritdoc/>
    public void Write(TextWriter writer, IGeneratedFileContext context)
    {
        writer.WriteLine(context.Header);
        writer.WriteLine($"namespace {context.Namespace};");
        writer.WriteLine();
        writer.WriteLine("/// <summary>");
        writer.WriteLine($"/// <c>{name.Value}</c> exists only on some platforms and has no managed layout. Use it only through pointers.");
        writer.WriteLine("/// </summary>");
        writer.WriteLine($"public partial struct {name.Value}");
        writer.WriteLine("{");
        writer.WriteLine("}");
    }
}
