// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Specifies how an owned dialog window affects input to its owner.</summary>
public enum DialogWindowMode
{
    /// <summary>Block input to the owner until the dialog closes.</summary>
    Modal,

    /// <summary>Keep the owner interactive while the dialog is open.</summary>
    Modeless,
}
