// Copyright (c) ResulTus. All rights reserved.

using System.IO.Compression;
using System.Text.Json;
using System.Xml.Linq;

namespace ReleaseVerification;

// A new manifest on main authorizes exactly these versions, in this order. Preparation
// consumes the immutable CI feed, not freshly packed projects. This tool is read-only
// apart from writing the staging artifact; it has no publishing or GitHub credentials.
internal static class ReleaseBatch
{
    internal static PackageIdentity[] Parse(string root, string manifest, string commit)
    {
        if (new FileInfo(manifest).Length > 16 * 1024)
            throw new InvalidDataException("Release manifest is too large.");
        var tags = JsonSerializer.Deserialize<string[]>(File.ReadAllText(manifest))
            ?? throw new InvalidDataException("Expected an array of package release tags.");
        if (tags.Length is < 1 or > 25)
            throw new InvalidDataException("Expected 1–25 packages.");
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return tags.Select(tag =>
        {
            if (tag is null)
                throw new InvalidDataException("Null package release tag.");
            var separator = tag.IndexOf("-v", StringComparison.Ordinal);
            if (separator <= 0)
                throw new InvalidDataException("Expected <PackageId>-v<Version>.");
            var identity = new PackageIdentity(tag[..separator], tag[(separator + 2)..], commit);
            identity.Validate();
            if (!seen.Add(identity.Id))
                throw new InvalidDataException($"Duplicate package ID: {identity.Id}");
            if (DeclaredVersion(root, identity.Id) != identity.Version)
                throw new InvalidDataException($"Manifest version differs from the committed project: {identity.Id}");
            return identity;
        }).ToArray();
    }

    private static string DeclaredVersion(string root, string id)
    {
        var file = Path.Combine(root, "src", id, $"{id}.csproj");
        return XDocument.Load(file).Descendants("Version").Single().Value;
    }

    internal static void Prepare(string root, PackageIdentity[] identities, string feed, string output)
    {
        if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
            throw new InvalidDataException("Batch staging directory must be empty.");
        var byId = identities.Select((identity, index) => (identity, index))
            .ToDictionary(item => item.identity.Id, item => item.index, StringComparer.OrdinalIgnoreCase);
        var neededByLater = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var prerequisites = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var selectedPrerequisites = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var identity in identities)
        {
            var name = $"{identity.Id}.{identity.Version}.nupkg";
            var candidate = Path.Combine(feed, name);
            var contents = PackageProof.Read(File.ReadAllBytes(candidate), identity);
            var dependencies = InternalDependencies(candidate).Concat(Consumer.Companions(identity.Id))
                .Distinct(StringComparer.OrdinalIgnoreCase);
            var required = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var dependency in dependencies)
            {
                // Validate names before using them in file paths or URLs.
                new PackageIdentity(dependency, "0.0.0", identity.Commit).Validate();
                var version = DeclaredVersion(root, dependency);
                new PackageIdentity(dependency, version, identity.Commit).Validate();
                if (byId.TryGetValue(dependency, out var index))
                {
                    if (index >= byId[identity.Id])
                        throw new InvalidDataException($"{dependency} must precede {identity.Id} in the manifest.");
                    neededByLater.Add(dependency);
                    required.Add(dependency);
                    required.UnionWith(selectedPrerequisites[dependency]);
                }
                else
                {
                    prerequisites[dependency] = version;
                }
            }

            selectedPrerequisites.Add(identity.Id, required);
            var packageDirectory = Path.Combine(root, "src", identity.Id);
            var skills = Path.Combine(packageDirectory, "skills");
            var skillDirectories = Directory.GetDirectories(skills);
            if (skillDirectories.Length == 0)
                throw new InvalidDataException($"{identity.Id} has no skill directories.");
            foreach (var directory in skillDirectories)
            {
                if (!File.Exists(Path.Combine(directory, "SKILL.md")))
                    throw new InvalidDataException($"Missing SKILL.md in {directory}.");
                foreach (var file in Directory.GetFiles(directory, "*", SearchOption.AllDirectories))
                {
                    var path = Path.GetRelativePath(packageDirectory, file).Replace('\\', '/');
                    if (!contents.Entries.ContainsKey(path))
                        throw new InvalidDataException($"Missing {path} in {name}.");
                }
            }

