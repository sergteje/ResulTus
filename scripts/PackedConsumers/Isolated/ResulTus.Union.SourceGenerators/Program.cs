// Copyright (c) ResulTus. All rights reserved.

using ResulTus;
using ResulTus.Union;

var choice = Choice.FromNumber(new Choice.Number(42));
if (choice.Match(number => number.Value, text => text.Value.Length) != 42)
    throw new InvalidOperationException("Generated union failed.");

var accepted = Decision<int>.FromAccepted(new(42));
Decision<string?> rejected = new Decision<string?>.Rejected(Error.NotFound("missing"));
if (accepted.Match(x => x.Value, _ => -1) != 42
    || rejected.Match(_ => "yes", x => x.Error.Code) != "missing"
    || accepted != Decision<int>.FromAccepted(new(42)))
    throw new InvalidOperationException("Generated generic union failed.");

[Union]
public partial record Decision<T>
{
    public sealed record Accepted(T Value);
    public sealed record Rejected(Error Error);
}

[Union]
public partial record Choice
{
    public sealed record Number(int Value);
    public sealed record Text(string Value);
}
