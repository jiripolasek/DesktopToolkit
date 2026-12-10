// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.CodeAnalysis;

namespace JPSoftworks.DesktopToolkit.PropertyEditing.Generator;

public sealed partial class PropertySheetGenerator
{
    private const string ConverterAttributeName = "System.ComponentModel.TypeConverterAttribute";

    private static string? ConverterEntry(
        IPropertySymbol property,
        INamedTypeSymbol model,
        Compilation compilation,
        string id,
        string label,
        string access,
        string setter,
        string entry)
    {
        var declared = property.Type;
        var nullable = declared is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T };
        var underlying = nullable ? ((INamedTypeSymbol)declared).TypeArguments[0] : declared;
        var allowsNull = nullable || declared.IsReferenceType && property.NullableAnnotation == NullableAnnotation.Annotated;
        var converterAttribute = Attribute(property, ConverterAttributeName);
        var target = declared;
        if (converterAttribute is null)
        {
            target = underlying;
            for (var type = underlying as INamedTypeSymbol; type is not null; type = type.BaseType)
            {
                converterAttribute = type.GetAttributes()
                    .FirstOrDefault(item => item.AttributeClass?.ToDisplayString() == ConverterAttributeName);
                if (converterAttribute is not null)
                {
                    break;
                }
            }
        }

        string? construction;
        if (converterAttribute is not null)
        {
            construction = ConverterConstruction(converterAttribute, target, model, compilation)
                           ?? "new global::System.ComponentModel.TypeConverter()";
        }
        else
        {
            var frameworkConverter = underlying.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) switch
            {
                "char" => "CharConverter",
                "global::System.Guid" => "GuidConverter",
                "global::System.TimeSpan" => "TimeSpanConverter",
                "global::System.DateTime" => "DateTimeConverter",
                "global::System.DateTimeOffset" when !nullable => "DateTimeOffsetConverter",
                "global::System.DateOnly" => "DateOnlyConverter",
                "global::System.TimeOnly" => "TimeOnlyConverter",
                _ => null
            };
            if (frameworkConverter is null)
            {
                return null;
            }

            construction = $"new global::System.ComponentModel.{frameworkConverter}()";
        }

        var clearable = allowsNull ? ", allowsNull: true" : "";
        if (converterAttribute is not null)
        {
            var valueType = declared.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            return $"{entry}.WithConverter<{valueType}>({construction}{clearable})";
        }

        return $"GridModel.PropertyEntry.Converted({id}, {label}, () => {access}, {setter}, {construction}{clearable})";
    }

    private static string? ConverterConstruction(
        AttributeData attribute,
        ITypeSymbol target,
        INamedTypeSymbol model,
        Compilation compilation)
    {
        if (attribute.ConstructorArguments.Length != 1
            || attribute.ConstructorArguments[0].Value is not INamedTypeSymbol converter
            || converter.IsAbstract
            || converter.IsUnboundGenericType
            || !compilation.IsSymbolAccessibleWithin(converter, model))
        {
            return null;
        }

        for (var outer = converter; outer is not null; outer = outer.ContainingType)
        {
            if (outer.IsFileLocal)
            {
                return null;
            }
        }

        var baseConverter = compilation.GetTypeByMetadataName("System.ComponentModel.TypeConverter");
        var handlesType = false;
        var hasRequiredMembers = false;
        for (var type = converter; type is not null; type = type.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(type, baseConverter))
            {
                handlesType = true;
                break;
            }

            hasRequiredMembers |= type.GetMembers()
                .Any(member => member is IPropertySymbol { IsRequired: true } or IFieldSymbol { IsRequired: true });
        }

        if (!handlesType)
        {
            return null;
        }

        var name = converter.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        var constructors = converter.InstanceConstructors.Where(ctor =>
            compilation.IsSymbolAccessibleWithin(ctor, model)
            && (!hasRequiredMembers
                || ctor.GetAttributes().Any(item =>
                    item.AttributeClass?.ToDisplayString() == "System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute")));
        var systemType = compilation.GetTypeByMetadataName("System.Type");
        if (constructors.Any(ctor =>
                ctor.Parameters.Length == 1
                && ctor.Parameters[0].RefKind == RefKind.None
                && SymbolEqualityComparer.Default.Equals(ctor.Parameters[0].Type, systemType)))
        {
            return $"new {name}(typeof({target.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)}))";
        }

        return constructors.Any(ctor => ctor.Parameters.Length == 0) ? $"new {name}()" : null;
    }
}
