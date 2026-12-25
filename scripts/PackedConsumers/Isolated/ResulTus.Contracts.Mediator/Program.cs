// Copyright (c) ResulTus. All rights reserved.

using Microsoft.Extensions.DependencyInjection;
using ResulTus;
using ResulTus.Contracts;
using ResulTus.Contracts.Mediator;
using ResulTus.Mediator;

var services = new ServiceCollection()
    .AddContractResultValidation<Form, string>((IContractValidator<Form>)new FormValidator())
    .AddResulTusMediator();
using var provider = services.BuildServiceProvider();
using var scope = provider.CreateScope();
var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
if (!(await mediator.Send(new Form())).IsFailure || !(await mediator.Send(new Form { Name = "ok" })).TryGetValue(out var value) || value != "ok")
    throw new InvalidOperationException("Mediator contract integration failed.");

public sealed class Form : IRequest<Result<string>>
{
    public string Name { get; set; } = "";
}
public sealed class FormValidator : ContractValidator<Form>
{
    public FormValidator() => RuleFor(form => form.Name).NotEmpty();
}
public sealed class FormHandler : IRequestHandler<Form, Result<string>>
{
    public ValueTask<Result<string>> Handle(Form request, CancellationToken cancellationToken) => new(Result<string>.Success(request.Name));
}
