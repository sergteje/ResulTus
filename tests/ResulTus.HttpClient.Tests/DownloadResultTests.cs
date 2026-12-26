// Copyright (c) ResulTus. All rights reserved.

using System.Net;
using System.Net.Http;
using System.Text;
using HttpCli = System.Net.Http.HttpClient;

namespace ResulTus.HttpClient.Tests;

/// <summary>Exercises bounded, single-send downloads and caller ownership.</summary>
public class DownloadResultTests
{
    /// <summary>Actual bytes, not a missing or inaccurate Content-Length, determine success.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData(2L)]
    [InlineData(4L)]
    [InlineData(99L)]
    public async Task Download_ExactLimit_ShouldPreserveBytesAndOwnership(long? reportedLength)
    {
        using var source = new TrackingStream([0, 1, 200, 255]);
        var content = new StreamingContent(source);
        content.Headers.ContentLength = reportedLength;
        var response = new TrackingResponse(HttpStatusCode.OK, content);
        using var handler = new StubHandler(response);
        using var client = new HttpCli(handler);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/download");
        using var destination = new MemoryStream();

        var result = await client.DownloadResultAsync(request, destination, 4, TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Deconstruct(out _, out var count, out _);
        count.Should().Be(4);
        destination.ToArray().Should().Equal(0, 1, 200, 255);
        destination.CanWrite.Should().BeTrue();
        response.DisposeCount.Should().Be(1);
        source.DisposeCount.Should().Be(1);
        handler.SendCount.Should().Be(1);
    }

    /// <summary>Overflow reads only the first excess byte and keeps the accepted destination prefix.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData(1L)]
    [InlineData(10L)]
    public async Task Download_OverLimit_ShouldNotWriteExcess(long? reportedLength)
    {
        using var source = new TrackingStream([1, 2, 3, 4, 5, 6, 7, 8]);
        var content = new StreamingContent(source);
        content.Headers.ContentLength = reportedLength;
        var response = new TrackingResponse(HttpStatusCode.OK, content);
        using var handler = new StubHandler(response);
        using var client = new HttpCli(handler);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/download");
        using var destination = new MemoryStream();

        var result = await client.DownloadResultAsync(request, destination, 4, TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.TryGetError(out var error).Should().BeTrue();
        error!.Kind.Should().Be(HttpClientFailureKind.InvalidResponse);
        error.Status.Should().Be(HttpStatusCode.OK);
        error.Exception.Should().BeOfType<InvalidDataException>();
        destination.ToArray().Should().Equal(1, 2, 3, 4);
        destination.CanWrite.Should().BeTrue();
        source.BytesRead.Should().Be(5);
        response.DisposeCount.Should().Be(1);
        source.DisposeCount.Should().Be(1);
        handler.SendCount.Should().Be(1);
    }

    /// <summary>A zero limit permits an empty body but rejects any nonempty body.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Download_ZeroLimit_ShouldOnlyAcceptEmpty(bool nonempty)
    {
        using var source = new TrackingStream(nonempty ? [42] : []);
        using var handler = new StubHandler(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamingContent(source) });
        using var client = new HttpCli(handler);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/download");
        using var destination = new MemoryStream();

        var result = await client.DownloadResultAsync(request, destination, 0, TestContext.Current.CancellationToken);

        result.IsSuccess.Should().Be(!nonempty);
        destination.Length.Should().Be(0);
        destination.CanWrite.Should().BeTrue();
        source.BytesRead.Should().Be(nonempty ? 1 : 0);
    }

    /// <summary>Non-success statuses continue to use existing bounded ProblemDetails mapping and never write the destination.</summary>
    [Theory]
    [InlineData(400)]
    [InlineData(503)]
    public async Task Download_StatusFailure_ShouldPreserveProblemDetails(int status)
    {
        var response = new TrackingResponse((HttpStatusCode)status, new StringContent(
            """{"title":"Rejected"}""", Encoding.UTF8, "application/problem+json"));
        using var handler = new StubHandler(response);
        using var client = new HttpCli(handler);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/download");
        using var destination = new MemoryStream();

        var result = await client.DownloadResultAsync(request, destination, 0, TestContext.Current.CancellationToken);

        result.TryGetError(out var error).Should().BeTrue();
        error!.Kind.Should().Be(HttpClientFailureKind.StatusError);
        error.Status.Should().Be((HttpStatusCode)status);
        error.ProblemDetails!.Title.Should().Be("Rejected");
        destination.Length.Should().Be(0);
        response.DisposeCount.Should().Be(1);
        handler.SendCount.Should().Be(1);
    }

    /// <summary>Body I/O failures use transport classification and preserve the already-written prefix.</summary>
    [Fact]
    public async Task Download_ReadFailure_ShouldMapTransport()
    {
        var exception = new IOException("broken body");
        using var source = new TrackingStream([1, 2, 3, 4], failAfterFirstRead: exception);
        var response = new TrackingResponse(HttpStatusCode.OK, new StreamingContent(source));
        using var handler = new StubHandler(response);
        using var client = new HttpCli(handler);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/download");
        using var destination = new MemoryStream();

        var result = await client.DownloadResultAsync(request, destination, 10, TestContext.Current.CancellationToken);

        result.TryGetError(out var error).Should().BeTrue();
        error!.Kind.Should().Be(HttpClientFailureKind.Transport);
        error.Exception!.InnerException.Should().BeSameAs(exception);
        destination.ToArray().Should().Equal(1, 2, 3, 4);
        destination.CanWrite.Should().BeTrue();
        response.DisposeCount.Should().Be(1);
        source.DisposeCount.Should().Be(1);
    }

    /// <summary>A timeout marked by the transport remains a timeout rather than caller cancellation.</summary>
    [Fact]
    public async Task Download_BodyTimeout_ShouldMapTimeout()
    {
        var timeout = new TaskCanceledException("elapsed", new TimeoutException());
        using var source = new TrackingStream([1], failAfterFirstRead: timeout);
        var response = new TrackingResponse(HttpStatusCode.OK, new StreamingContent(source));
        using var handler = new StubHandler(response);
        using var client = new HttpCli(handler);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/download");
        using var destination = new MemoryStream();

        var result = await client.DownloadResultAsync(request, destination, 10, TestContext.Current.CancellationToken);

        result.TryGetError(out var error).Should().BeTrue();
        error!.Kind.Should().Be(HttpClientFailureKind.Timeout);
        error.Exception.Should().BeSameAs(timeout);
        destination.ToArray().Should().Equal(1);
        response.DisposeCount.Should().Be(1);
    }

    /// <summary>Caller cancellation observed after a read is rethrown, and the response is disposed.</summary>
    [Fact]
    public async Task Download_CallerCancelsAfterHeaders_ShouldThrow()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var source = new TrackingStream([1, 2], afterFirstRead: cancellation.Cancel);
        var response = new TrackingResponse(HttpStatusCode.OK, new StreamingContent(source));
        using var handler = new StubHandler(response);
        using var client = new HttpCli(handler);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/download");
        using var destination = new MemoryStream();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.DownloadResultAsync(request, destination, 2, cancellation.Token));

