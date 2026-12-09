// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

// Generates the layout catalog of the native library xanadu-miniaudio and the C# bindings
// Xanadu.Audio.Miniaudio.Bindings from externals/miniaudio/miniaudio.h.
//
// Usage: dotnet run --project Xanadu.Audio.Miniaudio/src/Xanadu.Audio.Miniaudio.Generator -- [catalog|bindings|all] [options]
//   catalog   Compares miniaudio.h on all targets; writes xanadu-miniaudio/generated/xma_catalog.{c,json}.
//             Rebuild the native library afterwards.
//   bindings  Writes the C# bindings from xma_catalog.json (Xanadu.Audio.Miniaudio/src/Xanadu.Audio.Miniaudio.Bindings/Generated).
//   all       Both, in this order (default).
// Options (bindings):
//   --namespace My.Company.Audio   C# namespace of all generated types.
//   --output path                  Folder for the generated files; relative to the current directory.

using System;
using System.IO;
using System.Threading;
using Xanadu.Audio.Miniaudio.Generator;
using Xanadu.Audio.Miniaudio.Generator.ClangSharp;
using Xanadu.Audio.Miniaudio.Generator.Commands;
using Xanadu.Audio.Miniaudio.Generator.Model;
using Xanadu.Audio.Miniaudio.Generator.Services;

var command = "all";
var ns = "Xanadu.Audio.Miniaudio.Bindings";

string? output = null;

for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "catalog" or "bindings" or "all" when i == 0:
            command = args[i];
            break;

        case "--namespace" when i + 1 < args.Length:
            ns = args[++i];
            break;

        case "--output" when i + 1 < args.Length:
            output = Path.GetFullPath(args[++i]);
            break;

        default:
            return Fail("Usage: Xanadu.Audio.Miniaudio.Generator [catalog|bindings|all] [--namespace My.Company.Audio] [--output path]");
    }
}

if (!Namespace.TryCreate(ns, out var @namespace))
{
    return Fail($"Invalid namespace '{ns}'.");
}

// Ctrl+C stops the current ClangSharp run instead of leaving it behind.
using var cancellation = new CancellationTokenSource();

Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};

try
{
    var context = new Context
    {
        StaticMethodClassName = new CSharpName("Ma"),
        ClangSharpNamespace = @namespace,
        Repository = new MiniaudioRepository(),
    };

    if (output is not null)
    {
        context = context with { BindingsOutputDir = new DirectoryInfo(output) };
    }

    var dotNetTools = new DotNetTools(context.Repository.Directory, new ProcessLauncher());
    var clangSharpService = new ClangSharpService(context, dotNetTools);

    ICommandHandler catalogHandler = new CatalogCommandHandler(context, dotNetTools, clangSharpService);
    ICommandHandler bindingsHandler = new BindingsCommandHandler(context, dotNetTools, clangSharpService);
    ICommandHandler[] handlers = command switch
    {
        "catalog" => [catalogHandler],
        "bindings" => [bindingsHandler],
        _ => [catalogHandler, bindingsHandler],
    };

    foreach (var handler in handlers)
    {
        await handler.RunAsync(cancellation.Token);
    }

    return 0;
}
catch (GeneratorException e)
{
    return Fail(e.Message);
}
catch (OperationCanceledException)
{
    return Fail("Canceled.");
}

static int Fail(string message)
{
    Console.Error.WriteLine(message);
    return 1;
}
