// Copyright (c) ResulTus. All rights reserved.

using System.Text.Json;
using System.Xml.Linq;

namespace PackedConsumers;

internal static class ConsumerProject
{
    private static readonly StringComparer IdComparer = StringComparer.OrdinalIgnoreCase;

    public static string Prepare(string root, string feed, string work, string tfm, string fixture,
        IReadOnlyCollection<string>? packageNames = null, bool aspnet = true, bool includeDi = true,
        IReadOnlyDictionary<string, CandidatePackage>? versions = null)
    {
        root = Path.GetFullPath(root);
        feed = Path.GetFullPath(feed);
        work = Path.GetFullPath(work);
        fixture = Path.GetFullPath(fixture);
        var relative = Path.GetRelativePath(root, work);
        if (relative != ".." && !relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                             && !Path.IsPathRooted(relative))
            throw new InvalidOperationException("Consumer must be outside the repository to avoid its MSBuild imports.");
        versions ??= Feed.Read(root, feed);
        Feed.CreateEmptyDirectory(work);
        WriteNuGetConfig(feed, work);
        var directory = Path.Combine(work, "Consumer");
        Directory.CreateDirectory(directory);
        foreach (var source in Directory.EnumerateFiles(fixture, "*.cs", SearchOption.AllDirectories))
        {
            var sourceRelative = Path.GetRelativePath(fixture, source);
            if (sourceRelative.Split(Path.DirectorySeparatorChar).Any(part => part is "obj" or "bin"))
                continue;
            var destination = Path.Combine(directory, sourceRelative);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(source, destination);
        }

        if (!Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories).Any())
            throw new InvalidDataException($"No C# consumer source files: {fixture}");

        var items = new XElement("ItemGroup");
        foreach (var name in (packageNames ?? versions.Keys.ToArray()).Order(StringComparer.Ordinal))
        {
            if (!versions.TryGetValue(name, out var candidate))
                throw new InvalidDataException($"Unknown candidate package: {name}");
            items.Add(new XElement("PackageReference", new XAttribute("Include", name),
                new XAttribute("Version", $"[{candidate.Version}]")));
        }

        if (includeDi)
        {
            // External DI implementation, not a reference to any repository project.
            var external = XDocument.Load(Path.Combine(root, "Directory.Packages.props"));
            var diVersion = (string?)external.Descendants("PackageVersion").Single(item =>
                (string?)item.Attribute("Include") == "Microsoft.Extensions.DependencyInjection").Attribute("Version")
                ?? throw new InvalidDataException("Missing Microsoft.Extensions.DependencyInjection version.");
            items.Add(new XElement("PackageReference", new XAttribute("Include", "Microsoft.Extensions.DependencyInjection"),
                new XAttribute("Version", $"[{diVersion}]")));
        }
        if (aspnet)
            items.Add(new XElement("FrameworkReference", new XAttribute("Include", "Microsoft.AspNetCore.App")));

