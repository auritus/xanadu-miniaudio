// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System.Collections.Generic;
using System.IO;

namespace Xanadu.Audio.Miniaudio.Generator.Writers;

/// <summary>
/// Writes the members that every struct of the bindings has: <c>SizeOf</c>, <c>AlignOf</c>, <c>Alloc</c> and
/// <c>Free</c>. miniaudio keeps pointers into its objects, so they live in native memory and never move.
/// </summary>
internal static class StructMemoryMembers
{
    /// <summary>
    /// Gets the names of the members, which no field of a struct may have.
    /// </summary>
    public static IReadOnlyList<string> Names { get; } = ["SizeOf", "AlignOf", "Alloc", "Free"];

    /// <summary>
    /// Writes the members, indented for the body of the struct.
    /// </summary>
    /// <param name="writer">Receives the members.</param>
    /// <param name="name">The C# name of the struct.</param>
    /// <param name="cType">The C name of the struct.</param>
    /// <param name="sizeExpression">The C# expression of type <c>nuint</c> for <c>SizeOf</c>.</param>
    /// <param name="alignExpression">The C# expression of type <c>nuint</c> for <c>AlignOf</c>.</param>
    public static void Write(TextWriter writer, string name, string cType, string sizeExpression, string alignExpression)
    {
        writer.WriteLine($"    /// <summary>Native <c>sizeof({cType})</c> on this platform.</summary>");
        writer.WriteLine($"    public static nuint SizeOf => {sizeExpression};");
        writer.WriteLine();
        writer.WriteLine($"    /// <summary>Native <c>_Alignof({cType})</c> on this platform.</summary>");
        writer.WriteLine($"    public static nuint AlignOf => {alignExpression};");
        writer.WriteLine();
        writer.WriteLine($"    /// <summary>Allocates zeroed, aligned native memory for one <c>{cType}</c>. Release it with <see cref=\"Free\"/>.</summary>");
        writer.WriteLine($"    public static {name}* Alloc()");
        writer.WriteLine("    {");
        writer.WriteLine($"        var p = ({name}*)NativeMemory.AlignedAlloc(SizeOf, AlignOf);");
        writer.WriteLine("        NativeMemory.Clear(p, SizeOf);");
        writer.WriteLine("        return p;");
        writer.WriteLine("    }");
        writer.WriteLine();
        writer.WriteLine("    /// <summary>Releases memory from <see cref=\"Alloc\"/>. Uninitialize the object first.</summary>");
        writer.WriteLine($"    public static void Free({name}* p) => NativeMemory.AlignedFree(p);");
    }
}
