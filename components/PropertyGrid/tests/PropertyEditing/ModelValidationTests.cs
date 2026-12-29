// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections;
using System.Collections.ObjectModel;
using System.ComponentModel;

namespace JPSoftworks.DesktopToolkit.PropertyEditing.Tests;

public partial class ModelValidationTests
{
    [Fact]
    public void GeneratedRowCombinesModelAndEditErrorsIndependently()
    {
        var model = new Document();
        model.Report(nameof(Document.Count), "Already allocated", "Already allocated");
        using var sheet = PropertySheet.FromObject(model)!;
        var count = sheet.Entries.Single(entry => entry.Id == "count");
        Assert.Equal("Already allocated", count.ErrorText);
        var edits = new List<PropertyEditEventArgs>();
        count.EditCompleted += (_, edit) => edits.Add(edit);
        Assert.False(count.TrySetText("invalid"));
        Assert.Equal(2, count.GetErrors(nameof(count.Value)).Cast<string>().Count());
        Assert.Contains("Already allocated", count.ErrorText);
        count.CancelEdit();
        Assert.Equal("Already allocated", count.ErrorText);
        model.Report(nameof(Document.Title), "Title required");
        Assert.Equal("Already allocated", count.ErrorText);
        Assert.Equal("Title required", sheet.Entries.Single(entry => entry.Id == "title").ErrorText);
        model.Report(nameof(Document.Count));
        Assert.False(count.HasErrors);
        Assert.Empty(edits);
    }

    [Fact]
    public void MatchingModelAndEditErrorsStayDistinctUntilPresented()
    {
        const string message = "Enter a valid value.";
        var model = new Document();
        using var sheet = PropertySheet.FromObject(model)!;
        var count = sheet.Entries.Single(entry => entry.Id == "count");
        Assert.False(count.TrySetText("invalid"));
        Assert.Equal(message, count.ErrorText);

        model.Report(nameof(Document.Count), message);
        Assert.Equal(message, Assert.Single(count.GetErrors(null).Cast<string>()));
        count.CancelEdit();
        Assert.Equal(message, count.ErrorText);
        model.Report(nameof(Document.Count));
        Assert.False(count.HasErrors);
    }

    [Fact]
    public void ExternalDescriptorCombinesMappedErrorsAndDetachesEveryTarget()
    {
        var first = new Document();
        var second = new Document();
        var descriptor = PropertyObjectDescriptor.Create<Document>(model =>
        {
            var title = PropertyEntry.Text("caption", "Caption", () => model.Title, value => model.Title = value);
            title.ValidationPropertyName = nameof(Document.Title);
            return new PropertySheet { Groups = { new PropertyGroup("content", "Content") { Entries = { title } } } };
        });
        first.Report(nameof(Document.Title), "Shared", "First");
        second.Report(nameof(Document.Title), "Shared", "Second");
        using var sheet = PropertySheet.FromObjects(new[] { first, second }, [descriptor])!;
        var caption = Assert.Single(sheet.Entries);
        Assert.Equal(new[] { "Shared", "First", "Second" }, caption.GetErrors(null).Cast<string>());
        first.Report(nameof(Document.Title));
        Assert.Equal(new[] { "Shared", "Second" }, caption.GetErrors(null).Cast<string>());
        second.ReportAll(nameof(Document.Title), "Rechecked");
        Assert.Equal("Rechecked", caption.ErrorText);
        sheet.Dispose();
        first.Report(nameof(Document.Title), "Stale");
        second.Report(nameof(Document.Title));
        Assert.Equal("Rechecked", caption.ErrorText);
        Assert.Equal(0, first.Listeners);
        Assert.Equal(0, second.Listeners);
    }

    [Fact]
    public void NestedManualEntriesUseTheExactModelValidationKey()
    {
        var model = new Document();
        var title = PropertyEntry.Text("title", "Caption", () => model.Title);
        var section = PropertyEntry.Expandable("section", "Section", () => model, [title]);
        using var sheet = new PropertySheet { Groups = { new PropertyGroup("content") { Entries = { section } } } };
        sheet.Observe(model);

        Assert.Equal("section.title", title.Id);
        model.Report("section.title", "Default path error");
        Assert.Equal("Default path error", title.ErrorText);
        model.Report("Section.Title", "Model path error");
        Assert.Equal("Default path error", title.ErrorText);

        title.ValidationPropertyName = "Section.Title";
        sheet.Refresh();
        Assert.Equal("Model path error", title.ErrorText);
        model.Report("section.title", "Different key");
        Assert.Equal("Model path error", title.ErrorText);
        model.Report("Section.Title");
        Assert.False(title.HasErrors);
    }

