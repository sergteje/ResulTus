// Copyright (c) ResulTus. All rights reserved.

using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Xml.Linq;

namespace PackedConsumers;

internal sealed record SourcePackage(string Version, string Project);

internal sealed record CandidatePackage(string Version, string Path);

internal static class Feed
{
    private static readonly StringComparer IdComparer = StringComparer.OrdinalIgnoreCase;

    public static Dictionary<string, SourcePackage> SourceProjects(string root)
    {
        var projects = new Dictionary<string, SourcePackage>(IdComparer);
        foreach (var directory in Directory.GetDirectories(Path.Combine(root, "src")).Order(StringComparer.Ordinal))
        {
            foreach (var path in Directory.GetFiles(directory, "*.csproj").Order(StringComparer.Ordinal))
            {
                var xml = XDocument.Load(path);
                var name = (string?)xml.Descendants("PackageId").FirstOrDefault() ?? Path.GetFileNameWithoutExtension(path);
                var version = (string?)xml.Descendants("Version").FirstOrDefault()
                    ?? throw new InvalidDataException($"Missing package version: {path}");
                projects.Add(name, new SourcePackage(version, Path.GetFullPath(path)));
            }
        }

        return projects;
    }

    public static Dictionary<string, CandidatePackage> Read(string root, string feed, bool validateExternal = false)
    {
        var source = SourceProjects(root);
        var centralVersions = XDocument.Load(Path.Combine(root, "Directory.Packages.props"))
            .Descendants("PackageVersion").ToDictionary(item => (string)item.Attribute("Include")!,
                item => (string)item.Attribute("Version")!, IdComparer);
        var packages = new Dictionary<string, CandidatePackage>(IdComparer);
        foreach (var path in Directory.GetFiles(feed, "*.nupkg").Order(StringComparer.Ordinal))
        {
            var manifest = Manifest(path);
            var name = ElementValue(manifest, "id");
            var version = ElementValue(manifest, "version");
            if (!source.TryGetValue(name, out var expected) || expected.Version != version)
                throw new InvalidDataException($"Unexpected package/version {name}/{version}: {path}");
            if (Path.GetFileName(path) != $"{name}.{version}.nupkg")
                throw new InvalidDataException($"Package filename does not match manifest: {path}");
            packages.Add(name, new CandidatePackage(version, Path.GetFullPath(path)));
            ValidateDependencies(expected.Project, path, source, centralVersions,
                validateExternal ? ReadPruning(expected.Project) : null);
            if (IdComparer.Equals(name, "ResulTus.Analyzers"))
                VerifyAnalyzerAssets(path);
        }

        var missing = source.Keys.Except(packages.Keys, IdComparer).ToArray();
        if (missing.Length != 0)
            throw new InvalidDataException($"Candidate feed missing packages: {string.Join(", ", missing)}");
        return packages;
    }

    internal static void VerifyAnalyzerAssets(string package)
    {
        using var archive = ZipFile.OpenRead(package);
        var assemblies = archive.Entries.Where(entry => entry.FullName.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            .Select(entry => entry.FullName).Order(StringComparer.Ordinal).ToArray();
        string[] expected =
        [
            "analyzers/dotnet/roslyn5.12/cs/ResulTus.Analyzers.CodeFixes.dll",
            "analyzers/dotnet/roslyn5.12/cs/ResulTus.Analyzers.dll",
        ];
        if (!assemblies.SequenceEqual(expected, StringComparer.Ordinal)
            || archive.Entries.Any(entry => entry.FullName.StartsWith("lib/", StringComparison.OrdinalIgnoreCase)
                || entry.FullName.StartsWith("runtimes/", StringComparison.OrdinalIgnoreCase))
            || Manifest(package).Descendants().Any(element => element.Name.LocalName == "dependency"))
            throw new InvalidDataException("Analyzer package must contain only its isolated compiler and IDE assemblies and no dependency/runtime assets.");
        Console.WriteLine("Verified analyzer package: separate compiler and IDE DLLs, no dependency or runtime assets.");
    }

    public static void Pack(string root, string feed)
    {
        feed = Path.GetFullPath(feed);
        CreateEmptyDirectory(feed);
        foreach (var package in SourceProjects(root).Values)
        {
            Command.RequireSuccess(Command.Run(root, new[]
            {
                "pack", package.Project, "-c", "Release", "--no-build",
                "--no-restore", "-o", feed, "--verbosity", "normal",
            }), $"Pack {package.Project}");
        }

        foreach (var (name, package) in Read(root, feed, validateExternal: true))
            Console.WriteLine($"{name} {package.Version}: SHA512 {Hash(package.Path)}");
    }

    public static string Hash(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA512.HashData(stream));
    }

