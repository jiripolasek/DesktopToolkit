// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.PropertyEditing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class ResetHistoryExample : Page
{
    private readonly Stack<PropertyEditEventArgs> _undo = new();
    private readonly Stack<PropertyEditEventArgs> _redo = new();
    private bool _replaying;

    public IndentOptions Options { get; } = new();

    public ResetHistoryExample()
    {
        this.InitializeComponent();
    }

    private void OnEditCompleted(object sender, PropertyEditEventArgs edit)
    {
        if (this._replaying)
        {
            return;
        }

        this._undo.Push(edit);
        this._redo.Clear();
        this.UpdateButtons();
    }

    private void OnUndo(object sender, RoutedEventArgs args)
    {
        this.Replay(this._undo, this._redo, static edit => edit.TryUndo());
    }

    private void OnRedo(object sender, RoutedEventArgs args)
    {
        this.Replay(this._redo, this._undo, static edit => edit.TryRedo());
    }

    private void Replay(Stack<PropertyEditEventArgs> from, Stack<PropertyEditEventArgs> to, Func<PropertyEditEventArgs, bool> apply)
    {
        if (!from.TryPeek(out var edit))
        {
            return;
        }

        this._replaying = true;
        try
        {
            if (apply(edit))
            {
                to.Push(from.Pop());
            }
        }
        finally
        {
            this._replaying = false;
            this.UpdateButtons();
        }
    }

    private void UpdateButtons()
    {
        this.Undo.IsEnabled = this._undo.Count > 0;
        this.Redo.IsEnabled = this._redo.Count > 0;
    }
}

[GeneratePropertySheet]
public sealed partial class IndentOptions
{
    public int Indent { get; set; } = 24;

    private void ResetIndent()
    {
        this.Indent = 8;
    }

    private bool ShouldSerializeIndent()
    {
        return this.Indent != 8;
    }
}
