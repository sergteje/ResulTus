// Copyright (c) ResulTus. All rights reserved.

using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace ReleaseVerification;

internal enum PublicStatus { Verified, Conflict, IndexingTimeout, Unavailable }

internal sealed record PublicResult(PublicStatus Status, string Detail, int PendingResponses);

internal sealed partial record PackageIdentity(string Id, string Version, string Commit)
{
    internal void Validate()
    {
        var separator = Version.IndexOf('-');
        if (!IdPattern().IsMatch(Id) || !VersionPattern().IsMatch(Version) || !CommitPattern().IsMatch(Commit)
            || (separator >= 0 && Version[(separator + 1)..].Split('.').Any(part =>
                part.Length > 1 && part[0] == '0' && part.All(char.IsAsciiDigit))))
            throw new InvalidDataException("Expected a ResulTus package ID, canonical three-part SemVer and full commit SHA.");
    }

    internal Uri DownloadUri
    {
        get
        {
            Validate();
            var id = Id.ToLowerInvariant();
            var version = Version.ToLowerInvariant();
            return new Uri($"https://api.nuget.org/v3-flatcontainer/{id}/{version}/{id}.{version}.nupkg");
        }
    }

    [GeneratedRegex(@"\AResulTus(?:\.[A-Za-z0-9]+)*\z")]
    private static partial Regex IdPattern();

    [GeneratedRegex(@"\A(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)(?:-[A-Za-z0-9-]+(?:\.[A-Za-z0-9-]+)*)?\z")]
    private static partial Regex VersionPattern();

    [GeneratedRegex(@"\A[0-9a-f]{40}\z")]
    private static partial Regex CommitPattern();
}

internal sealed record PackageProof(Dictionary<string, string> Entries, bool HasRepositoryCommit)
{
    internal static PackageProof Read(byte[] archiveBytes, PackageIdentity identity)
    {
        using var buffer = new MemoryStream(archiveBytes, writable: false);
        using var archive = new ZipArchive(buffer, ZipArchiveMode.Read);
        var entries = new Dictionary<string, string>(StringComparer.Ordinal);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var manifest = archive.Entries.Single(entry => entry.FullName.Equals($"{identity.Id}.nuspec", StringComparison.OrdinalIgnoreCase));
        using (var stream = manifest.Open())
        {
            var metadata = XDocument.Load(stream).Descendants().Single(element => element.Name.LocalName == "metadata");
            string? Field(string name) => metadata.Elements().SingleOrDefault(element => element.Name.LocalName == name)?.Value;
            if (!identity.Id.Equals(Field("id"), StringComparison.OrdinalIgnoreCase)
                || !identity.Version.Equals(Field("version"), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The package manifest does not match the required ID and version.");
            var repository = metadata.Elements().SingleOrDefault(element => element.Name.LocalName == "repository");
            var url = (string?)repository?.Attribute("url");
            if (!string.IsNullOrEmpty(url) && !url.TrimEnd('/').Equals("https://github.com/sergteje/ResulTus", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The package repository URL does not match ResulTus.");
            var commit = (string?)repository?.Attribute("commit");
            if (!string.IsNullOrEmpty(commit) && !identity.Commit.Equals(commit, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The package repository commit does not match the release commit.");

            foreach (var entry in archive.Entries)
            {
                if (!names.Add(entry.FullName))
                    throw new InvalidDataException("The package contains duplicate ZIP entry names.");

                // NuGet adds a repository signature after uploading. Compare all uncompressed
                // package contents, not the signed archive's transport bytes.
                if (entry.FullName.Equals(".signature.p7s", StringComparison.Ordinal)
                    || entry.FullName.EndsWith('/'))
                    continue;

                using var content = entry.Open();
                entries.Add(entry.FullName, Convert.ToHexString(SHA256.HashData(content)));
            }

            return new PackageProof(entries, !string.IsNullOrEmpty(commit));
        }
    }

    internal void RequireSameContent(PackageProof candidate)
    {
        if (Entries.Count != candidate.Entries.Count || Entries.Any(entry =>
            !candidate.Entries.TryGetValue(entry.Key, out var hash) || hash != entry.Value))
            throw new InvalidDataException("The public package has different contents from the verified release candidate.");
    }
}

internal static class PublicPackage
{
    internal static async Task<PublicResult> PollAsync(HttpClient client, PackageIdentity identity,
        PackageProof candidate, int attempts, TimeProvider timeProvider,
        Func<TimeSpan, CancellationToken, Task> wait, CancellationToken cancellationToken)
    {
        var pending = 0;
        var lastStatus = PublicStatus.Unavailable;
        for (var attempt = 0; attempt < attempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            TimeSpan? retryAfter = null;
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, identity.DownloadUri);
                request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true, NoStore = true };
                using var response = await client.SendAsync(request, cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    try
                    {
                        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
                        var publicProof = PackageProof.Read(bytes, identity);
                        publicProof.RequireSameContent(candidate);
                        return new PublicResult(PublicStatus.Verified,
                            publicProof.HasRepositoryCommit
                                ? "Public ZIP entry contents and repository commit match the candidate."
                                : "Public ZIP entry contents match the candidate; the manifest does not provide repository commit evidence.",
                            pending);
                    }
                    catch (Exception exception) when (exception is InvalidDataException or InvalidOperationException or System.Xml.XmlException)
                    {
                        return new PublicResult(PublicStatus.Conflict, "Public package identity, metadata or contents did not match the verified candidate.", pending);
                    }
                }

                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    pending++;
                    lastStatus = PublicStatus.IndexingTimeout;
                    Console.WriteLine("Exact version pending indexing (404).");
                }
                else if (response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.RequestTimeout
                    || (int)response.StatusCode >= 500)
                {
                    lastStatus = PublicStatus.Unavailable;
                    Console.WriteLine($"Registry temporarily unavailable ({(int)response.StatusCode}).");
                    retryAfter = response.Headers.RetryAfter?.Delta;
                    if (response.Headers.RetryAfter?.Date is { } date)
                        retryAfter = date - timeProvider.GetUtcNow();
                }
                else
                {
                    return new PublicResult(PublicStatus.Unavailable, $"Unexpected public registry status {(int)response.StatusCode}.", pending);
                }
            }
            catch (Exception exception) when (exception is HttpRequestException
                || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
            {
                lastStatus = PublicStatus.Unavailable;
                Console.WriteLine("Transient public registry request failure.");
            }

            if (attempt + 1 == attempts)
                break;

            var backoff = TimeSpan.FromSeconds(Math.Min(60, 5 * Math.Pow(2, attempt)));
            // Honor a longer Retry-After; the caller's overall deadline can cancel the wait.
            var delay = retryAfter > backoff ? retryAfter.Value : backoff;
            await wait(delay, cancellationToken);
        }

        return new PublicResult(lastStatus,
            lastStatus == PublicStatus.IndexingTimeout ? "Exact version still absent after bounded polling." : "Registry remained unavailable after bounded polling.", pending);
    }
}