    public static void CreateEmptyDirectory(string directory)
    {
        Directory.CreateDirectory(directory);
        if (Directory.EnumerateFileSystemEntries(directory).Any())
            throw new InvalidOperationException($"Directory must be empty: {directory}");
    }

    private static XElement Manifest(string path)
    {
        using var archive = ZipFile.OpenRead(path);
        var entry = archive.Entries.Single(entry => entry.FullName.EndsWith(".nuspec", StringComparison.Ordinal));
        using var stream = entry.Open();
        return XDocument.Load(stream).Root?.Elements().Single(element => element.Name.LocalName == "metadata")
            ?? throw new InvalidDataException($"Missing package manifest metadata: {path}");
    }

    private static string ElementValue(XElement parent, string name)
        => parent.Elements().Single(element => element.Name.LocalName == name).Value;

    private static string? Value(XElement element, string name)
        => (string?)element.Attribute(name) ?? (string?)element.Element(name);

    private static string FrameworkName(string tfm)
        => tfm.ToLowerInvariant().Replace(".netcoreapp,version=v", "net", StringComparison.Ordinal)
            .Replace(".netcoreapp", "net", StringComparison.Ordinal);

    // The independently declared compatibility floor is the referenced source project's
    // version or the central external PackageVersion. Ordinary SDK packing emits an inclusive
    // minimum with no upper bound. Any explicitly narrower or different future policy must
    // be represented in source and reviewed rather than inferred from the candidate itself.
    private static bool IsExpectedRange(string range, string floor)
        => range == floor || range.Replace(" ", "", StringComparison.Ordinal) == $"[{floor},)";

