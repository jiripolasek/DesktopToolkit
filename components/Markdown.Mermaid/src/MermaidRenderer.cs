// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.IO.Compression;
using System.Xml.Linq;
using Jint;
using Jint.Constraints;
using Jint.Native;
using Jint.Runtime;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed record MermaidDiagram(MarkdownSvgRaster Raster, string? Title, string? Description);

internal readonly record struct MermaidRenderResult(MermaidDiagram? Diagram, MermaidRenderError? Error);

internal readonly record struct MermaidRenderError(string Key, int Line = 0, int Column = 0, int? CharacterLimit = null)
{
    internal string GetMessage()
    {
        var message = this.CharacterLimit is { } limit
            ? WinUIResourceStrings.FormatDefault(this.Key, limit)
            : WinUIResourceStrings.Get(this.Key);
        if (this.Line <= 0)
        {
            return message;
        }

        return this.Column > 0
            ? WinUIResourceStrings.FormatDefault("MermaidErrorAtColumn", this.Line, this.Column, message)
            : WinUIResourceStrings.FormatDefault("MermaidErrorAtLine", this.Line, message);
    }
}

internal sealed class MermaidRenderer
{
    private const int MaximumCharacters = 50_000;
    private const int MaximumCacheBytes = 24 * 1024 * 1024;
    private const string DarkStyle = "--pele-bg:#202020;--pele-fg:#f5f5f5;--pele-muted:#c0cad9;--pele-line:#a3c5fc;"
                                     + "--pele-surface:#303947;--pele-surface-alt:#273445;--pele-border:#96bdea;--pele-accent:#86d9fe;";

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly LinkedList<Entry> _cache = new();
    private readonly SkiaSvgRenderer _skia = new();
    private readonly OperationDeadlineConstraint _deadline = new();
    private Engine? _engine;
    private int _cacheBytes;

