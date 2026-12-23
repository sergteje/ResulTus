// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ResulTus.SourceGenerators;

/// <summary>The generated constants file for one <c>[ResultErrors]</c> type.</summary>
/// <param name="HintName">The name the file is added under.</param>
/// <param name="SourceText">The file's contents.</param>
internal sealed record ErrorCodesModel(string HintName, string SourceText);

/// <summary>
/// The outcome of reading one <c>[ResultErrors]</c> type for code constants: the constants file,
/// or <c>null</c> when nothing can be emitted, plus cross-factory problems such as duplicate or
/// conflicting codes.
/// </summary>
internal sealed class ErrorCodesCandidate : IEquatable<ErrorCodesCandidate>
{
    internal ErrorCodesCandidate(ErrorCodesModel? model, ImmutableArray<FactoryDiagnostic> diagnostics)
    {
        Model = model;
        Diagnostics = diagnostics;
    }

    internal ErrorCodesModel? Model { get; }

    internal ImmutableArray<FactoryDiagnostic> Diagnostics { get; }

    public bool Equals(ErrorCodesCandidate? other)
    {
        if (other is null || Model != other.Model || Diagnostics.Length != other.Diagnostics.Length)
        {
            return false;
        }

        for (var index = 0; index < Diagnostics.Length; index++)
        {
            if (!Diagnostics[index].Equals(other.Diagnostics[index]))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => Equals(obj as ErrorCodesCandidate);

    public override int GetHashCode()
    {
        unchecked
        {
            var hash = Model?.GetHashCode() ?? 0;
            for (var index = 0; index < Diagnostics.Length; index++)
            {
                hash = (hash * 397) ^ Diagnostics[index].GetHashCode();
            }

            return hash;
        }
    }
}

/// <summary>
/// Reads a <c>[ResultErrors]</c> type, validates its cross-factory rules (duplicate and conflicting
/// error codes) and emits the generated error code constants.
/// </summary>
internal static class ErrorCodesExtraction
{
    private const string ErrorFactoryAttributeName = "global::ResulTus.ErrorFactoryAttribute";

    internal static ErrorCodesCandidate? Extract(
        GeneratorAttributeSyntaxContext context,
        CancellationToken cancellationToken)
    {
        if (context.TargetSymbol is not INamedTypeSymbol type)
        {
            return null;
        }

        var entries = new List<FactoryEntry>();
        foreach (var member in type.GetMembers())
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (member is not IMethodSymbol method || !method.IsPartialDefinition)
            {
                continue;
            }

            if (!method.IsStatic
                || method.PartialImplementationPart is not null
                || method.ReturnsVoid
                || method.ReturnType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) != "global::ResulTus.Error"
                || HasOutParameter(method))
            {
                continue;
            }

            foreach (var attribute in method.GetAttributes())
            {
                if (!TryReadCode(attribute, out var code))
                {
                    continue;
                }

                entries.Add(new FactoryEntry(method.Name, code, method.Locations[0]));
            }
        }

        entries.Sort(static (left, right) =>
        {
            var byName = string.CompareOrdinal(left.MethodName, right.MethodName);
            return byName != 0
                ? byName
                : left.Location.SourceSpan.Start.CompareTo(right.Location.SourceSpan.Start);
        });

        var diagnostics = ImmutableArray.CreateBuilder<FactoryDiagnostic>();
        var constants = new List<(string Name, string Code)>();

        var index = 0;
        while (index < entries.Count)
        {
            var name = entries[index].MethodName;
            var group = new List<FactoryEntry>();
            while (index < entries.Count && string.Equals(entries[index].MethodName, name, StringComparison.Ordinal))
            {
                group.Add(entries[index]);
                index++;
            }

            var distinctCodes = group
                .Select(static entry => entry.Code)
                .Distinct(StringComparer.Ordinal)
                .ToList();
            if (distinctCodes.Count > 1)
            {
                for (var conflict = 1; conflict < group.Count; conflict++)
                {
                    if (!string.Equals(group[conflict].Code, group[0].Code, StringComparison.Ordinal))
                    {
                        diagnostics.Add(CreateDiagnostic(
                            "RESULTGEN004",
                            $"The factories named '{name}' on '{type.ToDisplayString()}' declare different error codes ('{group[0].Code}' and '{group[conflict].Code}'); the constant '{name}Code' cannot be generated.",
                            group[conflict].Location));
                    }
                }

                continue;
            }

            constants.Add((name + "Code", distinctCodes[0]));
        }

        var byCode = entries
            .GroupBy(static entry => entry.Code, StringComparer.Ordinal)
            .OrderBy(static group => group.Key, StringComparer.Ordinal);
        foreach (var group in byCode)
        {
            var ordered = group
                .OrderBy(static entry => entry.MethodName, StringComparer.Ordinal)
                .ThenBy(static entry => entry.Location.SourceSpan.Start)
                .ToList();
            var distinctNames = ordered
                .Select(static entry => entry.MethodName)
                .Distinct(StringComparer.Ordinal)
                .Count();
            if (distinctNames <= 1)
            {
                continue;
            }

            for (var duplicate = 1; duplicate < ordered.Count; duplicate++)
            {
                if (string.Equals(ordered[duplicate].MethodName, ordered[duplicate - 1].MethodName, StringComparison.Ordinal))
                {
                    continue;
                }

                diagnostics.Add(CreateDiagnostic(
                    "RESULTGEN003",
                    $"The error code '{group.Key}' on '{type.ToDisplayString()}' is declared by more than one factory ('{ordered[0].MethodName}' and '{ordered[duplicate].MethodName}').",
                    ordered[duplicate].Location));
            }
        }

        if (diagnostics.Count > 0)
        {
            return new ErrorCodesCandidate(null, diagnostics.ToImmutable());
        }

        if (constants.Count == 0)
        {
            return null;
        }

        var chain = new List<ContainingType>();
        for (var current = type; current is not null; current = current.ContainingType)
        {
            if (current.IsFileLocal)
            {
                return null;
            }

            var declaration = FactoryExtraction.GetDeclaration(current, cancellationToken);
            if (!FactoryExtraction.IsPartial(declaration))
            {
                return null;
            }

            chain.Add(new ContainingType(current.Name, FactoryExtraction.RenderDeclaration(declaration)));
        }

        chain.Reverse();

        var namespaceName = FactoryExtraction.RenderNamespace(type.ContainingNamespace!);
        var hintPrefix = namespaceName is null ? string.Empty : namespaceName + ".";
        var hintName = hintPrefix
            + string.Join(".", chain.Select(static containing => containing.Name))
            + ".Codes.g.cs";

        return new ErrorCodesCandidate(
            new ErrorCodesModel(hintName, Emit(namespaceName, chain, constants)),
            ImmutableArray<FactoryDiagnostic>.Empty);
    }

