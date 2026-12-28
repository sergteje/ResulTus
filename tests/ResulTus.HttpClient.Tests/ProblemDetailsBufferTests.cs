// Copyright (c) ResulTus. All rights reserved.

using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using HttpCli = System.Net.Http.HttpClient;

namespace ResulTus.HttpClient.Tests;

/// <summary>
/// Exercises the problem-body budget through caller-owned conversions and owned typed sends,
/// including content that only implements serialization to a destination stream.
/// </summary>
public class ProblemDetailsBufferTests
{
    private const int Budget = 64;
    private const int DefaultBudget = 1024 * 1024;
    private static readonly string[] Routes = ["raw", "options", "metadata", "send-options", "send-metadata"];

    /// <summary>
    /// GIVEN valid problem JSON below, at or above the limit, including absent and dishonest lengths
    /// WHEN every conversion/send route reads it
    /// THEN accepted lengths parse, rejected lengths keep the actual status, and ownership is respected.
    /// </summary>
    [Theory]
    [InlineData(63, -1, true, 63)]
    [InlineData(64, -1, true, 64)]
    [InlineData(65, -1, false, 65)]
    [InlineData(63, 63, true, 63)]
    [InlineData(64, 64, true, 64)]
    [InlineData(65, 65, false, 0)]
    [InlineData(65, 1, false, 65)]
    [InlineData(63, 65, false, 0)]
    [InlineData(63, 64, true, 63)]
    public async Task ProblemBodies_ShouldEnforceTheBudget(int length, int advertisedLength, bool parsed, int read)
    {
        foreach (var route in Routes)
        {
            var content = new CountingContent(ProblemBody(length), advertisedLength);
            var response = new TrackingResponse(content);
            try
            {
                var error = await ConvertAsync(route, response, Budget, TestContext.Current.CancellationToken);

                error.Kind.Should().Be(HttpClientFailureKind.StatusError);
                error.Status.Should().Be(HttpStatusCode.Conflict);
                if (parsed)
                {
                    error.ProblemDetails!.Extensions!["extra"].GetProperty("value").GetString().Should().NotBeNull();
                    error.Exception.Should().BeNull();
                }
                else
                {
                    AssertOversize(error);
                }

                content.BytesRead.Should().Be(read);
                AssertOwnership(route, response, content);
            }
            finally
            {
                if (response.DisposeCount == 0)
                {
                    response.Dispose();
                }
            }

            response.DisposeCount.Should().Be(1);
            content.DisposeCount.Should().Be(1);
            content.StreamDisposeCount.Should().Be(1);
        }
    }

    /// <summary>
    /// GIVEN an oversized, unknown-length nested extension from a serialization-only content
    /// WHEN the default path reads it
    /// THEN the adapter stops within one copy chunk of the default limit rather than buffering it all.
    /// </summary>
    [Theory]
    [InlineData("raw")]
    [InlineData("options")]
    [InlineData("metadata")]
    [InlineData("send-options")]
    [InlineData("send-metadata")]
    public async Task DefaultBudget_ShouldRejectLargeNestedBodyWithoutFullBuffering(string route)
    {
        const int chunkSize = 16384;
        var body = ProblemBody(DefaultBudget * 2);
        var content = new CountingContent(body, chunkSize: chunkSize);
        var response = new TrackingResponse(content);
        try
        {
            var error = await ConvertAsync(route, response, null, TestContext.Current.CancellationToken);

            AssertOversize(error);
            content.BytesRead.Should().BeGreaterThan(DefaultBudget);
            content.BytesRead.Should().BeLessThanOrEqualTo(DefaultBudget + chunkSize);
            content.BytesRead.Should().BeLessThan(body.Length);
            AssertOwnership(route, response, content);
        }
        finally
        {
            if (response.DisposeCount == 0)
            {
                response.Dispose();
            }
        }
    }

