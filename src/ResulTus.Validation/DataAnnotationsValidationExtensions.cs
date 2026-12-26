// Copyright (c) ResulTus. All rights reserved.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace ResulTus.Validation;

/// <summary>
/// Validates an object against its <see cref="System.ComponentModel.DataAnnotations"/> attributes and
/// returns a <see cref="Result{TSuccess,TError}"/> carrying every failure.
/// </summary>
/// <remarks>
/// Every property is checked, not only the ones carrying <see cref="RequiredAttribute"/>. A failure
/// reported without a member name is kept under the empty field name rather than dropped.
/// </remarks>
public static class DataAnnotationsValidationExtensions
{
    /// <summary>
    /// Validates <paramref name="instance"/> against its DataAnnotations attributes.
    /// </summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <param name="instance">The instance to validate.</param>
    /// <returns>
    /// A success carrying <paramref name="instance"/> when it is valid, or a failure carrying a
    /// <see cref="ValidationErrors"/> with one issue per violated attribute.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="instance"/> is <c>null</c>.</exception>
    /// <remarks>
    /// <see cref="System.ComponentModel.DataAnnotations"/> validation reflects over the properties of
    /// <typeparamref name="T"/>, whose set cannot be discovered statically, so this method carries
    /// <see cref="RequiresUnreferencedCodeAttribute"/> honestly instead of silencing the analyzer.
    /// Callers that trim must keep the validated type's members reachable, or call it from code that
    /// is not trimmed.
    /// </remarks>
    [RequiresUnreferencedCode(
        "DataAnnotations validation reflects over the properties of the validated type, which trimming may remove.")]
    public static Result<T, ValidationErrors> ValidateAnnotations<T>(this T instance)
    {
        ArgumentNullException.ThrowIfNull(instance);

        var context = new ValidationContext(instance);
        var results = new List<ValidationResult>();

        if (Validator.TryValidateObject(instance, context, results, validateAllProperties: true))
        {
            return Result<T, ValidationErrors>.Success(instance);
        }

        var issues = new List<ValidationIssue>(results.Count);

        foreach (var result in results)
        {
            var message = result.ErrorMessage ?? "The value is invalid.";

            if (result.MemberNames.Any())
            {
                foreach (var member in result.MemberNames)
                {
                    issues.Add(new ValidationIssue(member, message));
                }
            }
            else
            {
                issues.Add(new ValidationIssue(string.Empty, message));
            }
        }

        return Result<T, ValidationErrors>.Failure(new ValidationErrors(issues));
    }

    /// <summary>
    /// Validates only the selected top-level properties using their DataAnnotations attributes.
    /// </summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <param name="instance">The instance to validate.</param>
    /// <param name="propertyNames">Exact, case-sensitive property names, in evaluation order.</param>
    /// <returns>A success carrying the same instance if all selected properties pass, or a failure
    /// containing their reported issues in selection order.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="instance"/> or <paramref name="propertyNames"/> is null.</exception>
    /// <exception cref="ArgumentException">The selection is empty or contains an empty, unknown or duplicate property name.</exception>
    /// <remarks>
    /// Only readable public instance properties exposed by the runtime type's DataAnnotations property
    /// descriptors can be selected. Nested paths and indexers are not supported. The entire selection is
    /// checked before reading any property value. Property attributes retain the original instance in
    /// their validation context, so a selected cross-property rule can read other properties.
    /// Type-level attributes and <see cref="IValidatableObject"/> are not evaluated. Success is limited
    /// to the selected properties, not the whole object's validity. Like <see cref="ValidateAnnotations{T}"/>,
    /// this method requires runtime metadata and is not trim-safe without preserving that metadata.
    /// </remarks>
    [RequiresUnreferencedCode(
        "DataAnnotations validation reflects over the properties of the validated type, which trimming may remove.")]
    public static Result<T, ValidationErrors> ValidateAnnotationProperties<T>(
        this T instance, params string[] propertyNames)
    {
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentNullException.ThrowIfNull(propertyNames);

        if (propertyNames.Length == 0)
        {
            throw new ArgumentException("Select at least one property.", nameof(propertyNames));
        }

        object boxedInstance = instance!;
        var properties = TypeDescriptor.GetProperties(boxedInstance.GetType());
        var selected = new PropertyDescriptor[propertyNames.Length];
        var seen = new HashSet<string>(StringComparer.Ordinal);

        // Validate and snapshot the whole selection before invoking any getter or validation rule.
        for (var index = 0; index < propertyNames.Length; index++)
        {
            var name = propertyNames[index];
            if (string.IsNullOrWhiteSpace(name)
                || !seen.Add(name)
                || properties.Find(name, ignoreCase: false) is not { } property)
            {
                throw new ArgumentException(
                    $"Unknown, empty or duplicate property name at index {index}.", nameof(propertyNames));
            }

            selected[index] = property;
        }

        var issues = new List<ValidationIssue>();
        var results = new List<ValidationResult>();
        foreach (var property in selected)
        {
            var context = new ValidationContext(boxedInstance) { MemberName = property.Name };
            results.Clear();
            if (Validator.TryValidateProperty(property.GetValue(boxedInstance), context, results))
            {
                continue;
            }

            foreach (var result in results)
            {
                var message = result.ErrorMessage ?? "The value is invalid.";
                var hasMember = false;
                foreach (var member in result.MemberNames)
                {
                    issues.Add(new ValidationIssue(member, message));
                    hasMember = true;
                }

                if (!hasMember)
                {
                    issues.Add(new ValidationIssue(property.Name, message));
                }
            }
        }

        return issues.Count == 0
            ? Result<T, ValidationErrors>.Success(instance)
            : Result<T, ValidationErrors>.Failure(new ValidationErrors(issues));
    }
}
