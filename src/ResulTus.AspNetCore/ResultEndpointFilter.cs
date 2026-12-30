// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace ResulTus.AspNetCore;

/// <summary>
/// Converts a unit <see cref="Result"/> returned by a Minimal API handler into the same
/// <see cref="IResult"/> the package's <c>ToHttpResult()</c> conversion produces.
/// </summary>
/// <remarks>
/// <para>
/// An <see cref="IEndpointFilter"/> receives the handler's return value as <see cref="object"/>, so
/// recognizing a result type at run time would need reflection, and this assembly is AOT-compatible
/// and trimming-safe. The package therefore ships two filters closed at compile time instead: this
/// one for the unit tier and <see cref="ResultEndpointFilter{TSuccess}"/> for
/// <see cref="Result{TSuccess}"/>. Neither infers the other's type.
/// </para>
/// <para>
/// Every other value — an <see cref="IResult"/>, a DTO, a string, <c>null</c> — is returned
/// untouched, so adding the filter never changes a handler that returns something else. The failure
/// path uses the contextual endpoint, global and default status mapping. Without an opt-in
/// policy it matches the parameterless <c>ToHttpResult()</c>; an opted-in localizer can translate
/// client-problem text. A handler needing a per-call selector keeps calling
/// <c>ToHttpResult(statusSelector)</c> itself.
/// </para>
/// <para>
/// <see cref="Result{TSuccess,TError}"/> is converted by its own closed filter,
/// <see cref="ResultEndpointFilter{TSuccess,TError}"/>, which takes the explicit
/// <see cref="Func{T,TResult}"/> projector from the typed error to an <see cref="Error"/>;
/// attach it with <c>WithResultMapping&lt;TSuccess, TError&gt;(errorSelector)</c>. The
/// <c>ResulTus.Validation</c> bridge for <c>Result&lt;TSuccess, ValidationErrors&gt;</c> remains
/// its own explicit conversion. Attach this filter with <c>WithResultMapping()</c> on the route
/// handler; the caller never names this type.
/// </para>
/// </remarks>
public sealed class ResultEndpointFilter : IEndpointFilter
{
    /// <summary>
    /// Converts a unit <see cref="Result"/> returned by the next filter or the handler, and returns
    /// every other value untouched.
    /// </summary>
    /// <param name="context">The invocation context of the current request.</param>
    /// <param name="next">The next filter in the pipeline, or the handler itself when this is the last one.</param>
    /// <returns>
    /// The <see cref="IResult"/> the unit result converts to, or the value <paramref name="next"/>
    /// produced when it is not a unit <see cref="Result"/>.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> or <paramref name="next"/> is <c>null</c>.</exception>
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        var value = await next(context).ConfigureAwait(false);

        if (value is not Result result)
        {
            return value;
        }

        return result.TryGetError(out var error)
            ? error.ToLocalizedProblemHttpResult(context.HttpContext)
            : result.ToHttpResult();
    }
}

/// <summary>
/// Converts a <see cref="Result{TSuccess}"/> returned by a Minimal API handler into the same
/// <see cref="IResult"/> the package's <c>ToHttpResult()</c> conversion produces.
/// </summary>
/// <typeparam name="TSuccess">The success type of the result this filter converts.</typeparam>
/// <remarks>
/// <para>
/// The success type is closed at registration time, so no reflection is needed to recognize the
/// result and the assembly stays AOT-compatible. Attach it with <c>WithResultMapping&lt;TSuccess&gt;()</c>
/// on the route handler; the caller never names this type.
/// </para>
/// <para>
/// Only <see cref="Result{TSuccess}"/> is converted: a result over another success type, an
/// <see cref="IResult"/>, a DTO, a string or <c>null</c> is returned untouched, so a handler that
/// returns something else behaves exactly as it did without the filter. The failure path uses the
/// contextual endpoint, global and default status mapping. Without an opt-in policy it matches
/// the parameterless <c>ToHttpResult()</c>. An opted-in localizer can translate client-problem text.
/// </para>
/// <para>
/// <see cref="Result{TSuccess,TError}"/> is converted by its own closed filter,
/// <see cref="ResultEndpointFilter{TSuccess,TError}"/>, which takes the explicit projector from the
/// typed error to an <see cref="Error"/>; the <c>ResulTus.Validation</c> bridge for
/// <c>Result&lt;TSuccess, ValidationErrors&gt;</c> remains its own explicit conversion.
/// </para>
/// </remarks>
public sealed class ResultEndpointFilter<TSuccess> : IEndpointFilter
{
    /// <summary>
    /// Converts a <see cref="Result{TSuccess}"/> returned by the next filter or the handler, and
    /// returns every other value untouched.
    /// </summary>
    /// <param name="context">The invocation context of the current request.</param>
    /// <param name="next">The next filter in the pipeline, or the handler itself when this is the last one.</param>
    /// <returns>
    /// The <see cref="IResult"/> the result converts to, or the value <paramref name="next"/>
    /// produced when it is not a <see cref="Result{TSuccess}"/>.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> or <paramref name="next"/> is <c>null</c>.</exception>
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        var value = await next(context).ConfigureAwait(false);

