// Copyright (c) ResulTus. All rights reserved.

using BenchmarkDotNet.Attributes;
using ResulTus.Contracts;
using ResulTus.Validation;

namespace ResulTus.Benchmarks;

[MemoryDiagnoser]
public class ContractContextBenchmark
{
    private const int Threshold = 10;
    private readonly OrderValidator _fixedValidator = new(useContext: false);
    private readonly OrderValidator _contextValidator = new(useContext: true);
    private readonly ContractValidationContext<int> _context = new(Threshold);
    private Order _order = null!;

    [Params(16)]
    public int Lines { get; set; }

    [Params("Success", "EarlyFailure", "LateFailure")]
    public string Scenario { get; set; } = null!;

    [GlobalSetup]
    public void Setup()
    {
        _order = new Order(new Line(Scenario == "EarlyFailure" ? 11 : 5), Enumerable.Range(0, Lines)
            .Select(index => new Line(Scenario == "LateFailure" && index == Lines - 1 ? 11 : 5)).ToArray());
        var fixedResult = FixedRule();
        var contextResult = ContextRule();
        if (Scenario == "Success")
        {
            if (!fixedResult.TryGetValue(out var expected) || !contextResult.TryGetValue(out var actual) ||
                !ReferenceEquals(actual, _order) || !ReferenceEquals(expected, _order))
                throw new InvalidOperationException("Nested validator success fixture mismatch.");
        }
        else if (!fixedResult.TryGetError(out var expected) || !contextResult.TryGetError(out var actual) ||
                 expected is null || actual is null || !expected.Issues.SequenceEqual(actual.Issues) || !actual.Issues.SequenceEqual(new[]
                 {
                     new ValidationIssue(Scenario == "EarlyFailure" ? "Single.Amount" : $"Lines[{Lines - 1}].Amount",
                         "Amount exceeds limit.", "AMOUNT_LIMIT"),
                 }))
        {
            throw new InvalidOperationException("Nested validator error path or payload mismatch.");
        }
    }

    [Benchmark(Baseline = true)]
    public Result<Order, ValidationErrors> FixedRule() => _fixedValidator.Validate(_order);

    [Benchmark]
    public Result<Order, ValidationErrors> ContextRule() => _contextValidator.ValidateWithContext(_order, _context);

    public sealed record Line(int Amount);
    public sealed record Order(Line Single, Line[] Lines);

    private sealed class OrderValidator : ContractValidator<Order>
    {
        public OrderValidator(bool useContext)
        {
            RuleFor(x => x.Single).ChildRules(child => AddRule(child, useContext));
            RuleForEach(x => x.Lines).ChildRules(child => AddRule(child, useContext));
        }

        private static void AddRule(ContractChildRuleBuilder<Line> child, bool useContext)
        {
            var rule = child.RuleFor(x => x.Amount);
            if (useContext)
                rule.MustWithContext<int>((_, amount, context) => amount <= context.Data);
            else
                rule.Must(amount => amount <= Threshold);
            rule.WithMessage("Amount exceeds limit.").WithErrorCode("AMOUNT_LIMIT");
        }
    }
}
