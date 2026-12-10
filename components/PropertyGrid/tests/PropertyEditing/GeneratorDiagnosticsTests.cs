// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.PropertyEditing.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace JPSoftworks.DesktopToolkit.PropertyEditing.Tests;

public sealed class GeneratorDiagnosticsTests
{
    [Fact]
    public void StructTargetsProduceOnlyTheClassOnlyAttributeDiagnostic()
    {
        var source = CSharpSyntaxTree.ParseText(
            """
            using JPSoftworks.DesktopToolkit.PropertyEditing;
            [GeneratePropertySheet]
            public partial struct Margin { public int Left { get; set; } }
            [GeneratePropertySheet]
            public partial record struct Offset(int X);
            public partial struct Container
            {
                [GeneratePropertySheet]
                public partial record Settings { public int Width { get; set; } }
            }
            """);
        var platforms = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        var references = platforms.Append(typeof(GeneratePropertySheetAttribute).Assembly.Location)
            .Distinct(StringComparer.OrdinalIgnoreCase).Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create(
            "GeneratorTargets", [source], references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var driver = CSharpGeneratorDriver.Create(new PropertySheetGenerator())
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);

        Assert.Empty(diagnostics);
        Assert.Single(driver.GetRunResult().GeneratedTrees);
        var settings = output.GetTypeByMetadataName("Container+Settings");
        Assert.NotNull(settings);
        Assert.Contains(settings.AllInterfaces, type => type.ToDisplayString() == typeof(IPropertySheetSource).FullName);
        var errors = output.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start).ToArray();
        Assert.Equal(new[] { "CS0592", "CS0592" }, errors.Select(error => error.Id));
        Assert.Equal(new[] { 1, 3 }, errors.Select(error => error.Location.GetLineSpan().StartLinePosition.Line));
        Assert.All(errors, error => Assert.Same(source, error.Location.SourceTree));
    }
}