    /// <summary>
    /// GIVEN a BCL StreamContent with a large, unknown-length stream and an inaccurate small header
    /// WHEN a typed send handles it
    /// THEN the network-like streaming path stops reading long before the full document.
    /// </summary>
    [Fact]
    public async Task TypedSend_ShouldBoundStreamingContentDespiteUnderstatedLength()
    {
        var stream = new CountingReadStream(ProblemBody(DefaultBudget * 2));
        using var content = new StreamContent(stream)
        {
            Headers = { ContentType = new MediaTypeHeaderValue("application/problem+json"), ContentLength = 1 },
        };
        using var response = new HttpResponseMessage(HttpStatusCode.Conflict) { Content = content };
        using var client = new HttpCli(new StubHandler(() => response));
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");

        var error = GetFailure(await client.SendResultAsync(
            request, TestJsonContext.Default.TestPayload, TestContext.Current.CancellationToken, Budget));

        AssertOversize(error);
        stream.BytesRead.Should().BeGreaterThan(Budget).And.BeLessThan(DefaultBudget);
    }

    /// <summary>
    /// GIVEN an incomplete JSON document that advertises a longer length still inside the budget
    /// WHEN parsed
    /// THEN early EOF is malformed, not an oversize error.
    /// </summary>
    [Fact]
    public async Task EarlyEof_ShouldPreserveTheParsingException()
    {
        using var content = new CountingContent(Encoding.UTF8.GetBytes("""{"title":"""), advertisedLength: Budget);
        using var response = new TrackingResponse(content);
        var error = await ConvertAsync("raw", response, Budget, TestContext.Current.CancellationToken);

        error.Kind.Should().Be(HttpClientFailureKind.StatusError);
        error.Status.Should().Be(HttpStatusCode.Conflict);
        error.ProblemDetails.Should().BeNull();
        error.Exception.Should().BeAssignableTo<JsonException>();
        error.Exception!.Message.Should().NotBe("The problem details body exceeds the configured byte limit.");
    }

    /// <summary>
    /// GIVEN a large non-problem error body
    /// WHEN a typed send or direct conversion handles it
    /// THEN it is a status-only failure without reading the body.
    /// </summary>
    [Theory]
    [InlineData("raw")]
    [InlineData("options")]
    [InlineData("metadata")]
    [InlineData("send-options")]
    [InlineData("send-metadata")]
    public async Task NonProblemBody_ShouldNotBeRead(string route)
    {
        var content = new CountingContent(ProblemBody(128), advertisedLength: 128)
        {
            Headers = { ContentType = new MediaTypeHeaderValue("application/json") },
        };
        var response = new TrackingResponse(content);
        try
        {
            var error = await ConvertAsync(route, response, Budget, TestContext.Current.CancellationToken);
            error.Status.Should().Be(HttpStatusCode.Conflict);
            error.ProblemDetails.Should().BeNull();
            error.Exception.Should().BeNull();
            content.BytesRead.Should().Be(0);
            AssertOwnership(route, response, content);
        }
        finally
        {
            if (response.DisposeCount == 0)
            {
                response.Dispose();
            }
        }
    }

    /// <summary>
    /// GIVEN an invalid budget even for a normal response
    /// WHEN each configurable route is called
    /// THEN its configuration is rejected before sending or reading.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    public async Task InvalidBudget_ShouldFailBeforeAnyReadOrSend(int budget)
    {
        var token = TestContext.Current.CancellationToken;
        using var content = new CountingContent(ProblemBody(64));
        using var response = new TrackingResponse(content);
        using var client = new HttpCli(new StubHandler(() => throw new InvalidOperationException("The request must not be sent.")));
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>("maximumProblemDetailsBytes",
            () => response.ToResultAsync(token, budget));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>("maximumProblemDetailsBytes",
            () => response.ToResultAsync<TestPayload>(new JsonSerializerOptions(), token, budget));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>("maximumProblemDetailsBytes",
            () => response.ToResultAsync(TestJsonContext.Default.TestPayload, token, budget));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>("maximumProblemDetailsBytes",
            () => client.SendResultAsync<TestPayload>(request, new JsonSerializerOptions(), token, budget));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>("maximumProblemDetailsBytes",
            () => client.SendResultAsync(request, TestJsonContext.Default.TestPayload, token, budget));

        content.BytesRead.Should().Be(0);
    }

