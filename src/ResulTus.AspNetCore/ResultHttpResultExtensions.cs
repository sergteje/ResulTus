// Copyright (c) ResulTus. All rights reserved.

using System;
using Microsoft.AspNetCore.Http;
using ResulTus.Validation;

namespace ResulTus.AspNetCore;

/// <summary>
/// Converts a <see cref="Result"/>, <see cref="Result{T}"/> or
/// <see cref="Result{TSuccess,TError}"/> into an ASP.NET Core <see cref="IResult"/> for Minimal
/// APIs.
/// </summary>
/// <remarks>
/// A successful result becomes <c>200 OK</c> carrying the value, if any, unless a named success
/// shape (<c>204 No Content</c>, <c>201 Created</c>, <c>202 Accepted</c>) is requested. A failure
/// becomes the mapped status code with an RFC 9457 ProblemDetails body describing the
/// <see cref="Error"/>. Typed results project their error through a <see cref="Func{T,TResult}"/>
/// from <c>TError</c> to <see cref="Error"/>.
/// </remarks>
public static class ResultHttpResultExtensions
{
    /// <summary>
    /// Converts a <see cref="Result"/> into an <see cref="IResult"/> using the default status mapping.
    /// </summary>
    /// <param name="result">The result to convert.</param>
    /// <returns><c>200 OK</c> on success, or the mapped status with a ProblemDetails body on failure.</returns>
    public static IResult ToHttpResult(this Result result) => result.ToHttpResult(ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a <see cref="Result"/> into an <see cref="IResult"/> using a custom status selector.
    /// </summary>
    /// <param name="result">The result to convert.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the error. Overrides the default mapping.</param>
    /// <returns><c>200 OK</c> on success, or the selected status with a ProblemDetails body on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="statusSelector"/> is <c>null</c>.</exception>
    public static IResult ToHttpResult(this Result result, Func<Error, int> statusSelector)
    {
        ArgumentNullException.ThrowIfNull(statusSelector);

        if (result.TryGetError(out var error))
        {
            return Results.Problem(ResultProblemDetails.Create(error, statusSelector(error)));
        }

        return Results.Ok();
    }

    /// <summary>
    /// Converts a <see cref="Result{T}"/> into an <see cref="IResult"/> using the default status mapping.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <returns><c>200 OK</c> carrying the value on success, or the mapped status with a ProblemDetails body on failure.</returns>
    public static IResult ToHttpResult<T>(this Result<T> result) => result.ToHttpResult(ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a <see cref="Result{T}"/> into an <see cref="IResult"/> using a custom status selector.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the error. Overrides the default mapping.</param>
    /// <returns><c>200 OK</c> carrying the value on success, or the selected status with a ProblemDetails body on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="statusSelector"/> is <c>null</c>.</exception>
    public static IResult ToHttpResult<T>(this Result<T> result, Func<Error, int> statusSelector)
    {
        ArgumentNullException.ThrowIfNull(statusSelector);

        if (result.TryGetValue(out var value, out var error))
        {
            return Results.Ok(value);
        }

        return Results.Problem(ResultProblemDetails.Create(error, statusSelector(error)));
    }

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into an <see cref="IResult"/> using
    /// the default status mapping after projecting its error.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> on failure.</param>
    /// <returns><c>200 OK</c> carrying the value on success, or the mapped ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="errorSelector"/> is <c>null</c>.</exception>
    /// <remarks><paramref name="errorSelector"/> is never invoked on success.</remarks>
    public static IResult ToHttpResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        Func<TError, Error> errorSelector)
        => result.ToHttpResult(errorSelector, ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into an <see cref="IResult"/> using
    /// a custom status selector after projecting its error.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> on failure.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the projected error.</param>
    /// <returns><c>200 OK</c> carrying the value on success, or the selected ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="errorSelector"/> or <paramref name="statusSelector"/> is <c>null</c>.</exception>
    /// <remarks>Neither selector is invoked on success.</remarks>
    public static IResult ToHttpResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        Func<TError, Error> errorSelector,
        Func<Error, int> statusSelector)
    {
        ArgumentNullException.ThrowIfNull(errorSelector);
        ArgumentNullException.ThrowIfNull(statusSelector);

        if (result.TryGetValue(out var value, out var typedError))
        {
            return Results.Ok(value);
        }

        return FailureResult(errorSelector(typedError!), statusSelector);
    }

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into an <see cref="IResult"/>,
    /// rendering structured validation errors when the validation selector reports them and
    /// otherwise projecting the typed error.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> when there is no validation failure.</param>
    /// <param name="validationSelector">Returns the structured validation errors carried by the typed error, or <c>null</c>.</param>
    /// <returns>
    /// <c>200 OK</c> carrying the value on success; <c>400 Bad Request</c> with the <c>errors</c> map
    /// when <paramref name="validationSelector"/> returns a value; or the mapped ProblemDetails.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="errorSelector"/> or <paramref name="validationSelector"/> is <c>null</c>.</exception>
    /// <remarks>Neither selector is invoked on success; on validation failure <paramref name="errorSelector"/> is not invoked.</remarks>
    public static IResult ToHttpResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        Func<TError, Error> errorSelector,
        Func<TError, ValidationErrors?> validationSelector)
        => result.ToHttpResult(errorSelector, validationSelector, ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into an <see cref="IResult"/>,
    /// rendering structured validation errors when the validation selector reports them and
    /// otherwise mapping the projected error through a custom status selector.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> when there is no validation failure.</param>
    /// <param name="validationSelector">Returns the structured validation errors carried by the typed error, or <c>null</c>.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the projected error when there is no validation failure.</param>
    /// <returns>
    /// <c>200 OK</c> carrying the value on success; <c>400 Bad Request</c> with the <c>errors</c> map
    /// when <paramref name="validationSelector"/> returns a value; or the selected ProblemDetails.
    /// </returns>
    /// <exception cref="ArgumentNullException">Any selector is <c>null</c>.</exception>
    /// <remarks>No selector is invoked on success; on validation failure only <paramref name="validationSelector"/> is invoked.</remarks>
    public static IResult ToHttpResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        Func<TError, Error> errorSelector,
        Func<TError, ValidationErrors?> validationSelector,
        Func<Error, int> statusSelector)
    {
        ArgumentNullException.ThrowIfNull(errorSelector);
        ArgumentNullException.ThrowIfNull(validationSelector);
        ArgumentNullException.ThrowIfNull(statusSelector);

        if (result.TryGetValue(out var value, out var typedError))
        {
            return Results.Ok(value);
        }

        var validationErrors = validationSelector(typedError!);
        if (validationErrors is not null)
        {
            return Results.Problem(ValidationProblemDetails.Create(validationErrors));
        }

        return FailureResult(errorSelector(typedError!), statusSelector);
    }

