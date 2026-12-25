// Copyright (c) ResulTus. All rights reserved.

using ResulTus.Mapper;

if (new CustomerMapper().ToDto(new Customer { Id = 42 }).Id != 42)
    throw new InvalidOperationException("Generated mapper failed.");

public sealed class Customer { public int Id { get; set; } }
public sealed class CustomerDto { public int Id { get; set; } }
[Mapper]
public partial class CustomerMapper
{
    public partial CustomerDto ToDto(Customer source);
}
