// Copyright (c) ResulTus. All rights reserved.

using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;

namespace ReleaseVerification;

internal static class SelfTest
{
    private static readonly PackageIdentity Identity = new("ResulTus", "1.2.3", new string('a', 40));

    internal static async Task RunAsync()
    {
        var candidateBytes = Archive();
        var candidate = PackageProof.Read(candidateBytes, Identity);
        var signed = Archive(signed: true);
        var immediate = await Poll([() => Response(HttpStatusCode.OK, signed)], candidate);
        Check(immediate.Result.Status == PublicStatus.Verified, "matching signed package");

        var delayed = await Poll([() => Response(HttpStatusCode.NotFound),
            () => Response(HttpStatusCode.OK, signed)], candidate);
        Check(delayed.Result.Status == PublicStatus.Verified && delayed.Result.PendingResponses == 1
            && delayed.Delays.Single() == TimeSpan.FromSeconds(5), "delayed indexing and exact URI");

        var rateLimited = await Poll([() =>
        {
            var response = Response(HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(45));
            return response;
        }, () => Response(HttpStatusCode.ServiceUnavailable), () => Response(HttpStatusCode.OK, signed)], candidate);
        Check(rateLimited.Result.Status == PublicStatus.Verified && rateLimited.Delays.SequenceEqual(
            [TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(10)]), "429 and transient 5xx backoff");

        var timeout = await Poll([() => Response(HttpStatusCode.NotFound), () => Response(HttpStatusCode.NotFound)], candidate);
        Check(timeout.Result.Status == PublicStatus.IndexingTimeout && timeout.Result.PendingResponses == 2, "permanent absence");
        Check((await Poll([() => Response(HttpStatusCode.Forbidden)], candidate)).Result.Status == PublicStatus.Unavailable, "unrecoverable HTTP error");

        foreach (var conflicting in new[] { Archive(version: "1.2.4"), Archive(commit: new string('b', 40)),
            Archive(payload: "different"), [byte.MinValue] })
            Check((await Poll([() => Response(HttpStatusCode.OK, conflicting)], candidate)).Result.Status == PublicStatus.Conflict,
                "conflicting metadata or payload");

        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        try
        {
            using var client = new HttpClient(new ScriptedHandler([]));
            await PublicPackage.PollAsync(client, Identity, candidate, 1, TimeProvider.System,
                (_, _) => Task.CompletedTask, cancelled.Token);
            throw new InvalidOperationException("Cancellation was ignored.");
        }
        catch (OperationCanceledException)
        {
        }

        using var waiting = new CancellationTokenSource();
        try
        {
            using var client = new HttpClient(new ScriptedHandler([() => Response(HttpStatusCode.NotFound)]));
            await PublicPackage.PollAsync(client, Identity, candidate, 2, TimeProvider.System,
                (_, token) =>
                {
                    waiting.Cancel();
                    token.ThrowIfCancellationRequested();
                    return Task.CompletedTask;
                }, waiting.Token);
            throw new InvalidOperationException("Cancellation during polling was ignored.");
        }
        catch (OperationCanceledException)
        {
        }

        Check(Receipt.Summary("created") == "Created and verified"
            && Receipt.Summary("already-present") == "Already present and verified"
            && Receipt.Summary("unknown").Contains("inconclusive", StringComparison.Ordinal)
            && Receipt.Step("failure") == "Failed", "partial success and duplicate receipt summaries");
        await VerifyRestoreIndexRetryAsync();
        VerifyConsumerIsolation(candidate, signed);
        VerifyMediatorCompanions();
        VerifySharedBehaviorFixtures();
        ReleaseBatchSelfTest.Run();
        Console.WriteLine("Release verification self-tests passed (no network or publication).");
    }

    private static async Task<(PublicResult Result, List<TimeSpan> Delays)> Poll(
        Func<HttpResponseMessage>[] responses, PackageProof candidate)
    {
        using var client = new HttpClient(new ScriptedHandler(responses));
        var delays = new List<TimeSpan>();
        var result = await PublicPackage.PollAsync(client, Identity, candidate, responses.Length, TimeProvider.System,
            (delay, _) =>
            {
                delays.Add(delay);
                return Task.CompletedTask;
            }, CancellationToken.None);
        return (result, delays);
    }

    private static HttpResponseMessage Response(HttpStatusCode code, byte[]? bytes = null)
        => new(code) { Content = new ByteArrayContent(bytes ?? []) };

    private static byte[] Archive(bool signed = false, string version = "1.2.3", string? commit = null, string payload = "same")
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Write(string name, string text)
            {
                using var writer = new StreamWriter(archive.CreateEntry(name).Open(), Encoding.UTF8);
                writer.Write(text);
            }

