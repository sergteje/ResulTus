// Copyright (c) ResulTus. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ResulTus.Mapper.SourceGenerators;

/// <summary>Extracts and renders the generated partial implementation for one <c>[Mapper]</c> class.</summary>
internal static class MapperExtraction
{
    private const string MapperAttributeName = "ResulTus.Mapper.MapperAttribute";
    private const string MapPropertyAttributeName = "ResulTus.Mapper.MapPropertyAttribute";
    private const string MapIgnoreSourceAttributeName = "ResulTus.Mapper.MapIgnoreSourceAttribute";
    private const string MapIgnoreTargetAttributeName = "ResulTus.Mapper.MapIgnoreTargetAttribute";
    private const string MapConditionAttributeName = "ResulTus.Mapper.MapConditionAttribute";
    private const string MapConverterAttributeName = "ResulTus.Mapper.MapConverterAttribute";
    private const string MapStrictSourceAttributeName = "ResulTus.Mapper.MapStrictSourceAttribute";
    private const string MapStrictTargetAttributeName = "ResulTus.Mapper.MapStrictTargetAttribute";
    private const string MapSkipNullAttributeName = "ResulTus.Mapper.MapSkipNullAttribute";

    /// <summary>Extracts one mapper declaration.</summary>
    /// <param name="context">The Roslyn context for the attributed declaration.</param>
    /// <param name="cancellationToken">Cancels the extraction.</param>
    /// <returns>The candidate, or <c>null</c> when the target is not a type declaration.</returns>
    public static MapperCandidate? Extract(
        GeneratorAttributeSyntaxContext context,
        CancellationToken cancellationToken)
    {
        if (context.TargetSymbol is not INamedTypeSymbol mapper
            || context.TargetNode is not TypeDeclarationSyntax syntax)
        {
            return null;
        }

        return new MapperExtractor(mapper, syntax, context.SemanticModel.Compilation, cancellationToken).Extract();
    }

    private sealed class MapperExtractor
    {
        private const int MaxFlattenSegments = 4;
        private static readonly SymbolDisplayFormat TypeFormat = SymbolDisplayFormat.FullyQualifiedFormat
            .WithMiscellaneousOptions(
                SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers
                | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

        private readonly INamedTypeSymbol _mapper;
        private readonly TypeDeclarationSyntax _syntax;
        private readonly Compilation _compilation;
        private readonly CancellationToken _cancellationToken;
        private readonly List<MapperDiagnostic> _diagnostics = new();
        private readonly List<ConverterInfo> _converters = new();
        private readonly Dictionary<string, MappingUnit> _helpers = new(StringComparer.Ordinal);
        private readonly List<MappingUnit> _helperOrder = new();
        private readonly Dictionary<string, string> _collectionHelpers = new(StringComparer.Ordinal);
        private readonly List<(string Name, string Body)> _collectionHelperOrder = new();
        private readonly HashSet<string> _recursiveHelpers = new(StringComparer.Ordinal);
        private readonly HashSet<string> _graphHelpers = new(StringComparer.Ordinal);
        private int _collectionHelperCounter;
        private int _variableCounter;
        private readonly HashSet<string> _reservedVariables = new(StringComparer.Ordinal);
        private List<(INamedTypeSymbol Source, INamedTypeSymbol Target)>? _projectionAncestors;

        internal MapperExtractor(
            INamedTypeSymbol mapper,
            TypeDeclarationSyntax syntax,
            Compilation compilation,
            CancellationToken cancellationToken)
        {
            _mapper = mapper;
            _syntax = syntax;
            _compilation = compilation;
            _cancellationToken = cancellationToken;
        }

        internal MapperCandidate Extract()
        {
            var typeLocation = _syntax.Identifier.GetLocation();

            if (!IsValidMapperShape(out var shapeReason))
            {
                Report(
                    MapperDiagnosticIds.MapperShape,
                    $"The '[Mapper]' type '{_mapper.ToDisplayString()}' {shapeReason}.",
                    typeLocation);
                return new MapperCandidate(null, _diagnostics.ToImmutableArray());
            }

            CollectConverters();

            var mappingMethods = new List<IMethodSymbol>();
            foreach (var member in _mapper.GetMembers())
            {
                _cancellationToken.ThrowIfCancellationRequested();
                if (member is not IMethodSymbol method || !IsMappingMethodDefinition(method))
                {
                    continue;
                }

                if (HasAttribute(method, MapConverterAttributeName))
                {
                    continue;
                }

                mappingMethods.Add(method);
            }

            mappingMethods.Sort(static (left, right) =>
            {
                var byName = string.CompareOrdinal(left.Name, right.Name);
                if (byName != 0)
                {
                    return byName;
                }

                var bySource = string.CompareOrdinal(
                    left.Parameters.Length == 0 ? string.Empty : left.Parameters[0].Type.ToDisplayString(),
                    right.Parameters.Length == 0 ? string.Empty : right.Parameters[0].Type.ToDisplayString());
                return bySource != 0 ? bySource : string.CompareOrdinal(left.ToDisplayString(), right.ToDisplayString());
            });

            var implementations = new List<(IMethodSymbol Method, TopLevelBody Body)>();
            foreach (var method in mappingMethods)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                var methodLocation = MethodLocation(method);
                if (!IsValidMappingMethod(method, out var methodReason))
                {
                    Report(
                        MapperDiagnosticIds.MethodShape,
                        $"The mapping method '{_mapper.ToDisplayString()}.{method.ToDisplayString()}' {methodReason}.",
                        methodLocation);
                    continue;
                }

                _reservedVariables.Clear();
                foreach (var parameter in method.Parameters)
                {
                    _reservedVariables.Add(parameter.Name);
                }

                var config = ReadMethodConfig(method, methodLocation);
                var body = HasAttribute(method, "ResulTus.Mapper.MapFallibleAttribute")
                    ? BuildFallibleBody(method, config, methodLocation)
                    : TryGetProjectionTypes(method, out var projectionSource, out var projectionTarget)
                        ? BuildProjectionBody(projectionSource, projectionTarget, config, methodLocation)
                        : IsUpdateMethod(method)
                            ? BuildUpdateBody(method, config, methodLocation)
                            : BuildTopLevelBody(method, config, methodLocation);
                if (body is null)
                {
                    continue;
                }

                implementations.Add((method, body));
            }

            _reservedVariables.Clear();
            ExpandHelpers();

            if (_diagnostics.Count > 0)
            {
                return new MapperCandidate(null, _diagnostics.ToImmutableArray());
            }

            if (implementations.Count == 0)
            {
                return new MapperCandidate(null, ImmutableArray<MapperDiagnostic>.Empty);
            }

            AnalyzeHelperGraph();

            var namespaceName = _mapper.ContainingNamespace.IsGlobalNamespace
                ? null
                : _mapper.ContainingNamespace.ToDisplayString();
            var accessibility = _mapper.DeclaredAccessibility == Accessibility.Public ? "public" : "internal";

            var source = new StringBuilder();
            source.Append("// <auto-generated/>\n");
            source.Append("#pragma warning disable CS1591\n");
            source.Append("#nullable enable\n\n");
            if (namespaceName is not null)
            {
                source.Append("namespace ").Append(namespaceName).Append(";\n\n");
            }

            source.Append(accessibility).Append(" partial class ").Append(MemberAccess(_mapper.Name)).Append('\n');
            source.Append("{\n");

            for (var index = 0; index < implementations.Count; index++)
            {
                if (index > 0)
                {
                    source.Append('\n');
                }

                source.Append(RenderMethod(implementations[index].Method, implementations[index].Body));
            }

            foreach (var unit in _helperOrder)
            {
                source.Append('\n');
                source.Append(RenderHelper(unit, unit.Body!));
            }

            foreach (var helper in _collectionHelperOrder)
            {
                source.Append('\n');
                source.Append(RenderGraphCalls(
                    helper.Body.Replace(GraphParameterMarker, GraphParameter(helper.Name)),
                    "__graph"));
            }

            if (_graphHelpers.Count > 0)
            {
                source.Append("""
                    
                        // Created per top-level map, only for a recursive helper graph.
                        private sealed class __MappingGraph
                        {
                            private readonly global::System.Collections.Generic.Dictionary<int, global::System.Collections.Generic.Dictionary<object, object?>> _maps = new();

                            public global::System.Collections.Generic.Dictionary<object, object?> Get(int id)
                            {
                                if (!_maps.TryGetValue(id, out var map))
                                {
                                    map = new(global::System.Collections.Generic.ReferenceEqualityComparer.Instance);
                                    _maps.Add(id, map);
                                }

                                return map;
                            }
                        }

                    """);
            }

            source.Append("}\n");

            var hintName = (namespaceName is null ? string.Empty : namespaceName + ".") + _mapper.Name + ".g.cs";
            var rendered = source.ToString();
            if (rendered.IndexOf('\0') >= 0)
            {
                throw new InvalidOperationException("An internal mapper graph marker reached generated source.");
            }

            return new MapperCandidate(
                new MapperModel(hintName, rendered),
                ImmutableArray<MapperDiagnostic>.Empty);
        }

        private bool IsValidMapperShape(out string reason)
        {
            if (_mapper.TypeKind != TypeKind.Class)
            {
                reason = "must be a class";
                return false;
            }

            if (_mapper.IsRecord)
            {
                reason = "must be a class, not a record";
                return false;
            }

            if (_mapper.IsStatic)
            {
                reason = "must not be static";
                return false;
            }

            if (_mapper.TypeParameters.Length > 0)
            {
                reason = "must not be generic";
                return false;
            }

            if (_mapper.ContainingType is not null)
            {
                reason = "must be top-level, not nested";
                return false;
            }

            if (_mapper.IsFileLocal)
            {
                reason = "must not be file-local";
                return false;
            }

            var isPartial = false;
            foreach (var reference in _mapper.DeclaringSyntaxReferences)
            {
                if (reference.GetSyntax(_cancellationToken) is TypeDeclarationSyntax declaration
                    && declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword)))
                {
                    isPartial = true;
                    break;
                }
            }

            if (!isPartial)
            {
                reason = "must be declared partial";
                return false;
            }

