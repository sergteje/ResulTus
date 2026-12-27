// Copyright (c) ResulTus. All rights reserved.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace ResulTus.Union.SourceGenerators;

/// <summary>One nested variant of a generated union.</summary>
internal sealed record UnionVariant(
    string Name,
    string FullyQualifiedName,
    bool IsValueType,
    Location Location);

/// <summary>A compile-time problem found while inspecting a <c>[Union]</c> type.</summary>
internal sealed record UnionProblem(string Code, Location Location, string Argument);

/// <summary>A partial containing declaration reopened around a nested union.</summary>
internal sealed record UnionContainer(string Declaration, string Constraints);

/// <summary>Everything the emitter needs for one valid <c>[Union]</c> type.</summary>
internal sealed record UnionModel(
    string Namespace,
    string Accessibility,
    string TypeName,
    string DeclarationName,
    string Constraints,
    string MatchResultTypeName,
    string FullyQualifiedName,
    bool IsRecord,
    bool IsSealed,
    string HintName,
    ImmutableArray<UnionContainer> Containers,
    ImmutableArray<UnionVariant> Variants);

/// <summary>A transform result: a model when the shape is valid, or the diagnostics explaining why not.</summary>
internal sealed record UnionCandidate(
    UnionModel? Model,
    ImmutableArray<UnionProblem> Problems);
