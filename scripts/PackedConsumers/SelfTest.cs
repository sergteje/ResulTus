// Copyright (c) ResulTus. All rights reserved.

using System.IO.Compression;

namespace PackedConsumers;

internal static class SelfTest
{
    public static void Run()
    {
        var root = Path.Combine(Path.GetTempPath(), $"packed-consumer-self-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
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
                    <PackageReference Include="Microsoft.CodeAnalysis.CSharp" PrivateAssets="all" />
                  </ItemGroup>
                </Project>
                """);
            var projects = new Dictionary<string, SourcePackage> { ["ResulTus.Core"] = new("1.0.0", core) };
            const string dependency = """<dependency id="ResulTus.Core" version="1.0.0" />""";
            const string logging = """<dependency id="Example.Logging" version="1.0.0" />""";
            void WriteManifest(string net9, string leaked = "")
            {
                if (File.Exists(package))
                    File.Delete(package);
                using var archive = ZipFile.Open(package, ZipArchiveMode.Create);
                using var writer = new StreamWriter(archive.CreateEntry("Consumer.nuspec").Open());
                writer.Write($"""
                    <package><metadata><dependencies>
                      <group targetFramework="net8.0">{dependency}{logging}{leaked}</group>
                      <group targetFramework="net9.0">{logging}{net9}</group>
                    </dependencies></metadata></package>
                    """);
            }

            WriteManifest("");
            ExpectFailure(() => Feed.ValidateDependencies(project, package, projects),
                "net9.0): missing nuspec dependencies");
            WriteManifest(dependency);
            Feed.ValidateDependencies(project, package, projects);
            WriteManifest(dependency, """<dependency id="Microsoft.CodeAnalysis.CSharp" version="5.12.0" />""");
            ExpectFailure(() => Feed.ValidateDependencies(project, package, projects),
                "private dependencies leaked");
            Console.WriteLine("Packed consumer manifest guards passed (valid, missing edge, private dependency leak).");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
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

        throw new InvalidOperationException($"Expected manifest validation failure: {message}");
    }
}