            Write("ResulTus.nuspec", $"<package><metadata><id>ResulTus</id><version>{version}</version><repository commit=\"{commit ?? Identity.Commit}\" /></metadata></package>");
            Write("lib/net11.0/ResulTus.dll", payload);
            if (signed)
                Write(".signature.p7s", "simulated repository signature");
        }
        return buffer.ToArray();
    }

    private static async Task VerifyRestoreIndexRetryAsync()
    {
        const string pending = "/tmp/Consumer.csproj : error NU1102: Unable to find package ResulTus with version (= 1.2.3)\n"
            + "  - Found 4 version(s) in nuget.org [ Nearest version: 1.2.2 ]";
        var temp = Directory.CreateTempSubdirectory("resultus-restore-retry-test-");
        try
        {
            var delays = new List<TimeSpan>();
            var calls = 0;
            var caches = new[] { "packages", "http-cache", "plugin-cache", "obj" };
            Task<(int ExitCode, string Output)> Restore(CancellationToken _)
            {
                // Every attempt must start without the previous attempt's packages, indexes or assets.
                foreach (var cache in caches)
                {
                    var directory = Path.Combine(temp.FullName, cache);
                    Check(!Directory.Exists(directory), "fresh restore state on retry");
                    Directory.CreateDirectory(directory);
                    File.WriteAllText(Path.Combine(directory, "partial"), "fixture");
                }
                return Task.FromResult(++calls == 1 ? (1, pending) : (0, "restored"));
            }

            Task Wait(TimeSpan delay, CancellationToken _)
            {
                delays.Add(delay);
                return Task.CompletedTask;
            }

            var recovered = await Consumer.RestoreWithIndexRetryAsync(temp.FullName, Identity, Restore, Wait,
                CancellationToken.None);
            Check(recovered.ExitCode == 0 && calls == 2 && delays.SequenceEqual([TimeSpan.FromSeconds(5)]),
                "archive visible while restore index propagates, then exact restore succeeds");

            calls = 0;
            delays.Clear();
            Task<(int ExitCode, string Output)> Missing(CancellationToken _)
            {
                calls++;
                return Task.FromResult((1, pending));
            }
            var exhausted = await Consumer.RestoreWithIndexRetryAsync(temp.FullName, Identity, Missing, Wait,
                CancellationToken.None, attempts: 3);
            Check(exhausted.ExitCode == 1 && calls == 3 && delays.SequenceEqual(
                [TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10)]), "permanent exact-version absence remains a failure");

            foreach (var other in new[] { pending.Replace("ResulTus with", "ResulTus.Other with", StringComparison.Ordinal),
                pending.Replace("1.2.3", "1.2.4", StringComparison.Ordinal),
                pending + "\nerror NU1301: service index unavailable", "error NU1101: Unable to find package ResulTus",
                "unexpected failure" })
            {
                calls = 0;
                delays.Clear();
                var failed = await Consumer.RestoreWithIndexRetryAsync(temp.FullName, Identity,
                    _ => { calls++; return Task.FromResult((1, other)); }, Wait, CancellationToken.None);
                Check(failed.ExitCode == 1 && calls == 1 && delays.Count == 0, "unrelated restore failure is not retried");
            }

            using var cancelled = new CancellationTokenSource();
            calls = 0;
            try
            {
                await Consumer.RestoreWithIndexRetryAsync(temp.FullName, Identity, Missing, (_, token) =>
                {
                    cancelled.Cancel();
                    token.ThrowIfCancellationRequested();
                    return Task.CompletedTask;
                }, cancelled.Token);
                throw new InvalidOperationException("Restore retry ignored cancellation.");
            }
            catch (OperationCanceledException)
            {
                Check(calls == 1, "restore retry cancelled before another attempt");
            }
        }
        finally
        {
            temp.Delete(recursive: true);
        }
    }

    private static void VerifyConsumerIsolation(PackageProof candidate, byte[] signed)
    {
        var temp = Directory.CreateTempSubdirectory("resultus-public-test-");
        try
        {
            var work = temp.FullName;
            var (project, config) = Consumer.Prepare(work, work, Identity);
            Check((string?)XDocument.Load(project).Descendants("PackageReference").Single().Attribute("Version") == "[1.2.3]",
                "exact version range");
            Check((string?)XDocument.Load(config).Descendants("add").Single().Attribute("value") == Consumer.Source,
                "public registry only");
            var candidateFeed = Path.Combine(work, "selected-candidates");
            var (mixedProject, mixedConfig) = Consumer.Prepare(Path.Combine(work, "mixed"), work, Identity, candidateFeed);
            var sources = XDocument.Load(mixedConfig).Descendants("add").ToDictionary(
                source => (string)source.Attribute("key")!, source => (string)source.Attribute("value")!);
            Check(sources.Count == 2 && sources["nuget.org"] == Consumer.Source && sources["candidate"] == candidateFeed,
                "preflight adds only the selected candidate feed to the public registry");
            Check(XDocument.Load(mixedProject).Descendants("PackageReference").Count() == 1,
                "mixed preflight does not pin otherwise transitive dependencies");
            var cache = Path.Combine(work, "packages");
            Directory.CreateDirectory(Path.Combine(cache, "resultus", "1.2.3"));
            File.WriteAllBytes(Path.Combine(cache, "resultus", "1.2.3", "resultus.1.2.3.nupkg"), signed);
            Directory.CreateDirectory(Path.Combine(work, "obj"));
            var assets = Path.Combine(work, "obj", "project.assets.json");
            void WriteAssets(string version, string folder, bool projectDependency = false)
            {
                var libraries = new Dictionary<string, object> { [$"ResulTus/{version}"] = new { type = "package" } };
                if (projectDependency)
                    libraries["ResulTus.Dependency/1.0.0"] = new { type = "project" };
                File.WriteAllText(assets, JsonSerializer.Serialize(new
                {
                    packageFolders = new Dictionary<string, object> { [folder] = new object() },
                    libraries,
                }));
            }

            WriteAssets("1.2.3", cache);
            Consumer.VerifyRestore(work, Identity, candidate);
            foreach (var (version, folder, projectDependency, diagnostic) in new[]
            {
                ("1.2.4", cache, false, "exact public package"),
                ("1.2.3", work, false, "unexpected package directory"),
                ("1.2.3", cache, true, "non-package library"),
            })
            {
                WriteAssets(version, folder, projectDependency);
                try
                {
                    Consumer.VerifyRestore(work, Identity, candidate);
                    throw new InvalidOperationException("Restore isolation was not enforced.");
                }
                catch (InvalidDataException exception)
                {
                    Check(exception.Message.Contains(diagnostic, StringComparison.Ordinal), "expected graph rejection: " + diagnostic);
                }
            }
        }
        finally
        {
            temp.Delete(recursive: true);
        }
    }

    private static void VerifyMediatorCompanions()
    {
        var temp = Directory.CreateTempSubdirectory("resultus-public-test-");
        try
        {
            var root = temp.FullName;
            foreach (var (id, version) in new[] { ("ResulTus", "1.2.3"), ("ResulTus.Mediator", "2.3.4") })
            {
                var directory = Path.Combine(root, "src", id);
                Directory.CreateDirectory(directory);
                File.WriteAllText(Path.Combine(directory, $"{id}.csproj"),
                    $"<Project><PropertyGroup><Version>{version}</Version></PropertyGroup></Project>");
            }

            var identity = Identity with { Id = "ResulTus.Mediator.SourceGenerators" };
            var (project, _) = Consumer.Prepare(Path.Combine(root, "consumer"), root, identity);
            var refs = XDocument.Load(project).Descendants("PackageReference").ToDictionary(
                reference => (string)reference.Attribute("Include")!, reference => (string)reference.Attribute("Version")!);
            Check(refs.Count == 3 && refs["ResulTus"] == "[1.2.3]" && refs["ResulTus.Mediator"] == "[2.3.4]"
                && refs[identity.Id] == "[1.2.3]", "exact mediator runtime and core companions");
        }
        finally
        {
            temp.Delete(recursive: true);
        }
    }

    private static void VerifySharedBehaviorFixtures()
    {
        var temp = Directory.CreateTempSubdirectory("resultus-behavior-test-");
        try
        {
            var repository = Directory.GetCurrentDirectory();
            foreach (var id in new[] { "ResulTus.Contracts", "ResulTus.Contracts.Mediator", "ResulTus.Validation.FluentValidation" })
            {
                var identity = Identity with { Id = id };
                var sourceFile = id == "ResulTus.Contracts.Mediator" ? "BehaviorProbe.cs" : "Program.cs";
                var source = Path.Combine(repository, "scripts", "PackedConsumers", "Isolated", id, sourceFile);
                foreach (var mixed in new[] { false, true })
                {
                    var work = Path.Combine(temp.FullName, id, mixed ? "mixed" : "public");
                    var (project, _) = Consumer.Prepare(work, repository, identity,
                        mixed ? Path.Combine(temp.FullName, "selected-candidates") : null);
                    var xml = XDocument.Load(project);
                    var reference = xml.Descendants("PackageReference").Single();
                    Check((string?)reference.Attribute("Include") == id
                        && (string?)reference.Attribute("Version") == "[1.2.3]"
                        && !xml.Descendants("ProjectReference").Any(),
                        "behavior probe pins only its package without masking a transitive dependency: " + id);
                    Check(File.ReadAllBytes(source).SequenceEqual(File.ReadAllBytes(Path.Combine(work, sourceFile))),
                        "behavior probe shares the candidate CI source: " + id);
                    if (id == "ResulTus.Contracts.Mediator")
                        Check(File.ReadAllText(Path.Combine(work, "Program.cs")) == "await BehaviorProbe.RunAsync();",
                            "contract mediator probe invokes the direct runtime behavior");
                }
            }
        }
        finally
        {
            temp.Delete(recursive: true);
        }
    }

    private static void Check(bool success, string scenario)
    {
        if (!success) throw new InvalidOperationException("Release verification self-test failed: " + scenario);
    }

    private sealed class ScriptedHandler(Func<HttpResponseMessage>[] responses) : HttpMessageHandler
    {
        private int _index;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Check(request.RequestUri == Identity.DownloadUri && request.Headers.CacheControl?.NoCache == true,
                "exact cache-bypassing request");
            return Task.FromResult(responses[_index++]());
        }
    }
}