    /// <summary>
    /// GIVEN overlapping calls sharing a client and using different budgets
    /// WHEN they read the same-sized body
    /// THEN the smaller limit rejects and the larger limit succeeds independently.
    /// </summary>
    [Fact]
    public async Task ConcurrentTypedSends_ShouldKeepBudgetsIndependent()
    {
        using var client = new HttpCli(new StubHandler(() => new TrackingResponse(new CountingContent(ProblemBody(96)))));
        using var first = new HttpRequestMessage(HttpMethod.Get, "https://example.test/1");
        using var second = new HttpRequestMessage(HttpMethod.Get, "https://example.test/2");
        var token = TestContext.Current.CancellationToken;
        var results = await Task.WhenAll(
            client.SendResultAsync(first, TestJsonContext.Default.TestPayload, token, 64),
            client.SendResultAsync<TestPayload>(second, new JsonSerializerOptions(), token, 128));

        AssertOversize(GetFailure(results[0]));
        GetFailure(results[1]).ProblemDetails.Should().NotBeNull();
    }

    /// <summary>
    /// GIVEN a caller cancellation during serialization of a problem body
    /// WHEN every route is exercised
    /// THEN cancellation propagates unchanged and only owned responses are disposed.
    /// </summary>
    [Theory]
    [InlineData("raw")]
    [InlineData("options")]
    [InlineData("metadata")]
    [InlineData("send-options")]
    [InlineData("send-metadata")]
    public async Task CancellationMidRead_ShouldPropagateAndRespectOwnership(string route)
    {
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var content = new CountingContent(ProblemBody(64), onRead: count =>
        {
            if (count >= 32)
            {
                cancel.Cancel();
            }
        });
        var response = new TrackingResponse(content);
        try
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ConvertAsync(route, response, Budget, cancel.Token));
            content.BytesRead.Should().Be(32);
            AssertOwnership(route, response, content);
        }
        finally
        {
            if (response.DisposeCount == 0)
            {
                response.Dispose();
            }
        }
    }

    /// <summary>
    /// GIVEN an owned typed response that stops progressing after its headers
    /// WHEN the client timeout elapses while reading either a success or a problem
    /// THEN the operation returns a timeout and disposes the owned response.
    /// </summary>
    [Theory]
    [InlineData(HttpStatusCode.OK, true)]
    [InlineData(HttpStatusCode.Conflict, false)]
    public async Task TypedSend_ShouldKeepTheClientTimeoutDuringBodyRead(HttpStatusCode status, bool useMetadata)
    {
        var stream = new WaitingReadStream();
        using var content = new StreamContent(stream)
        {
            Headers = { ContentType = new MediaTypeHeaderValue("application/problem+json") },
        };
        using var response = new TrackingResponse(content, status);
        using var client = new HttpCli(new StubHandler(() => response)) { Timeout = TimeSpan.FromMilliseconds(500) };
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");
        var token = TestContext.Current.CancellationToken;

        var result = useMetadata
            ? await client.SendResultAsync(request, TestJsonContext.Default.TestPayload, token)
            : await client.SendResultAsync<TestPayload>(request, new JsonSerializerOptions(), token);

        stream.ReadStarted.Should().BeTrue();
        var error = GetFailure(result);
        error.Kind.Should().Be(HttpClientFailureKind.Timeout);
        error.Exception.Should().BeAssignableTo<OperationCanceledException>();
        error.Exception!.InnerException.Should().BeAssignableTo<TimeoutException>();
        response.DisposeCount.Should().Be(1);
        stream.Disposed.Should().BeTrue();
    }

    /// <summary>
    /// GIVEN a transport I/O failure during an owned typed body read
    /// WHEN the body is deserialized or parsed
    /// THEN the failure maps to transport and the response is disposed.
    /// </summary>
    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.Conflict)]
    public async Task TypedSend_ShouldMapBodyIoFailureToTransport(HttpStatusCode status)
    {
        var stream = new FailedReadStream();
        using var response = new TrackingResponse(new StreamContent(stream)
        {
            Headers = { ContentType = new MediaTypeHeaderValue("application/problem+json") },
        }, status);
        using var client = new HttpCli(new StubHandler(() => response));
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");

        var error = GetFailure(await client.SendResultAsync(
            request, TestJsonContext.Default.TestPayload, TestContext.Current.CancellationToken));

        error.Kind.Should().Be(HttpClientFailureKind.Transport);
        error.Exception.Should().BeOfType<HttpRequestException>();
        error.Exception!.InnerException.Should().BeOfType<IOException>();
        response.DisposeCount.Should().Be(1);
        stream.Disposed.Should().BeTrue();
    }

    /// <summary>
    /// GIVEN a small ProblemDetails budget and a larger successful JSON value
    /// WHEN either typed send route runs
    /// THEN the budget does not limit success deserialization.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ProblemBudget_ShouldNotLimitSuccessfulBody(bool useMetadata)
    {
        using var response = new TrackingResponse(new StringContent(
            """{"Name":"widget","Count":42}""", Encoding.UTF8, "application/json"), HttpStatusCode.OK);
        using var client = new HttpCli(new StubHandler(() => response));
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");
        var token = TestContext.Current.CancellationToken;

        var result = useMetadata
            ? await client.SendResultAsync(request, TestJsonContext.Default.TestPayload, token, 1)
            : await client.SendResultAsync<TestPayload>(request, new JsonSerializerOptions(), token, 1);

        result.TryGetValue(out var value).Should().BeTrue();
        value!.Name.Should().Be("widget");
        value.Count.Should().Be(42);
        response.DisposeCount.Should().Be(1);
    }

    /// <summary>
    /// GIVEN a client that explicitly caps buffered success bodies
    /// WHEN either typed send route receives a larger success
    /// THEN the existing transport size protection is not bypassed by headers-only completion.
    /// </summary>
    [Theory]
    [InlineData(true, -1)]
    [InlineData(true, 128)]
    [InlineData(false, -1)]
    [InlineData(false, 128)]
    public async Task TypedSend_ShouldPreserveTheClientSuccessBufferLimit(bool useMetadata, int advertisedLength)
    {
        using var content = new CountingContent(ProblemBody(128), advertisedLength)
        {
            Headers = { ContentType = new MediaTypeHeaderValue("application/json") },
        };
        using var response = new TrackingResponse(content, HttpStatusCode.OK);
        using var client = new HttpCli(new StubHandler(() => response)) { MaxResponseContentBufferSize = 64 };
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");

        var result = useMetadata
            ? await client.SendResultAsync(request, TestJsonContext.Default.TestPayload, TestContext.Current.CancellationToken)
            : await client.SendResultAsync<TestPayload>(request, new JsonSerializerOptions(), TestContext.Current.CancellationToken);

        var error = GetFailure(result);
        error.Kind.Should().Be(HttpClientFailureKind.Transport);
        error.Exception.Should().BeOfType<HttpRequestException>();
        content.BytesRead.Should().Be(advertisedLength < 0 ? 80 : 0);
        response.DisposeCount.Should().Be(1);
    }

    /// <summary>
    /// GIVEN a successful JSON body exactly matching the client's cap
    /// WHEN either typed send route reads it with known or unknown Content-Length
    /// THEN the value is deserialized and the response is disposed.
    /// </summary>
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task TypedSend_ShouldAcceptSuccessBodyAtExactClientLimit(bool useMetadata, bool knownLength)
    {
        var body = Encoding.UTF8.GetBytes("""{"Name":"widget","Count":42}""");
        using var content = new CountingContent(body, knownLength ? body.Length : -1)
        {
            Headers = { ContentType = new MediaTypeHeaderValue("application/json") },
        };
        using var response = new TrackingResponse(content, HttpStatusCode.OK);
        using var client = new HttpCli(new StubHandler(() => response)) { MaxResponseContentBufferSize = body.Length };
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");

        var result = useMetadata
            ? await client.SendResultAsync(request, TestJsonContext.Default.TestPayload, TestContext.Current.CancellationToken)
            : await client.SendResultAsync<TestPayload>(request, new JsonSerializerOptions(), TestContext.Current.CancellationToken);

        result.TryGetValue(out var value).Should().BeTrue();
        value!.Name.Should().Be("widget");
        value.Count.Should().Be(42);
        content.BytesRead.Should().Be(body.Length);
        response.DisposeCount.Should().Be(1);
    }

    /// <summary>
    /// GIVEN a typed send with an explicit larger problem budget and a smaller client buffer cap
    /// WHEN a problem exceeds the stricter cap
    /// THEN the existing client safety bound is honored and the actual status is retained.
    /// </summary>
    [Fact]
    public async Task TypedSend_ShouldRespectTheStricterClientCapOnProblemBodies()
    {
        using var content = new CountingContent(ProblemBody(128));
        using var response = new TrackingResponse(content);
        using var client = new HttpCli(new StubHandler(() => response)) { MaxResponseContentBufferSize = 64 };
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");

        var error = GetFailure(await client.SendResultAsync(
            request, TestJsonContext.Default.TestPayload, TestContext.Current.CancellationToken, 128));

        AssertOversize(error);
        content.BytesRead.Should().Be(80);
        response.DisposeCount.Should().Be(1);
    }

    /// <summary>
    /// GIVEN a raw send
    /// WHEN a large problem response arrives
    /// THEN the raw buffered send still transfers the caller-owned response without converting it.
    /// </summary>
    [Fact]
    public async Task RawSend_ShouldRetainBufferedResponseOwnership()
    {
        using var content = new CountingContent(ProblemBody(256));
        using var response = new TrackingResponse(content);
        using var client = new HttpCli(new StubHandler(() => response));
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");

        var result = await client.SendResultAsync(request, TestContext.Current.CancellationToken);

        result.TryGetValue(out var value).Should().BeTrue();
        value.Should().BeSameAs(response);
        response.DisposeCount.Should().Be(0);
        content.BytesRead.Should().Be(256);
    }

    private static byte[] ProblemBody(int length)
    {
        const string prefix = "{\"extra\":{\"value\":\"";
        const string suffix = "\"}}";
        return Encoding.UTF8.GetBytes(prefix + new string('x', length - prefix.Length - suffix.Length) + suffix);
    }

    private static HttpClientError GetFailure<T>(Result<T, HttpClientError> result)
    {
        result.TryGetError(out var error).Should().BeTrue();
        return error!;
    }

    private static void AssertOversize(HttpClientError error)
    {
        error.Kind.Should().Be(HttpClientFailureKind.StatusError);
        error.Status.Should().Be(HttpStatusCode.Conflict);
        error.ProblemDetails.Should().BeNull();
        error.Exception.Should().BeOfType<JsonException>();
        error.Exception!.Message.Should().Be("The problem details body exceeds the configured byte limit.");
    }

    private static void AssertOwnership(string route, TrackingResponse response, CountingContent content)
    {
        var expected = route.StartsWith("send-", StringComparison.Ordinal) ? 1 : 0;
        response.DisposeCount.Should().Be(expected);
        content.DisposeCount.Should().Be(expected);
        content.StreamDisposeCount.Should().Be(expected);
    }

    private static async Task<HttpClientError> ConvertAsync(
        string route, TrackingResponse response, int? budget, CancellationToken token)
    {
        if (route is "raw")
        {
            return GetFailure(budget is { } rawLimit
                ? await response.ToResultAsync(token, rawLimit)
                : await response.ToResultAsync(token));
        }

        if (route is "options")
        {
            return GetFailure(budget is { } optionsLimit
                ? await response.ToResultAsync<TestPayload>(new JsonSerializerOptions(), token, optionsLimit)
                : await response.ToResultAsync<TestPayload>(new JsonSerializerOptions(), token));
        }

        if (route is "metadata")
        {
            return GetFailure(budget is { } metadataLimit
                ? await response.ToResultAsync(TestJsonContext.Default.TestPayload, token, metadataLimit)
                : await response.ToResultAsync(TestJsonContext.Default.TestPayload, token));
        }

        using var client = new HttpCli(new StubHandler(() => response)) { Timeout = Timeout.InfiniteTimeSpan };
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");
        return route switch
        {
            "send-options" => GetFailure(budget is { } sendOptionsLimit
                ? await client.SendResultAsync<TestPayload>(request, new JsonSerializerOptions(), token, sendOptionsLimit)
                : await client.SendResultAsync<TestPayload>(request, new JsonSerializerOptions(), token)),
            "send-metadata" => GetFailure(budget is { } sendMetadataLimit
                ? await client.SendResultAsync(request, TestJsonContext.Default.TestPayload, token, sendMetadataLimit)
                : await client.SendResultAsync(request, TestJsonContext.Default.TestPayload, token)),
            _ => throw new ArgumentOutOfRangeException(nameof(route)),
        };
    }

    private sealed class StubHandler(Func<HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(respond());
    }

    private sealed class TrackingResponse : HttpResponseMessage
    {
        public TrackingResponse(HttpContent content, HttpStatusCode status = HttpStatusCode.Conflict) : base(status)
            => Content = content;

        public int DisposeCount { get; private set; }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeCount++;
            }

            base.Dispose(disposing);
        }
    }

    private sealed class CountingContent : HttpContent
    {
        private readonly CountingReadStream _source;
        private readonly int _chunkSize;

        public CountingContent(byte[] body, int advertisedLength = -1, int chunkSize = 16, Action<int>? onRead = null)
        {
            _source = new CountingReadStream(body, onRead);
            _chunkSize = chunkSize;
            Headers.ContentType = new MediaTypeHeaderValue("application/problem+json");
            if (advertisedLength >= 0)
            {
                Headers.ContentLength = advertisedLength;
            }
        }

        public int BytesRead => _source.BytesRead;
        public int StreamDisposeCount => _source.DisposeCount;
        public int DisposeCount { get; private set; }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
            => SerializeToStreamAsync(stream, context, CancellationToken.None);

        protected override async Task SerializeToStreamAsync(
            Stream stream, TransportContext? context, CancellationToken cancellationToken)
        {
            await Task.Yield();
            var buffer = new byte[_chunkSize];
            int read;
            while ((read = await _source.ReadAsync(buffer.AsMemory(), cancellationToken)) != 0)
            {
                await stream.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            }
        }

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeCount++;
                _source.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    private abstract class ReadOnlyStream : Stream
    {
        public int DisposeCount { get; private set; }
        public bool Disposed => DisposeCount != 0;
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override int Read(byte[] buffer, int offset, int count)
            => ReadAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeCount++;
            }

            base.Dispose(disposing);
        }
    }

    private sealed class CountingReadStream(byte[] body, Action<int>? onRead = null) : ReadOnlyStream
    {
        public int BytesRead { get; private set; }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = Math.Min(buffer.Length, body.Length - BytesRead);
            body.AsMemory(BytesRead, count).CopyTo(buffer);
            BytesRead += count;
            onRead?.Invoke(BytesRead);
            return ValueTask.FromResult(count);
        }
    }

    private sealed class WaitingReadStream : ReadOnlyStream
    {
        public bool ReadStarted { get; private set; }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            ReadStarted = true;
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return 0;
        }
    }

    private sealed class FailedReadStream : ReadOnlyStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            => throw new IOException("Synthetic transport failure.");
    }

    /// <summary>Invalid Unicode in names or text must not replace the status with an exception.</summary>
    [Theory]
    [InlineData("raw")]
    [InlineData("options")]
    [InlineData("metadata")]
    [InlineData("send-options")]
    [InlineData("send-metadata")]
    public async Task InvalidUnicode_ShouldRetainStatus(string route)
    {
        foreach (var body in new[]
        {
            """{"title":"\uD800"}""",
            """{"\uDC00":"value"}""",
            """{"errors":{"field":["\uD800"]}}""",
            """{"extra":[{"\uDC00":"value"}]}""",
            """{"extra":[[{"value":"\uDC00"}]]}""",
        })
        {
            using var response = new TrackingResponse(
                new StringContent(body, Encoding.UTF8, "application/problem+json"),
                HttpStatusCode.UnprocessableEntity);
            var error = await ConvertAsync(route, response, null, TestContext.Current.CancellationToken);
            error.Kind.Should().Be(HttpClientFailureKind.StatusError);
            error.Status.Should().Be(HttpStatusCode.UnprocessableEntity);
            error.ProblemDetails.Should().BeNull();
            error.Exception.Should().BeOfType<JsonException>();
        }
    }

    /// <summary>Valid nested Unicode must remain available, including escaped property names and pairs.</summary>
    [Theory]
    [InlineData("raw")]
    [InlineData("options")]
    [InlineData("metadata")]
    [InlineData("send-options")]
    [InlineData("send-metadata")]
    public async Task ValidNestedUnicode_ShouldRetainValues(string route)
    {
        using var response = new TrackingResponse(
            new StringContent(
                """{"extra":[{"\uD83D\uDE00":"\uD83D\uDE03","x":"\u00E9"}]}""",
                Encoding.UTF8, "application/problem+json"),
            HttpStatusCode.UnprocessableEntity);
        var error = await ConvertAsync(route, response, null, TestContext.Current.CancellationToken);

        error.Kind.Should().Be(HttpClientFailureKind.StatusError);
        error.Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        error.Exception.Should().BeNull();
        var nested = error.ProblemDetails!.Extensions!["extra"][0];
        nested.GetProperty("😀").GetString().Should().Be("😃");
        nested.GetProperty("x").GetString().Should().Be("é");
    }
}