        destination.Length.Should().Be(0);
        destination.CanWrite.Should().BeTrue();
        response.DisposeCount.Should().Be(1);
        source.DisposeCount.Should().Be(1);
        handler.SendCount.Should().Be(1);
    }

    /// <summary>Cancellation before sending and invalid limits never call the handler.</summary>
    [Fact]
    public async Task Download_InvalidArgumentsOrPreCancellation_ShouldNotSend()
    {
        using var response = new HttpResponseMessage(HttpStatusCode.OK);
        using var handler = new StubHandler(response);
        using var client = new HttpCli(handler);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/download");
        using var destination = new MemoryStream();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.DownloadResultAsync(request, destination, 2, cancellation.Token));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => client.DownloadResultAsync(request, destination, -1, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => client.DownloadResultAsync(request, destination, 2, TestContext.Current.CancellationToken, 0));
        handler.SendCount.Should().Be(0);
        destination.CanWrite.Should().BeTrue();
    }

    /// <summary>A large source uses repeated bounded reads and the independent long byte limit.</summary>
    [Fact]
    public async Task Download_LargeSource_ShouldReadInBoundedChunks()
    {
        var bytes = new byte[160 * 1024];
        bytes[^1] = 42;
        using var source = new TrackingStream(bytes);
        using var handler = new StubHandler(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamingContent(source) });
        using var client = new HttpCli(handler) { MaxResponseContentBufferSize = 1 };
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/download");
        using var destination = new MemoryStream();

        var result = await client.DownloadResultAsync(request, destination, long.MaxValue, TestContext.Current.CancellationToken);

        result.TryGetValue(out var length).Should().BeTrue();
        length.Should().Be(bytes.Length);
        destination.ToArray().Should().Equal(bytes);
        source.MaximumRequestedRead.Should().BeLessThanOrEqualTo(64 * 1024);
        handler.SendCount.Should().Be(1);
    }

    /// <summary>Destination failures propagate without reclassification and release the owned response.</summary>
    [Fact]
    public async Task Download_DestinationFailure_ShouldPropagate()
    {
        using var source = new TrackingStream([1, 2]);
        var response = new TrackingResponse(HttpStatusCode.OK, new StreamingContent(source));
        using var handler = new StubHandler(response);
        using var client = new HttpCli(handler);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/download");
        using var destination = new FailingDestination();

        await Assert.ThrowsAsync<IOException>(
            () => client.DownloadResultAsync(request, destination, 2, TestContext.Current.CancellationToken));

        response.DisposeCount.Should().Be(1);
        source.DisposeCount.Should().Be(1);
        destination.CanWrite.Should().BeTrue();
    }

    private sealed class FailingDestination : MemoryStream
    {
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
            => ValueTask.FromException(new IOException("destination failure"));
    }

    private sealed class StubHandler(HttpResponseMessage response) : HttpMessageHandler
    {
        public int SendCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            SendCount++;
            return Task.FromResult(response);
        }
    }

    private sealed class TrackingResponse : HttpResponseMessage
    {
        public TrackingResponse(HttpStatusCode status, HttpContent content) : base(status)
        {
            Content = content;
        }

        public int DisposeCount { get; private set; }

        protected override void Dispose(bool disposing)
        {
            DisposeCount++;
            base.Dispose(disposing);
        }
    }

    private sealed class StreamingContent(Stream source) : HttpContent
    {
        protected override Task<Stream> CreateContentReadStreamAsync() => Task.FromResult(source);

        protected override Task<Stream> CreateContentReadStreamAsync(CancellationToken cancellationToken)
            => Task.FromResult(source);

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
            => throw new InvalidOperationException("The response must not be buffered or serialized.");

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    private sealed class TrackingStream(byte[] bytes, Exception? failAfterFirstRead = null, Action? afterFirstRead = null)
        : MemoryStream(bytes, writable: false)
    {
        private bool _hasRead;

        public int BytesRead { get; private set; }

        public int MaximumRequestedRead { get; private set; }

        public int DisposeCount { get; private set; }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_hasRead && failAfterFirstRead is not null)
            {
                throw failAfterFirstRead;
            }

            MaximumRequestedRead = Math.Max(MaximumRequestedRead, buffer.Length);
            var read = await base.ReadAsync(buffer, cancellationToken);
            BytesRead += read;
            if (!_hasRead)
            {
                _hasRead = true;
                afterFirstRead?.Invoke();
            }

            return read;
        }

        protected override void Dispose(bool disposing)
        {
            DisposeCount++;
            base.Dispose(disposing);
        }
    }
}
