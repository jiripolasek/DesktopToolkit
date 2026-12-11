// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Text.Json.Serialization;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Trim- and AOT-safe serialization for saved column layouts.</summary>
[JsonSerializable(typeof(ColumnLayout))]
[JsonSerializable(typeof(Dictionary<string, ColumnLayout>))]
public sealed partial class ColumnListJsonContext : JsonSerializerContext;
