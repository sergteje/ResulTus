// Copyright (c) ResulTus. All rights reserved.

using ResulTus.Contracts;

if (!FormValidator.Instance.Validate(new Form { Name = "valid" }).IsSuccess
    || !FormValidator.Instance.Validate(new Form()).IsFailure)
    throw new InvalidOperationException("Generated contract validation failed.");

if (!PackedContracts<string>.InputValidator<int>.Instance.Validate(
        new PackedContracts<string>.Input<int> { Value = "valid" }).IsSuccess
    || !PackedContracts<string>.InputValidator<int>.Instance.Validate(
        new PackedContracts<string>.Input<int>()).IsFailure)
    throw new InvalidOperationException("Nested generated contract validation failed.");

var injectedChild = new PackedContracts<string>.InjectedLineValidator<int>(new PackedScopedRule());
var injectedParent = new PackedOrderValidator(injectedChild);
var injectedInvalid = injectedParent.Validate(new PackedOrder
{
    First = new(), Lines = [null, new()],
});
if (!injectedInvalid.TryGetError(out var injectedErrors) || injectedErrors is null
    || injectedErrors.Issues.Count != 2 || injectedErrors.Issues[0].Field != "First.Sku"
    || injectedErrors.Issues[1].Field != "Lines[1].Sku")
    throw new InvalidOperationException("Explicit generic child validator composition failed.");

public static partial class PackedContracts<T> where T : class
{
    [Contract]
    public sealed class Input<TTag> where TTag : struct
    {
        [ContractRequired]
        public T? Value { get; set; }
    }

    [Contract]
    public sealed class InjectedLine<TTag> where TTag : struct
    {
        [ContractRule(typeof(PackedScopedRule), Inject = true)]
        public string Sku { get; set; } = "";
    }
}

[Contract]
public sealed class Form
{
    [ContractRequired]
    public string? Name { get; set; }
}

public sealed class PackedScopedRule : IContractRule<string>
{
    public bool TryValidate(string value, out string? message)
    {
        message = "Required";
        return value.Length > 0;
    }
}

[Contract]
public sealed class PackedOrder
{
    public PackedContracts<string>.InjectedLine<int>? First { get; set; }
    public PackedContracts<string>.InjectedLine<int>?[] Lines { get; set; } = [];
}
