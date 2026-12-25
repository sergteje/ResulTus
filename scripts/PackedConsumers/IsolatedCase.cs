// Copyright (c) ResulTus. All rights reserved.

namespace PackedConsumers;

// Every case references only its primary package and the explicit consumer-owned prerequisites.
// Runtime dependencies must be supplied transitively by the primary package's nuspec.
internal sealed record IsolatedCase(string Package, string[] Companions, string? Fixture = null,
    bool IncludeDi = false, bool AspNet = false, bool NegativeAnalyzer = false)
{
    public static readonly IsolatedCase[] All =
    [
        new("ResulTus", []),
        new("ResulTus.Extensions", []),
        new("ResulTus.Collections", []),
        new("ResulTus.Serialization", []),
        new("ResulTus.AspNetCore", [], AspNet: true),
        new("ResulTus.Validation", []),
        new("ResulTus.Validation.FluentValidation", []),
        new("ResulTus.Logging", []),
        new("ResulTus.Diagnostics", []),
        new("ResulTus.Testing", []),
        new("ResulTus.HttpClient", []),
        new("ResulTus.Mediator", ["ResulTus.Mediator.SourceGenerators"], IncludeDi: true),
        new("ResulTus.Union", []),
        new("ResulTus.Contracts", []),
        new("ResulTus.Contracts.Mediator", ["ResulTus.Mediator.SourceGenerators"], IncludeDi: true),
        new("ResulTus.Resilience", []),
        new("ResulTus.Resilience.DependencyInjection", [], IncludeDi: true),
        new("ResulTus.Workflow", []),
        new("ResulTus.Mapper", ["ResulTus.Mapper.SourceGenerators"]),
        new("ResulTus.SourceGenerators", ["ResulTus"]),
        new("ResulTus.Analyzers", ["ResulTus"], NegativeAnalyzer: true),
        new("ResulTus.Mediator.SourceGenerators", ["ResulTus.Mediator"], Fixture: "ResulTus.Mediator", IncludeDi: true),
        new("ResulTus.Mapper.SourceGenerators", ["ResulTus.Mapper"], Fixture: "ResulTus.Mapper"),
        new("ResulTus.Union.SourceGenerators", ["ResulTus.Union"]),
        new("ResulTus.Contracts.SourceGenerators", ["ResulTus.Contracts"]),
    ];
}
