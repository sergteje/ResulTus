// Copyright (c) ResulTus. All rights reserved.

using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace PackedConsumers;

internal static class ConsumerMatrix
{
    private static readonly string[] Frameworks = { "net8.0", "net9.0", "net10.0", "net11.0" };
    private static readonly string[] ExpectedPackages =
    {
        "ResulTus", "ResulTus.Extensions", "ResulTus.Collections", "ResulTus.Serialization",
        "ResulTus.AspNetCore", "ResulTus.Validation", "ResulTus.Validation.FluentValidation",
        "ResulTus.Logging", "ResulTus.Diagnostics", "ResulTus.Testing", "ResulTus.Analyzers",
        "ResulTus.SourceGenerators", "ResulTus.HttpClient", "ResulTus.Mediator",
        "ResulTus.Mediator.SourceGenerators", "ResulTus.Union", "ResulTus.Union.SourceGenerators",
        "ResulTus.Contracts", "ResulTus.Contracts.SourceGenerators", "ResulTus.Contracts.Mediator",
        "ResulTus.Resilience", "ResulTus.Resilience.DependencyInjection", "ResulTus.Workflow",
        "ResulTus.Mapper", "ResulTus.Mapper.SourceGenerators",
    };

    public static void Run(string root, string feed, string work, string diagnostics, string runtime)
    {
        feed = Path.GetFullPath(feed);
        work = Path.GetFullPath(work);
        diagnostics = Path.GetFullPath(diagnostics);
        var versions = Feed.Read(root, feed, validateExternal: true);
        var packages = versions.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!packages.SetEquals(ExpectedPackages))
            throw new InvalidDataException("Update representative consumer coverage for the changed source package set.");

