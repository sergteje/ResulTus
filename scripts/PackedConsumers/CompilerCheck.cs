// Copyright (c) ResulTus. All rights reserved.

using System.Text.Json;

namespace PackedConsumers;

/// <summary>Verifies the stock SDK compiler's actual selection and execution of packed analyzers.</summary>
internal static class CompilerCheck
{
    private static readonly string[] _compilerPackages =
    [
        "ResulTus.Analyzers",
        "ResulTus.SourceGenerators",
        "ResulTus.Mediator.SourceGenerators",
        "ResulTus.Mapper.SourceGenerators",
        "ResulTus.Union.SourceGenerators",
        "ResulTus.Contracts.SourceGenerators",
    ];

    private static readonly string[] _runtimePackages =
    [
        "ResulTus", "ResulTus.Mediator", "ResulTus.Mapper", "ResulTus.Union", "ResulTus.Contracts",
    ];

    /// <summary>Restore exact package bytes and exercise one isolated stock SDK/runtime combination.</summary>
    public static void Run(string root, string feed, string work, string sdk, string tfm)
    {
        if (sdk is not ("8.0" or "9.0" or "10.0" or "11.0")
            || tfm is not ("net8.0" or "net9.0" or "net10.0" or "net11.0")
            || (sdk != "11.0" && tfm != "net8.0"))
        {
            throw new ArgumentException("Expected SDK 11.0 on net8–11 or SDK 8.0/9.0/10.0 on net8.0.");
        }

        root = Path.GetFullPath(root);
        feed = Path.GetFullPath(feed);
        work = Path.GetFullPath(work);
        var supported = sdk == "11.0";
        var fixture = Path.Combine(root, "scripts", "PackedConsumers", "Compiler");
        var project = ConsumerProject.Prepare(
            root, feed, work, tfm, fixture, _runtimePackages.Concat(_compilerPackages).ToArray());
        var logs = Path.Combine(work, "logs");
        Directory.CreateDirectory(logs);
        var (sdkVersion, compilerVersion) = SelectSdk(work, logs, sdk);
        if ((compilerVersion >= new Version(5, 12)) != supported)
        {
            throw new InvalidOperationException(
                $"SDK {sdkVersion} selected compiler {compilerVersion}; review the documented SDK matrix.");
        }

        var projectDirectory = Path.GetDirectoryName(project)!;
        var cache = Path.Combine(work, "packages");
        var manifest = Path.Combine(projectDirectory, "selected-analyzers.txt");

        // This fixture-only target records actual compiler inputs, not merely assets on disk.
        // It adds no analyzer reference of its own.
        File.WriteAllText(Path.Combine(projectDirectory, "Directory.Build.targets"), """
            <Project>
              <PropertyGroup>
                <WarningsNotAsErrors>$(WarningsNotAsErrors);RESULT001;RESULT010</WarningsNotAsErrors>
              </PropertyGroup>
              <Target Name="CaptureCompilerConsumerAnalyzerSelection" BeforeTargets="CoreCompile">
                <WriteLinesToFile File="$(MSBuildProjectDirectory)/selected-analyzers.txt"
                                  Lines="@(Analyzer->'%(FullPath)')" Overwrite="true" />
              </Target>
            </Project>
            """);
        File.WriteAllText(Path.Combine(projectDirectory, ".editorconfig"),
            "root = true\n\n[*.cs]\ndotnet_diagnostic.RESULT001.severity = warning\ndotnet_diagnostic.RESULT010.severity = warning\n");

        RunLogged(work, logs, "restore",
            ["restore", project, "--configfile", Path.Combine(work, "NuGet.Config"), "--packages", cache]);
        ConsumerProject.Check(root, feed, work, project);
        VerifyNoWorkspaceGraph(projectDirectory);

        var buildLog = RunLogged(work, logs, "build",
            ["build", project, "-c", "Release", "--no-restore", "-v:minimal"],
            expectedFailure: !supported);
        VerifyAnalyzers(manifest, cache, supported);
        if (new[] { "CS8032", "CS8034", "CS9057", "AD0001" }.Any(code => buildLog.Contains(code + ":", StringComparison.Ordinal)))
            throw new InvalidOperationException("Compiler reported an analyzer load/execution warning.");

        if (supported)
        {
            if (!buildLog.Contains("warning RESULT001:", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Packed analyzer did not emit the required RESULT001 diagnostic.");
            }

            if (!buildLog.Contains("warning RESULT010:", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Packed analyzer did not emit the required RESULT010 diagnostic.");
            }

            var output = RunLogged(work, logs, "run",
                ["run", "--project", project, "-c", "Release", "--no-build", "--no-restore"]);
            if (!output.Contains("compiler-consumer: passed", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("The generated API smoke did not report success.");
            }
        }
        else
        {
            // A nonzero exit alone proves nothing: require the actual missing generated implementation.
            if (!buildLog.Split('\n').Any(line => line.Contains("error CS8795:", StringComparison.Ordinal)
                && line.Contains("CompilerErrors.Missing", StringComparison.Ordinal)))
            {
                throw new InvalidOperationException("The unsupported compiler failed for an unexpected reason.");
            }

            Console.WriteLine($"SDK {sdkVersion} (Roslyn {compilerVersion}) is intentionally unsupported for "
                + "ResulTus compiler packages: use SDK 11 with Roslyn 5.12 or later, even on an earlier runtime.");
        }
    }

    private static (Version Sdk, Version Compiler) SelectSdk(string work, string logs, string sdkLine)
    {
        var installed = RunLogged(work, logs, "installed-sdks", ["--list-sdks"]);
        Version? version = null;
        string? sdkRoot = null;
        foreach (var entry in installed.Split('\n'))
        {
            var line = entry.Trim();
            var separator = line.IndexOf(" [", StringComparison.Ordinal);
            if (separator > 0 && line.EndsWith(']')
                && Version.TryParse(line[..separator], out var candidate)
                && candidate.Build >= 0 && candidate.ToString(2) == sdkLine
                && (version is null || candidate > version))
            {
                version = candidate;
                sdkRoot = line[(separator + 2)..^1];
            }
        }

        if (version is null || sdkRoot is null)
        {
            throw new InvalidOperationException($"Stock SDK {sdkLine}.x was not installed.");
        }

        var selectedVersion = version.ToString();
        File.WriteAllText(Path.Combine(work, "global.json"),
            "{\"sdk\":{\"version\":\"" + selectedVersion + "\",\"rollForward\":\"disable\",\"allowPrerelease\":false}}");
        var actual = RunLogged(work, logs, "selected-sdk", ["--version"]);
        if (!actual.Split('\n').Any(line => line.Trim() == selectedVersion))
        {
            throw new InvalidOperationException($"Requested SDK {version}, actual selection is in selected-sdk.log.");
        }

        var compiler = Path.Combine(sdkRoot, selectedVersion, "Roslyn", "bincore", "csc.dll");
        var output = RunLogged(work, logs, "selected-compiler", ["exec", compiler, "-version"]);
        foreach (var line in output.Split('\n'))
        {
            // csc -version prints the version followed by an optional suffix and commit hash.
            var number = line.Trim().Split(['-', '+', ' '], 2)[0];
            if (Version.TryParse(number, out var compilerVersion) && compilerVersion.Build >= 0)
            {
                return (version, compilerVersion);
            }
        }

        throw new InvalidOperationException($"Could not identify C# compiler for SDK {version}.");
    }

    private static void VerifyAnalyzers(string manifest, string cache, bool supported)
    {
        if (!File.Exists(manifest))
        {
            throw new InvalidOperationException("CoreCompile did not reach the analyzer-selection capture.");
        }

        var paths = File.ReadAllLines(manifest)
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Select(line => Path.GetFullPath(line.Trim()))
            .ToArray();

        foreach (var package in _compilerPackages)
        {
            VerifySelectedAssembly(paths, cache, supported, package, package);
            if (package == "ResulTus.Analyzers")
                VerifySelectedAssembly(paths, cache, supported, package, package + ".CodeFixes");
        }
    }

    private static void VerifySelectedAssembly(string[] paths, string cache, bool supported, string package, string assembly)
    {
        var matches = paths.Where(path => string.Equals(
            Path.GetFileName(path), assembly + ".dll", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (supported)
        {
            if (matches.Length != 1)
                throw new InvalidOperationException(
                    $"{assembly}: expected exactly one selected asset, found {string.Join(", ", matches)}.");

            var path = matches[0];
            var relative = Path.GetRelativePath(cache, path);
            var segments = relative.Split(Path.DirectorySeparatorChar);
            string[] expected = ["analyzers", "dotnet", "roslyn5.12", "cs", assembly + ".dll"];
            if (!File.Exists(path) || segments.Length != 7
                || !segments[0].Equals(package, StringComparison.OrdinalIgnoreCase)
                || !segments.Skip(2).SequenceEqual(expected, StringComparer.Ordinal))
                throw new InvalidOperationException($"{assembly}: selected unexpected asset {path}.");

            Console.WriteLine($"Selected {assembly}: {relative}");
        }
        else if (matches.Length != 0)
            throw new InvalidOperationException($"{assembly}: unsupported compiler selected an unexpected asset {string.Join(", ", matches)}.");
        else
            Console.WriteLine($"Not selected by unsupported compiler: {assembly}");
    }

    private static void VerifyNoWorkspaceGraph(string projectDirectory)
    {
        using var assets = JsonDocument.Parse(File.ReadAllText(Path.Combine(projectDirectory, "obj/project.assets.json")));
        var unexpected = assets.RootElement.GetProperty("libraries").EnumerateObject()
            .Select(library => library.Name[..library.Name.LastIndexOf('/')])
            .Where(name => name.StartsWith("Microsoft.CodeAnalysis", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("System.Composition", StringComparison.OrdinalIgnoreCase)
                || name.Equals("Humanizer.Core", StringComparison.OrdinalIgnoreCase)
                || name.Equals("ResulTus.Analyzers.CodeFixes", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (unexpected.Length > 0)
            throw new InvalidOperationException($"IDE/compiler dependencies leaked into the consumer graph: {string.Join(", ", unexpected)}.");
        Console.WriteLine("Verified consumer graph contains no Workspace, MEF or code-fix package dependencies.");
    }

    private static string RunLogged(
        string work, string logs, string name, IEnumerable<string> arguments, bool expectedFailure = false)
    {
        var log = Path.Combine(logs, name + ".log");
        var exitCode = Command.Run(work, arguments, logPath: log);
        if ((exitCode != 0) != expectedFailure)
        {
            throw new InvalidOperationException(expectedFailure
                ? "The unsupported compiler unexpectedly built the generated API fixture."
                : $"Command '{name}' failed with exit code {exitCode}.");
        }

        return File.ReadAllText(log);
    }
}
