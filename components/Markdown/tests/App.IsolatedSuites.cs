// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    [ModuleInitializer]
    internal static void IsolateNet8NativeSuites()
    {
        if (Environment.Version.Major != 8 || RuntimeFeature.IsDynamicCodeSupported)
        {
            return;
        }

        var arguments = Environment.GetCommandLineArgs()[1..];
        if (arguments is ["--isolated-suite", ..] or ["--viewer", _] || arguments.Contains("--screenshots"))
        {
            return;
        }

        // A managed host can also run with dynamic code disabled by its runtime configuration.
        using (var host = Process.GetCurrentProcess())
        {
            if (host.Modules.Cast<ProcessModule>().Any(m => string.Equals(m.ModuleName, "coreclr.dll", StringComparison.OrdinalIgnoreCase)))
            {
                return;
            }
        }

        var suites = Suites();
        if (arguments.Length > 0 && arguments[0] is not ("--suite" or "--file-roundtrip"))
        {
            var option = arguments[0];
            if (!option.StartsWith("--", StringComparison.Ordinal) || !suites.Any(s => s.Matches(option[2..])))
            {
                return;
            }
        }

        try
        {
            var files = new List<string>();
            var selected = SelectSuites(suites, arguments, files);
            var total = Stopwatch.StartNew();
            var failed = new List<string>();
            Console.WriteLine($"Running {selected.Length} .NET 8 Native AOT suites in isolated processes.");
            foreach (var suite in selected)
            {
                Console.WriteLine($"Starting isolated suite {suite.Name}.");
                try
                {
                    RunIsolatedSuite(suite.Name, files);
                }
                catch (Exception error)
                {
                    failed.Add(suite.Name);
                    Console.Error.WriteLine($"FAIL {suite.Name}: {error.Message}");
                }
            }

            Console.WriteLine($"Suites: {selected.Length - failed.Count} passed, {failed.Count} failed ({total.ElapsedMilliseconds} ms).");
            Check(failed.Count == 0, "Failed suites: " + string.Join(", ", failed));
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error.Message);
            Environment.Exit(1);
        }

        Environment.Exit(0);
    }

    private static void RunIsolatedSuite(string name, List<string> files)
    {
        var start = new ProcessStartInfo(Environment.ProcessPath!)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            ArgumentList = { "--isolated-suite", name },
        };
        if (name == "file-editing")
        {
            foreach (var file in files)
            {
                start.ArgumentList.Add(file);
            }
        }

        using var child = Process.Start(start) ?? throw new InvalidOperationException("The suite worker did not start.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        var stdout = child.StandardOutput.ReadToEndAsync(timeout.Token);
        var stderr = child.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            Task.WhenAll(child.WaitForExitAsync(timeout.Token), stdout, stderr).WaitAsync(timeout.Token).GetAwaiter().GetResult();
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            try
            {
                child.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException) when (child.HasExited)
            {
            }

            throw new TimeoutException("The suite worker exceeded its two-minute timeout.");
        }

        var output = stdout.GetAwaiter().GetResult();
        Console.Error.Write(stderr.GetAwaiter().GetResult());
        var passed = output.Split('\n').Count(line => line.StartsWith($"SUITE {name} passed (", StringComparison.Ordinal)) == 1;
        if (child.ExitCode != 0 || !passed)
        {
            Console.Error.Write(output);
            throw new InvalidOperationException($"Worker exit code {child.ExitCode}. Expected a completed {name} suite.");
        }

        Console.Write(output);
    }
}
