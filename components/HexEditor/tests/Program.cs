// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Controls.HexEditorTests;

var passed = 0;
var failed = 0;
HexEditorTests.Run((condition, message) =>
{
    if (condition)
    {
        passed++;
    }
    else
    {
        failed++;
        Console.Error.WriteLine(message);
    }
});
Console.WriteLine($"Passed: {passed}, Failed: {failed}, Skipped: 0");
return failed == 0 ? 0 : 1;
