// Copyright (c) ResulTus. All rights reserved.

using ReleaseVerification;

if (args is ["self-test"])
{
    await SelfTest.RunAsync();
    return 0;
}

if (args is ["batch-validate", var manifest, var batchCommit])
{
    ReleaseBatch.Parse(Directory.GetCurrentDirectory(), manifest, batchCommit);
    return 0;
}

if (args is ["batch-prepare", var batchManifest, var sha, var feed, var output])
{
    var root = Directory.GetCurrentDirectory();
    ReleaseBatch.Prepare(root, ReleaseBatch.Parse(root, batchManifest, sha), feed, output);
    return 0;
}

if (args is ["batch-check-consumers", var consumerManifest, var consumerCommit, var staging])
{
    var root = Directory.GetCurrentDirectory();
    await ReleaseBatch.CheckConsumersAsync(root, ReleaseBatch.Parse(root, consumerManifest, consumerCommit),
        staging, CancellationToken.None);
    return 0;
}

if (args is not ["verify", var candidatePath, var id, var version, var commit, var receipt, var pushOutcome, var mirrorOutcome])
{
    Console.Error.WriteLine("Usage: verify <candidate.nupkg> <package-id> <version> <commit> <receipt> <push-outcome> <mirror-outcome> | batch-validate <manifest> <commit> | batch-prepare <manifest> <commit> <feed> <output> | batch-check-consumers <manifest> <commit> <staging> | self-test");
    return 2;
}

var identity = new PackageIdentity(id, version, commit);
using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellation.Cancel();
};
var outcome = "Verification failed";
var details = "No public proof was established.";
int? pending = null;
var verified = false;
try
{
    identity.Validate();
    var candidate = PackageProof.Read(File.ReadAllBytes(candidatePath), identity);
    using var client = new HttpClient
    {
        Timeout = TimeSpan.FromSeconds(30),
        MaxResponseContentBufferSize = 64 * 1024 * 1024,
    };
    using var pollingDeadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation.Token);
    pollingDeadline.CancelAfter(TimeSpan.FromMinutes(10));
    PublicResult result;
    try
    {
        result = await PublicPackage.PollAsync(client, identity, candidate, attempts: 12, TimeProvider.System,
            (delay, token) => Task.Delay(delay, token), pollingDeadline.Token);
    }
    catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
    {
        result = new PublicResult(PublicStatus.IndexingTimeout,
            "Public registry polling reached its ten-minute deadline.", -1);
    }

    pending = result.PendingResponses < 0 ? null : result.PendingResponses;
    details = result.Detail;
    outcome = result.Status.ToString();
    if (result.Status == PublicStatus.Verified)
    {
        // Public indexing alone is not sufficient. Restore the exact package using only the
        // public registry, compare its cached contents, then build/execute an external consumer.
        outcome = "Public package matched; consumer verification failed";
        Console.WriteLine(details);
        using var consumerDeadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation.Token);
        consumerDeadline.CancelAfter(TimeSpan.FromMinutes(10));
        await Consumer.RunAsync(Directory.GetCurrentDirectory(), identity, candidate, consumerDeadline.Token);
        outcome = Receipt.Summary(receipt);
        details += " Exact restore and public consumer passed.";
        verified = true;
    }
}
catch (OperationCanceledException)
{
    outcome = cancellation.IsCancellationRequested ? "Cancelled" : "Consumer verification timeout";
    details = "Read-only verification was interrupted.";
}
catch (Exception exception) when (exception is IOException or InvalidOperationException or UnauthorizedAccessException
    or InvalidDataException or System.Xml.XmlException or HttpRequestException)
{
    Console.Error.WriteLine(exception.Message);
}
finally
{
    var summary = $"""
        ### Public release verification
        - Public result: {outcome}
        - Details: {details}
        - Pending-indexing responses (404): {pending?.ToString() ?? "not counted"}
        - NuGet upload step: {Receipt.Step(pushOutcome)}
        - GitHub Packages mirror: {Receipt.Step(mirrorOutcome)}
        """;
    Console.WriteLine(summary);
    if (Environment.GetEnvironmentVariable("GITHUB_STEP_SUMMARY") is { Length: > 0 } summaryFile)
        File.AppendAllText(summaryFile, summary + Environment.NewLine);
}

// This command is read-only. Independent release jobs gate incomplete pushes and mirror failures.
return verified ? 0 : 1;

internal static class Receipt
{
    internal static string Summary(string receipt) => receipt switch
    {
        "created" => "Created and verified",
        "already-present" => "Already present and verified",
        _ => "Publicly verified; upload receipt inconclusive (do not claim a new upload)",
    };

    internal static string Step(string result) => result switch
    {
        "success" => "Success",
        "failure" => "Failed",
        "skipped" => "Skipped",
        "cancelled" => "Cancelled",
        "pending" => "Pending after public verification",
        _ => "Not confirmed",
    };
}