    [Fact]
    public void ClearingModelErrorsAfterARejectedBatchPreservesOnlyTheSetterError()
    {
        var first = new Document();
        var second = new Document();
        var descriptor = PropertyObjectDescriptor.Create<Document>(model =>
        {
            var title = PropertyEntry.Text(
                nameof(Document.Title), "Title", () => model.Title, _ => throw new InvalidOperationException("Setter rejected the edit"));
            return new PropertySheet { Groups = { new PropertyGroup("content", "Content") { Entries = { title } } } };
        });
        first.Report(nameof(Document.Title), "Old server message");
        using var sheet = PropertySheet.FromObjects(new[] { first, second }, [descriptor])!;
        var title = Assert.Single(sheet.Entries);
        Assert.False(title.TrySetValue("Rejected"));
        Assert.Contains("Old server message", title.ErrorText);
        first.Report(nameof(Document.Title));
        Assert.Equal("Setter rejected the edit", title.ErrorText);
        title.CancelEdit();
        Assert.False(title.HasErrors);
    }

    [Fact]
    public void CombinedSheetDispatchesValueChangesFromModelsWithoutValidation()
    {
        var previous = SynchronizationContext.Current;
        var context = new QueuedContext();
        try
        {
            SynchronizationContext.SetSynchronizationContext(context);
            var first = new ObservableCollection<int> { 1 };
            var second = new ObservableCollection<int> { 1 };
            var descriptor = PropertyObjectDescriptor.Create<ObservableCollection<int>>(items => new PropertySheet
            {
                Groups = { new PropertyGroup("items") { Entries = { PropertyEntry.Numeric("count", "Count", () => items.Count) } } }
            });
            using var sheet = PropertySheet.FromObjects(new[] { first, second }, [descriptor])!;
            var count = Assert.Single(sheet.Entries);
            var notifications = new List<int>();
            count.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(PropertyEntry.Value))
                {
                    notifications.Add(Environment.CurrentManagedThreadId);
                }
            };

            var worker = new Thread(() => first.Add(2));
            worker.Start();
            worker.Join();
            Assert.Equal(1, count.Value);
            Assert.Empty(notifications);
            context.Drain();
            Assert.True(count.HasMixedValue);
            Assert.Equal(Environment.CurrentManagedThreadId, Assert.Single(notifications));

            worker = new Thread(() => second.Add(2));
            worker.Start();
            worker.Join();
            sheet.Dispose();
            context.Drain();
            Assert.True(count.HasMixedValue);
            Assert.Single(notifications);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    [Fact]
    public void QueuedValidationUsesObservationContextAndIgnoresReplacedSources()
    {
        var context = new QueuedContext();
        var previous = SynchronizationContext.Current;
        var first = new Document();
        var second = new Document();
        try
        {
            SynchronizationContext.SetSynchronizationContext(context);
            using var sheet = PropertySheet.FromObject(first)!;
            var title = sheet.Entries.Single(entry => entry.Id == "title");

            void Raise(string text)
            {
                var worker = new Thread(() => first.Report(nameof(Document.Title), text));
                worker.Start();
                worker.Join();
            }

            Raise("Server response");
            Assert.False(title.HasErrors);
            context.Drain();
            Assert.Equal("Server response", title.ErrorText);
            Raise("Expired response");
            sheet.Observe(second);
            second.Report(nameof(Document.Title), "Current");
            context.Drain();
            Assert.Equal("Current", title.ErrorText);
            Assert.Equal(0, first.Listeners);
            sheet.Observe(null);
            Assert.False(title.HasErrors);
            Assert.Equal(0, second.Listeners);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    private sealed class QueuedContext : SynchronizationContext
    {
        private readonly Queue<Action> _callbacks = new();

        public override void Post(SendOrPostCallback d, object? state)
        {
            this._callbacks.Enqueue(() => d(state));
        }

        public void Drain()
        {
            while (this._callbacks.TryDequeue(out var callback))
            {
                callback();
            }
        }
    }

    [GeneratePropertySheet(nameof(Count), nameof(Title))]
    private sealed partial class Document : INotifyDataErrorInfo
    {
        private readonly Dictionary<string, string[]> _errors = [];

        public int Count { get; set; }

        public string Title { get; set; } = string.Empty;

        public int Listeners => this.ErrorsChanged?.GetInvocationList().Length ?? 0;

        public bool HasErrors => this._errors.Values.Any(errors => errors.Length > 0);

        public event EventHandler<DataErrorsChangedEventArgs>? ErrorsChanged;

        public IEnumerable GetErrors(string? propertyName)
        {
            return this._errors.GetValueOrDefault(propertyName ?? string.Empty) ?? [];
        }

        public void Report(string name, params string[] errors)
        {
            this._errors[name] = errors;
            this.ErrorsChanged?.Invoke(this, new(name));
        }

        public void ReportAll(string name, params string[] errors)
        {
            this._errors[name] = errors;
            this.ErrorsChanged?.Invoke(this, new(null));
        }
    }
}
