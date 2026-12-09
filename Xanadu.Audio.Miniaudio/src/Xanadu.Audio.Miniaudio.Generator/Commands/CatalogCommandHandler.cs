// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xanadu.Audio.Miniaudio.Generator.ClangSharp;
using Xanadu.Audio.Miniaudio.Generator.Extensions;
using Xanadu.Audio.Miniaudio.Generator.LayoutCatalog;
using Xanadu.Audio.Miniaudio.Generator.Model;
using Xanadu.Audio.Miniaudio.Generator.Services;

namespace Xanadu.Audio.Miniaudio.Generator.Commands;

/// <summary>
/// Runs the command "catalog", which decides what the layout catalog of the native library contains.
/// </summary>
/// <remarks>
/// <list type="number">
/// <item>ClangSharp runs once per target, with miniaudio.rsp and the target triple.</item>
/// <item>
/// <see cref="LayoutBuilder"/> compares the outputs. Structs whose layout differs between platforms (ma_device,
/// ma_context, anything with a mutex, ...) are opaque: the catalog lists their size, alignment and the offsets of the
/// fields whose types are the same everywhere. For all other structs it lists size, alignment and every field.
/// </item>
/// <item>
/// The catalog is written to xanadu-miniaudio/generated/: xma_catalog.c is compiled into the native library, and
/// xma_catalog.json is the input of the command "bindings".
/// </item>
/// </list>
/// </remarks>
/// <param name="context">The settings and paths of the generator.</param>
/// <param name="dotNetTools">Restores the local .NET tools.</param>
/// <param name="clangSharpService">Runs ClangSharp.</param>
internal sealed class CatalogCommandHandler(
    Context context,
    IDotNetTools dotNetTools,
    IClangSharpService clangSharpService) : ICommandHandler
{
    /// <inheritdoc/>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        await dotNetTools.RestoreAsync(cancellationToken);

        var outputs = await GenerateAllTargetsAsync(cancellationToken);
        var layout = new LayoutBuilder()
            .WithClangSharpOutputs(outputs)
            .WithPredefinedOpaqueTypes(PlatformSpecificTypes.Names)
            .Create();

        var catalog = CreateCatalog(outputs[0], layout);

        CatalogFiles.Save(catalog, context.CatalogDir);

        var portableCount = catalog.LayoutQueries.Count(query => query.Operator == LayoutOperator.Sizeof) - catalog.OpaqueTypes.Length;

        Console.WriteLine($"Catalog for miniaudio {catalog.MiniaudioVersion}: {catalog.LayoutQueries.Length} entries in {CatalogFiles.SourceFile(context.CatalogDir).FullName}.");
        Console.WriteLine($"  {portableCount} portable structs, {catalog.OpaqueTypes.Length} opaque ({string.Join(", ", catalog.OpaqueTypes.Select(type => type.TypeName))}).");

        if (catalog.UnavailableTypeNames.Length > 0)
        {
            Console.WriteLine($"  Not on every platform: {string.Join(", ", catalog.UnavailableTypeNames)}.");
        }
    }

    #region Implementation
    /// <summary>
    /// Runs ClangSharp for all targets. The runs are independent (one folder each), so up to one run per processor
    /// runs at a time; the first failure cancels the others.
    /// </summary>
    /// <returns>The outputs in the order of <see cref="GetPlatformTargets"/>, the primary target first.</returns>
    private async Task<ClangSharpOutput[]> GenerateAllTargetsAsync(CancellationToken cancellationToken)
    {
        using var failure = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using var throttle = new SemaphoreSlim(Environment.ProcessorCount);

        async Task<ClangSharpOutput> GenerateAsync(PlatformTarget platformTarget)
        {
            await throttle.WaitAsync(failure.Token);

            try
            {
                return await clangSharpService.GenerateAsync(
                    "catalog-" + platformTarget.GetPlatformString(),
                    platformTarget,
                    ClangSharpArgs.RemapSelf(PlatformSpecificTypes.Names),
                    failure.Token);
            }
            catch
            {
                await failure.CancelAsync();
                throw;
            }
            finally
            {
                throttle.Release();
            }
        }

        var runs = GetPlatformTargets().Select(GenerateAsync).ToArray();

        try
        {
            return await Task.WhenAll(runs);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested
            && runs.Select(run => run.Exception?.InnerException).FirstOrDefault(e => e is not null and not OperationCanceledException) is { } cause)
        {
            // Report the failure that canceled the other runs, not one of the cancellations.
            ExceptionDispatchInfo.Throw(cause);
            throw;
        }
    }

    /// <summary>
    /// Gets all supported targets, the primary target first. All of them are 64-bit.
    /// </summary>
    private IEnumerable<PlatformTarget> GetPlatformTargets() =>
    [
        context.PrimaryPlatformTarget,
        .. Enum.GetValues<PlatformTarget>().Where(platformTarget => platformTarget != context.PrimaryPlatformTarget),
    ];

    /// <summary>
    /// Creates the catalog entries of all top-level structs of the primary target and of the opaque types.
    /// </summary>
    private Catalog CreateCatalog(ClangSharpOutput primary, Layout layout)
    {
        var opaqueTypes = new List<OpaqueType>();
        var layoutQueries = new List<LayoutQuery>();

        var portableTypeNames = primary.GetTopLevelTypes(TypeDeclKind.Struct)
            .Select(typeDecl => typeDecl.Name)
            .Where(name => !layout.Opaque.Contains(name) && !layout.Unavailable.Contains(name));

        foreach (var typeName in portableTypeNames.Concat(layout.Opaque).Distinct().Order())
        {
            layoutQueries.Add(new LayoutQuery(LayoutOperator.Sizeof, typeName));
            layoutQueries.Add(new LayoutQuery(LayoutOperator.Alignof, typeName));

            var typeDecl = primary.Types.GetValueOrDefault(typeName);

            if (layout.Opaque.Contains(typeName))
            {
                // The threading types are typedefs on the primary target: no C# declaration, no fields.
                CName[] fieldNames = typeDecl is null ? [] : [.. CatalogFields.OpaqueFields(typeDecl, primary, layout)];

                opaqueTypes.Add(new OpaqueType(typeName, fieldNames));
                layoutQueries.AddRange(fieldNames.Select(fieldName => new LayoutQuery(LayoutOperator.OffsetOf, typeName, fieldName)));
            }
            else
            {
                layoutQueries.AddRange(CatalogFields.EnumeratePortableFields((StructDeclarationSyntax)typeDecl!.Syntax)
                    .Select(field => new LayoutQuery(LayoutOperator.OffsetOf, typeName, new CName(field.Variable.Identifier.ValueText))));
            }
        }

        return new Catalog
        {
            MiniaudioVersion = context.Repository.GetVersion(),
            OpaqueTypes = [.. opaqueTypes],
            UnavailableTypeNames = [.. layout.Unavailable],
            LayoutQueries = [.. layoutQueries],
        };
    }
    #endregion
}
