// Copyright (c) ResulTus. All rights reserved.

using System.IO.Compression;
using System.Security.Cryptography;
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

    public static Dictionary<string, CandidatePackage> Read(string root, string feed)
    {
        var source = SourceProjects(root);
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
            ValidateDependencies(expected.Project, path, source);
        }

        var missing = source.Keys.Except(packages.Keys, IdComparer).ToArray();
        if (missing.Length != 0)
            throw new InvalidDataException($"Candidate feed missing packages: {string.Join(", ", missing)}");
        return packages;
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

        foreach (var (name, package) in Read(root, feed))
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

    /// <summary>
    /// Check ordinary production project dependency edges in each target group so the omnibus
    /// consumer cannot conceal missing metadata. External dependency pruning is decided by
    /// NuGet per target; check private reference leaks, not its platform pruning decisions.
    /// The repository's references are unconditional; a future conditional reference must be
    /// handled explicitly.
    /// </summary>
    public static void ValidateDependencies(string project, string package,
        IReadOnlyDictionary<string, SourcePackage> projects)
    {
        var xml = XDocument.Load(project);
        var tfms = ((string?)xml.Descendants("TargetFrameworks").FirstOrDefault()
                    ?? (string?)xml.Descendants("TargetFramework").FirstOrDefault()
                    ?? throw new InvalidDataException($"Missing target framework: {project}")).Split(';');
        var expected = new HashSet<string>(IdComparer);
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
                    expected.Add(name);
            }
        }

        var dependencies = Manifest(package).Elements().SingleOrDefault(element => element.Name.LocalName == "dependencies");
        var groups = dependencies?.Elements().Where(element => element.Name.LocalName == "group")
            .ToDictionary(group => FrameworkName((string?)group.Attribute("targetFramework") ?? ""),
                DependencyIds, IdComparer) ?? new Dictionary<string, HashSet<string>>(IdComparer);
        var ungrouped = dependencies is null ? new HashSet<string>(IdComparer) : DependencyIds(dependencies);
        var declared = ungrouped.Concat(groups.Values.SelectMany(ids => ids)).ToHashSet(IdComparer);
        var leaked = privateDependencies.Intersect(declared, IdComparer).Except(expected, IdComparer).ToArray();
        if (leaked.Length != 0)
            throw new InvalidDataException($"{Path.GetFileName(package)}: private dependencies leaked into nuspec: {string.Join(", ", leaked)}");

        foreach (var tfm in tfms)
        {
            var actual = groups.Count == 0 ? ungrouped :
                groups.GetValueOrDefault(FrameworkName(tfm)) ?? new HashSet<string>(IdComparer);
            var missing = expected.Except(actual, IdComparer).ToArray();
            if (missing.Length != 0)
                throw new InvalidDataException($"{Path.GetFileName(package)} ({tfm}): missing nuspec dependencies {string.Join(", ", missing)}");
        }
    }

    private static HashSet<string> DependencyIds(XElement group)
        => group.Elements().Where(element => element.Name.LocalName == "dependency")
            .Select(element => (string?)element.Attribute("id")
                ?? throw new InvalidDataException("Null dependency id in nuspec"))
            .ToHashSet(IdComparer);
}