    /// <summary>
    /// Converts a unit <see cref="Result"/> into a <c>204 No Content</c> response on success, or a
    /// mapped ProblemDetails response on failure.
    /// </summary>
    /// <param name="result">The result to convert.</param>
    /// <returns><c>204 No Content</c> on success, or the mapped status with a ProblemDetails body on failure.</returns>
    public static IResult ToNoContentHttpResult(this Result result)
        => result.ToNoContentHttpResult(ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a unit <see cref="Result"/> into a <c>204 No Content</c> response on success, or a
    /// ProblemDetails response using a custom status selector on failure.
    /// </summary>
    /// <param name="result">The result to convert.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the error. Overrides the default mapping.</param>
    /// <returns><c>204 No Content</c> on success, or the selected status with a ProblemDetails body on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="statusSelector"/> is <c>null</c>.</exception>
    public static IResult ToNoContentHttpResult(this Result result, Func<Error, int> statusSelector)
    {
        ArgumentNullException.ThrowIfNull(statusSelector);

        if (result.TryGetError(out var error))
        {
            return FailureResult(error, statusSelector);
        }

        return Results.NoContent();
    }

    /// <summary>
    /// Converts a <see cref="Result{T}"/> into a <c>201 Created</c> response carrying the value and
    /// the <c>Location</c> header on success, or a mapped ProblemDetails response on failure.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="location">The URI of the created resource, written to the <c>Location</c> header.</param>
    /// <returns><c>201 Created</c> on success, or the mapped status with a ProblemDetails body on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="location"/> is <c>null</c>.</exception>
    public static IResult ToCreatedHttpResult<T>(this Result<T> result, string location)
        => result.ToCreatedHttpResult(location, ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a <see cref="Result{T}"/> into a <c>201 Created</c> response carrying the value and
    /// the <c>Location</c> header on success, or a ProblemDetails response using a custom status
    /// selector on failure.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="location">The URI of the created resource, written to the <c>Location</c> header.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the error. Overrides the default mapping.</param>
    /// <returns><c>201 Created</c> on success, or the selected status with a ProblemDetails body on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="location"/> or <paramref name="statusSelector"/> is <c>null</c>.</exception>
    public static IResult ToCreatedHttpResult<T>(
        this Result<T> result,
        string location,
        Func<Error, int> statusSelector)
    {
        ArgumentNullException.ThrowIfNull(location);
        ArgumentNullException.ThrowIfNull(statusSelector);

        if (result.TryGetValue(out var value, out var error))
        {
            return Results.Created(location, value);
        }

        return FailureResult(error, statusSelector);
    }

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a <c>201 Created</c> response
    /// carrying the value and the <c>Location</c> header on success, or a mapped ProblemDetails
    /// response on failure.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="location">The URI of the created resource, written to the <c>Location</c> header.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> on failure.</param>
    /// <returns><c>201 Created</c> on success, or the mapped ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="location"/> or <paramref name="errorSelector"/> is <c>null</c>.</exception>
    /// <remarks><paramref name="errorSelector"/> is never invoked on success.</remarks>
    public static IResult ToCreatedHttpResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        string location,
        Func<TError, Error> errorSelector)
        => result.ToCreatedHttpResult(location, errorSelector, ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a <c>201 Created</c> response
    /// carrying the value and the <c>Location</c> header on success, or a ProblemDetails response
    /// using a custom status selector on failure.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="location">The URI of the created resource, written to the <c>Location</c> header.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> on failure.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the projected error.</param>
    /// <returns><c>201 Created</c> on success, or the selected ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    /// <remarks>Neither selector is invoked on success.</remarks>
    public static IResult ToCreatedHttpResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        string location,
        Func<TError, Error> errorSelector,
        Func<Error, int> statusSelector)
    {
        ArgumentNullException.ThrowIfNull(location);
        ArgumentNullException.ThrowIfNull(errorSelector);
        ArgumentNullException.ThrowIfNull(statusSelector);

        if (result.TryGetValue(out var value, out var typedError))
        {
            return Results.Created(location, value);
        }

        return FailureResult(errorSelector(typedError!), statusSelector);
    }

    /// <summary>
    /// Converts a <see cref="Result{T}"/> into a <c>202 Accepted</c> response carrying the value
    /// on success, or a mapped ProblemDetails response on failure.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <returns><c>202 Accepted</c> carrying the value on success, or the mapped status with a ProblemDetails body on failure.</returns>
    public static IResult ToAcceptedHttpResult<T>(this Result<T> result)
        => result.ToAcceptedHttpResult(ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a <see cref="Result{T}"/> into a <c>202 Accepted</c> response carrying the value
    /// on success, or a ProblemDetails response using a custom status selector on failure.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the error. Overrides the default mapping.</param>
    /// <returns><c>202 Accepted</c> carrying the value on success, or the selected status with a ProblemDetails body on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="statusSelector"/> is <c>null</c>.</exception>
    public static IResult ToAcceptedHttpResult<T>(this Result<T> result, Func<Error, int> statusSelector)
    {
        ArgumentNullException.ThrowIfNull(statusSelector);

        if (result.TryGetValue(out var value, out var error))
        {
            return Results.Accepted(value: value);
        }

        return FailureResult(error, statusSelector);
    }

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a <c>202 Accepted</c> response
    /// carrying the value on success, or a mapped ProblemDetails response on failure.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> on failure.</param>
    /// <returns><c>202 Accepted</c> carrying the value on success, or the mapped ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="errorSelector"/> is <c>null</c>.</exception>
    /// <remarks><paramref name="errorSelector"/> is never invoked on success.</remarks>
    public static IResult ToAcceptedHttpResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        Func<TError, Error> errorSelector)
        => result.ToAcceptedHttpResult(errorSelector, ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a <c>202 Accepted</c> response
    /// carrying the value on success, or a ProblemDetails response using a custom status selector
    /// on failure.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> on failure.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the projected error.</param>
    /// <returns><c>202 Accepted</c> carrying the value on success, or the selected ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="errorSelector"/> or <paramref name="statusSelector"/> is <c>null</c>.</exception>
    /// <remarks>Neither selector is invoked on success.</remarks>
    public static IResult ToAcceptedHttpResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        Func<TError, Error> errorSelector,
        Func<Error, int> statusSelector)
    {
        ArgumentNullException.ThrowIfNull(errorSelector);
        ArgumentNullException.ThrowIfNull(statusSelector);

        if (result.TryGetValue(out var value, out var typedError))
        {
            return Results.Accepted(value: value);
        }

        return FailureResult(errorSelector(typedError!), statusSelector);
    }

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a <c>204 No Content</c> response
    /// on success, or a mapped ProblemDetails response on failure.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> on failure.</param>
    /// <returns><c>204 No Content</c> on success, or the mapped ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="errorSelector"/> is <c>null</c>.</exception>
    /// <remarks><paramref name="errorSelector"/> is never invoked on success.</remarks>
    public static IResult ToNoContentHttpResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        Func<TError, Error> errorSelector)
        => result.ToNoContentHttpResult(errorSelector, ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a <c>204 No Content</c> response
    /// on success, or a ProblemDetails response using a custom status selector on failure.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> on failure.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the projected error.</param>
    /// <returns><c>204 No Content</c> on success, or the selected ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="errorSelector"/> or <paramref name="statusSelector"/> is <c>null</c>.</exception>
    /// <remarks>Neither selector is invoked on success.</remarks>
    public static IResult ToNoContentHttpResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        Func<TError, Error> errorSelector,
        Func<Error, int> statusSelector)
    {
        ArgumentNullException.ThrowIfNull(errorSelector);
        ArgumentNullException.ThrowIfNull(statusSelector);

        if (result.TryGetValue(out _, out var typedError))
        {
            return Results.NoContent();
        }

        return FailureResult(errorSelector(typedError!), statusSelector);
    }

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a <c>204 No Content</c> response
    /// on success, rendering structured validation errors when the validation selector reports them
    /// and otherwise projecting the typed error.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> when there is no validation failure.</param>
    /// <param name="validationSelector">Returns the structured validation errors carried by the typed error, or <c>null</c>.</param>
    /// <returns>
    /// <c>204 No Content</c> on success; <c>400 Bad Request</c> with the <c>errors</c> map when
    /// <paramref name="validationSelector"/> returns a value; or the mapped ProblemDetails.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="errorSelector"/> or <paramref name="validationSelector"/> is <c>null</c>.</exception>
    /// <remarks>Neither selector is invoked on success; on validation failure <paramref name="errorSelector"/> is not invoked.</remarks>
    public static IResult ToNoContentHttpResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        Func<TError, Error> errorSelector,
        Func<TError, ValidationErrors?> validationSelector)
        => result.ToNoContentHttpResult(errorSelector, validationSelector, ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a <c>204 No Content</c> response
    /// on success, rendering structured validation errors when the validation selector reports them
    /// and otherwise mapping the projected error through a custom status selector.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> when there is no validation failure.</param>
    /// <param name="validationSelector">Returns the structured validation errors carried by the typed error, or <c>null</c>.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the projected error when there is no validation failure.</param>
    /// <returns>
    /// <c>204 No Content</c> on success; <c>400 Bad Request</c> with the <c>errors</c> map when
    /// <paramref name="validationSelector"/> returns a value; or the selected ProblemDetails.
    /// </returns>
    /// <exception cref="ArgumentNullException">Any selector is <c>null</c>.</exception>
    /// <remarks>No selector is invoked on success; on validation failure only <paramref name="validationSelector"/> is invoked.</remarks>
    public static IResult ToNoContentHttpResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        Func<TError, Error> errorSelector,
        Func<TError, ValidationErrors?> validationSelector,
        Func<Error, int> statusSelector)
    {
        ArgumentNullException.ThrowIfNull(errorSelector);
        ArgumentNullException.ThrowIfNull(validationSelector);
        ArgumentNullException.ThrowIfNull(statusSelector);

        if (result.TryGetValue(out _, out var typedError))
        {
            return Results.NoContent();
        }

        var validationErrors = validationSelector(typedError!);
        if (validationErrors is not null)
        {
            return ValidationFailure(validationErrors);
        }

        return FailureResult(errorSelector(typedError!), statusSelector);
    }

    /// <summary>
    /// Converts a <see cref="Result{T}"/> into a <c>201 Created</c> response whose <c>Location</c>
    /// header is computed from the success value, or a mapped ProblemDetails response on failure.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="locationFactory">Builds the <c>Location</c> URI from the success value; invoked only on success.</param>
    /// <returns><c>201 Created</c> on success, or the mapped ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="locationFactory"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="locationFactory"/> returned <c>null</c>.</exception>
    public static IResult ToCreatedHttpResult<T>(this Result<T> result, Func<T, string> locationFactory)
        => result.ToCreatedHttpResult(locationFactory, ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a <see cref="Result{T}"/> into a <c>201 Created</c> response whose <c>Location</c>
    /// header is computed from the success value, or a ProblemDetails response using a custom status
    /// selector on failure.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="locationFactory">Builds the <c>Location</c> URI from the success value; invoked only on success.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the error. Overrides the default mapping.</param>
    /// <returns><c>201 Created</c> on success, or the selected ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="locationFactory"/> or <paramref name="statusSelector"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="locationFactory"/> returned <c>null</c>.</exception>
    public static IResult ToCreatedHttpResult<T>(
        this Result<T> result,
        Func<T, string> locationFactory,
        Func<Error, int> statusSelector)
    {
        ArgumentNullException.ThrowIfNull(locationFactory);
        ArgumentNullException.ThrowIfNull(statusSelector);

        if (result.TryGetValue(out var value, out var error))
        {
            return Results.Created(ResolveLocation(locationFactory(value!)), value);
        }

        return FailureResult(error, statusSelector);
    }

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a <c>201 Created</c> response whose
    /// <c>Location</c> header is computed from the success value, or a mapped ProblemDetails
    /// response on failure.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="locationFactory">Builds the <c>Location</c> URI from the success value; invoked only on success.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> on failure.</param>
    /// <returns><c>201 Created</c> on success, or the mapped ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="locationFactory"/> or <paramref name="errorSelector"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="locationFactory"/> returned <c>null</c>.</exception>
    /// <remarks><paramref name="errorSelector"/> is never invoked on success.</remarks>
    public static IResult ToCreatedHttpResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        Func<TSuccess, string> locationFactory,
        Func<TError, Error> errorSelector)
        => result.ToCreatedHttpResult(locationFactory, errorSelector, ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a <c>201 Created</c> response whose
    /// <c>Location</c> header is computed from the success value, or a ProblemDetails response using
    /// a custom status selector on failure.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="locationFactory">Builds the <c>Location</c> URI from the success value; invoked only on success.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> on failure.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the projected error.</param>
    /// <returns><c>201 Created</c> on success, or the selected ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="locationFactory"/> returned <c>null</c>.</exception>
    /// <remarks>Neither selector is invoked on success.</remarks>
    public static IResult ToCreatedHttpResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        Func<TSuccess, string> locationFactory,
        Func<TError, Error> errorSelector,
        Func<Error, int> statusSelector)
    {
        ArgumentNullException.ThrowIfNull(locationFactory);
        ArgumentNullException.ThrowIfNull(errorSelector);
        ArgumentNullException.ThrowIfNull(statusSelector);

        if (result.TryGetValue(out var value, out var typedError))
        {
            return Results.Created(ResolveLocation(locationFactory(value!)), value);
        }

        return FailureResult(errorSelector(typedError!), statusSelector);
    }

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a <c>201 Created</c> response,
    /// rendering structured validation errors when the validation selector reports them and
    /// otherwise projecting the typed error.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="location">The URI of the created resource, written to the <c>Location</c> header.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> when there is no validation failure.</param>
    /// <param name="validationSelector">Returns the structured validation errors carried by the typed error, or <c>null</c>.</param>
    /// <returns>
    /// <c>201 Created</c> on success; <c>400 Bad Request</c> with the <c>errors</c> map when
    /// <paramref name="validationSelector"/> returns a value; or the mapped ProblemDetails.
    /// </returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    /// <remarks>No selector is invoked on success; on validation failure <paramref name="errorSelector"/> is not invoked.</remarks>
    public static IResult ToCreatedHttpResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        string location,
        Func<TError, Error> errorSelector,
        Func<TError, ValidationErrors?> validationSelector)
        => result.ToCreatedHttpResult(location, errorSelector, validationSelector, ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a <c>201 Created</c> response,
    /// rendering structured validation errors when the validation selector reports them and
    /// otherwise mapping the projected error through a custom status selector.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="location">The URI of the created resource, written to the <c>Location</c> header.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> when there is no validation failure.</param>
    /// <param name="validationSelector">Returns the structured validation errors carried by the typed error, or <c>null</c>.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the projected error when there is no validation failure.</param>
    /// <returns>
    /// <c>201 Created</c> on success; <c>400 Bad Request</c> with the <c>errors</c> map when
    /// <paramref name="validationSelector"/> returns a value; or the selected ProblemDetails.
    /// </returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    /// <remarks>No selector is invoked on success; on validation failure only <paramref name="validationSelector"/> is invoked.</remarks>
    public static IResult ToCreatedHttpResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        string location,
        Func<TError, Error> errorSelector,
        Func<TError, ValidationErrors?> validationSelector,
        Func<Error, int> statusSelector)
    {
        ArgumentNullException.ThrowIfNull(location);
        ArgumentNullException.ThrowIfNull(errorSelector);
        ArgumentNullException.ThrowIfNull(validationSelector);
        ArgumentNullException.ThrowIfNull(statusSelector);

        if (result.TryGetValue(out var value, out var typedError))
        {
            return Results.Created(location, value);
        }

        var validationErrors = validationSelector(typedError!);
        if (validationErrors is not null)
        {
            return ValidationFailure(validationErrors);
        }

        return FailureResult(errorSelector(typedError!), statusSelector);
    }

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a <c>201 Created</c> response
    /// whose <c>Location</c> header is computed from the success value, rendering structured
    /// validation errors when the validation selector reports them and otherwise projecting the
    /// typed error.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="locationFactory">Builds the <c>Location</c> URI from the success value; invoked only on success.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> when there is no validation failure.</param>
    /// <param name="validationSelector">Returns the structured validation errors carried by the typed error, or <c>null</c>.</param>
    /// <returns>
    /// <c>201 Created</c> on success; <c>400 Bad Request</c> with the <c>errors</c> map when
    /// <paramref name="validationSelector"/> returns a value; or the mapped ProblemDetails.
    /// </returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="locationFactory"/> returned <c>null</c>.</exception>
    /// <remarks>On failure the location factory is not invoked; on validation failure <paramref name="errorSelector"/> is not invoked.</remarks>
    public static IResult ToCreatedHttpResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        Func<TSuccess, string> locationFactory,
        Func<TError, Error> errorSelector,
        Func<TError, ValidationErrors?> validationSelector)
        => result.ToCreatedHttpResult(locationFactory, errorSelector, validationSelector, ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a <c>201 Created</c> response
    /// whose <c>Location</c> header is computed from the success value, rendering structured
    /// validation errors when the validation selector reports them and otherwise mapping the
    /// projected error through a custom status selector.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="locationFactory">Builds the <c>Location</c> URI from the success value; invoked only on success.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> when there is no validation failure.</param>
    /// <param name="validationSelector">Returns the structured validation errors carried by the typed error, or <c>null</c>.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the projected error when there is no validation failure.</param>
    /// <returns>
    /// <c>201 Created</c> on success; <c>400 Bad Request</c> with the <c>errors</c> map when
    /// <paramref name="validationSelector"/> returns a value; or the selected ProblemDetails.
    /// </returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="locationFactory"/> returned <c>null</c>.</exception>
    /// <remarks>On failure the location factory is not invoked; on validation failure only <paramref name="validationSelector"/> is invoked.</remarks>
    public static IResult ToCreatedHttpResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        Func<TSuccess, string> locationFactory,
        Func<TError, Error> errorSelector,
        Func<TError, ValidationErrors?> validationSelector,
        Func<Error, int> statusSelector)
    {
        ArgumentNullException.ThrowIfNull(locationFactory);
        ArgumentNullException.ThrowIfNull(errorSelector);
        ArgumentNullException.ThrowIfNull(validationSelector);
        ArgumentNullException.ThrowIfNull(statusSelector);

        if (result.TryGetValue(out var value, out var typedError))
        {
            return Results.Created(ResolveLocation(locationFactory(value!)), value);
        }

        var validationErrors = validationSelector(typedError!);
        if (validationErrors is not null)
        {
            return ValidationFailure(validationErrors);
        }

        return FailureResult(errorSelector(typedError!), statusSelector);
    }

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a <c>202 Accepted</c> response
    /// carrying the value on success, rendering structured validation errors when the validation
    /// selector reports them and otherwise projecting the typed error.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> when there is no validation failure.</param>
    /// <param name="validationSelector">Returns the structured validation errors carried by the typed error, or <c>null</c>.</param>
    /// <returns>
    /// <c>202 Accepted</c> carrying the value on success; <c>400 Bad Request</c> with the
    /// <c>errors</c> map when <paramref name="validationSelector"/> returns a value; or the mapped
    /// ProblemDetails.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="errorSelector"/> or <paramref name="validationSelector"/> is <c>null</c>.</exception>
    /// <remarks>Neither selector is invoked on success; on validation failure <paramref name="errorSelector"/> is not invoked.</remarks>
    public static IResult ToAcceptedHttpResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        Func<TError, Error> errorSelector,
        Func<TError, ValidationErrors?> validationSelector)
        => result.ToAcceptedHttpResult(errorSelector, validationSelector, ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a <c>202 Accepted</c> response
    /// carrying the value on success, rendering structured validation errors when the validation
    /// selector reports them and otherwise mapping the projected error through a custom status
    /// selector.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> when there is no validation failure.</param>
    /// <param name="validationSelector">Returns the structured validation errors carried by the typed error, or <c>null</c>.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the projected error when there is no validation failure.</param>
    /// <returns>
    /// <c>202 Accepted</c> carrying the value on success; <c>400 Bad Request</c> with the
    /// <c>errors</c> map when <paramref name="validationSelector"/> returns a value; or the selected
    /// ProblemDetails.
    /// </returns>
    /// <exception cref="ArgumentNullException">Any selector is <c>null</c>.</exception>
    /// <remarks>No selector is invoked on success; on validation failure only <paramref name="validationSelector"/> is invoked.</remarks>
    public static IResult ToAcceptedHttpResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        Func<TError, Error> errorSelector,
        Func<TError, ValidationErrors?> validationSelector,
        Func<Error, int> statusSelector)
    {
        ArgumentNullException.ThrowIfNull(errorSelector);
        ArgumentNullException.ThrowIfNull(validationSelector);
        ArgumentNullException.ThrowIfNull(statusSelector);

        if (result.TryGetValue(out var value, out var typedError))
        {
            return Results.Accepted(value: value);
        }

        var validationErrors = validationSelector(typedError!);
        if (validationErrors is not null)
        {
            return ValidationFailure(validationErrors);
        }

        return FailureResult(errorSelector(typedError!), statusSelector);
    }

    /// <summary>
    /// Renders <see cref="ValidationErrors"/> as a <c>400 Bad Request</c> ProblemDetails
    /// <see cref="IResult"/> carrying the <c>errors</c> map, for error branches that already hold
    /// the validation failures.
    /// </summary>
    /// <param name="validationErrors">The validation failures to render.</param>
    /// <returns><c>400 Bad Request</c> with a ProblemDetails body carrying the <c>errors</c> map.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="validationErrors"/> is <c>null</c>.</exception>
    public static IResult ToProblemHttpResult(this ValidationErrors validationErrors)
    {
        ArgumentNullException.ThrowIfNull(validationErrors);

        return ValidationFailure(validationErrors);
    }

    /// <summary>
    /// Renders an <see cref="Error"/> as a ProblemDetails <see cref="IResult"/> using the default
    /// status mapping, for error branches that do not have a result to convert.
    /// </summary>
    /// <param name="error">The error to render.</param>
    /// <returns>The mapped status with a ProblemDetails body.</returns>
    public static IResult ToProblemHttpResult(this Error error)
        => FailureResult(error, ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Renders an <see cref="Error"/> as a ProblemDetails <see cref="IResult"/> using a custom
    /// status selector, for error branches that do not have a result to convert.
    /// </summary>
    /// <param name="error">The error to render.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the error. Overrides the default mapping.</param>
    /// <returns>The selected status with a ProblemDetails body.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="statusSelector"/> is <c>null</c>.</exception>
    public static IResult ToProblemHttpResult(this Error error, Func<Error, int> statusSelector)
    {
        ArgumentNullException.ThrowIfNull(statusSelector);

        return FailureResult(error, statusSelector);
    }

    private static IResult FailureResult(Error error, Func<Error, int> statusSelector)
        => Results.Problem(ResultProblemDetails.Create(error, statusSelector(error)));

    private static IResult ValidationFailure(ValidationErrors errors)
        => Results.Problem(ValidationProblemDetails.Create(errors));

    private static string ResolveLocation(string? location)
    {
        if (location is null)
        {
            throw new InvalidOperationException("The location factory returned null.");
        }

        return location;
    }
}