        var project = Path.Combine(directory, "Consumer.csproj");
        new XDocument(new XElement("Project", new XAttribute("Sdk", "Microsoft.NET.Sdk"),
            new XElement("PropertyGroup",
                new XElement("OutputType", "Exe"),
                new XElement("TargetFramework", tfm),
                new XElement("LangVersion", "latest"),
                new XElement("ImplicitUsings", "enable"),
                new XElement("Nullable", "enable"),
                new XElement("TreatWarningsAsErrors", "true"),
                new XElement("EmitCompilerGeneratedFiles", "true"),
                new XElement("CompilerGeneratedFilesOutputPath", "obj/generated")),
            items)).Save(project);
        return project;
    }

    private static void WriteNuGetConfig(string feed, string work)
    {
        // NuGet's longest-prefix mapping keeps all ResulTus IDs exclusively local.
        new XDocument(new XElement("configuration",
            new XElement("packageSources",
                new XElement("clear"),
                new XElement("add", new XAttribute("key", "candidate"), new XAttribute("value", feed)),
                new XElement("add", new XAttribute("key", "nuget.org"), new XAttribute("value", "https://api.nuget.org/v3/index.json"))),
            new XElement("fallbackPackageFolders", new XElement("clear")),
            new XElement("packageSourceMapping",
                new XElement("clear"),
                new XElement("packageSource", new XAttribute("key", "candidate"),
                    new XElement("package", new XAttribute("pattern", "ResulTus")),
                    new XElement("package", new XAttribute("pattern", "ResulTus.*"))),
                new XElement("packageSource", new XAttribute("key", "nuget.org"),
                    new XElement("package", new XAttribute("pattern", "*"))))))
            .Save(Path.Combine(work, "NuGet.Config"));
    }

    public static void Check(string root, string feed, string work, string project,
        IReadOnlyDictionary<string, CandidatePackage>? versions = null)
    {
        versions ??= Feed.Read(root, feed);
        var xml = XDocument.Load(project);
        if (xml.Descendants("ProjectReference").Any())
            throw new InvalidDataException($"Consumer contains ProjectReference: {project}");
        var direct = new HashSet<string>(IdComparer);
        foreach (var reference in xml.Descendants("PackageReference"))
        {
            var name = (string?)reference.Attribute("Include")
                ?? throw new InvalidDataException($"Missing PackageReference Include: {project}");
            if (!versions.TryGetValue(name, out var candidate))
                continue;
            if ((string?)reference.Attribute("Version") != $"[{candidate.Version}]")
                throw new InvalidDataException($"Candidate PackageReference is not exact: {name}");
            direct.Add(name);
        }

        if (direct.Count == 0)
            throw new InvalidDataException("Consumer contains no candidate package references.");

        using var assets = JsonDocument.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(project)!,
            "obj/project.assets.json")));
        var cache = Path.GetFullPath(Path.Combine(work, "packages"));
        var folders = assets.RootElement.GetProperty("packageFolders").EnumerateObject()
            .Select(property => Path.TrimEndingDirectorySeparator(Path.GetFullPath(property.Name))).ToArray();
        if (folders.Length != 1 || !string.Equals(folders[0], Path.TrimEndingDirectorySeparator(cache),
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            throw new InvalidDataException($"Restore was not isolated to {cache}: {string.Join(", ", folders)}");

        var resolved = new HashSet<string>(IdComparer);
        foreach (var library in assets.RootElement.GetProperty("libraries").EnumerateObject())
        {
            var slash = library.Name.LastIndexOf('/');
            if (slash < 0)
                throw new InvalidDataException($"Invalid package key: {library.Name}");
            var name = library.Name[..slash];
            var version = library.Name[(slash + 1)..];
            if (!name.Equals("ResulTus", StringComparison.OrdinalIgnoreCase)
                && !name.StartsWith("ResulTus.", StringComparison.OrdinalIgnoreCase))
                continue;
            if (!versions.TryGetValue(name, out var candidate)
                || library.Value.GetProperty("type").GetString() != "package")
                throw new InvalidDataException($"Unexpected candidate library: {library.Name}");
            if (version != candidate.Version)
                throw new InvalidDataException($"Restore selected {library.Name}, expected {name}/{candidate.Version}");
            var installed = Path.Combine(cache, library.Value.GetProperty("path").GetString()!,
                $"{name.ToLowerInvariant()}.{version.ToLowerInvariant()}.nupkg");
            if (!File.Exists(installed) || Feed.Hash(installed) != Feed.Hash(candidate.Path))
                throw new InvalidDataException($"Restored package is not the local feed bytes: {library.Name}");
            using var metadata = JsonDocument.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(installed)!,
                ".nupkg.metadata")));
            var source = metadata.RootElement.GetProperty("source").GetString();
            if (source is null || (Uri.TryCreate(source, UriKind.Absolute, out var uri) && !uri.IsFile)
                || !string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(
                        uri is { IsFile: true } ? uri.LocalPath : source)),
                    Path.TrimEndingDirectorySeparator(Path.GetFullPath(feed)),
                    OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                throw new InvalidDataException($"Restored package source is not the local candidate feed: {library.Name} ({source})");
            resolved.Add(name);
        }

        foreach (var target in assets.RootElement.GetProperty("targets").EnumerateObject())
        {
            var tfm = target.Name.Split('/')[0];
            foreach (var library in target.Value.EnumerateObject())
            {
                var name = library.Name[..library.Name.LastIndexOf('/')];
                if (!versions.TryGetValue(name, out var candidate))
                    continue;
                var expected = Feed.InternalDependencies(candidate.Path, tfm);
                var actual = library.Value.TryGetProperty("dependencies", out var dependencies)
                    ? dependencies.EnumerateObject().Select(item => item.Name).ToHashSet(IdComparer)
                    : new HashSet<string>(IdComparer);
                if (expected.Except(actual, IdComparer).Any() || !expected.All(resolved.Contains))
                    throw new InvalidDataException($"Resolved graph omitted a declared ResulTus edge: {target.Name}/{library.Name}");
            }
        }

        if (!direct.IsSubsetOf(resolved))
            throw new InvalidDataException($"Restore omitted direct package references: {string.Join(", ", direct.Except(resolved, IdComparer))}");
        Console.WriteLine($"Verified {resolved.Count} local candidate packages, exact resolved versions, source, SHA512 and graph edges.");
    }
}
