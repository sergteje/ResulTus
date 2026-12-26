// Copyright (c) ResulTus. All rights reserved.

using System.Buffers;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using HttpCli = System.Net.Http.HttpClient;

namespace ResulTus.HttpClient;

/// <summary>
/// Sends an <see cref="System.Net.Http.HttpRequestMessage"/> through a caller-owned
/// <see cref="System.Net.Http.HttpClient"/> and returns a <c>Result</c>, capturing transport and timeout
/// failures without throwing for them.
/// </summary>
/// <remarks>
/// <para>
/// The send layer is distinct from the response-conversion layer
/// (<see cref="HttpResponseMessageResultExtensions"/>). <c>SendResultAsync</c> sends the request and maps
/// only transport-level failures: an <see cref="System.Net.Http.HttpRequestException"/> becomes an
/// <see cref="HttpClientFailureKind.Transport"/> failure and a client timeout becomes an
/// <see cref="HttpClientFailureKind.Timeout"/> failure. HTTP status and body handling (a non-2xx response,
/// ProblemDetails parsing, malformed JSON) remain the response conversion's job; the typed overloads
/// delegate to it after the send.
/// </para>
/// <para>
/// Ownership: the caller owns and disposes both the <see cref="System.Net.Http.HttpClient"/> and the
/// <see cref="System.Net.Http.HttpRequestMessage"/>; neither is created, disposed or replaced here. The raw
/// overload returns the response to the caller for inspection and disposal, while the typed overloads
/// dispose the response they receive after consuming it. The request is never disposed and the operation
/// is never retried. The download overload also owns the response, but never owns its destination.
/// </para>
/// <para>
/// Cancellation is control flow, not an HTTP failure: a cancelled caller token surfaces as
/// <see cref="System.OperationCanceledException"/> and is never converted into an
/// <see cref="HttpClientError"/>. A client timeout is distinguished from caller cancellation by the
/// <see cref="System.TimeoutException"/> nested in the
/// <see cref="System.Threading.Tasks.TaskCanceledException"/> when <c>HttpClient.Timeout</c> elapses.
/// For typed sends a linked deadline also covers response body reads after the headers arrive;
/// caller cancellation takes precedence and is rethrown instead.
/// </para>
/// </remarks>
public static class HttpClientSendResultExtensions
{
    /// <summary>
    /// Sends <paramref name="request"/> through <paramref name="client"/> and returns the raw
    /// <see cref="System.Net.Http.HttpResponseMessage"/> on success.
    /// </summary>
    /// <param name="client">The caller-owned <see cref="System.Net.Http.HttpClient"/> to send with. It is never disposed.</param>
    /// <param name="request">The caller-owned <see cref="System.Net.Http.HttpRequestMessage"/> to send. It is never disposed.</param>
    /// <param name="cancellationToken">A token that cancels the send.</param>
    /// <returns>
    /// A success holding the received <see cref="System.Net.Http.HttpResponseMessage"/> — regardless of its
    /// HTTP status, which the response conversion interprets — or an <see cref="HttpClientError"/> failure:
    /// <see cref="HttpClientFailureKind.Transport"/> for an <see cref="System.Net.Http.HttpRequestException"/>,
    /// or <see cref="HttpClientFailureKind.Timeout"/> when the client timed out.
    /// </returns>
    /// <remarks>
    /// The returned response is caller-owned on success: the caller inspects and disposes it. This overload
    /// disposes nothing.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="client"/> or <paramref name="request"/> is <c>null</c>.</exception>
    /// <exception cref="OperationCanceledException">The <paramref name="cancellationToken"/> was cancelled.</exception>
    public static Task<Result<HttpResponseMessage, HttpClientError>> SendResultAsync(
        this HttpCli client,
        HttpRequestMessage request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(request);

        return SendCoreAsync(client, request, cancellationToken);
    }