    private static Dictionary<string, Dictionary<string, string>> ReadPruning(string project)
    {
        // The build has already restored all source TFMs. NuGet records the SDK's independently
        // evaluated pruning policy in these assets (not the generated nuspec under test).
        using var assets = JsonDocument.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(project)!,
            "obj", "project.assets.json")));
        return assets.RootElement.GetProperty("project").GetProperty("frameworks").EnumerateObject()
            .ToDictionary(framework => FrameworkName(framework.Name),
                framework => framework.Value.TryGetProperty("packagesToPrune", out var prune)
                    ? prune.EnumerateObject().ToDictionary(item => item.Name, item => item.Value.GetString()!, IdComparer)
                    : new Dictionary<string, string>(IdComparer), IdComparer);
    }

    private static bool IsPruned(string id, string floor, IReadOnlyDictionary<string, string> policy)
    {
        // NuGet's stable SDK pruning ceilings are inclusive "(,version]". A prerelease or
        // other future policy shape is not silently accepted as permission to omit an edge.
        if (!policy.TryGetValue(id, out var range) || !range.StartsWith("(,", StringComparison.Ordinal)
            || !range.EndsWith(']'))
            return false;
        return Version.TryParse(floor, out var min) && Version.TryParse(range[2..^1], out var max) && min <= max;
    }

    public static void ValidateDependencies(string project, string package,
        IReadOnlyDictionary<string, SourcePackage> projects,
        IReadOnlyDictionary<string, string>? centralVersions = null,
        IReadOnlyDictionary<string, Dictionary<string, string>>? pruning = null)
    {
        var xml = XDocument.Load(project);
        var tfms = ((string?)xml.Descendants("TargetFrameworks").FirstOrDefault()
                    ?? (string?)xml.Descendants("TargetFramework").FirstOrDefault()
                    ?? throw new InvalidDataException($"Missing target framework: {project}")).Split(';');
        var expected = new Dictionary<string, string>(IdComparer);
        var external = new Dictionary<string, string>(IdComparer);
        var privateDependencies = new HashSet<string>(IdComparer);
        var projectIds = projects.ToDictionary(pair => Path.GetFullPath(pair.Value.Project), pair => pair.Key,
            OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        var suppress = string.Equals((string?)xml.Descendants("SuppressDependenciesWhenPacking").FirstOrDefault(),
            "true", StringComparison.OrdinalIgnoreCase);

        foreach (var group in xml.Descendants("ItemGroup"))
        {
            foreach (var reference in group.Elements().Where(item =>
                         item.Name.LocalName is "ProjectReference" or "PackageReference"))
            {
                if (group.Attribute("Condition") is not null || reference.Attribute("Condition") is not null)
                    throw new InvalidDataException($"Update dependency validation for conditional reference in {project}: {reference}");
                var name = (string?)reference.Attribute("Include")
                    ?? throw new InvalidDataException($"Missing reference Include in {project}");
                var hidden = string.Equals(Value(reference, "PrivateAssets"), "all", StringComparison.OrdinalIgnoreCase);
                var noOutput = string.Equals(Value(reference, "ReferenceOutputAssembly"), "false", StringComparison.OrdinalIgnoreCase);
                if (reference.Name.LocalName == "ProjectReference")
                {
                    var path = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(project)!,
                        name.Replace('\\', '/')));
                    if (!projectIds.TryGetValue(path, out var target))
                    {
                        if (hidden || noOutput)
                            continue;
                        throw new InvalidDataException($"Production ProjectReference is not a candidate package: {name}");
                    }

                    name = target;
                }

                if (hidden || noOutput || suppress)
                    privateDependencies.Add(name);
                else if (reference.Name.LocalName == "ProjectReference")
                    expected.Add(name, projects[name].Version);
                else if (centralVersions is not null)
                    external.Add(name, Value(reference, "VersionOverride") ?? Value(reference, "Version")
                        ?? centralVersions.GetValueOrDefault(name)
                        ?? throw new InvalidDataException($"Missing declared compatibility floor for {name} in {project}"));
            }
        }

        var manifest = Manifest(package);
        var frameworkReferences = xml.Descendants("FrameworkReference")
            .Select(reference => (string?)reference.Attribute("Include")
                ?? throw new InvalidDataException($"Missing FrameworkReference Include in {project}")).ToArray();
        var frameworkGroups = manifest.Elements().SingleOrDefault(element => element.Name.LocalName == "frameworkReferences")
            ?.Elements().Where(element => element.Name.LocalName == "group")
            .ToDictionary(group => FrameworkName((string?)group.Attribute("targetFramework") ?? ""),
                group => group.Elements().Where(element => element.Name.LocalName == "frameworkReference")
                    .Select(element => (string?)element.Attribute("name") ?? "").ToHashSet(IdComparer),
                IdComparer) ?? new Dictionary<string, HashSet<string>>(IdComparer);
        var dependencies = manifest.Elements().SingleOrDefault(element => element.Name.LocalName == "dependencies");
        var groups = dependencies?.Elements().Where(element => element.Name.LocalName == "group")
            .ToDictionary(group => FrameworkName((string?)group.Attribute("targetFramework") ?? ""),
                DependencyRanges, IdComparer) ?? new Dictionary<string, Dictionary<string, string>>(IdComparer);
        var ungrouped = dependencies is null ? new Dictionary<string, string>(IdComparer) : DependencyRanges(dependencies);
        var declared = ungrouped.Keys.Concat(groups.Values.SelectMany(ranges => ranges.Keys)).ToHashSet(IdComparer);
        var leaked = privateDependencies.Intersect(declared, IdComparer).Except(expected.Keys, IdComparer).ToArray();
        if (leaked.Length != 0)
            throw new InvalidDataException($"{Path.GetFileName(package)}: private dependencies leaked into nuspec: {string.Join(", ", leaked)}");

        foreach (var tfm in tfms)
        {
            var actualFrameworks = frameworkGroups.GetValueOrDefault(FrameworkName(tfm)) ?? new HashSet<string>(IdComparer);
            if (frameworkReferences.Except(actualFrameworks, IdComparer).Any())
                throw new InvalidDataException($"{Path.GetFileName(package)} ({tfm}): missing nuspec framework references");
            var actual = groups.Count == 0 ? ungrouped :
                groups.GetValueOrDefault(FrameworkName(tfm)) ?? new Dictionary<string, string>(IdComparer);
            var missing = expected.Keys.Except(actual.Keys, IdComparer).ToArray();
            if (missing.Length != 0)
                throw new InvalidDataException($"{Path.GetFileName(package)} ({tfm}): missing nuspec dependencies {string.Join(", ", missing)}");
            var unexpected = actual.Keys.Where(IsInternalDependency)
                .Except(expected.Keys.Concat(external.Keys), IdComparer).ToArray();
            if (unexpected.Length != 0)
                throw new InvalidDataException($"{Path.GetFileName(package)} ({tfm}): undeclared internal dependencies {string.Join(", ", unexpected)}");
            foreach (var (id, floor) in expected.Concat(external))
            {
                if (actual.TryGetValue(id, out var range))
                {
                    if (!IsExpectedRange(range, floor))
                        throw new InvalidDataException($"{Path.GetFileName(package)} ({tfm}): {id} range '{range}' does not match inclusive minimum '{floor}'");
                }
                else if (pruning is not null)
                {
                    if (!pruning.TryGetValue(FrameworkName(tfm), out var policy) || !IsPruned(id, floor, policy))
                        throw new InvalidDataException($"{Path.GetFileName(package)} ({tfm}): missing required external dependency {id} ({floor})");
                    Console.WriteLine($"{Path.GetFileName(package)} ({tfm}): SDK-pruned {id} {floor}");
                }
            }
        }
    }

    public static IEnumerable<string> InternalDependencies(string package, string tfm)
    {
        var dependencies = Manifest(package).Elements().SingleOrDefault(element => element.Name.LocalName == "dependencies");
        if (dependencies is null)
            return Array.Empty<string>();
        var group = dependencies.Elements().Where(element => element.Name.LocalName == "group")
            .SingleOrDefault(element => FrameworkName((string?)element.Attribute("targetFramework") ?? "") == FrameworkName(tfm));
        // Runtime packages have all four TFMs. Compiler-only packages have no ResulTus
        // runtime dependencies, so an unmatched netstandard group is not an implicit edge.
        return DependencyRanges(group ?? dependencies).Keys.Where(IsInternalDependency);
    }

    private static bool IsInternalDependency(string id)
        => id.Equals("ResulTus", StringComparison.OrdinalIgnoreCase)
            || id.StartsWith("ResulTus.", StringComparison.OrdinalIgnoreCase);

    private static Dictionary<string, string> DependencyRanges(XElement group)
        => group.Elements().Where(element => element.Name.LocalName == "dependency")
            .ToDictionary(element => (string?)element.Attribute("id")
                ?? throw new InvalidDataException("Null dependency id in nuspec"),
                element => (string?)element.Attribute("version")
                ?? throw new InvalidDataException("Null dependency version in nuspec"), IdComparer);
}
