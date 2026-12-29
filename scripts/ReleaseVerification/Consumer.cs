// Copyright (c) ResulTus. All rights reserved.

using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace ReleaseVerification;

internal static class Consumer
{
    internal const string Source = "https://api.nuget.org/v3/index.json";

    internal static string[] Companions(string id) => id switch
    {
        "ResulTus.Analyzers" or "ResulTus.SourceGenerators" => ["ResulTus"],
        "ResulTus.Mediator.SourceGenerators" => ["ResulTus", "ResulTus.Mediator"],
        _ when id.EndsWith(".SourceGenerators", StringComparison.Ordinal) => [id[..^".SourceGenerators".Length]],
        _ => [],
    };

    internal static (string Project, string Config) Prepare(string work, string repository, PackageIdentity identity, string? candidateFeed = null)
    {
        // The temporary project lives outside the repository and does not inherit its MSBuild imports.
        Directory.CreateDirectory(work);
        var refs = new XElement("ItemGroup", Reference(identity.Id, identity.Version),
            new XElement("FrameworkReference", new XAttribute("Include", "Microsoft.AspNetCore.App")));
        var companions = Companions(identity.Id);
        foreach (var companion in companions)
        {
            var version = XDocument.Load(Path.Combine(repository, "src", companion, $"{companion}.csproj"))
                .Descendants("Version").Single().Value;
            refs.Add(Reference(companion, version));
        }

        string project = Path.Combine(work, "Consumer.csproj");
        new XDocument(new XElement("Project", new XAttribute("Sdk", "Microsoft.NET.Sdk"),
            new XElement("PropertyGroup", new XElement("OutputType", "Exe"),
                new XElement("TargetFramework", "net11.0"), new XElement("ImplicitUsings", "enable"),
                new XElement("Nullable", "enable"), new XElement("TreatWarningsAsErrors", "true")), refs)).Save(project);
        WriteSmoke(work, repository, identity.Id);

        string config = Path.Combine(work, "NuGet.Config");
        var sources = new XElement("packageSources", new XElement("clear"),
            new XElement("add", new XAttribute("key", "nuget.org"), new XAttribute("value", Source)));
        // Preflight sees only the selected unpublished archives plus the real public graph.
        // Do not map all ResulTus IDs to a locally rebuilt feed: that hides older dependencies.
        if (candidateFeed is not null)
            sources.Add(new XElement("add", new XAttribute("key", "candidate"), new XAttribute("value", candidateFeed)));
        new XDocument(new XElement("configuration", sources,
            new XElement("fallbackPackageFolders", new XElement("clear")))).Save(config);
        return (project, config);
    }