        Directory.CreateDirectory(diagnostics);
        foreach (var tfm in Frameworks)
            RunConsumer(root, feed, Path.Combine(work, tfm), diagnostics, tfm, "runtime", runtime);
        RunConsumer(root, feed, Path.Combine(work, "analyzer"), diagnostics, "net10.0", "analyzer", runtime);
        foreach (var kind in new[] { "trimmed", "native" })
            RunConsumer(root, feed, Path.Combine(work, kind), diagnostics, "net10.0", kind, runtime);
        // Separate native ASP.NET fixture: do not alter the original trimmed/native sample graph.
        RunConsumer(root, feed, Path.Combine(work, "aspnet-native"), diagnostics, "net10.0",
            "aspnet-native", runtime,
            new IsolatedCase("ResulTus.AspNetCore", [], Fixture: "ResulTus.AspNetCore.NativeAot", AspNet: true),
            versions);
        RunIsolated(root, feed, Path.Combine(work, "isolated"), diagnostics, "net8.0", versions);
    }

    public static void RunIsolated(string root, string feed, string work, string diagnostics, string tfm,
        IReadOnlyDictionary<string, CandidatePackage>? versions = null)
    {
        root = Path.GetFullPath(root);
        feed = Path.GetFullPath(feed);
        work = Path.GetFullPath(work);
        diagnostics = Path.GetFullPath(diagnostics);
        if (!Frameworks.Contains(tfm))
            throw new ArgumentException($"Unsupported isolated consumer TFM: {tfm}");
        versions ??= Feed.Read(root, feed, validateExternal: true);
        var packages = versions.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var cases = IsolatedCase.All;
        if (cases.Length != packages.Count || !packages.SetEquals(cases.Select(item => item.Package)))
            throw new InvalidDataException("Every candidate must have exactly one isolated consumer case.");
        Directory.CreateDirectory(diagnostics);
        var clock = Stopwatch.StartNew();
        var failed = new List<string>();
        foreach (var item in cases)
        {
            Console.WriteLine($"Isolated consumer: {item.Package}, {tfm}, "
                + $"companions [{string.Join(", ", item.Companions)}], DI={item.IncludeDi}, "
                + $"ASP.NET framework={item.AspNet}, fixture {item.Fixture ?? item.Package}");
            try
            {
                RunConsumer(root, feed, Path.Combine(work, item.Package), diagnostics, tfm,
                    "isolated-" + item.Package, "", item, versions);
            }
            catch (Exception exception)
            {
                failed.Add(item.Package);
                Console.Error.WriteLine($"{item.Package}/{tfm}: {exception}");
            }
        }
        Console.WriteLine($"Isolated consumer gate: {cases.Length - failed.Count}/{cases.Length} packages passed in {clock.Elapsed.TotalSeconds:F1}s.");
        if (failed.Count != 0)
            throw new InvalidOperationException($"Failed isolated consumers: {string.Join(", ", failed)}");
    }

    private static void RunConsumer(string root, string feed, string work, string diagnostics, string tfm,
        string kind, string runtime, IsolatedCase? isolated = null,
        IReadOnlyDictionary<string, CandidatePackage>? versions = null)
    {
        var fixture = Path.Combine(root, "scripts/PackedConsumers/Consumer");
        string[]? packageNames = null;
        var aspnet = true;
        if (isolated is not null)
        {
            fixture = Path.Combine(root, "scripts/PackedConsumers/Isolated", isolated.Fixture ?? isolated.Package);
            packageNames = new[] { isolated.Package }.Concat(isolated.Companions).ToArray();
            aspnet = isolated.AspNet;
        }
        else if (kind == "analyzer")
        {
            fixture = Path.Combine(root, "scripts/PackedConsumers/Analyzer");
            packageNames = new[] { "ResulTus", "ResulTus.Extensions", "ResulTus.Analyzers" };
            aspnet = false;
        }

        var publishing = kind is "trimmed" or "native" or "aspnet-native";
        if (kind is "trimmed" or "native")
        {
            fixture = Path.Combine(root, "samples/AotSmoke");
            var sample = XDocument.Load(Path.Combine(fixture, "ResulTus.AotSmoke.csproj"));
            packageNames = sample.Descendants("ProjectReference")
                .Select(reference => Path.GetFileNameWithoutExtension(((string?)reference.Attribute("Include")
                    ?? throw new InvalidDataException("Sample ProjectReference is missing Include")).Replace('\\', '/')))
                .ToArray();
            aspnet = false;
        }

        var project = ConsumerProject.Prepare(root, feed, work, tfm, fixture, packageNames, aspnet,
            isolated?.IncludeDi ?? true, versions);
        // Ordinary package tests intentionally use the repository's SDK 11. The separate
        // compiler compatibility matrix pins its own SDK in its independent work directory.
        File.Copy(Path.Combine(root, "global.json"), Path.Combine(work, "global.json"));
        var directory = Path.GetDirectoryName(project)!;
        var environment = new Dictionary<string, string>
        {
            ["NUGET_PACKAGES"] = Path.Combine(work, "packages"),
            ["NUGET_HTTP_CACHE_PATH"] = Path.Combine(work, "http-cache"),
        };
        var restore = new List<string>
        {
            "restore", project, "--configfile", Path.Combine(work, "NuGet.Config"),
            "--packages", environment["NUGET_PACKAGES"], "--verbosity", "normal",
        };
        var publishOptions = new List<string>();
        if (publishing)
        {
            restore.AddRange(new[] { "--runtime", runtime, "-p:SelfContained=true", "-p:PublishTrimmed=true" });
            publishOptions.AddRange(new[] { "--runtime", runtime, "--self-contained", "true", "-p:PublishTrimmed=true" });
            if (kind is "native" or "aspnet-native")
            {
                restore.Add("-p:PublishAot=true");
                publishOptions.Add("-p:PublishAot=true");
            }
        }

        string Log(string phase) => Path.Combine(diagnostics, $"{kind}-{tfm}-{phase}.log");
        Command.RequireSuccess(Command.Run(directory, restore, environment, Log("restore")), $"{kind}/{tfm} restore");
        ConsumerProject.Check(root, feed, work, project, versions);

        if (publishing)
        {
            var publish = Path.Combine(work, "publish");
            var arguments = new List<string>
            {
                "publish", project, "-c", "Release", "--no-restore", "-o", publish, "--verbosity", "normal",
            };
            arguments.AddRange(publishOptions);
            Command.RequireSuccess(Command.Run(directory, arguments, environment, Log("publish")), $"{kind}/{tfm} publish");
            ConsumerProject.Check(root, feed, work, project, versions);
            var binary = Path.Combine(publish, runtime.StartsWith("win-", StringComparison.Ordinal) ? "Consumer.exe" : "Consumer");
            Command.RequireSuccess(Command.RunProcess(binary, publish, Array.Empty<string>(), environment, Log("run")),
                $"{kind}/{tfm} execute");
            return;
        }

        var build = Command.Run(directory, new[]
        {
            "build", project, "-c", "Release", "--no-restore", "--verbosity", "normal",
        }, environment, Log("build"));
        if (kind == "analyzer" || isolated?.NegativeAnalyzer == true)
        {
            var errors = Regex.Matches(File.ReadAllText(Log("build")), @"\berror ([A-Z]+[0-9]+)\b")
                .Cast<Match>().Select(match => match.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
            if (build == 0 || !errors.SetEquals(new[] { "RESULT001" }))
                throw new InvalidOperationException($"Expected only RESULT001, got exit {build}: {string.Join(", ", errors)}");
            Console.WriteLine("Verified installed analyzer reports RESULT001.");
            return;
        }

        Command.RequireSuccess(build, $"{kind}/{tfm} build");
        Command.RequireSuccess(Command.Run(directory, new[]
        {
            "run", "--project", project, "-c", "Release", "--no-build", "--no-restore",
        }, environment, Log("run")), $"{kind}/{tfm} execute");
    }
}
