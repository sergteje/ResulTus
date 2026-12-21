// Copyright (c) ResulTus. All rights reserved.

using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis.Text;

namespace ResulTus.Contracts.SourceGenerators;

/// <summary>A compile-time problem found while inspecting a <c>[Contract]</c> type.</summary>
internal sealed record ContractDiagnostic(
    string Code,
    string Message,
    string? Path,
    TextSpan SourceSpan,
    LinePositionSpan LineSpan);

/// <summary>The generated validator file, already rendered as text.</summary>
internal sealed record ContractModel(string HintName, string SourceText);

/// <summary>
/// The outcome for one <c>[Contract]</c> type. Diagnostics and model are stored as values that
/// compare structurally, so the incremental pipeline can skip the output step when nothing changed.
/// </summary>
internal sealed record ContractCandidate(
    ContractModel? Model,
    ImmutableArray<ContractDiagnostic> Diagnostics)
{
    public bool Equals(ContractCandidate? other)
        => other is not null
            && Model == other.Model
            && Diagnostics.SequenceEqual(other.Diagnostics);

    public override int GetHashCode()
    {
        var hash = Model?.GetHashCode() ?? 0;
        unchecked
        {
            foreach (var diagnostic in Diagnostics)
            {
                hash = (hash * 397) ^ diagnostic.GetHashCode();
            }
        }

        return hash;
    }
}
