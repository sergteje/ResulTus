// Copyright (c) ResulTus. All rights reserved.

using System.Reflection;

namespace ResulTus.Contracts.Tests;

/// <summary>
/// Tests for asynchronous rules with cancellation and rules resolved from dependency injection.
/// </summary>
public class ContractAsyncAndDiRuleTests
{
    private const string AsyncRuleSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using ResulTus;
        using ResulTus.Contracts;

        namespace Sample;

        public sealed class AsyncDigitsRule : IAsyncContractRule<string>
        {
            public async ValueTask<ContractRuleOutcome> TryValidateAsync(string value, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await Task.Yield();
                return value is not null && value.Contains('1')
                    ? ContractRuleOutcome.Invalid("digits are not allowed")
                    : ContractRuleOutcome.Valid;
            }
        }

        [Contract]
        public sealed class AsyncForm
        {
            [ContractRequired]
            public string? Name { get; set; }

            [ContractRule(typeof(AsyncDigitsRule), Message = "fallback msg", Code = "ASYNC")]
            public string? Text { get; set; }
        }

        public static class Probe
        {
            public static string Valid()
                => __ContractProbe.Describe(AsyncFormValidator.Instance
                    .ValidateAsync(new AsyncForm { Name = "Ann", Text = "abc" }, CancellationToken.None)
                    .GetAwaiter().GetResult());

            public static string Invalid()
                => __ContractProbe.Describe(AsyncFormValidator.Instance
                    .ValidateAsync(new AsyncForm { Name = "", Text = "a1" }, CancellationToken.None)
                    .GetAwaiter().GetResult());

            public static string Canceled()
            {
                using var source = new CancellationTokenSource();
                source.Cancel();
                try
                {
                    AsyncFormValidator.Instance
                        .ValidateAsync(new AsyncForm { Name = "Ann", Text = "abc" }, source.Token)
                        .GetAwaiter().GetResult();
                    return "not canceled";
                }
                catch (OperationCanceledException)
                {
                    return "canceled";
                }
            }
        }
        """;

    private const string InjectedRuleSource = """
        using ResulTus;
        using ResulTus.Contracts;

        namespace Sample;

        public interface INamePolicy
        {
            bool IsAllowed(string value);
        }

        public sealed class NamePolicy : INamePolicy
        {
            public bool IsAllowed(string value) => value.StartsWith("A", System.StringComparison.Ordinal);
        }

        public sealed class AllowedNameRule : IContractRule<string>
        {
            private readonly INamePolicy _policy;

            public AllowedNameRule(INamePolicy policy) => _policy = policy;

            public bool TryValidate(string value, out string? errorMessage)
            {
                if (value is not null && !_policy.IsAllowed(value))
                {
                    errorMessage = "not allowed";
                    return false;
                }

                errorMessage = null;
                return true;
            }
        }

        [Contract]
        public sealed class DiForm
        {
            [ContractRule(typeof(AllowedNameRule), Inject = true, Code = "ALLOWED")]
            public string? Name { get; set; }
        }

        public static class Probe
        {
            public static string Validate(string? value)
            {
                var validator = new DiFormValidator(new AllowedNameRule(new NamePolicy()));
                return __ContractProbe.Describe(validator.Validate(new DiForm { Name = value }));
            }
        }
        """;

    private const string NestedInjectedSource = """
        using ResulTus;
        using ResulTus.Contracts;

        namespace Sample;

        public interface INamePolicy
        {
            bool IsAllowed(string value);
        }

        public sealed class NamePolicy : INamePolicy
        {
            public bool IsAllowed(string value) => value == "Ann";
        }

        public sealed class AllowedNameRule : IContractRule<string>
        {
            private readonly INamePolicy _policy;

            public AllowedNameRule(INamePolicy policy) => _policy = policy;

            public bool TryValidate(string value, out string? errorMessage)
            {
                errorMessage = null;
                return _policy.IsAllowed(value ?? string.Empty);
            }
        }

        [Contract]
        public sealed class InjectedChild
        {
            [ContractRule(typeof(AllowedNameRule), Inject = true)]
            public string? Name { get; set; }
        }

        [Contract]
        public sealed class Parent
        {
            public InjectedChild? Child { get; set; }
        }

        public static class Probe
        {
            public static string Validate(string value)
                => __ContractProbe.Describe(new ParentValidator(new InjectedChildValidator(new AllowedNameRule(new NamePolicy())))
                    .Validate(new Parent { Child = new InjectedChild { Name = value } }));
        }
        """;

    /// <summary>
    /// GIVEN a contract with an async rule
    /// WHEN the generator runs and the validator validates valid, invalid and canceled inputs
    /// THEN the generated async validator MUST run the rule, carry its message or fallback and
    /// propagate cancellation.
    /// </summary>
    [Fact]
    public void AsyncRule_ShouldGenerateAsyncValidatorAndHonorCancellation()
    {
        var run = ContractGeneratorHarness.Run(AsyncRuleSource);

        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
        run.Text.Should().Contain("IContractAsyncValidator<global::Sample.AsyncForm>");
        run.Text.Should().Contain("ValidateAsync");
        run.Text.Should().NotContain("IContractValidator<");

        var assembly = run.Emit();
        Call(assembly, "Valid").Should().Be("ok");
        Call(assembly, "Invalid").Should().Be("Name:A value is required.:Contract.Required|Text:digits are not allowed:ASYNC");
        Call(assembly, "Canceled").Should().Be("canceled");
    }

    /// <summary>
    /// GIVEN a rule marked with <c>Inject = true</c> whose class has no parameterless constructor
    /// WHEN the generator runs
    /// THEN the validator MUST take the rule through its constructor, expose no static Instance and
    /// validate through the injected rule.
    /// </summary>
    [Fact]
    public void InjectedRule_ShouldUseConstructorInjectionAndValidate()
    {
        var run = ContractGeneratorHarness.Run(InjectedRuleSource);

        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
        run.Text.Should().Contain("public DiFormValidator(global::Sample.AllowedNameRule rule0)");
        run.Text.Should().NotContain("Instance = new DiFormValidator()");
        run.Text.Should().Contain("__rule0 = rule0;");

        var assembly = run.Emit();
        Call(assembly, "Validate", "Ann").Should().Be("ok");
        Call(assembly, "Validate", "Bob").Should().Be("Name:not allowed:ALLOWED");
    }

    /// <summary>
    /// GIVEN a parent contract whose nested contract declares an injected rule
    /// WHEN the generator runs
    /// THEN it MUST expose the explicit child dependency and validate with the registered rule.
    /// </summary>
    [Fact]
    public void NestedInjectedRule_ShouldUseExplicitChildDependency()
    {
        var run = ContractGeneratorHarness.Run(NestedInjectedSource);

        run.Diagnostics.Should().BeEmpty();
        run.ShouldCompile();
        run.Text.Should().Contain("public ParentValidator(global::Sample.InjectedChildValidator __childDependency0)");
        run.Text.Should().NotContain("Instance = new ParentValidator()");
        var assembly = run.Emit();
        Call(assembly, "Validate", "Ann").Should().Be("ok");
        Call(assembly, "Validate", "Bob").Should().Be("Child.Name:The value is invalid.:Contract.Rule");
    }

    private static object? Call(Assembly assembly, string methodName, params object?[] arguments)
        => ContractGeneratorHarness.Invoke(assembly, "Sample.Probe", methodName, arguments);
}
