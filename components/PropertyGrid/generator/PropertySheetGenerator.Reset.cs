// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace JPSoftworks.DesktopToolkit.PropertyEditing.Generator;

public sealed partial class PropertySheetGenerator
{
    private static void AppendResetBehavior(StringBuilder source, IPropertySymbol property, INamedTypeSymbol model, Compilation compilation)
    {
        if (Argument(property, "System.ComponentModel.DefaultValueAttribute") is { } value)
        {
            var cast = value.IsNull
                ? "null"
                : $"({property.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)})({value.ToCSharpString()})";
            source.AppendLine($"                entry.WithDefaultValue({cast});");
            return;
        }

        var reset = Convention("Reset" + property.Name, SpecialType.System_Void);
        var shouldSerialize = Convention("ShouldSerialize" + property.Name, SpecialType.System_Boolean);
        if (reset is not null)
        {
            source.AppendLine($"                entry.WithReset({reset});");
        }

        if (shouldSerialize is not null)
        {
            source.AppendLine($"                entry.WithShouldSerialize({shouldSerialize});");
        }

        string? Convention(string name, SpecialType resultType)
        {
            for (var type = model; type is not null; type = type.BaseType)
            {
                IMethodSymbol? candidate = null;
                foreach (var member in type.GetMembers(name))
                {
                    if (!compilation.IsSymbolAccessibleWithin(member, model, model))
                    {
                        continue;
                    }

                    if (member is not IMethodSymbol method)
                    {
                        return null;
                    }

                    if (method.Arity != 0 || !method.Parameters.IsEmpty)
                    {
                        continue;
                    }

                    if (candidate is not null)
                    {
                        return null;
                    }

                    candidate = method;
                }

                if (candidate is not null)
                {
                    return CanBind(candidate, resultType) ? $"this.@{name}" : null;
                }
            }

            return null;
        }
    }

    private static bool CanBind(IMethodSymbol method, SpecialType resultType)
    {
        if (method.MethodKind != MethodKind.Ordinary
            || method.IsStatic
            || method.IsAsync
            || method.IsVararg
            || method.IsConditional
            || method.RefKind != RefKind.None
            || method.ReturnType.SpecialType != resultType
            || method.IsPartialDefinition && method.PartialImplementationPart is null)
        {
            return false;
        }

        return !method.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() switch
        {
            "System.Runtime.CompilerServices.AsyncStateMachineAttribute" => true,
            "System.ObsoleteAttribute" => attribute.ConstructorArguments.Length == 2 && attribute.ConstructorArguments[1].Value is true,
            _ => false
        });
    }
}
