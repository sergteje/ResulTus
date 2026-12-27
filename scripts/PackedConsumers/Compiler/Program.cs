// Copyright (c) ResulTus. All rights reserved.

using Microsoft.Extensions.DependencyInjection;
using ResulTus;
using ResulTus.Contracts;
using ResulTus.Mapper;
using ResulTus.Mediator;
using ResulTus.Union;

// A consumer built only from the packed NuGet feed. Each generated API is referenced by name
// and exercised so a silently skipped generator cannot pass the compiler gate.
var error = CompilerErrors.Missing(42);
Require(error.Code == CompilerErrors.MissingCode && error.Code == "COMPILER_MISSING"
    && error.Type == ErrorType.NotFound && error.Message == "Missing 42", "error factory");

var services = new ServiceCollection();
services.AddResulTusMediator();
using var provider = services.BuildServiceProvider();
using var scope = provider.CreateScope();
var response = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new CompilerRequest(41));
Require(response.TryGetValue(out var value) && value == 42, "mediator dispatch");

var dto = new CompilerMapper().ToDto(new CompilerModel { Id = 42 });
Require(dto.Id == 42, "mapper");

CompilerChoice choice = CompilerChoice.FromNumber(new CompilerChoice.Number(42));
Require(choice.Match(number => number.Value, text => text.Value.Length) == 42, "union");

var validator = CompilerFormValidator.Instance;
Require(validator.Validate(new CompilerForm { Name = "valid" }).IsSuccess, "contract success");
Require(validator.Validate(new CompilerForm()).IsFailure, "contract failure");

Console.WriteLine("compiler-consumer: passed");

static void Require(bool condition, string feature)
{
    if (!condition)
    {
        throw new InvalidOperationException("Compiler package consumer failed: " + feature);
    }
}

[ResultErrors]
public static partial class CompilerErrors
{
    [ErrorFactory("COMPILER_MISSING", ErrorType.NotFound, "Missing {id}")]
    public static partial Error Missing(int id);
}

public sealed record CompilerRequest(int Value) : IRequest<Result<int>>;

public sealed class CompilerRequestHandler : IRequestHandler<CompilerRequest, Result<int>>
{
    public ValueTask<Result<int>> Handle(CompilerRequest request, CancellationToken cancellationToken)
        => new(Result<int>.Success(request.Value + 1));
}

public sealed class CompilerModel
{
    public int Id { get; set; }
}

public sealed class CompilerDto
{
    public int Id { get; set; }
}

[Mapper]
public partial class CompilerMapper
{
    public partial CompilerDto ToDto(CompilerModel source);
}

[Union]
public partial record CompilerChoice
{
    public sealed record Number(int Value);
    public sealed record Text(string Value);
}

[Contract]
public sealed class CompilerForm
{
    [ContractRequired]
    public string? Name { get; set; }
}

public static class AnalyzerProbe
{
    // Deliberate misuse: the build must report RESULT001 from the packed analyzer.
    public static void IgnoredResult()
    {
        Result.Success();
        var unread = Result<int>.Success(1);
    }
}
