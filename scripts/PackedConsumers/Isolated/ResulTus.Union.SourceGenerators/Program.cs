// Copyright (c) ResulTus. All rights reserved.

using ResulTus.Union;

var choice = Choice.FromNumber(new Choice.Number(42));
if (choice.Match(number => number.Value, text => text.Value.Length) != 42)
    throw new InvalidOperationException("Generated union failed.");

[Union]
public partial record Choice
{
    public sealed record Number(int Value);
    public sealed record Text(string Value);
}
