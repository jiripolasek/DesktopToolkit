// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Diagnostics;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private readonly List<string> _roundTripFiles = [];

    private static Suite[] Suites()
    {
        static Task Sync(Action action)
        {
            action();
            return Task.CompletedTask;
        }

        return
        [
            new("staging", app => app.StagedImageSave(), "resources"),
            new("draft-ui", app => app.StagedResourcePresentation(), "resources"),
            new("draft-transfer", app => app.DraftResourceTransfer(), "resources"),
            new("resource-owner", app => app.ResourceOwnerIsolation(), "resources"),
            new("document-resources", _ => Sync(DocumentResourceTests.DocumentResources), "resources"),
            new("resource-extensions", _ => Sync(DocumentResourceTests.ResourceExtensions), "resources"),
            new("highlighting-contract", _ => Sync(CodeHighlightingContract), "highlighting"),
            new("recovery-host", app => app.WithCanvas(app.RecoveryHostCallbacks), "recovery"),
            new("recovery-surfaces", app => app.WithCanvas(app.RecoverySurfaces), "recovery"),
            new("recovery-viewer", app => app.RecoveryViewer(), "recovery"),
            new("recovery-edits", _ => Sync(RecoveryEdits), "recovery"),
            new("recovery-interop", _ => Sync(RecoveryInterop), "recovery"),
            new("recovery-transactions", _ => Sync(RecoveryTransactions), "recovery"),
            new("recovery-sequences", _ => Sync(RecoveryEditSequences), "recovery"),
            new("public-template", app => app.EditorTemplateContract(), "public-api"),
            new("editor-styles", app => app.EditorSurfaceStyles(), "canvas"),
            new("public-commands", app => app.EditorCommandResults(), "public-api"),
            new("public-source", app => app.PublicSourceContracts(), "public-api"),
            new("public-xaml-configuration", app => app.PublicXamlConfiguration(), "public-api", "images"),
            new("public-configuration", _ => Sync(PublicConfigurationReplacement), "public-api"),
            new("public-image-retry", app => app.PublicImageRetry(), "public-api", "images"),
            new("editor-image-caret", app => app.EditorImageCaret(), "canvas", "images"),
            new("editor-image-resize", app => app.EditorImageResize(), "canvas", "images"),
            new("editor-image-metadata", app => app.EditorImageMetadata(), "canvas", "images"),
            new("editor-image-vector-metadata", app => app.EditorImageVectorMetadata(), "canvas", "images"),
            new("editor-image-retry", app => app.EditorImageRetry(), "canvas", "images"),
            new("viewer-image-placeholder", app => app.ViewerImagePlaceholders(), "viewer", "images"),
            new("viewer-image-preload", app => app.ViewerImagePreloading(), "viewer", "images"),
            new("viewer-image-distance", app => app.ViewerImagePreloadDistance(), "viewer", "images"),
            new("viewer-image-viewport", app => app.ViewerImageViewport(), "viewer", "images"),
            new("viewer-image-reveal", app => app.ViewerRetriesTransientPreloads(), "viewer", "images"),
            new("viewer-image-limit", app => app.ViewerImageQueue(), "viewer", "images"),
            new("viewer-image-priority", app => app.ViewerImagePriority(), "viewer", "images"),
            new("viewer-image-layout-reset", app => app.ViewerImageLayoutReset(), "viewer", "images"),
            new("viewer-image-collapse", app => app.ViewerImageCollapse(), "viewer", "images"),
            new("viewer-image-horizontal-clip", app => app.ViewerImageHorizontalClip(), "viewer", "images"),
            new("viewer-image-clipped-fallbacks", app => app.ViewerImageClippedFallbacks(), "viewer", "images"),
            new("viewer-image-inflight-resize", app => app.ViewerImageInflightResize(), "viewer", "images"),
            new("viewer-image-obsolete-upgrade", app => app.ViewerImageObsoleteUpgrade(), "viewer", "images"),
            new("viewer-image-offscreen-upgrade", app => app.ViewerImageOffscreenUpgrade(), "viewer", "images"),
            new("viewer-image-failed-upgrade", app => app.ViewerImageFailedUpgrade(), "viewer", "images"),
            new("viewer-image-smaller-upgrade", app => app.ViewerImageSmallerUpgrade(), "viewer", "images"),
            new("viewer-image-vector-upgrade", app => app.ViewerImageVectorUpgrade(), "viewer", "images"),
            new("viewer-image-shared-vector-failure", app => app.ViewerImageSharedVectorFailure(), "viewer", "images"),
            new("viewer-image-zero-area", app => app.ViewerImageZeroArea(), "viewer", "images"),
            new("viewer-image-virtual-zero-area", app => app.ViewerImageVirtualizedZeroArea(), "viewer", "images"),
            new("viewer-image-fractional-width", app => app.ViewerImageFractionalWidth(custom: false), "viewer", "images"),
            new("viewer-image-fractional-host", app => app.ViewerImageFractionalWidth(custom: true), "viewer", "images"),
            new("viewer-image-reference", app => app.ViewerImageReference(shared: false), "viewer", "images"),
            new("viewer-image-shared-reference", app => app.ViewerImageReference(shared: true), "viewer", "images"),
            new("viewer-image-local-references", app => app.ViewerImageLocalReferences(html: false), "viewer", "images"),
            new("viewer-image-html-siblings", app => app.ViewerImageLocalReferences(html: true), "viewer", "images"),
            new("viewer-image-measure-refresh", app => app.ViewerImageMeasureRefresh(), "viewer", "images"),
            new("viewer-image-virtual-sizing", app => app.ViewerImageVirtualSizing(), "viewer", "images"),
            new("viewer-image-offscreen-theme", app => app.ViewerImageOffscreenTheme(), "viewer", "images"),
            new("viewer-image-responsive-size", app => app.ViewerImageResponsiveSize(), "viewer", "images"),
            new("viewer-image-responsive-bounds", app => app.ViewerImageResponsiveBounds(), "viewer", "images"),
            new("viewer-image-responsive-original", app => app.ViewerImageResponsiveBounds(returnOriginal: true), "viewer", "images"),
            new("viewer-image-responsive-badge", app => app.ViewerImageResponsiveBounds(badge: true), "viewer", "images"),
            new("viewer-image-shrink-expand", app => app.ViewerImageShrinkExpand(), "viewer", "images"),
            new("viewer-image-badge-sizing", app => app.ViewerImageBadgeSizing(), "viewer", "images"),
            new("viewer-image-thumbnail-bounds", app => app.ViewerImageThumbnailBounds(), "viewer", "images"),
            new("viewer-image-stretched-thumbnail", app => app.ViewerImageStretchedThumbnail(), "viewer", "images"),
            new("viewer-image-fixed-height", app => app.ViewerImageFixedHeight(), "viewer", "images"),
            new("viewer-image-shared-sizing", app => app.ViewerImageSharedSizing(), "viewer", "images"),
            new("viewer-image-svg-metadata", app => app.ViewerImageSvgMetadata(), "viewer", "images"),
            new("viewer-image-document-change", app => app.ViewerImageDocumentChange(), "viewer", "images"),
            new("viewer-image-clipping", app => app.ViewerImageClipping(), "viewer", "images"),
            new("viewer-image-default-sizing", app => app.ViewerImageDefaultSizing(), "viewer", "images"),
            new("viewer-image-stalled-read", app => app.ViewerImageStalledRead(), "viewer", "images"),
            new("viewer-image-retemplate", app => app.ViewerImageRetemplate(), "viewer", "images"),
            new("viewer-image-queued-retry", app => app.ViewerImageQueuedRetry(), "viewer", "images"),
            new("viewer-image-height", app => app.ViewerImageHeight(), "viewer", "images"),
            new("viewer-image-return", app => app.ViewerImageReturn(bounded: false), "viewer", "images"),
            new("viewer-image-bounded-return", app => app.ViewerImageReturn(bounded: true), "viewer", "images"),
            new("viewer-image-focus", app => app.ViewerImageFocus(), "viewer", "images"),
            new("viewer-image-retry-order", app => app.ViewerImageRetryOrder(), "viewer", "images"),
            new("viewer-image-slots", app => app.ViewerImageSlots(), "viewer", "images"),
            new("viewer-image-metadata", app => app.ViewerImageMetadata(), "viewer", "images"),
            new("viewer-image-visible-only", app => app.ViewerImageVisibleOnly(), "viewer", "images"),
            new("viewer-image-direction", app => app.ViewerImageDirection(), "viewer", "images"),
            new("gallery-editor-image-loading", app => app.GalleryEditorImageLoading(), "canvas", "images"),
            new("gallery-image-metadata", app => app.GalleryImageMetadata(), "viewer", "images"),
            new("viewer-image-decode", app => app.ViewerImageDecode(), "viewer", "images"),
            new("viewer-image-request-size", app => app.ViewerImageRequestSize(), "viewer", "images"),
            new("viewer-image-resolution", app => app.ViewerImageResolution(), "viewer", "images"),
            new("viewer-image-queued-upgrade", app => app.ViewerImageQueuedUpgrade(), "viewer", "images"),
            new("viewer-image-queued-svg", app => app.ViewerImageQueuedSvg(), "viewer", "images"),
            new("viewer-image-queued-theme", app => app.ViewerImageQueuedTheme(false), "viewer", "images"),
            new("viewer-image-queued-theme-failure", app => app.ViewerImageQueuedTheme(true), "viewer", "images"),
            new("viewer-image-preload-budget", app => app.ViewerImagePreloadBudget(), "viewer", "images"),
            new("viewer-image-badge", app => app.ViewerImageBadge(), "viewer", "images"),
            new("viewer-image-localization", app => app.ViewerImageLocalization(), "viewer", "images", "resources"),
            new("viewer-image-automation", app => app.ViewerImageAutomation(), "viewer", "images"),
            new("viewer-image-templates", app => app.ViewerImageTemplates(), "viewer", "images"),
            new("viewer-image-retry", app => app.ViewerImageRetry(), "viewer", "images"),
            new("viewer-image-timeout", app => app.ViewerImageTimeout(), "viewer", "images"),
            new("viewer-image-cache", app => app.ViewerImageCache(), "viewer", "images"),
            new("gallery-image-resize", app => app.GalleryImageResize(), "viewer", "images"),
            new("gallery-image-scenarios", app => app.GalleryImageScenarios(), "viewer", "images"),
            new("gallery-image-loading", app => app.GalleryImageLoading(), "viewer", "images"),
            new("public-resource-policy", _ => PublicResourceCallbacks(), "public-api"),
            new("viewer-link-menu", app => app.ViewerLinkContextMenu(), "public-api", "viewer"),
            new("viewer-link-icons", app => app.ViewerLinkIcons(), "public-api", "viewer"),
            new("viewer-link-icon-decoration", app => app.ViewerLinkIconDecoration(), "public-api", "viewer"),
            new("viewer-link-icon-style", app => app.ViewerStylesLinkIcons(), "public-api", "viewer"),
            new("viewer-link-label-styles", app => app.ViewerStylesLinkLabels(), "public-api", "viewer"),
            new("viewer-link-default-hover", app => app.ViewerUsesDefaultLinkHoverColor(), "viewer"),
            new("viewer-link-underline-placement", app => app.ViewerAlignsLinkUnderlines(), "viewer"),
            new("viewer-link-label-styles-viewport", app => app.ViewerStylesVisibleLinkLabels(), "viewer"),
            new("viewer-link-label-styles-emoji", app => app.ViewerStylesLinkLabelsAroundEmoji(), "viewer", "images"),
            new("editor-link-label-hover", app => app.EditorStylesLinkHoverWithSiblingFocus(), "canvas"),
            new("viewer-link-image-icons", app => app.ViewerLoadsImageLinkIcons(), "viewer", "images"),
            new("viewer-link-image-cancel", app => app.ViewerCancelsOffscreenLinkIconLoads(), "viewer", "resources"),
            new("viewer-link-image-parent-viewport", app => app.ViewerLoadsLinkIconsOnlyInParentViewport(), "viewer", "resources"),
            new("viewer-link-image-partial-clip", app => app.ViewerLinkImagePartialClip(), "viewer", "resources", "images"),
            new("viewer-link-image-ownership", app => app.ViewerReauthorizesLinkIconSvg(), "viewer", "resources"),
            new("viewer-link-image-upgrade", app => app.ViewerKeepsThumbnailAfterFailedUpgrade(), "viewer", "images"),
            new("viewer-link-image-superseded", app => app.ViewerStopsSupersededLinkIconRequests(), "viewer", "images"),
            new("viewer-link-image-refresh", app => app.ViewerKeepsIconResponseThroughRefresh(), "viewer", "images"),
            new("editor-link-image-edits", app => app.EditorKeepsLinkIconLoadsAcrossEdits(), "canvas", "images"),
            new("editor-link-image-eviction", app => app.EditorKeepsIconDuringReentrantEviction(), "canvas", "images"),
            new(
                "editor-link-image-fallback", app => app.EditorCancelsLinkIconLoadWithoutViewport(sourceFallback: true), "recovery",
                "images"),
            new(
                "editor-link-image-zero-height", app => app.EditorCancelsLinkIconLoadWithoutViewport(sourceFallback: false), "canvas",
                "images"),
            new("viewer-link-icon-viewport", app => app.ViewerLinkIconsFollowViewport(), "public-api", "viewer"),
            new("viewer-link-icon-selector", app => app.ViewerSelectsLinkIcons(), "public-api", "viewer"),
            new("viewer-link-long-paragraph", app => app.ViewerSelectsIconsWithinLongParagraph(), "viewer"),
            new("viewer-link-selector-invalidation", app => app.ViewerLinkSelectorInvalidation(), "viewer"),
            new("viewer-link-sizing-and-reveal", app => app.ViewerLinkRulesPreserveSizingAndReveal(), "viewer"),
            new("gallery-link-actions", app => app.GalleryLinkActions(), "viewer"),
            new("public-resource-validation", _ => Sync(DocumentResourceTests.ResourceArguments), "public-api", "resources"),
            new("public-xml", _ => Sync(PublicXmlDocumentation), "public-api"),
            new("public-selection", app => app.WithCanvas(PublicSelectionContracts), "public-api"),
            new("public-toolbar", app => app.WithCanvas(PublicToolbarContracts), "public-api"),
            new("canvas-parity", app => app.ViewerAndEditorShareCanvasLayout(), "viewer"),
            new("viewer-sizing", app => app.ViewerSizesToContent(), "viewer"),
            new("viewer-style", app => app.ViewerIsolatesImplicitEditorStyle(), "viewer"),
            new("public-render", app => app.PublicRenderContracts(), "public-api"),
            new("public-document", app => app.PublicDocumentModel(), "public-api"),
            new("public-parser-boundary", _ => Sync(PublicParserBoundary), "public-api"),
            new("extension-grammar", _ => Sync(BlockExtensionGrammar), "public-api", "extensions"),
            new("extension-editing", _ => Sync(BlockExtensionEditing), "public-api", "extensions"),
            new("extension-rendering", app => app.BlockExtensionRendering(), "public-api", "extensions"),
            new("math", app => app.MathEquations(), "extensions"),
            new("mermaid", app => app.MermaidDiagrams(), "extensions"),
            new("extension-viewport", app => app.BlockExtensionViewport(), "public-api", "extensions"),
            new("extension-viewport-editing", app => app.BlockExtensionViewportEditing(), "public-api", "extensions"),
            new("extension-handles", app => app.BlockExtensionHandles(), "extensions", "adorners"),
            new("container-drag", app => app.BlockContainerDrag(), "extensions", "adorners"),
            new("quote-grips", app => app.QuoteBlockGrips(), "adorners"),
            new("block-scopes", app => app.BlockScopes(), "adorners"),
            new("quoted-lists", app => app.QuotedLists(), "canvas"),
            new("edge-scroll", app => app.EdgeScroll(), "canvas"),
            new("list-levels", app => app.ListLevels(), "adorners"),
            new("reading-layout", app => app.ReadingLayout(), "adorners"),
            new("container-source", _ => Sync(ContainerMoveSource), "extensions", "adorners"),
            new("public-dialect", _ => Sync(PublicDialectContracts), "public-api"),
            new("public-close", _ => ConfiguredViewerProcessExit(), "public-api"),
            new("find-replace", app => app.WithCanvas(app.FindReplaceTransactions), "search"),
            new("find-bar", app => app.ViewerSearchAndBar(), "search"),
            new("long-text-selection", app => app.LongTextSelection(), "search"),
            new("viewport", app => app.WithCanvas(app.DistantSearchAndLayout), "search"),
            new("table-viewport", app => app.WithCanvas(app.DistantTableGeometry), "search"),
            new("document-outline", app => Sync(app.SnapshotExposesNavigableStructure), "viewer"),
            new("editor-task-scroll", app => app.EditorTaskScroll(), "canvas"),
            new("viewer-tasks", app => app.ViewerShowsReadOnlyTaskStates(), "viewer"),
            new("viewer-links", app => app.ViewerRendersNativeTextAndLinks(), "viewer"),
            new("viewer-blocks", app => app.ViewerRendersQuotesAlertsAndDivs(), "viewer"),
            new("viewer-badges", _ => AlignedHeaderAndBadgeLabels(), "viewer"),
            new("code-parity", app => app.WithCanvas(app.CodeBlockParity), "canvas"),
            new("code-editing", app => app.WithCanvas(app.InlineFenceEditing), "canvas"),
            new("code-highlighting", app => app.InlineCodeHighlighting(), "code-styles"),
            new("code-highlight-parity", app => app.WinUIEditHighlightParity(), "code-styles"),
            new("code-fence-style", app => app.GeneratedCodeFenceStyle(), "code-block-headers", "clipboard"),
            new("code-language-edits", _ => Sync(CodeLanguageSourceEdits), "code-block-headers"),
            new("block-labels", app => app.WithCanvas(app.EditBlockLabels), "code-block-headers"),
            new("code-headers", app => app.PlainCodeBlockHeaders(), "code-block-headers"),
            new("code-wrapping", app => app.CodeLineWrapping(), "code-block-headers"),
            new("code-line-numbers", app => app.CodeLineNumbers(), "code-block-headers"),
            new("viewer-code-line-numbers", app => app.ViewerCodeLineNumbers(), "code-block-headers"),
            new("viewer-styles", app => app.ViewerAppliesReadmeStylesAndOverrides(), "viewer", "code-block-headers"),
            new("editor-styling-sample", app => app.EditorStylingSample(), "canvas"),
            new("viewer-typography", app => app.ViewerReleaseNoteTypography(), "viewer"),
            new("mixed-list-layout", app => app.MixedListLayout(), "viewer"),
            new("viewer-level-styles", app => app.ViewerLevelStyles(), "viewer"),
            new("viewer-level-colors", app => app.ViewerLevelColors(), "viewer"),
            new("inline-code-styles", app => app.InlineCodeStyles(), "viewer", "code-styles"),
            new("inline-code-images", app => app.InlineCodeImages(), "viewer", "code-styles"),
            new("inline-code-wrapping", app => app.InlineCodeWrapping(), "viewer", "code-styles"),
            new("inline-code-layout", app => app.InlineCodeLayout(), "viewer", "code-styles"),
            new("viewer-theme-scope", app => app.ViewerStylesAreScopedPerInstance(), "viewer"),
            new("fluent-resources", app => app.FluentReadingStyle(), "viewer", "canvas"),
            new("viewer-elements", app => app.ViewerDisplaysImagesTablesAndAnchors(), "viewer"),
            new("viewer-headings", app => app.ViewerNavigatesDuplicateHeadings(), "viewer"),
            new("contents-tree", app => app.ContentsTreeNavigatesViewer(), "viewer"),
            new("canvas-unload", app => app.MarkdownSurfacesUnload(livePreview: false), "viewer"),
            new("preview-unload", app => app.MarkdownSurfacesUnload(livePreview: true), "viewer"),
            new("preview", app => app.EditorAndViewerShareEditedSnapshot(), "viewer"),
            new("viewer-source", app => app.ViewerKeepsItsDocumentSource(), "viewer"),
            new("viewer-gfm", app => app.ViewerRendersGfmExamples(), "viewer", "gfm"),
            new("toolkit", app => app.ToolkitDocumentAndResources()),
            new("readme-editing", app => app.GitHubReadmeEditing(), "github-readme"),
            new("emoji", app => app.EmojiProviders(), "github-readme"),
            new("inline-token-editing", _ => InlineTokenEditing(), "inline-tokens", "public-api"),
            new("link-token-matching", _ => LinkTokenMatching(), "inline-tokens", "public-api"),
            new("inline-token-controls", app => app.InlineTokenControls(), "inline-tokens", "viewer"),
            new("inline-token-actions", app => app.InlineTokenActions(), "inline-tokens", "public-api"),
            new("inline-label-styles", app => app.InlineLabelStyles(), "inline-tokens", "viewer"),
            new("inline-token-images", app => app.InlineTokenImages(), "inline-tokens", "images"),
            new("inline-token-viewport", app => app.InlineTokenViewport(), "inline-tokens", "viewer"),
            new("metadata", app => app.ReadmeSectionsAndMetadata(), "github-readme"),
            new("repository-resources", app => app.ReadmeRepositoryResources(), "github-readme"),
            new("image-import", app => app.ReadmeImageImport(), "github-readme"),
            new("pipe-cell-blocks", app => app.PipeTableCellBlocks(), "github-readme"),
            new("rich-tables", app => app.RichHtmlTableCellsAndCaptions(), "github-readme"),
            new("review", app => app.ReviewRegressions(new MarkdownEditor { Width = 430, Height = 300 }), "canvas"),
            new("repeat-review", app => app.RepeatReview(new MarkdownEditor { Width = 430, Height = 300 }), "canvas"),
            new("chat", app => app.ChatMessageLifecycle()),
            new("formatting-policy", app => app.FormattingPolicyAndChatComposition(), "clipboard", "canvas"),
            new("editor-commands", app => app.EditorMenuCommands(), "clipboard", "canvas"),
            new("html-break-gap", app => app.HtmlBreakGap(), "canvas", "html"),
            new("editor-shortcuts", app => app.EditorShortcuts(), "canvas"),
            new("browser-formatting", app => app.BrowserFormattingAndDirectedUndo(), "clipboard"),
            new("browser-policies", app => app.BrowserPastePoliciesAndLiteralCode(), "clipboard"),
            new("browser-boundaries", app => app.BrowserPasteAtFormattingAndBlockBoundaries(), "clipboard"),
            new("copy-table", app => app.CopyTableToSpreadsheet(), "clipboard"),
            new("copy-table-links", app => app.CopyTableLinkScopes(), "clipboard"),
            new("desktop-excel", app => app.DesktopExcelFragment(), "clipboard"),
            new("excel-rectangle", app => app.ExcelRectangleAndDirectedUndo(), "clipboard"),
            new("html-spreadsheet", app => app.HtmlOnlySpreadsheetPreservesCellTags(), "clipboard"),
            new("spreadsheet-bounds", app => app.SpreadsheetBoundsAndQuotedFields(), "clipboard"),
            new("delayed-paste", app => app.DelayedClipboardHonorsDocumentReplacement(), "clipboard"),
            new("file-editing", app => app.MarkdownFileEditing()),
            new("file-preview", app => app.FilePreviewAndNavigation()),
            new("canvas-input", app => app.WithCanvas(app.CanvasEditing), "canvas"),
            new("movement", app => app.WithCanvas(v => Sync(() => app.CanvasHtmlAndMovement(v))), "canvas"),
            new("keyboard", app => app.WithCanvas(v => Sync(() => app.CanvasKeyboard(v))), "canvas"),
            new("canvas-commands", app => app.WithCanvas(app.CanvasReadmeAndCommands), "canvas"),
            new("image-properties", app => app.WithCanvas(app.CanvasImageProperties), "canvas", "images"),
            new("image-dimensions", app => app.WithCanvas(app.ViewerHtmlImageDimensions), "canvas", "images"),
            new("standalone-images", app => app.WithCanvas(app.StandaloneImageSizing), "canvas", "images"),
            new("picture-themes", app => app.PictureThemesAndLinkedBanner(), "canvas", "images"),
            new("local-images", app => app.LocalIconsAndMissingImages(), "canvas", "images"),
            new("word-selection", app => app.WithCanvas(v => Sync(() => CanvasWordSelection(v))), "canvas"),
            new("heading-enter", app => app.WithCanvas(v => Sync(() => CanvasEnterBeforeHeading(v))), "canvas"),
            new("basics", app => app.WithCanvas(app.CanvasBasics), "canvas"),
            new("adorners", app => app.WithCanvas(app.CanvasAdorners), "canvas"),
            new("html-lists", app => app.WithCanvas(app.CanvasHtmlLists), "canvas"),
            new("definitions", app => app.WithCanvas(app.CanvasDefinitions), "canvas"),
            new("inline-formatting", app => app.WithCanvas(app.CanvasInlineFormatting), "canvas"),
            new("emoji-viewport", app => app.WithCanvas(view => Sync(() => CanvasEmojiViewport(view))), "canvas"),
            new("emoji-paragraphs", app => app.CanvasEmojiParagraphs(), "canvas"),
            new("corpus", app => app.WithCanvas(v => Sync(() => app.CanvasCorpus(v))), "canvas", "gfm"),
            new("details", app => app.WithCanvas(app.DisclosureSections), "canvas"),
            new("details-layout", app => app.DisclosureLayout(), "canvas", "viewer"),
            new("block-visuals", app => app.WithCanvas(app.BlockVisualsAndAlignment), "canvas"),
        ];
    }

    private static Suite[] SelectSuites(Suite[] suites, string[] arguments, List<string> roundTripFiles)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < arguments.Length; i++)
        {
            var argument = arguments[i];
            if (argument == "--file-roundtrip" && i + 1 < arguments.Length)
            {
                roundTripFiles.Add(Path.GetFullPath(arguments[++i]));
                names.Add("file-editing");
            }
            else if (argument == "--suite" && i + 1 < arguments.Length)
            {
                names.Add(arguments[++i]);
            }
            else if (argument.StartsWith("--", StringComparison.Ordinal))
            {
                names.Add(argument[2..]);
            }
            else
            {
                throw new ArgumentException($"Unknown argument {argument}. Use --list to see the available suites.");
            }
        }

        // Keep the original --canvas --images form as a narrow selection.
        if (arguments.Length > 1 && arguments[0] == "--canvas" && !arguments.Contains("--suite"))
        {
            names.Remove("canvas");
        }

        foreach (var name in names)
        {
            if (!suites.Any(s => s.Matches(name)))
            {
                throw new ArgumentException($"Unknown suite {name}. Use --list to see the available suites.");
            }
        }

        return suites.Where(s => names.Count == 0 || names.Contains(s.Name) || s.Groups.Any(names.Contains)).ToArray();
    }

    private async Task RunSuites(string[] arguments)
    {
        var suites = Suites();
        var worker = arguments is ["--isolated-suite", _, ..];
        Suite[] selected;
        if (worker)
        {
            selected = [suites.Single(s => s.Name == arguments[1])];
            this._roundTripFiles.AddRange(arguments[2..]);
        }
        else
        {
            selected = SelectSuites(suites, arguments, this._roundTripFiles);
        }

        var failures = new List<string>();
        var total = Stopwatch.StartNew();
        foreach (var suite in selected)
        {
            var timer = Stopwatch.StartNew();
            MarkdownDiagnostic? unexpected = null;
            if (!suite.Groups.Contains("recovery"))
            {
                MarkdownRecoveryLog.TestObserver = issue =>
                {
                    if (issue.Stage is not (MarkdownFailureStage.Host or MarkdownFailureStage.Parse))
                    {
                        unexpected ??= issue;
                    }
                };
            }

            try
            {
                await suite.Run(this);
                Check(unexpected is null, "Unexpected recovery in " + suite.Name + " " + unexpected);
                Console.WriteLine($"SUITE {suite.Name} passed ({timer.ElapsedMilliseconds} ms)");
            }
            catch (Exception error)
            {
                failures.Add(suite.Name);
                Console.Error.WriteLine($"FAIL {suite.Name} ({timer.ElapsedMilliseconds} ms)\n{error}");
            }
            finally
            {
                MarkdownRecoveryLog.TestObserver = null;
            }
        }

        if (!worker)
        {
            Console.WriteLine(
                $"Suites: {selected.Length - failures.Count} passed, {failures.Count} failed ({total.ElapsedMilliseconds} ms).");
        }

        Check(failures.Count == 0, "Failed suites: " + string.Join(", ", failures));
    }

    private sealed record Suite(string Name, Func<App, Task> Run, params string[] Groups)
    {
        public bool Matches(string selector)
        {
            return this.Name == selector || this.Groups.Contains(selector);
        }
    }
}
