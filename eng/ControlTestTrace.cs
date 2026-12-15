// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls.Testing;

internal static class ControlTestTrace
{
    private const int Capacity = 128;
    private static readonly string? Mode = Environment.GetEnvironmentVariable("TOOLKIT_TEST_TRACE");
    private static readonly Queue<(DateTime At, string Action, string? Detail)> History = new(Capacity);
    private static (string? Action, string? Detail) _last;
    private static Window? _window;
    private static WeakReference<FrameworkElement>? _subject;
    private static string _test = "startup";
    private static bool _failed;

    internal static bool Enabled => Mode != "off" && !_failed;

    internal static void Start(Window window)
    {
        _window = window;
        if (Mode == "events")
        {
            window.Activated += (_, args) => Record("Activated", args.WindowActivationState.ToString());
            FocusManager.GotFocus += (_, args) => Record("GotFocus", Identity(args.NewFocusedElement));
        }
    }

    internal static void Begin([CallerMemberName] string test = "")
    {
        if (!Enabled) { return; }
        _subject = null;
        _test = test;
        Record("begin", test);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBox))]
    internal static void Watch(FrameworkElement element)
    {
        if (!Enabled) { return; }
        _subject = new(element);
        Record("target", Identity(element));
        if (Mode == "events" && element is TextBox field)
        {
            field.Loaded += (_, _) => Record("Loaded", Identity(field));
            field.SelectionChanged += (_, _) => Record("SelectionChanged", Selection(field));
        }
    }

    internal static void Record(string action, string? detail = null)
    {
        // Polling an unchanged state must not evict the action that started the wait.
        if (!Enabled || _last == (action, detail)) { return; }
        _last = (action, detail);
        if (History.Count == Capacity) { History.Dequeue(); }
        History.Enqueue((DateTime.UtcNow, action, detail));
    }

    internal static void Check(bool condition, string message, [CallerArgumentExpression(nameof(condition))] string? expression = null)
    {
        if (!condition)
        {
            Fail(message);
            throw new InvalidOperationException(message);
        }

        Record("checked", expression);
    }

    internal static string Selection(TextBox field) =>
        $"loaded={field.IsLoaded} focus={field.FocusState} selection={field.SelectionStart}+{field.SelectionLength}";

    // Capture on the UI thread, before an assertion unwinds through any cleanup.
    internal static void Fail(string message)
    {
        if (!Enabled) { return; }
        _failed = true;
        var report = new StringBuilder();
        report.AppendLine($"Test={_test} Architecture={RuntimeInformation.ProcessArchitecture} Runtime={AppContext.TargetFrameworkName}");
        foreach (var (at, action, detail) in History)
        {
            report.AppendLine($"{at:O} {action} {detail?.ReplaceLineEndings(" ")}");
        }

        report.AppendLine($"{DateTime.UtcNow:O} FAIL {message}");
        try
        {
            if (_window is { } window)
            {
                report.AppendLine($"Window={Identity(window)} AppWindow={window.AppWindow.Id.Value}");
                Snapshot(report, window.Content.XamlRoot);
            }

            if (_subject?.TryGetTarget(out var subject) == true)
            {
                report.AppendLine($"Target={Describe(subject)}");
                if (!ReferenceEquals(subject.XamlRoot, _window?.Content.XamlRoot)) { Snapshot(report, subject.XamlRoot); }
            }
        }
        catch (Exception error)
        {
            report.AppendLine($"Snapshot unavailable: {error.Message}");
        }

        try
        {
            if (Environment.GetEnvironmentVariable("TOOLKIT_TEST_TRACE_FILE") is { Length: > 0 } file)
            {
                File.WriteAllText(file, report.ToString());
            }
            else
            {
                Console.Error.WriteLine(report);
            }
        }
        catch (Exception error)
        {
            Console.Error.WriteLine($"Cannot save control test trace: {error.Message}");
        }
    }

    private static void Snapshot(StringBuilder report, XamlRoot? root)
    {
        if (root is null)
        {
            report.AppendLine("XamlRoot=none");
            return;
        }

        var id = root.ContentIslandEnvironment.AppWindowId;
        report.AppendLine($"XamlRoot={Identity(root)} AppWindow={id.Value} HWND={Microsoft.UI.Win32Interop.GetWindowFromWindowId(id):x}");
        report.AppendLine($"Focus={Describe(FocusManager.GetFocusedElement(root))}");
        var popups = VisualTreeHelper.GetOpenPopupsForXamlRoot(root);
        report.AppendLine($"OpenPopups={popups.Count}");
        foreach (var popup in popups)
        {
            report.AppendLine($"Popup={Identity(popup)} Child={Describe(popup.Child)} PlacementTarget={Describe(popup.PlacementTarget)}");
        }
    }

    private static string Identity(object? value) =>
        value is null ? "none" : $"{value.GetType().Name}#{RuntimeHelpers.GetHashCode(value):x}";

    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBox))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Selector))]
    private static string Describe(object? value)
    {
        if (value is not FrameworkElement element) { return Identity(value); }
        var state = element switch
        {
            TextBox field => Selection(field),
            Selector selector => $"selectedIndex={selector.SelectedIndex}",
            _ => $"loaded={element.IsLoaded} focus={element.FocusState}"
        };
        return $"{Identity(element)} name={element.Name} root={Identity(element.XamlRoot)} {state}";
    }
}
