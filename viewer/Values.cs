using System.Xml.Linq;
using static Viewer.Table;

namespace Viewer;

record Operand(string Text, string? Note = null, bool Unknown = false)
{
    public static Operand Missing(string reason) => new(reason, Unknown: true);
}

enum LineKind { Assignment, Declaration, Duration, Comparison, Option, Argument, Return, Diagnostic, Message, Code }

record ValueLine(LineKind Kind, Operand? Target, Operand Value, string? Unit = null,
                 string? Caption = null, string? Operator = null)
{
    public bool Incomplete => Target?.Unknown == true || Value.Unknown;
}

record ValueSummary(string Label, List<ValueLine> Lines, bool Incomplete, bool External = false,
                    XElement? Definition = null, string? ExportFile = null, string? Review = null);

static partial class Values
{
    static XElement? One(XElement? parent, string tag) =>
        parent?.Elements(Ns+tag).Take(2).ToArray() is [var child] ? child : null;

    internal static string? Field(XElement? parent, string tag) =>
        One(parent, tag) is { HasElements: false } field && field.Value.Trim() is { Length: > 0 } text ? text : null;

    static bool Only(XElement e, params string[] tags) =>
        e.Elements().All(c => c.Name.Namespace == Ns && tags.Contains(c.Name.LocalName));

    // Built once on the first miss. This index explains misses, never establishes a binding.
    sealed record DeclaredNames(HashSet<string> Exact, HashSet<string> IgnoreCase);

    static string MissingNameHint(XElement node, string name)
    {
        var root = node.Ancestors().Last();
        if (root.Annotation<DeclaredNames>() is not { } names)
        {
            var exact = root.Descendants()
                .Where(e => e.Name == Ns+"parameter_definition" || e.Name == Ns+"variable_definition")
                .Select(e => Field(e, "name")).OfType<string>().ToHashSet(StringComparer.Ordinal);
            names = new(exact, new(exact, StringComparer.OrdinalIgnoreCase));
            root.AddAnnotation(names);
        }
        if (names.Exact.Contains(name)) return " · declaration outside visible scope";
        return names.IgnoreCase.Contains(name) ? " · similar spelling with different case" : "";
    }

    // A declaration is evidence of a name in scope, never of its current value.
    static Operand Reference(XElement node, string name, bool symbol = false)
    {
        var text = (symbol ? "Symbol $" : "$") + name;
        var dot = name.IndexOf('.');
        var root = dot > 0 ? name[..dot] : name;
        foreach (var owner in node.Ancestors())
        {
            if ((owner.Name == Ns+"for" || owner.Name == Ns+"foreach") && Field(owner, "loopvar") == root)
            {
                if (root == name) return new(text, "loop variable");
                // Only a structured list supplies members. A nearer scalar loop shadows an outer one.
                if (owner.Name == Ns+"foreach" && Field(owner, "listparameter") is string list &&
                    StructuredList(list) is string source && IsMember(name[(dot+1)..]))
                    return new(text, $"loop member of {source} · field unverified");
                return new(text, "unresolved loop member", true);
            }
            // A later local declaration cannot hide an outer binding yet.
            bool Matches(XElement d) => Field(d, "name") is string n && (n == name || n == root);
            var locals = owner.Elements(Ns+"variables").Elements(Ns+"variable_definition")
                .Where(d => Matches(d) && XNode.CompareDocumentOrder(d, node) < 0 && !node.Ancestors().Contains(d));
            var parameters = owner.Elements(Ns+"parameters").Elements(Ns+"parameter_definition")
                .Where(Matches);
            var definitions = locals.Concat(parameters).Take(2).ToArray();
            if (definitions.Length == 0) continue;
            if (definitions.Length > 1) return new(text, "ambiguous declaration", true);
            if (Field(definitions[0], "name") != name) break;
            var scope = Sections.GetValueOrDefault(owner.Name.LocalName, owner.Name.LocalName);
            return new(text, "declared in " + scope);
        }
        var reason = symbol ? "unresolved symbol" : "unresolved variable";
        return new(text, reason + MissingNameHint(node, name), true);
    }

    static bool IsMember(string name) => name.Length > 0 && !char.IsDigit(name[0]) &&
        name.All(c => char.IsLetterOrDigit(c) || c == '_');

    static string? StructuredList(string raw) =>
        raw.TrimEnd('|').Split('|') is ["ChParStList_BEGIN_OF_OBJECT", _, var list, "END_OF_OBJECT_ChParStList"]
        && list.Length > 0 ? list : null;

