// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Xml.Linq;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

internal sealed class PublicApiMetadata(MetadataReader metadata) : ISignatureTypeProvider<string, object?>
{
    private string? _checkedSignature;

    public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind)
    {
        var type = reader.GetTypeReference(handle);
        var scope = type.ResolutionScope;
        var name = reader.GetString(type.Name);
        if (scope.Kind == HandleKind.TypeReference)
        {
            return this.TypeName(scope) + "." + name;
        }

        name = Qualify(reader.GetString(type.Namespace), name);
        if (this._checkedSignature is not null
            && scope.Kind == HandleKind.AssemblyReference
            && reader.GetString(reader.GetAssemblyReference((AssemblyReferenceHandle)scope).Name) is "Markdig" or "HtmlAgilityPack"
                or "YamlDotNet" or "CSharpMath" or "CSharpMath.Rendering" or "CSharpMath.Editor")
        {
            throw new InvalidOperationException($"{this._checkedSignature} exposes {name}.");
        }

        return name;
    }

    public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind)
    {
        var type = reader.GetTypeDefinition(handle);
        var name = reader.GetString(type.Name);
        return type.IsNested ? this.TypeName(type.GetDeclaringType()) + "." + name : Qualify(reader.GetString(type.Namespace), name);
    }

    public string GetTypeFromSpecification(MetadataReader reader, object? context, TypeSpecificationHandle handle, byte rawTypeKind)
    {
        return reader.GetTypeSpecification(handle).DecodeSignature(this, context);
    }

    public string GetGenericInstantiation(string type, ImmutableArray<string> arguments)
    {
        var parts = type.Split('.');
        var offset = 0;
        for (var i = 0; i < parts.Length; i++)
        {
            var arity = parts[i].LastIndexOf('`');
            if (arity < 0)
            {
                continue;
            }

            var count = int.Parse(parts[i].AsSpan(arity + 1), System.Globalization.CultureInfo.InvariantCulture);
            parts[i] = parts[i][..arity] + "{" + string.Join(",", arguments.AsSpan(offset, count).ToArray()) + "}";
            offset += count;
        }

        return string.Join(".", parts);
    }

    public string GetPrimitiveType(PrimitiveTypeCode code)
    {
        return "System." + code;
    }

    public string GetGenericMethodParameter(object? context, int index)
    {
        return "``" + index;
    }

    public string GetGenericTypeParameter(object? context, int index)
    {
        return "`" + index;
    }

    public string GetSZArrayType(string element)
    {
        return element + "[]";
    }

    public string GetArrayType(string element, ArrayShape shape)
    {
        return element + "[" + string.Join(",", Enumerable.Repeat("0:", shape.Rank)) + "]";
    }

    public string GetByReferenceType(string element)
    {
        return element + "@";
    }

    public string GetPointerType(string element)
    {
        return element + "*";
    }

    public string GetModifiedType(string modifier, string type, bool isRequired)
    {
        return type;
    }

    public string GetPinnedType(string element)
    {
        return element;
    }

    public string GetFunctionPointerType(MethodSignature<string> signature)
    {
        return "";
    }

    internal void VerifyXml(string xmlPath)
    {
        var documented = XDocument.Load(xmlPath).Descendants("member")
            .Where(m => m.Element("inheritdoc") is not null || !string.IsNullOrWhiteSpace(m.Element("summary")?.Value))
            .Select(m => (string?)m.Attribute("name")).ToHashSet(StringComparer.Ordinal);

        foreach (var handle in metadata.TypeDefinitions.Where(this.IsVisible))
        {
            var type = metadata.GetTypeDefinition(handle);
            var name = this.TypeName(handle);
            Require("T:" + name);
            foreach (var fieldHandle in type.GetFields())
            {
                var field = metadata.GetFieldDefinition(fieldHandle);
                if (VisibleField(field.Attributes) && !field.Attributes.HasFlag(FieldAttributes.SpecialName))
                {
                    Require("F:" + name + "." + metadata.GetString(field.Name));
                }
            }

            foreach (var propertyHandle in type.GetProperties())
            {
                var property = metadata.GetPropertyDefinition(propertyHandle);
                var accessors = property.GetAccessors();
                if (!this.VisibleMethod(accessors.Getter) && !this.VisibleMethod(accessors.Setter))
                {
                    continue;
                }

                var id = "P:" + name + "." + metadata.GetString(property.Name);
                var parameters = property.DecodeSignature(this, null).ParameterTypes;
                Require(parameters.IsEmpty ? id : id + "(" + string.Join(",", parameters) + ")");
            }

            foreach (var eventHandle in type.GetEvents())
            {
                var item = metadata.GetEventDefinition(eventHandle);
                var accessors = item.GetAccessors();
                if (this.VisibleMethod(accessors.Adder) || this.VisibleMethod(accessors.Remover))
                {
                    Require("E:" + name + "." + metadata.GetString(item.Name));
                }
            }
        }

        void Require(string id)
        {
            if (!documented.Contains(id))
            {
                throw new InvalidOperationException($"Missing XML documentation for {id}.");
            }
        }
    }

    internal void VerifyParserBoundary()
    {
        foreach (var handle in metadata.TypeDefinitions.Where(this.IsVisible))
        {
            var type = metadata.GetTypeDefinition(handle);
            var name = this.TypeName(handle);
            this._checkedSignature = name;
            if (!type.BaseType.IsNil)
            {
                this.TypeName(type.BaseType);
            }

            foreach (var implementation in type.GetInterfaceImplementations())
            {
                this.TypeName(metadata.GetInterfaceImplementation(implementation).Interface);
            }

            this.CheckConstraints(type.GetGenericParameters());
            foreach (var fieldHandle in type.GetFields())
            {
                var field = metadata.GetFieldDefinition(fieldHandle);
                if (!VisibleField(field.Attributes))
                {
                    continue;
                }

                this._checkedSignature = name + "." + metadata.GetString(field.Name);
                field.DecodeSignature(this, null);
            }

            foreach (var methodHandle in type.GetMethods().Where(this.VisibleMethod))
            {
                var method = metadata.GetMethodDefinition(methodHandle);
                this._checkedSignature = name + "." + metadata.GetString(method.Name);
                method.DecodeSignature(this, null);
                this.CheckConstraints(method.GetGenericParameters());
            }
        }
    }

    private void CheckConstraints(GenericParameterHandleCollection parameters)
    {
        foreach (var parameter in parameters)
        {
            foreach (var constraint in metadata.GetGenericParameter(parameter).GetConstraints())
            {
                this.TypeName(metadata.GetGenericParameterConstraint(constraint).Type);
            }
        }
    }

    private bool IsVisible(TypeDefinitionHandle handle)
    {
        var type = metadata.GetTypeDefinition(handle);
        return (type.Attributes & TypeAttributes.VisibilityMask) switch
        {
            TypeAttributes.Public => true,
            TypeAttributes.NestedPublic or TypeAttributes.NestedFamily or TypeAttributes.NestedFamORAssem => this.IsVisible(
                type.GetDeclaringType()),
            _ => false,
        };
    }

    private bool VisibleMethod(MethodDefinitionHandle handle)
    {
        return !handle.IsNil
               && (metadata.GetMethodDefinition(handle).Attributes & MethodAttributes.MemberAccessMask) is MethodAttributes.Public
               or MethodAttributes.Family or MethodAttributes.FamORAssem;
    }

    private static bool VisibleField(FieldAttributes attributes)
    {
        return (attributes & FieldAttributes.FieldAccessMask) is FieldAttributes.Public or FieldAttributes.Family
            or FieldAttributes.FamORAssem;
    }

    private string TypeName(EntityHandle handle)
    {
        return handle.Kind switch
        {
            HandleKind.TypeDefinition => this.GetTypeFromDefinition(metadata, (TypeDefinitionHandle)handle, 0),
            HandleKind.TypeReference => this.GetTypeFromReference(metadata, (TypeReferenceHandle)handle, 0),
            HandleKind.TypeSpecification => this.GetTypeFromSpecification(metadata, null, (TypeSpecificationHandle)handle, 0),
            _ => throw new BadImageFormatException($"Unexpected type handle {handle.Kind}."),
        };
    }

    private static string Qualify(string ns, string name)
    {
        return ns.Length == 0 ? name : ns + "." + name;
    }
}
