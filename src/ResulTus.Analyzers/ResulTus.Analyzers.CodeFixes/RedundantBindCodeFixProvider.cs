// Copyright (c) ResulTus. All rights reserved.

using System.Collections.Immutable;
using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ResulTus.Analyzers.CodeFixes;

/// <summary>Offers a Map replacement for the provably equivalent RESULT004 subset.</summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(RedundantBindCodeFixProvider)), Shared]
public sealed class RedundantBindCodeFixProvider : CodeFixProvider
{
    private const string Title = "Replace redundant Bind with Map";
    private const string ExtensionTypeName = "ResulTus.Extensions.ResultExtensions";
    private const string ResultTypeName = "ResulTus.Result`1";

    /// <inheritdoc />
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("RESULT004");

    /// <inheritdoc />
    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <inheritdoc />
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        var model = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (root is null || model is null)
        {
            return;
        }

        foreach (var diagnostic in context.Diagnostics)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true)
                    is InvocationExpressionSyntax invocation
                && invocation.Span == diagnostic.Location.SourceSpan
                && TryRewrite(invocation, model, context.CancellationToken) is { } replacement)
            {
                context.RegisterCodeFix(
                    CodeAction.Create(
                        Title,
                        _ => Task.FromResult(context.Document.WithSyntaxRoot(root.ReplaceNode(invocation, replacement))),
                        equivalenceKey: Title),
                    diagnostic);
            }
        }
    }

    private static InvocationExpressionSyntax? TryRewrite(
        InvocationExpressionSyntax invocation, SemanticModel model, CancellationToken cancellationToken)
    {
        if (invocation.ContainsDiagnostics || invocation.ContainsDirectives
            || invocation.Ancestors().OfType<ArgumentSyntax>().Any()
            || IsQuoted(invocation, model, cancellationToken)
            || invocation.Expression is not MemberAccessExpressionSyntax member
            || invocation.ArgumentList.Arguments.Any(static argument =>
                argument.NameColon is not null || argument.RefKindKeyword.RawKind != 0)
            || model.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol bind
            || !IsCanonicalExtension(bind, "Bind", model.Compilation)
            || bind.TypeArguments.Length != 2
            || invocation.ArgumentList.Arguments.Count != (bind.ReducedFrom is null ? 2 : 1)
            || bind.ReturnType is not INamedTypeSymbol result
            || !IsCanonicalResult(result, model.Compilation)
            || !SymbolEqualityComparer.IncludeNullability.Equals(result.TypeArguments[0], bind.TypeArguments[1]))
        {
            return null;
        }

        var lastArgument = invocation.ArgumentList.Arguments.Last();
        if (lastArgument.Expression is not LambdaExpressionSyntax lambda
            || lambda.AsyncKeyword.RawKind != 0
            || lambda is ParenthesizedLambdaExpressionSyntax { ReturnType: not null }
            || ReturnedExpression(lambda) is not InvocationExpressionSyntax factory
            || factory.ArgumentList.Arguments.Count != 1
            || factory.ArgumentList.Arguments[0].NameColon is not null
            || model.GetSymbolInfo(factory, cancellationToken).Symbol is not IMethodSymbol success
            || success is not { IsStatic: true, Name: "Success", Parameters.Length: 1 }
            || !SymbolEqualityComparer.IncludeNullability.Equals(success.ContainingType, result)
            || !SymbolEqualityComparer.IncludeNullability.Equals(success.ReturnType, result))
        {
            return null;
        }

        var value = factory.ArgumentList.Arguments[0].Expression;
        var valueType = model.GetTypeInfo(value, cancellationToken);
        if (!SymbolEqualityComparer.IncludeNullability.Equals(valueType.Type, success.Parameters[0].Type)
            || !SymbolEqualityComparer.IncludeNullability.Equals(valueType.ConvertedType, success.Parameters[0].Type)
            || !model.GetConversion(value, cancellationToken).IsIdentity
            || HasDiscardedTrivia(factory, value))
        {
            return null;
        }

        var name = member.Name;
        var token = SyntaxFactory.Identifier(name.Identifier.LeadingTrivia, "Map", name.Identifier.TrailingTrivia);
        SimpleNameSyntax mappedName = name switch
        {
            IdentifierNameSyntax identifier => identifier.WithIdentifier(token),
            GenericNameSyntax generic => generic.WithIdentifier(token),
            _ => name,
        };

        // Preserve the receiver, every surviving argument token, lambda and return-block structure.
        // Only the factory wrapper disappears; significant trivia and line breaks in it veto the fix.
        var mappedValue = value
            .WithLeadingTrivia(factory.GetLeadingTrivia().AddRange(value.GetLeadingTrivia()))
            .WithTrailingTrivia(value.GetTrailingTrivia().AddRange(factory.GetTrailingTrivia()));
        var mappedLambda = lambda.ReplaceNode(factory, mappedValue);
        var mappedArguments = invocation.ArgumentList.ReplaceNode(lastArgument, lastArgument.WithExpression(mappedLambda));
        var candidate = invocation.WithExpression(member.WithName(mappedName)).WithArgumentList(mappedArguments);

        // A consumer can shadow Map, introduce another overload or require a different inferred TOut.
        // Rebind the whole invocation in its original lexical context, not merely its method name.
        if (model.GetSpeculativeSymbolInfo(invocation.SpanStart, candidate, SpeculativeBindingOption.BindAsExpression)
                .Symbol is not IMethodSymbol map
            || !IsCanonicalExtension(map, "Map", model.Compilation)
            || (bind.ReducedFrom is null) != (map.ReducedFrom is null)
            || map.TypeArguments.Length != bind.TypeArguments.Length
            || !SymbolEqualityComparer.IncludeNullability.Equals(map.TypeArguments[0], bind.TypeArguments[0])
            || !SymbolEqualityComparer.IncludeNullability.Equals(map.TypeArguments[1], bind.TypeArguments[1])
            || !SymbolEqualityComparer.IncludeNullability.Equals(map.ReturnType, bind.ReturnType))
        {
            return null;
        }

        return candidate;
    }

    private static ExpressionSyntax? ReturnedExpression(LambdaExpressionSyntax lambda)
        => lambda.ExpressionBody
            ?? (lambda.Block is { Statements.Count: 1 } block
                && block.Statements[0] is ReturnStatementSyntax returned ? returned.Expression : null);

    private static bool IsCanonicalExtension(IMethodSymbol method, string name, Compilation compilation)
    {
        var declaration = method.ReducedFrom ?? method;
        return declaration.Name == name && declaration.IsExtensionMethod
            && declaration.ContainingType.ContainingAssembly.Identity.Name == "ResulTus.Extensions"
            && SymbolEqualityComparer.Default.Equals(
                declaration.ContainingType, compilation.GetTypeByMetadataName(ExtensionTypeName));
    }

    private static bool IsCanonicalResult(INamedTypeSymbol type, Compilation compilation)
        => type.ContainingAssembly.Identity.Name == "ResulTus"
            && SymbolEqualityComparer.Default.Equals(
                type.OriginalDefinition, compilation.GetTypeByMetadataName(ResultTypeName));

    // Quoted expression trees expose the original method-call structure rather than just its value.
    // Arguments are also excluded above: a caller may capture their exact source text.
    private static bool IsQuoted(InvocationExpressionSyntax invocation, SemanticModel model, CancellationToken cancellationToken)
        => invocation.Ancestors().OfType<AnonymousFunctionExpressionSyntax>().Any(ancestor =>
            model.GetTypeInfo(ancestor, cancellationToken).ConvertedType is INamedTypeSymbol type
            && type.OriginalDefinition.MetadataName == "Expression`1"
            && type.ContainingNamespace.ToDisplayString() == "System.Linq.Expressions");

    private static bool HasDiscardedTrivia(InvocationExpressionSyntax factory, ExpressionSyntax value)
        => factory.DescendantTrivia(descendIntoTrivia: true).Any(trivia =>
            !value.FullSpan.Contains(trivia.FullSpan)
            && !factory.GetLeadingTrivia().Contains(trivia)
            && !factory.GetTrailingTrivia().Contains(trivia)
            && !trivia.IsKind(SyntaxKind.WhitespaceTrivia));
}