    /// <summary>
    /// Sends <paramref name="request"/> through <paramref name="client"/> and converts the received response
    /// into a <c>Result&lt;TSuccess, HttpClientError&gt;</c> using source-generated metadata for the value type.
    /// </summary>
    /// <typeparam name="TSuccess">The type to deserialize a successful (2xx) JSON body into.</typeparam>
    /// <param name="client">The caller-owned <see cref="System.Net.Http.HttpClient"/> to send with. It is never disposed.</param>
    /// <param name="request">The caller-owned <see cref="System.Net.Http.HttpRequestMessage"/> to send. It is never disposed.</param>
    /// <param name="jsonTypeInfo">
    /// The <see cref="JsonTypeInfo{T}"/> metadata for <typeparamref name="TSuccess"/> emitted by a
    /// source-generated <c>JsonSerializerContext</c> declaring <c>[JsonSerializable(typeof(TSuccess))]</c>.
    /// This is the Native AOT route.
    /// </param>
    /// <param name="cancellationToken">A token that cancels the send and the body read.</param>
    /// <returns>
    /// A success holding the deserialized value for a 2xx response, or an <see cref="HttpClientError"/>
    /// failure: <see cref="HttpClientFailureKind.Transport"/> for an
    /// <see cref="System.Net.Http.HttpRequestException"/>, <see cref="HttpClientFailureKind.Timeout"/> when the
    /// client timed out, or the response conversion's error for a non-2xx status or a malformed body.
    /// </returns>
    /// <remarks>The received response is disposed exactly once, after it has been consumed.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="client"/>, <paramref name="request"/> or <paramref name="jsonTypeInfo"/> is <c>null</c>.</exception>
    /// <exception cref="OperationCanceledException">The <paramref name="cancellationToken"/> was cancelled.</exception>
    public static Task<Result<TSuccess, HttpClientError>> SendResultAsync<TSuccess>(
        this HttpCli client,
        HttpRequestMessage request,
        JsonTypeInfo<TSuccess> jsonTypeInfo,
        CancellationToken cancellationToken = default)
        => client.SendResultAsync<TSuccess>(request, jsonTypeInfo, cancellationToken,
            HttpResponseMessageResultExtensions.DefaultMaximumProblemDetailsBytes);

