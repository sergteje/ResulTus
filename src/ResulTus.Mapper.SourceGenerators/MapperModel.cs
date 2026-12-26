// Copyright (c) ResulTus. All rights reserved.

using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis.Text;

namespace ResulTus.Mapper.SourceGenerators;

internal static class MapperDiagnosticIds
{
    internal const string MapperShape = "RESULTMAP001";
    internal const string MethodShape = "RESULTMAP002";
    internal const string Configuration = "RESULTMAP003";
    internal const string Conversion = "RESULTMAP004";
    internal const string Target = "RESULTMAP005";
    internal const string Converter = "RESULTMAP006";
    internal const string AmbiguousFlatten = "RESULTMAP007";
    internal const string Projection = "RESULTMAP008";
    internal const string Source = "RESULTMAP009";
}

/// <summary>A compile-time problem found while inspecting a <c>[Mapper]</c> class.</summary>
internal sealed record MapperDiagnostic(
    string Code,
    string Message,
    string? Path,
    TextSpan SourceSpan,
    LinePositionSpan LineSpan);

/// <summary>The generated mapper file, already rendered as text.</summary>
internal sealed record MapperModel(string HintName, string SourceText);

/// <summary>
/// The outcome for one <c>[Mapper]</c> class. Diagnostics and model are stored as values that
/// compare structurally, so the incremental pipeline can skip the output step when nothing changed.
/// </summary>
internal sealed record MapperCandidate(
    MapperModel? Model,
    ImmutableArray<MapperDiagnostic> Diagnostics)
{
    public bool Equals(MapperCandidate? other)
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
