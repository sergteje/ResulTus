// Copyright (c) ResulTus. All rights reserved.

using System;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using ResulTus.Validation;

namespace ResulTus.AspNetCore;

/// <summary>
/// Converts a <see cref="Result"/>, <see cref="Result{T}"/> or
/// <see cref="Result{TSuccess,TError}"/> into an MVC action result.
/// </summary>
/// <remarks>
/// A successful result becomes <c>200 OK</c> carrying the value, if any, unless a named success
/// shape (<c>204 No Content</c>, <c>201 Created</c>, <c>202 Accepted</c>) is requested. A failure
/// becomes an <see cref="ObjectResult"/> whose status is the mapped status code and whose value is
/// the RFC 9457 ProblemDetails document describing the <see cref="Error"/>. Typed results project
/// their error through a <see cref="Func{T,TResult}"/> from <c>TError</c> to <see cref="Error"/>.
/// </remarks>
public static class ResultActionResultExtensions
{
    /// <summary>
    /// Converts a <see cref="Result"/> into an <see cref="IActionResult"/> using the default status mapping.
    /// </summary>
    /// <param name="result">The result to convert.</param>
    /// <returns><see cref="OkResult"/> on success, or an <see cref="ObjectResult"/> carrying ProblemDetails on failure.</returns>
    public static IActionResult ToActionResult(this Result result) => result.ToActionResult(ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a <see cref="Result"/> into an <see cref="IActionResult"/> using a custom status selector.
    /// </summary>
    /// <param name="result">The result to convert.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the error. Overrides the default mapping.</param>
    /// <returns><see cref="OkResult"/> on success, or an <see cref="ObjectResult"/> carrying ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="statusSelector"/> is <c>null</c>.</exception>
    public static IActionResult ToActionResult(this Result result, Func<Error, int> statusSelector)
    {
        ArgumentNullException.ThrowIfNull(statusSelector);

        if (result.TryGetError(out var error))
        {
            return FailureResult(error, statusSelector);
        }

        return new OkResult();
    }

    /// <summary>
    /// Converts a <see cref="Result{T}"/> into a <see cref="ActionResult{T}"/> using the default status mapping.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <returns>An <see cref="ActionResult{T}"/> carrying the value on success, or ProblemDetails on failure.</returns>
    public static ActionResult<T> ToActionResult<T>(this Result<T> result)
        => result.ToActionResult(ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a <see cref="Result{T}"/> into a <see cref="ActionResult{T}"/> using a custom status selector.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the error. Overrides the default mapping.</param>
    /// <returns>An <see cref="ActionResult{T}"/> carrying the value on success, or ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="statusSelector"/> is <c>null</c>.</exception>
    public static ActionResult<T> ToActionResult<T>(this Result<T> result, Func<Error, int> statusSelector)
    {
        ArgumentNullException.ThrowIfNull(statusSelector);

        if (result.TryGetValue(out var value, out var error))
        {
            return new ActionResult<T>(value!);
        }

        return new ActionResult<T>(FailureResult(error, statusSelector));
    }

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a
    /// <see cref="ActionResult{TSuccess}"/> using the default status mapping after projecting its
    /// error.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> on failure.</param>
    /// <returns>An <see cref="ActionResult{TSuccess}"/> carrying the value on success, or ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="errorSelector"/> is <c>null</c>.</exception>
    /// <remarks><paramref name="errorSelector"/> is never invoked on success.</remarks>
    public static ActionResult<TSuccess> ToActionResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        Func<TError, Error> errorSelector)
        => result.ToActionResult(errorSelector, ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a
    /// <see cref="ActionResult{TSuccess}"/> using a custom status selector after projecting its
    /// error.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> on failure.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the projected error.</param>
    /// <returns>An <see cref="ActionResult{TSuccess}"/> carrying the value on success, or ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="errorSelector"/> or <paramref name="statusSelector"/> is <c>null</c>.</exception>
    /// <remarks>Neither selector is invoked on success.</remarks>
    public static ActionResult<TSuccess> ToActionResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        Func<TError, Error> errorSelector,
        Func<Error, int> statusSelector)
    {
        ArgumentNullException.ThrowIfNull(errorSelector);
        ArgumentNullException.ThrowIfNull(statusSelector);

        if (result.TryGetValue(out var value, out var typedError))
        {
            return new ActionResult<TSuccess>(value!);
        }

        return new ActionResult<TSuccess>(FailureResult(errorSelector(typedError!), statusSelector));
    }

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a
    /// <see cref="ActionResult{TSuccess}"/>, rendering structured validation errors when the
    /// validation selector reports them and otherwise projecting the typed error.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> when there is no validation failure.</param>
    /// <param name="validationSelector">Returns the structured validation errors carried by the typed error, or <c>null</c>.</param>
    /// <returns>
    /// An <see cref="ActionResult{TSuccess}"/> carrying the value on success; a <c>400</c>
    /// <see cref="ObjectResult"/> with the <c>errors</c> map when the validation selector returns a
    /// value; or the mapped ProblemDetails.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="errorSelector"/> or <paramref name="validationSelector"/> is <c>null</c>.</exception>
    /// <remarks>Neither selector is invoked on success; on validation failure <paramref name="errorSelector"/> is not invoked.</remarks>
    public static ActionResult<TSuccess> ToActionResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        Func<TError, Error> errorSelector,
        Func<TError, ValidationErrors?> validationSelector)
        => result.ToActionResult(errorSelector, validationSelector, ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a
    /// <see cref="ActionResult{TSuccess}"/>, rendering structured validation errors when the
    /// validation selector reports them and otherwise mapping the projected error through a custom
    /// status selector.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> when there is no validation failure.</param>
    /// <param name="validationSelector">Returns the structured validation errors carried by the typed error, or <c>null</c>.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the projected error when there is no validation failure.</param>
    /// <returns>
    /// An <see cref="ActionResult{TSuccess}"/> carrying the value on success; a <c>400</c>
    /// <see cref="ObjectResult"/> with the <c>errors</c> map when the validation selector returns a
    /// value; or the selected ProblemDetails.
    /// </returns>
    /// <exception cref="ArgumentNullException">Any selector is <c>null</c>.</exception>
    /// <remarks>No selector is invoked on success; on validation failure only <paramref name="validationSelector"/> is invoked.</remarks>
    public static ActionResult<TSuccess> ToActionResult<TSuccess, TError>(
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
            return new ActionResult<TSuccess>(value!);
        }

        var validationErrors = validationSelector(typedError!);
        if (validationErrors is not null)
        {
            return new ActionResult<TSuccess>(ValidationFailure(validationErrors));
        }

        return new ActionResult<TSuccess>(FailureResult(errorSelector(typedError!), statusSelector));
    }

