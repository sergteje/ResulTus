// Copyright (c) ResulTus. All rights reserved.

using ResulTus.Contracts;

if (!FormValidator.Instance.Validate(new Form { Name = "valid" }).IsSuccess
    || !FormValidator.Instance.Validate(new Form()).IsFailure)
    throw new InvalidOperationException("Generated contract validation failed.");

[Contract]
public sealed class Form
{
    [ContractRequired]
    public string? Name { get; set; }
}
