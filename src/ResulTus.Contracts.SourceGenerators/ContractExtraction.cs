// Copyright (c) ResulTus. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ResulTus.Contracts.SourceGenerators;

/// <summary>
/// Reads a <c>[Contract]</c> type, validates its declared rules and renders its
/// <c>&lt;Type&gt;Validator</c> as finished text. Because the model holds text rather than symbols,
/// the incremental pipeline compares it structurally.
/// </summary>
internal static class ContractExtraction
{
    private const string ContractAttributeName = "ResulTus.Contracts.ContractAttribute";
    private const string RequiredAttributeName = "ResulTus.Contracts.ContractRequiredAttribute";
    private const string MinLengthAttributeName = "ResulTus.Contracts.ContractMinLengthAttribute";
    private const string MaxLengthAttributeName = "ResulTus.Contracts.ContractMaxLengthAttribute";
    private const string RangeAttributeName = "ResulTus.Contracts.ContractRangeAttribute";
    private const string CompareAttributeName = "ResulTus.Contracts.ContractCompareAttribute";
    private const string RuleAttributeName = "ResulTus.Contracts.ContractRuleAttribute";
    private const string RuleInterfaceMetadataName = "ResulTus.Contracts.IContractRule`1";
    private const string AsyncRuleInterfaceMetadataName = "ResulTus.Contracts.IAsyncContractRule`1";
    private const string AsyncValidatorInterfaceName = "global::ResulTus.Contracts.IContractAsyncValidator";

