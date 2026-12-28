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

var nested = Container<int>.Nested<string>.FromAccepted(new(42, "ok"));
if (nested.Match(x => x.Number + x.Text.Length, _ => 0) != 44
    || nested != Container<int>.Nested<string>.FromAccepted(new(42, "ok")))
    throw new InvalidOperationException("Generated nested union failed.");

public static partial class Container<T> where T : struct
{
    [Union]
    public sealed partial record Nested<U> where U : class
    {
        public sealed record Accepted(T Number, U Text);
        public sealed record Rejected(string Reason);
    }
}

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