    /// <summary>
    /// Sends and converts a response using an explicit per-call ProblemDetails byte budget.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the successful JSON value.</typeparam>
    /// <param name="client">The caller-owned HTTP client. It is never disposed.</param>
    /// <param name="request">The caller-owned request. It is never disposed.</param>
    /// <param name="jsonTypeInfo">Source-generated metadata (the Native AOT route).</param>
    /// <param name="cancellationToken">A token that cancels sending and reading.</param>
    /// <param name="maximumProblemDetailsBytes">The bytes accepted in a problem body; positive and at most <see cref="Array.MaxLength"/>.</param>
    /// <returns>The typed result, including transport, timeout and status failures.</returns>
    /// <remarks>The received response is disposed exactly once.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="client"/>, <paramref name="request"/> or <paramref name="jsonTypeInfo"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maximumProblemDetailsBytes"/> is outside the supported range.</exception>
    /// <exception cref="OperationCanceledException">The caller cancelled the operation.</exception>
    public static async Task<Result<TSuccess, HttpClientError>> SendResultAsync<TSuccess>(
        this HttpCli client,
        HttpRequestMessage request,
        JsonTypeInfo<TSuccess> jsonTypeInfo,
        CancellationToken cancellationToken,
        int maximumProblemDetailsBytes)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);
        HttpResponseMessageResultExtensions.ValidateProblemDetailsLimit(maximumProblemDetailsBytes);
        return await SendTypedAsync<TSuccess>(client, request, jsonTypeInfo, null, cancellationToken, maximumProblemDetailsBytes)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Sends <paramref name="request"/> through <paramref name="client"/> and converts the received response
    /// into a <c>Result&lt;TSuccess, HttpClientError&gt;</c> using the supplied
    /// <see cref="JsonSerializerOptions"/>.
    /// </summary>
    /// <typeparam name="TSuccess">The type to deserialize a successful (2xx) JSON body into.</typeparam>
    /// <param name="client">The caller-owned <see cref="System.Net.Http.HttpClient"/> to send with. It is never disposed.</param>
    /// <param name="request">The caller-owned <see cref="System.Net.Http.HttpRequestMessage"/> to send. It is never disposed.</param>
    /// <param name="options">The <see cref="JsonSerializerOptions"/> used to deserialize the body.</param>
    /// <param name="cancellationToken">A token that cancels the send and the body read.</param>
    /// <returns>
    /// A success holding the deserialized value for a 2xx response, or an <see cref="HttpClientError"/>
    /// failure: <see cref="HttpClientFailureKind.Transport"/> for an
    /// <see cref="System.Net.Http.HttpRequestException"/>, <see cref="HttpClientFailureKind.Timeout"/> when the
    /// client timed out, or the response conversion's error for a non-2xx status or a malformed body.
    /// </returns>
    /// <remarks>
    /// This is the reflection-based convenience path: the converter for <typeparamref name="TSuccess"/>
    /// is resolved from <paramref name="options"/>, which requires dynamic and unreferenced code. Native
    /// AOT callers should use the <see cref="JsonTypeInfo{T}"/> overload instead. The received response is
    /// disposed exactly once, after it has been consumed.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="client"/>, <paramref name="request"/> or <paramref name="options"/> is <c>null</c>.</exception>
    /// <exception cref="OperationCanceledException">The <paramref name="cancellationToken"/> was cancelled.</exception>
    public static Task<Result<TSuccess, HttpClientError>> SendResultAsync<TSuccess>(
        this HttpCli client,
        HttpRequestMessage request,
        JsonSerializerOptions options,
        CancellationToken cancellationToken = default)
        => client.SendResultAsync<TSuccess>(request, options, cancellationToken,
            HttpResponseMessageResultExtensions.DefaultMaximumProblemDetailsBytes);

    /// <summary>
    /// Sends and converts a response using an explicit per-call ProblemDetails byte budget.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the successful JSON value.</typeparam>
    /// <param name="client">The caller-owned HTTP client. It is never disposed.</param>
    /// <param name="request">The caller-owned request. It is never disposed.</param>
    /// <param name="options">Serializer options (the reflection-based route).</param>
    /// <param name="cancellationToken">A token that cancels sending and reading.</param>
    /// <param name="maximumProblemDetailsBytes">The bytes accepted in a problem body; positive and at most <see cref="Array.MaxLength"/>.</param>
    /// <returns>The typed result, including transport, timeout and status failures.</returns>
    /// <remarks>The received response is disposed exactly once.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="client"/>, <paramref name="request"/> or <paramref name="options"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maximumProblemDetailsBytes"/> is outside the supported range.</exception>
    /// <exception cref="OperationCanceledException">The caller cancelled the operation.</exception>
    public static async Task<Result<TSuccess, HttpClientError>> SendResultAsync<TSuccess>(
        this HttpCli client,
        HttpRequestMessage request,
        JsonSerializerOptions options,
        CancellationToken cancellationToken,
        int maximumProblemDetailsBytes)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(options);
        HttpResponseMessageResultExtensions.ValidateProblemDetailsLimit(maximumProblemDetailsBytes);
        return await SendTypedAsync<TSuccess>(client, request, null, options, cancellationToken, maximumProblemDetailsBytes)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Sends one request and progressively copies a successful HTTP response body into a caller-owned stream.
    /// </summary>
    /// <param name="client">The caller-owned HTTP client.</param>
    /// <param name="request">The caller-owned HTTP request.</param>
    /// <param name="destination">The writable, caller-owned stream. It is never flushed, rewound or disposed.</param>
    /// <param name="maximumBodyBytes">The maximum number of success-body bytes to write. Zero accepts only an empty body.</param>
    /// <param name="cancellationToken">A token that cancels sending, reading and writing.</param>
    /// <param name="maximumProblemDetailsBytes">The maximum bytes accepted in a problem body; positive and at most <see cref="Array.MaxLength"/>.</param>
    /// <returns>
    /// A success containing the number of bytes written, or an HTTP failure. Exceeding the success-body
    /// limit returns <see cref="HttpClientFailureKind.InvalidResponse"/> with an <see cref="InvalidDataException"/>.
    /// </returns>
    /// <remarks>
    /// Uses headers-only completion and a bounded read buffer. The explicit body limit, rather than
    /// <c>HttpClient.MaxResponseContentBufferSize</c>, applies to the actual bytes delivered by the
    /// response content stream (after any handler decompression). Content-Length is not trusted.
    /// The client timeout covers the download as well as the send. The response owns the source stream;
    /// both are released when the response is disposed. A failed or cancelled operation may have
    /// written a prefix into the destination. No rollback or retry is performed. Custom
    /// <see cref="HttpContent"/> implementations may buffer internally when exposing a read stream.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="client"/>, <paramref name="request"/> or <paramref name="destination"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="destination"/> is not writable.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Either byte limit is outside the supported range.</exception>
    /// <exception cref="OperationCanceledException">The caller cancelled the operation.</exception>
    /// <exception cref="IOException">Writing to the destination failed.</exception>
    public static async Task<Result<long, HttpClientError>> DownloadResultAsync(
        this HttpCli client,
        HttpRequestMessage request,
        Stream destination,
        long maximumBodyBytes,
        CancellationToken cancellationToken = default,
        int maximumProblemDetailsBytes = HttpResponseMessageResultExtensions.DefaultMaximumProblemDetailsBytes)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumBodyBytes);
        HttpResponseMessageResultExtensions.ValidateProblemDetailsLimit(maximumProblemDetailsBytes);
        if (!destination.CanWrite)
        {
            throw new ArgumentException("The destination stream must be writable.", nameof(destination));
        }

        cancellationToken.ThrowIfCancellationRequested();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(client.Timeout);
        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token)
                .ConfigureAwait(false);
            deadline.Token.ThrowIfCancellationRequested();

            if (!response.IsSuccessStatusCode)
            {
                var problemLimit = (int)Math.Min(maximumProblemDetailsBytes, client.MaxResponseContentBufferSize);
                try
                {
                    var status = await response.ToResultAsync(deadline.Token, problemLimit).ConfigureAwait(false);
                    deadline.Token.ThrowIfCancellationRequested();
                    status.TryGetError(out var error);
                    return Result<long, HttpClientError>.Failure(error!);
                }
                catch (IOException ex)
                {
                    deadline.Token.ThrowIfCancellationRequested();
                    return Result<long, HttpClientError>.Failure(
                        HttpClientError.Transport(new HttpRequestException("Failed to read the HTTP response body.", ex)));
                }
            }

            var result = await CopyDownloadAsync(response, destination, maximumBodyBytes, deadline.Token)
                .ConfigureAwait(false);
            deadline.Token.ThrowIfCancellationRequested();
            return result;
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested
            && (deadline.IsCancellationRequested || ex.InnerException is TimeoutException))
        {
            return Result<long, HttpClientError>.Failure(CreateTimeoutError(ex));
        }
        catch (HttpRequestException ex)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Result<long, HttpClientError>.Failure(deadline.IsCancellationRequested
                ? CreateTimeoutError(ex, deadline.Token)
                : HttpClientError.Transport(ex));
        }
    }

    private static async Task<Result<long, HttpClientError>> CopyDownloadAsync(
        HttpResponseMessage response,
        Stream destination,
        long maximumBodyBytes,
        CancellationToken cancellationToken)
    {
        Stream source;
        try
        {
            // HttpContent caches and owns the returned stream; disposing the response releases it.
            source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (IOException ex)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Result<long, HttpClientError>.Failure(
                HttpClientError.Transport(new HttpRequestException("Failed to read the HTTP response body.", ex)));
        }

        var bufferSize = (int)Math.Min(64 * 1024, Math.Max(1L, maximumBodyBytes));
        var buffer = ArrayPool<byte>.Shared.Rent(bufferSize);
        try
        {
            long written = 0;
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var remaining = maximumBodyBytes - written;
                // Once the budget is used, read exactly one byte to distinguish EOF from overflow.
                var requested = remaining == 0 ? 1 : (int)Math.Min(remaining, bufferSize);
                int read;
                try
                {
                    read = await source.ReadAsync(buffer.AsMemory(0, requested), cancellationToken)
                        .ConfigureAwait(false);
                    cancellationToken.ThrowIfCancellationRequested();
                }
                catch (IOException ex)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    return Result<long, HttpClientError>.Failure(
                        HttpClientError.Transport(new HttpRequestException("Failed to read the HTTP response body.", ex)));
                }

                if (read == 0)
                {
                    return Result<long, HttpClientError>.Success(written);
                }

                if (read > remaining)
                {
                    return Result<long, HttpClientError>.Failure(HttpClientError.InvalidResponse(
                        response.StatusCode, new InvalidDataException("The response body exceeds the configured download byte limit.")));
                }

                // Destination I/O is caller-owned, not an HTTP transport failure.
                try
                {
                    await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                    cancellationToken.ThrowIfCancellationRequested();
                }
                catch (IOException)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    throw;
                }
                written += read;
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    private static HttpClientError CreateTimeoutError(OperationCanceledException exception)
        => HttpClientError.Timeout(exception.InnerException is TimeoutException
            ? exception
            : new TaskCanceledException("The configured HttpClient.Timeout elapsed.",
                new TimeoutException("The HTTP operation timed out.", exception), exception.CancellationToken));

    private static HttpClientError CreateTimeoutError(HttpRequestException exception, CancellationToken cancellationToken)
        => HttpClientError.Timeout(new TaskCanceledException("The configured HttpClient.Timeout elapsed.",
            new TimeoutException("The HTTP operation timed out.", exception), cancellationToken));

    private static async Task<Result<TSuccess, HttpClientError>> SendTypedAsync<TSuccess>(
        HttpCli client,
        HttpRequestMessage request,
        JsonTypeInfo<TSuccess>? jsonTypeInfo,
        JsonSerializerOptions? options,
        CancellationToken cancellationToken,
        int maximumProblemDetailsBytes)
    {
        // ResponseHeadersRead avoids HttpClient's earlier full-body buffering. Keep a single client
        // timeout budget across both send and conversion; the BCL's own deadline only covers headers.
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(client.Timeout);
        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token)
                .ConfigureAwait(false);
            try
            {
                var result = await HttpResponseMessageResultExtensions.ConvertOwnedResponseAsync(
                    response, jsonTypeInfo, options, deadline.Token, maximumProblemDetailsBytes, client.MaxResponseContentBufferSize)
                    .ConfigureAwait(false);
                deadline.Token.ThrowIfCancellationRequested();
                return result;
            }
            catch (IOException ex)
            {
                deadline.Token.ThrowIfCancellationRequested();
                // In the buffered send, HttpClient maps failed body I/O to HttpRequestException.
                // With headers-only completion the conversion observes that failure instead.
                return Result<TSuccess, HttpClientError>.Failure(
                    HttpClientError.Transport(new HttpRequestException("Failed to read the HTTP response body.", ex)));
            }
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested
            && (deadline.IsCancellationRequested || ex.InnerException is TimeoutException))
        {
            return Result<TSuccess, HttpClientError>.Failure(CreateTimeoutError(ex));
        }
        catch (HttpRequestException ex)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (deadline.IsCancellationRequested)
            {
                return Result<TSuccess, HttpClientError>.Failure(CreateTimeoutError(ex, deadline.Token));
            }

            return Result<TSuccess, HttpClientError>.Failure(HttpClientError.Transport(ex));
        }
    }

    private static async Task<Result<HttpResponseMessage, HttpClientError>> SendCoreAsync(
        HttpCli client,
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        try
        {
            var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
            return Result<HttpResponseMessage, HttpClientError>.Success(response);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested && ex.InnerException is TimeoutException)
        {
            return Result<HttpResponseMessage, HttpClientError>.Failure(HttpClientError.Timeout(ex));
        }
        catch (OperationCanceledException)
        {
            // Caller cancellation is control flow, not an HTTP failure: preserve it untouched.
            throw;
        }
        catch (HttpRequestException ex)
        {
            return Result<HttpResponseMessage, HttpClientError>.Failure(HttpClientError.Transport(ex));
        }
    }
}
