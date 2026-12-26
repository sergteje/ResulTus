// Copyright (c) ResulTus. All rights reserved.

using ResulTus.Mapper;

if (new CustomerMapper().ToDto(new Customer { Id = 42 }).Id != 42)
    throw new InvalidOperationException("Generated mapper failed.");

var existing = new CustomerDto { Id = 1, Local = 7 };
new CustomerMapper().Update(new Customer { Id = 42 }, existing);
if (existing.Id != 42 || existing.Local != 7)
    throw new InvalidOperationException("Generated mapper update failed.");

public sealed class Customer { public int Id { get; set; } public int Local { get; set; } }
public sealed class CustomerDto { public int Id { get; set; } public int Local { get; set; } }
[Mapper, MapStrictTarget(true), MapStrictSource(true)]
public partial class CustomerMapper
{
    [MapIgnoreSource("Local"), MapIgnoreTarget("Local")]
    public partial CustomerDto ToDto(Customer source);
    [MapStrictTarget(false), MapIgnoreSource("Local")]
    public partial void Update(Customer source, CustomerDto target);
}
