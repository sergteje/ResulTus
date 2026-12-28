// Copyright (c) ResulTus. All rights reserved.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ResulTus.Analyzers;

/// <summary>Reports RESULT010 for a provably unread or immediately overwritten local result.</summary>
/// <remarks>Conservative by design: captured or address-taken locals and uncertain flow are not reported.</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnconsumedResultLocalAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(DiagnosticDescriptors.UnconsumedResultLocal);

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeBlock, SyntaxKind.Block);
    }

    private static void AnalyzeBlock(SyntaxNodeAnalysisContext context)
    {
        var block = (BlockSyntax)context.Node;
        DataFlowAnalysis? flow = null;
        for (int index = 0; index < block.Statements.Count; index++)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            if (block.Statements[index] is not LocalDeclarationStatementSyntax declaration
                || declaration.UsingKeyword.RawKind != 0)
            {
                continue;
            }

            foreach (var variable in declaration.Declaration.Variables)
            {
                if (variable.Initializer is not { Value: var initializer }
                    || !ProducesResult(initializer, context)
                    || context.SemanticModel.GetDeclaredSymbol(variable, context.CancellationToken) is not ILocalSymbol local
                    || local.RefKind != RefKind.None
                    || local.Name == "_"
                    || !ResultSymbols.IsResultType(local.Type))
                {
                    continue;
                }

                flow ??= context.SemanticModel.AnalyzeDataFlow(block);
                if (flow is not { Succeeded: true }
                    || Contains(flow.Captured, local)
                    || Contains(flow.UnsafeAddressTaken, local))
                {
                    continue;
                }

                bool unread = !Contains(flow.ReadInside, local);
                // Only an adjacent assignment is proven to overwrite the previous value.
                // Multi-declarator statements can read an earlier declarator before the next statement.
                bool overwritten = !unread && declaration.Declaration.Variables.Count == 1
                    && index + 1 < block.Statements.Count
                    && IsImmediateOverwrite(block.Statements[index + 1], local, context);
                if (unread || overwritten)
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        DiagnosticDescriptors.UnconsumedResultLocal, initializer.GetLocation(), local.Name));
                }
            }
        }
    }

    private static bool ProducesResult(ExpressionSyntax expression, SyntaxNodeAnalysisContext context)
    {
        while (expression is ParenthesizedExpressionSyntax parenthesized)
        {
            expression = parenthesized.Expression;
        }

        if (expression is not (InvocationExpressionSyntax or AwaitExpressionSyntax)
            || !ResultSymbols.IsResultType(context.SemanticModel.GetTypeInfo(expression, context.CancellationToken).Type))
        {
            return false;
        }

        return expression is AwaitExpressionSyntax awaitExpression
            ? !ResultSymbols.IsCheckedTestingAssertion(context.SemanticModel, awaitExpression.Expression, context.CancellationToken, isAsync: true)
            : !ResultSymbols.IsCheckedTestingAssertion(context.SemanticModel, expression, context.CancellationToken, isAsync: false);
    }

    private static bool IsImmediateOverwrite(StatementSyntax statement, ILocalSymbol local, SyntaxNodeAnalysisContext context)
    {
        if (statement is not ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax assignment }
            || !assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
            || assignment.Left is not IdentifierNameSyntax identifier
            || !SymbolEqualityComparer.Default.Equals(
                context.SemanticModel.GetSymbolInfo(identifier, context.CancellationToken).Symbol, local))
        {
            return false;
        }

        var rightFlow = context.SemanticModel.AnalyzeDataFlow(assignment.Right);
        return rightFlow is { Succeeded: true } && !Contains(rightFlow.ReadInside, local);
    }

    private static bool Contains(ImmutableArray<ISymbol> symbols, ILocalSymbol local)
    {
        foreach (var symbol in symbols)
        {
            if (SymbolEqualityComparer.Default.Equals(symbol, local))
            {
                return true;
            }
        }

        return false;
    }
}
