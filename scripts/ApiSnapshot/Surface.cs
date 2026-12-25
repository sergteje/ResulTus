// Copyright (c) ResulTus. All rights reserved.

// The public-surface extraction shared by the ApiSnapshot tool (which writes the contract
// snapshots) and the API-compatibility tests (which re-derive it and diff against them).
// Deliberately reflection-only: no Roslyn, no source rewriting — the loaded assemblies ARE
// the contract.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Reflection;

namespace ResulTus.ApiSurface;

/// <summary>
/// The shipped assemblies whose public members form the contract.
/// </summary>
/// <remarks>
/// The analyzers and the source generator are NOT in the list by design: their public surface
/// is the attribute and metadata contract, exercised by their own test projects in-process
/// against Roslyn, which a managed reflection script would load out of context.
/// </remarks>
public static class ShippedAssemblies
{
    public static readonly string[] Names =
    [
        "ResulTus",
        "ResulTus.Extensions",
        "ResulTus.Collections",
        "ResulTus.Serialization",
        "ResulTus.AspNetCore",
        "ResulTus.HttpClient",
        "ResulTus.Logging",
        "ResulTus.Diagnostics",
        "ResulTus.Validation",
        "ResulTus.Validation.FluentValidation",
        "ResulTus.Testing",
        "ResulTus.Mediator",
        "ResulTus.Union",
        "ResulTus.Contracts",
        "ResulTus.Contracts.Mediator",
        "ResulTus.Resilience",
        "ResulTus.Resilience.DependencyInjection",
        "ResulTus.Workflow",
        "ResulTus.Mapper",
    ];

    /// <summary>
    /// Resolves every shipped assembly through the currently loaded types: the tool and the test
    /// project reference them, so one touch per assembly is enough to locate it.
    /// </summary>
    public static Assembly Resolve(string name) => name switch
    {
        "ResulTus" => typeof(ResulTus.Error).Assembly,
        "ResulTus.Extensions" => typeof(Extensions.ResultExtensions).Assembly,
        "ResulTus.Collections" => typeof(Collections.ResultCollectionExtensions).Assembly,
        "ResulTus.Serialization" => typeof(Serialization.UnitResultJsonConverter).Assembly,
        "ResulTus.AspNetCore" => typeof(AspNetCore.ResultHttpStatus).Assembly,
        "ResulTus.HttpClient" => typeof(HttpClient.HttpClientError).Assembly,
        "ResulTus.Logging" => typeof(Logging.ResultLoggingExtensions).Assembly,
        "ResulTus.Diagnostics" => typeof(Diagnostics.ResultDiagnostics).Assembly,
        "ResulTus.Validation" => typeof(Validation.ValidationErrors).Assembly,
        "ResulTus.Validation.FluentValidation" => typeof(Validation.FluentValidation.FluentValidationExtensions).Assembly,
        "ResulTus.Testing" => typeof(Testing.ResultAssertions).Assembly,
        "ResulTus.Mediator" => typeof(Mediator.IMediator).Assembly,
        "ResulTus.Union" => typeof(Union.Option<>).Assembly,
        "ResulTus.Contracts" => typeof(Contracts.ContractAttribute).Assembly,
        "ResulTus.Contracts.Mediator" => typeof(Contracts.Mediator.ContractValidationBehavior<,>).Assembly,
        "ResulTus.Resilience" => typeof(Resilience.ResiliencePolicy).Assembly,
        "ResulTus.Resilience.DependencyInjection" => typeof(Resilience.DependencyInjection.ResilienceServiceCollectionExtensions).Assembly,
        "ResulTus.Workflow" => typeof(Workflow.WorkflowError).Assembly,
        "ResulTus.Mapper" => typeof(Mapper.MapperAttribute).Assembly,
        _ => throw new InvalidOperationException($"Unknown shipped assembly '{name}'."),
    };
}

/// <summary>
/// Builds the sorted, deterministic public-surface lines of one assembly.
/// </summary>
public static class Surface
{
    /// <summary>
    /// Every public line of <paramref name="assembly"/>, sorted: one <c>T:</c> line per public
    /// type and its nested public types, and one line per member, sorted within each type.
    /// </summary>
    public static IReadOnlyList<string> Lines(Assembly assembly)
    {
        var lines = new List<string>();

        foreach (var type in PublicTypes(assembly).OrderBy(Clean, StringComparer.Ordinal))
        {
            lines.Add(GetLine(type));

            foreach (var memberLine in MemberLines(type))
            {
                lines.Add(memberLine);
            }
        }

        var duplicate = lines.GroupBy(line => line, StringComparer.Ordinal).FirstOrDefault(group => group.Count() > 1);
        if (duplicate is not null)
        {
            throw new InvalidOperationException($"Ambiguous public signature in {assembly.GetName().Name}: {duplicate.Key}");
        }

        return lines;
    }

