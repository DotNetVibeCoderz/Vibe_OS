using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

// The public types of Buitenzorg.UI and Buitenzorg.App as a list that a coding agent can read or search.
var text = new StringBuilder();
text.Append("# API of Buitenzorg.UI and Buitenzorg.App\n\n");
text.Append("Every public type with its own members; what it inherits is listed at its base type. Made by `src/Common/agent-guide/api`, do not edit.\n");
text.Append("How to use them: the examples in BUITENZORG.MD.\n");
foreach (var name in new[] { "Buitenzorg.UI", "Buitenzorg.App" })
{
    var library = Assembly.Load(name);
    string notes = Path.ChangeExtension(library.Location, ".xml");
    var about = File.Exists(notes) ? XDocument.Load(notes).Descendants("member").ToDictionary(m => m.Attribute("name")!.Value, FirstSentence) : [];
    text.Append("\n## ").Append(name).Append('\n');
    foreach (var t in library.GetExportedTypes().Where(t => !typeof(Delegate).IsAssignableFrom(t)).OrderBy(t => t.Namespace).ThenBy(t => t.Name)) Write(t, about);
}
string file = Path.Combine(Here(), "..", "BZUI.MD");
File.WriteAllText(file, text.ToString());
Console.WriteLine(Path.GetFullPath(file) + ": " + text.Length + " bytes");

void Write(Type t, Dictionary<string, string> about)
{
    string kind = t.IsEnum ? "enum" : t.IsInterface ? "interface" : t.IsValueType ? "struct" : t is { IsAbstract: true, IsSealed: true } ? "static class" : t.IsAbstract ? "abstract class" : "class";
    text.Append("\n### ").Append(kind).Append(' ').Append(t.Namespace == "Buitenzorg.UI" ? "" : t.Namespace + ".").Append(Name(t));
    if (!t.IsEnum && !t.IsValueType && t.BaseType is { } b && b != typeof(object)) text.Append(" : ").Append(Name(b));
    text.Append('\n');
    if (about.TryGetValue("T:" + t.FullName!.Replace('+', '.'), out var said) && said.Length > 0) text.Append(said).Append('\n');
    if (t.IsEnum) { text.Append(string.Join(", ", Enum.GetNames(t))).Append('\n'); return; }
    const BindingFlags Own = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
    bool Seen(MethodBase? m) => m is { IsPublic: true } || m is { IsFamily: true } or { IsFamilyOrAssembly: true } && !t.IsSealed;
    var lines = new List<string>();
    if (!t.IsAbstract) foreach (var c in t.GetConstructors(Own)) if (Seen(c) && c.GetParameters().Length > 0) lines.Add("new " + Name(t) + Parameters(c));
    foreach (var f in t.GetFields(Own))
        if (f.IsPublic && !f.Name.Contains('<')) lines.Add((f.IsLiteral ? "const " : f.IsStatic ? "static " : "") + Name(f.FieldType) + " " + f.Name);
    foreach (var p in t.GetProperties(Own))
    {
        var get = Seen(p.GetMethod); var set = Seen(p.SetMethod);
        if (!get && !set) continue;
        var any = (p.GetMethod ?? p.SetMethod)!;
        string at = p.GetIndexParameters() is { Length: > 0 } i ? "this[" + string.Join(", ", i.Select(x => Name(x.ParameterType) + " " + x.Name)) + "]" : p.Name;
        lines.Add((any.IsPublic ? "" : "protected ") + (any.IsStatic ? "static " : "") + Name(p.PropertyType) + " " + at + (set ? get ? " { get; set; }" : " { set; }" : " { get; }"));
    }
    foreach (var e in t.GetEvents(Own)) if (Seen(e.AddMethod)) lines.Add("event " + Name(e.EventHandlerType!) + " " + e.Name);
    foreach (var m in t.GetMethods(Own))
        if (Seen(m) && !m.IsSpecialName && m.Name is not ("Equals" or "GetHashCode" or "ToString" or "Deconstruct" or "PrintMembers" or "<Clone>$") && m.GetCustomAttribute<CompilerGeneratedAttribute>() == null)
            lines.Add((m.IsPublic ? "" : "protected ") + (m.IsStatic ? "static " : m.GetBaseDefinition() != m ? "override " : m.IsVirtual && !m.IsFinal && !t.IsInterface ? "virtual " : "") + Name(m.ReturnType) + " " + m.Name + (m.IsGenericMethod ? "<" + string.Join(", ", m.GetGenericArguments().Select(Name)) + ">" : "") + Parameters(m));
    foreach (var l in lines) text.Append("- ").Append(l).Append('\n');
}

static string Parameters(MethodBase m) => "(" + string.Join(", ", m.GetParameters().Select(p => (p.IsOut ? "out " : p.ParameterType.IsByRef ? "ref " : p.GetCustomAttribute<ParamArrayAttribute>() != null ? "params " : "") + Name(p.ParameterType) + " " + p.Name + (p.HasDefaultValue ? " = " + Value(p.DefaultValue) : ""))) + ")";

static string Value(object? v) => v switch { null => "default", string s => "\"" + s + "\"", bool b => b ? "true" : "false", Enum e => e.ToString(), IFormattable f => f.ToString(null, System.Globalization.CultureInfo.InvariantCulture), _ => v.ToString()! };

static string Name(Type t)
{
    if (t.IsByRef) return Name(t.GetElementType()!);
    if (t.IsArray) return Name(t.GetElementType()!) + "[]";
    if (Nullable.GetUnderlyingType(t) is { } n) return Name(n) + "?";
    if (t.IsGenericParameter) return t.Name;
    string plain = Type.GetTypeCode(t) switch
    {
        _ when t.IsEnum => t.Name, TypeCode.Int32 => "int", TypeCode.UInt32 => "uint", TypeCode.Int64 => "long", TypeCode.UInt64 => "ulong", TypeCode.Byte => "byte", TypeCode.Int16 => "short", TypeCode.UInt16 => "ushort",
        TypeCode.Boolean => "bool", TypeCode.String => "string", TypeCode.Double => "double", TypeCode.Single => "float", TypeCode.Char => "char", TypeCode.Decimal => "decimal", _ => t == typeof(void) ? "void" : t == typeof(object) ? "object" : t.Name,
    };
    if (t.IsNested) plain = Name(t.DeclaringType!) + "." + plain;
    return t.IsGenericType ? plain.Split('`')[0] + "<" + string.Join(", ", t.GetGenericArguments().Select(Name)) + ">" : plain;
}

static string FirstSentence(XElement member)
{
    var s = member.Element("summary");
    if (s == null) return "";
    foreach (var r in s.Descendants().Where(d => d.Attribute("cref") != null).ToList()) r.ReplaceWith(r.Attribute("cref")!.Value.Split('.').Last());
    string all = Regex.Replace(s.Value, @"\s+", " ").Trim();
    var end = Regex.Match(all, @"[.:;](\s|$)");
    return end.Success ? all[..end.Index] + "." : all;
}

static string Here([CallerFilePath] string file = "") => Path.GetDirectoryName(file)!;
