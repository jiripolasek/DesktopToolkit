// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Describes a committed edit in the draft's byte coordinates.</summary>
public sealed class HexDocumentChangedEventArgs : EventArgs
{
    internal HexDocumentChangedEventArgs(long offset, long removedLength, long insertedLength)
    {
        this.Offset = offset;
        this.RemovedLength = removedLength;
        this.InsertedLength = insertedLength;
    }

    /// <summary>Gets the zero-based start of the edit.</summary>
    public long Offset { get; }

    /// <summary>Gets the number of bytes removed at the offset.</summary>
    public long RemovedLength { get; }

    /// <summary>Gets the number of bytes inserted at the offset.</summary>
    public long InsertedLength { get; }
}
