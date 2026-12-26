using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Tests.Architecture;

/// <summary>
/// Finds, in compiled types, the functions that save data and the calls that write files (ADR-0527).
/// A finding is one line of text, naming the method with its parameter types:
/// <list type="bullet">
/// <item><c>save</c> for a method named Save, Write, Serialize or ToJson that takes or returns a JSON token;</item>
/// <item><c>fills</c> for any other method that puts something into a JSON token (indexer, Add, new JProperty);</item>
/// <item><c>write ... -> Api</c> for a call that writes on disk;</item>
/// <item><c>read ... -> Api</c> for a FileStream, File.Open or File.OpenHandle whose constant access is read only.</item>
/// </list>
/// Code the compiler generates (lambdas, local functions, state machines) counts for the method that holds it.
/// </summary>
internal static class RuntimeWriteScanner
{
    private const BindingFlags Declared = BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static
                                          | BindingFlags.Public | BindingFlags.NonPublic;

    private static readonly string[] SavePrefixes = ["Save", "Write", "Serialize", "ToJson"];

    private static readonly Dictionary<short, OpCode> OpCodesByValue = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(field => (OpCode)field.GetValue(null)!)
        .ToDictionary(opCode => opCode.Value);

    public static SortedSet<string> Scan(IEnumerable<Type> types)
    {
        var methods = types
            .SelectMany(type => type.GetMethods(Declared).Cast<MethodBase>().Concat(type.GetConstructors(Declared)))
            .ToList();
        var holders = Holders(methods);

        var saves = new HashSet<string>();
        var fills = new HashSet<string>();
        var findings = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var method in methods)
        {
            var holder = holders.TryGetValue(method.MetadataToken, out var found) ? found : Describe(method);
            if (IsSaveFunction(method))
            {
                saves.Add(holder);
                findings.Add($"save {holder}");
            }

            var constants = new List<int?>();
            foreach (var (opCode, operand, il) in Instructions(method))
            {
                if (opCode.OperandType == OperandType.InlineMethod)
                {
                    var called = Resolve(method, BitConverter.ToInt32(il, operand));
                    if (FillsToken(called))
                    {
                        fills.Add(holder);
                    }

                    var api = FileWriteApi(called);
                    if (api != null)
                    {
                        findings.Add($"{(IsReadOnlyOpen(called, constants) ? "read" : "write")} {holder} -> {api}");
                    }
                }

                // A conversion keeps the value on the stack: it is not a new argument.
                if (!opCode.Name!.StartsWith("conv.", StringComparison.Ordinal))
                {
                    constants.Add(Constant(opCode, il, operand));
                }
            }
        }

