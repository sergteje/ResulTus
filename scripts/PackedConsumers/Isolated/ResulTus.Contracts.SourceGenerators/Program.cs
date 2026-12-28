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

public static partial class PackedContracts<T> where T : class
{
    [Contract]
    public sealed class Input<TTag> where TTag : struct
    {
        [ContractRequired]
        public T? Value { get; set; }
    }
}

[Contract]
public sealed class Form
{
    [ContractRequired]
    public string? Name { get; set; }
}
