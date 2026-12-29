// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;

namespace JPSoftworks.DesktopToolkit.PropertyEditing;

public sealed partial class PropertyEntry
{
    private EditError? _editError;
    private string[] _modelErrors = [];
    private IReadOnlyList<string> _errors = Array.Empty<string>();

    internal bool HasEditError => this._editError is not null;

    internal string GetErrorText(Func<string, object[], string> format)
    {
        if (this._editError is not { ResourceKey: not null } error)
        {
            return this.ErrorText;
        }

        var text = error.Localize(format);
        return this._modelErrors.Length == 0 ? text : string.Join(Environment.NewLine, this._modelErrors.Prepend(text).Distinct());
    }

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

    private void SetError(EditError? error)
    {
        if (this._editError?.Text != error?.Text || this._editError?.ResourceKey != error?.ResourceKey)
        {
            this._editError = error;
            this.UpdateErrors();
        }
    }

    private void UpdateErrors()
    {
        var errors = this._editError is null ? this._modelErrors : this._modelErrors.Prepend(this._editError.Text).Distinct().ToArray();
        if (this._errors.SequenceEqual(errors))
        {
            // A built-in error and an app message can share the same English text.
            this.OnPropertyChanged(nameof(this.ErrorText));
            return;
        }

        this._errors = Array.AsReadOnly(errors);
        this.ErrorText = string.Join(Environment.NewLine, errors);
        this.OnPropertyChanged(nameof(this.ErrorText));
        this.OnPropertyChanged(nameof(this.HasErrors));
        this.ErrorsChanged?.Invoke(this, new DataErrorsChangedEventArgs(nameof(this.Value)));
    }

    internal sealed record EditError(string Text, string? ResourceKey = null, params object[] Arguments)
    {
        public static EditError CannotEdit { get; } = new("This property cannot be edited.", "CannotEdit");
        public static EditError InvalidValue { get; } = new("Enter a valid value.", "InvalidValue");
        public static EditError InvalidChoice { get; } = new("Choose one of the available values.", "InvalidChoice");

        public static EditError? FromMessage(string? text) => string.IsNullOrEmpty(text) ? null : new EditError(text);

        public static EditError RestoreFailed(EditError? error, string name, EditError? reason)
        {
            return new EditError(
                $"{error?.Text} Could not restore {name}: {reason?.Text}", "RestoreFailed",
                error ?? new EditError(string.Empty), name, reason ?? new EditError(string.Empty));
        }

        public string Localize(Func<string, object[], string> format)
        {
            if (this.ResourceKey is null)
            {
                return this.Text;
            }

            var arguments = this.ResourceKey == "RestoreFailed"
                ? this.Arguments.Select(arg => arg is EditError error ? error.Localize(format) : arg).ToArray()
                : this.Arguments;
            return format(this.ResourceKey, arguments);
        }
    }
}
