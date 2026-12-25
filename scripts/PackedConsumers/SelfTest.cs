// Copyright (c) ResulTus. All rights reserved.

using System.IO.Compression;
using System.Text.Json;

namespace PackedConsumers;

internal static class SelfTest
{
    public static void Run()
    {
        var root = Path.Combine(Path.GetTempPath(), $"packed-consumer-self-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            ValidateManifests(root);
            ValidateRestore(root);
            Console.WriteLine("Packed consumer guards passed (valid, missing edges, invalid floors, pruned platform dependency, private leak, wrong bytes, public fallback and missing graph edge).");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void ValidateManifests(string root)
    {
        var core = Path.Combine(root, "Core.csproj");
        var project = Path.Combine(root, "Consumer.csproj");
        var package = Path.Combine(root, "Consumer.nupkg");
        File.WriteAllText(project, """
            <Project>
              <PropertyGroup><TargetFrameworks>net8.0;net9.0</TargetFrameworks></PropertyGroup>
              <ItemGroup>
                <ProjectReference Include="Core.csproj" />
                <PackageReference Include="Example.Logging" />
                <FrameworkReference Include="Microsoft.AspNetCore.App" />
                <PackageReference Include="Microsoft.CodeAnalysis.CSharp" PrivateAssets="all" />
              </ItemGroup>
            </Project>
            """);
        var projects = new Dictionary<string, SourcePackage> { ["ResulTus.Core"] = new("1.0.0", core) };
        var central = new Dictionary<string, string> { ["Example.Logging"] = "2.0.0" };
        var pruning = new Dictionary<string, Dictionary<string, string>>
        {
            ["net8.0"] = new(),
            ["net9.0"] = new() { ["Example.Logging"] = "(,2.0.32767]" },
        };
        const string dependency = """<dependency id="ResulTus.Core" version="1.0.0" />""";
        const string logging = """<dependency id="Example.Logging" version="2.0.0" />""";
        void WriteManifest(string net8, string net9, bool omitFramework = false)
        {
            if (File.Exists(package))
                File.Delete(package);
            using var archive = ZipFile.Open(package, ZipArchiveMode.Create);
            using var writer = new StreamWriter(archive.CreateEntry("Consumer.nuspec").Open());
            var frameworks = omitFramework ? "" : """
                <frameworkReferences>
                  <group targetFramework="net8.0"><frameworkReference name="Microsoft.AspNetCore.App" /></group>
                  <group targetFramework="net9.0"><frameworkReference name="Microsoft.AspNetCore.App" /></group>
                </frameworkReferences>
                """;
            writer.Write($"""
                <package><metadata><dependencies>
                  <group targetFramework="net8.0">{net8}</group>
                  <group targetFramework="net9.0">{net9}</group>
                </dependencies>{frameworks}</metadata></package>
                """);
        }
        void Validate() => Feed.ValidateDependencies(project, package, projects, central, pruning);

        WriteManifest(dependency + logging, logging);
        ExpectFailure(Validate, "net9.0): missing nuspec dependencies");
        WriteManifest(dependency + logging, dependency + logging);
        Validate();
        WriteManifest(dependency + logging, dependency + logging, omitFramework: true);
        ExpectFailure(Validate, "missing nuspec framework references");
        WriteManifest(dependency + logging, dependency);
        Validate(); // Only net9 can legitimately prune the platform dependency.
        WriteManifest(dependency, dependency + logging);
        ExpectFailure(Validate, "missing required external dependency Example.Logging");
        WriteManifest(dependency.Replace("1.0.0", "0.9.0", StringComparison.Ordinal) + logging, dependency + logging);
        ExpectFailure(Validate, "does not match inclusive minimum");
        WriteManifest(dependency + logging.Replace("2.0.0", "1.0.0", StringComparison.Ordinal), dependency + logging);
        ExpectFailure(Validate, "does not match inclusive minimum");
        WriteManifest(dependency.Replace("1.0.0", "[1.0.0]", StringComparison.Ordinal) + logging, dependency + logging);
        ExpectFailure(Validate, "does not match inclusive minimum");
        WriteManifest(dependency + logging + """<dependency id="ResulTus.Unexpected" version="1.0.0" />""", dependency + logging);
        ExpectFailure(Validate, "undeclared internal dependencies");
        WriteManifest(dependency + logging + """<dependency id="Microsoft.CodeAnalysis.CSharp" version="5.12.0" />""",
            dependency + logging);
        ExpectFailure(Validate, "private dependencies leaked");
    }

    private static void ValidateRestore(string root)
    {
        var feed = Path.Combine(root, "feed");
        var work = Path.Combine(root, "work");
        var cache = Path.Combine(work, "packages");
        var packageDir = Path.Combine(cache, "resultus.core", "1.0.0");
        var directory = Path.Combine(work, "Consumer");
        Directory.CreateDirectory(feed);
        Directory.CreateDirectory(packageDir);
        Directory.CreateDirectory(Path.Combine(directory, "obj"));
        var project = Path.Combine(directory, "Consumer.csproj");
        File.WriteAllText(project, """<Project><ItemGroup><PackageReference Include="ResulTus.Core" Version="[1.0.0]" /></ItemGroup></Project>""");
        var candidate = Path.Combine(feed, "ResulTus.Core.1.0.0.nupkg");
        using (var archive = ZipFile.Open(candidate, ZipArchiveMode.Create))
        using (var writer = new StreamWriter(archive.CreateEntry("Core.nuspec").Open()))
            writer.Write("<package><metadata/></package>");
        var installed = Path.Combine(packageDir, "resultus.core.1.0.0.nupkg");
        File.Copy(candidate, installed);
        var metadata = Path.Combine(packageDir, ".nupkg.metadata");
        void Source(string source) => File.WriteAllText(metadata, JsonSerializer.Serialize(new { source }));
        var assets = Path.Combine(directory, "obj", "project.assets.json");
        void Assets(string folder, string version) => File.WriteAllText(assets, JsonSerializer.Serialize(new
        {
            packageFolders = new Dictionary<string, object> { [folder] = new object() },
            libraries = new Dictionary<string, object>
            {
                [$"ResulTus.Core/{version}"] = new { type = "package", path = "resultus.core/1.0.0" },
            },
            targets = new Dictionary<string, object>
            {
                ["net8.0"] = new Dictionary<string, object> { [$"ResulTus.Core/{version}"] = new object() },
            },
        }));
        var versions = new Dictionary<string, CandidatePackage> { ["ResulTus.Core"] = new("1.0.0", candidate) };
        void Check() => ConsumerProject.Check(root, feed, work, project, versions);
        Source(feed);
        Assets(cache, "1.0.0");
        Check();
        Source("https://api.nuget.org/v3/index.json");
        ExpectFailure(Check, "source is not the local candidate feed");
        Source(feed);
        File.WriteAllText(installed, "wrong bytes");
        ExpectFailure(Check, "not the local feed bytes");
        File.Copy(candidate, installed, overwrite: true);
        Assets(cache, "1.1.0");
        ExpectFailure(Check, "Restore selected");
        Assets(root, "1.0.0");
        ExpectFailure(Check, "Restore was not isolated");

        // Matching local bytes alone are insufficient if the target graph lacks a nuspec edge.
        File.Delete(candidate);
        using (var archive = ZipFile.Open(candidate, ZipArchiveMode.Create))
        using (var writer = new StreamWriter(archive.CreateEntry("Core.nuspec").Open()))
            writer.Write("""<package><metadata><dependencies><dependency id="ResulTus.Dep" version="1.0.0" /></dependencies></metadata></package>""");
        File.Copy(candidate, installed, overwrite: true);
        Assets(cache, "1.0.0");
        ExpectFailure(Check, "Resolved graph omitted a declared ResulTus edge");
    }

    private static void ExpectFailure(Action action, string message)
    {
        try
        {
            action();
        }
        catch (InvalidDataException exception) when (exception.Message.Contains(message, StringComparison.Ordinal))
        {
            return;
        }

        throw new InvalidOperationException($"Expected validation failure: {message}");
    }
}
