// Copyright (c) ResulTus. All rights reserved.

namespace ResulTus.Resilience.DependencyInjection;

/// <summary>A configuration issue returned by opt-in named resilience policy registration.</summary>
/// <param name="PolicyName">The caller-supplied non-secret policy identifier, or an empty string
/// for an invalid blank name.</param>
/// <param name="Field">The invalid options property name, or <c>Name</c> or <c>Options</c>
/// when the policy key or options object itself is invalid.</param>
/// <remarks>Issues contain no option values, exception messages or exception objects.</remarks>
public readonly record struct ResiliencePolicyConfigurationIssue(string PolicyName, string Field);