        if (value is not Result<TSuccess> result)
        {
            return value;
        }

        return result.TryGetError(out var error)
            ? error.ToLocalizedProblemHttpResult(context.HttpContext)
            : result.ToHttpResult();
    }
}

/// <summary>
/// Converts a <see cref="Result{TSuccess,TError}"/> returned by a Minimal API handler into the same
/// <see cref="IResult"/> the package's typed <c>ToHttpResult(errorSelector)</c> conversion
/// produces.
/// </summary>
/// <typeparam name="TSuccess">The success type of the result this filter converts.</typeparam>
/// <typeparam name="TError">The typed error type this filter projects.</typeparam>
/// <remarks>
/// <para>
/// Both types are closed at registration time, so no reflection is needed to recognize the result
/// and the assembly stays AOT-compatible. The error projector is supplied once at registration,
/// which makes the error-to-HTTP policy explicit. Attach it with
/// <c>WithResultMapping&lt;TSuccess, TError&gt;(errorSelector)</c> on the route handler; the caller
/// never names this type.
/// </para>
/// <para>
/// Only <see cref="Result{TSuccess,TError}"/> is converted: a result over another success or error
/// type, an <see cref="IResult"/>, a DTO, a string or <c>null</c> is returned untouched, so a
/// handler that returns something else behaves exactly as it did without the filter. The failure
/// path uses the contextual endpoint, global and default status mapping. Without a policy it
/// matches the parameterless typed conversion; an opted-in localizer can translate client-problem text.
/// A handler needing a per-call selector or the validation bridge
/// keeps calling the conversion itself.
/// </para>
/// </remarks>
public sealed class ResultEndpointFilter<TSuccess, TError> : IEndpointFilter
{
    private readonly Func<TError, Error> _errorSelector;

    /// <summary>
    /// Initializes a new filter that converts a <see cref="Result{TSuccess,TError}"/> using the
    /// given error projector.
    /// </summary>
    /// <param name="errorSelector">Projects the typed error to an <see cref="Error"/> on failure.</param>
    /// <exception cref="ArgumentNullException"><paramref name="errorSelector"/> is <c>null</c>.</exception>
    public ResultEndpointFilter(Func<TError, Error> errorSelector)
    {
        ArgumentNullException.ThrowIfNull(errorSelector);

        _errorSelector = errorSelector;
    }

    /// <summary>
    /// Converts a <see cref="Result{TSuccess,TError}"/> returned by the next filter or the handler,
    /// and returns every other value untouched.
    /// </summary>
    /// <param name="context">The invocation context of the current request.</param>
    /// <param name="next">The next filter in the pipeline, or the handler itself when this is the last one.</param>
    /// <returns>
    /// The <see cref="IResult"/> the typed result converts to, or the value <paramref name="next"/>
    /// produced when it is not a <see cref="Result{TSuccess,TError}"/>.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> or <paramref name="next"/> is <c>null</c>.</exception>
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        var value = await next(context).ConfigureAwait(false);

        if (value is not Result<TSuccess, TError> result)
        {
            return value;
        }

        if (!result.TryGetError(out var error))
        {
            return result.ToHttpResult(_errorSelector);
        }

        var selector = context.HttpContext.GetResultStatusSelector();
        return _errorSelector(error!).ToLocalizedProblemHttpResult(context.HttpContext, statusSelector: selector);
    }
}