    internal static void VerifyRestore(string work, PackageIdentity identity, PackageProof candidate)
    {
        using var assets = JsonDocument.Parse(File.ReadAllText(Path.Combine(work, "obj", "project.assets.json")));
        var folders = assets.RootElement.GetProperty("packageFolders").EnumerateObject().Select(folder =>
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder.Name))).ToArray();
        var cache = Path.Combine(work, "packages");
        if (folders.Length != 1 || folders[0] != cache)
            throw new InvalidDataException("Restore used an unexpected package directory.");
        var libraries = assets.RootElement.GetProperty("libraries");
        if (libraries.EnumerateObject().Any(library => library.Value.GetProperty("type").GetString() != "package"))
            throw new InvalidDataException("Restore contains a non-package library.");
        var key = $"{identity.Id}/{identity.Version}";
        var library = libraries.EnumerateObject()
            .Where(entry => entry.Name.Equals(key, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (library.Length != 1 || library[0].Value.GetProperty("type").GetString() != "package")
            throw new InvalidDataException("Restore did not resolve the exact public package.");

        var id = identity.Id.ToLowerInvariant();
        var version = identity.Version.ToLowerInvariant();
        var installed = Path.Combine(cache, id, version, $"{id}.{version}.nupkg");
        PackageProof.Read(File.ReadAllBytes(installed), identity).RequireSameContent(candidate);
        // Evidence of the actual package graph checked by this consumer. The fresh cache and
        // configured sources are verified above; do not infer versions from source projects.
        foreach (var resolved in libraries.EnumerateObject().OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase))
            Console.WriteLine($"Resolved package: {resolved.Name}");
    }

    internal static async Task RunAsync(string repository, PackageIdentity identity, PackageProof candidate,
        CancellationToken cancellationToken, string? candidateFeed = null)
    {
        var temp = Directory.CreateTempSubdirectory("resultus-public-");
        try
        {
            var work = temp.FullName;
            var (project, config) = Prepare(work, repository, identity, candidateFeed);
            string[] arguments = ["restore", project, "--configfile", config,
                "--packages", Path.Combine(work, "packages"), "--no-http-cache", "--force-evaluate"];
            if (candidateFeed is null)
                arguments = [.. arguments, "--source", Source];
            var restore = await RestoreWithIndexRetryAsync(work, identity,
                token => Execute(work, arguments, token),
                (delay, token) => Task.Delay(delay, token), cancellationToken, attempts: candidateFeed is null ? 8 : 1);
            RequireSuccess(restore, candidateFeed is null ? "public-only exact restore" : "mixed candidate/public exact restore");
            VerifyRestore(work, identity, candidate);

            var build = await Execute(work, ["build", project, "-c", "Release", "--no-restore"], cancellationToken);
            if (identity.Id == "ResulTus.Analyzers")
            {
                var errors = Regex.Matches(build.Output, @"\berror ([A-Z]+[0-9]+)\b")
                    .Select(match => match.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
                if (build.ExitCode == 0 || !errors.SetEquals(["RESULT001"]))
                    throw new InvalidOperationException("The public analyzer must report only RESULT001 on deliberate misuse.");
            }
            else
            {
                RequireSuccess(build, "public consumer build");
                RequireSuccess(await Execute(work, ["run", "--project", project, "-c", "Release",
                    "--no-restore", "--no-build"], cancellationToken), "public consumer execution");
            }
        }
        finally
        {
            temp.Delete(recursive: true);
        }
    }

    // Called only after the exact public archive has been proven equal to the candidate.
    // The version index used by NuGet restore can propagate later than the archive endpoint.
    internal static async Task<(int ExitCode, string Output)> RestoreWithIndexRetryAsync(string work,
        PackageIdentity identity, Func<CancellationToken, Task<(int ExitCode, string Output)>> restore,
        Func<TimeSpan, CancellationToken, Task> wait, CancellationToken cancellationToken, int attempts = 8)
    {
        for (var attempt = 0; ; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // A failed restore may have populated caches or written a partial assets graph.
            // Do not let a subsequent attempt inherit any of that state.
            foreach (var name in new[] { "packages", "http-cache", "plugin-cache", "obj" })
            {
                var directory = Path.Combine(work, name);
                if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
            }

            var result = await restore(cancellationToken);
            if (result.ExitCode == 0 || attempt + 1 >= attempts || !IsExactVersionPending(result.Output, identity))
                return result;

            Console.WriteLine("Exact public package matched but restore version index is still pending (NU1102).");
            await wait(TimeSpan.FromSeconds(Math.Min(60, 5 * Math.Pow(2, attempt))), cancellationToken);
        }
    }

    private static bool IsExactVersionPending(string output, PackageIdentity identity)
    {
        var expected = $"error NU1102: Unable to find package {identity.Id} with version (= {identity.Version})";
        var errors = Regex.Matches(output, @"\berror(?: [A-Z]+[0-9]+)?:[^\r\n]*");
        return errors.Count > 0 && errors.All(error => error.Value.StartsWith(expected, StringComparison.OrdinalIgnoreCase));
    }

    private static XElement Reference(string id, string version)
        => new("PackageReference", new XAttribute("Include", id), new XAttribute("Version", $"[{version}]"));

    private static async Task<(int ExitCode, string Output)> Execute(string work, string[] arguments,
        CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = work, RedirectStandardOutput = true, RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        // NU1102 classification relies on the stable English restore diagnostic.
        start.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en-US";
        start.Environment["NUGET_PACKAGES"] = Path.Combine(work, "packages");
        start.Environment["NUGET_HTTP_CACHE_PATH"] = Path.Combine(work, "http-cache");
        start.Environment["NUGET_PLUGINS_CACHE_PATH"] = Path.Combine(work, "plugin-cache");
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start dotnet.");
        var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var error = process.StandardError.ReadToEndAsync(cancellationToken);
        try
        {
            await process.WaitForExitAsync(cancellationToken);
            return (process.ExitCode, await output + await error);
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
            throw;
        }
    }

    private static void RequireSuccess((int ExitCode, string Output) result, string phase)
    {
        if (result.ExitCode != 0)
        {
            Console.Error.WriteLine(result.Output);
            throw new InvalidOperationException($"Failed {phase} (exit {result.ExitCode}).");
        }
    }

    private static void WriteSmoke(string work, string repository, string id)
    {
        // These behaviors also execute in the isolated candidate CI matrix. Reuse that
        // source rather than growing a second, less representative release fixture.
        var fixture = Path.Combine(repository, "scripts", "PackedConsumers", "Isolated", id);
        var program = Path.Combine(work, "Program.cs");
        switch (id)
        {
            case "ResulTus.Contracts":
            case "ResulTus.Validation.FluentValidation":
                File.Copy(Path.Combine(fixture, "Program.cs"), program);
                break;
            case "ResulTus.Contracts.Mediator":
                // Exercise the runtime behavior without a generator companion: directly
                // pinning a newer companion could hide an incompatible transitive floor.
                File.Copy(Path.Combine(fixture, "BehaviorProbe.cs"), Path.Combine(work, "BehaviorProbe.cs"));
                File.WriteAllText(program, "await BehaviorProbe.RunAsync();");
                break;
            default:
                File.WriteAllText(program, Smoke(id));
                break;
        }
    }

    private static string Smoke(string id) => id switch
    {
        "ResulTus.Analyzers" => """
            using ResulTus;
            Result.Success();
            """,
        "ResulTus.SourceGenerators" => """
            using ResulTus;
            if (Errors.Missing().Code != "PUBLIC_MISSING") throw new Exception("Error factory");
            [ResultErrors]
            public static partial class Errors
            {
                [ErrorFactory("PUBLIC_MISSING", ErrorType.NotFound, null)]
                public static partial Error Missing();
            }
            """,
        "ResulTus.Union.SourceGenerators" => """
            using ResulTus.Union;
            var choice = Choice.FromNumber(new Choice.Number(42));
            if (choice.Match(number => number.Value, text => text.Value.Length) != 42) throw new Exception("Union");
            [Union]
            public partial record Choice
            {
                public sealed record Number(int Value);
                public sealed record Text(string Value);
            }
            """,
        "ResulTus.Contracts.SourceGenerators" => """
            using ResulTus.Contracts;
            if (!FormValidator.Instance.Validate(new Form()).IsFailure) throw new Exception("Contract");
            [Contract]
            public sealed class Form
            {
                [ContractRequired]
                public string? Name { get; set; }
            }
            """,
        "ResulTus.Mapper.SourceGenerators" => """
            using ResulTus.Mapper;
            if (new SmokeMapper().ToDto(new Model { Id = 42 }).Id != 42) throw new Exception("Mapper");
            public sealed class Model { public int Id { get; set; } }
            public sealed class Dto { public int Id { get; set; } }
            [Mapper]
            public partial class SmokeMapper { public partial Dto ToDto(Model source); }
            """,
        "ResulTus.Mediator.SourceGenerators" => """
            using Microsoft.Extensions.DependencyInjection;
            using ResulTus;
            using ResulTus.Mediator;
            using var provider = new ServiceCollection().AddResulTusMediator().BuildServiceProvider();
            using var scope = provider.CreateScope();
            var result = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new Request());
            if (!result.TryGetValue(out var value) || value != 42) throw new Exception("Mediator");
            public sealed record Request : IRequest<Result<int>>;
            public sealed class Handler : IRequestHandler<Request, Result<int>>
            {
                public ValueTask<Result<int>> Handle(Request request, CancellationToken cancellationToken)
                    => new(Result<int>.Success(42));
            }
            """,
        // Runtime smoke: load the exact package through its application's restored runtime graph,
        // enumerate exported types (also resolving public signature dependencies), and execute.
        // Behavioral regressions are covered by the pre-publication package-specific gates.
        _ when !id.EndsWith(".SourceGenerators", StringComparison.Ordinal) => $$"""
            using System.Reflection;
            var assembly = Assembly.Load(new AssemblyName("{{id}}"));
            if (assembly.GetName().Name != "{{id}}" || assembly.GetExportedTypes().Length == 0)
                throw new Exception("Public runtime assembly not usable");
            """,
        _ => throw new InvalidDataException("A new generator requires an explicit public consumer fixture."),
    };
}
