// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System.IO;
using Xanadu.Audio.Miniaudio.Generator.Model;

namespace Xanadu.Audio.Miniaudio.Generator;

/// <summary>
/// Represents the settings and paths that the commands share.
/// </summary>
internal sealed record Context
{
    /// <summary>
    /// Gets the name of the static class with the miniaudio functions, e.g. <c>Ma</c>.
    /// </summary>
    public required CSharpName StaticMethodClassName { get; init; }

    /// <summary>
    /// Gets the C# namespace of all generated types.
    /// </summary>
    public required Namespace ClangSharpNamespace { get; init; }

    /// <summary>
    /// Gets the repository with miniaudio and the projects.
    /// </summary>
    public required ICodeRepository Repository { get; init; }

    /// <summary>
    /// Gets the target whose declarations define the bindings. The layout comparison checks the others against it.
    /// </summary>
    public PlatformTarget PrimaryPlatformTarget { get; init; } = PlatformTarget.X86_64_PC_Windows_Msvc;

    /// <summary>
    /// Gets or initializes the folder for the intermediate ClangSharp output, with one folder and one log file per run.
    /// </summary>
    /// <remarks>
    /// The default is obj/codegen of the generator project.
    /// </remarks>
    public DirectoryInfo ClangSharpOutputDir
    {
        get => field ?? new DirectoryInfo(Path.Combine(GeneratorDir.FullName, "obj", "codegen"));
        init;
    }

    /// <summary>
    /// Gets or initializes the folder for the generated C# bindings.
    /// </summary>
    /// <remarks>
    /// The default is Generated of the bindings project.
    /// </remarks>
    public DirectoryInfo BindingsOutputDir
    {
        get => field ?? new DirectoryInfo(Path.Combine(BindingsProjectDir.FullName, "Generated"));
        init;
    }

    /// <summary>
    /// Gets the folder of the bindings project, which also holds the generated Directory.Build.props.
    /// </summary>
    public DirectoryInfo BindingsProjectDir => ProjectDir("src", "Xanadu.Audio.Miniaudio.Bindings");

    /// <summary>
    /// Gets the folder of the catalog files xma_catalog.json and xma_catalog.c.
    /// </summary>
    public DirectoryInfo CatalogDir => new(Path.Combine(Repository.Directory.FullName, "xanadu-miniaudio", "generated"));

    /// <summary>
    /// Gets the response file with the ClangSharp settings that all runs share.
    /// </summary>
    public FileInfo ResponseFile => GeneratorFile("miniaudio.rsp");

    /// <summary>
    /// Gets the template of the comment header of every generated C# file, with the auto-generated marker.
    /// </summary>
    public FileInfo HeaderTemplateFile => GeneratorFile("templates", "generated-header.txt");

    /// <summary>
    /// Gets the hand-maintained table of the overloads per function.
    /// </summary>
    public FileInfo OverloadsFile => GeneratorFile("overloads.txt");

    /// <summary>
    /// Gets the file with the test data: the managed sizeof and offsetof of the portable structs, which the tests
    /// compare with the catalog.
    /// </summary>
    public FileInfo TestDataFile => new(Path.Combine(ProjectDir("tests", "Xanadu.Audio.Miniaudio.Bindings.Tests").FullName, "Generated", "LayoutData.cs"));

    #region Implementation
    /// <summary>
    /// The folder of the C# projects below the repository root.
    /// </summary>
    private const string ProjectsFolder = "Xanadu.Audio.Miniaudio";

    /// <summary>
    /// Gets the folder of the generator project, with miniaudio.rsp, overloads.txt, templates and stubs.
    /// </summary>
    private DirectoryInfo GeneratorDir => ProjectDir("src", "Xanadu.Audio.Miniaudio.Generator");

    private DirectoryInfo ProjectDir(params string[] parts) =>
        new(Path.Combine([Repository.Directory.FullName, ProjectsFolder, .. parts]));

    private FileInfo GeneratorFile(params string[] parts) => new(Path.Combine([GeneratorDir.FullName, .. parts]));
    #endregion
}
