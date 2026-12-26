// Copyright (c) ResulTus. All rights reserved.

using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace ResulTus.Mapper.SourceGenerators;

/// <summary>
/// Generates the partial implementations of mapping methods declared on <c>[Mapper]</c> classes.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class MapperGenerator : IIncrementalGenerator
{
    private const string MapperAttribute = "ResulTus.Mapper.MapperAttribute";

    private static readonly DiagnosticDescriptor MapperShape = new(
        id: MapperDiagnosticIds.MapperShape,
        title: "Unsupported mapper type shape",
        messageFormat: "{0}",
        category: "ResulTus.Mapper",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor MethodShape = new(
        id: MapperDiagnosticIds.MethodShape,
        title: "Unsupported mapping method shape",
        messageFormat: "{0}",
        category: "ResulTus.Mapper",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor Configuration = new(
        id: MapperDiagnosticIds.Configuration,
        title: "Invalid mapping configuration",
        messageFormat: "{0}",
        category: "ResulTus.Mapper",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor Conversion = new(
        id: MapperDiagnosticIds.Conversion,
        title: "Unsupported member conversion",
        messageFormat: "{0}",
        category: "ResulTus.Mapper",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor Target = new(
        id: MapperDiagnosticIds.Target,
        title: "Target construction or unmapped target member",
        messageFormat: "{0}",
        category: "ResulTus.Mapper",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor Converter = new(
        id: MapperDiagnosticIds.Converter,
        title: "Invalid or ambiguous converter method",
        messageFormat: "{0}",
        category: "ResulTus.Mapper",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor AmbiguousFlatten = new(
        id: MapperDiagnosticIds.AmbiguousFlatten,
        title: "Ambiguous flattened source member",
        messageFormat: "{0}",
        category: "ResulTus.Mapper",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor Projection = new(
        id: MapperDiagnosticIds.Projection,
        title: "Unsupported structural projection",
        messageFormat: "{0}",
        category: "ResulTus.Mapper",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor Source = new(
        id: MapperDiagnosticIds.Source,
        title: "Unmapped source member",
        messageFormat: "{0}",
        category: "ResulTus.Mapper",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var candidates = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                MapperAttribute,
                static (node, _) => node is Microsoft.CodeAnalysis.CSharp.Syntax.TypeDeclarationSyntax,
                static (attributeContext, cancellationToken) =>
                    MapperExtraction.Extract(attributeContext, cancellationToken))
            .Where(static candidate => candidate is not null)
            .Select(static (candidate, _) => candidate!);

        context.RegisterSourceOutput(
            candidates,
            static (productionContext, candidate) => Emit(productionContext, candidate));
    }

    private static void Emit(SourceProductionContext context, MapperCandidate candidate)
    {
        foreach (var diagnostic in candidate.Diagnostics)
        {
            var location = Location.Create(
                diagnostic.Path ?? string.Empty,
                diagnostic.SourceSpan,
                diagnostic.LineSpan);

            context.ReportDiagnostic(Diagnostic.Create(
                DescriptorFor(diagnostic.Code),
                location,
                diagnostic.Message));
        }

        if (candidate.Model is { } model)
        {
            context.AddSource(model.HintName, SourceText.From(model.SourceText, Encoding.UTF8));
        }
    }

    private static DiagnosticDescriptor DescriptorFor(string code) => code switch
    {
        MapperDiagnosticIds.MapperShape => MapperShape,
        MapperDiagnosticIds.MethodShape => MethodShape,
        MapperDiagnosticIds.Configuration => Configuration,
        MapperDiagnosticIds.Conversion => Conversion,
        MapperDiagnosticIds.Target => Target,
        MapperDiagnosticIds.Converter => Converter,
        MapperDiagnosticIds.Projection => Projection,
        MapperDiagnosticIds.Source => Source,
        _ => AmbiguousFlatten,
    };
}