        // A save function is already listed as one.
        findings.UnionWith(fills.Except(saves).Select(holder => $"fills {holder}"));
        return findings;
    }

    /// <summary>For each generated method, the description of the written method whose code holds it.</summary>
    private static Dictionary<int, string> Holders(List<MethodBase> methods)
    {
        var holders = new Dictionary<int, string>();
        foreach (var method in methods.Where(method => !IsGenerated(method)))
        {
            var holder = Describe(method);
            var pending = new Stack<MethodBase>();
            pending.Push(method);
            while (pending.Count > 0)
            {
                var current = pending.Pop();
                foreach (var target in References(current))
                {
                    if (IsGenerated(target) && holders.TryAdd(target.MetadataToken, holder))
                    {
                        pending.Push(target);
                    }
                }
            }
        }

        return holders;
    }

    // The methods an async method, an iterator, a lambda or a local function reaches.
    private static IEnumerable<MethodBase> References(MethodBase method)
    {
        foreach (var attribute in method.GetCustomAttributes<StateMachineAttribute>())
        {
            foreach (var member in attribute.StateMachineType.GetMethods(Declared))
            {
                yield return member;
            }
        }

        foreach (var (opCode, operand, il) in Instructions(method))
        {
            if (opCode.OperandType != OperandType.InlineMethod)
            {
                continue;
            }

            var target = Resolve(method, BitConverter.ToInt32(il, operand));
            if (target.DeclaringType!.Assembly != method.DeclaringType!.Assembly)
            {
                continue;
            }

            yield return target;
        }
    }

    private static bool IsGenerated(MethodBase method)
    {
        if (method.Name.StartsWith('<'))
        {
            return true;
        }

        for (var type = method.DeclaringType; type != null; type = type.DeclaringType)
        {
            if (type.Name.StartsWith('<'))
            {
                return true;
            }
        }

        return false;
    }

    private static string Describe(MethodBase method)
    {
        var generics = method.IsGenericMethod
            ? $"<{string.Join(", ", method.GetGenericArguments().Select(TypeName))}>"
            : string.Empty;
        var parameters = string.Join(", ", method.GetParameters().Select(parameter => TypeName(parameter.ParameterType)));
        return $"{method.DeclaringType!.FullName}.{method.Name}{generics}({parameters})";
    }

    private static string TypeName(Type type)
    {
        if (type.IsByRef)
        {
            return "ref " + TypeName(type.GetElementType()!);
        }

        if (type.IsArray)
        {
            return TypeName(type.GetElementType()!) + "[]";
        }

        var tick = type.Name.IndexOf('`');
        return tick < 0 ? type.Name : $"{type.Name[..tick]}<{string.Join(", ", type.GetGenericArguments().Select(TypeName))}>";
    }

    private static bool IsSaveFunction(MethodBase method)
    {
        var name = method.Name;
        if (name.StartsWith('<'))
        {
            // A local function keeps its name after "g__"; a lambda has none.
            var local = Regex.Match(name, @"g__(\w+)\|");
            if (!local.Success)
            {
                return false;
            }

            name = local.Groups[1].Value;
        }

        if (!SavePrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)))
        {
            return false;
        }

        var types = method.GetParameters().Select(parameter => parameter.ParameterType);
        if (method is MethodInfo info)
        {
            types = types.Append(info.ReturnType);
        }

        return types.Any(type => typeof(JToken).IsAssignableFrom(type.IsByRef ? type.GetElementType() : type));
    }

    private static bool FillsToken(MethodBase called)
        => called.IsConstructor
            ? called.DeclaringType == typeof(JProperty)
            : called.Name is "set_Item" or "Add" && typeof(JToken).IsAssignableFrom(called.DeclaringType);

    private static MethodBase Resolve(MethodBase method, int token)
        => method.Module.ResolveMethod(token,
            method.DeclaringType!.IsGenericType ? method.DeclaringType.GetGenericArguments() : null,
            method.IsGenericMethod ? method.GetGenericArguments() : null)!;

    private static IEnumerable<(OpCode OpCode, int Operand, byte[] Il)> Instructions(MethodBase method)
    {
        var il = method.GetMethodBody()?.GetILAsByteArray();
        if (il == null)
        {
            yield break;
        }

        for (var offset = 0; offset < il.Length;)
        {
            short value = il[offset++];
            if (value == 0xFE)
            {
                value = (short)(0xFE00 | il[offset++]);
            }

            var opCode = OpCodesByValue[value];
            var operand = offset;
            offset += OperandSize(opCode, il, offset);
            yield return (opCode, operand, il);
        }
    }

    private static int? Constant(OpCode opCode, byte[] il, int operand)
    {
        if (opCode.Value >= OpCodes.Ldc_I4_0.Value && opCode.Value <= OpCodes.Ldc_I4_8.Value)
        {
            return opCode.Value - OpCodes.Ldc_I4_0.Value;
        }

        if (opCode == OpCodes.Ldc_I4_S)
        {
            return (sbyte)il[operand];
        }

        return opCode == OpCodes.Ldc_I4 ? BitConverter.ToInt32(il, operand) : null;
    }

    private static int OperandSize(OpCode opCode, byte[] il, int offset) => opCode.OperandType switch
    {
        OperandType.InlineNone => 0,
        OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
        OperandType.InlineVar => 2,
        OperandType.InlineI8 or OperandType.InlineR => 8,
        OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(il, offset),
        _ => 4,
    };

    private static string? FileWriteApi(MethodBase called)
    {
        var type = called.DeclaringType;
        var name = called.Name;
        bool isWrite;
        if (type == typeof(File) || type == typeof(FileInfo))
        {
            isWrite = name.StartsWith("Write", StringComparison.Ordinal) || name.StartsWith("Append", StringComparison.Ordinal)
                      || name.StartsWith("Create", StringComparison.Ordinal) || name.StartsWith("Copy", StringComparison.Ordinal)
                      || name.StartsWith("Move", StringComparison.Ordinal)
                      || name is "Open" or "OpenWrite" or "OpenHandle" or "Replace" or "Delete";
        }
        else if (type == typeof(Directory) || type == typeof(DirectoryInfo))
        {
            isWrite = name.StartsWith("Create", StringComparison.Ordinal) || name is "Delete" or "Move" or "MoveTo";
        }
        else if (type == typeof(StreamWriter) || type == typeof(FileStream))
        {
            isWrite = called.IsConstructor;
        }
        else if (type?.FullName is "System.Xml.XmlWriter" or "System.Xml.XmlDocument" or "System.Xml.Linq.XDocument"
                     or "System.Xml.Linq.XElement")
        {
            // The overloads that take a file name.
            isWrite = name is "Create" or "Save" && called.GetParameters().FirstOrDefault()?.ParameterType == typeof(string);
        }
        else
        {
            isWrite = type?.FullName == "System.IO.Compression.ZipFile";
        }

        if (!isWrite)
        {
            return null;
        }

        return called.IsConstructor ? $"new {type!.Name}" : $"{type!.Name}.{name}";
    }

    // FileStream, File.Open and File.OpenHandle(path, mode, access, ...) with a constant FileAccess.Read.
    private static bool IsReadOnlyOpen(MethodBase called, List<int?> constants)
    {
        if (called.DeclaringType != typeof(FileStream) && !(called.DeclaringType == typeof(File) && called.Name is "Open" or "OpenHandle"))
        {
            return false;
        }

        var parameters = called.GetParameters();
        var access = Array.FindIndex(parameters, parameter => parameter.ParameterType == typeof(FileAccess));
        if (access < 0)
        {
            return false;
        }

        var position = constants.Count - (parameters.Length - access);
        return position >= 0 && constants[position] == (int)FileAccess.Read;
    }
}