    static Operand PathLabel(string raw, XElement? context = null)
    {
        var parts = raw.TrimEnd('|').Split('|');
        if (context != null && parts is ["$SymbolRef", var marker, var reference] &&
            marker.Length > 0 && marker.All(char.IsAsciiDigit) && reference.Length > 0)
            return Reference(context, reference, symbol: true);
        if (parts[0] == "ChParStList_BEGIN_OF_OBJECT" && StructuredList(raw) is string list)
            return new(list, "structured list");
        if (parts is ["ChParScalar_BEGIN_OF_OBJECT", _, var scalar, "END_OF_OBJECT_ChParScalar"] && scalar.Length > 0)
            return new(scalar, "scalar parameter");
        if (parts is ["VarProp_BEGIN_OF_OBJECT", _, var property, "END_OF_OBJECT_VarProp"] && property.Length > 0)
            return new(property, "variant property");
        if (parts is ["EnvVar_BEGIN_OF_OBJECT", _, var network, var env, "END_OF_OBJECT_EnvVar"]
            && network.Length > 0 && env.Length > 0)
            return new($"EnvVar {network}::{env}");
        if (parts is ["ChParList_BEGIN_OF_OBJECT", _, var memberName, "END_OF_OBJECT_ChParList"] && memberName.Length > 0)
            return new(memberName, "list member");
        // Keep numeric path segments. Some identify indexed variables.
        if (parts is ["SysVar_BEGIN_OF_OBJECT", _, var group, var path, var member, _, "END_OF_OBJECT_SysVar"]
            && group.Length > 0 && member.Length > 0)
            return new("SysVar " + string.Join("::", new[]{group, path, member}.Where(x => x.Length > 0)));
        if (parts is ["SysVar_BEGIN_OF_OBJECT", _, var space, var variable, "END_OF_OBJECT_SysVar"]
            && space.Length > 0 && variable.Length > 0)
            return new($"SysVar {space}::{variable}");
        if (parts is ["DBSignal_BEGIN_OF_OBJECT", _, var bus, var signal, "END_OF_OBJECT_DBSignal"]
            && bus.Length > 0 && signal.Length > 0)
            return new($"Signal {bus}::{signal}");
        if (parts.Length == 23 && parts[0] == "DBSignal_BEGIN_OF_OBJECT" &&
            parts[2] == "NodeOrFrameData_BEGIN_OF_OBJECT" && parts[9] == "END_OF_OBJECT_NodeOrFrameData" &&
            parts[10] == "FrameData_BEGIN_OF_OBJECT" && parts[19] == "END_OF_OBJECT_FrameData" &&
            parts[22] is "END_OF_OBJECT_" or "END_OF_OBJECT_DBSignal" &&
            parts[18].Length > 0 && parts[20].Length > 0)
            return new($"Signal {parts[18]}.{parts[20]}", "short path");
        return new(raw, "unrecognized object path", true);
    }

    static Operand Read(XElement? container, bool sink = false)
    {
        if (container == null || container.Elements().Take(2).ToArray() is not [var node])
            return Operand.Missing("Missing or multiple operands");
        if (!sink && node.Name == Ns+"value") return Read(node);
        return Leaf(node, sink);
    }

    static Operand Leaf(XElement node, bool sink = false)
    {
        if (node.Name.Namespace != Ns)
            return Operand.Missing("Unsupported " + node.Name);
        if (!sink && node.Name == Ns+"expression" && Only(node, "const") &&
            One(node, "const") is { HasElements: false } expression && !string.IsNullOrWhiteSpace(expression.Value))
            return new(expression.Value, "expression · not evaluated");
        if (node.HasElements) return Operand.Missing("Unsupported " + node.Name.LocalName);
        var text = node.Value.Trim();
        if (text.Length == 0) return Operand.Missing("Empty " + node.Name.LocalName);
        return node.Name.LocalName switch {
            "const" when !sink => new(node.Value),
            "valuetable_entry" when !sink => new(text, "value table"),
            "dbobject" => PathLabel(text, node),
            "variable" => Reference(node, text),
            _ => Operand.Missing("Unsupported " + node.Name.LocalName)
        };
    }

    static ValueLine Assignment(XElement a) =>
        new(LineKind.Assignment, Read(One(a, "sink"), true), Read(One(a, "source")));

    static Operand TypedValue(XElement? container, string? type)
    {
        // An explicit string literal can be empty. An empty value wrapper has no operand.
        if (string.Equals(type, "string", StringComparison.OrdinalIgnoreCase) &&
            container?.Elements().ToArray() is [var literal] && literal.Name == Ns+"const" &&
            !literal.HasElements && literal.Value.Length == 0)
            return new("\"\"", "empty string");
        return Read(container);
    }

    static ValueLine Declaration(XElement d)
    {
        var name = Field(d, "name");
        var type = Field(d, "type");
        var target = name == null ? Operand.Missing("Missing name") :
            new Operand("$"+name, type ?? "missing type", type == null);
        return new(LineKind.Declaration, target, TypedValue(One(d, "source"), type));
    }