    // GetExportedTypes already includes visible nested types.
    private static IEnumerable<Type> PublicTypes(Assembly assembly) => assembly.GetExportedTypes();

    internal static string[] Difference(IEnumerable<string> left, IEnumerable<string> right)
    {
        var counts = right.GroupBy(line => line, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        var delta = new List<string>();
        foreach (var line in left)
        {
            if (counts.TryGetValue(line, out var remaining) && remaining > 0)
            {
                counts[line] = remaining - 1;
            }
            else
            {
                delta.Add(line);
            }
        }

        return delta.ToArray();
    }

    private static string GetLine(Type type) => TypeLine(type);

    [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage("Trimming", "IL2075",
        Justification = "This reflection-only tool runs against full, untrimmed build assemblies.")]
    internal static string TypeLine(Type type)
    {
        var kind = type.IsInterface ? "interface"
            : type.IsEnum ? "enum"
            : type.IsValueType ? "struct"
            : type.IsAbstract && type.IsSealed ? "static class"
            : type.IsAbstract ? "abstract class"
            : type.IsSealed ? "sealed class"
            : "class";
        // Interfaces supplied by the base class are already covered by its identity. Do not
        // fingerprint the framework's inherited interface inventory (which can vary by TFM).
        var inherited = type.BaseType?.GetInterfaces() ?? Type.EmptyTypes;
        var interfaces = type.GetInterfaces().Except(inherited)
            .Select(Clean).OrderBy(name => name, StringComparer.Ordinal);
        var baseType = type.IsEnum ? Enum.GetUnderlyingType(type) : type.BaseType;
        var inheritance = baseType is null ? interfaces : new[] { Clean(baseType) }.Concat(interfaces);
        var names = string.Join(", ", inheritance);
        return $"T: {kind} {Clean(type)}{(names.Length == 0 ? "" : " : " + names)}{Constraints(type.GetGenericArguments())}";
    }

    internal static IEnumerable<string> MemberLines(Type type)
    {
        const BindingFlags Flags =
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static |
            BindingFlags.DeclaredOnly;

        var owner = Clean(type);
        static string Modifier(bool isStatic) => isStatic ? "static " : string.Empty;

        foreach (var constructor in type.GetConstructors(Flags))
        {
            yield return $"M: {owner}.ctor({RenderParameters(constructor)})";
        }

        foreach (var field in type.GetFields(Flags))
        {
            var value = field.IsLiteral
                ? " = " + LiteralValue(field.GetRawConstantValue())
                : string.Empty;
            yield return $"F: {Modifier(field.IsStatic)}{Clean(field.FieldType)} {owner}.{field.Name}{value}";
        }

        foreach (var @event in type.GetEvents(Flags))
        {
            yield return $"E: {Modifier(@event.AddMethod?.IsStatic == true)}{Clean(@event.EventHandlerType!)} {owner}.{@event.Name}";
        }

        foreach (var property in type.GetProperties(Flags))
        {
            var getter = property.GetMethod?.IsPublic == true ? "get; " : string.Empty;
            var setter = property.SetMethod?.IsPublic == true
                ? (HasRequiredModifier(property.SetMethod.ReturnParameter, "System.Runtime.CompilerServices.IsExternalInit")
                    ? "init; " : "set; ")
                : string.Empty;
            var indices = property.GetIndexParameters();
            var index = indices.Length == 0 ? string.Empty : $"[{RenderParameters(indices)}]";
            var modifier = Modifier((property.GetMethod ?? property.SetMethod)!.IsStatic);
            yield return $"P: {modifier}{Clean(property.PropertyType)} {owner}.{property.Name}{index} {{ {getter}{setter}}}";
        }

        foreach (var method in type.GetMethods(Flags))
        {
            if (method.IsSpecialName && method.Name.StartsWith("op_", StringComparison.Ordinal))
            {
                yield return $"O: {owner}.{method.Name}({RenderParameters(method)}) -> {RenderReturn(method.ReturnParameter)}";
                continue;
            }

            if (method.IsSpecialName)
            {
                continue;
            }

            var args = method.GetGenericArguments();
            var suffix = args.Length == 0 ? string.Empty : $"<{string.Join(", ", args.Select(a => a.Name))}>";
            yield return $"M: {Modifier(method.IsStatic)}{owner}.{method.Name}{suffix}({RenderParameters(method)}) -> {RenderReturn(method.ReturnParameter)}{Constraints(args)}";
        }
    }

    /// <summary>
    /// Renders a type's identity: arity stripped into angle brackets, nested types dotted, value
    /// and reference layers dissolved so the same member yields one spelling per surface.
    /// </summary>
    private static string Clean(Type type)
    {
        if (type.IsByRef || type.IsPointer)
        {
            type = type.GetElementType()!;
        }

        if (type.IsArray)
        {
            var rank = type.GetArrayRank();
            var dimensions = rank == 1 && !type.IsSZArray ? "*" : new string(',', rank - 1);
            return $"{Clean(type.GetElementType()!)}[{dimensions}]";
        }

        // Constructed open generics have no FullName, but their generic definition does.
        // Keep the namespace: two distinct generic base/interface contracts must not collide.
        var name = type.FullName
            ?? (type.IsGenericType ? type.GetGenericTypeDefinition().FullName : null)
            ?? type.Name;
        var arity = name.IndexOf('`');
        if (arity < 0)
        {
            return name;
        }

        var baseName = name[..arity];
        if (!type.IsGenericType)
        {
            return baseName;
        }

        return baseName + "<" + string.Join(", ", type.GetGenericArguments().Select(Clean)) + ">";
    }

    private static string Constraints(Type[] arguments)
    {
        var clauses = new List<string>();
        foreach (var argument in arguments)
        {
            var flags = argument.GenericParameterAttributes;
            var parts = new List<string>();
            if (flags.HasFlag(GenericParameterAttributes.ReferenceTypeConstraint))
            {
                parts.Add("class");
            }

            var valueType = flags.HasFlag(GenericParameterAttributes.NotNullableValueTypeConstraint);
            if (valueType)
            {
                parts.Add("struct");
            }

            parts.AddRange(argument.GetGenericParameterConstraints()
                .Where(type => !valueType || type != typeof(ValueType))
                .Select(Clean).OrderBy(name => name, StringComparer.Ordinal));
            if (!valueType && flags.HasFlag(GenericParameterAttributes.DefaultConstructorConstraint))
            {
                parts.Add("new()");
            }

            if (parts.Count > 0)
            {
                clauses.Add($" where {argument.Name} : {string.Join(", ", parts)}");
            }
        }

        return string.Concat(clauses);
    }

    // CLR literal fields are embedded in compiled consumers. Quote text so that null,
    // a string containing "null", and strings with control characters remain distinct.
    private static string LiteralValue(object? value) => value switch
    {
        null => "null",
        string text => JsonSerializer.Serialize(text),
        char character => JsonSerializer.Serialize(character),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)!,
    };

