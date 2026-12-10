// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCodeBlockHeader : UserControl
{
    private string _body = "";
    private MarkdownConfiguration? _configuration;
    private MarkdownRecoveryLog? _recovery;
    private DispatcherQueueTimer? _feedback;

    internal CanvasParagraph? Target { get; set; }

    internal MarkdownCodeBlockHeader()
    {
        this.InitializeComponent();
        this.CopyLabel.Text = WinUIResourceStrings.Get("CanvasCopy");
        this.SizeChanged += (_, args) => this.CopyLabel.Visibility = args.NewSize.Width < 66 ? Visibility.Collapsed : Visibility.Visible;
        this.Unloaded += (_, _) => this.EndFeedback();
    }

    internal static float RowHeight(MarkdownCodeBlockHeaderOptions options, string? language, double fontSize, bool editable = false)
    {
        if (options.HasFlag(MarkdownCodeBlockHeaderOptions.CopyButton))
        {
            return (float)Math.Max(30, fontSize * 1.8);
        }

        if (!options.HasFlag(MarkdownCodeBlockHeaderOptions.Language))
        {
            return 0;
        }

        return editable || !string.IsNullOrWhiteSpace(language) ? (float)Math.Max(26, fontSize * 1.6) : 0;
    }

    internal void Update(
        MarkdownCodeBlockHeaderOptions options,
        string? language,
        string body,
        double fontSize,
        MarkdownConfiguration? configuration,
        bool editable = false,
        MarkdownRecoveryLog? recovery = null)
    {
        if (this._body != body)
        {
            this.EndFeedback();
        }

        this._body = body;
        this._configuration = configuration;
        this._recovery = recovery;
        this.LanguageLabel.Text = options.HasFlag(MarkdownCodeBlockHeaderOptions.Language) ? language ?? "" : "";
        var showPicker = editable && options.HasFlag(MarkdownCodeBlockHeaderOptions.Language);
        this.LanguageLabel.Visibility = showPicker ? Visibility.Collapsed : Visibility.Visible;
        this.LanguageButton.Visibility = showPicker ? Visibility.Visible : Visibility.Collapsed;
        if (showPicker)
        {
            this.LanguageChoiceLabel.Text
                = MarkdownCodeLanguage.IsPlainText(language) ? WinUIResourceStrings.Get("CodePlainText") : language ?? "";
            var hint = WinUIResourceStrings.FormatDefault("ChangeCodeLanguage", this.LanguageChoiceLabel.Text);
            AutomationProperties.SetName(this.LanguageButton, hint);
            ToolTipService.SetToolTip(this.LanguageButton, hint);
        }

        this.LanguageChoiceLabel.FontSize = this.LanguageLabel.FontSize = this.CopyLabel.FontSize = Math.Max(12, fontSize * .82);
        var showCopy = options.HasFlag(MarkdownCodeBlockHeaderOptions.CopyButton);
        this.IsHitTestVisible = showCopy || showPicker;
        this.CopyButton.Visibility = showCopy ? Visibility.Visible : Visibility.Collapsed;
        this.CopyButton.IsEnabled = body.Length > 0;
        var name = string.IsNullOrEmpty(this.LanguageLabel.Text)
            ? WinUIResourceStrings.Get("CopyCode")
            : string.Format(CultureInfo.CurrentCulture, WinUIResourceStrings.Get("CopyCodeLanguage"), language);
        AutomationProperties.SetName(this.CopyButton, name);
        ToolTipService.SetToolTip(this.CopyButton, name);
    }

    private void Copy(object sender, RoutedEventArgs args)
    {
        bool copied;
        try
        {
            copied = this._configuration?.CopyCode?.Invoke(this._body)
                     ?? (this._configuration?.ResourceTransfer?.Contains(this._body) != true && MarkdownClipboard.CopyText(this._body));
        }
        catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
        {
            this._recovery?.Report(MarkdownFailureStage.Host, "CopyCode", MarkdownRecovery.Skipped, error);
            copied = false;
        }

        if (!copied)
        {
            this.EndFeedback();
            return;
        }

        this.CopyIcon.Symbol = Symbol.Accept;
        this.CopyLabel.Text = WinUIResourceStrings.Get("CodeCopied");
        FrameworkElementAutomationPeer.FromElement(this.CopyButton)?.RaiseNotificationEvent(
            AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.MostRecent, this.CopyLabel.Text, "CopyCode");
        if (this._feedback is null)
        {
            this._feedback = this.DispatcherQueue.CreateTimer();
            this._feedback.IsRepeating = false;
            this._feedback.Interval = TimeSpan.FromSeconds(2);
            this._feedback.Tick += (_, _) => this.EndFeedback();
        }

        this._feedback.Stop();
        this._feedback.Start();
    }

    private void EndFeedback()
    {
        this._feedback?.Stop();
        this.CopyIcon.Symbol = Symbol.Copy;
        this.CopyLabel.Text = WinUIResourceStrings.Get("CanvasCopy");
    }
}
