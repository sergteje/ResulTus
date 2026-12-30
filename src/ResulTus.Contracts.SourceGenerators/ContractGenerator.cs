// Copyright (c) ResulTus. All rights reserved.

using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace ResulTus.Contracts.SourceGenerators;

/// <summary>
/// Generates one reflection-free <c>&lt;Type&gt;Validator</c> for every type marked with
/// <c>[ResulTus.Contracts.Contract]</c>.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class ContractGenerator : IIncrementalGenerator
{
    private const string ContractAttribute = "ResulTus.Contracts.ContractAttribute";

    private static readonly DiagnosticDescriptor InvalidShape = new(
        id: "RESULTCONTRACT001",
        title: "Unsupported contract type shape",
        messageFormat: "{0}",
        category: "ResulTus.Contracts",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor InvalidLengthRule = new(
        id: "RESULTCONTRACT002",
        title: "Unsupported length rule",
        messageFormat: "{0}",
        category: "ResulTus.Contracts",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor InvalidRangeRule = new(
        id: "RESULTCONTRACT003",
        title: "Unsupported range rule",
        messageFormat: "{0}",
        category: "ResulTus.Contracts",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor InvalidCompareRule = new(
        id: "RESULTCONTRACT004",
        title: "Unsupported compare rule",
        messageFormat: "{0}",
        category: "ResulTus.Contracts",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor InvalidCustomRule = new(
        id: "RESULTCONTRACT005",
        title: "Unsupported contract rule type",
        messageFormat: "{0}",
        category: "ResulTus.Contracts",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor ValidatorNameCollision = new(
        id: "RESULTCONTRACT006",
        title: "Generated validator name collides with existing type",
        messageFormat: "{0}",
        category: "ResulTus.Contracts",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor InaccessibleProperty = new(
        id: "RESULTCONTRACT007",
        title: "Validated property is not accessible to the generated validator",
        messageFormat: "{0}",
        category: "ResulTus.Contracts",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor NestedContractInjection = new(
        id: "RESULTCONTRACT008",
        title: "Injected child validator cannot be composed",
        messageFormat: "{0}",
        category: "ResulTus.Contracts",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var candidates = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                ContractAttribute,
                static (node, _) => node is TypeDeclarationSyntax,
                static (attributeContext, cancellationToken) => ContractExtraction.Extract(attributeContext, cancellationToken))
            .Where(static candidate => candidate is not null)
            .Select(static (candidate, _) => candidate!);

        context.RegisterSourceOutput(
            candidates,
            static (productionContext, candidate) => Emit(productionContext, candidate));
    }

    private static void Emit(SourceProductionContext context, ContractCandidate candidate)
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
            context.AddSource(
                model.HintName,
                SourceText.From(model.SourceText, Encoding.UTF8));
        }
    }

    private static DiagnosticDescriptor DescriptorFor(string code) => code switch
    {
        "RESULTCONTRACT001" => InvalidShape,
        "RESULTCONTRACT002" => InvalidLengthRule,
        "RESULTCONTRACT003" => InvalidRangeRule,
        "RESULTCONTRACT004" => InvalidCompareRule,
        "RESULTCONTRACT005" => InvalidCustomRule,
        "RESULTCONTRACT006" => ValidatorNameCollision,
        "RESULTCONTRACT007" => InaccessibleProperty,
        _ => NestedContractInjection,
    };
}
