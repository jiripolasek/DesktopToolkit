// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;

namespace JPSoftworks.DesktopToolkit.PropertyEditing;

public sealed partial class PropertyEntry
{
    private string _editError = string.Empty;
    private string[] _modelErrors = [];
    private IReadOnlyList<string> _errors = Array.Empty<string>();

    internal bool HasEditError => this._editError.Length != 0;

    /// <summary>Gets or sets the exact key the model uses for validation. Defaults to the full entry ID, including its parent path.</summary>
    public string? ValidationPropertyName { get; set; }

    internal bool ReadModelErrors(INotifyDataErrorInfo? source, string? changedName)
    {
        var name = this.ValidationPropertyName ?? this.Id;
        if (!string.IsNullOrEmpty(changedName) && changedName != name)
        {
            return false;
        }

        var errors = source?.HasErrors == true ? source.GetErrors(name) : null;
        return this.SetModelErrors(errors?.Cast<object?>().Select(error => error?.ToString()) ?? []);
    }

    internal void RefreshCombinedErrors()
    {
        if (this._targets is not null)
        {
            this.SetModelErrors(this._targets.SelectMany(target => target._modelErrors));
        }
    }

    private bool SetModelErrors(IEnumerable<string?> messages)
    {
        var errors = messages.OfType<string>().Where(text => !string.IsNullOrWhiteSpace(text)).Distinct().ToArray();
        if (this._modelErrors.SequenceEqual(errors))
        {
            return false;
        }

        this._modelErrors = errors;
        this.UpdateErrors();
        return true;
    }

    private void SetError(string error)
    {
        if (this._editError != error)
        {
            this._editError = error;
            this.UpdateErrors();
        }
    }

    private void UpdateErrors()
    {
        var errors = this._editError.Length == 0 ? this._modelErrors : this._modelErrors.Prepend(this._editError).Distinct().ToArray();
        if (this._errors.SequenceEqual(errors))
        {
            return;
        }

        this._errors = Array.AsReadOnly(errors);
        this.ErrorText = string.Join(Environment.NewLine, errors);
        this.OnPropertyChanged(nameof(this.ErrorText));
        this.OnPropertyChanged(nameof(this.HasErrors));
        this.ErrorsChanged?.Invoke(this, new DataErrorsChangedEventArgs(nameof(this.Value)));
    }
}
