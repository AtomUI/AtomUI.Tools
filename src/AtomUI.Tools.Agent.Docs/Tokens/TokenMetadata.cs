using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace AtomUI.Tools.Agent.Docs.Tokens;

internal sealed record ManagedMetadata(AssemblyName Name, AssemblyName[] References, List<KeyValuePair<string, string>> Theme,
    string? Configuration, string? FrameworkMoniker, bool ReferenceOnly);

internal static class TokenMetadata
{
    public const string Prefix = "AtomUIAgent.Theme.";
    public const string VersionKey = Prefix + "ContractVersion";
    public const string ProviderKey = Prefix + "TokenSnapshotProvider";
    private const string RuntimeListType = "System.Collections.Generic.IReadOnlyList" + "`1";

    public static ManagedMetadata? TryRead(string path)
    {
        using var stream = File.OpenRead(path);
        using var pe = new PEReader(stream);
        try
        {
            if (!pe.HasMetadata || !pe.GetMetadataReader().IsAssembly)
                return null;
            return Read(pe.GetMetadataReader(), path);
        }
        catch (BadImageFormatException) when (!Path.GetExtension(path).Equals(".dll", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
    }

    public static ManagedMetadata Read(string path) => TryRead(path)
        ?? throw new InvalidDataException($"'{path}' is not a managed runtime assembly.");

    private static ManagedMetadata Read(MetadataReader reader, string path)
    {
        var assembly = reader.GetAssemblyDefinition();
        var theme = new List<KeyValuePair<string, string>>();
        string? configuration = null, framework = null;
        var referenceOnly = false;
        foreach (var handle in assembly.GetCustomAttributes())
        {
            var attribute = reader.GetCustomAttribute(handle);
            if (attribute.Constructor.Kind != HandleKind.MemberReference)
                continue;
            var parent = reader.GetMemberReference((MemberReferenceHandle)attribute.Constructor).Parent;
            if (parent.Kind != HandleKind.TypeReference || !IsPlatformType(reader, (TypeReferenceHandle)parent))
                continue;
            var type = TypeName(reader, parent);
            if (type == "System.Runtime.CompilerServices.ReferenceAssemblyAttribute")
            {
                referenceOnly = true;
                continue;
            }
            if (type is not ("System.Reflection.AssemblyMetadataAttribute" or "System.Reflection.AssemblyConfigurationAttribute" or "System.Runtime.Versioning.TargetFrameworkAttribute"))
                continue;
            var value = reader.GetBlobReader(attribute.Value);
            if (value.ReadUInt16() != 1)
                throw new InvalidDataException($"Invalid '{type}' attribute in '{path}'.");
            var key = value.ReadSerializedString();
            if (type == "System.Reflection.AssemblyConfigurationAttribute")
                configuration = key;
            else if (type == "System.Runtime.Versioning.TargetFrameworkAttribute")
                framework = key;
            else if (key is not null && key.StartsWith(Prefix, StringComparison.Ordinal))
                theme.Add(new(key, value.ReadSerializedString() ?? ""));
        }

        var references = reader.AssemblyReferences.Select(h =>
        {
            var reference = reader.GetAssemblyReference(h);
            var name = new AssemblyName
            {
                Name = reader.GetString(reference.Name), Version = reference.Version,
                CultureName = reference.Culture.IsNil ? "" : reader.GetString(reference.Culture)
            };
            var key = reader.GetBlobBytes(reference.PublicKeyOrToken);
            if ((reference.Flags & AssemblyFlags.PublicKey) != 0)
                name.SetPublicKey(key);
            else
                name.SetPublicKeyToken(key);
            return name;
        }).ToArray();
        return new ManagedMetadata(AssemblyName.GetAssemblyName(path), references, theme, configuration, framework, referenceOnly);
    }

    public static (bool Found, bool Valid) FindMethod(string path, string typeName, string methodName)
    {
        using var stream = File.OpenRead(path);
        using var pe = new PEReader(stream);
        var reader = pe.GetMetadataReader();
        var typeHandle = reader.TypeDefinitions.FirstOrDefault(h => TypeName(reader, h) == typeName);
        if (typeHandle.IsNil)
            return (false, false);

        var type = reader.GetTypeDefinition(typeHandle);
        var methods = type.GetMethods().Select(reader.GetMethodDefinition)
            .Where(m => reader.GetString(m.Name) == methodName).ToArray();
        return (methods.Length > 0, type.GetGenericParameters().Count == 0 && methods.Count(m => Shape(reader, m)) == 1);
    }

    private static bool Shape(MetadataReader reader, MethodDefinition method)
    {
        if ((method.Attributes & MethodAttributes.MemberAccessMask) != MethodAttributes.Public ||
            (method.Attributes & MethodAttributes.Static) == 0)
            return false;
        var signature = reader.GetBlobReader(method.Signature);
        var header = signature.ReadSignatureHeader();
        return !header.IsGeneric && !header.IsInstance && signature.ReadCompressedInteger() == 1 &&
            signature.ReadSignatureTypeCode() == SignatureTypeCode.String &&
            signature.ReadSignatureTypeCode() == SignatureTypeCode.GenericTypeInstance &&
            IsType(ref signature, reader, RuntimeListType) && signature.ReadCompressedInteger() == 1 &&
            IsType(ref signature, reader, "System.Reflection.Assembly") && signature.RemainingBytes == 0;
    }

    private static bool IsType(ref BlobReader signature, MetadataReader reader, string expected)
    {
        if (signature.ReadSignatureTypeCode() != SignatureTypeCode.TypeHandle)
            return false;
        var handle = signature.ReadTypeHandle();
        return handle.Kind == HandleKind.TypeReference && IsPlatformType(reader, (TypeReferenceHandle)handle) &&
            TypeName(reader, handle) == expected;
    }

    private static bool IsPlatformType(MetadataReader reader, TypeReferenceHandle handle)
    {
        var scope = reader.GetTypeReference(handle).ResolutionScope;
        return scope.Kind == HandleKind.AssemblyReference && reader.GetString(reader.GetAssemblyReference((AssemblyReferenceHandle)scope).Name)
            is "System.Runtime" or "System.Runtime.Extensions" or "System.Private.CoreLib" or "netstandard" or "mscorlib";
    }

    private static string TypeName(MetadataReader reader, EntityHandle handle)
    {
        if (handle.Kind == HandleKind.TypeDefinition)
        {
            var definition = reader.GetTypeDefinition((TypeDefinitionHandle)handle);
            var outer = definition.GetDeclaringType();
            return outer.IsNil ? Full(reader.GetString(definition.Namespace), reader.GetString(definition.Name)) :
                TypeName(reader, outer) + "+" + reader.GetString(definition.Name);
        }
        if (handle.Kind == HandleKind.TypeReference)
        {
            var reference = reader.GetTypeReference((TypeReferenceHandle)handle);
            return reference.ResolutionScope.Kind == HandleKind.TypeReference ?
                TypeName(reader, reference.ResolutionScope) + "+" + reader.GetString(reference.Name) :
                Full(reader.GetString(reference.Namespace), reader.GetString(reference.Name));
        }
        return "";
    }

    private static string Full(string ns, string name) => ns.Length == 0 ? name : ns + "." + name;
}