    private static string DefaultValue(ParameterInfo parameter)
    {
        if (!parameter.HasDefaultValue)
        {
            return parameter.IsOptional ? " [optional]" : string.Empty;
        }

        return " = " + (parameter.RawDefaultValue switch
        {
            null => "default",
            string text => JsonSerializer.Serialize(text),
            char character => JsonSerializer.Serialize(character),
            var value => Convert.ToString(value, CultureInfo.InvariantCulture),
        });
    }

    private static bool HasRequiredModifier(ParameterInfo parameter, string name)
        => parameter.GetRequiredCustomModifiers().Any(modifier => modifier.FullName == name);

    private static string RenderReturn(ParameterInfo parameter)
    {
        var direction = parameter.ParameterType.IsByRef
            ? (HasRequiredModifier(parameter, "System.Runtime.InteropServices.InAttribute") ? "ref readonly " : "ref ")
            : string.Empty;
        return direction + Clean(parameter.ParameterType);
    }

    private static string RenderParameters(MethodBase method)
        => RenderParameters(method.GetParameters());

    private static string RenderParameters(ParameterInfo[] parameters)
    {
        return parameters.Length == 0
            ? string.Empty
            : string.Join(
                ", ",
                parameters.Select(parameter =>
                {
                    var direction = parameter.ParameterType.IsByRef
                        ? (parameter.IsOut ? "out "
                            : parameter.GetCustomAttributesData().Any(attribute =>
                                attribute.AttributeType.FullName == "System.Runtime.CompilerServices.RequiresLocationAttribute")
                                ? "ref readonly "
                                : parameter.IsIn ? "in " : "ref ")
                        : string.Empty;
                    return $"{direction}{Clean(parameter.ParameterType)} {parameter.Name}{DefaultValue(parameter)}";
                }));
    }
}