    internal async Task<MermaidRenderResult> RenderAsync(string source, bool dark, double scale, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (source.Length > MaximumCharacters)
        {
            return new(null, new("MermaidErrorCharacterLimit", CharacterLimit: MaximumCharacters));
        }

        if (string.IsNullOrWhiteSpace(source))
        {
            return new(null, new("MermaidErrorEmpty"));
        }

        // Restore cached previews synchronously when scrolling a fence back into view.
        if (this.Find(source, dark, scale, out _) is { } cached)
        {
            return cached.Result;
        }

        await Task.Delay(100, cancellationToken).ConfigureAwait(false);
        await this._gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Jint is single-threaded. Another preview may have populated the cache while we waited.
            if (this.Find(source, dark, scale, out var svg) is { } shared)
            {
                return shared.Result;
            }

            return await Task.Run(() => this.RenderCoreAsync(source, svg, dark, scale, cancellationToken), cancellationToken)
                .ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return new(null, new("MermaidErrorTimeout"));
        }
        catch (MemoryLimitExceededException)
        {
            return new(null, new("MermaidErrorMemory"));
        }
        finally
        {
            this._gate.Release();
        }
    }

    private Entry? Find(string source, bool dark, double scale, out string? svg)
    {
        svg = null;
        lock (this._cache)
        {
            for (var node = this._cache.First; node is not null; node = node.Next)
            {
                var entry = node.Value;
                if (entry.Source != source)
                {
                    continue;
                }

                svg = entry.Svg;
                if (svg.Length == 0 || (entry.Dark == dark && entry.Scale == scale))
                {
                    this._cache.Remove(node);
                    this._cache.AddFirst(node);
                    return entry;
                }
            }

            return null;
        }
    }

    private async Task<MermaidRenderResult> RenderCoreAsync(string source, string? svg, bool dark, double scale, CancellationToken token)
    {
        MermaidRenderError? error = null;
        try
        {
            svg ??= this.Layout(source, token);
        }
        catch (JavaScriptException exception)
        {
            svg = string.Empty;
            error = DescribeError(exception);
        }

        token.ThrowIfCancellationRequested();
        var diagram = svg.Length == 0 ? null : await this.RasterizeAsync(svg, dark, scale, token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        if (diagram is null)
        {
            error ??= new("MermaidErrorNoContent");
        }

        var result = new Entry(source, dark, scale, svg, new(diagram, error));
        lock (this._cache)
        {
            this._cache.AddFirst(result);
            this._cacheBytes += result.Bytes;
            while (this._cache.Count > 16 || this._cacheBytes > MaximumCacheBytes)
            {
                this._cacheBytes -= this._cache.Last!.Value.Bytes;
                this._cache.RemoveLast();
            }
        }

        return result.Result;
    }

    private string Layout(string source, CancellationToken token)
    {
        var engine = this._engine ??= this.InitializeEngine(token);
        this._deadline.Begin(TimeSpan.FromSeconds(5), token);
        try
        {
            return engine.Call(engine.GetValue("renderDiagram"), new JsString(source)).AsString();
        }
        finally
        {
            this._deadline.End();
        }
    }

    private Engine InitializeEngine(CancellationToken token)
    {
        // Loading the bundled renderer has its own budget before processing user source.
        this._deadline.Begin(TimeSpan.FromSeconds(20), token);
        try
        {
            return this.CreateEngine();
        }
        finally
        {
            this._deadline.End();
        }
    }

    private static MermaidRenderError DescribeError(JavaScriptException exception)
    {
        var error = exception.Error;
        if (!error.IsObject() || !error.Get("code").IsString())
        {
            return new("MermaidErrorRender");
        }

        var key = error.Get("code").AsString() switch
        {
            "unsupported-diagram" => "MermaidErrorUnknownType",
            "syntax" => SyntaxErrorKey(exception.Message),
            "semantic" when exception.Message.StartsWith("There can be only one root.", StringComparison.Ordinal)
                => "MermaidErrorMindMapRoot",
            "limit" => "MermaidErrorComplexity",
            _ => "MermaidErrorRender",
        };
        var line = error.Get("line");
        if (!line.IsNumber() || line.AsNumber() <= 0)
        {
            return new(key);
        }

        var column = error.Get("column");
        return new(key, (int)line.AsNumber(), column.IsNumber() ? (int)column.AsNumber() : 0);
    }

    private static string SyntaxErrorKey(string message)
    {
        // Pele includes source snippets and internal grammar tokens. Only translate known expectations.
        const string prefix = "\nExpecting '";
        var index = message.LastIndexOf(prefix, StringComparison.Ordinal);
        if (index < 0)
        {
            return "MermaidErrorUnrecognizedSyntax";
        }

        var expected = message.AsSpan(index + prefix.Length);
        var end = expected.IndexOf('\'');
        return expected[..Math.Max(0, end)] switch
        {
            "SQE" => "MermaidErrorCloseBracket",
            "PE" => "MermaidErrorCloseParen",
            "DIAMOND_STOP" or "STRUCT_STOP" => "MermaidErrorCloseBrace",
            "PIPE" => "MermaidErrorClosePipe",
            "end" => "MermaidErrorCloseBlock",
            "NODE_STRING" => "MermaidErrorNode",
            "ACTOR" => "MermaidErrorParticipant",
            "SOLID_OPEN_ARROW" => "MermaidErrorArrow",
            _ => "MermaidErrorInvalidSyntax",
        };
    }

    private Engine CreateEngine()
    {
        using var stream = typeof(MermaidRenderer).Assembly.GetManifestResourceStream("Pele.js.gz")
                           ?? throw new InvalidOperationException("The embedded Pele renderer is missing.");
        using var gzip = new GZipStream(stream, CompressionMode.Decompress);
        using var reader = new StreamReader(gzip);
        var engine = new Engine(options =>
        {
            options.DisableStringCompilation().LimitMemory(128_000_000).Constraint(this._deadline);
            options.Constraints.StackOverflowGuard = true;
            options.Constraints.RegexTimeout = TimeSpan.FromSeconds(1);
        });
        engine.Execute(reader.ReadToEnd());
        engine.Execute("""
            function renderDiagram(source) {
                return pele.render(source, {
                    fontFamily: "Segoe UI", fontFamilyMono: "Consolas", fontSize: 16,
                    responsive: false, links: false, images: false
                }).svg;
            }
            """);
        return engine;
    }

    private async Task<MermaidDiagram?> RasterizeAsync(string svg, bool dark, double scale, CancellationToken token)
    {
        var root = XElement.Parse(svg, LoadOptions.PreserveWhitespace);
        if (dark)
        {
            root.SetAttributeValue("style", DarkStyle + (string?)root.Attribute("style"));
        }

        using var stream = new MemoryStream();
        root.Save(stream, SaveOptions.DisableFormatting);
        stream.Position = 0;
        var raster = await this._skia.RenderAsync(stream, new() { RasterizationScale = scale }, token).ConfigureAwait(false);

        // A header without a diagram can produce a valid but completely transparent SVG.
        if (!raster.Pixels.AsSpan().ContainsAnyExcept((byte)0))
        {
            return null;
        }

        var ns = root.Name.Namespace;
        return new(raster, (string?)root.Element(ns + "title"), (string?)root.Element(ns + "desc"));
    }

    private sealed record Entry(string Source, bool Dark, double Scale, string Svg, MermaidRenderResult Result)
    {
        internal int Bytes => (this.Source.Length + this.Svg.Length) * sizeof(char)
                              + (this.Result.Diagram?.Raster.Pixels.Length ?? 0);
    }
}
