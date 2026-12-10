// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.Graphics.Canvas.Text;
using WinRT;
using AbiLineMetrics = ABI.Microsoft.Graphics.Canvas.Text.CanvasLineMetrics;

namespace JPSoftworks.DesktopToolkit.Controls;

internal static class MarkdownCanvasTextMetrics
{
    private static readonly Guid TextLayoutInterface = new("BAE63E54-48AE-4446-A2C7-B6EF93806C20");

    internal static unsafe CanvasLineMetrics[] GetLineMetrics(this CanvasTextLayout layout)
    {
        if (RuntimeFeature.IsDynamicCodeCompiled)
        {
            return layout.LineMetrics;
        }

        // Win2D's projected LineMetrics uses a non-blittable array marshaller that requires dynamic code on .NET 8.
        using var reference = ((IWinRTObject)layout).NativeObject.As(TextLayoutInterface);
        var instance = reference.ThisPtr;
        const int getLineMetricsSlot = 69; // ICanvasTextLayout::get_LineMetrics in Microsoft.Graphics.Canvas.h
        var getLineMetrics = (delegate* unmanaged[Stdcall]<nint, uint*, AbiLineMetrics**, int>)(*(nint**)instance)[getLineMetricsSlot];
        uint count = 0;
        AbiLineMetrics* native = null;
        try
        {
            ExceptionHelpers.ThrowExceptionForHR(getLineMetrics(instance, &count, &native));
            var lines = new CanvasLineMetrics[checked((int)count)];
            for (var i = 0; i < lines.Length; i++)
            {
                lines[i] = AbiLineMetrics.FromAbi(native[i]);
            }

            return lines;
        }
        finally
        {
            Marshal.FreeCoTaskMem((nint)native);
        }
    }
}
