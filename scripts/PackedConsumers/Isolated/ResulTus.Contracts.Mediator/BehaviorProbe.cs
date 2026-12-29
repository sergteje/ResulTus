// Copyright (c) ResulTus. All rights reserved.

using Microsoft.Extensions.DependencyInjection;
using ResulTus;
using ResulTus.Contracts;
using ResulTus.Contracts.Mediator;
using ResulTus.Mediator;
using ResulTus.Validation;

internal static class BehaviorProbe
{
    internal static async Task RunAsync()
    {
        var calls = new List<string>();
        var handler = new ProbeHandler();
        var name = new NameValidator();
        var email = new EmailValidator();
        var composite = new CompositeContractValidator<ProbeRequest>(
        [
            (request, _) => { calls.Add("name"); return ValueTask.FromResult(name.Validate(request)); },
            (request, _) => { calls.Add("email"); return ValueTask.FromResult(email.Validate(request)); },
        ], collectAll: true);
        using var provider = new ServiceCollection()
            .AddContractTypedResultValidation<ProbeRequest, string>(composite)
            .BuildServiceProvider();
        using var scope = provider.CreateScope();
        var behavior = new ContractValidationBehavior<ProbeRequest, Result<string, ValidationErrors>>(scope.ServiceProvider);
        // Real contract validation calls must resolve and run against the installed package graph.
        var failure = await behavior.Handle(new ProbeRequest("", ""), handler.Handle, CancellationToken.None);
        if (!failure.TryGetError(out var errors) || errors is null
            || !errors.Issues.Select(issue => issue.Code).SequenceEqual(new[] { "NAME", "EMAIL" })
            || !calls.SequenceEqual(new[] { "name", "email" }) || handler.Calls != 0)
            throw new InvalidOperationException("Typed contract integration must preserve ordered errors and skip the handler.");

        calls.Clear();
        var success = await behavior.Handle(new ProbeRequest("Ada", "ada@example.com"), handler.Handle, CancellationToken.None);
        if (!success.TryGetValue(out var value) || value != "Ada"
            || !calls.SequenceEqual(new[] { "name", "email" }) || handler.Calls != 1)
            throw new InvalidOperationException("Typed contract integration must invoke the handler on success.");

        calls.Clear();
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        try
        {
            await behavior.Handle(new ProbeRequest("Ada", "ada@example.com"), handler.Handle, cancelled.Token);
            throw new InvalidOperationException("Typed contract integration swallowed cancellation.");
        }
        catch (OperationCanceledException exception) when (exception.CancellationToken == cancelled.Token)
        {
            if (calls.Count != 0 || handler.Calls != 1)
                throw new InvalidOperationException("Cancelled contract validation performed work.");
        }
    }

    private sealed class NameValidator : ContractValidator<ProbeRequest>
    {
        public NameValidator() => RuleFor(request => request.Name).NotEmpty().WithErrorCode("NAME");
    }

    private sealed class EmailValidator : ContractValidator<ProbeRequest>
    {
        public EmailValidator() => RuleFor(request => request.Email).NotEmpty().WithErrorCode("EMAIL");
    }
}

// The candidate-only fixture also installs the Mediator generator, which requires a public
// request/handler pair. The mixed/public consumer uses the same handler through the direct pipeline.
public sealed record ProbeRequest(string Name, string Email) : IRequest<Result<string, ValidationErrors>>;

public sealed class ProbeHandler : IRequestHandler<ProbeRequest, Result<string, ValidationErrors>>
{
    public int Calls { get; private set; }

    public ValueTask<Result<string, ValidationErrors>> Handle(ProbeRequest request, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Calls++;
        return ValueTask.FromResult(Result<string, ValidationErrors>.Success(request.Name));
    }
}
