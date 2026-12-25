// Copyright (c) ResulTus. All rights reserved.

using System.Collections;

namespace ResulTus.Logging;

/// <summary>
/// The structured state handed to the logger for one <see cref="Result"/> outcome.
/// </summary>
/// <remarks>
/// <para>
/// A log entry is not a formatted string. The state implements
/// <see cref="IReadOnlyList{T}"/> of <see cref="KeyValuePair{TKey,TValue}"/>, which is the shape
/// <c>Microsoft.Extensions.Logging</c> providers understand: each element is a named field, so a
/// provider reads <c>ErrorCode</c> instead of parsing it back out of the rendered text.
/// </para>
/// <para>
/// <c>ResultType</c> and <c>IsSuccess</c> are always present. <c>ErrorType</c>, <c>ErrorCode</c>
/// and <c>ErrorMessage</c> are present only on a failure, and <c>ErrorMessage</c> is omitted
/// entirely when the error carries no message, so a provider can tell "no message" apart from
/// "an empty message".
/// </para>
/// </remarks>
internal sealed class ResultLogState : IReadOnlyList<KeyValuePair<string, object?>>
{
    private readonly string _resultType;
    private readonly bool _isSuccess;
    private readonly string _errorCode;
    private readonly ErrorType _errorType;
    private readonly string? _errorMessage;
    private readonly string? _message;

    /// <summary>
    /// Initializes a new instance of the <see cref="ResultLogState"/> class.
    /// </summary>
    /// <param name="resultType">The value of the <c>ResultType</c> field.</param>
    /// <param name="isSuccess">Whether the logged result represents a success.</param>
    /// <param name="error">The result's error; ignored when <paramref name="isSuccess"/> is <c>true</c>.</param>
    /// <param name="message">A caller-supplied message that replaces the rendered default.</param>
    internal ResultLogState(string resultType, bool isSuccess, Error error, string? message)
        : this(resultType, isSuccess, error.Code, error.Type, isSuccess ? null : error.Message, message)
    {
    }

    private ResultLogState(
        string resultType, bool isSuccess, string errorCode, ErrorType errorType,
        string? errorMessage, string? message)
    {
        _resultType = resultType;
        _isSuccess = isSuccess;
        _errorCode = errorCode;
        _errorType = errorType;
        _errorMessage = errorMessage;
        _message = message;
    }

    /// <inheritdoc />
    public int Count => _isSuccess
        ? 2
        : _errorMessage is null ? 4 : 5;

    /// <inheritdoc />
    public KeyValuePair<string, object?> this[int index] => index switch
    {
        0 => new KeyValuePair<string, object?>("ResultType", _resultType),
        1 => new KeyValuePair<string, object?>("IsSuccess", _isSuccess),
        2 when !_isSuccess => new KeyValuePair<string, object?>("ErrorType", _errorType.ToString()),
        3 when !_isSuccess => new KeyValuePair<string, object?>("ErrorCode", _errorCode),
        4 when !_isSuccess && _errorMessage is not null
            => new KeyValuePair<string, object?>("ErrorMessage", _errorMessage),
        _ => throw new ArgumentOutOfRangeException(nameof(index)),
    };

    /// <summary>
    /// Gets the text rendered for a plain-text sink, using the caller's message when one was given.
    /// </summary>
    internal string Message => _message ?? BuildDefaultMessage();

    /// <summary>
    /// Returns state without the result's error message, preserving caller-supplied rendered text.
    /// </summary>
    internal ResultLogState WithoutErrorMessage() => _errorMessage is null
        ? this
        : new ResultLogState(_resultType, _isSuccess, _errorCode, _errorType, null, _message);

    /// <inheritdoc />
    public IEnumerator<KeyValuePair<string, object?>> GetEnumerator()
    {
        for (var index = 0; index < Count; index++)
        {
            yield return this[index];
        }
    }

    /// <inheritdoc />
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private string BuildDefaultMessage()
    {
        if (_isSuccess)
        {
            return "Result succeeded.";
        }

        return _errorMessage is null
            ? $"Result failed: {_errorCode}"
            : $"Result failed: {_errorCode} ({_errorMessage})";
    }
}
