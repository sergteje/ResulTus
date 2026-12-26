// Copyright (c) ResulTus. All rights reserved.

using System.Net;
using System.Text;
using ResulTus.HttpClient;

using var response = new HttpResponseMessage(HttpStatusCode.Conflict)
{
    Content = new StringContent("{\"title\":\"Conflict\",\"status\":409}", Encoding.UTF8, "application/problem+json"),
};
var result = await response.ToResultAsync();
if (!result.Match(_ => false, error => error.Kind == HttpClientFailureKind.StatusError && error.Status == HttpStatusCode.Conflict))
    throw new InvalidOperationException("HTTP error mapping failed.");

using var client = new HttpClient(new DownloadHandler());
using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/download");
using var destination = new MemoryStream();
var download = await client.DownloadResultAsync(request, destination, 3);
if (!download.TryGetValue(out var count) || count != 3 || !destination.ToArray().SequenceEqual(new byte[] { 1, 2, 3 }))
    throw new InvalidOperationException("Download failed.");

sealed class DownloadHandler : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new MemoryStream(new byte[] { 1, 2, 3 })),
        });
}
