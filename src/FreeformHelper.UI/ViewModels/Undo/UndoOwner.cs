// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Lifecycle;

namespace FreeformHelper.UI.ViewModels.Undo;

/// <summary>Coordinates the shared history and suppression without owning a second stack.</summary>
internal sealed class UndoOwner
{
    private readonly Func<bool> _isLoading;
    private readonly Func<bool> _isSuppressed;
    private readonly Func<IDisposable> _enterSuppression;
    private readonly UndoService _history;
    private readonly Action _refreshCommand;
    private readonly Action<string> _setStatus;
    private readonly Action<string> _propertyChanged;

    public UndoOwner(
        Func<bool> isLoading,
        Func<bool> isSuppressed,
        Func<IDisposable> enterSuppression,
        UndoService history,
        Action refreshCommand,
        Action<string> setStatus,
        Action<string> propertyChanged)
    {
        _isLoading = isLoading;
        _isSuppressed = isSuppressed;
        _enterSuppression = enterSuppression;
        _history = history;
        _refreshCommand = refreshCommand;
        _setStatus = setStatus;
        _propertyChanged = propertyChanged;
    }

    public bool CanUndo => _history.CanUndo;

    // Core stores only an action and display text. Mark the action so filtering never depends on the text.
    private sealed class DrawingUndo(Action undo)
    {
        public void Invoke() => undo();
    }

    public static Action ForDrawing(Action undo) => new DrawingUndo(undo).Invoke;

    public void DiscardDrawingEdits() => Discard(static entry => entry.Undo.Target is DrawingUndo);

    // Every entry holds values of the document that made it, so none may run on another project.
    public void Clear() => Discard(static _ => true);

    private void Discard(Func<UndoAction, bool> isDiscarded)
    {
        var retained = new Stack<UndoAction>();
        var removed = false;
        while (_history.TryPop(out var entry))
        {
            if (isDiscarded(entry)) removed = true;
            else retained.Push(entry);
        }

        foreach (var item in retained) _history.Push(item.Undo, item.Description);
        if (removed) NotifyHistoryChanged();
    }

    public void PushUndo(Action undo, string description)
    {
        if (_isSuppressed() || _isLoading())
        {
            return;
        }

        _history.Push(undo, description);
        NotifyHistoryChanged();
    }

    public void TrackUndo<T>(T oldValue, T newValue, Action<T> assign, string description)
    {
        if (_isSuppressed() || _isLoading())
        {
            return;
        }

        if (EqualityComparer<T>.Default.Equals(oldValue, newValue))
        {
            return;
        }

        PushUndo(() => assign(oldValue), description);
    }

    public void Undo()
    {
        if (!_history.TryPop(out var entry))
        {
            return;
        }

        using (_enterSuppression())
        {
            entry.Undo();
        }

        _setStatus($"Undo: {entry.Description}");
        NotifyHistoryChanged();
    }

    private void NotifyHistoryChanged()
    {
        _refreshCommand();
        _propertyChanged(nameof(CanUndo));
    }
}