            reason = string.Empty;
            return true;
        }

        private void CollectConverters()
        {
            var candidates = new List<IMethodSymbol>();
            foreach (var member in _mapper.GetMembers())
            {
                if (member is IMethodSymbol method
                    && method.MethodKind == MethodKind.Ordinary
                    && HasAttribute(method, MapConverterAttributeName))
                {
                    candidates.Add(method);
                }
            }

            candidates.Sort(static (left, right) =>
            {
                var byName = string.CompareOrdinal(left.Name, right.Name);
                if (byName != 0)
                {
                    return byName;
                }

                return string.CompareOrdinal(
                    left.Parameters.Length == 0 ? string.Empty : left.Parameters[0].Type.ToDisplayString(),
                    right.Parameters.Length == 0 ? string.Empty : right.Parameters[0].Type.ToDisplayString());
            });

            foreach (var method in candidates)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                var location = MethodLocation(method);
                if (!IsValidConverter(method, out var reason))
                {
                    Report(
                        MapperDiagnosticIds.Converter,
                        $"The '[MapConverter]' method '{_mapper.ToDisplayString()}.{method.ToDisplayString()}' {reason}.",
                        location);
                    continue;
                }

                var parameterType = method.Parameters[0].Type;
                var returnType = method.ReturnType;
                var duplicate = false;
                foreach (var existing in _converters)
                {
                    if (SymbolEqualityComparer.Default.Equals(
                            StripNullability(existing.ParameterType), StripNullability(parameterType))
                        && SymbolEqualityComparer.Default.Equals(
                            StripNullability(existing.ReturnType), StripNullability(returnType)))
                    {
                        duplicate = true;
                        break;
                    }
                }

                if (duplicate)
                {
                    Report(
                        MapperDiagnosticIds.Converter,
                        $"The '[MapConverter]' method '{method.Name}' duplicates another converter for '{TypeName(parameterType)}' to '{TypeName(returnType)}'.",
                        location);
                    continue;
                }

                _converters.Add(new ConverterInfo(
                    method.Name,
                    method.IsStatic,
                    parameterType,
                    returnType));
            }
        }

        private static bool IsValidConverter(IMethodSymbol method, out string reason)
        {
            if (method.TypeParameters.Length > 0)
            {
                reason = "must not be generic";
                return false;
            }

            if (method.IsAbstract)
            {
                reason = "must have an implementation";
                return false;
            }

            if (method.Parameters.Length != 1)
            {
                reason = "must have exactly one parameter";
                return false;
            }

            if (method.Parameters[0].RefKind != RefKind.None || method.Parameters[0].IsParams)
            {
                reason = "must take its parameter by value";
                return false;
            }

            if (method.ReturnsVoid || method.ReturnsByRef || method.ReturnsByRefReadonly)
            {
                reason = "must return a value";
                return false;
            }

            if (!HasImplementation(method))
            {
                reason = "must have an implementation body";
                return false;
            }

            if (!HasAttribute(method, MapConverterAttributeName))
            {
                reason = "must be marked with '[MapConverter]'";
                return false;
            }

            reason = string.Empty;
            return true;
        }

        private static bool HasImplementation(IMethodSymbol method)
        {
            if (method.PartialImplementationPart is not null)
            {
                return true;
            }

            foreach (var reference in method.DeclaringSyntaxReferences)
            {
                if (reference.GetSyntax() is MethodDeclarationSyntax declaration
                    && (declaration.Body is not null || declaration.ExpressionBody is not null))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsMappingMethodDefinition(IMethodSymbol method)
        {
            if (method.MethodKind != MethodKind.Ordinary
                || method.PartialDefinitionPart is not null
                || method.PartialImplementationPart is not null)
            {
                return false;
            }

            foreach (var reference in method.DeclaringSyntaxReferences)
            {
                if (reference.GetSyntax() is MethodDeclarationSyntax declaration
                    && declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword))
                    && declaration.Body is null
                    && declaration.ExpressionBody is null)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsUpdateMethod(IMethodSymbol method)
            => method.ReturnsVoid && method.Parameters.Length == 2;

        private bool TryGetProjectionTypes(IMethodSymbol method, out ITypeSymbol source, out ITypeSymbol target)
        {
            source = target = null!;
            if (method.Parameters.Length != 0
                || method.ReturnType is not INamedTypeSymbol expression
                || !SymbolEqualityComparer.Default.Equals(expression.OriginalDefinition,
                    _compilation.GetTypeByMetadataName("System.Linq.Expressions.Expression`1"))
                || expression.TypeArguments[0] is not INamedTypeSymbol function
                || !SymbolEqualityComparer.Default.Equals(function.OriginalDefinition,
                    _compilation.GetTypeByMetadataName("System.Func`2")))
            {
                return false;
            }

            source = function.TypeArguments[0];
            target = function.TypeArguments[1];
            return true;
        }

        private bool IsValidMappingMethod(IMethodSymbol method, out string reason)
        {
            if (method.IsStatic)
            {
                reason = "must be an instance method";
                return false;
            }

            if (method.IsAbstract || method.IsAsync)
            {
                reason = "must be a non-abstract, non-async partial method";
                return false;
            }

            if (method.TypeParameters.Length > 0)
            {
                reason = "must not be generic";
                return false;
            }

            if (TryGetProjectionTypes(method, out _, out _))
            {
                if (method.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Internal)
                    || method.ReturnsByRef || method.ReturnsByRefReadonly
                    || IsNullableReference(method.ReturnType))
                {
                    reason = "must return a non-nullable projection expression by value and be declared public or internal";
                    return false;
                }

                reason = string.Empty;
                return true;
            }

            var updating = IsUpdateMethod(method);
            if (method.Parameters.Length != 1 && !updating)
            {
                reason = "must have one source parameter, a source and target parameter with a void return, or no parameters with an Expression<Func<TSource, TTarget>> return";
                return false;
            }

            if (method.Parameters[0].RefKind != RefKind.None || method.Parameters[0].IsParams)
            {
                reason = "must take its source parameter by value";
                return false;
            }

            if ((!updating && method.ReturnsVoid) || method.ReturnsByRef || method.ReturnsByRefReadonly)
            {
                reason = "must return the target type by value, or return void for an update";
                return false;
            }

            if (method.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Internal))
            {
                reason = "must be declared public or internal";
                return false;
            }

            if (updating && (method.Parameters[1].RefKind != RefKind.None
                || method.Parameters[1].IsParams
                || method.Parameters[1].Type.TypeKind != TypeKind.Class
                || method.Parameters[1].Type.SpecialType != SpecialType.None))
            {
                reason = "must take an existing reference-type target class by value for an update";
                return false;
            }

            if (IsNullableValueType(method.Parameters[0].Type))
            {
                reason = "cannot map from a top-level Nullable<T> source parameter";
                return false;
            }

            reason = string.Empty;
            return true;
        }

        private MethodConfig ReadMethodConfig(IMethodSymbol method, Location methodLocation)
        {
            var config = new MethodConfig();
            foreach (var attribute in _mapper.GetAttributes())
            {
                if (attribute.ConstructorArguments.Length != 1
                    || attribute.ConstructorArguments[0].Value is not bool enabled)
                {
                    continue;
                }

                var name = attribute.AttributeClass?.ToDisplayString();
                if (name == MapStrictTargetAttributeName)
                {
                    config.StrictTarget = enabled;
                }
                else if (name == MapStrictSourceAttributeName)
                {
                    config.StrictSource = enabled;
                }
            }

            foreach (var attribute in method.GetAttributes())
            {
                var attributeName = attribute.AttributeClass?.ToDisplayString();
                var location = AttributeLocation(attribute, methodLocation);

                if (attributeName == MapPropertyAttributeName)
                {
                    var source = ReadString(attribute, 0);
                    var target = ReadString(attribute, 1);
                    if (source is null || target is null)
                    {
                        Report(
                            MapperDiagnosticIds.Configuration,
                            "The '[MapProperty]' attribute requires non-blank source and target member names.",
                            location);
                        continue;
                    }

                    if (config.PropertiesByTarget.ContainsKey(target))
                    {
                        Report(
                            MapperDiagnosticIds.Configuration,
                            $"The target member '{target}' is mapped more than once.",
                            location);
                        continue;
                    }

                    var spec = new MapPropertySpec(source, target, location);
                    config.PropertiesByTarget[target] = spec;
                    config.Properties.Add(spec);
                }
                else if (attributeName == MapIgnoreSourceAttributeName)
                {
                    var member = ReadString(attribute, 0);
                    if (member is null)
                    {
                        Report(
                            MapperDiagnosticIds.Configuration,
                            "The '[MapIgnoreSource]' attribute requires a non-blank member name.",
                            location);
                        continue;
                    }

                    if (config.IgnoreSourceNames.Add(member))
                    {
                        config.IgnoreSources.Add(new NamedSpec(member, location));
                    }
                }
                else if (attributeName == MapIgnoreTargetAttributeName)
                {
                    var member = ReadString(attribute, 0);
                    if (member is null)
                    {
                        Report(
                            MapperDiagnosticIds.Configuration,
                            "The '[MapIgnoreTarget]' attribute requires a non-blank member name.",
                            location);
                        continue;
                    }

                    if (config.IgnoreTargetNames.Add(member))
                    {
                        config.IgnoreTargets.Add(new NamedSpec(member, location));
                    }
                }
                else if (attributeName == MapStrictSourceAttributeName)
                {
                    if (attribute.ConstructorArguments.Length == 1
                        && attribute.ConstructorArguments[0].Value is bool enabled)
                    {
                        config.StrictSource = enabled;
                    }
                }
                else if (attributeName == MapStrictTargetAttributeName)
                {
                    if (attribute.ConstructorArguments.Length == 1
                        && attribute.ConstructorArguments[0].Value is bool enabled)
                    {
                        config.StrictTarget = enabled;
                    }
                }
                else if (attributeName == MapSkipNullAttributeName)
                {
                    if (!IsUpdateMethod(method))
                    {
                        Report(MapperDiagnosticIds.Configuration, "'[MapSkipNull]' is only supported on update methods.", location);
                    }
                    else
                    {
                        config.SkipNull = true;
                    }
                }
                else if (attributeName == MapConditionAttributeName)
                {
                    var target = ReadString(attribute, 0);
                    var condition = ReadString(attribute, 1);
                    if (target is null || condition is null)
                    {
                        Report(
                            MapperDiagnosticIds.Configuration,
                            "The '[MapCondition]' attribute requires non-blank target and condition member names.",
                            location);
                        continue;
                    }

                    if (config.ConditionsByTarget.ContainsKey(target))
                    {
                        Report(
                            MapperDiagnosticIds.Configuration,
                            $"The target member '{target}' has more than one condition.",
                            location);
                        continue;
                    }

                    var spec = new MapConditionSpec(target, condition, location);
                    config.ConditionsByTarget[target] = spec;
                    config.Conditions.Add(spec);
                }
            }

            return config;
        }

        // Fallible creation uses a separate straight-line plan to keep construction after conversion.
        private TopLevelBody? BuildFallibleBody(IMethodSymbol method, MethodConfig config, Location location)
        {
            if (method.Parameters.Length != 1
                || method.ReturnType is not INamedTypeSymbol resultType
                || resultType.IsUnboundGenericType)
            {
                Report(MapperDiagnosticIds.MethodShape,
                    "Fallible mappings require one source parameter and a Result<T> or Result<T, TError> return.", location);
                return null;
            }

            var resultDefinition = resultType.OriginalDefinition;
            var shared = SymbolEqualityComparer.Default.Equals(resultDefinition,
                _compilation.GetTypeByMetadataName("ResulTus.Result`1"));
            var typed = SymbolEqualityComparer.Default.Equals(resultDefinition,
                _compilation.GetTypeByMetadataName("ResulTus.Result`2"));
            if (!shared && !typed)
            {
                Report(MapperDiagnosticIds.MethodShape,
                    "A fallible mapping must return ResulTus.Result<T> or ResulTus.Result<T, TError>.", location);
                return null;
            }

            if (config.SkipNull || config.Conditions.Count != 0)
            {
                Report(MapperDiagnosticIds.Configuration,
                    "Fallible mapping configuration does not support conditional assignments or skip-null updates.", location);
                return null;
            }

            var source = method.Parameters[0];
            var sourceType = NormalizeCore(source.Type);
            var targetType = resultType.TypeArguments[0];
            if (TryBuildUnionBody(method, config, sourceType, targetType, resultType, location, out var unionBody))
            {
                return unionBody;
            }

            if (IsNullableType(source.Type) || IsNullableType(targetType)
                || !IsObjectType(sourceType, allowInterface: true)
                || targetType is not INamedTypeSymbol targetNamed
                || targetNamed.IsAbstract || targetNamed.IsRefLikeType
                || !IsObjectType(targetType, allowInterface: false))
            {
                Report(MapperDiagnosticIds.MethodShape,
                    "Fallible mappings require a non-nullable object source and a constructible object target.", location);
                return null;
            }

            // Resolve the same explicit and convention paths as ordinary creation mappings, but
            // materialize every conversion before invoking the destination constructor.
            var sourceMembers = BuildSourceMemberMap(sourceType);
            var ignoredSource = new HashSet<string>(StringComparer.Ordinal);
            foreach (var spec in config.IgnoreSources)
            {
                if (!sourceMembers.Direct.ContainsKey(spec.Name))
                {
                    Report(MapperDiagnosticIds.Configuration, $"Unknown fallible source member '{spec.Name}'.", spec.Location);
                    return null;
                }
                ignoredSource.Add(spec.Name);
            }

            var explicitPaths = new Dictionary<string, SourcePath>(StringComparer.Ordinal);
            foreach (var spec in config.Properties)
            {
                if (!TryResolveExplicitPath(sourceType, spec.Source, out var path)
                    || ignoredSource.Contains(path.Segments[0].Name))
                {
                    Report(MapperDiagnosticIds.Configuration, $"Invalid or excluded fallible source path '{spec.Source}'.", spec.Location);
                    return null;
                }
                explicitPaths[spec.Target] = path;
            }

            IMethodSymbol? constructor = null;
            if (!HasAccessibleParameterlessConstructor(targetNamed))
            {
                constructor = targetNamed.InstanceConstructors
                    .Where(candidate => _compilation.IsSymbolAccessibleWithin(candidate, _mapper)
                        && candidate.Parameters.All(parameter => parameter.RefKind == RefKind.None))
                    .OrderByDescending(candidate => candidate.Parameters.Length)
                    .ThenBy(candidate => candidate.ToDisplayString(), StringComparer.Ordinal)
                    .FirstOrDefault(candidate => ParametersCanMap(candidate, sourceMembers, explicitPaths, ignoredSource, config));
                if (constructor is null)
                {
                    Report(MapperDiagnosticIds.Target,
                        $"No accessible by-value constructor of '{TypeName(targetType)}' has mappable source parameters.", location);
                    return null;
                }
            }

            var constructorNames = new HashSet<string>(StringComparer.Ordinal);
            if (constructor is not null)
            {
                foreach (var parameter in constructor.Parameters)
                {
                    constructorNames.Add(parameter.Name);
                }
            }
            bool setsRequired = (constructor ?? targetNamed.InstanceConstructors.FirstOrDefault(candidate =>
                candidate.Parameters.Length == 0 && _compilation.IsSymbolAccessibleWithin(candidate, _mapper)))
                ?.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString()
                    == "System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute") == true;
            var properties = GetWritableTargetProperties(targetType);
            var targetNames = new HashSet<string>(constructorNames, StringComparer.Ordinal);
            foreach (var property in properties)
            {
                targetNames.Add(property.Name);
                if (property.IsRequired && !setsRequired
                    && (constructorNames.Contains(property.Name) || config.IgnoreTargetNames.Contains(property.Name)))
                {
                    Report(MapperDiagnosticIds.Target,
                        $"Required fallible target member '{property.Name}' needs an initializer or a constructor marked '[SetsRequiredMembers]'.", location);
                    return null;
                }
            }

            foreach (var spec in config.Properties)
            {
                if (!targetNames.Contains(spec.Target))
                {
                    Report(MapperDiagnosticIds.Configuration, $"Unknown fallible target member '{spec.Target}'.", spec.Location);
                    return null;
                }
            }
            foreach (var spec in config.IgnoreTargets)
            {
                if (constructorNames.Contains(spec.Name) || !targetNames.Contains(spec.Name)
                    || explicitPaths.ContainsKey(spec.Name))
                {
                    Report(MapperDiagnosticIds.Configuration, $"Invalid exclusion of fallible target member '{spec.Name}'.", spec.Location);
                    return null;
                }
            }

            var prefix = new StringBuilder();
            var sourceName = MemberAccess(source.Name);
            if (source.Type.IsReferenceType)
            {
                prefix.Append("        global::System.ArgumentNullException.ThrowIfNull(")
                    .Append(sourceName).Append(");\n");
            }

            var accountedSource = new HashSet<string>(ignoredSource, StringComparer.Ordinal);
            var constructorArguments = new List<string>();
            if (constructor is not null)
            {
                foreach (var parameter in constructor.Parameters)
                {
                    var value = AppendConversion(new MappableMember(parameter.Name, parameter.Type));
                    if (value is null)
                    {
                        return null;
                    }
                    constructorArguments.Add(value);
                }
            }

            var assignments = new List<string>();
            foreach (var target in properties)
            {
                if (constructorNames.Contains(target.Name) || config.IgnoreTargetNames.Contains(target.Name))
                {
                    continue;
                }

                var value = AppendConversion(target);
                if (value is null)
                {
                    return null;
                }
                assignments.Add(MemberAccess(target.Name) + " = " + value);
            }

            if (config.StrictSource)
            {
                foreach (var memberName in sourceMembers.Direct.Keys.OrderBy(name => name, StringComparer.Ordinal))
                {
                    if (!accountedSource.Contains(memberName))
                    {
                        Report(MapperDiagnosticIds.Source,
                            $"The strict fallible source member '{memberName}' is not consumed by the mapping.", location);
                        return null;
                    }
                }
            }

            var destination = "new " + TypeName(targetType) + "(" + string.Join(", ", constructorArguments) + ")"
                + (assignments.Count == 0 ? "" : " { " + string.Join(", ", assignments) + " }");
            return new TopLevelBody(prefix.ToString(), TypeName(method.ReturnType) + ".Success(" + destination + ")", null, false);

            string? AppendConversion(MappableMember target)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                SourcePath? path;
                if (!explicitPaths.TryGetValue(target.Name, out path)
                    && !TryResolveConventionPath(sourceMembers, target.Name, ignoredSource, out path, out var ambiguous))
                {
                    Report(ambiguous is null ? MapperDiagnosticIds.Target : MapperDiagnosticIds.AmbiguousFlatten,
                        $"Fallible target member '{target.Name}' needs an unambiguous readable source member or path.", location);
                    return null;
                }

                if (path is null)
                {
                    return null;
                }
                // Nullable intermediate traversal needs an explicit missing-path policy; do not
                // silently turn an absent object into a converter argument or a successful value.
                if (path.Segments.Take(path.Segments.Count - 1).Any(segment => IsNullableType(segment.Type)))
                {
                    Report(MapperDiagnosticIds.Configuration,
                        $"Fallible source path '{path.DisplayName}' has a nullable intermediate member; use an explicit nullable leaf converter instead.", location);
                    return null;
                }

                accountedSource.Add(path.Segments[0].Name);
                var sourceMember = path.Leaf;
                ConverterInfo? fallible = null;
                var incompatible = false;
                foreach (var converter in _converters)
                {
                    if (!SymbolEqualityComparer.Default.Equals(StripNullability(converter.ParameterType),
                            StripNullability(sourceMember.Type))
                        || converter.ReturnType is not INamedTypeSymbol converterResult)
                    {
                        continue;
                    }

                    var converterShared = SymbolEqualityComparer.Default.Equals(converterResult.OriginalDefinition,
                        _compilation.GetTypeByMetadataName("ResulTus.Result`1"));
                    var converterTyped = SymbolEqualityComparer.Default.Equals(converterResult.OriginalDefinition,
                        _compilation.GetTypeByMetadataName("ResulTus.Result`2"));
                    if ((!converterShared && !converterTyped)
                        || !SymbolEqualityComparer.Default.Equals(StripNullability(converterResult.TypeArguments[0]),
                            StripNullability(target.Type)))
                    {
                        continue;
                    }

                    if (shared != converterShared || (typed
                        && !SymbolEqualityComparer.Default.Equals(converterResult.TypeArguments[1], resultType.TypeArguments[1])))
                    {
                        incompatible = true;
                        continue;
                    }

                    if (fallible is not null)
                    {
                        Report(MapperDiagnosticIds.Converter,
                            $"Multiple fallible converters apply to target member '{target.Name}'.", location);
                        return null;
                    }

                    fallible = converter;
                }

                var direct = FindConverter(sourceMember.Type, target.Type);
                if (incompatible || (fallible is not null && direct is not null))
                {
                    Report(MapperDiagnosticIds.Converter,
                        $"The converter for fallible target member '{target.Name}' has an incompatible error type or is ambiguous.", location);
                    return null;
                }

                var valueName = NextVariable("fallibleValue");
                var sourceExpression = SourcePathExpression(path, sourceName, out _);
                if (fallible is not null)
                {
                    var resultName = NextVariable("fallibleResult");
                    var errorName = NextVariable("fallibleError");
                    var argument = NextVariable("fallibleArgument");
                    prefix.Append("        ").Append(TypeName(fallible.ParameterType)).Append(' ').Append(argument)
                        .Append(" = (").Append(sourceExpression).Append("!);\n");
                    if (fallible.ParameterType.IsReferenceType && !IsNullableReference(fallible.ParameterType))
                    {
                        prefix.Append("        if (").Append(argument).Append(" is null)\n")
                            .Append("        {\n            throw new global::System.InvalidOperationException(\"Cannot pass null to a non-nullable fallible converter parameter.\");\n        }\n");
                    }
                    prefix.Append("        var ").Append(resultName).Append(" = ")
                        .Append(MemberAccess(fallible.Name)).Append('(').Append(argument).Append(");\n")
                        .Append("        if (!").Append(resultName).Append(".TryGetValue(out var ")
                        .Append(valueName).Append(", out var ").Append(errorName).Append("))\n")
                        .Append("        {\n            return ").Append(TypeName(method.ReturnType))
                        .Append(".Failure(").Append(errorName).Append("!);\n        }\n");
                }
                else
                {
                    if (direct is null && !_compilation.ClassifyConversion(sourceMember.Type, target.Type).IsImplicit)
                    {
                        Report(MapperDiagnosticIds.Conversion,
                            $"No direct or fallible converter maps member '{target.Name}'.", location);
                        return null;
                    }

                    var expression = direct is null
                        ? "(" + sourceExpression + "!)"
                        : InvokeConverter(direct, sourceMember.Type, target.Type, sourceExpression);
                    if (expression is null)
                    {
                        return null;
                    }

                    prefix.Append("        ").Append(TypeName(target.Type)).Append(' ').Append(valueName)
                        .Append(" = ").Append(expression).Append(";\n");
                }

                if (target.Type.IsReferenceType && !IsNullableReference(target.Type))
                {
                    prefix.Append("        if (").Append(valueName).Append(" is null)\n")
                        .Append("        {\n            throw new global::System.InvalidOperationException(\"Cannot assign null to a non-nullable target member.\");\n        }\n");
                }

                return valueName + "!";
            }
        }

        // Generated Union wrappers are recognized only with an explicitly declared variant pair.
        // Match's named arguments are stable even if variant declaration order changes.
        private bool TryBuildUnionBody(
            IMethodSymbol method,
            MethodConfig config,
            ITypeSymbol sourceType,
            ITypeSymbol targetType,
            INamedTypeSymbol? resultType,
            Location location,
            out TopLevelBody? body)
        {
            body = null;
            if (sourceType is not INamedTypeSymbol sourceUnion
                || targetType is not INamedTypeSymbol targetUnion
                || !HasAttribute(sourceUnion, "ResulTus.Union.UnionAttribute")
                || !HasAttribute(targetUnion, "ResulTus.Union.UnionAttribute"))
            {
                return false;
            }

            var sources = sourceUnion.GetTypeMembers().Where(variant => !variant.IsImplicitlyDeclared).ToArray();
            var targets = targetUnion.GetTypeMembers().Where(variant => !variant.IsImplicitlyDeclared).ToArray();

            bool Same(ITypeSymbol left, ITypeSymbol right)
                => SymbolEqualityComparer.Default.Equals(StripNullability(left), StripNullability(right));

            ITypeSymbol Payload(ConverterInfo converter)
            {
                if (converter.ReturnType is INamedTypeSymbol result
                    && (SymbolEqualityComparer.Default.Equals(result.OriginalDefinition, _compilation.GetTypeByMetadataName("ResulTus.Result`1"))
                        || SymbolEqualityComparer.Default.Equals(result.OriginalDefinition, _compilation.GetTypeByMetadataName("ResulTus.Result`2"))))
                {
                    return result.TypeArguments[0];
                }

                return converter.ReturnType;
            }

            if (!_converters.Any(converter => sources.Any(variant => Same(variant, converter.ParameterType))
                && targets.Any(variant => Same(variant, Payload(converter)))))
            {
                return false;
            }

            if (!config.IsEmpty || config.StrictSource || config.StrictTarget
                || IsNullableType(method.Parameters[0].Type) || IsNullableType(resultType is null ? method.ReturnType : targetType))
            {
                Report(MapperDiagnosticIds.Configuration,
                    "Explicit union mapping requires non-nullable roots and variant converters without object mapping configuration.", location);
                return true;
            }

            if (FindConverter(sourceUnion, method.ReturnType) is not null
                || FindConverter(sourceUnion, targetUnion) is not null)
            {
                Report(MapperDiagnosticIds.Converter,
                    "Explicit variant converters cannot be combined with a whole-union converter.", location);
                return true;
            }

            var branches = new List<string>();
            foreach (var sourceVariant in sources)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                var candidates = _converters.Where(converter => Same(converter.ParameterType, sourceVariant)).ToArray();
                var compatible = candidates.Where(converter => targets.Any(variant => Same(variant, Payload(converter)))).ToArray();
                if (compatible.Length != 1 || candidates.Length != 1)
                {
                    Report(MapperDiagnosticIds.Converter,
                        $"Union variant '{TypeName(sourceVariant)}' requires exactly one explicit converter to a destination variant.", location);
                    return true;
                }

                var selected = compatible[0];
                var destination = targets.Single(variant => Same(variant, Payload(selected)));
                var fallible = !Same(selected.ReturnType, destination);
                if (!_compilation.IsSymbolAccessibleWithin(sourceVariant, _mapper)
                    || !_compilation.IsSymbolAccessibleWithin(destination, _mapper)
                    || (fallible && (resultType is null
                        || selected.ReturnType is not INamedTypeSymbol branchResult
                        || !Same(branchResult.OriginalDefinition, resultType.OriginalDefinition)
                        || (resultType.Arity == 2 && !Same(branchResult.TypeArguments[1], resultType.TypeArguments[1])))))
                {
                    Report(MapperDiagnosticIds.Converter,
                        $"Union converter '{selected.Name}' has an inaccessible variant or an incompatible Result tier or error type.", location);
                    return true;
                }

                var argument = NextVariable("variant");
                var call = MemberAccess(selected.Name) + "(" + argument + ")";
                var factory = TypeName(targetUnion) + ".From" + destination.Name;
                string branch;
                if (fallible)
                {
                    var value = NextVariable("variantValue");
                    var error = NextVariable("variantError");
                    var result = NextVariable("variantResult");
                    branch = argument + " => { var " + result + " = " + call + "; if (!" + result
                        + ".TryGetValue(out var " + value + ", out var " + error + ")) return "
                        + TypeName(method.ReturnType) + ".Failure(" + error + "!); return "
                        + TypeName(method.ReturnType) + ".Success(" + factory + "(" + value + "!)); }";
                }
                else
                {
                    var mapped = factory + "(" + call + "!)";
                    branch = argument + " => " + (resultType is null
                        ? mapped
                        : TypeName(method.ReturnType) + ".Success(" + mapped + ")");
                }

                branches.Add("on" + sourceVariant.Name + ": " + branch);
            }

            var sourceName = MemberAccess(method.Parameters[0].Name);
            body = new TopLevelBody(
                "        global::System.ArgumentNullException.ThrowIfNull(" + sourceName + ");\n",
                sourceName + ".Match<" + TypeName(method.ReturnType) + ">(" + string.Join(", ", branches) + ")",
                null,
                false);
            return true;
        }

        private TopLevelBody? BuildTopLevelBody(
            IMethodSymbol method,
            MethodConfig config,
            Location location)
        {
            var parameter = method.Parameters[0];
            var parameterName = MemberAccess(parameter.Name);
            var sourceType = parameter.Type;
            var targetType = method.ReturnType;

            if (TryBuildUnionBody(method, config, NormalizeCore(sourceType), NormalizeCore(targetType), null, location, out var unionBody))
            {
                return unionBody;
            }

            var body = new StringBuilder();
            var effectiveSource = sourceType;
            var handleNullSource = IsNullableReference(sourceType) && IsNullableType(targetType);
            if (sourceType.IsReferenceType)
            {
                if (handleNullSource)
                {
                    body.Append("        if (").Append(parameterName)
                        .Append(" is null)\n        {\n            return default(")
                        .Append(TypeName(targetType)).Append(");\n        }\n\n");
                }
                else
                {
                    body.Append("        global::System.ArgumentNullException.ThrowIfNull(")
                        .Append(parameterName)
                        .Append(");\n");
                    effectiveSource = sourceType.WithNullableAnnotation(NullableAnnotation.NotAnnotated);
                }
            }

            var sourceCore = NormalizeCore(effectiveSource);
            var targetCore = NormalizeCore(targetType);

            string? expression;
            string? objectPair = null;
            if (IsObjectType(sourceCore, allowInterface: true) && IsObjectType(targetCore, allowInterface: false))
            {
                expression = BuildObjectMapping(
                    sourceCore,
                    targetCore,
                    parameterName,
                    config,
                    location)?.Expression;
                objectPair = HelperKey(sourceCore, targetCore);
            }
            else
            {
                if (!config.IsEmpty)
                {
                    Report(
                        MapperDiagnosticIds.Configuration,
                        $"Mapping configuration attributes on '{method.Name}' require an object mapping; the target '{TypeName(targetType)}' is not an object type.",
                        location);
                    return null;
                }

                expression = Convert(effectiveSource, targetType, parameterName, location);
            }

            if (expression is null)
            {
                return null;
            }

            return new TopLevelBody(body.ToString(), expression, objectPair, config.IsEmpty);
        }

        private TopLevelBody? BuildProjectionBody(
            ITypeSymbol source,
            ITypeSymbol target,
            MethodConfig config,
            Location location)
        {
            if (IsNullableType(source) || IsNullableType(target)
                || source is not INamedTypeSymbol sourceNamed || sourceNamed.IsRefLikeType
                || target is not INamedTypeSymbol targetNamed || targetNamed.IsRefLikeType || targetNamed.IsAbstract
                || !IsObjectType(source, allowInterface: true) || !IsObjectType(target, allowInterface: false))
            {
                Report(MapperDiagnosticIds.Projection,
                    "Projections require non-nullable source and constructible target object types; scalar, collection and ref-like roots are not supported.",
                    location);
                return null;
            }

            const string parameter = "__source";
            var mapping = BuildProjectionObjectMapping(sourceNamed, targetNamed, parameter, config, location);
            return mapping is null
                ? null
                : new TopLevelBody(string.Empty, parameter + " => " + mapping.Expression, null, false);
        }

        private ObjectMapping? BuildProjectionObjectMapping(
            INamedTypeSymbol source,
            INamedTypeSymbol target,
            string sourceExpression,
            MethodConfig config,
            Location location)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            var ancestors = _projectionAncestors ??= new List<(INamedTypeSymbol Source, INamedTypeSymbol Target)>();
            var pair = (Source: source.OriginalDefinition, Target: target.OriginalDefinition);
            // Repeated original definitions also catch recursively expanding generic arguments.
            if (ancestors.Any(ancestor => SymbolEqualityComparer.Default.Equals(ancestor.Source, pair.Source)
                                         && SymbolEqualityComparer.Default.Equals(ancestor.Target, pair.Target)))
            {
                Report(MapperDiagnosticIds.Projection,
                    $"Projection contains a recursive object pair '{TypeName(source)}' to '{TypeName(target)}'; cyclic nested construction is not supported.",
                    location);
                return null;
            }

            ancestors.Add(pair);
            try
            {
                return BuildObjectMapping(source, target, sourceExpression, config, location, projection: true);
            }
            finally
            {
                ancestors.RemoveAt(ancestors.Count - 1);
            }
        }

        private TopLevelBody? BuildUpdateBody(
            IMethodSymbol method,
            MethodConfig config,
            Location location)
        {
            var source = method.Parameters[0];
            var target = method.Parameters[1];
            var sourceName = MemberAccess(source.Name);
            var targetName = MemberAccess(target.Name);
            var sourceCore = NormalizeCore(source.Type);
            var targetCore = NormalizeCore(target.Type);
            if (!IsObjectType(sourceCore, allowInterface: true) || !IsObjectType(targetCore, allowInterface: false))
            {
                Report(MapperDiagnosticIds.MethodShape,
                    "Updates require a source object and an existing destination class, not scalar or collection roots.",
                    location);
                return null;
            }

            var prefix = new StringBuilder();
            if (source.Type.IsReferenceType)
            {
                prefix.Append("        global::System.ArgumentNullException.ThrowIfNull(")
                    .Append(sourceName).Append(");\n");
            }

            prefix.Append("        global::System.ArgumentNullException.ThrowIfNull(")
                .Append(targetName).Append(");\n");

            var mapping = BuildObjectMapping(sourceCore, targetCore, sourceName, config, location, targetName);
            return mapping is null
                ? null
                : new TopLevelBody(prefix.ToString(), mapping.Expression, HelperKey(sourceCore, targetCore), false);
        }

        private string RenderMethod(IMethodSymbol method, TopLevelBody body)
        {
            var accessibility = method.DeclaredAccessibility == Accessibility.Public ? "public" : "internal";
            if (TryGetProjectionTypes(method, out _, out _))
            {
                return "    " + accessibility + " partial " + TypeName(method.ReturnType) + " "
                    + MemberAccess(method.Name) + "()\n    {\n        return " + body.Expression + ";\n    }\n";
            }

            var parameter = method.Parameters[0];
            var builder = new StringBuilder();
            var updating = IsUpdateMethod(method);
            builder.Append("    ").Append(accessibility).Append(" partial ")
                .Append(updating ? "void" : TypeName(method.ReturnType)).Append(' ')
                .Append(MemberAccess(method.Name)).Append('(')
                .Append(TypeName(parameter.Type)).Append(' ')
                .Append(MemberAccess(parameter.Name));
            if (updating)
            {
                var target = method.Parameters[1];
                builder.Append(", ").Append(TypeName(target.Type)).Append(' ').Append(MemberAccess(target.Name));
            }

            builder.Append(")\n");
            builder.Append("    {\n");
            builder.Append(body.Prefix);
            var expression = body.Expression;
            var graphName = "__graph";
            while (method.Parameters.Any(item => item.Name == graphName))
            {
                graphName += "0";
            }
            if (NeedsGraph(expression))
            {
                builder.Append("        var ").Append(graphName).Append(" = new __MappingGraph();\n");
                if (body.ObjectPair is { } pair && _helpers.TryGetValue(pair, out var root)
                    && _recursiveHelpers.Contains(root.Name))
                {
                    if (body.Conventional)
                    {
                        // The conventional root must participate in the same graph as its nested pair.
                        expression = GraphCall(root.Name, MemberAccess(parameter.Name));
                    }
                    else if (root.SourceType.IsReferenceType)
                    {
                        // The configured root is a different mapping from the nested convention.
                        // A back-edge to it cannot reuse a differently configured object.
                        builder.Append("        ").Append(graphName).Append(".Get(")
                            .Append(root.Id).Append(").Add(").Append(MemberAccess(parameter.Name))
                            .Append(", null);\n");
                    }
                }
            }

            if (updating)
            {
                builder.Append(RenderGraphCalls(expression, graphName));
            }
            else
            {
                builder.Append("        return ").Append(RenderGraphCalls(expression, graphName)).Append(";\n");
            }
            builder.Append("    }\n");
            return builder.ToString();
        }

        // A NUL is not a C# identifier character (or a metadata-name character).
        // Unlike comments, these internal sentinels cannot collide with emitted symbol names
        // or with correctly escaped string literals and must never reach generated C#.
        private const string GraphParameterMarker = "\0__mapper_graph_parameter__\0";
        private const string GraphCallPrefix = "\0__mapper_graph_call_";
        private const string GraphCallSuffix = "__\0";

        private static string GraphCall(string helper, string argument)
            => helper + "(" + argument + GraphCallPrefix + helper + GraphCallSuffix + ")";

        private string GraphParameter(string helper)
            => _graphHelpers.Contains(helper) ? ", __MappingGraph __graph" : string.Empty;

        // Calls carry temporary markers until all helper bodies have been expanded. This
        // avoids guessing at recursion from source/target member types or modifying user names.
        private static IEnumerable<(int Offset, int Length, string Helper)> GraphCalls(string body)
        {
            var offset = 0;
            while ((offset = body.IndexOf(GraphCallPrefix, offset, StringComparison.Ordinal)) >= 0)
            {
                var nameStart = offset + GraphCallPrefix.Length;
                var nameEnd = body.IndexOf(GraphCallSuffix, nameStart, StringComparison.Ordinal);
                if (nameEnd <= nameStart)
                {
                    throw new InvalidOperationException("Unterminated mapper graph call marker.");
                }

                var length = nameEnd + GraphCallSuffix.Length - offset;
                yield return (offset, length, body.Substring(nameStart, nameEnd - nameStart));
                offset += length;
            }
        }

        private bool NeedsGraph(string body)
            => GraphCalls(body).Any(call => _graphHelpers.Contains(call.Helper));

        private string RenderGraphCalls(string body, string graphName)
        {
            StringBuilder? rendered = null;
            var offset = 0;
            foreach (var call in GraphCalls(body))
            {
                rendered ??= new StringBuilder(body.Length);
                rendered.Append(body, offset, call.Offset - offset);
                if (_graphHelpers.Contains(call.Helper))
                {
                    rendered.Append(", ").Append(graphName);
                }

                offset = call.Offset + call.Length;
            }

            return rendered is null ? body : rendered.Append(body, offset, body.Length - offset).ToString();
        }

        private void AnalyzeHelperGraph()
        {
            var bodies = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var helper in _helperOrder)
            {
                bodies.Add(helper.Name, helper.Body!.Expression);
            }

            foreach (var helper in _collectionHelperOrder)
            {
                bodies.Add(helper.Name, helper.Body);
            }

            var edges = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var pair in bodies)
            {
                var calls = GraphCalls(pair.Value).Select(call => call.Helper).ToList();
                if (calls.Any(call => !bodies.ContainsKey(call)))
                {
                    throw new InvalidOperationException("Mapper graph call references an unknown helper.");
                }

                edges.Add(pair.Key, calls);
            }

            // Only helpers reachable from a recursive call graph receive the mapping context.
            // Straight-line acyclic mappers keep their original code and allocation shape.
            foreach (var helper in edges.Keys)
            {
                var visited = new HashSet<string>(StringComparer.Ordinal);
                var pending = new Stack<string>(edges[helper]);
                while (pending.Count > 0)
                {
                    _cancellationToken.ThrowIfCancellationRequested();
                    var next = pending.Pop();
                    if (next == helper)
                    {
                        _recursiveHelpers.Add(helper);
                        break;
                    }

                    if (visited.Add(next))
                    {
                        foreach (var child in edges[next])
                        {
                            pending.Push(child);
                        }
                    }
                }
            }

            _graphHelpers.UnionWith(_recursiveHelpers);
            bool changed;
            do
            {
                changed = false;
                foreach (var pair in edges)
                {
                    if (pair.Value.Any(_graphHelpers.Contains))
                    {
                        changed |= _graphHelpers.Add(pair.Key);
                    }
                }
            }
            while (changed);
        }

        private string RenderHelper(MappingUnit unit, ObjectMapping body)
        {
            var sourceName = "__source";
            var builder = new StringBuilder();
            builder.Append("    private ").Append(TypeName(unit.TargetType)).Append(' ')
                .Append(unit.Name).Append('(').Append(TypeName(unit.SourceType)).Append(' ')
                .Append(sourceName).Append(GraphParameter(unit.Name)).Append(")\n");
            builder.Append("    {\n");
            if (unit.SourceType.IsReferenceType)
            {
                builder.Append("        global::System.ArgumentNullException.ThrowIfNull(")
                    .Append(sourceName).Append(");\n");
            }

            if (_recursiveHelpers.Contains(unit.Name) && unit.SourceType.IsReferenceType)
            {
                builder.Append("        var __mapped = __graph.Get(").Append(unit.Id).Append(");\n")
                    .Append("        if (__mapped.TryGetValue(__source, out var __existing))\n        {\n")
                    .Append("            if (__existing is null)\n            {\n")
                    .Append("                throw new global::System.InvalidOperationException(\"Cannot map a cycle through a target that must be fully initialized before it can be reused.\");\n")
                    .Append("            }\n")
                    .Append("            return (").Append(TypeName(unit.TargetType)).Append(")__existing;\n        }\n\n");
                builder.Append("        __mapped.Add(__source, null);\n");
                if (body.Construction is { } construction)
                {
                    builder.Append("        var __target = ").Append(RenderGraphCalls(construction, "__graph")).Append(";\n")
                        .Append("        __mapped[__source] = __target;\n");
                    foreach (var assignment in body.Assignments)
                    {
                        builder.Append("        __target.").Append(RenderGraphCalls(assignment, "__graph")).Append(";\n");
                    }
                }
                else
                {
                    builder.Append("        var __target = ").Append(RenderGraphCalls(body.Expression, "__graph")).Append(";\n")
                        .Append("        __mapped[__source] = __target;\n");
                }

                builder.Append("        return __target;\n");
            }
            else
            {
                builder.Append("        return ").Append(RenderGraphCalls(body.Expression, "__graph")).Append(";\n");
            }

            builder.Append("    }\n");
            return builder.ToString();
        }

        private void ExpandHelpers()
        {
            for (var index = 0; index < _helperOrder.Count; index++)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                var unit = _helperOrder[index];
                if (unit.Expanded)
                {
                    continue;
                }

                unit.Expanded = true;
                unit.Body = BuildObjectMapping(
                    unit.SourceType,
                    unit.TargetType,
                    "__source",
                    new MethodConfig(),
                    unit.Location);
            }
        }

        private ObjectMapping? BuildObjectMapping(
            ITypeSymbol sourceType,
            ITypeSymbol targetType,
            string sourceExpression,
            MethodConfig config,
            Location location,
            string? existingTarget = null,
            bool projection = false)
        {
            var updating = existingTarget is not null;
            var diagnosticsBefore = _diagnostics.Count;
            var sourceMembers = BuildSourceMemberMap(sourceType);

            var ignoredSource = new HashSet<string>(StringComparer.Ordinal);
            foreach (var spec in config.IgnoreSources)
            {
                if (!sourceMembers.Direct.ContainsKey(spec.Name))
                {
                    Report(
                        MapperDiagnosticIds.Configuration,
                        $"The '[MapIgnoreSource]' member '{spec.Name}' is not a readable property of '{TypeName(sourceType)}'.",
                        spec.Location);
                    continue;
                }

                ignoredSource.Add(spec.Name);
            }

            var explicitPaths = new Dictionary<string, SourcePath>(StringComparer.Ordinal);
            foreach (var spec in config.Properties)
            {
                if (!TryResolveExplicitPath(sourceType, spec.Source, out var explicitPath))
                {
                    Report(
                        MapperDiagnosticIds.Configuration,
                        $"The '[MapProperty]' source member '{spec.Source}' is not a readable property path of '{TypeName(sourceType)}'.",
                        spec.Location);
                }
                else if (ignoredSource.Contains(explicitPath.Segments[0].Name))
                {
                    Report(
                        MapperDiagnosticIds.Configuration,
                        $"The '[MapProperty]' source member '{spec.Source}' is excluded by '[MapIgnoreSource]'.",
                        spec.Location);
                }
                else
                {
                    explicitPaths[spec.Target] = explicitPath;
                }
            }

            var targetNamed = (INamedTypeSymbol)targetType;
            var writableProperties = GetWritableTargetProperties(targetType, updating);
            var writableByName = new Dictionary<string, MappableMember>(StringComparer.Ordinal);
            foreach (var property in writableProperties)
            {
                writableByName[property.Name] = property;
            }

            IMethodSymbol? selectedConstructor = null;
            if (!updating && !HasAccessibleParameterlessConstructor(targetNamed))
            {
                var constructorCandidates = new List<IMethodSymbol>();
                foreach (var constructor in targetNamed.InstanceConstructors)
                {
                    if (!_compilation.IsSymbolAccessibleWithin(constructor, _mapper))
                    {
                        continue;
                    }

                    constructorCandidates.Add(constructor);
                }

                constructorCandidates.Sort(static (left, right) =>
                {
                    var byCount = right.Parameters.Length.CompareTo(left.Parameters.Length);
                    if (byCount != 0)
                    {
                        return byCount;
                    }

                    return string.CompareOrdinal(left.ToDisplayString(), right.ToDisplayString());
                });

                foreach (var constructor in constructorCandidates)
                {
                    if (ParametersCanMap(constructor, sourceMembers, explicitPaths, ignoredSource, config))
                    {
                        selectedConstructor = constructor;
                        break;
                    }
                }

                if (selectedConstructor is null)
                {
                    Report(
                        MapperDiagnosticIds.Target,
                        $"The target type '{TypeName(targetType)}' has no accessible parameterless constructor or accessible constructor whose parameters all map from '{TypeName(sourceType)}'.",
                        location);
                    return null;
                }
            }

            if (_diagnostics.Count > diagnosticsBefore)
            {
                return null;
            }

            var constructorParameterNames = new HashSet<string>(StringComparer.Ordinal);
            if (selectedConstructor is not null)
            {
                foreach (var parameter in selectedConstructor.Parameters)
                {
                    constructorParameterNames.Add(parameter.Name);
                }
            }

            var constructorSetsRequiredMembers = !updating && config.StrictTarget
                && (selectedConstructor ?? targetNamed.InstanceConstructors.FirstOrDefault(constructor =>
                    constructor.Parameters.Length == 0 && _compilation.IsSymbolAccessibleWithin(constructor, _mapper)))
                    ?.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString()
                        == "System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute") == true;

            var mappedProperties = new List<MappableMember>();
            foreach (var property in writableProperties)
            {
                if (!constructorParameterNames.Contains(property.Name))
                {
                    mappedProperties.Add(property);
                }
                else if (config.StrictTarget && property.IsRequired && !constructorSetsRequiredMembers)
                {
                    // A matching constructor parameter is not proof of C# required-member
                    // initialization. Do not silently drop the initializer or read the source twice.
                    Report(
                        MapperDiagnosticIds.Target,
                        $"The required target member '{property.Name}' of '{TypeName(targetType)}' is matched by a constructor parameter, but the selected constructor does not declare '[SetsRequiredMembers]'. Use a constructor that sets all required members and declares '[SetsRequiredMembers]', or map the member through a writable initializer.",
                        location);
                    return null;
                }
            }

            var actualTargetNames = new HashSet<string>(constructorParameterNames, StringComparer.Ordinal);
            foreach (var property in mappedProperties)
            {
                actualTargetNames.Add(property.Name);
            }

            foreach (var spec in config.IgnoreTargets)
            {
                if (constructorParameterNames.Contains(spec.Name))
                {
                    Report(
                        MapperDiagnosticIds.Configuration,
                        $"The '[MapIgnoreTarget]' member '{spec.Name}' is a constructor parameter of '{TypeName(targetType)}' and cannot be ignored.",
                        spec.Location);
                }
                else if (!writableByName.ContainsKey(spec.Name))
                {
                    Report(
                        MapperDiagnosticIds.Configuration,
                        $"The '[MapIgnoreTarget]' member '{spec.Name}' is not a writable property of '{TypeName(targetType)}'.",
                        spec.Location);
                }
                else if (config.StrictTarget && !updating && !constructorSetsRequiredMembers
                    && writableByName[spec.Name].IsRequired)
                {
                    Report(
                        MapperDiagnosticIds.Target,
                        $"The required target member '{spec.Name}' of '{TypeName(targetType)}' cannot be ignored when the constructor does not set required members.",
                        spec.Location);
                }
                else if (config.PropertiesByTarget.ContainsKey(spec.Name))
                {
                    Report(
                        MapperDiagnosticIds.Configuration,
                        $"The target member '{spec.Name}' is both mapped with '[MapProperty]' and ignored with '[MapIgnoreTarget]'.",
                        spec.Location);
                }
            }

            foreach (var spec in config.Properties)
            {
                if (!actualTargetNames.Contains(spec.Target))
                {
                    Report(
                        MapperDiagnosticIds.Configuration,
                        $"The '[MapProperty]' target member '{spec.Target}' is not a writable property or mapped constructor parameter of '{TypeName(targetType)}'.",
                        spec.Location);
                }
            }

            var mappedPropertyNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in mappedProperties)
            {
                mappedPropertyNames.Add(property.Name);
            }

            var activeConditions = new Dictionary<string, MappableMember>(StringComparer.Ordinal);
            foreach (var spec in config.Conditions)
            {
                if (!mappedPropertyNames.Contains(spec.Target) || config.IgnoreTargetNames.Contains(spec.Target))
                {
                    Report(
                        MapperDiagnosticIds.Configuration,
                        $"The '[MapCondition]' target member '{spec.Target}' must be a mapped writable property of '{TypeName(targetType)}'.",
                        spec.Location);
                    continue;
                }

                if (!sourceMembers.Direct.TryGetValue(spec.Condition, out var conditionPath))
                {
                    Report(
                        MapperDiagnosticIds.Configuration,
                        $"The '[MapCondition]' condition member '{spec.Condition}' is not a readable property of '{TypeName(sourceType)}'.",
                        spec.Location);
                    continue;
                }

                var conditionProperty = conditionPath.Leaf;
                if (conditionProperty.Type.SpecialType != SpecialType.System_Boolean)
                {
                    Report(
                        MapperDiagnosticIds.Configuration,
                        $"The '[MapCondition]' condition member '{spec.Condition}' must be of type 'bool'.",
                        spec.Location);
                    continue;
                }

                activeConditions[spec.Target] = conditionProperty;
            }

            if (_diagnostics.Count > diagnosticsBefore)
            {
                return null;
            }

            // Account only for roots used by the emitted mapping, not for unused candidates
            // or targets excluded from assignment. An explicit source exclusion counts as a decision.
            var accountedSource = config.StrictSource
                ? new HashSet<string>(ignoredSource, StringComparer.Ordinal)
                : null;
            var constructorArguments = new List<string>();
            if (selectedConstructor is not null)
            {
                foreach (var parameter in selectedConstructor.Parameters)
                {
                    if (projection && parameter.RefKind != RefKind.None)
                    {
                        Report(MapperDiagnosticIds.Projection,
                            $"Projection constructor parameter '{parameter.Name}' must be passed by value.", location);
                        return null;
                    }

                    SourcePath? sourcePath;
                    if (config.PropertiesByTarget.ContainsKey(parameter.Name))
                    {
                        explicitPaths.TryGetValue(parameter.Name, out sourcePath);
                    }
                    else if (!TryResolveConventionPath(sourceMembers, parameter.Name, ignoredSource, out sourcePath, out _))
                    {
                        sourcePath = null;
                    }

                    if (sourcePath is null)
                    {
                        Report(
                            MapperDiagnosticIds.Target,
                            $"The constructor parameter '{parameter.Name}' of '{TypeName(targetType)}' has no matching source property on '{TypeName(sourceType)}'.",
                            location);
                        return null;
                    }

                    var converted = projection
                        ? ConvertProjectionPath(sourcePath, parameter.Type, sourceExpression, location)
                        : ConvertSourcePath(sourcePath, parameter.Type, sourceExpression, location);
                    if (converted is null)
                    {
                        return null;
                    }

                    constructorArguments.Add(converted);
                    accountedSource?.Add(sourcePath.Segments[0].Name);
                }
            }

            var propertyAssignments = new List<string>();
            var updateStatements = updating ? new StringBuilder() : null;
            var constructionAssignments = new List<string>();
            var postConstructionAssignments = new List<string>();
            foreach (var property in mappedProperties)
            {
                if (config.IgnoreTargetNames.Contains(property.Name))
                {
                    continue;
                }

                SourcePath? sourcePath;
                if (config.PropertiesByTarget.ContainsKey(property.Name))
                {
                    if (!explicitPaths.TryGetValue(property.Name, out sourcePath))
                    {
                        return null;
                    }
                }
                else if (sourceMembers.Direct.ContainsKey(property.Name))
                {
                    if (ignoredSource.Contains(property.Name))
                    {
                        if (config.StrictTarget)
                        {
                            Report(
                                MapperDiagnosticIds.Target,
                                $"The strict target member '{property.Name}' of '{TypeName(targetType)}' is left unmapped by '[MapIgnoreSource]'; skip it explicitly with '[MapIgnoreTarget]'.",
                                location);
                            return null;
                        }

                        continue;
                    }

                    sourcePath = sourceMembers.Direct[property.Name];
                }
                else if (!TryResolveConventionPath(
                    sourceMembers,
                    property.Name,
                    ignoredSource,
                    out sourcePath,
                    out var ambiguousCandidates))
                {
                    if (ambiguousCandidates is not null)
                    {
                        Report(
                            MapperDiagnosticIds.AmbiguousFlatten,
                            $"The target member '{property.Name}' of '{TypeName(targetType)}' matches multiple flattened source paths on '{TypeName(sourceType)}': {DescribePaths(ambiguousCandidates)}. Map it explicitly with '[MapProperty]' or skip it with '[MapIgnoreTarget]'.",
                            location);
                    }
                    else
                    {
                        Report(
                            MapperDiagnosticIds.Target,
                            $"The target member '{property.Name}' of '{TypeName(targetType)}' has no matching source property on '{TypeName(sourceType)}'; map it with '[MapProperty]' or skip it with '[MapIgnoreTarget]'.",
                            location);
                    }

                    return null;
                }

                if (sourcePath is null)
                {
                    Report(
                        MapperDiagnosticIds.Target,
                        $"The target member '{property.Name}' of '{TypeName(targetType)}' has no matching source property on '{TypeName(sourceType)}'; map it with '[MapProperty]' or skip it with '[MapIgnoreTarget]'.",
                        location);
                    return null;
                }

                accountedSource?.Add(sourcePath.Segments[0].Name);
                if (accountedSource is not null && activeConditions.TryGetValue(property.Name, out var usedCondition))
                {
                    accountedSource.Add(usedCondition.Name);
                }

                if (existingTarget is not null)
                {
                    if (!AppendUpdateAssignment(
                        updateStatements!, sourcePath, property, sourceExpression, existingTarget,
                        config.SkipNull, activeConditions, location))
                    {
                        return null;
                    }

                    continue;
                }

                var converted = projection
                    ? ConvertProjectionPath(sourcePath, property.Type, sourceExpression, location)
                    : ConvertSourcePath(sourcePath, property.Type, sourceExpression, location);
                if (converted is null)
                {
                    return null;
                }

                if (activeConditions.TryGetValue(property.Name, out var conditionProperty))
                {
                    if (projection && conditionProperty.UnsupportedInProjection)
                    {
                        Report(MapperDiagnosticIds.Projection,
                            $"Projection condition '{conditionProperty.Name}' cannot be read in an expression tree.", location);
                        return null;
                    }

                    var defaultExpression = DefaultValueExpression(property.Type);
                    converted = "(" + MemberExpression(sourceExpression, conditionProperty) + " ? "
                        + converted + " : " + defaultExpression + ")";
                }

                var assignment = MemberAccess(property.Name) + " = " + converted;
                propertyAssignments.Add(assignment);
                if (property.CanAssignAfterConstruction)
                {
                    postConstructionAssignments.Add(assignment);
                }
                else
                {
                    constructionAssignments.Add(assignment);
                }
            }

            if (accountedSource is not null)
            {
                foreach (var memberName in sourceMembers.Direct.Keys.OrderBy(name => name, StringComparer.Ordinal))
                {
                    _cancellationToken.ThrowIfCancellationRequested();
                    if (!accountedSource.Contains(memberName))
                    {
                        Report(
                            MapperDiagnosticIds.Source,
                            $"The strict source member '{memberName}' of '{TypeName(sourceType)}' is not consumed by the mapping; map it or exclude it explicitly with '[MapIgnoreSource]'.",
                            location);
                    }
                }

                if (_diagnostics.Count > diagnosticsBefore)
                {
                    return null;
                }
            }

            if (updating)
            {
                return new ObjectMapping(updateStatements!.ToString(), null, new List<string>());
            }

            var targetDisplayName = TypeName(targetType);
            string CreateExpression(List<string> assignments)
            {
                var constructor = selectedConstructor is null && assignments.Count != 0
                    ? "new " + targetDisplayName
                    : "new " + targetDisplayName + "(" + string.Join(", ", constructorArguments) + ")";
                return assignments.Count == 0
                    ? constructor
                    : constructor + " { " + string.Join(", ", assignments) + " }";
            }

            // For a recursive reference mapping, construct what C# requires up front, register
            // the instance, then assign mutable members. Re-entering before construction finishes
            // is not representable without bypassing constructors or init/required semantics.
            return new ObjectMapping(
                CreateExpression(propertyAssignments),
                targetType.IsReferenceType ? CreateExpression(constructionAssignments) : null,
                postConstructionAssignments);
        }

        private bool ParametersCanMap(
            IMethodSymbol constructor,
            SourceMemberMap sourceMembers,
            Dictionary<string, SourcePath> explicitPaths,
            HashSet<string> ignoredSource,
            MethodConfig config)
        {
            foreach (var parameter in constructor.Parameters)
            {
                if (config.PropertiesByTarget.ContainsKey(parameter.Name))
                {
                    if (!explicitPaths.ContainsKey(parameter.Name))
                    {
                        return false;
                    }
                }
                else if (!TryResolveConventionPath(sourceMembers, parameter.Name, ignoredSource, out _, out _))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool TryResolveConventionPath(
            SourceMemberMap sourceMembers,
            string targetName,
            HashSet<string> ignoredSource,
            out SourcePath? path,
            out List<SourcePath>? ambiguousCandidates)
        {
            path = null;
            ambiguousCandidates = null;

            if (sourceMembers.Direct.TryGetValue(targetName, out var direct))
            {
                if (!ignoredSource.Contains(targetName))
                {
                    path = direct;
                    return true;
                }

                return false;
            }

            if (!sourceMembers.Flattened.TryGetValue(targetName, out var candidates))
            {
                return false;
            }

            SourcePath? unique = null;
            var count = 0;
            foreach (var candidate in candidates)
            {
                if (ignoredSource.Contains(candidate.Segments[0].Name))
                {
                    continue;
                }

                unique = candidate;
                count++;
            }

            if (count == 1)
            {
                path = unique;
                return true;
            }

            if (count > 1)
            {
                ambiguousCandidates = new List<SourcePath>();
                foreach (var candidate in candidates)
                {
                    if (!ignoredSource.Contains(candidate.Segments[0].Name))
                    {
                        ambiguousCandidates.Add(candidate);
                    }
                }
            }

            return false;
        }

        private SourceMemberMap BuildSourceMemberMap(ITypeSymbol sourceType)
        {
            var map = new SourceMemberMap();
            var directProperties = GetReadableSourceProperties(sourceType);
            foreach (var property in directProperties)
            {
                map.Direct[property.Name] = new SourcePath(new[] { property });
            }

            var ancestors = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
            foreach (var property in directProperties)
            {
                var path = new List<MappableMember> { property };
                CollectFlattened(property.Type, path, ancestors, map);
            }

            return map;
        }

        private void CollectFlattened(
            ITypeSymbol type,
            List<MappableMember> path,
            HashSet<ITypeSymbol> ancestors,
            SourceMemberMap map)
        {
            if (path.Count >= MaxFlattenSegments)
            {
                return;
            }

            var core = NormalizeCore(type);
            if (!IsObjectType(core, allowInterface: true))
            {
                return;
            }

            if (!ancestors.Add(core))
            {
                return;
            }

            foreach (var nested in GetReadableSourceProperties(core))
            {
                path.Add(nested);
                var flattenedName = FlattenedName(path);
                if (!map.Flattened.TryGetValue(flattenedName, out var candidates))
                {
                    candidates = new List<SourcePath>();
                    map.Flattened[flattenedName] = candidates;
                }

                candidates.Add(new SourcePath(path.ToArray()));
                CollectFlattened(nested.Type, path, ancestors, map);
                path.RemoveAt(path.Count - 1);
            }

            ancestors.Remove(core);
        }

        private static string FlattenedName(List<MappableMember> path)
        {
            var builder = new StringBuilder();
            foreach (var segment in path)
            {
                builder.Append(segment.Name);
            }

            return builder.ToString();
        }

        private bool TryResolveExplicitPath(ITypeSymbol sourceType, string sourcePath, out SourcePath path)
        {
            path = null!;
            var segments = new List<MappableMember>();
            var lookupType = NormalizeCore(sourceType);
            foreach (var part in sourcePath.Split('.'))
            {
                if (part.Length == 0)
                {
                    return false;
                }

                MappableMember? found = null;
                foreach (var property in GetReadableSourceProperties(lookupType))
                {
                    if (string.Equals(property.Name, part, StringComparison.Ordinal))
                    {
                        found = property;
                        break;
                    }
                }

                if (found is null)
                {
                    return false;
                }

                segments.Add(found);
                lookupType = NormalizeCore(found.Type);
            }

            if (segments.Count == 0)
            {
                return false;
            }

            path = new SourcePath(segments);
            return true;
        }

        private bool AppendUpdateAssignment(
            StringBuilder body,
            SourcePath path,
            MappableMember target,
            string sourceExpression,
            string targetExpression,
            bool skipNull,
            Dictionary<string, MappableMember> conditions,
            Location location)
        {
            var assignmentTarget = targetExpression + "." + MemberAccess(target.Name);
            var indentation = "        ";
            var hasCondition = conditions.TryGetValue(target.Name, out var condition);
            if (hasCondition)
            {
                body.Append(indentation).Append("if (").Append(MemberExpression(sourceExpression, condition!))
                    .Append(")\n").Append(indentation).Append("{\n");
                indentation += "    ";
            }

            var pathExpression = SourcePathExpression(path, sourceExpression, out var nullableIntermediate);
            var leafType = path.Leaf.Type;
            var mayBeNull = nullableIntermediate || leafType.IsReferenceType || IsNullableValueType(leafType);
            var nullError = "throw new global::System.InvalidOperationException(\"Cannot assign null to a non-nullable target member.\")";

            string? converted;
            if (mayBeNull)
            {
                var value = NextVariable("updateValue");
                body.Append(indentation).Append("if (").Append(pathExpression).Append(" is { } ")
                    .Append(value).Append(")\n").Append(indentation).Append("{\n");
                var nonNullType = NormalizeCore(leafType).WithNullableAnnotation(NullableAnnotation.NotAnnotated);
                var hasExactConverter = FindConverter(leafType, target.Type) is not null;
                var conversionType = hasExactConverter ? leafType : nonNullType;
                var conversionValue = hasExactConverter && IsNullableValueType(leafType)
                    ? "(" + TypeName(leafType) + ")" + value
                    : value;
                converted = Convert(conversionType, target.Type, conversionValue, location);
                if (converted is null)
                {
                    return false;
                }

                body.Append(indentation).Append("    ").Append(assignmentTarget).Append(" = ")
                    .Append(GuardConvertedValue(converted)).Append(";\n")
                    .Append(indentation).Append("}\n");
                if (!skipNull)
                {
                    body.Append(indentation).Append("else\n").Append(indentation).Append("{\n")
                        .Append(indentation).Append("    ");
                    if (IsNullableType(target.Type))
                    {
                        body.Append(assignmentTarget).Append(" = default;");
                    }
                    else
                    {
                        body.Append(nullError).Append(';');
                    }

                    body.Append('\n').Append(indentation).Append("}\n");
                }
            }
            else
            {
                converted = Convert(leafType, target.Type, pathExpression, location);
                if (converted is null)
                {
                    return false;
                }

                body.Append(indentation).Append(assignmentTarget).Append(" = ")
                    .Append(GuardConvertedValue(converted)).Append(";\n");
            }

            if (hasCondition)
            {
                body.Append("        }\n");
            }

            return true;

            string GuardConvertedValue(string expression)
            {
                if (target.Type.IsReferenceType && !IsNullableReference(target.Type))
                {
                    var nullableTarget = TypeName(target.Type.WithNullableAnnotation(NullableAnnotation.Annotated));
                    return "((" + nullableTarget + ")(" + expression + ") ?? " + nullError + ")";
                }

                return expression;
            }
        }

        private static string SourcePathExpression(
            SourcePath path, string sourceExpression, out bool nullableIntermediate)
        {
            var segments = path.Segments;
            var expression = new StringBuilder(sourceExpression);
            nullableIntermediate = false;
            for (var index = 0; index < segments.Count; index++)
            {
                var conditional = index > 0 && IsNullableType(segments[index - 1].Type);
                expression.Append(conditional ? "?." : ".");
                expression.Append(MemberAccess(segments[index].Name));

                if (index < segments.Count - 1 && IsNullableType(segments[index].Type))
                {
                    nullableIntermediate = true;
                }
            }

            return expression.ToString();
        }

        private string? ConvertSourcePath(
            SourcePath path,
            ITypeSymbol targetType,
            string sourceExpression,
            Location location)
        {
            var pathExpression = SourcePathExpression(path, sourceExpression, out var nullableIntermediate);
            var leafType = path.Leaf.Type;
            if (!nullableIntermediate)
            {
                return Convert(leafType, targetType, pathExpression, location);
            }

            if (leafType.IsValueType)
            {
                var leafCore = NormalizeCore(leafType);
                var targetCore = NormalizeCore(targetType);
                var variable = NextVariable("flattened");
                var converted = Convert(leafCore, targetCore, variable, location);
                if (converted is null)
                {
                    return null;
                }

                var targetDisplay = TypeName(targetType);
                return "(" + pathExpression + " is " + TypeName(leafCore) + " " + variable
                    + " ? (" + targetDisplay + ")(" + converted + ") : "
                    + DefaultValueExpression(targetType) + ")";
            }

            var nullableLeafType = leafType.WithNullableAnnotation(NullableAnnotation.Annotated);
            return Convert(nullableLeafType, targetType, pathExpression, location);
        }

        private static bool IsProjectionScalar(ITypeSymbol type)
        {
            var core = NormalizeCore(type);
            return core.TypeKind == TypeKind.Enum
                || (core.SpecialType is SpecialType.System_Boolean or SpecialType.System_Char
                    or SpecialType.System_SByte or SpecialType.System_Byte
                    or SpecialType.System_Int16 or SpecialType.System_UInt16
                    or SpecialType.System_Int32 or SpecialType.System_UInt32
                    or SpecialType.System_Int64 or SpecialType.System_UInt64
                    or SpecialType.System_Single or SpecialType.System_Double
                    or SpecialType.System_Decimal or SpecialType.System_String)
                || IsScalarName(core);
        }

        private string? ConvertProjectionPath(
            SourcePath path,
            ITypeSymbol targetType,
            string sourceExpression,
            Location location)
        {
            var leafType = path.Leaf.Type;
            var conversion = _compilation.ClassifyConversion(leafType, targetType);
            var scalar = IsProjectionScalar(leafType) && IsProjectionScalar(targetType);
            var sourceCore = NormalizeCore(leafType) as INamedTypeSymbol;
            var targetCore = NormalizeCore(targetType) as INamedTypeSymbol;
            var nested = sourceCore is { TypeKind: TypeKind.Class or TypeKind.Interface }
                && targetCore is { TypeKind: TypeKind.Class, IsAbstract: false }
                && IsObjectType(sourceCore, allowInterface: true)
                && IsObjectType(targetCore, allowInterface: false)
                && !IsProjectionUnion(sourceCore) && !IsProjectionUnion(targetCore);
            if (FindConverter(leafType, targetType) is not null
                || (!scalar && !nested) || (scalar && !conversion.IsImplicit) || conversion.IsUserDefined
                || path.Segments.Any(segment => segment.UnsupportedInProjection
                    || segment.Type is INamedTypeSymbol named && named.IsRefLikeType
                    || segment.Type.TypeKind is TypeKind.Pointer or TypeKind.FunctionPointer))
            {
                Report(MapperDiagnosticIds.Projection,
                    $"Projection member '{path.DisplayName}' cannot map '{TypeName(leafType)}' to '{TypeName(targetType)}' using a structural scalar conversion or nested reference DTO construction. Custom converters, cycles, unions, collections and other non-structural conversions are not supported.",
                    location);
                return null;
            }

            var guard = new List<string>();
            var expression = sourceExpression;
            for (var index = 0; index < path.Segments.Count; index++)
            {
                var segment = path.Segments[index];
                expression += "." + MemberAccess(segment.Name);
                if (index == path.Segments.Count - 1)
                {
                    continue;
                }

                if (IsNullableValueType(segment.Type))
                {
                    guard.Add(expression + ".HasValue");
                    expression += ".Value";
                }
                else if (IsNullableReference(segment.Type))
                {
                    // Reference comparison must not bind to a user-defined equality operator.
                    guard.Add("((global::System.Object?)" + expression + " != null)");
                    expression += "!";
                }
            }

            if (nested)
            {
                if (IsNullableReference(leafType))
                {
                    guard.Add("((global::System.Object?)" + expression + " != null)");
                    expression += "!";
                }

                // Like ordinary conventional child mapping, child members use their own
                // names; unlike ordinary mapping, projection inlines the complete expression.
                var child = BuildProjectionObjectMapping(sourceCore!, targetCore!, expression, new MethodConfig(), location);
                if (child is null)
                {
                    return null;
                }

                expression = child.Expression;
            }
            else
            {
                if (NeedsSuppression(leafType, targetType))
                {
                    expression += "!";
                }

                if (!SymbolEqualityComparer.Default.Equals(leafType, targetType))
                {
                    expression = "(" + TypeName(targetType) + ")(" + expression + ")";
                }
            }

            return guard.Count == 0
                ? expression
                : "(" + string.Join(" && ", guard) + " ? " + expression + " : "
                    + DefaultValueExpression(targetType) + ")";
        }

        private static bool IsProjectionUnion(INamedTypeSymbol type)
        {
            for (var current = type; current is not null; current = current.BaseType)
            {
                for (var containing = current; containing is not null; containing = containing.ContainingType)
                {
                    if (HasAttribute(containing, "ResulTus.Union.UnionAttribute"))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private string DefaultValueExpression(ITypeSymbol type)
        {
            var display = TypeName(type);
            return "(default(" + display + "))"
                + (type.IsReferenceType && type.NullableAnnotation != NullableAnnotation.Annotated
                    ? "!"
                    : string.Empty);
        }

        private static string DescribePaths(List<SourcePath> candidates)
        {
            var names = new List<string>(candidates.Count);
            foreach (var candidate in candidates)
            {
                names.Add(candidate.DisplayName);
            }

            names.Sort(StringComparer.Ordinal);
            return string.Join(", ", names);
        }

        private string? Convert(
            ITypeSymbol sourceType,
            ITypeSymbol targetType,
            string sourceExpression,
            Location location)
        {
            _cancellationToken.ThrowIfCancellationRequested();

            var converter = FindConverter(sourceType, targetType);
            if (converter is not null)
            {
                return InvokeConverter(converter, sourceType, targetType, sourceExpression);
            }

            if (SymbolEqualityComparer.Default.Equals(sourceType, targetType))
            {
                return NeedsSuppression(sourceType, targetType)
                    ? "(" + sourceExpression + "!)"
                    : sourceExpression;
            }

            if (_compilation.ClassifyConversion(sourceType, targetType).IsImplicit)
            {
                return NeedsSuppression(sourceType, targetType)
                    ? "(" + sourceExpression + "!)"
                    : sourceExpression;
            }

            var enumSourceCore = NormalizeCore(sourceType);
            var enumTargetCore = NormalizeCore(targetType);
            if (enumSourceCore.TypeKind == TypeKind.Enum
                && enumTargetCore.SpecialType == SpecialType.System_String)
            {
                return ConvertEnumToString(sourceType, targetType, sourceExpression);
            }

            if (enumSourceCore.SpecialType == SpecialType.System_String
                && enumTargetCore.TypeKind == TypeKind.Enum)
            {
                return ConvertStringToEnum(sourceType, targetType, sourceExpression);
            }

            var isOptionSource = TryGetOptionPayload(sourceType, out var optionPayload);
            var isOptionTarget = TryGetOptionPayload(targetType, out var targetOptionPayload);
            if (isOptionSource || isOptionTarget)
            {
                return ConvertOption(
                    sourceType,
                    targetType,
                    isOptionSource,
                    optionPayload,
                    isOptionTarget,
                    targetOptionPayload,
                    sourceExpression,
                    location);
            }

            var isEitherSource = TryGetEitherPayloads(sourceType, out var sourceLeft, out var sourceRight);
            var isEitherTarget = TryGetEitherPayloads(targetType, out var targetLeft, out var targetRight);
            if (isEitherSource || isEitherTarget)
            {
                if (!isEitherSource || !isEitherTarget)
                {
                    Report(
                        MapperDiagnosticIds.Conversion,
                        $"Cannot map '{TypeName(sourceType)}' to '{TypeName(targetType)}': Either<TLeft, TRight> maps only to another Either<...> or through a [MapConverter].",
                        location);
                    return null;
                }

                var leftVariable = NextVariable("left");
                var rightVariable = NextVariable("right");
                var leftExpression = Convert(sourceLeft, targetLeft, leftVariable, location);
                if (leftExpression is null)
                {
                    return null;
                }

                var rightExpression = Convert(sourceRight, targetRight, rightVariable, location);
                if (rightExpression is null)
                {
                    return null;
                }

                var eitherName = "global::ResulTus.Union.Either<"
                    + TypeName(targetLeft) + ", " + TypeName(targetRight) + ">";
                return "(" + sourceExpression + ").Match("
                    + leftVariable + " => " + eitherName + ".Left(" + leftExpression + "), "
                    + rightVariable + " => " + eitherName + ".Right(" + rightExpression + "))";
            }

            if (TryGetDictionaryTarget(targetType, out var targetKey, out var targetValue))
            {
                if (!TryGetDictionarySource(sourceType, out var sourceKey, out var sourceValue))
                {
                    Report(
                        MapperDiagnosticIds.Conversion,
                        $"Cannot map '{TypeName(sourceType)}' to '{TypeName(targetType)}': the target is a dictionary and the source is not a dictionary or sequence of key/value pairs.",
                        location);
                    return null;
                }

                return ConvertDictionary(
                    sourceType,
                    targetType,
                    sourceKey,
                    sourceValue,
                    targetKey,
                    targetValue,
                    sourceExpression,
                    location);
            }

            var isTargetCollection = TryGetTargetCollection(targetType, out var targetKind, out var targetElement);
            var isSourceCollection = TryGetSourceElementType(sourceType, out var sourceElement);
            if (isTargetCollection || isSourceCollection)
            {
                if (!isTargetCollection || !isSourceCollection)
                {
                    Report(
                        MapperDiagnosticIds.Conversion,
                        $"Cannot map '{TypeName(sourceType)}' to '{TypeName(targetType)}': the collection shapes are not supported.",
                        location);
                    return null;
                }

                return ConvertCollection(
                    sourceType,
                    targetType,
                    targetKind,
                    sourceElement,
                    targetElement,
                    sourceExpression,
                    location);
            }

            var sourceCore = NormalizeCore(sourceType);
            var targetCore = NormalizeCore(targetType);
            if (IsObjectType(sourceCore, allowInterface: true) && IsObjectType(targetCore, allowInterface: false))
            {
                var helperName = GetOrCreateHelper(sourceCore, targetCore, location);
                var sourceNullableValue = IsNullableValueType(sourceType);
                var sourceNullableReference = IsNullableReference(sourceType);
                var targetNullable = IsNullableType(targetType);
                var targetDisplay = TypeName(targetType);

                if (sourceNullableValue)
                {
                    var call = GraphCall(helperName, "(" + sourceExpression + ").Value");
                    return targetNullable
                        ? "(" + sourceExpression + ").HasValue ? (" + targetDisplay + ")" + call + " : default(" + targetDisplay + ")"
                        : call;
                }

                if (sourceNullableReference)
                {
                    var call = GraphCall(helperName, "(" + sourceExpression + "!)");
                    return targetNullable
                        ? "(" + sourceExpression + ") is null ? default(" + targetDisplay + ") : (" + targetDisplay + ")" + call
                        : call;
                }

                return GraphCall(helperName, "(" + sourceExpression + ")");
            }

            Report(
                MapperDiagnosticIds.Conversion,
                $"Cannot map '{TypeName(sourceType)}' to '{TypeName(targetType)}': no implicit conversion or [MapConverter] is available.",
                location);
            return null;
        }

        private string? ConvertOption(
            ITypeSymbol sourceType,
            ITypeSymbol targetType,
            bool isOptionSource,
            ITypeSymbol optionPayload,
            bool isOptionTarget,
            ITypeSymbol targetOptionPayload,
            string sourceExpression,
            Location location)
        {
            if (isOptionSource && isOptionTarget)
            {
                var variable = NextVariable("some");
                var inner = Convert(optionPayload, targetOptionPayload, variable, location);
                if (inner is null)
                {
                    return null;
                }

                var optionName = "global::ResulTus.Union.Option<" + TypeName(targetOptionPayload) + ">";
                return "(" + sourceExpression + ").Match("
                    + variable + " => " + optionName + ".Some(" + inner + "), () => "
                    + optionName + ".None)";
            }

            if (isOptionSource)
            {
                if (!IsNullableType(targetType))
                {
                    Report(
                        MapperDiagnosticIds.Conversion,
                        $"Cannot map Option<{TypeName(optionPayload)}> to non-nullable '{TypeName(targetType)}'; map to a nullable target or use a [MapConverter].",
                        location);
                    return null;
                }

                var targetCore = NormalizeCore(targetType);
                var variable = NextVariable("some");
                var inner = Convert(optionPayload, targetCore, variable, location);
                if (inner is null)
                {
                    return null;
                }

                var targetDisplay = TypeName(targetType);
                return "(" + sourceExpression + ").Match("
                    + variable + " => (" + targetDisplay + ")(" + inner + "), () => default("
                    + targetDisplay + "))";
            }

            var optionTypeName = "global::ResulTus.Union.Option<" + TypeName(targetOptionPayload) + ">";
            if (IsNullableType(sourceType))
            {
                var sourceCore = NormalizeCore(sourceType);
                if (IsNullableValueType(sourceType))
                {
                    var inner = Convert(
                        sourceCore,
                        targetOptionPayload,
                        "(" + sourceExpression + ").Value",
                        location);
                    if (inner is null)
                    {
                        return null;
                    }

                    return "(" + sourceExpression + ").HasValue ? " + optionTypeName + ".Some("
                        + inner + ") : " + optionTypeName + ".None";
                }

                var innerReference = Convert(
                    sourceCore,
                    targetOptionPayload,
                    "(" + sourceExpression + "!)",
                    location);
                if (innerReference is null)
                {
                    return null;
                }

                return "(" + sourceExpression + ") is null ? " + optionTypeName + ".None : "
                    + optionTypeName + ".Some(" + innerReference + ")";
            }

            var wrapped = Convert(sourceType, targetOptionPayload, sourceExpression, location);
            return wrapped is null ? null : optionTypeName + ".Some(" + wrapped + ")";
        }

        private static string ConvertEnumToString(
            ITypeSymbol sourceType,
            ITypeSymbol targetType,
            string sourceExpression)
        {
            if (IsNullableValueType(sourceType))
            {
                var call = "(" + sourceExpression + ")?.ToString()";
                return IsNullableType(targetType)
                    ? call
                    : "(" + call + ")!";
            }

            return "(" + sourceExpression + ").ToString()";
        }

        private string ConvertStringToEnum(
            ITypeSymbol sourceType,
            ITypeSymbol targetType,
            string sourceExpression)
        {
            var targetCore = NormalizeCore(targetType);
            var parse = "global::System.Enum.Parse<" + TypeName(targetCore) + ">(" + sourceExpression + ")";
            if (!IsNullableReference(sourceType))
            {
                return IsNullableValueType(targetType)
                    ? "((" + TypeName(targetType) + ")(" + parse + "))"
                    : parse;
            }

            var parseNonNull = "global::System.Enum.Parse<" + TypeName(targetCore) + ">(("
                + sourceExpression + "!))";
            var converted = IsNullableType(targetType)
                ? "((" + TypeName(targetType) + ")(" + parseNonNull + "))"
                : parseNonNull;
            var targetDisplay = TypeName(targetType);
            return "((" + sourceExpression + ") is null ? default(" + targetDisplay + ") : "
                + converted + ")";
        }

        private string? ConvertCollection(
            ITypeSymbol sourceType,
            ITypeSymbol targetType,
            CollectionTargetKind targetKind,
            ITypeSymbol sourceElement,
            ITypeSymbol targetElement,
            string sourceExpression,
            Location location)
        {
            var itemVariable = "item";
            var itemExpression = Convert(sourceElement, targetElement, itemVariable, location);
            if (itemExpression is null)
            {
                return null;
            }

            var sourceNullable = IsNullableType(sourceType);
            var targetNullable = IsNullableType(targetType);
            var nullPreserving = sourceNullable && targetNullable;
            var helperSourceType = nullPreserving ? sourceType : StripNullability(sourceType);
            var helperKey = TypeName(helperSourceType) + "->" + TypeName(targetType) + ":" + targetKind;
            var helperName = GetOrCreateCollectionHelper(
                helperKey,
                name => BuildCollectionHelper(
                    name,
                    helperSourceType,
                    targetType,
                    targetKind,
                    targetElement,
                    itemExpression,
                    nullPreserving));

            var argument = sourceNullable && !targetNullable
                ? "(" + sourceExpression + "!)"
                : sourceExpression;
            return GraphCall(helperName, argument);
        }

        private string GetOrCreateCollectionHelper(string key, Func<string, string> buildMethod)
        {
            if (_collectionHelpers.TryGetValue(key, out var existing))
            {
                return existing;
            }

            var name = "__MapCollection" + _collectionHelperCounter.ToString(CultureInfo.InvariantCulture);
            _collectionHelperCounter++;
            _collectionHelpers[key] = name;
            _collectionHelperOrder.Add((name, buildMethod(name)));
            return name;
        }

        private string BuildCollectionHelper(
            string name,
            ITypeSymbol sourceType,
            ITypeSymbol targetType,
            CollectionTargetKind targetKind,
            ITypeSymbol targetElement,
            string itemExpression,
            bool nullPreserving)
        {
            var targetDisplay = TypeName(targetType);
            var sourceDisplay = TypeName(sourceType);
            var elementDisplay = TypeName(targetElement);
            var countExpression = TryGetSourceCountExpression(sourceType, "source");
            var builder = new StringBuilder();
            builder.Append("    private ").Append(targetDisplay).Append(' ').Append(name)
                .Append('(').Append(sourceDisplay).Append(" source").Append(GraphParameterMarker).Append(")\n");
            builder.Append("    {\n");
            if (nullPreserving)
            {
                builder.Append("        if (source is null)\n        {\n            return null;\n        }\n\n");
            }

            if (targetKind == CollectionTargetKind.Array)
            {
                if (countExpression is not null && targetElement is not IArrayTypeSymbol)
                {
                    builder.Append("        var __result = new ").Append(elementDisplay)
                        .Append('[').Append(countExpression).Append("];\n");
                    builder.Append("        var __index = 0;\n");
                    builder.Append("        foreach (var item in source)\n        {\n");
                    if (sourceType is not IArrayTypeSymbol)
                    {
                        // A collection may change between its Count and the actual enumeration.
                        builder.Append("            if (__index == __result.Length)\n            {\n")
                            .Append("                global::System.Array.Resize(ref __result, __index == 0 ? 4 : checked(__index * 2));\n")
                            .Append("            }\n");
                    }

                    builder.Append("            __result[__index++] = ").Append(itemExpression).Append(";\n");
                    builder.Append("        }\n\n");
                    if (sourceType is not IArrayTypeSymbol)
                    {
                        builder.Append("        if (__index != __result.Length)\n        {\n")
                            .Append("            global::System.Array.Resize(ref __result, __index);\n")
                            .Append("        }\n\n");
                    }

                    builder.Append("        return __result;\n");
                }
                else
                {
                    builder.Append("        var __buffer = new global::System.Collections.Generic.List<")
                        .Append(elementDisplay).Append(">(").Append(countExpression ?? "0").Append(");\n");
                    builder.Append("        foreach (var item in source)\n        {\n");
                    builder.Append("            __buffer.Add(").Append(itemExpression).Append(");\n");
                    builder.Append("        }\n\n");
                    builder.Append("        return __buffer.ToArray();\n");
                }
            }
            else
            {
                var concrete = targetKind == CollectionTargetKind.Set
                    ? "global::System.Collections.Generic.HashSet<" + elementDisplay + ">"
                    : "global::System.Collections.Generic.List<" + elementDisplay + ">";
                builder.Append("        var __result = new ").Append(concrete)
                    .Append('(').Append(countExpression ?? "0").Append(");\n");
                builder.Append("        foreach (var item in source)\n        {\n");
                builder.Append("            __result.Add(").Append(itemExpression).Append(");\n");
                builder.Append("        }\n\n");
                builder.Append("        return __result;\n");
            }

            builder.Append("    }\n");
            return builder.ToString();
        }

        private string? TryGetSourceCountExpression(ITypeSymbol type, string sourceExpression)
        {
            if (type is IArrayTypeSymbol)
            {
                return sourceExpression + ".Length";
            }

            if (!TryGetSourceElementType(type, out var elementType))
            {
                return null;
            }

            // Count is an enumeration contract only on the collection interfaces. A
            // similarly named member of an arbitrary IEnumerable need not be a count.
            bool HasCount(INamedTypeSymbol candidate) =>
                candidate.Arity == 1
                && candidate.ContainingNamespace.ToDisplayString() == "System.Collections.Generic"
                && candidate.OriginalDefinition.MetadataName is "ICollection`1" or "IReadOnlyCollection`1"
                && SymbolEqualityComparer.Default.Equals(candidate.TypeArguments[0], elementType);

            var contract = type is INamedTypeSymbol named && HasCount(named)
                ? named
                : type.AllInterfaces.FirstOrDefault(HasCount);

            return contract is null
                ? null
                : "((" + TypeName(StripNullability(contract)) + ")" + sourceExpression + ").Count";
        }

        private string? ConvertDictionary(
            ITypeSymbol sourceType,
            ITypeSymbol targetType,
            ITypeSymbol sourceKey,
            ITypeSymbol sourceValue,
            ITypeSymbol targetKey,
            ITypeSymbol targetValue,
            string sourceExpression,
            Location location)
        {
            var itemVariable = "item";
            var keyExpression = Convert(sourceKey, targetKey, itemVariable + ".Key", location);
            if (keyExpression is null)
            {
                return null;
            }

            var valueExpression = Convert(sourceValue, targetValue, itemVariable + ".Value", location);
            if (valueExpression is null)
            {
                return null;
            }

            var sourceNullable = IsNullableType(sourceType);
            var targetNullable = IsNullableType(targetType);
            var nullPreserving = sourceNullable && targetNullable;
            var helperSourceType = nullPreserving ? sourceType : StripNullability(sourceType);
            var helperKey = "dict:" + TypeName(helperSourceType) + "->" + TypeName(targetType);
            var helperName = GetOrCreateCollectionHelper(
                helperKey,
                name => BuildDictionaryHelper(
                    name,
                    helperSourceType,
                    targetType,
                    targetKey,
                    targetValue,
                    keyExpression,
                    valueExpression,
                    nullPreserving));

            var argument = sourceNullable && !targetNullable
                ? "(" + sourceExpression + "!)"
                : sourceExpression;
            return GraphCall(helperName, argument);
        }

        private string BuildDictionaryHelper(
            string name,
            ITypeSymbol sourceType,
            ITypeSymbol targetType,
            ITypeSymbol targetKey,
            ITypeSymbol targetValue,
            string keyExpression,
            string valueExpression,
            bool nullPreserving)
        {
            var sourceDisplay = TypeName(sourceType);
            var targetDisplay = TypeName(targetType);
            var countExpression = TryGetSourceCountExpression(sourceType, "source") ?? "0";
            var dictionaryDisplay = "global::System.Collections.Generic.Dictionary<"
                + TypeName(targetKey) + ", " + TypeName(targetValue) + ">";
            var builder = new StringBuilder();
            builder.Append("    private ").Append(targetDisplay).Append(' ').Append(name)
                .Append('(').Append(sourceDisplay).Append(" source").Append(GraphParameterMarker).Append(")\n");
            builder.Append("    {\n");
            if (nullPreserving)
            {
                builder.Append("        if (source is null)\n        {\n            return null;\n        }\n\n");
            }

            builder.Append("        var __result = new ").Append(dictionaryDisplay)
                .Append('(').Append(countExpression).Append(");\n");
            builder.Append("        foreach (var item in source)\n        {\n");
            builder.Append("            __result[").Append(keyExpression).Append("] = ")
                .Append(valueExpression).Append(";\n");
            builder.Append("        }\n\n");
            builder.Append("        return __result;\n");
            builder.Append("    }\n");
            return builder.ToString();
        }

        private string? InvokeConverter(
            ConverterInfo converter,
            ITypeSymbol sourceType,
            ITypeSymbol targetType,
            string sourceExpression)
        {
            var argument = NeedsSuppression(sourceType, converter.ParameterType)
                ? "(" + sourceExpression + "!)"
                : sourceExpression;
            var call = MemberAccess(converter.Name) + "(" + argument + ")";
            return NeedsSuppression(converter.ReturnType, targetType)
                ? "(" + call + "!)"
                : call;
        }

        private ConverterInfo? FindConverter(ITypeSymbol sourceType, ITypeSymbol targetType)
        {
            foreach (var converter in _converters)
            {
                if (SymbolEqualityComparer.Default.Equals(
                        StripNullability(converter.ParameterType),
                        StripNullability(sourceType))
                    && SymbolEqualityComparer.Default.Equals(
                        StripNullability(converter.ReturnType),
                        StripNullability(targetType)))
                {
                    return converter;
                }
            }

            return null;
        }

        private string HelperKey(ITypeSymbol sourceType, ITypeSymbol targetType)
            => TypeName(sourceType) + "->" + TypeName(targetType);

        private string GetOrCreateHelper(ITypeSymbol sourceType, ITypeSymbol targetType, Location location)
        {
            var key = HelperKey(sourceType, targetType);
            if (_helpers.TryGetValue(key, out var existing))
            {
                return existing.Name;
            }

            var unit = new MappingUnit(
                _helperOrder.Count,
                sourceType,
                targetType,
                location);
            _helpers[key] = unit;
            _helperOrder.Add(unit);
            return unit.Name;
        }

        private List<MappableMember> GetReadableSourceProperties(ITypeSymbol type)
        {
            var properties = new List<MappableMember>();
            var seen = new HashSet<string>(StringComparer.Ordinal);

            void AddFrom(INamedTypeSymbol named)
            {
                foreach (var member in named.GetMembers())
                {
                    if (member is IPropertySymbol property)
                    {
                        if (property.IsStatic
                            || property.IsIndexer
                            || property.GetMethod is null
                            || !_compilation.IsSymbolAccessibleWithin(property.GetMethod, _mapper)
                            || !_compilation.IsSymbolAccessibleWithin(property, _mapper))
                        {
                            continue;
                        }

                        if (seen.Add(property.Name))
                        {
                            properties.Add(new MappableMember(property.Name, property.Type,
                                unsupportedInProjection: property.ReturnsByRef || property.ReturnsByRefReadonly));
                        }

                        continue;
                    }

                    if (member is IFieldSymbol field)
                    {
                        if (field.IsStatic
                            || field.IsConst
                            || field.IsImplicitlyDeclared
                            || !_compilation.IsSymbolAccessibleWithin(field, _mapper))
                        {
                            continue;
                        }

                        if (seen.Add(field.Name))
                        {
                            properties.Add(new MappableMember(field.Name, field.Type, unsupportedInProjection: field.IsFixedSizeBuffer));
                        }
                    }
                }
            }

            for (var current = type as INamedTypeSymbol; current is not null; current = current.BaseType)
            {
                AddFrom(current);
            }

            if (type is INamedTypeSymbol namedType && type.TypeKind == TypeKind.Interface)
            {
                foreach (var implemented in namedType.AllInterfaces)
                {
                    AddFrom(implemented);
                }
            }

            properties.Sort(static (left, right) => string.CompareOrdinal(left.Name, right.Name));
            return properties;
        }

        private List<MappableMember> GetWritableTargetProperties(ITypeSymbol type, bool updating = false)
        {
            var properties = new List<MappableMember>();
            var seen = new HashSet<string>(StringComparer.Ordinal);

            for (var current = type as INamedTypeSymbol; current is not null; current = current.BaseType)
            {
                foreach (var member in current.GetMembers())
                {
                    if (updating && !member.IsImplicitlyDeclared && !seen.Add(member.Name))
                    {
                        continue;
                    }

                    if (member is IPropertySymbol property)
                    {
                        if (property.IsStatic
                            || property.IsIndexer
                            || property.SetMethod is null
                            || (updating && (property.SetMethod.IsInitOnly
                                || property.SetMethod.DeclaredAccessibility != Accessibility.Public
                                || property.DeclaredAccessibility != Accessibility.Public))
                            || !_compilation.IsSymbolAccessibleWithin(property.SetMethod, _mapper)
                            || !_compilation.IsSymbolAccessibleWithin(property, _mapper))
                        {
                            continue;
                        }

                        if (updating || seen.Add(property.Name))
                        {
                            properties.Add(new MappableMember(property.Name, property.Type, !property.IsRequired && !property.SetMethod.IsInitOnly, isRequired: property.IsRequired));
                        }

                        continue;
                    }

                    if (member is IFieldSymbol field)
                    {
                        if (field.IsStatic
                            || field.IsConst
                            || field.IsReadOnly
                            || field.IsImplicitlyDeclared
                            || field.IsFixedSizeBuffer
                            || (updating && field.DeclaredAccessibility != Accessibility.Public)
                            || !_compilation.IsSymbolAccessibleWithin(field, _mapper))
                        {
                            continue;
                        }

                        if (updating || seen.Add(field.Name))
                        {
                            properties.Add(new MappableMember(field.Name, field.Type, !field.IsRequired, isRequired: field.IsRequired));
                        }
                    }
                }
            }

            properties.Sort(static (left, right) => string.CompareOrdinal(left.Name, right.Name));
            return properties;
        }

        private bool HasAccessibleParameterlessConstructor(INamedTypeSymbol type)
        {
            if (type.IsValueType)
            {
                return true;
            }

            foreach (var constructor in type.InstanceConstructors)
            {
                if (constructor.Parameters.Length == 0
                    && _compilation.IsSymbolAccessibleWithin(constructor, _mapper))
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsObjectType(ITypeSymbol type, bool allowInterface)
        {
            if (type.SpecialType != SpecialType.None || type.TypeKind == TypeKind.Enum)
            {
                return false;
            }

            if (type is IArrayTypeSymbol || IsScalarName(type) || IsEnumerableType(type))
            {
                return false;
            }

            if (TryGetOptionPayload(type, out _) || TryGetEitherPayloads(type, out _, out _))
            {
                return false;
            }

            if (type.TypeKind == TypeKind.Interface)
            {
                return allowInterface;
            }

            return type.TypeKind is TypeKind.Class or TypeKind.Struct;
        }

        private static bool IsScalarName(ITypeSymbol type)
        {
            var fullName = type.ToDisplayString();
            return fullName == "System.DateTime"
                || fullName == "System.DateTimeOffset"
                || fullName == "System.TimeSpan"
                || fullName == "System.Guid"
                || fullName == "System.DateOnly"
                || fullName == "System.TimeOnly"
                || fullName == "System.Uri"
                || fullName == "System.Version"
                || fullName == "System.Half"
                || fullName == "System.Int128"
                || fullName == "System.UInt128"
                || fullName == "System.Numerics.BigInteger";
        }

        private static bool IsEnumerableType(ITypeSymbol type)
        {
            if (type.SpecialType == SpecialType.System_String)
            {
                return false;
            }

            if (type is IArrayTypeSymbol)
            {
                return true;
            }

            if (type is INamedTypeSymbol named
                && named.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T)
            {
                return true;
            }

            foreach (var implemented in type.AllInterfaces)
            {
                if (implemented.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T
                    || implemented.ToDisplayString() == "System.Collections.IEnumerable")
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryGetSourceElementType(ITypeSymbol type, out ITypeSymbol elementType)
        {
            elementType = null!;
            if (type.SpecialType == SpecialType.System_String)
            {
                return false;
            }

            if (type is IArrayTypeSymbol array)
            {
                if (array.Rank != 1)
                {
                    return false;
                }

                elementType = array.ElementType;
                return true;
            }

            if (type is INamedTypeSymbol named
                && named.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T)
            {
                elementType = named.TypeArguments[0];
                return true;
            }

            foreach (var implemented in type.AllInterfaces)
            {
                if (implemented.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T)
                {
                    elementType = implemented.TypeArguments[0];
                    return true;
                }
            }

            return false;
        }

        private static bool TryGetTargetCollection(
            ITypeSymbol type,
            out CollectionTargetKind kind,
            out ITypeSymbol elementType)
        {
            kind = CollectionTargetKind.Array;
            elementType = null!;
            var core = NormalizeCore(type);

            if (core is IArrayTypeSymbol array)
            {
                if (array.Rank != 1)
                {
                    return false;
                }

                kind = CollectionTargetKind.Array;
                elementType = array.ElementType;
                return true;
            }

            if (core is INamedTypeSymbol named
                && named.Arity == 1
                && named.ContainingNamespace is not null
                && named.ContainingNamespace.ToDisplayString() == "System.Collections.Generic")
            {
                var name = named.Name;
                if (name == "List"
                    || name == "IList"
                    || name == "ICollection"
                    || name == "IEnumerable"
                    || name == "IReadOnlyList"
                    || name == "IReadOnlyCollection")
                {
                    kind = CollectionTargetKind.List;
                    elementType = named.TypeArguments[0];
                    return true;
                }

                if (name == "HashSet"
                    || name == "ISet"
                    || name == "IReadOnlySet")
                {
                    kind = CollectionTargetKind.Set;
                    elementType = named.TypeArguments[0];
                    return true;
                }
            }

            return false;
        }

        private static bool TryGetDictionaryTarget(
            ITypeSymbol type,
            out ITypeSymbol keyType,
            out ITypeSymbol valueType)
        {
            keyType = null!;
            valueType = null!;
            var core = NormalizeCore(type);
            if (core is INamedTypeSymbol named
                && named.Arity == 2
                && named.ContainingNamespace is not null
                && named.ContainingNamespace.ToDisplayString() == "System.Collections.Generic"
                && (named.Name == "Dictionary"
                    || named.Name == "IDictionary"
                    || named.Name == "IReadOnlyDictionary"))
            {
                keyType = named.TypeArguments[0];
                valueType = named.TypeArguments[1];
                return true;
            }

            return false;
        }

        private static bool TryGetDictionarySource(
            ITypeSymbol type,
            out ITypeSymbol keyType,
            out ITypeSymbol valueType)
        {
            keyType = null!;
            valueType = null!;
            var core = NormalizeCore(type);
            if (core is INamedTypeSymbol named)
            {
                if (named.Arity == 2
                    && named.ContainingNamespace is not null
                    && named.ContainingNamespace.ToDisplayString() == "System.Collections.Generic"
                    && (named.Name == "Dictionary" || IsDictionaryInterface(named)))
                {
                    keyType = named.TypeArguments[0];
                    valueType = named.TypeArguments[1];
                    return true;
                }

                foreach (var candidate in named.AllInterfaces)
                {
                    if (IsDictionaryInterface(candidate))
                    {
                        keyType = candidate.TypeArguments[0];
                        valueType = candidate.TypeArguments[1];
                        return true;
                    }
                }
            }

            if (TryGetSourceElementType(core, out var element)
                && element is INamedTypeSymbol pair
                && pair.Arity == 2
                && pair.Name == "KeyValuePair"
                && pair.ContainingNamespace is not null
                && pair.ContainingNamespace.ToDisplayString() == "System.Collections.Generic")
            {
                keyType = pair.TypeArguments[0];
                valueType = pair.TypeArguments[1];
                return true;
            }

            return false;
        }

        private static bool IsDictionaryInterface(INamedTypeSymbol named)
            => named.Arity == 2
                && named.ContainingNamespace is not null
                && named.ContainingNamespace.ToDisplayString() == "System.Collections.Generic"
                && (named.Name == "IDictionary" || named.Name == "IReadOnlyDictionary");

        private static bool TryGetOptionPayload(ITypeSymbol type, out ITypeSymbol payload)
        {
            if (type is INamedTypeSymbol named
                && named.Name == "Option"
                && named.Arity == 1
                && named.ContainingNamespace is not null
                && named.ContainingNamespace.ToDisplayString() == "ResulTus.Union")
            {
                payload = named.TypeArguments[0];
                return true;
            }

            payload = null!;
            return false;
        }

        private static bool TryGetEitherPayloads(
            ITypeSymbol type,
            out ITypeSymbol left,
            out ITypeSymbol right)
        {
            if (type is INamedTypeSymbol named
                && named.Name == "Either"
                && named.Arity == 2
                && named.ContainingNamespace is not null
                && named.ContainingNamespace.ToDisplayString() == "ResulTus.Union")
            {
                left = named.TypeArguments[0];
                right = named.TypeArguments[1];
                return true;
            }

            left = null!;
            right = null!;
            return false;
        }

        private static bool IsNullableValueType(ITypeSymbol type)
            => type is INamedTypeSymbol named
                && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;

        private static bool IsNullableReference(ITypeSymbol type)
            => type.IsReferenceType && type.NullableAnnotation == NullableAnnotation.Annotated;

        private static bool IsNullableType(ITypeSymbol type)
            => IsNullableValueType(type) || IsNullableReference(type);

        private static ITypeSymbol NormalizeCore(ITypeSymbol type)
        {
            var core = IsNullableValueType(type)
                ? ((INamedTypeSymbol)type).TypeArguments[0]
                : type;
            return core.IsReferenceType
                ? core.WithNullableAnnotation(NullableAnnotation.NotAnnotated)
                : core;
        }

        private static ITypeSymbol StripNullability(ITypeSymbol type)
            => type.IsReferenceType ? type.WithNullableAnnotation(NullableAnnotation.NotAnnotated) : type;

        private static bool NeedsSuppression(ITypeSymbol from, ITypeSymbol to)
            => IsNullableReference(from)
                && to.IsReferenceType
                && to.NullableAnnotation != NullableAnnotation.Annotated;

        private string NextVariable(string prefix)
        {
            string name;
            do
            {
                name = "__" + prefix + (_variableCounter++).ToString(CultureInfo.InvariantCulture);
            }
            while (_reservedVariables.Contains(name));

            return name;
        }

        private string TypeName(ITypeSymbol type) => type.ToDisplayString(TypeFormat);

        private static string MemberExpression(string sourceExpression, MappableMember property)
            => sourceExpression + "." + MemberAccess(property.Name);

        private static string MemberAccess(string name)
            => SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None ? "@" + name : name;

        private static string? ReadString(AttributeData attribute, int index)
        {
            if (attribute.ConstructorArguments.Length <= index)
            {
                return null;
            }

            var value = attribute.ConstructorArguments[index].Value as string;
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }

        private static bool HasAttribute(ISymbol symbol, string metadataName)
        {
            foreach (var attribute in symbol.GetAttributes())
            {
                if (attribute.AttributeClass?.ToDisplayString() == metadataName)
                {
                    return true;
                }
            }

            return false;
        }

        private Location MethodLocation(IMethodSymbol method)
        {
            foreach (var reference in method.DeclaringSyntaxReferences)
            {
                if (reference.GetSyntax(_cancellationToken) is MethodDeclarationSyntax declaration)
                {
                    return declaration.Identifier.GetLocation();
                }
            }

            return _syntax.Identifier.GetLocation();
        }

        private Location AttributeLocation(AttributeData attribute, Location fallback)
            => attribute.ApplicationSyntaxReference?.GetSyntax(_cancellationToken).GetLocation() ?? fallback;

        private void Report(string code, string message, Location location)
        {
            var lineSpan = location.GetLineSpan();
            _diagnostics.Add(new MapperDiagnostic(
                code,
                message,
                location.SourceTree?.FilePath,
                location.SourceSpan,
                lineSpan.Span));
        }

        private sealed class MethodConfig
        {
            internal Dictionary<string, MapPropertySpec> PropertiesByTarget { get; } =
                new(StringComparer.Ordinal);

            internal List<MapPropertySpec> Properties { get; } = new();

            internal List<NamedSpec> IgnoreSources { get; } = new();

            internal List<NamedSpec> IgnoreTargets { get; } = new();

            internal HashSet<string> IgnoreSourceNames { get; } = new(StringComparer.Ordinal);

            internal HashSet<string> IgnoreTargetNames { get; } = new(StringComparer.Ordinal);

            internal Dictionary<string, MapConditionSpec> ConditionsByTarget { get; } =
                new(StringComparer.Ordinal);

            internal List<MapConditionSpec> Conditions { get; } = new();

            internal bool StrictSource { get; set; }

            internal bool StrictTarget { get; set; }

            internal bool SkipNull { get; set; }

            internal bool IsEmpty
                => !SkipNull
                    && Properties.Count == 0
                    && IgnoreSources.Count == 0
                    && IgnoreTargets.Count == 0
                    && Conditions.Count == 0;
        }

        private sealed class MappableMember
        {
            internal MappableMember(string name, ITypeSymbol type, bool canAssignAfterConstruction = true,
                bool unsupportedInProjection = false, bool isRequired = false)
            {
                Name = name;
                Type = type;
                CanAssignAfterConstruction = canAssignAfterConstruction;
                UnsupportedInProjection = unsupportedInProjection;
                IsRequired = isRequired;
            }

            internal string Name { get; }

            internal ITypeSymbol Type { get; }

            internal bool CanAssignAfterConstruction { get; }

            internal bool UnsupportedInProjection { get; }

            internal bool IsRequired { get; }
        }

        private sealed class SourceMemberMap
        {
            internal Dictionary<string, SourcePath> Direct { get; } = new(StringComparer.Ordinal);

            internal Dictionary<string, List<SourcePath>> Flattened { get; } = new(StringComparer.Ordinal);
        }

        private sealed class SourcePath
        {
            internal SourcePath(IReadOnlyList<MappableMember> segments)
            {
                Segments = segments;
                var builder = new StringBuilder();
                for (var index = 0; index < segments.Count; index++)
                {
                    if (index > 0)
                    {
                        builder.Append('.');
                    }

                    builder.Append(segments[index].Name);
                }

                DisplayName = builder.ToString();
            }

            internal IReadOnlyList<MappableMember> Segments { get; }

            internal string DisplayName { get; }

            internal MappableMember Leaf => Segments[Segments.Count - 1];
        }

        private sealed class MapPropertySpec
        {
            internal MapPropertySpec(string source, string target, Location location)
            {
                Source = source;
                Target = target;
                Location = location;
            }

            internal string Source { get; }

            internal string Target { get; }

            internal Location Location { get; }
        }

        private sealed class MapConditionSpec
        {
            internal MapConditionSpec(string target, string condition, Location location)
            {
                Target = target;
                Condition = condition;
                Location = location;
            }

            internal string Target { get; }

            internal string Condition { get; }

            internal Location Location { get; }
        }

        private sealed class NamedSpec
        {
            internal NamedSpec(string name, Location location)
            {
                Name = name;
                Location = location;
            }

            internal string Name { get; }

            internal Location Location { get; }
        }

        private sealed class ConverterInfo
        {
            internal ConverterInfo(
                string name,
                bool isStatic,
                ITypeSymbol parameterType,
                ITypeSymbol returnType)
            {
                Name = name;
                IsStatic = isStatic;
                ParameterType = parameterType;
                ReturnType = returnType;
            }

            internal string Name { get; }

            internal bool IsStatic { get; }

            internal ITypeSymbol ParameterType { get; }

            internal ITypeSymbol ReturnType { get; }
        }

        private sealed class TopLevelBody
        {
            internal TopLevelBody(string prefix, string expression, string? objectPair, bool conventional)
            {
                Prefix = prefix;
                Expression = expression;
                ObjectPair = objectPair;
                Conventional = conventional;
            }

            internal string Prefix { get; }
            internal string Expression { get; }
            internal string? ObjectPair { get; }
            internal bool Conventional { get; }
        }

        private sealed class ObjectMapping
        {
            internal ObjectMapping(string expression, string? construction, List<string> assignments)
            {
                Expression = expression;
                Construction = construction;
                Assignments = assignments;
            }

            internal string Expression { get; }
            internal string? Construction { get; }
            internal List<string> Assignments { get; }
        }

        private sealed class MappingUnit
        {
            internal MappingUnit(
                int id,
                ITypeSymbol sourceType,
                ITypeSymbol targetType,
                Location location)
            {
                Id = id;
                Name = "__Map" + id.ToString(CultureInfo.InvariantCulture);
                SourceType = sourceType;
                TargetType = targetType;
                Location = location;
            }

            internal string Name { get; }

            internal ITypeSymbol SourceType { get; }

            internal ITypeSymbol TargetType { get; }

            internal Location Location { get; }

            internal int Id { get; }

            internal bool Expanded { get; set; }

            internal ObjectMapping? Body { get; set; }
        }

        private enum CollectionTargetKind
        {
            Array,
            List,
            Set,
        }
    }
}
