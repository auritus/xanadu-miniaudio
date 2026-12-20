// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xanadu.Audio.Miniaudio.Generator.ClangSharp;
using Xanadu.Audio.Miniaudio.Generator.Extensions;
using Xanadu.Audio.Miniaudio.Generator.LayoutCatalog;
using Xanadu.Audio.Miniaudio.Generator.Model;
using Xanadu.Audio.Miniaudio.Generator.Services;
using Xanadu.Audio.Miniaudio.Generator.Writers;

namespace Xanadu.Audio.Miniaudio.Generator.Commands;

/// <summary>
/// Runs the command "bindings", which writes the C# API from xanadu-miniaudio/generated/xma_catalog.json.
/// </summary>
/// <remarks>
/// <list type="number">
/// <item>
/// ClangSharp runs for the primary target without renames. <see cref="NamingService"/> derives PascalCase names for
/// types, enum members, functions and struct fields (ma_engine to MaEngine, MA_SUCCESS to Success, ma_version to
/// Version, pUserData to PUserData).
/// </item>
/// <item>
/// ClangSharp runs again with these renames. Portable structs are copied unchanged and get <c>Alloc</c> and
/// <c>Free</c> (<see cref="PortableStructsWriter"/>); the opaque structs of the catalog are written by
/// <see cref="OpaqueStructWriter"/>. Both read native values through MaLayout (<see cref="LayoutClassWriter"/>).
/// </item>
/// <item>
/// The DllImports of the method class become wrappers (<see cref="MethodClassWriter"/>) that call a function table
/// (<see cref="FunctionTableWriter"/>), with overloads next to the raw signatures (<see cref="OverloadWriter"/>).
/// </item>
/// <item>The tests get the managed counterparts of the portable catalog entries (<see cref="TestDataWriter"/>).</item>
/// <item>The bindings project gets the miniaudio version (<see cref="VersionPropsWriter"/>).</item>
/// </list>
/// All generators are created before any file changes. They check their input, so a catalog without the needed entries
/// or a wrong overloads.txt stops the command with the previous files intact. Every generated file starts with the
/// auto-generated marker; before writing, only files with the marker are deleted from the output folder, so it can
/// also hold hand-written files.
/// </remarks>
/// <param name="context">The settings and paths of the generator.</param>
/// <param name="dotNetTools">Restores the local .NET tools.</param>
/// <param name="clangSharpService">Runs ClangSharp.</param>
internal sealed class BindingsCommandHandler(
    Context context,
    IDotNetTools dotNetTools,
    IClangSharpService clangSharpService) : ICommandHandler
{
    /// <inheritdoc/>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var catalog = CatalogFiles.Load(context.CatalogDir);

        await dotNetTools.RestoreAsync(cancellationToken);

        var (naming, primary) = await GenerateDeclarationsAsync(catalog, cancellationToken);
        var methodClass = primary.StaticMethodClass
            ?? throw new GeneratorException($"ClangSharp generated no method class {context.StaticMethodClassName}.");
        var structs = ClassifyStructs(catalog, naming, primary);

        // All generators first: they check their input before any file changes.
        var methodClassName = context.StaticMethodClassName.Value;
        var externs = methodClass.GetExternMethods();
        var overloads = new OverloadWriter(methodClassName, OverloadTable.Load(context.OverloadsFile), externs, GetEnumNames(primary));
        var (structGenerators, layoutFields) = CreateStructGenerators(primary, structs, naming);
        var testDataWriter = new TestDataWriter(primary, structs.Portable, naming);

        EnsureCatalogHas(catalog, testDataWriter.LayoutQueries.Concat(layoutFields.Select(field => field.Query)));

        (string FileName, IFileGenerator Generator)[] bindingsFiles =
        [
            (methodClassName + ".cs", new MethodClassWriter(methodClass)),
            (methodClassName + ".Functions.cs", new FunctionTableWriter(methodClass)),
            .. structGenerators,
            ("MaLayout.cs", new LayoutClassWriter(layoutFields)),
            (methodClassName + ".Overloads.cs", overloads),
        ];

        // Then the files.
        var files = CreateFileContext();
        var outputDir = context.BindingsOutputDir;

        DeleteGeneratedFiles(outputDir, files);

        var copiedCount = CopyPortableFiles(primary, structs.Dropped, outputDir);

        foreach (var (fileName, generator) in bindingsFiles)
        {
            files.Generate(new FileInfo(Path.Combine(outputDir.FullName, fileName)), generator);
        }

        files.Generate(context.TestDataFile, testDataWriter);

        // The package version starts with the miniaudio version.
        files.Generate(
            new FileInfo(Path.Combine(context.BindingsProjectDir.FullName, "Directory.Build.props")),
            new VersionPropsWriter(catalog.MiniaudioVersion));

        var fileCount = outputDir.EnumerateFiles("*.cs").Count(files.IsGenerated);

        Console.WriteLine($"Generated {fileCount} files in {outputDir.FullName}, namespace {files.Namespace}, for miniaudio {catalog.MiniaudioVersion}.");
        Console.WriteLine($"  {copiedCount} copied from {context.PrimaryPlatformTarget.GetPlatformString()}, {structs.Opaque.Count} opaque, {externs.Count} functions, " +
                          $"{overloads.Count} overloads, {naming.CNameToCSharpNameMap.Count} renames, {layoutFields.Count} catalog entries used, {testDataWriter.LayoutQueries.Count} tested.");
    }

    #region Implementation
    /// <summary>
    /// Represents the structs of the bindings, grouped by how they are written.
    /// </summary>
    /// <param name="Opaque">The opaque structs with their catalog entries, by C# name.</param>
    /// <param name="Unavailable">The structs that do not exist on every platform.</param>
    /// <param name="Portable">The C# and C names of the portable top-level structs, in ordinal order.</param>
    private sealed record StructSets(
        IReadOnlyDictionary<CSharpName, OpaqueType> Opaque,
        IReadOnlySet<CSharpName> Unavailable,
        IReadOnlyList<(CSharpName Name, CName CType)> Portable)
    {
        /// <summary>
        /// Gets the structs whose ClangSharp declaration is replaced: the opaque and the unavailable ones.
        /// </summary>
        public IReadOnlySet<CSharpName> Dropped { get; } = Opaque.Keys.Concat(Unavailable).ToHashSet();
    }

    /// <summary>
    /// Runs ClangSharp for the primary target twice: once for the C names, from which the renames follow, and once
    /// with the renames. The ma_xxx_flags enums are bit sets and get <c>[Flags]</c>.
    /// </summary>
    /// <returns>The renames and the output with C# names.</returns>
    private async Task<(INamingService Naming, ClangSharpOutput Primary)> GenerateDeclarationsAsync(
        Catalog catalog,
        CancellationToken cancellationToken)
    {
        var cNames = await clangSharpService.GenerateAsync(
            "names",
            context.PrimaryPlatformTarget,
            ClangSharpArgs.RemapSelf(PlatformSpecificTypes.Names),
            cancellationToken);
        var naming = new NamingService(
            cNames.Types.Values,
            cNames.Methods.Keys,
            catalog.OpaqueTypes.Select(opaqueType => opaqueType.TypeName));
        var flagsEnums = cNames.GetTopLevelTypes(TypeDeclKind.Enum)
            .Where(typeDecl => typeDecl.Name.Value.EndsWith("_flags", StringComparison.Ordinal))
            .Select(typeDecl => naming.GetCSharpName(typeDecl.Name));
        var primary = await clangSharpService.GenerateAsync(
            "bindings",
            context.PrimaryPlatformTarget,
            ClangSharpArgs.Remap(naming.CNameToCSharpNameMap, flagsEnums),
            cancellationToken);

        return (naming, primary);
    }

    /// <summary>
    /// Groups the structs by the catalog: opaque, unavailable, and all other top-level structs (portable).
    /// </summary>
    private static StructSets ClassifyStructs(Catalog catalog, INamingService naming, ClangSharpOutput primary)
    {
        var opaque = catalog.OpaqueTypes.ToDictionary(opaqueType => naming.GetCSharpName(opaqueType.TypeName));
        var unavailable = catalog.UnavailableTypeNames.Select(naming.GetCSharpName).ToHashSet();
        var portable = primary.GetTopLevelTypes(TypeDeclKind.Struct)
            .Select(typeDecl => new CSharpName(typeDecl.Name.Value))
            .Where(name => !opaque.ContainsKey(name) && !unavailable.Contains(name))
            .Order()
            .Select(name => (name, naming.GetCName(name)))
            .ToArray();

        return new StructSets(opaque, unavailable, portable);
    }

    /// <summary>
    /// Creates the generators of the unavailable and opaque structs and of the members of the portable structs.
    /// </summary>
    /// <returns>The generators with their file names, and the <c>MaLayout</c> fields they read.</returns>
    private static (List<(string FileName, IFileGenerator Generator)> Generators, List<LayoutField> LayoutFields) CreateStructGenerators(
        ClangSharpOutput primary,
        StructSets structs,
        INamingService naming)
    {
        var generators = new List<(string FileName, IFileGenerator Generator)>();
        var layoutFields = new List<LayoutField>();

        foreach (var name in structs.Unavailable.Where(name => primary.GetTypeDeclOrDefault(name) is not null))
        {
            generators.Add((name.Value + ".cs", new UnavailableStructWriter(name)));
        }

        var opaqueNames = structs.Opaque.Keys.ToHashSet();

        foreach (var (name, opaqueType) in structs.Opaque.OrderBy(entry => entry.Key))
        {
            var opaqueStruct = new OpaqueStructWriter(name, opaqueType, primary, opaqueNames, naming);

            generators.Add((name.Value + ".cs", opaqueStruct));
            layoutFields.AddRange(opaqueStruct.LayoutFields);
        }

        var portableStructs = new PortableStructsWriter(structs.Portable);

        generators.Add(("PortableStructs.cs", portableStructs));
        layoutFields.AddRange(portableStructs.LayoutFields);

        return (generators, layoutFields);
    }

    /// <summary>
    /// Gets the C# names of the top-level enums, which overloads.txt may name for flags parameters.
    /// </summary>
    private static HashSet<string> GetEnumNames(ClangSharpOutput primary) =>
        primary.GetTopLevelTypes(TypeDeclKind.Enum)
            .Select(typeDecl => typeDecl.Name.Value)
            .ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// Creates the context of the generated files from the header template and the namespace.
    /// </summary>
    private GeneratedFileContext CreateFileContext() =>
        new(
            header: File.ReadAllText(context.HeaderTemplateFile.FullName).TrimEnd(),
            ns: context.ClangSharpNamespace);

    /// <summary>
    /// Deletes the files with the auto-generated marker and keeps the hand-written ones.
    /// </summary>
    private static void DeleteGeneratedFiles(DirectoryInfo outputDir, IGeneratedFileContext files)
    {
        outputDir.Create();

        foreach (var file in outputDir.EnumerateFiles("*.cs").Where(files.IsGenerated))
        {
            file.Delete();
        }
    }

    /// <summary>
    /// Copies the files of the primary target that declare no opaque or unavailable type, except the method class.
    /// </summary>
    /// <returns>The number of copied files.</returns>
    private static int CopyPortableFiles(ClangSharpOutput primary, IReadOnlySet<CSharpName> droppedNames, DirectoryInfo outputDir)
    {
        var methodFile = primary.StaticMethodClass?.SyntaxTree.FilePath;
        var typesByFile = primary.Types.Values
            .Where(typeDecl => !typeDecl.IsNested)
            .ToLookup(typeDecl => typeDecl.File, StringComparer.Ordinal);
        var count = 0;

        foreach (var file in primary.Files)
        {
            if (file != methodFile && !typesByFile[file].Any(typeDecl => droppedNames.Contains(new CSharpName(typeDecl.Name.Value))))
            {
                File.Copy(file, Path.Combine(outputDir.FullName, Path.GetFileName(file)));
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// Ensures that the catalog has every entry the bindings read.
    /// </summary>
    /// <exception cref="GeneratorException">The catalog lacks some of <paramref name="queries"/>.</exception>
    private static void EnsureCatalogHas(Catalog catalog, IEnumerable<LayoutQuery> queries)
    {
        var missing = string.Join(", ", queries
            .Except(catalog.LayoutQueries)
            .Take(5)
            .Select(query => query.ToCString()));

        if (missing.Length > 0)
        {
            throw new GeneratorException($"xma_catalog.json lacks entries the bindings need ({missing}, ...). Run the command \"catalog\" again.");
        }
    }
    #endregion
}
