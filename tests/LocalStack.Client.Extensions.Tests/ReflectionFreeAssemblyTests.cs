#if NET10_0_OR_GREATER
using System.IO;
using System.Linq;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace LocalStack.Client.Extensions.Tests;

public class ReflectionFreeAssemblyTests
{
    private static readonly Dictionary<int, OperandType> OperandTypes = typeof(OpCodes).GetFields().Select(field => (OpCode)field.GetValue(null)!)
        .ToDictionary(opcode => (int)(ushort)opcode.Value, opcode => opcode.OperandType);

    [Fact]
    public void Libraries_Should_Call_Runtime_Reflection_Only_From_RequiresUnreferencedCode_Methods()
    {
        var violations = new List<string>();
        var allowedCoreCalls = new List<string>();
        Scan(typeof(Session).Assembly.Location, violations, allowedCoreCalls);
        Scan(typeof(ServiceCollectionExtensions).Assembly.Location, violations, []);

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
        // The JIT-only fallback exists, so a scanner that finds nothing cannot pass.
        Assert.NotEmpty(allowedCoreCalls);
    }

    private static void Scan(string path, List<string> violations, List<string> allowed)
    {
        using var stream = File.OpenRead(path);
        using var pe = new PEReader(stream);
        var metadata = pe.GetMetadataReader();
        foreach (var handle in metadata.MethodDefinitions)
        {
            var method = metadata.GetMethodDefinition(handle);
            if (method.RelativeVirtualAddress == 0)
            {
                continue;
            }
            var il = pe.GetMethodBody(method.RelativeVirtualAddress).GetILReader();
            while (il.RemainingBytes > 0)
            {
                var first = il.ReadByte();
                var opcode = (ILOpCode)(first == 0xfe ? 0xfe00 | il.ReadByte() : first);
                if (opcode is ILOpCode.Call or ILOpCode.Callvirt or ILOpCode.Newobj or ILOpCode.Ldftn or ILOpCode.Ldvirtftn)
                {
                    var target = Member(metadata, MetadataTokens.EntityHandle(il.ReadInt32()));
                    if (IsBanned(metadata, target.Type, target.Name, target.Signature))
                    {
                        var call = $"{TypeName(metadata, method.GetDeclaringType())}.{metadata.GetString(method.Name)} -> {target.Type}.{target.Name}";
                        (HasRuc(metadata, handle) ? allowed : violations).Add(call);
                    }
                }
                else
                {
                    var size = OperandSize(opcode, ref il);
                    il.Offset += size;
                }
            }
        }
    }

    private static int OperandSize(ILOpCode opcode, ref BlobReader il)
    {
        var operand = OperandTypes[(int)opcode];
        if (operand == OperandType.InlineSwitch)
        {
            return 4 * il.ReadInt32();
        }

        if (operand is OperandType.InlineI8 or OperandType.InlineR)
        {
            return 8;
        }

        if (operand is OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar)
        {
            return 1;
        }

        if (operand == OperandType.InlineVar)
        {
            return 2;
        }

        return operand == OperandType.InlineNone ? 0 : 4;
    }

    private static (string Type, string Name, BlobHandle Signature) Member(MetadataReader metadata, EntityHandle handle)
    {
        if (handle.Kind == HandleKind.MethodSpecification)
        {
            return Member(metadata, metadata.GetMethodSpecification((MethodSpecificationHandle)handle).Method);
        }
        if (handle.Kind == HandleKind.MethodDefinition)
        {
            var method = metadata.GetMethodDefinition((MethodDefinitionHandle)handle);
            return (TypeName(metadata, method.GetDeclaringType()), metadata.GetString(method.Name), method.Signature);
        }
        var member = metadata.GetMemberReference((MemberReferenceHandle)handle);
        return (TypeName(metadata, member.Parent), metadata.GetString(member.Name), member.Signature);
    }