    public static ValueSummary? Describe(XElement e, string tag, Library? library)
    {
        List<ValueLine> lines = [];
        bool partial;
        string label;
        switch (tag)
        {
            case "diagservice":
                return Diagnostic(e);
            case "faultmem_dtcs" or "awaitsignalsavailable" or "isalive" or "occurrence_count"
                or "check_deactivation" or "novaluechange":
                return Automotive(e, tag);
            case "condition":
                var op = Field(e, "operator");
                label = "Condition · " + (op ?? "missing operator");
                partial = !Only(e, "operator", "compare") ||
                    op?.ToUpperInvariant() is not ("AND" or "OR" or "XOR" or "&&" or "||");
                foreach (var comparison in e.Elements(Ns+"compare"))
                    lines.Add(Comparison(comparison));
                partial |= lines.Count == 0;
                break;
            case "loopvar" or "loopvartype" or "listparameter":
                label = tag switch { "loopvar" => "Loop variable", "loopvartype" => "Type", _ => "Iterate over" };
                var text = e.Value.Trim();
                Operand field = e.HasElements || text.Length == 0 ? Operand.Missing("Invalid " + label) :
                    tag == "listparameter" ? PathLabel(text) : new((tag == "loopvar" ? "$" : "") + text);
                lines.Add(new(LineKind.Option, null, field));
                partial = field.Unknown;
                break;
            case "startvalue" or "stopvalue" or "increment":
                label = tag switch { "startvalue" => "Start", "stopvalue" => "Stop (inclusive)", _ => "Increment" };
                lines.Add(new(LineKind.Option, null, Read(e)));
                partial = false;
                break;
            case "break" or "return":
                label = tag == "break" ? "Break" : "Return";
                partial = !Only(e, "title", "active") || e.Nodes().OfType<XText>().Any(t => !string.IsNullOrWhiteSpace(t.Value));
                break;
            case "comment":
                label = "Comment";
                partial = Field(e, "title") == null || !Only(e, "title", "active");
                break;
            case "report" or "caplinline":
                bool code = tag == "caplinline";
                label = code ? "Inline CAPL · source only" : "Report";
                string payload = code ? "code" : "text";
                var content = One(e, payload);
                var message = content is { HasElements: false } && !string.IsNullOrWhiteSpace(content.Value)
                    ? new Operand(content.Value) : Operand.Missing("Missing or unsupported " + payload);
                lines.Add(new(code ? LineKind.Code : LineKind.Message, null, message));
                partial = code ? !Only(e, "title", "active", "code") : !Only(e, "title", "active", "text", "object");
                if (!code)
                {
                    int index = 0;
                    foreach (var obj in e.Elements(Ns+"object"))
                        lines.Add(new(LineKind.Argument, null, Read(obj), Caption: $"Object {++index}"));
                }
                break;
            case "variables":
                label = "Variables";
                partial = !Only(e, "title", "active", "variable_definition");
                foreach (var d in e.Elements(Ns+"variable_definition"))
                {
                    lines.Add(Declaration(d));
                    partial |= !Only(d, "name", "type", "source");
                }
                if (!e.HasElements) label = "Variables · none declared";
                else if (lines.Count == 0) partial = true;
                break;
            case "assignment":
                label = "Assign";
                lines.Add(Assignment(e));
                partial = !Only(e, "sink", "source", "active", "title");
                break;
            case "set":
                label = "Set";
                partial = !Only(e, "title", "active", "in");
                foreach (var input in e.Elements(Ns+"in"))
                    partial |= AddInputs(input, lines);
                partial |= lines.Count == 0;
                break;
            case "wait":
                label = "Wait";
                var time = One(e, "time");
                partial = !Only(e, "title", "active", "time");
                partial |= AddDuration(time, lines, null, Timing.Milliseconds);
                break;
            case "compare":
                label = "Condition";
                lines.Add(Comparison(e));
                partial = false;
                break;
            case "statechange" or "statecheck" or "awaitvaluematch":
                return State(e, tag);
            case "ttfunction" or "caplfunction" or "netfunction" or "tttestsequence"
                or "tttestcase" or "tttestcaselist" or "nettestcase" or "nettestcaselist" or "capltestcase":
                return Call(e, tag, library);
            case "parameters":
                label = "Parameters";
                partial = !Only(e, "parameter_definition");
                foreach (var parameter in e.Elements(Ns+"parameter_definition"))
                {
                    var type = Field(parameter, "type");
                    var name = Field(parameter, "name");
                    lines.Add(new(LineKind.Argument, null, name == null ? Operand.Missing("Missing parameter name") :
                        new Operand("$"+name), Caption: type ?? "Unknown type"));
                    partial |= type == null || !Only(parameter, "name", "type");
                }
                if (!e.HasElements) label = "Parameters · none";
                break;
            default:
                return null;
        }
        return new(label, lines, partial || lines.Any(l => l.Incomplete));
    }
}