            var dir = Path.Combine(output, identity.Id);
            Directory.CreateDirectory(dir);
            File.Copy(candidate, Path.Combine(dir, name));
            var symbols = Path.ChangeExtension(candidate, ".snupkg");
            if (File.Exists(symbols))
                File.Copy(symbols, Path.Combine(dir, Path.GetFileName(symbols)));
            var heading = $"## [{identity.Version}]";
            var notes = File.ReadLines(Path.Combine(packageDirectory, "CHANGELOG.md"))
                .SkipWhile(line => line != heading && !line.StartsWith(heading + " ", StringComparison.Ordinal))
                .Skip(1).TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal)).ToArray();
            if (notes.All(string.IsNullOrWhiteSpace))
                throw new InvalidDataException($"No release notes for {identity.Id} {identity.Version}.");
            File.WriteAllLines(Path.Combine(dir, "release-notes.md"), notes);
        }

        // Every selected package remains in reviewed order; only actual later prerequisites
        // require an index barrier between uploads. Other packages can upload immediately.
        File.WriteAllLines(Path.Combine(output, "plan.tsv"), identities.Select(identity =>
            $"{identity.Id}\t{identity.Version}\t{(neededByLater.Contains(identity.Id) ? "wait" : "none")}"));
        File.WriteAllLines(Path.Combine(output, "prerequisites.tsv"), prerequisites
            .OrderBy(item => item.Key, StringComparer.Ordinal).Select(item => $"{item.Key}\t{item.Value}"));
        // Later per-package jobs must prove every selected transitive prerequisite as
        // well as the package itself before propagating it to the mirror or Release.
        File.WriteAllLines(Path.Combine(output, "batch-dependencies.tsv"), identities.SelectMany(identity =>
            selectedPrerequisites[identity.Id].OrderBy(dependency => byId[dependency]).Select(dependency =>
                $"{identity.Id}\t{identities[byId[dependency]].Id}\t{identities[byId[dependency]].Version}")));
    }

    // Check the graph that will actually exist after publishing: selected immutable
    // candidates, and the public registry for every other package. No publish credentials.
    internal static async Task CheckConsumersAsync(string root, PackageIdentity[] identities, string staging,
        CancellationToken cancellationToken)
    {
        var feed = Directory.CreateTempSubdirectory("resultus-release-overlay-");
        try
        {
            foreach (var identity in identities)
            {
                var name = $"{identity.Id}.{identity.Version}.nupkg";
                File.Copy(Path.Combine(staging, identity.Id, name), Path.Combine(feed.FullName, name));
            }

            foreach (var identity in identities)
            {
                var path = Path.Combine(feed.FullName, $"{identity.Id}.{identity.Version}.nupkg");
                var candidate = PackageProof.Read(File.ReadAllBytes(path), identity);
                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                deadline.CancelAfter(TimeSpan.FromMinutes(10));
                await Consumer.RunAsync(root, identity, candidate, deadline.Token, feed.FullName);
                Console.WriteLine($"Mixed candidate/public consumer passed: {identity.Id} {identity.Version}.");
            }
        }
        finally
        {
            feed.Delete(recursive: true);
        }
    }

    private static IEnumerable<string> InternalDependencies(string package)
    {
        using var archive = ZipFile.OpenRead(package);
        using var stream = archive.Entries.Single(entry => entry.FullName.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase)).Open();
        return XDocument.Load(stream).Descendants().Where(element => element.Name.LocalName == "dependency")
            .Select(element => (string?)element.Attribute("id") ?? throw new InvalidDataException("Missing dependency ID."))
            .Where(id => id.Equals("ResulTus", StringComparison.OrdinalIgnoreCase)
                || id.StartsWith("ResulTus.", StringComparison.OrdinalIgnoreCase)).ToArray();
    }
}