    private static string TypeName(MetadataReader metadata, EntityHandle handle)
    {
        if (handle.Kind == HandleKind.TypeSpecification)
        {
            var signature = metadata.GetBlobReader(metadata.GetTypeSpecification((TypeSpecificationHandle)handle).Signature);
            var code = signature.ReadSignatureTypeCode();
            if (code == SignatureTypeCode.GenericTypeInstance)
            {
                code = signature.ReadSignatureTypeCode();
            }
            return code == SignatureTypeCode.TypeHandle ? TypeName(metadata, signature.ReadTypeHandle()) : string.Empty;
        }
        if (handle.Kind == HandleKind.TypeDefinition)
        {
            var type = metadata.GetTypeDefinition((TypeDefinitionHandle)handle);
            return type.IsNested ? $"{TypeName(metadata, type.GetDeclaringType())}+{metadata.GetString(type.Name)}" :
                $"{metadata.GetString(type.Namespace)}.{metadata.GetString(type.Name)}";
        }
        if (handle.Kind == HandleKind.TypeReference)
        {
            var type = metadata.GetTypeReference((TypeReferenceHandle)handle);
            return type.ResolutionScope.Kind == HandleKind.TypeReference ? $"{TypeName(metadata, type.ResolutionScope)}+{metadata.GetString(type.Name)}" :
                $"{metadata.GetString(type.Namespace)}.{metadata.GetString(type.Name)}";
        }
        return string.Empty;
    }

    private static bool IsBanned(MetadataReader metadata, string type, string name, BlobHandle signature)
    {
        return type switch
        {
            "System.Type" or "System.Reflection.TypeInfo" => name is
                "GetField" or "GetFields" or "GetProperty" or "GetProperties" or "GetConstructor" or "GetConstructors" or
                "GetMethod" or "GetMethods" or "GetMember" or "GetMembers" or "InvokeMember" ||
                (string.Equals(name, "GetType", StringComparison.Ordinal) && HasStringNameParameter(metadata, signature)),
            "System.Reflection.Assembly" => name is "GetType" or "GetTypes" or "GetExportedTypes" or "CreateInstance",
            "System.Reflection.FieldInfo" or "System.Reflection.PropertyInfo" => name is "GetValue" or "SetValue",
            "System.Reflection.MethodBase" or "System.Reflection.ConstructorInfo" => string.Equals(name, "Invoke", StringComparison.Ordinal),
            "System.Activator" => string.Equals(name, "CreateInstance", StringComparison.Ordinal),
            _ => type.StartsWith("System.Reflection.Emit.", StringComparison.Ordinal) ||
                (type.StartsWith("System.Linq.Expressions.Expression", StringComparison.Ordinal) && string.Equals(name, "Compile", StringComparison.Ordinal)),
        };
    }

    private static bool HasStringNameParameter(MetadataReader metadata, BlobHandle signature)
    {
        var reader = metadata.GetBlobReader(signature);
        if (reader.ReadSignatureHeader().IsInstance || reader.ReadCompressedInteger() == 0)
        {
            return false;
        }
        // These GetType overloads return System.Type, encoded as a class type handle.
        return reader.ReadSignatureTypeCode() == SignatureTypeCode.TypeHandle && !reader.ReadTypeHandle().IsNil &&
            reader.ReadSignatureTypeCode() == SignatureTypeCode.String;
    }

    private static bool HasRuc(MetadataReader metadata, MethodDefinitionHandle handle)
    {
        var method = metadata.GetMethodDefinition(handle);
        if (method.GetCustomAttributes().Any(attribute =>
            string.Equals(Member(metadata, metadata.GetCustomAttribute(attribute).Constructor).Type,
                "System.Diagnostics.CodeAnalysis.RequiresUnreferencedCodeAttribute", StringComparison.Ordinal)))
        {
            return true;
        }
        var name = metadata.GetString(method.Name).TrimStart('<');
        var end = name.IndexOf('>', StringComparison.Ordinal);
        if (end < 0)
        {
            return false;
        }
        // Generated lambdas/local functions encode the outer user method in <...>.
        var owner = method.GetDeclaringType();
        while (!owner.IsNil)
        {
            var type = metadata.GetTypeDefinition(owner);
            var matches = type.GetMethods().Where(candidate =>
                string.Equals(metadata.GetString(metadata.GetMethodDefinition(candidate).Name), name[..end], StringComparison.Ordinal)).ToArray();
            if (matches.Length == 1)
            {
                return HasRuc(metadata, matches[0]);
            }
            owner = type.GetDeclaringType();
        }
        return false;
    }
}
#endif
