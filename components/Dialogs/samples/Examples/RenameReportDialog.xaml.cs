// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

internal sealed partial class RenameReportDialog : Dialog
{
    internal RenameReportDialog(string reportName)
    {
        this.InitializeComponent();
        this.NameInput.Text = reportName;
    }

    internal string ReportName => this.NameInput.Text.Trim();

    private bool HasName(string text) => !string.IsNullOrWhiteSpace(text);
}