    /// <summary>
    /// Converts a unit <see cref="Result"/> into a <see cref="NoContentResult"/> on success, or a
    /// mapped ProblemDetails response on failure.
    /// </summary>
    /// <param name="result">The result to convert.</param>
    /// <returns><see cref="NoContentResult"/> on success, or an <see cref="ObjectResult"/> carrying ProblemDetails on failure.</returns>
    public static IActionResult ToNoContentActionResult(this Result result)
        => result.ToNoContentActionResult(ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a unit <see cref="Result"/> into a <see cref="NoContentResult"/> on success, or a
    /// ProblemDetails response using a custom status selector on failure.
    /// </summary>
    /// <param name="result">The result to convert.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the error. Overrides the default mapping.</param>
    /// <returns><see cref="NoContentResult"/> on success, or an <see cref="ObjectResult"/> carrying ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="statusSelector"/> is <c>null</c>.</exception>
    public static IActionResult ToNoContentActionResult(this Result result, Func<Error, int> statusSelector)
    {
        ArgumentNullException.ThrowIfNull(statusSelector);

        if (result.TryGetError(out var error))
        {
            return FailureResult(error, statusSelector);
        }

        return new NoContentResult();
    }

    /// <summary>
    /// Converts a <see cref="Result{T}"/> into a <see cref="CreatedResult"/> carrying the value and
    /// the <c>Location</c> header on success, or a mapped ProblemDetails response on failure.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="location">The URI of the created resource, written to the <c>Location</c> header.</param>
    /// <returns>An <see cref="ActionResult{T}"/> whose result is <see cref="CreatedResult"/> on success, or ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="location"/> is <c>null</c>.</exception>
    public static ActionResult<T> ToCreatedActionResult<T>(this Result<T> result, string location)
        => result.ToCreatedActionResult(location, ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a <see cref="Result{T}"/> into a <see cref="CreatedResult"/> carrying the value and
    /// the <c>Location</c> header on success, or a ProblemDetails response using a custom status
    /// selector on failure.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="location">The URI of the created resource, written to the <c>Location</c> header.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the error. Overrides the default mapping.</param>
    /// <returns>An <see cref="ActionResult{T}"/> whose result is <see cref="CreatedResult"/> on success, or ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="location"/> or <paramref name="statusSelector"/> is <c>null</c>.</exception>
    public static ActionResult<T> ToCreatedActionResult<T>(
        this Result<T> result,
        string location,
        Func<Error, int> statusSelector)
    {
        ArgumentNullException.ThrowIfNull(location);
        ArgumentNullException.ThrowIfNull(statusSelector);

        if (result.TryGetValue(out var value, out var error))
        {
            return new ActionResult<T>(new CreatedResult(location, value));
        }

        return new ActionResult<T>(FailureResult(error, statusSelector));
    }

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a
    /// <see cref="CreatedResult"/> carrying the value and the <c>Location</c> header on success, or
    /// a mapped ProblemDetails response on failure.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="location">The URI of the created resource, written to the <c>Location</c> header.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> on failure.</param>
    /// <returns>An <see cref="ActionResult{TSuccess}"/> whose result is <see cref="CreatedResult"/> on success, or ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="location"/> or <paramref name="errorSelector"/> is <c>null</c>.</exception>
    /// <remarks><paramref name="errorSelector"/> is never invoked on success.</remarks>
    public static ActionResult<TSuccess> ToCreatedActionResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        string location,
        Func<TError, Error> errorSelector)
        => result.ToCreatedActionResult(location, errorSelector, ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a
    /// <see cref="CreatedResult"/> carrying the value and the <c>Location</c> header on success, or
    /// a ProblemDetails response using a custom status selector on failure.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="location">The URI of the created resource, written to the <c>Location</c> header.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> on failure.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the projected error.</param>
    /// <returns>An <see cref="ActionResult{TSuccess}"/> whose result is <see cref="CreatedResult"/> on success, or ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    /// <remarks>Neither selector is invoked on success.</remarks>
    public static ActionResult<TSuccess> ToCreatedActionResult<TSuccess, TError>(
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
            return new ActionResult<TSuccess>(new CreatedResult(location, value));
        }

        return new ActionResult<TSuccess>(FailureResult(errorSelector(typedError!), statusSelector));
    }

    /// <summary>
    /// Converts a <see cref="Result{T}"/> into an <see cref="AcceptedResult"/> carrying the value
    /// on success, or a mapped ProblemDetails response on failure.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <returns>An <see cref="ActionResult{T}"/> whose result is <see cref="AcceptedResult"/> on success, or ProblemDetails on failure.</returns>
    public static ActionResult<T> ToAcceptedActionResult<T>(this Result<T> result)
        => result.ToAcceptedActionResult(ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a <see cref="Result{T}"/> into an <see cref="AcceptedResult"/> carrying the value
    /// on success, or a ProblemDetails response using a custom status selector on failure.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the error. Overrides the default mapping.</param>
    /// <returns>An <see cref="ActionResult{T}"/> whose result is <see cref="AcceptedResult"/> on success, or ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="statusSelector"/> is <c>null</c>.</exception>
    public static ActionResult<T> ToAcceptedActionResult<T>(this Result<T> result, Func<Error, int> statusSelector)
    {
        ArgumentNullException.ThrowIfNull(statusSelector);

        if (result.TryGetValue(out var value, out var error))
        {
            return new ActionResult<T>(new AcceptedResult((string?)null, value));
        }

        return new ActionResult<T>(FailureResult(error, statusSelector));
    }

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into an
    /// <see cref="AcceptedResult"/> carrying the value on success, or a mapped ProblemDetails
    /// response on failure.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> on failure.</param>
    /// <returns>An <see cref="ActionResult{TSuccess}"/> whose result is <see cref="AcceptedResult"/> on success, or ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="errorSelector"/> is <c>null</c>.</exception>
    /// <remarks><paramref name="errorSelector"/> is never invoked on success.</remarks>
    public static ActionResult<TSuccess> ToAcceptedActionResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        Func<TError, Error> errorSelector)
        => result.ToAcceptedActionResult(errorSelector, ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into an
    /// <see cref="AcceptedResult"/> carrying the value on success, or a ProblemDetails response
    /// using a custom status selector on failure.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> on failure.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the projected error.</param>
    /// <returns>An <see cref="ActionResult{TSuccess}"/> whose result is <see cref="AcceptedResult"/> on success, or ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="errorSelector"/> or <paramref name="statusSelector"/> is <c>null</c>.</exception>
    /// <remarks>Neither selector is invoked on success.</remarks>
    public static ActionResult<TSuccess> ToAcceptedActionResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        Func<TError, Error> errorSelector,
        Func<Error, int> statusSelector)
    {
        ArgumentNullException.ThrowIfNull(errorSelector);
        ArgumentNullException.ThrowIfNull(statusSelector);

        if (result.TryGetValue(out var value, out var typedError))
        {
            return new ActionResult<TSuccess>(new AcceptedResult((string?)null, value));
        }

        return new ActionResult<TSuccess>(FailureResult(errorSelector(typedError!), statusSelector));
    }

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a
    /// <see cref="NoContentResult"/> on success, or a mapped ProblemDetails response on failure.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> on failure.</param>
    /// <returns>An <see cref="ActionResult{TSuccess}"/> whose result is <see cref="NoContentResult"/> on success, or ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="errorSelector"/> is <c>null</c>.</exception>
    /// <remarks><paramref name="errorSelector"/> is never invoked on success.</remarks>
    public static ActionResult<TSuccess> ToNoContentActionResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        Func<TError, Error> errorSelector)
        => result.ToNoContentActionResult(errorSelector, ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a
    /// <see cref="NoContentResult"/> on success, or a ProblemDetails response using a custom status
    /// selector on failure.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> on failure.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the projected error.</param>
    /// <returns>An <see cref="ActionResult{TSuccess}"/> whose result is <see cref="NoContentResult"/> on success, or ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="errorSelector"/> or <paramref name="statusSelector"/> is <c>null</c>.</exception>
    /// <remarks>Neither selector is invoked on success.</remarks>
    public static ActionResult<TSuccess> ToNoContentActionResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        Func<TError, Error> errorSelector,
        Func<Error, int> statusSelector)
    {
        ArgumentNullException.ThrowIfNull(errorSelector);
        ArgumentNullException.ThrowIfNull(statusSelector);

        if (result.TryGetValue(out _, out var typedError))
        {
            return new ActionResult<TSuccess>(new NoContentResult());
        }

        return new ActionResult<TSuccess>(FailureResult(errorSelector(typedError!), statusSelector));
    }

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a
    /// <see cref="NoContentResult"/> on success, rendering structured validation errors when the
    /// validation selector reports them and otherwise projecting the typed error.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> when there is no validation failure.</param>
    /// <param name="validationSelector">Returns the structured validation errors carried by the typed error, or <c>null</c>.</param>
    /// <returns>
    /// An <see cref="ActionResult{TSuccess}"/> whose result is <see cref="NoContentResult"/> on
    /// success; a <c>400</c> <see cref="ObjectResult"/> with the <c>errors</c> map when the
    /// validation selector returns a value; or the mapped ProblemDetails.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="errorSelector"/> or <paramref name="validationSelector"/> is <c>null</c>.</exception>
    /// <remarks>Neither selector is invoked on success; on validation failure <paramref name="errorSelector"/> is not invoked.</remarks>
    public static ActionResult<TSuccess> ToNoContentActionResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        Func<TError, Error> errorSelector,
        Func<TError, ValidationErrors?> validationSelector)
        => result.ToNoContentActionResult(errorSelector, validationSelector, ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a
    /// <see cref="NoContentResult"/> on success, rendering structured validation errors when the
    /// validation selector reports them and otherwise mapping the projected error through a custom
    /// status selector.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> when there is no validation failure.</param>
    /// <param name="validationSelector">Returns the structured validation errors carried by the typed error, or <c>null</c>.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the projected error when there is no validation failure.</param>
    /// <returns>
    /// An <see cref="ActionResult{TSuccess}"/> whose result is <see cref="NoContentResult"/> on
    /// success; a <c>400</c> <see cref="ObjectResult"/> with the <c>errors</c> map when the
    /// validation selector returns a value; or the selected ProblemDetails.
    /// </returns>
    /// <exception cref="ArgumentNullException">Any selector is <c>null</c>.</exception>
    /// <remarks>No selector is invoked on success; on validation failure only <paramref name="validationSelector"/> is invoked.</remarks>
    public static ActionResult<TSuccess> ToNoContentActionResult<TSuccess, TError>(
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
            return new ActionResult<TSuccess>(new NoContentResult());
        }

        var validationErrors = validationSelector(typedError!);
        if (validationErrors is not null)
        {
            return new ActionResult<TSuccess>(ValidationFailure(validationErrors));
        }

        return new ActionResult<TSuccess>(FailureResult(errorSelector(typedError!), statusSelector));
    }

    /// <summary>
    /// Converts a <see cref="Result{T}"/> into a <see cref="CreatedResult"/> whose <c>Location</c>
    /// header is computed from the success value, or a mapped ProblemDetails response on failure.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="locationFactory">Builds the <c>Location</c> URI from the success value; invoked only on success.</param>
    /// <returns>An <see cref="ActionResult{T}"/> whose result is <see cref="CreatedResult"/> on success, or ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="locationFactory"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="locationFactory"/> returned <c>null</c>.</exception>
    public static ActionResult<T> ToCreatedActionResult<T>(this Result<T> result, Func<T, string> locationFactory)
        => result.ToCreatedActionResult(locationFactory, ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a <see cref="Result{T}"/> into a <see cref="CreatedResult"/> whose <c>Location</c>
    /// header is computed from the success value, or a ProblemDetails response using a custom status
    /// selector on failure.
    /// </summary>
    /// <typeparam name="T">The type of the success value.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="locationFactory">Builds the <c>Location</c> URI from the success value; invoked only on success.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the error. Overrides the default mapping.</param>
    /// <returns>An <see cref="ActionResult{T}"/> whose result is <see cref="CreatedResult"/> on success, or ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="locationFactory"/> or <paramref name="statusSelector"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="locationFactory"/> returned <c>null</c>.</exception>
    public static ActionResult<T> ToCreatedActionResult<T>(
        this Result<T> result,
        Func<T, string> locationFactory,
        Func<Error, int> statusSelector)
    {
        ArgumentNullException.ThrowIfNull(locationFactory);
        ArgumentNullException.ThrowIfNull(statusSelector);

        if (result.TryGetValue(out var value, out var error))
        {
            return new ActionResult<T>(new CreatedResult(ResolveLocation(locationFactory(value!)), value));
        }

        return new ActionResult<T>(FailureResult(error, statusSelector));
    }

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a
    /// <see cref="CreatedResult"/> whose <c>Location</c> header is computed from the success value,
    /// or a mapped ProblemDetails response on failure.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="locationFactory">Builds the <c>Location</c> URI from the success value; invoked only on success.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> on failure.</param>
    /// <returns>An <see cref="ActionResult{TSuccess}"/> whose result is <see cref="CreatedResult"/> on success, or ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="locationFactory"/> or <paramref name="errorSelector"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="locationFactory"/> returned <c>null</c>.</exception>
    /// <remarks><paramref name="errorSelector"/> is never invoked on success.</remarks>
    public static ActionResult<TSuccess> ToCreatedActionResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        Func<TSuccess, string> locationFactory,
        Func<TError, Error> errorSelector)
        => result.ToCreatedActionResult(locationFactory, errorSelector, ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a
    /// <see cref="CreatedResult"/> whose <c>Location</c> header is computed from the success value,
    /// or a ProblemDetails response using a custom status selector on failure.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="locationFactory">Builds the <c>Location</c> URI from the success value; invoked only on success.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> on failure.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the projected error.</param>
    /// <returns>An <see cref="ActionResult{TSuccess}"/> whose result is <see cref="CreatedResult"/> on success, or ProblemDetails on failure.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="locationFactory"/> returned <c>null</c>.</exception>
    /// <remarks><paramref name="errorSelector"/> is never invoked on success.</remarks>
    public static ActionResult<TSuccess> ToCreatedActionResult<TSuccess, TError>(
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
            return new ActionResult<TSuccess>(new CreatedResult(ResolveLocation(locationFactory(value!)), value));
        }

        return new ActionResult<TSuccess>(FailureResult(errorSelector(typedError!), statusSelector));
    }

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a
    /// <see cref="CreatedResult"/> carrying the value and the <c>Location</c> header on success,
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
    /// An <see cref="ActionResult{TSuccess}"/> whose result is <see cref="CreatedResult"/> on
    /// success; a <c>400</c> <see cref="ObjectResult"/> with the <c>errors</c> map when the
    /// validation selector returns a value; or the mapped ProblemDetails.
    /// </returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    /// <remarks>No selector is invoked on success; on validation failure <paramref name="errorSelector"/> is not invoked.</remarks>
    public static ActionResult<TSuccess> ToCreatedActionResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        string location,
        Func<TError, Error> errorSelector,
        Func<TError, ValidationErrors?> validationSelector)
        => result.ToCreatedActionResult(location, errorSelector, validationSelector, ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a
    /// <see cref="CreatedResult"/> carrying the value and the <c>Location</c> header on success,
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
    /// An <see cref="ActionResult{TSuccess}"/> whose result is <see cref="CreatedResult"/> on
    /// success; a <c>400</c> <see cref="ObjectResult"/> with the <c>errors</c> map when the
    /// validation selector returns a value; or the selected ProblemDetails.
    /// </returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    /// <remarks>No selector is invoked on success; on validation failure only <paramref name="validationSelector"/> is invoked.</remarks>
    public static ActionResult<TSuccess> ToCreatedActionResult<TSuccess, TError>(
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
            return new ActionResult<TSuccess>(new CreatedResult(location, value));
        }

        var validationErrors = validationSelector(typedError!);
        if (validationErrors is not null)
        {
            return new ActionResult<TSuccess>(ValidationFailure(validationErrors));
        }

        return new ActionResult<TSuccess>(FailureResult(errorSelector(typedError!), statusSelector));
    }

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a
    /// <see cref="CreatedResult"/> whose <c>Location</c> header is computed from the success value,
    /// rendering structured validation errors when the validation selector reports them and
    /// otherwise projecting the typed error.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="locationFactory">Builds the <c>Location</c> URI from the success value; invoked only on success.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> when there is no validation failure.</param>
    /// <param name="validationSelector">Returns the structured validation errors carried by the typed error, or <c>null</c>.</param>
    /// <returns>
    /// An <see cref="ActionResult{TSuccess}"/> whose result is <see cref="CreatedResult"/> on
    /// success; a <c>400</c> <see cref="ObjectResult"/> with the <c>errors</c> map when the
    /// validation selector returns a value; or the mapped ProblemDetails.
    /// </returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="locationFactory"/> returned <c>null</c>.</exception>
    /// <remarks>On failure the location factory is not invoked; on validation failure <paramref name="errorSelector"/> is not invoked.</remarks>
    public static ActionResult<TSuccess> ToCreatedActionResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        Func<TSuccess, string> locationFactory,
        Func<TError, Error> errorSelector,
        Func<TError, ValidationErrors?> validationSelector)
        => result.ToCreatedActionResult(locationFactory, errorSelector, validationSelector, ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into a
    /// <see cref="CreatedResult"/> whose <c>Location</c> header is computed from the success value,
    /// rendering structured validation errors when the validation selector reports them and
    /// otherwise mapping the projected error through a custom status selector.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="locationFactory">Builds the <c>Location</c> URI from the success value; invoked only on success.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> when there is no validation failure.</param>
    /// <param name="validationSelector">Returns the structured validation errors carried by the typed error, or <c>null</c>.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the projected error when there is no validation failure.</param>
    /// <returns>
    /// An <see cref="ActionResult{TSuccess}"/> whose result is <see cref="CreatedResult"/> on
    /// success; a <c>400</c> <see cref="ObjectResult"/> with the <c>errors</c> map when the
    /// validation selector returns a value; or the selected ProblemDetails.
    /// </returns>
    /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="locationFactory"/> returned <c>null</c>.</exception>
    /// <remarks>On failure the location factory is not invoked; on validation failure only <paramref name="validationSelector"/> is invoked.</remarks>
    public static ActionResult<TSuccess> ToCreatedActionResult<TSuccess, TError>(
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
            return new ActionResult<TSuccess>(new CreatedResult(ResolveLocation(locationFactory(value!)), value));
        }

        var validationErrors = validationSelector(typedError!);
        if (validationErrors is not null)
        {
            return new ActionResult<TSuccess>(ValidationFailure(validationErrors));
        }

        return new ActionResult<TSuccess>(FailureResult(errorSelector(typedError!), statusSelector));
    }

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into an
    /// <see cref="AcceptedResult"/> carrying the value on success, rendering structured validation
    /// errors when the validation selector reports them and otherwise projecting the typed error.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> when there is no validation failure.</param>
    /// <param name="validationSelector">Returns the structured validation errors carried by the typed error, or <c>null</c>.</param>
    /// <returns>
    /// An <see cref="ActionResult{TSuccess}"/> whose result is <see cref="AcceptedResult"/> on
    /// success; a <c>400</c> <see cref="ObjectResult"/> with the <c>errors</c> map when the
    /// validation selector returns a value; or the mapped ProblemDetails.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="errorSelector"/> or <paramref name="validationSelector"/> is <c>null</c>.</exception>
    /// <remarks>Neither selector is invoked on success; on validation failure <paramref name="errorSelector"/> is not invoked.</remarks>
    public static ActionResult<TSuccess> ToAcceptedActionResult<TSuccess, TError>(
        this Result<TSuccess, TError> result,
        Func<TError, Error> errorSelector,
        Func<TError, ValidationErrors?> validationSelector)
        => result.ToAcceptedActionResult(errorSelector, validationSelector, ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Converts a typed <see cref="Result{TSuccess,TError}"/> into an
    /// <see cref="AcceptedResult"/> carrying the value on success, rendering structured validation
    /// errors when the validation selector reports them and otherwise mapping the projected error
    /// through a custom status selector.
    /// </summary>
    /// <typeparam name="TSuccess">The type of the success value.</typeparam>
    /// <typeparam name="TError">The type of the typed error.</typeparam>
    /// <param name="result">The result to convert.</param>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> when there is no validation failure.</param>
    /// <param name="validationSelector">Returns the structured validation errors carried by the typed error, or <c>null</c>.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the projected error when there is no validation failure.</param>
    /// <returns>
    /// An <see cref="ActionResult{TSuccess}"/> whose result is <see cref="AcceptedResult"/> on
    /// success; a <c>400</c> <see cref="ObjectResult"/> with the <c>errors</c> map when the
    /// validation selector returns a value; or the selected ProblemDetails.
    /// </returns>
    /// <exception cref="ArgumentNullException">Any selector is <c>null</c>.</exception>
    /// <remarks>No selector is invoked on success; on validation failure only <paramref name="validationSelector"/> is invoked.</remarks>
    public static ActionResult<TSuccess> ToAcceptedActionResult<TSuccess, TError>(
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
            return new ActionResult<TSuccess>(new AcceptedResult((string?)null, value));
        }

        var validationErrors = validationSelector(typedError!);
        if (validationErrors is not null)
        {
            return new ActionResult<TSuccess>(ValidationFailure(validationErrors));
        }

        return new ActionResult<TSuccess>(FailureResult(errorSelector(typedError!), statusSelector));
    }

    /// <summary>
    /// Renders <see cref="ValidationErrors"/> as a <c>400 Bad Request</c> ProblemDetails
    /// <see cref="IActionResult"/> carrying the <c>errors</c> map, for error branches that already
    /// hold the validation failures.
    /// </summary>
    /// <param name="validationErrors">The validation failures to render.</param>
    /// <returns>An <see cref="ObjectResult"/> with status <c>400</c> carrying the ProblemDetails document.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="validationErrors"/> is <c>null</c>.</exception>
    public static IActionResult ToProblemActionResult(this ValidationErrors validationErrors)
    {
        ArgumentNullException.ThrowIfNull(validationErrors);

        return ValidationFailure(validationErrors);
    }

    /// <summary>
    /// Renders an <see cref="Error"/> as a ProblemDetails <see cref="IActionResult"/> using the
    /// default status mapping, for error branches that do not have a result to convert.
    /// </summary>
    /// <param name="error">The error to render.</param>
    /// <returns>An <see cref="ObjectResult"/> carrying ProblemDetails at the mapped status.</returns>
    public static IActionResult ToProblemActionResult(this Error error)
        => FailureResult(error, ResultHttpStatus.GetStatusCode);

    /// <summary>
    /// Renders an <see cref="Error"/> as a ProblemDetails <see cref="IActionResult"/> using a custom
    /// status selector, for error branches that do not have a result to convert.
    /// </summary>
    /// <param name="error">The error to render.</param>
    /// <param name="statusSelector">Selects the HTTP status code for the error. Overrides the default mapping.</param>
    /// <returns>An <see cref="ObjectResult"/> carrying ProblemDetails at the selected status.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="statusSelector"/> is <c>null</c>.</exception>
    public static IActionResult ToProblemActionResult(this Error error, Func<Error, int> statusSelector)
    {
        ArgumentNullException.ThrowIfNull(statusSelector);

        return FailureResult(error, statusSelector);
    }

    private static ObjectResult FailureResult(Error error, Func<Error, int> statusSelector)
    {
        var statusCode = statusSelector(error);
        return new ObjectResult(ResultProblemDetails.Create(error, statusCode)) { StatusCode = statusCode };
    }

    private static ObjectResult ValidationFailure(ValidationErrors errors)
        => new(ValidationProblemDetails.Create(errors)) { StatusCode = StatusCodes.Status400BadRequest };

    private static string ResolveLocation(string? location)
    {
        if (location is null)
        {
            throw new InvalidOperationException("The location factory returned null.");
        }

        return location;
    }
}