    private static readonly SymbolDisplayFormat TypeFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .WithMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers);

    private static readonly SymbolDisplayFormat ReceiverFormat = TypeFormat.WithMiscellaneousOptions(
        TypeFormat.MiscellaneousOptions | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    /// <summary>Extracts one contract declaration.</summary>
    /// <param name="context">The Roslyn context for the attributed declaration.</param>
    /// <param name="cancellationToken">Cancels the extraction.</param>
    /// <returns>The candidate, or <c>null</c> when the target is not a type declaration.</returns>
    public static ContractCandidate? Extract(
        GeneratorAttributeSyntaxContext context,
        CancellationToken cancellationToken)
    {
        if (context.TargetSymbol is not INamedTypeSymbol contract
            || context.TargetNode is not TypeDeclarationSyntax syntax)
        {
            return null;
        }

        var compilation = context.SemanticModel.Compilation;
        var namespaceName = contract.ContainingNamespace.IsGlobalNamespace
            ? null
            : NamespaceSourceName(contract.ContainingNamespace);
        var contractTypeName = contract.ToDisplayString(TypeFormat);
        var typeLocation = syntax.Identifier.GetLocation();
        var diagnostics = new List<ContractDiagnostic>();

        if (!IsValidContractShape(contract))
        {
            diagnostics.Add(CreateDiagnostic(
                "RESULTCONTRACT001",
                $"The '[Contract]' type '{contract.ToDisplayString()}' must be a non-static, non-ref-like, non-file-local class, record, struct or record struct without ref-like type parameter allowances. Nested contracts require an accessible partial class, struct or record containing chain.",
                typeLocation));
            return new ContractCandidate(null, diagnostics.ToImmutableArray());
        }

        var validatorName = contract.Name + "Validator";
        var containers = ContainingTypes(contract).ToArray();
        if (containers.Append(contract).Any(type => type.TypeParameters.Any(parameter =>
                IsReservedTypeParameter(parameter.Name, validatorName))))
        {
            diagnostics.Add(CreateDiagnostic(
                "RESULTCONTRACT001",
                $"The '[Contract]' type '{contract.ToDisplayString()}' has a type parameter name reserved by the generated validator; rename the type parameter.",
                typeLocation));
            return new ContractCandidate(null, diagnostics.ToImmutableArray());
        }

        var declaredValidatorTypeName = validatorName + TypeParameterList(contract);
        var namespaceMetadataName = NamespaceMetadataName(contract.ContainingNamespace);
        var validatorMetadataName = namespaceMetadataName
            + (containers.Length == 0 ? string.Empty : string.Join("+", containers.Select(static type => type.MetadataName)) + "+")
            + validatorName + MetadataArity(contract);
        if (compilation.Assembly.GetTypeByMetadataName(validatorMetadataName) is not null
            || compilation.GetTypeByMetadataName(validatorMetadataName) is not null
            || contract.ContainingType is { } container
                && (container.Name == validatorName || container.GetMembers(validatorName).Any(member =>
                    member is not INamedTypeSymbol named || named.Arity == contract.Arity)))
        {
            diagnostics.Add(CreateDiagnostic(
                "RESULTCONTRACT006",
                $"The generated validator name '{validatorMetadataName}' collides with an existing type; rename the contract or the existing type.",
                typeLocation));
            return new ContractCandidate(null, diagnostics.ToImmutableArray());
        }

        var accessibility = AccessibilityText(contract.DeclaredAccessibility);
        var resultType = "global::ResulTus.Result<" + contractTypeName
            + ", global::ResulTus.Validation.ValidationErrors>";
        var requirements = AnalyzeContract(contract, compilation, new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default));
        var hasAsyncRules = requirements.RequiresAsync;
        var hasDiRules = requirements.RequiresInjection;
        var fields = new StringBuilder();
        var ctorParameters = new StringBuilder();
        var ctorAssignments = new StringBuilder();
        var childParameters = new StringBuilder();
        var childAssignments = new StringBuilder();
        var childDependencies = new Dictionary<INamedTypeSymbol, string>(SymbolEqualityComparer.Default);
        var body = new StringBuilder();
        var nextId = 0;
        var nextRule = 0;

        void Emit(int indent, string text)
            => body.Append(' ', indent).Append(text).Append('\n');

        void EmitCancellationCheck(int indent)
        {
            if (hasAsyncRules)
            {
                Emit(indent, "cancellationToken.ThrowIfCancellationRequested();");
            }
        }

        void AddIssue(int indent, string field, string message, string code)
            => Emit(indent, "__issues.Add(new global::ResulTus.Validation.ValidationIssue("
                + Literal(field) + ", " + Literal(message) + ", " + Literal(code) + "));");

        string ChildReceiver(INamedTypeSymbol child, bool requiresInjection)
        {
            var validatorTypeName = ValidatorTypeName(child);
            if (!requiresInjection)
            {
                return validatorTypeName + ".Instance";
            }

            if (childDependencies.TryGetValue(child, out var existing))
            {
                return existing;
            }

            var suffix = childDependencies.Count.ToString(CultureInfo.InvariantCulture);
            var field = "__child" + suffix;
            var parameter = "__childDependency" + suffix;
            childDependencies.Add(child, field);
            fields.Append("    private readonly ").Append(validatorTypeName).Append(' ').Append(field).Append(";\n");
            if (childParameters.Length > 0)
            {
                childParameters.Append(", ");
            }

            childParameters.Append(validatorTypeName).Append(' ').Append(parameter);
            childAssignments.Append("        global::System.ArgumentNullException.ThrowIfNull(").Append(parameter).Append(");\n");
            childAssignments.Append("        ").Append(field).Append(" = ").Append(parameter).Append(";\n");
            return field;
        }

        void EmitNestedValidation(
            int indent,
            string validatorReceiver,
            string innerExpression,
            string prefixExpression,
            int id,
            bool awaitNested)
        {
            var suffix = id.ToString(CultureInfo.InvariantCulture);
            var resultVariable = "__result" + suffix;
            var errorsVariable = "__errors" + suffix;
            var issueVariable = "__issue" + suffix;

            EmitCancellationCheck(indent);
            if (awaitNested)
            {
                Emit(indent, "var " + resultVariable + " = await " + validatorReceiver
                    + ".ValidateAsync(" + innerExpression
                    + ", cancellationToken).ConfigureAwait(false);");
            }
            else
            {
                Emit(indent, "var " + resultVariable + " = " + validatorReceiver + ".Validate("
                    + innerExpression + ");");
            }

            EmitCancellationCheck(indent);
            Emit(indent, "if (" + resultVariable + ".TryGetError(out var " + errorsVariable + ") && "
                + errorsVariable + " is not null)");
            Emit(indent, "{");
            Emit(indent + 4, "foreach (var " + issueVariable + " in " + errorsVariable + ".Issues)");
            Emit(indent + 4, "{");
            Emit(indent + 8, "__issues.Add(new global::ResulTus.Validation.ValidationIssue(");
            Emit(indent + 12, issueVariable + ".Field.Length == 0 ? " + prefixExpression + " : "
                + prefixExpression + " + \".\" + " + issueVariable + ".Field,");
            Emit(indent + 12, issueVariable + ".Message,");
            Emit(indent + 12, issueVariable + ".Code));");
            Emit(indent + 4, "}");
            Emit(indent, "}");
        }

        // Each override chain represents one property slot. A distinct, shadowed base slot
        // with rules would make a single field name ambiguous, so report it rather than
        // silently dropping its constraints or validating a different property.
        var propertyGroups = EnumerateProperties(contract)
            .GroupBy(static property => property.Name, StringComparer.Ordinal)
            .OrderBy(static group => group.Key, StringComparer.Ordinal);

        foreach (var group in propertyGroups)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var property = group.First();
            var hidden = group.Skip(1).FirstOrDefault(candidate =>
                !SymbolEqualityComparer.Default.Equals(RootProperty(property), RootProperty(candidate))
                && (GetValidationRules(candidate).Any()
                    || (CanReadProperty(candidate, compilation, contract.ContainingAssembly) && HasNestedContract(candidate.Type))));
            if (hidden is not null)
            {
                diagnostics.Add(CreateDiagnostic(
                    "RESULTCONTRACT001",
                    $"The '[Contract]' type '{contract.ToDisplayString()}' hides the validated base property '{hidden.ContainingType.ToDisplayString()}.{hidden.Name}'; rename the hiding property or use an override.",
                    typeLocation));
                continue;
            }

            var rules = GetValidationRules(property).ToArray();
            var attributes = rules.Select(static rule => rule.Attribute).ToArray();
            var requiredAttribute = attributes.FirstOrDefault(a => IsAttribute(a, RequiredAttributeName));
            var minLengthAttribute = attributes.FirstOrDefault(a => IsAttribute(a, MinLengthAttributeName));
            var maxLengthAttribute = attributes.FirstOrDefault(a => IsAttribute(a, MaxLengthAttributeName));
            var rangeAttribute = attributes.FirstOrDefault(a => IsAttribute(a, RangeAttributeName));
            var compareAttributes = rules.Where(rule => IsAttribute(rule.Attribute, CompareAttributeName)).ToList();
            var ruleAttributes = attributes.Where(a => IsAttribute(a, RuleAttributeName)).ToList();
            var hasValidationAttribute = requiredAttribute is not null
                || minLengthAttribute is not null
                || maxLengthAttribute is not null
                || rangeAttribute is not null
                || compareAttributes.Count > 0
                || ruleAttributes.Count > 0;

            var propertyLocation = property.Locations.FirstOrDefault(static location => location.IsInSource) ?? typeLocation;
            if (!CanReadProperty(property, compilation, contract.ContainingAssembly))
            {
                if (hasValidationAttribute)
                {
                    diagnostics.Add(CreateDiagnostic(
                        "RESULTCONTRACT007",
                        $"The property '{property.Name}' on contract '{contract.ToDisplayString()}' has validation attributes but is not readable from the generated validator; it must be public or internal with an accessible getter.",
                        propertyLocation));
                }

                continue;
            }

            var unwrappedPropertyType = UnwrapNullable(property.Type);
            var directContract = IsContractType(unwrappedPropertyType)
                ? unwrappedPropertyType as INamedTypeSymbol
                : null;
            var directRequirements = directContract is null
                ? default((bool RequiresAsync, bool RequiresInjection))
                : AnalyzeContract(directContract, compilation, new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default));
            if (directContract is not null && HasGenericScope(directContract) && !directRequirements.RequiresInjection)
            {
                diagnostics.Add(CreateDiagnostic(
                    "RESULTCONTRACT001",
                    $"The generic child contract '{directContract.ToDisplayString()}' on '{contract.ToDisplayString()}.{property.Name}' is not supported in automatic composition.",
                    propertyLocation));
                continue;
            }

            if (directContract is not null && !IsValidContractShape(directContract) && !directRequirements.RequiresInjection)
            {
                directContract = null;
            }

            var elementType = directContract is null ? GetEnumerableElementType(property.Type) : null;
            var unwrappedElementType = elementType is null ? null : UnwrapNullable(elementType);
            var elementContract = unwrappedElementType is not null && IsContractType(unwrappedElementType)
                ? unwrappedElementType as INamedTypeSymbol
                : null;
            var elementRequirements = elementContract is null
                ? default((bool RequiresAsync, bool RequiresInjection))
                : AnalyzeContract(elementContract, compilation, new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default));
            if (elementContract is not null && HasGenericScope(elementContract) && !elementRequirements.RequiresInjection)
            {
                diagnostics.Add(CreateDiagnostic(
                    "RESULTCONTRACT001",
                    $"The generic child contract '{elementContract.ToDisplayString()}' on '{contract.ToDisplayString()}.{property.Name}' is not supported in automatic composition.",
                    propertyLocation));
                continue;
            }

            if (elementContract is not null && !IsValidContractShape(elementContract) && !elementRequirements.RequiresInjection)
            {
                elementContract = null;
            }

            if (!hasValidationAttribute && directContract is null && elementContract is null)
            {
                continue;
            }

            var injectedChild = directRequirements.RequiresInjection ? directContract
                : elementRequirements.RequiresInjection ? elementContract : null;
            if (injectedChild is not null)
            {
                var reason = InjectedChildConstructionError(contract, injectedChild, compilation);
                if (reason is not null)
                {
                    diagnostics.Add(CreateDiagnostic(
                        "RESULTCONTRACT008",
                        $"The injected child contract '{injectedChild.ToDisplayString()}' on '{contract.ToDisplayString()}.{property.Name}' cannot be composed: {reason}",
                        propertyLocation));
                    continue;
                }
            }

            var propertyId = nextId++;
            var valueVariable = "__value" + propertyId.ToString(CultureInfo.InvariantCulture);

            Emit(8, "{");
            EmitCancellationCheck(12);
            Emit(12, "var " + valueVariable + " = " + ReadProperty(property, contract) + ";");
            EmitCancellationCheck(12);

            if (requiredAttribute is not null)
            {
                var metadata = ReadMetadata(requiredAttribute);
                var message = metadata.Message ?? "A value is required.";
                var code = metadata.Code ?? "Contract.Required";

                if (property.Type.SpecialType == SpecialType.System_String)
                {
                    Emit(12, "if (global::System.String.IsNullOrWhiteSpace(" + valueVariable + "))");
                    Emit(12, "{");
                    AddIssue(16, property.Name, message, code);
                    Emit(12, "}");
                }
                else if (IsNullableValueType(property.Type))
                {
                    Emit(12, "if (!" + valueVariable + ".HasValue)");
                    Emit(12, "{");
                    AddIssue(16, property.Name, message, code);
                    Emit(12, "}");
                }
                else if (MayBeReferenceType(property.Type))
                {
                    Emit(12, "if (" + valueVariable + " is null)");
                    Emit(12, "{");
                    AddIssue(16, property.Name, message, code);
                    Emit(12, "}");
                }
            }

            var countMember = property.Type is ITypeParameterSymbol ? null : GetCountMember(property.Type);
            var isString = property.Type.SpecialType == SpecialType.System_String;
            var minimumLength = minLengthAttribute is null ? (int?)null : ReadInt(minLengthAttribute, 0);
            var maximumLength = maxLengthAttribute is null ? (int?)null : ReadInt(maxLengthAttribute, 0);

            if (minimumLength is { } minLength)
            {
                var location = AttributeLocation(minLengthAttribute!, propertyLocation, cancellationToken);
                if (minLength < 0 || countMember is null)
                {
                    diagnostics.Add(CreateDiagnostic(
                        "RESULTCONTRACT002",
                        $"The '[ContractMinLength]' rule on '{contract.ToDisplayString()}.{property.Name}' requires a non-negative length and a string, array or countable collection property.",
                        location));
                }
                else
                {
                    var metadata = ReadMetadata(minLengthAttribute!);
                    var message = metadata.Message ?? (isString
                        ? "The value must be at least " + minLength.ToString(CultureInfo.InvariantCulture) + " characters long."
                        : "The value must contain at least " + minLength.ToString(CultureInfo.InvariantCulture) + " item(s).");
                    var code = metadata.Code ?? "Contract.MinLength";
                    var condition = MayBeReferenceType(property.Type)
                        ? valueVariable + " is not null && " + valueVariable + "." + countMember + " < " + IntLiteral(minLength)
                        : valueVariable + "." + countMember + " < " + IntLiteral(minLength);

                    Emit(12, "if (" + condition + ")");
                    Emit(12, "{");
                    AddIssue(16, property.Name, message, code);
                    Emit(12, "}");
                    EmitCancellationCheck(12);
                }
            }

            if (maximumLength is { } maxLength)
            {
                var location = AttributeLocation(maxLengthAttribute!, propertyLocation, cancellationToken);
                if (maxLength < 0 || countMember is null)
                {
                    diagnostics.Add(CreateDiagnostic(
                        "RESULTCONTRACT002",
                        $"The '[ContractMaxLength]' rule on '{contract.ToDisplayString()}.{property.Name}' requires a non-negative length and a string, array or countable collection property.",
                        location));
                }
                else
                {
                    var metadata = ReadMetadata(maxLengthAttribute!);
                    var message = metadata.Message ?? (isString
                        ? "The value must be at most " + maxLength.ToString(CultureInfo.InvariantCulture) + " characters long."
                        : "The value must contain at most " + maxLength.ToString(CultureInfo.InvariantCulture) + " item(s).");
                    var code = metadata.Code ?? "Contract.MaxLength";
                    var condition = MayBeReferenceType(property.Type)
                        ? valueVariable + " is not null && " + valueVariable + "." + countMember + " > " + IntLiteral(maxLength)
                        : valueVariable + "." + countMember + " > " + IntLiteral(maxLength);

                    Emit(12, "if (" + condition + ")");
                    Emit(12, "{");
                    AddIssue(16, property.Name, message, code);
                    Emit(12, "}");
                    EmitCancellationCheck(12);
                }
            }

            if (minimumLength is { } minValue && maximumLength is { } maxValue
                && minValue >= 0 && maxValue >= 0 && countMember is not null && minValue > maxValue)
            {
                diagnostics.Add(CreateDiagnostic(
                    "RESULTCONTRACT002",
                    $"The '[ContractMinLength]' value {minValue.ToString(CultureInfo.InvariantCulture)} on '{contract.ToDisplayString()}.{property.Name}' cannot be greater than the '[ContractMaxLength]' value {maxValue.ToString(CultureInfo.InvariantCulture)}.",
                    AttributeLocation(minLengthAttribute!, propertyLocation, cancellationToken)));
            }

            if (rangeAttribute is not null)
            {
                var location = AttributeLocation(rangeAttribute, propertyLocation, cancellationToken);
                var minimum = ReadInt(rangeAttribute, 0);
                var maximum = ReadInt(rangeAttribute, 1);
                if (!IsNumericType(property.Type))
                {
                    diagnostics.Add(CreateDiagnostic(
                        "RESULTCONTRACT003",
                        $"The '[ContractRange]' rule on '{contract.ToDisplayString()}.{property.Name}' requires a numeric property.",
                        location));
                }
                else if (minimum > maximum)
                {
                    diagnostics.Add(CreateDiagnostic(
                        "RESULTCONTRACT003",
                        $"The '[ContractRange]' rule on '{contract.ToDisplayString()}.{property.Name}' has a minimum greater than its maximum.",
                        location));
                }
                else if (!RangeBoundsFit(property.Type, minimum, maximum))
                {
                    diagnostics.Add(CreateDiagnostic(
                        "RESULTCONTRACT003",
                        $"The '[ContractRange]' bounds [{minimum.ToString(CultureInfo.InvariantCulture)}, {maximum.ToString(CultureInfo.InvariantCulture)}] do not fit the property type '{property.Type.ToDisplayString()}'.",
                        location));
                }
                else
                {
                    var metadata = ReadMetadata(rangeAttribute);
                    var message = metadata.Message
                        ?? "The value must be between " + minimum.ToString(CultureInfo.InvariantCulture)
                        + " and " + maximum.ToString(CultureInfo.InvariantCulture) + ".";
                    var code = metadata.Code ?? "Contract.Range";

                    if (IsNullableValueType(property.Type))
                    {
                        var rangeVariable = "__range" + (nextId++).ToString(CultureInfo.InvariantCulture);
                        Emit(12, "if (" + valueVariable + " is { } " + rangeVariable + " && !(" + rangeVariable
                            + " >= " + IntLiteral(minimum) + " && " + rangeVariable + " <= " + IntLiteral(maximum) + "))");
                    }
                    else
                    {
                        Emit(12, "if (!(" + valueVariable + " >= " + IntLiteral(minimum) + " && " + valueVariable
                            + " <= " + IntLiteral(maximum) + "))");
                    }

                    Emit(12, "{");
                    AddIssue(16, property.Name, message, code);
                    Emit(12, "}");
                }
            }

            foreach (var (compareAttribute, declaration) in compareAttributes)
            {
                var location = AttributeLocation(compareAttribute, propertyLocation, cancellationToken);
                var otherName = compareAttribute.ConstructorArguments.Length > 0
                    ? compareAttribute.ConstructorArguments[0].Value as string
                    : null;
                var comparison = ReadInt(compareAttribute, 1, 0);

                if (otherName is null)
                {
                    diagnostics.Add(CreateDiagnostic(
                        "RESULTCONTRACT004",
                        $"The '[ContractCompare]' rule on '{contract.ToDisplayString()}.{property.Name}' must name another property.",
                        location));
                    continue;
                }

                // Resolve names in the declaration carrying the attribute. An unannotated
                // derived member must not change what an inherited compare rule refers to.
                var otherProperty = GetContractProperties(declaration.ContainingType)
                    .FirstOrDefault(candidate => candidate.Name == otherName);
                if (otherProperty is null)
                {
                    diagnostics.Add(CreateDiagnostic(
                        "RESULTCONTRACT004",
                        $"The '[ContractCompare]' rule on '{contract.ToDisplayString()}.{property.Name}' references '{otherName}', which is not a property of the contract.",
                        location));
                    continue;
                }

                if (otherProperty.Name == property.Name)
                {
                    diagnostics.Add(CreateDiagnostic(
                        "RESULTCONTRACT004",
                        $"The '[ContractCompare]' rule on '{contract.ToDisplayString()}.{property.Name}' cannot compare the property with itself.",
                        location));
                    continue;
                }

                if (!CanReadProperty(otherProperty, compilation, contract.ContainingAssembly))
                {
                    diagnostics.Add(CreateDiagnostic(
                        "RESULTCONTRACT004",
                        $"The '[ContractCompare]' rule on '{contract.ToDisplayString()}.{property.Name}' references '{otherName}', which is not readable from the generated validator.",
                        location));
                    continue;
                }

                if (!SymbolEqualityComparer.Default.Equals(property.Type, otherProperty.Type))
                {
                    diagnostics.Add(CreateDiagnostic(
                        "RESULTCONTRACT004",
                        $"The '[ContractCompare]' rule on '{contract.ToDisplayString()}.{property.Name}' requires '{otherName}' to have the same type.",
                        location));
                    continue;
                }

                if (comparison is < 0 or > 5)
                {
                    diagnostics.Add(CreateDiagnostic(
                        "RESULTCONTRACT004",
                        $"The '[ContractCompare]' rule on '{contract.ToDisplayString()}.{property.Name}' uses an unknown comparison value.",
                        location));
                    continue;
                }

                if (comparison >= 2 && !IsComparableType(property.Type, compilation))
                {
                    diagnostics.Add(CreateDiagnostic(
                        "RESULTCONTRACT004",
                        $"The '[ContractCompare]' rule on '{contract.ToDisplayString()}.{property.Name}' requires a comparable property type for ordering comparisons.",
                        location));
                    continue;
                }

                var metadata = ReadMetadata(compareAttribute);
                var message = metadata.Message ?? DefaultCompareMessage(comparison, otherName);
                var code = metadata.Code ?? "Contract.Compare";
                var compareId = nextId++;
                var suffix = compareId.ToString(CultureInfo.InvariantCulture);
                var otherVariable = "__other" + suffix;
                var propertyTypeName = property.Type.ToDisplayString(TypeFormat);
                var leftExpression = valueVariable + (NeedsNullForgiving(property.Type) ? "!" : "");
                var rightExpression = otherVariable + (NeedsNullForgiving(otherProperty.Type) ? "!" : "");

                Emit(12, "{");
                EmitCancellationCheck(16);
                Emit(16, "var " + otherVariable + " = " + ReadProperty(otherProperty, contract) + ";");
                EmitCancellationCheck(16);

                if (comparison <= 1)
                {
                    var equalVariable = "__equal" + suffix;
                    Emit(16, "var " + equalVariable + " = global::System.Collections.Generic.EqualityComparer<"
                        + propertyTypeName + ">.Default.Equals(" + leftExpression + ", " + rightExpression + ");");
                    EmitCancellationCheck(16);
                    Emit(16, "if (" + (comparison == 0 ? "!" + equalVariable : equalVariable) + ")");
                    Emit(16, "{");
                    AddIssue(20, property.Name, message, code);
                    Emit(16, "}");
                }
                else
                {
                    var comparisonVariable = "__comparison" + suffix;
                    Emit(16, "var " + comparisonVariable + " = global::System.Collections.Generic.Comparer<"
                        + propertyTypeName + ">.Default.Compare(" + leftExpression + ", " + rightExpression + ");");
                    EmitCancellationCheck(16);
                    var condition = comparison switch
                    {
                        2 => comparisonVariable + " >= 0",
                        3 => comparisonVariable + " > 0",
                        4 => comparisonVariable + " <= 0",
                        _ => comparisonVariable + " < 0",
                    };
                    Emit(16, "if (" + condition + ")");
                    Emit(16, "{");
                    AddIssue(20, property.Name, message, code);
                    Emit(16, "}");
                }

                Emit(12, "}");
            }

            foreach (var ruleAttribute in ruleAttributes)
            {
                var location = AttributeLocation(ruleAttribute, propertyLocation, cancellationToken);
                var ruleType = ruleAttribute.ConstructorArguments.Length > 0
                    ? ruleAttribute.ConstructorArguments[0].Value as INamedTypeSymbol
                    : null;
                var inject = ReadInject(ruleAttribute);
                var invalidReason = ValidateRuleType(ruleType, property.Type, compilation, inject);
                if (invalidReason is not null)
                {
                    diagnostics.Add(CreateDiagnostic(
                        "RESULTCONTRACT005",
                        $"The '[ContractRule]' rule on '{contract.ToDisplayString()}.{property.Name}' is invalid: {invalidReason}",
                        location));
                    continue;
                }

                var ruleIndex = nextRule++;
                var ruleSuffix = ruleIndex.ToString(CultureInfo.InvariantCulture);
                var ruleTypeName = ruleType!.ToDisplayString(TypeFormat);
                var propertyTypeName = property.Type.ToDisplayString(TypeFormat);
                var isAsyncRule = ImplementsRuleInterface(
                    ruleType,
                    AsyncRuleInterfaceMetadataName,
                    property.Type,
                    compilation);
                var ruleInterface = isAsyncRule
                    ? "global::ResulTus.Contracts.IAsyncContractRule<"
                    : "global::ResulTus.Contracts.IContractRule<";

                if (inject)
                {
                    fields.Append("    private readonly ").Append(ruleInterface)
                        .Append(propertyTypeName).Append("> __rule").Append(ruleSuffix).Append(";\n");
                    if (ctorParameters.Length > 0)
                    {
                        ctorParameters.Append(", ");
                    }

                    ctorParameters.Append(ruleTypeName).Append(" rule").Append(ruleSuffix);
                    ctorAssignments.Append("        __rule").Append(ruleSuffix)
                        .Append(" = rule").Append(ruleSuffix).Append(";\n");
                }
                else
                {
                    fields.Append("    private static readonly ").Append(ruleInterface)
                        .Append(propertyTypeName).Append("> __rule").Append(ruleSuffix)
                        .Append(" = new ").Append(ruleTypeName).Append("();\n");
                }

                var metadata = ReadMetadata(ruleAttribute);
                var fallbackMessage = metadata.Message ?? "The value is invalid.";
                var code = metadata.Code ?? "Contract.Rule";
                var ruleId = nextId++;
                var ruleIdSuffix = ruleId.ToString(CultureInfo.InvariantCulture);
                var argument = valueVariable + (NeedsNullForgiving(property.Type) ? "!" : "");

                Emit(12, "{");
                EmitCancellationCheck(16);
                if (isAsyncRule)
                {
                    Emit(16, "var __outcome" + ruleIdSuffix + " = await __rule" + ruleSuffix
                        + ".TryValidateAsync(" + argument + ", cancellationToken).ConfigureAwait(false);");
                    EmitCancellationCheck(16);
                    Emit(16, "if (!__outcome" + ruleIdSuffix + ".IsValid)");
                    Emit(16, "{");
                    Emit(20, "__issues.Add(new global::ResulTus.Validation.ValidationIssue("
                        + Literal(property.Name) + ", __outcome" + ruleIdSuffix + ".ErrorMessage ?? "
                        + Literal(fallbackMessage) + ", " + Literal(code) + "));");
                    Emit(16, "}");
                }
                else
                {
                    Emit(16, "if (!__rule" + ruleSuffix + ".TryValidate(" + argument + ", out var __message"
                        + ruleIdSuffix + "))");
                    Emit(16, "{");
                    Emit(20, "__issues.Add(new global::ResulTus.Validation.ValidationIssue("
                        + Literal(property.Name) + ", __message" + ruleIdSuffix + " ?? "
                        + Literal(fallbackMessage) + ", " + Literal(code) + "));");
                    Emit(16, "}");
                    EmitCancellationCheck(16);
                }

                Emit(12, "}");
            }

            if (directContract is not null)
            {
                var validatorReceiver = ChildReceiver(directContract, directRequirements.RequiresInjection);
                var nestedId = nextId++;
                var nestedSuffix = nestedId.ToString(CultureInfo.InvariantCulture);
                if (MayBeReferenceType(property.Type) || IsNullableValueType(property.Type))
                {
                    Emit(12, "{");
                    Emit(16, "if (" + valueVariable + " is { } __inner" + nestedSuffix + ")");
                    Emit(16, "{");
                    EmitNestedValidation(
                        20,
                        validatorReceiver,
                        "__inner" + nestedSuffix,
                        Literal(property.Name),
                        nestedId,
                        directRequirements.RequiresAsync);
                    Emit(16, "}");
                    Emit(12, "}");
                }
                else
                {
                    Emit(12, "{");
                    EmitNestedValidation(
                        16,
                        validatorReceiver,
                        valueVariable,
                        Literal(property.Name),
                        nestedId,
                        directRequirements.RequiresAsync);
                    Emit(12, "}");
                }
            }
            else if (elementContract is not null)
            {
                var validatorReceiver = ChildReceiver(elementContract, elementRequirements.RequiresInjection);
                var collectionId = nextId++;
                var collectionSuffix = collectionId.ToString(CultureInfo.InvariantCulture);
                var collectionVariable = "__collection" + collectionSuffix;
                var indexVariable = "__index" + collectionSuffix;
                var elementVariable = "__element" + collectionSuffix;
                var prefixVariable = "__prefix" + collectionSuffix;

                Emit(12, "{");
                if (MayBeReferenceType(property.Type))
                {
                    Emit(16, "if (" + valueVariable + " is { } " + collectionVariable + ")");
                    Emit(16, "{");
                }
                else
                {
                    Emit(16, "var " + collectionVariable + " = " + valueVariable + ";");
                }

                var baseIndent = MayBeReferenceType(property.Type) ? 20 : 16;
                Emit(baseIndent, "var " + indexVariable + " = 0;");
                Emit(baseIndent, "foreach (var " + elementVariable + " in " + collectionVariable + ")");
                Emit(baseIndent, "{");
                EmitCancellationCheck(baseIndent + 4);
                Emit(baseIndent + 4, "var " + prefixVariable + " = " + Literal(property.Name + "[")
                    + " + " + indexVariable
                    + ".ToString(global::System.Globalization.CultureInfo.InvariantCulture) + "
                    + Literal("]") + ";");

                if (elementType!.IsReferenceType || IsNullableValueType(elementType))
                {
                    Emit(baseIndent + 4, "if (" + elementVariable + " is { } __inner" + collectionSuffix + ")");
                    Emit(baseIndent + 4, "{");
                    EmitNestedValidation(
                        baseIndent + 8,
                        validatorReceiver,
                        "__inner" + collectionSuffix,
                        prefixVariable,
                        collectionId,
                        elementRequirements.RequiresAsync);
                    Emit(baseIndent + 4, "}");
                }
                else
                {
                    EmitNestedValidation(
                        baseIndent + 4,
                        validatorReceiver,
                        elementVariable,
                        prefixVariable,
                        collectionId,
                        elementRequirements.RequiresAsync);
                }

                Emit(baseIndent + 4, indexVariable + "++;");
                Emit(baseIndent, "}");
                EmitCancellationCheck(baseIndent);

                if (MayBeReferenceType(property.Type))
                {
                    Emit(16, "}");
                }

                Emit(12, "}");
            }

            Emit(8, "}");
            Emit(8, string.Empty);
        }

        if (diagnostics.Count > 0)
        {
            return new ContractCandidate(null, diagnostics.ToImmutableArray());
        }

        var header = new StringBuilder();
        header.Append("// <auto-generated/>\n");
        header.Append("#pragma warning disable CS1591\n");
        header.Append("#nullable enable\n\n");
        if (namespaceName is not null)
        {
            header.Append("namespace ").Append(namespaceName).Append(";\n\n");
        }

        for (var depth = 0; depth < containers.Length; depth++)
        {
            var declaration = new StringBuilder();
            AppendContainerDeclaration(declaration, containers[depth]);
            AppendIndented(header, declaration.ToString(), depth * 4);
        }

        var source = new StringBuilder();
        source.Append(accessibility).Append(" sealed class ").Append(declaredValidatorTypeName).Append(" : ");
        if (hasAsyncRules)
        {
            source.Append(AsyncValidatorInterfaceName).Append('<').Append(contractTypeName).Append(">\n");
        }
        else
        {
            source.Append("global::ResulTus.Contracts.IContractValidator<").Append(contractTypeName).Append(">\n");
        }

        AppendTypeConstraints(source, contract);
        source.Append("{\n");

        if (!hasDiRules)
        {
            source.Append("    public static readonly ").Append(declaredValidatorTypeName).Append(" Instance = new ")
                .Append(declaredValidatorTypeName).Append("();\n\n");
        }

        if (fields.Length > 0)
        {
            source.Append(fields).Append('\n');
        }

        if (hasDiRules)
        {
            if (childParameters.Length > 0)
            {
                if (ctorParameters.Length > 0)
                {
                    ctorParameters.Append(", ");
                }

                ctorParameters.Append(childParameters);
                ctorAssignments.Append(childAssignments);
            }

            source.Append("    public ").Append(validatorName).Append('(').Append(ctorParameters)
                .Append(")\n    {\n").Append(ctorAssignments).Append("    }\n\n");
        }

        if (hasAsyncRules)
        {
            source.Append("    public async global::System.Threading.Tasks.ValueTask<").Append(resultType)
                .Append("> ValidateAsync(").Append(contractTypeName)
                .Append(" instance, global::System.Threading.CancellationToken cancellationToken)\n    {\n");
        }
        else
        {
            source.Append("    public ").Append(resultType).Append(" Validate(").Append(contractTypeName)
                .Append(" instance)\n    {\n");
        }
        if (!contract.IsValueType)
        {
            source.Append("        global::System.ArgumentNullException.ThrowIfNull(instance);\n");
        }

        if (hasAsyncRules)
        {
            source.Append("        cancellationToken.ThrowIfCancellationRequested();\n");
        }

        source.Append("        var __issues = new global::System.Collections.Generic.List<global::ResulTus.Validation.ValidationIssue>();\n\n");
        source.Append(body);
        if (hasAsyncRules)
        {
            source.Append("        cancellationToken.ThrowIfCancellationRequested();\n");
        }

        source.Append("        return __issues.Count == 0\n");
        source.Append("            ? ").Append(resultType).Append(".Success(instance)\n");
        source.Append("            : ").Append(resultType)
            .Append(".Failure(new global::ResulTus.Validation.ValidationErrors(__issues));\n");
        source.Append("    }\n}\n");

        AppendIndented(header, source.ToString(), containers.Length * 4);
        for (var depth = containers.Length - 1; depth >= 0; depth--)
        {
            header.Append(' ', depth * 4).Append("}\n");
        }

        // Separate namespace and containing-type identities so neither a namespace with a
        // container's spelling nor a different container arity can collide with a nested hint.
        var hintPrefix = containers.Length == 0
            ? namespaceMetadataName
            : "nested/" + (namespaceMetadataName.Length == 0 ? "global" : "namespace." + namespaceMetadataName.TrimEnd('.'))
                + "/" + string.Join("/", containers.Select(static type => type.Name + HintArity(type))) + "/";
        var hintName = hintPrefix + validatorName + HintArity(contract) + ".g.cs";
        return new ContractCandidate(
            new ContractModel(hintName, header.ToString()),
            ImmutableArray<ContractDiagnostic>.Empty);
    }

    private static ContractDiagnostic CreateDiagnostic(string code, string message, Location location)
    {
        var lineSpan = location.GetLineSpan();
        return new ContractDiagnostic(code, message, location.SourceTree?.FilePath, location.SourceSpan, lineSpan.Span);
    }

    private static Location AttributeLocation(AttributeData attribute, Location fallback, CancellationToken cancellationToken)
        => attribute.ApplicationSyntaxReference?.GetSyntax(cancellationToken).GetLocation() ?? fallback;

    private static bool IsAttribute(AttributeData attribute, string metadataName)
        => attribute.AttributeClass?.ToDisplayString() == metadataName;

    private static (string? Message, string? Code) ReadMetadata(AttributeData attribute)
    {
        string? message = null;
        string? code = null;

        foreach (var argument in attribute.NamedArguments)
        {
            if (argument.Key == "Message" && !argument.Value.IsNull)
            {
                message = argument.Value.Value as string;
            }
            else if (argument.Key == "Code" && !argument.Value.IsNull)
            {
                code = argument.Value.Value as string;
            }
        }

        return (message, code);
    }

    private static int ReadInt(AttributeData attribute, int index, int fallback = 0)
    {
        if (attribute.ConstructorArguments.Length > index)
        {
            var value = attribute.ConstructorArguments[index].Value;
            switch (value)
            {
                case int integer:
                    return integer;
                case short shortValue:
                    return shortValue;
                case byte byteValue:
                    return byteValue;
                case sbyte signedByte:
                    return signedByte;
                case long longValue:
                    return (int)longValue;
                case uint unsignedInteger:
                    return (int)unsignedInteger;
                default:
                    if (value is not null && value.GetType().IsEnum)
                    {
                        return Convert.ToInt32(value, CultureInfo.InvariantCulture);
                    }

                    break;
            }
        }

        return fallback;
    }

    private static string DefaultCompareMessage(int comparison, string otherProperty) => comparison switch
    {
        0 => $"The value must be equal to '{otherProperty}'.",
        1 => $"The value must not be equal to '{otherProperty}'.",
        2 => $"The value must be less than '{otherProperty}'.",
        3 => $"The value must be less than or equal to '{otherProperty}'.",
        4 => $"The value must be greater than '{otherProperty}'.",
        5 => $"The value must be greater than or equal to '{otherProperty}'.",
        _ => "The value is invalid.",
    };

    private static (bool RequiresAsync, bool RequiresInjection) AnalyzeContract(
        INamedTypeSymbol contract,
        Compilation compilation,
        HashSet<INamedTypeSymbol> visiting)
    {
        if (!visiting.Add(contract.OriginalDefinition))
        {
            return (false, false);
        }

        var requiresAsync = false;
        var requiresInjection = false;
        try
        {
            foreach (var property in GetContractProperties(contract))
            {
                if (!CanReadProperty(property, compilation, contract.ContainingAssembly))
                {
                    continue;
                }

                foreach (var (ruleAttribute, _) in GetValidationRules(property).Where(rule => IsAttribute(rule.Attribute, RuleAttributeName)))
                {
                    var ruleType = ruleAttribute.ConstructorArguments.Length > 0
                        ? ruleAttribute.ConstructorArguments[0].Value as INamedTypeSymbol
                        : null;
                    if (ruleType is null)
                    {
                        continue;
                    }

                    if (ImplementsRuleInterface(ruleType, AsyncRuleInterfaceMetadataName, property.Type, compilation))
                    {
                        requiresAsync = true;
                    }

                    if (ReadInject(ruleAttribute))
                    {
                        requiresInjection = true;
                    }
                }

                var nestedContract = NestedContract(property.Type);
                if (nestedContract is not null)
                {
                    var nested = AnalyzeContract(nestedContract, compilation, visiting);
                    if (nested.RequiresInjection || (IsValidContractShape(nestedContract) && !HasGenericScope(nestedContract)))
                    {
                        requiresAsync |= nested.RequiresAsync;
                        requiresInjection |= nested.RequiresInjection;
                    }
                }
            }
        }
        finally
        {
            visiting.Remove(contract.OriginalDefinition);
        }

        return (requiresAsync, requiresInjection);
    }

    private static INamedTypeSymbol? NestedContract(ITypeSymbol propertyType)
    {
        if (UnwrapNullable(propertyType) is INamedTypeSymbol direct && IsContractType(direct))
        {
            return direct;
        }

        return GetEnumerableElementType(propertyType) is { } element
            && UnwrapNullable(element) is INamedTypeSymbol nested && IsContractType(nested)
            ? nested
            : null;
    }

    private static string? InjectedChildConstructionError(
        INamedTypeSymbol parent,
        INamedTypeSymbol child,
        Compilation compilation)
    {
        var visiting = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default) { parent.OriginalDefinition };
        return CheckChild(parent, child);

        string? CheckChild(INamedTypeSymbol owner, INamedTypeSymbol dependency)
        {
            if (!visiting.Add(dependency.OriginalDefinition))
            {
                return "the generated child validator constructor dependencies contain a cycle.";
            }

            try
            {
                if (!SymbolEqualityComparer.Default.Equals(dependency.ContainingAssembly, compilation.Assembly)
                    || !IsValidContractShape(dependency)
                    || !compilation.IsSymbolAccessibleWithin(dependency, compilation.Assembly)
                    || (IsPublicType(owner) && !IsPublicType(dependency)))
                {
                    return "the child must be an accessible contract generated in the same compilation, with a compatible constructor parameter accessibility.";
                }

                var definition = dependency.OriginalDefinition;
                var validatorName = definition.Name + "Validator";
                var containers = ContainingTypes(definition).ToArray();
                var metadataName = NamespaceMetadataName(definition.ContainingNamespace)
                    + (containers.Length == 0 ? string.Empty : string.Join("+", containers.Select(static type => type.MetadataName)) + "+")
                    + validatorName + MetadataArity(definition);
                if (compilation.Assembly.GetTypeByMetadataName(metadataName) is not null
                    || compilation.GetTypeByMetadataName(metadataName) is not null
                    || definition.ContainingType is { } container
                        && (container.Name == validatorName || container.GetMembers(validatorName).Any(member =>
                            member is not INamedTypeSymbol named || named.Arity == definition.Arity))
                    || containers.Append(definition).Any(type => type.TypeParameters.Any(parameter =>
                        IsReservedTypeParameter(parameter.Name, validatorName))))
                {
                    return "the generated child validator name or type parameter is unavailable.";
                }

                foreach (var property in GetContractProperties(dependency))
                {
                    var injectedRules = GetValidationRules(property)
                        .Where(rule => IsAttribute(rule.Attribute, RuleAttributeName) && ReadInject(rule.Attribute));
                    if (!CanReadProperty(property, compilation, dependency.ContainingAssembly))
                    {
                        if (injectedRules.Any())
                        {
                            return "an injected child rule is declared on an inaccessible property.";
                        }

                        continue;
                    }

                    foreach (var (attribute, _) in injectedRules)
                    {
                        var rule = attribute.ConstructorArguments.Length > 0
                            ? attribute.ConstructorArguments[0].Value as INamedTypeSymbol
                            : null;
                        var invalid = ValidateRuleType(rule, property.Type, compilation, inject: true);
                        if (invalid is not null || (rule is not null && IsPublicType(dependency) && !IsPublicType(rule)))
                        {
                            return invalid ?? "an injected child rule is not accessible in its generated constructor signature.";
                        }
                    }

                    var nested = NestedContract(property.Type);
                    if (nested is not null && AnalyzeContract(nested, compilation,
                            new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default)).RequiresInjection)
                    {
                        var error = CheckChild(dependency, nested);
                        if (error is not null)
                        {
                            return error;
                        }
                    }
                }

                return null;
            }
            finally
            {
                visiting.Remove(dependency.OriginalDefinition);
            }
        }
    }

    private static bool IsPublicType(ITypeSymbol type)
        => type switch
        {
            ITypeParameterSymbol => true,
            IArrayTypeSymbol array => IsPublicType(array.ElementType),
            INamedTypeSymbol named => named.DeclaredAccessibility == Accessibility.Public
                && (named.ContainingType is null || IsPublicType(named.ContainingType))
                && named.TypeArguments.All(IsPublicType),
            _ => false,
        };

    private static IEnumerable<IPropertySymbol> EnumerateProperties(INamedTypeSymbol contract)
    {
        for (var current = contract; current is not null; current = current.BaseType)
        {
            foreach (var property in current.GetMembers().OfType<IPropertySymbol>())
            {
                if (!property.IsStatic && !property.IsIndexer)
                {
                    yield return property;
                }
            }
        }
    }

    private static IEnumerable<IPropertySymbol> GetContractProperties(INamedTypeSymbol contract)
        => EnumerateProperties(contract)
            .GroupBy(static property => property.Name, StringComparer.Ordinal)
            .Select(static group => group.First());

    private static IPropertySymbol RootProperty(IPropertySymbol property)
        => property.OverriddenProperty is { } parent ? RootProperty(parent) : property;

    private static bool HasNestedContract(ITypeSymbol type)
        => IsContractType(UnwrapNullable(type))
            || (GetEnumerableElementType(type) is { } element && IsContractType(UnwrapNullable(element)));

    private static bool CanReadProperty(IPropertySymbol property, Compilation compilation, IAssemblySymbol validatorAssembly)
        => IsAccessible(property.DeclaredAccessibility)
            && property.GetMethod is { } getter
            && compilation.IsSymbolAccessibleWithin(getter, validatorAssembly);

    private static IEnumerable<(AttributeData Attribute, IPropertySymbol Declaration)> GetValidationRules(IPropertySymbol property)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var current = property; current is not null; current = current.OverriddenProperty)
        {
            // The nearest declaration of each validation attribute kind wins. Repeatable
            // attributes of that kind on the same declaration are all kept.
            foreach (var group in current.GetAttributes()
                .GroupBy(static attribute => attribute.AttributeClass?.ToDisplayString(), StringComparer.Ordinal))
            {
                if (group.Key is RequiredAttributeName or MinLengthAttributeName or MaxLengthAttributeName
                    or RangeAttributeName or CompareAttributeName or RuleAttributeName
                    && seen.Add(group.Key))
                {
                    foreach (var attribute in group)
                    {
                        yield return (attribute, current);
                    }
                }
            }
        }
    }

    private static bool ReadInject(AttributeData attribute)
    {
        foreach (var argument in attribute.NamedArguments)
        {
            if (argument.Key == "Inject" && argument.Value.Value is bool value)
            {
                return value;
            }
        }

        return false;
    }

    private static bool ImplementsRuleInterface(
        INamedTypeSymbol ruleType,
        string metadataName,
        ITypeSymbol propertyType,
        Compilation compilation)
    {
        var ruleInterface = compilation.GetTypeByMetadataName(metadataName);
        if (ruleInterface is null)
        {
            return false;
        }

        return compilation.ClassifyConversion(ruleType, ruleInterface.Construct(propertyType)).IsImplicit;
    }

    private static string? ValidateRuleType(
        INamedTypeSymbol? ruleType,
        ITypeSymbol propertyType,
        Compilation compilation,
        bool inject)
    {
        if (ruleType is null)
        {
            return "the rule type argument is missing.";
        }

        if (ruleType.TypeKind is not (TypeKind.Class or TypeKind.Struct)
            || ruleType.IsStatic
            || ruleType.IsAbstract)
        {
            return $"'{ruleType.ToDisplayString()}' must be a non-static, non-abstract class or struct.";
        }

        if (ruleType.TypeParameters.Length > 0)
        {
            return $"'{ruleType.ToDisplayString()}' must not be generic.";
        }

        if (inject && ruleType.TypeKind != TypeKind.Class)
        {
            return $"'{ruleType.ToDisplayString()}' must be a class when Inject is true.";
        }

        if (!compilation.IsSymbolAccessibleWithin(ruleType, compilation.Assembly))
        {
            return $"'{ruleType.ToDisplayString()}' is not accessible from the generated validator.";
        }

        if (ruleType.TypeKind == TypeKind.Class)
        {
            if (inject)
            {
                if (!ruleType.InstanceConstructors.Any(ctor =>
                        compilation.IsSymbolAccessibleWithin(ctor, compilation.Assembly)))
                {
                    return $"'{ruleType.ToDisplayString()}' must have an accessible constructor when Inject is true.";
                }
            }
            else if (!ruleType.InstanceConstructors.Any(ctor =>
                ctor.Parameters.Length == 0
                && compilation.IsSymbolAccessibleWithin(ctor, compilation.Assembly)))
            {
                return $"'{ruleType.ToDisplayString()}' must have an accessible parameterless constructor.";
            }
        }

        if (ImplementsRuleInterface(ruleType, RuleInterfaceMetadataName, propertyType, compilation)
            || ImplementsRuleInterface(ruleType, AsyncRuleInterfaceMetadataName, propertyType, compilation))
        {
            return null;
        }

        return $"'{ruleType.ToDisplayString()}' must implement 'IContractRule<{propertyType.ToDisplayString()}>' or 'IAsyncContractRule<{propertyType.ToDisplayString()}>'.";
    }

    private static string NamespaceMetadataName(INamespaceSymbol symbol)
        => symbol.IsGlobalNamespace
            ? string.Empty
            : NamespaceMetadataName(symbol.ContainingNamespace!) + symbol.MetadataName + ".";

    private static string EscapeIdentifier(string name)
        => SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None || SyntaxFacts.GetContextualKeywordKind(name) != SyntaxKind.None
            ? "@" + name
            : name;

    private static bool IsReservedTypeParameter(string name, string validatorName)
        => name == validatorName || name is "Instance" or "Validate" or "ValidateAsync" or "instance" or "cancellationToken"
            || name.StartsWith("__", StringComparison.Ordinal)
            || (name.StartsWith("rule", StringComparison.Ordinal) && name.Length > 4
                && name.Skip(4).All(static character => character is >= '0' and <= '9'));

    private static string TypeParameterList(INamedTypeSymbol type)
        => type.Arity == 0
            ? string.Empty
            : "<" + string.Join(", ", type.TypeParameters.Select(static parameter => EscapeIdentifier(parameter.Name))) + ">";

    private static void AppendTypeConstraints(StringBuilder source, INamedTypeSymbol type)
    {
        foreach (var parameter in type.TypeParameters)
        {
            var constraints = new List<string>();
            if (parameter.HasUnmanagedTypeConstraint)
            {
                constraints.Add("unmanaged");
            }
            else if (parameter.HasValueTypeConstraint)
            {
                constraints.Add("struct");
            }
            else if (parameter.HasReferenceTypeConstraint)
            {
                constraints.Add(parameter.ReferenceTypeConstraintNullableAnnotation == NullableAnnotation.Annotated ? "class?" : "class");
            }
            else if (parameter.HasNotNullConstraint)
            {
                constraints.Add("notnull");
            }

            for (var index = 0; index < parameter.ConstraintTypes.Length; index++)
            {
                var constraint = parameter.ConstraintTypes[index]
                    .WithNullableAnnotation(parameter.ConstraintNullableAnnotations[index]);
                constraints.Add(constraint.ToDisplayString(ReceiverFormat));
            }

            if (parameter.HasConstructorConstraint && !parameter.HasValueTypeConstraint && !parameter.HasUnmanagedTypeConstraint)
            {
                constraints.Add("new()");
            }

            if (constraints.Count > 0)
            {
                source.Append("    where ").Append(EscapeIdentifier(parameter.Name)).Append(" : ")
                    .Append(string.Join(", ", constraints)).Append('\n');
            }
        }
    }

    private static bool IsValidContractShape(INamedTypeSymbol type)
        => IsValidTypeShape(type)
            && !type.IsStatic
            && (type.ContainingType is null || IsAccessible(type.DeclaredAccessibility))
            && ContainingTypes(type).All(static container => IsValidTypeShape(container)
                && IsAccessible(container.DeclaredAccessibility)
                && container.DeclaringSyntaxReferences.All(static reference =>
                    reference.GetSyntax() is TypeDeclarationSyntax declaration
                    && declaration.Modifiers.Any(SyntaxKind.PartialKeyword)));

    private static bool IsValidTypeShape(INamedTypeSymbol type)
        => type.TypeKind is TypeKind.Class or TypeKind.Struct
            && !type.IsRefLikeType
            && !type.TypeParameters.Any(static parameter => parameter.AllowsRefLikeType)
            && !type.IsFileLocal;

    private static IEnumerable<INamedTypeSymbol> ContainingTypes(INamedTypeSymbol type)
    {
        var containers = new Stack<INamedTypeSymbol>();
        for (var container = type.ContainingType; container is not null; container = container.ContainingType)
        {
            containers.Push(container);
        }

        return containers;
    }

    private static bool HasGenericScope(INamedTypeSymbol type)
        => type.Arity > 0 || ContainingTypes(type).Any(static container => container.Arity > 0);

    private static string MetadataArity(INamedTypeSymbol type)
        => type.Arity == 0 ? string.Empty : "`" + IntLiteral(type.Arity);

    private static string HintArity(INamedTypeSymbol type)
        => type.Arity == 0 ? string.Empty : ".arity" + IntLiteral(type.Arity);

    private static string AccessibilityText(Accessibility accessibility) => accessibility switch
    {
        Accessibility.Public => "public",
        Accessibility.ProtectedOrInternal => "protected internal",
        _ => "internal",
    };

    private static void AppendContainerDeclaration(StringBuilder source, INamedTypeSymbol container)
    {
        source.Append(AccessibilityText(container.DeclaredAccessibility)).Append(' ');
        if (container.IsStatic)
        {
            source.Append("static ");
        }
        else if (container.IsReadOnly)
        {
            source.Append("readonly ");
        }

        source.Append("partial ");
        if (container.IsRecord)
        {
            source.Append(container.IsValueType ? "record struct " : "record ");
        }
        else
        {
            source.Append(container.IsValueType ? "struct " : "class ");
        }

        source.Append(EscapeIdentifier(container.Name)).Append(TypeParameterList(container)).Append('\n');
        AppendTypeConstraints(source, container);
        source.Append("{\n");
    }

    private static void AppendIndented(StringBuilder target, string value, int indentation)
    {
        if (indentation == 0)
        {
            target.Append(value);
            return;
        }

        var lines = value.Split('\n');
        for (var index = 0; index < lines.Length - 1; index++)
        {
            var line = lines[index];
            if (line.Length > 0)
            {
                target.Append(' ', indentation).Append(line);
            }

            target.Append('\n');
        }
    }

    private static string NamespaceSourceName(INamespaceSymbol symbol)
        => symbol.ContainingNamespace is { IsGlobalNamespace: false } parent
            ? NamespaceSourceName(parent) + "." + EscapeIdentifier(symbol.Name)
            : EscapeIdentifier(symbol.Name);

    private static bool IsAccessible(Accessibility accessibility)
        => accessibility is Accessibility.Public or Accessibility.Internal or Accessibility.ProtectedOrInternal;

    private static bool IsContractType(ITypeSymbol type)
    {
        if (type is not INamedTypeSymbol named)
        {
            return false;
        }

        foreach (var attribute in named.GetAttributes())
        {
            if (attribute.AttributeClass?.ToDisplayString() == ContractAttributeName)
            {
                return true;
            }
        }

        return false;
    }

    private static ITypeSymbol UnwrapNullable(ITypeSymbol type)
        => type is INamedTypeSymbol named
            && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T
            ? named.TypeArguments[0]
            : type;

    private static bool IsNullableValueType(ITypeSymbol type)
        => type is INamedTypeSymbol named
            && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;

    private static bool MayBeReferenceType(ITypeSymbol type)
        => type.IsReferenceType || (type is ITypeParameterSymbol && !type.IsValueType);

    private static bool NeedsNullForgiving(ITypeSymbol type)
        => MayBeReferenceType(type) && type.NullableAnnotation == NullableAnnotation.Annotated;

    private static ITypeSymbol? GetEnumerableElementType(ITypeSymbol type)
    {
        if (type.SpecialType == SpecialType.System_String)
        {
            return null;
        }

        if (type is IArrayTypeSymbol array)
        {
            return array.Rank == 1 ? array.ElementType : null;
        }

        if (type is INamedTypeSymbol named
            && named.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T)
        {
            return named.TypeArguments[0];
        }

        foreach (var implemented in type.AllInterfaces)
        {
            if (implemented.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T)
            {
                return implemented.TypeArguments[0];
            }
        }

        return null;
    }

    private static string? GetCountMember(ITypeSymbol type)
    {
        if (type.SpecialType == SpecialType.System_String)
        {
            return "Length";
        }

        if (type is IArrayTypeSymbol array)
        {
            return array.Rank == 1 ? "Length" : null;
        }

        if (HasInt32Property(type, "Count"))
        {
            return "Count";
        }

        if (HasInt32Property(type, "Length"))
        {
            return "Length";
        }

        return null;
    }

    private static bool HasInt32Property(ITypeSymbol type, string name)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            foreach (var member in current.GetMembers(name))
            {
                if (member is IPropertySymbol { IsStatic: false } property
                    && property.Type.SpecialType == SpecialType.System_Int32)
                {
                    return true;
                }
            }
        }

        foreach (var implemented in type.AllInterfaces)
        {
            foreach (var member in implemented.GetMembers(name))
            {
                if (member is IPropertySymbol { IsStatic: false } property
                    && property.Type.SpecialType == SpecialType.System_Int32)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsNumericType(ITypeSymbol type)
    {
        var unwrapped = UnwrapNullable(type);
        return unwrapped.SpecialType is SpecialType.System_SByte
            or SpecialType.System_Byte
            or SpecialType.System_Int16
            or SpecialType.System_UInt16
            or SpecialType.System_Int32
            or SpecialType.System_UInt32
            or SpecialType.System_Int64
            or SpecialType.System_UInt64
            or SpecialType.System_Single
            or SpecialType.System_Double
            or SpecialType.System_Decimal;
    }

    private static bool RangeBoundsFit(ITypeSymbol type, int minimum, int maximum)
    {
        var unwrapped = UnwrapNullable(type);
        return unwrapped.SpecialType switch
        {
            SpecialType.System_SByte => minimum >= sbyte.MinValue && maximum <= sbyte.MaxValue,
            SpecialType.System_Byte => minimum >= 0 && maximum <= byte.MaxValue,
            SpecialType.System_Int16 => minimum >= short.MinValue && maximum <= short.MaxValue,
            SpecialType.System_UInt16 => minimum >= 0 && maximum <= ushort.MaxValue,
            SpecialType.System_Int32 => true,
            SpecialType.System_UInt32 => minimum >= 0,
            SpecialType.System_Int64 => true,
            SpecialType.System_UInt64 => minimum >= 0,
            SpecialType.System_Single => true,
            SpecialType.System_Double => true,
            SpecialType.System_Decimal => true,
            _ => false,
        };
    }

    private static bool IsComparableType(ITypeSymbol type, Compilation compilation)
    {
        var unwrapped = UnwrapNullable(type);
        if (unwrapped is ITypeParameterSymbol)
        {
            var comparable = compilation.GetTypeByMetadataName("System.IComparable");
            var genericComparable = compilation.GetTypeByMetadataName("System.IComparable`1");
            return (comparable is not null && compilation.ClassifyConversion(unwrapped, comparable).IsImplicit)
                || (genericComparable is not null
                    && compilation.ClassifyConversion(unwrapped, genericComparable.Construct(unwrapped)).IsImplicit);
        }

        if (unwrapped.SpecialType == SpecialType.System_String || IsComparableSymbol(unwrapped))
        {
            return true;
        }

        foreach (var implemented in unwrapped.AllInterfaces)
        {
            if (IsComparableSymbol(implemented))
            {
                return true;
            }
        }

        return unwrapped.TypeKind == TypeKind.Enum;
    }

    private static bool IsComparableSymbol(ITypeSymbol type)
    {
        var name = type is INamedTypeSymbol named
            ? named.OriginalDefinition.ToDisplayString()
            : type.ToDisplayString();
        return name == "System.IComparable" || name == "System.IComparable<T>";
    }

    private static string ValidatorTypeName(INamedTypeSymbol contract)
    {
        var name = contract.Name + "Validator";
        if (contract.Arity > 0)
        {
            name += "<" + string.Join(", ", contract.TypeArguments.Select(argument => argument.ToDisplayString(TypeFormat))) + ">";
        }

        if (contract.ContainingType is { } container)
        {
            return container.ToDisplayString(TypeFormat) + "." + name;
        }

        return contract.ContainingNamespace.IsGlobalNamespace
            ? "global::" + name
            : "global::" + NamespaceSourceName(contract.ContainingNamespace) + "." + name;
    }

    private static string ReadProperty(IPropertySymbol property, INamedTypeSymbol contract)
    {
        var receiver = SymbolEqualityComparer.Default.Equals(property.ContainingType, contract)
            ? "instance"
            : "((" + property.ContainingType.ToDisplayString(ReceiverFormat) + ")instance)";
        return receiver + "." + MemberAccess(property);
    }

    private static string MemberAccess(IPropertySymbol property)
        => EscapeIdentifier(property.Name);

    private static string IntLiteral(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Literal(string value)
    {
        var builder = new StringBuilder(value.Length + 2);
        builder.Append('"');

        foreach (var character in value)
        {
            switch (character)
            {
                case '\\':
                    builder.Append("\\\\");
                    break;
                case '"':
                    builder.Append("\\\"");
                    break;
                case '\r':
                    builder.Append("\\r");
                    break;
                case '\n':
                    builder.Append("\\n");
                    break;
                case '\t':
                    builder.Append("\\t");
                    break;
                default:
                    builder.Append(character);
                    break;
            }
        }

        builder.Append('"');
        return builder.ToString();
    }
}
