// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections;
using System.ComponentModel;
using System.Numerics;
using JPSoftworks.DesktopToolkit.PropertyEditing;

namespace PackageConsumer;

public readonly record struct Swatch(int Code);

[GeneratePropertySheet(nameof(Accent), nameof(Priority), nameof(Position))]
public partial class Document : INotifyPropertyChanged, INotifyDataErrorInfo
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public event EventHandler<DataErrorsChangedEventArgs>? ErrorsChanged;

    private DayOfWeek? _priority;

    private string? _priorityError;

    public Swatch Accent { get; set; } = new(1);

    [DefaultValue(null)]
    public DayOfWeek? Priority
    {
        get => this._priority;
        set
        {
            if (this._priority == value)
            {
                return;
            }

            this._priority = value;
            this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(this.Priority)));
        }
    }

    public Vector3 Position { get; set; } = new(2, 3, 4);

    public bool HasErrors => this._priorityError is not null;

    public IEnumerable GetErrors(string? propertyName) =>
        propertyName == nameof(this.Priority) && this._priorityError is { } error ? new[] { error } : Array.Empty<string>();

    public void ReportPriorityError(string? error)
    {
        this._priorityError = error;
        this.ErrorsChanged?.Invoke(this, new(nameof(this.Priority)));
    }

    partial void ConfigurePropertySheet(PropertySheet sheet)
    {
        sheet.Entries.Single(entry => entry.Id == "accent").EditorKey = "swatch";
        sheet.Entries.Single(entry => entry.Id == "position").IsExpanded = true;
    }
}
