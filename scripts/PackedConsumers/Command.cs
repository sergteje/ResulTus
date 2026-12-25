// Copyright (c) ResulTus. All rights reserved.

using System.Diagnostics;

namespace PackedConsumers;

internal static class Command
{
    public static int Run(string workingDirectory, IEnumerable<string> arguments,
        IReadOnlyDictionary<string, string>? environment = null, string? logPath = null)
        => RunProcess("dotnet", workingDirectory, arguments, environment, logPath);

    public static int RunProcess(string executable, string workingDirectory, IEnumerable<string> arguments,
        IReadOnlyDictionary<string, string>? environment = null, string? logPath = null)
    {
        var start = new ProcessStartInfo(executable)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        if (environment is not null)
        {
            foreach (var variable in environment)
                start.Environment[variable.Key] = variable.Value;
        }

        Console.WriteLine($"+ {executable} {string.Join(" ", start.ArgumentList)}");
        if (logPath is not null)
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(logPath))!);
        using var log = logPath is null ? null : new StreamWriter(logPath);
        using var process = new Process { StartInfo = start };
        var gate = new object();
        void Capture(object? _, DataReceivedEventArgs eventArgs)
        {
            if (eventArgs.Data is null)
                return;
            lock (gate)
            {
                Console.WriteLine(eventArgs.Data);
                log?.WriteLine(eventArgs.Data);
            }
        }

        process.OutputDataReceived += Capture;
        process.ErrorDataReceived += Capture;
        if (!process.Start())
            throw new InvalidOperationException($"Could not start {executable}.");
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        process.WaitForExit();
        return process.ExitCode;
    }

    public static void RequireSuccess(int code, string operation)
    {
        if (code != 0)
            throw new InvalidOperationException($"{operation} exited with code {code}.");
    }
}
