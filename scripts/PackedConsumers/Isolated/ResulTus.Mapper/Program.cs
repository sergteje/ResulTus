// Copyright (c) ResulTus. All rights reserved.

using ResulTus.Mapper;

if (new CustomerMapper().ToDto(new Customer { Id = 42 }).Id != 42)
    throw new InvalidOperationException("Generated mapper failed.");

var existing = new CustomerDto { Id = 1 };
new CustomerMapper().Update(new Customer { Id = 42 }, existing);
if (existing.Id != 42)
    throw new InvalidOperationException("Generated mapper update failed.");

public sealed class Customer { public int Id { get; set; } }
public sealed class CustomerDto { public int Id { get; set; } }
[Mapper]
public partial class CustomerMapper
{
    public partial CustomerDto ToDto(Customer source);
    public partial void Update(Customer source, CustomerDto target);
}
