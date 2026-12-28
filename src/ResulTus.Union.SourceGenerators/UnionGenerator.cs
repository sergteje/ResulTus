// Copyright (c) ResulTus. All rights reserved.

using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace ResulTus.Union.SourceGenerators;

/// <summary>
/// Generates the closed discriminated-union members for every partial class or record marked with
/// <c>[ResulTus.Union.Union]</c> whose nested types are the alternatives.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class UnionGenerator : IIncrementalGenerator
{
    private static readonly DiagnosticDescriptor PartialRequired = new(
        id: "RESULTUNION001",
        title: "Union type must be partial",
        messageFormat: "The '[Union]' type '{0}' must be declared partial so the generator can add its members",
        category: "ResulTus.Union",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor InvalidShape = new(
        id: "RESULTUNION002",
        title: "Unsupported union type shape",
        messageFormat: "The '[Union]' type '{0}' must be a non-file-local, non-static, non-abstract class or record class without a primary constructor, ref-like or shadowing type parameter or generated name collision; nested declarations require supported partial containers",
        category: "ResulTus.Union",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor TooFewVariants = new(
        id: "RESULTUNION003",
        title: "Union type needs at least two variants",
        messageFormat: "The '[Union]' type '{0}' must declare at least two nested variant types",
        category: "ResulTus.Union",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor InvalidVariant = new(
        id: "RESULTUNION004",
        title: "Unsupported union variant",
        messageFormat: "The nested type '{0}' inside a '[Union]' type must be a non-static, non-generic, non-ref-like class, struct, enum or delegate at least as accessible as its union that does not derive directly from its union",
        category: "ResulTus.Union",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var candidates = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                UnionExtraction.AttributeMetadataName,
                static (node, _) => node is TypeDeclarationSyntax,
                static (attributeContext, cancellationToken) => UnionExtraction.Extract(attributeContext, cancellationToken))
            .Where(static candidate => candidate is not null)
            .Select(static (candidate, _) => candidate!);

        context.RegisterSourceOutput(
            candidates,
            static (productionContext, candidate) => Emit(productionContext, candidate));
    }

    private static void Emit(SourceProductionContext context, UnionCandidate candidate)
    {
        foreach (var problem in candidate.Problems)
        {
            var descriptor = problem.Code switch
            {
                UnionExtraction.PartialCode => PartialRequired,
                UnionExtraction.ShapeCode => InvalidShape,
                UnionExtraction.VariantsCode => TooFewVariants,
                _ => InvalidVariant,
            };

            context.ReportDiagnostic(Diagnostic.Create(descriptor, problem.Location, problem.Argument));
        }

        if (candidate.Model is not { } model)
        {
            return;
        }

        context.AddSource(
            model.HintName,
            SourceText.From(UnionEmitter.Emit(model), Encoding.UTF8));
    }
}
