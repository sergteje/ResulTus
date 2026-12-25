// Copyright (c) ResulTus. All rights reserved.

using System.IO.Compression;
using System.Text.Json;

namespace ReleaseVerification;

internal static class ReleaseBatchSelfTest
{
    internal static void Run()
    {
        var temp = Directory.CreateTempSubdirectory("resultus-batch-test-");
        try
        {
            var root = temp.FullName;
            var manifest = Path.Combine(root, "manifest.json");
            var feed = Directory.CreateDirectory(Path.Combine(root, "feed")).FullName;
            var commit = new string('a', 40);
            const string core = "ResulTus";
            const string extension = "ResulTus.Extensions";
            const string version = "1.2.3";

            void Project(string id, string? dependency = null)
            {
                var directory = Directory.CreateDirectory(Path.Combine(root, "src", id)).FullName;
                File.WriteAllText(Path.Combine(directory, $"{id}.csproj"), $"<Project><PropertyGroup><Version>{version}</Version></PropertyGroup></Project>");
                File.WriteAllText(Path.Combine(directory, "CHANGELOG.md"), $"## [{version}] - 2026-01-01\n\n- A fix.\n\n## [1.2.2]\n- Previous.");
                var skill = Directory.CreateDirectory(Path.Combine(directory, "skills", "fixture")).FullName;
                File.WriteAllText(Path.Combine(skill, "SKILL.md"), "fixture");
                using var archive = ZipFile.Open(Path.Combine(feed, $"{id}.{version}.nupkg"), ZipArchiveMode.Create);
                var dependencies = dependency is null ? "" : $"<dependencies><group><dependency id=\"{dependency}\" version=\"{version}\" /></group></dependencies>";
                using (var stream = new StreamWriter(archive.CreateEntry($"{id}.nuspec").Open()))
                    stream.Write($"<package><metadata><id>{id}</id><version>{version}</version><repository commit=\"{commit}\" />{dependencies}</metadata></package>");
                using (var stream = new StreamWriter(archive.CreateEntry("skills/fixture/SKILL.md").Open()))
                    stream.Write("fixture");
            }

            PackageIdentity[] Parse(params string[] tags)
            {
                File.WriteAllText(manifest, JsonSerializer.Serialize(tags));
                return ReleaseBatch.Parse(root, manifest, commit);
            }

            void Reject(Action action)
            {
                try { action(); }
                catch (InvalidDataException) { return; }
                throw new InvalidOperationException("Invalid release batch was accepted.");
            }

            Project(core);
            Project(extension, core);
            Project("ResulTus.Testing", extension);
            Project("ResulTus.Mediator");
            Project("ResulTus.Mediator.SourceGenerators");

            var coreTag = $"{core}-v{version}";
            var extensionTag = $"{extension}-v{version}";
            Reject(() => Parse(coreTag, coreTag));
            Reject(() => Parse());
            Reject(() => Parse("ResulTus-v1.2.4"));
            Reject(() => Parse("../ResulTus-v1.2.3"));
            Reject(() => ReleaseBatch.Prepare(root, Parse(extensionTag, coreTag), feed, Path.Combine(root, "wrong-order")));
            Reject(() => ReleaseBatch.Prepare(root, Parse($"ResulTus.Mediator.SourceGenerators-v{version}",
                $"ResulTus.Mediator-v{version}", coreTag), feed, Path.Combine(root, "wrong-companion")));

            var output = Path.Combine(root, "valid");
            ReleaseBatch.Prepare(root, Parse(coreTag, extensionTag), feed, output);
            if (!File.ReadAllLines(Path.Combine(output, "plan.tsv")).SequenceEqual(
                [$"{core}\t{version}\twait", $"{extension}\t{version}\tnone"])
                || File.ReadAllText(Path.Combine(output, "prerequisites.tsv")).Length != 0
                || !File.ReadAllBytes(Path.Combine(output, core, $"{core}.{version}.nupkg"))
                    .SequenceEqual(File.ReadAllBytes(Path.Combine(feed, $"{core}.{version}.nupkg"))))
                throw new InvalidOperationException("Release batch lost dependency order or candidate bytes.");

            var transitive = Path.Combine(root, "transitive");
            ReleaseBatch.Prepare(root, Parse(coreTag, extensionTag, $"ResulTus.Testing-v{version}"), feed, transitive);
            if (!File.ReadAllLines(Path.Combine(transitive, "batch-dependencies.tsv")).SequenceEqual(
                [$"{extension}\t{core}\t{version}", $"ResulTus.Testing\t{core}\t{version}",
                    $"ResulTus.Testing\t{extension}\t{version}"]))
                throw new InvalidOperationException("Missing selected transitive proof dependency.");

            var partial = Path.Combine(root, "partial");
            ReleaseBatch.Prepare(root, Parse(extensionTag), feed, partial);
            if (!File.ReadAllLines(Path.Combine(partial, "prerequisites.tsv")).SequenceEqual([$"{core}\t{version}"]))
                throw new InvalidOperationException("Missing external batch prerequisite.");

            File.WriteAllText(Path.Combine(root, "src", extension, "CHANGELOG.md"), "No release notes.");
            Reject(() => ReleaseBatch.Prepare(root, Parse(extensionTag), feed, Path.Combine(root, "missing-notes")));
            File.WriteAllText(Path.Combine(root, "src", core, "skills", "fixture", "extra.md"), "missing package entry");
            Reject(() => ReleaseBatch.Prepare(root, Parse(coreTag), feed, Path.Combine(root, "missing-skill")));
            Console.WriteLine("Release batch manifest, dependency/companion order, immutable bytes and staging guards passed.");
        }
        finally
        {
            temp.Delete(recursive: true);
        }
    }
}
