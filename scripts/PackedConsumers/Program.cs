// Copyright (c) ResulTus. All rights reserved.

namespace PackedConsumers;

internal static class Program
{
    public static int Main(string[] args)
    {
        try
        {
            if (args.Length == 0)
                throw new ArgumentException("Expected pack, prepare, check, run, isolated, compiler-check or self-test.");

            var options = new Arguments(args.Skip(1));
            var root = Path.GetFullPath(options.Get("root") ?? FindRoot());
            if (!File.Exists(Path.Combine(root, "ResulTus.slnx")))
                throw new InvalidOperationException($"Not a ResulTus checkout: {root}");

            switch (args[0])
            {
                case "pack":
                    Feed.Pack(root, options.Require("feed"));
                    break;
                case "prepare":
                    Console.WriteLine(ConsumerProject.Prepare(root, options.Require("feed"),
                        options.Require("work"), options.Get("tfm") ?? "net10.0",
                        options.Get("fixture") ?? Path.Combine(root, "scripts/PackedConsumers/Consumer"),
                        options.Get("packages")?.Split(',', StringSplitOptions.RemoveEmptyEntries),
                        !options.Has("no-aspnet")));
                    break;
                case "check":
                    ConsumerProject.Check(root, options.Require("feed"), options.Require("work"),
                        options.Require("project"));
                    break;
                case "run":
                    ConsumerMatrix.Run(root, options.Require("feed"), options.Require("work"),
                        options.Require("diagnostics"), options.Get("runtime") ?? "linux-x64");
                    break;
                case "isolated":
                    ConsumerMatrix.RunIsolated(root, options.Require("feed"), options.Require("work"),
                        options.Require("diagnostics"), options.Get("tfm") ?? "net8.0");
                    break;
                case "compiler-check":
                    CompilerCheck.Run(root, options.Require("feed"), options.Require("work"),
                        options.Require("sdk"), options.Require("tfm"));
                    break;
                case "self-test":
                    SelfTest.Run();
                    break;
                default:
                    throw new ArgumentException($"Unknown command: {args[0]}");
            }

            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return 1;
        }
    }

    private static string FindRoot()
    {
        for (DirectoryInfo? directory = new DirectoryInfo(Directory.GetCurrentDirectory());
             directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "ResulTus.slnx")))
                return directory.FullName;
        }

        throw new InvalidOperationException("Run in the ResulTus checkout or provide --root.");
    }
}

internal sealed class Arguments
{
    private readonly Dictionary<string, string?> _values = new(StringComparer.Ordinal);

    public Arguments(IEnumerable<string> arguments)
    {
        var items = arguments.ToArray();
        for (var i = 0; i < items.Length; i++)
        {
            var name = items[i];
            if (!name.StartsWith("--", StringComparison.Ordinal) || name.Length == 2)
                throw new ArgumentException($"Invalid option: {name}");
            var value = i + 1 < items.Length && !items[i + 1].StartsWith("--", StringComparison.Ordinal)
                ? items[++i]
                : null;
            _values.Add(name[2..], value);
        }
    }

    public string? Get(string name) => _values.GetValueOrDefault(name);

    public string Require(string name) => Get(name) ?? throw new ArgumentException($"Missing --{name}.");

    public bool Has(string name) => _values.ContainsKey(name);
}