    private static bool TryReadCode(AttributeData attribute, out string code)
    {
        code = string.Empty;

        if (attribute.AttributeClass?.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)
                != ErrorFactoryAttributeName
            || attribute.ConstructorArguments.Length != 3
            || attribute.ConstructorArguments[0].Value is not string declaredCode)
        {
            return false;
        }

        if (attribute.ConstructorArguments[1].Type is not INamedTypeSymbol errorType
            || errorType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) != "global::ResulTus.ErrorType")
        {
            return false;
        }

        var value = Convert.ToInt32(attribute.ConstructorArguments[1].Value, CultureInfo.InvariantCulture);
        var memberName = FindEnumMember(errorType, value);
        if (memberName is null || memberName == "None")
        {
            return false;
        }

        code = declaredCode;
        return true;
    }

    private static string? FindEnumMember(INamedTypeSymbol errorType, int value)
    {
        foreach (var member in errorType.GetMembers())
        {
            if (member is IFieldSymbol field
                && field.HasConstantValue
                && field.ConstantValue is not null
                && Convert.ToInt32(field.ConstantValue, CultureInfo.InvariantCulture) == value)
            {
                return field.Name;
            }
        }

        return null;
    }

    private static bool HasOutParameter(IMethodSymbol method)
    {
        foreach (var parameter in method.Parameters)
        {
            if (parameter.RefKind == RefKind.Out)
            {
                return true;
            }
        }

        return false;
    }

    private static string Emit(
        string? namespaceName,
        List<ContainingType> chain,
        List<(string Name, string Code)> constants)
    {
        var builder = new StringBuilder();
        builder.AppendLine("// <auto-generated/>");
        builder.AppendLine("#nullable enable");
        builder.AppendLine();

        var depth = 0;
        if (namespaceName is not null)
        {
            builder.Append("namespace ").Append(namespaceName).AppendLine();
            builder.AppendLine("{");
            depth++;
        }

        foreach (var containingType in chain)
        {
            AppendIndent(builder, depth).AppendLine(containingType.Declaration);
            AppendIndent(builder, depth).AppendLine("{");
            depth++;
        }

        foreach (var constant in constants)
        {
            AppendIndent(builder, depth)
                .Append("public const string ")
                .Append(constant.Name)
                .Append(" = \"")
                .Append(Escape(constant.Code))
                .AppendLine("\";");
        }

        for (var index = chain.Count - 1; index >= 0; index--)
        {
            depth--;
            AppendIndent(builder, depth).AppendLine("}");
        }

        if (namespaceName is not null)
        {
            builder.AppendLine("}");
        }

        return builder.ToString();
    }

    private static StringBuilder AppendIndent(StringBuilder builder, int depth)
        => builder.Append(' ', depth * 4);

    private static string Escape(string value)
        => value.Replace("\\", "\\\\").Replace("\"", "\\\"");

    private static FactoryDiagnostic CreateDiagnostic(string code, string message, Location location)
    {
        var lineSpan = location.GetLineSpan();
        return new FactoryDiagnostic(
            message,
            location.SourceTree?.FilePath,
            location.SourceSpan,
            lineSpan.Span,
            code);
    }

    private sealed class FactoryEntry
    {
        internal FactoryEntry(string methodName, string code, Location location)
        {
            MethodName = methodName;
            Code = code;
            Location = location;
        }

        internal string MethodName { get; }

        internal string Code { get; }

        internal Location Location { get; }
    }
}
