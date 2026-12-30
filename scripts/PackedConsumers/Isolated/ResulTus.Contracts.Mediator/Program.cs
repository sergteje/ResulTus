// Copyright (c) ResulTus. All rights reserved.

using Microsoft.Extensions.DependencyInjection;
using ResulTus;
using ResulTus.Contracts;
using ResulTus.Contracts.Mediator;
using ResulTus.Mediator;
using ResulTus.Validation;

var services = new ServiceCollection()
    .AddContractResultValidation<Form, string>((IContractValidator<Form>)new FormValidator())
    .AddResulTusMediator();
services.AddScoped<IContractAsyncValidator<Form>>(provider =>
{
    var validator = provider.GetRequiredService<IContractValidator<Form>>();
    return new CompositeContractValidator<Form>(
    [
        (request, token) => ValueTask.FromResult(validator.Validate(request)),
        (request, token) => ValueTask.FromResult(Result<Form, ValidationErrors>.Success(request)),
    ], collectAll: true);
});
using var provider = services.BuildServiceProvider();
using var scope = provider.CreateScope();
var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
if (!(await mediator.Send(new Form())).IsFailure || !(await mediator.Send(new Form { Name = "ok" })).TryGetValue(out var value) || value != "ok")
    throw new InvalidOperationException("Mediator contract integration failed.");

await BehaviorProbe.RunAsync();
await SelectedBehaviorProbe.RunAsync();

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
