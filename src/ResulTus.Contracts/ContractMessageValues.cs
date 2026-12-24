// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Contracts;

/// <summary>Values substituted into a contract failure message.</summary>
internal readonly record struct ContractMessageValues(string PropertyName, object? PropertyValue)
{
    internal int? MinLength { get; init; }
    internal int? MaxLength { get; init; }
    internal int? TotalLength { get; init; }
    internal object? ComparisonValue { get; init; }
    internal object? From { get; init; }
    internal object? To { get; init; }
    internal object? ExpectedValue { get; init; }
    internal int? Precision { get; init; }
    internal int? Scale { get; init; }
    internal string? Pattern { get; init; }
    internal object?[]? Arguments { get; init; }
}
