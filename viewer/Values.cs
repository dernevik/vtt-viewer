using System.Xml.Linq;
using static Viewer.Table;

namespace Viewer;

record Operand(string Text, string? Note = null, bool Unknown = false)
{
    public static Operand Missing(string reason) => new(reason, Unknown: true);
}

enum LineKind { Assignment, Declaration, Duration }

record ValueLine(LineKind Kind, Operand? Target, Operand Value, string? Unit = null)
{
    public bool Incomplete => Target?.Unknown == true || Value.Unknown;
}

record ValueSummary(string Label, List<ValueLine> Lines, bool Incomplete);

static class Values
{
    static XElement? One(XElement? parent, string tag) =>
        parent?.Elements(Ns+tag).Take(2).ToArray() is [var child] ? child : null;

    static string? Field(XElement? parent, string tag) =>
        One(parent, tag) is { HasElements: false } field && field.Value.Trim() is { Length: > 0 } text ? text : null;

    static bool Only(XElement e, params string[] tags) =>
        e.Elements().All(c => c.Name.Namespace == Ns && tags.Contains(c.Name.LocalName));

    // A declaration is evidence of a name in scope, never of its current value.
    static Operand Reference(XElement node, string name)
    {
        foreach (var owner in node.Ancestors())
        {
            var definitions = owner.Elements(Ns+"variables").Elements(Ns+"variable_definition")
                .Where(d => Field(d, "name") == name).Take(2).ToArray();
            if (definitions.Length == 0) continue;
            if (definitions.Length > 1) return new("$"+name, "ambiguous declaration", true);
            var scope = Sections.GetValueOrDefault(owner.Name.LocalName, owner.Name.LocalName);
            return new("$"+name, "declared in " + scope);
        }
        return new("$"+name, "unresolved variable", true);
    }

    static Operand PathLabel(string raw)
    {
        var parts = raw.TrimEnd('|').Split('|');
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
        if (node.Name.Namespace != Ns)
            return Operand.Missing("Unsupported " + node.Name);
        if (node.HasElements) return Operand.Missing("Unsupported " + node.Name.LocalName);
        var text = node.Value.Trim();
        if (text.Length == 0) return Operand.Missing("Empty " + node.Name.LocalName);
        return node.Name.LocalName switch {
            "const" when !sink => new(node.Value),
            "valuetable_entry" when !sink => new(text, "value table"),
            "dbobject" => PathLabel(text),
            "variable" => Reference(node, text),
            _ => Operand.Missing("Unsupported " + node.Name.LocalName)
        };
    }

    static ValueLine Assignment(XElement a) =>
        new(LineKind.Assignment, Read(One(a, "sink"), true), Read(One(a, "source")));

    static ValueLine Declaration(XElement d)
    {
        var name = Field(d, "name");
        var type = Field(d, "type");
        var target = name == null ? Operand.Missing("Missing name") :
            new Operand("$"+name, type ?? "missing type", type == null);
        return new(LineKind.Declaration, target, Read(One(d, "source")));
    }

    public static ValueSummary? Describe(XElement e, string tag)
    {
        List<ValueLine> lines = [];
        bool partial;
        string label;
        switch (tag)
        {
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
            case "statechange":
                label = tag == "set" ? "Set" : "State change · inputs only";
                partial = tag == "statechange" || !Only(e, "title", "active", "in");
                foreach (var input in e.Elements(Ns+"in"))
                {
                    partial |= !Only(input, "assignment") || !input.HasElements;
                    foreach (var a in input.Elements(Ns+"assignment"))
                    {
                        lines.Add(Assignment(a));
                        partial |= !Only(a, "sink", "source");
                    }
                }
                partial |= lines.Count == 0;
                break;
            case "wait":
                label = "Wait";
                var time = One(e, "time");
                var unit = Field(time, "unit");
                lines.Add(new(LineKind.Duration, null, Read(One(time, "value")), unit ?? "unit unspecified"));
                partial = !Only(e, "title", "active", "time") || time == null ||
                    !Only(time, "value", "unit") || unit == null;
                break;
            default:
                return null;
        }
        return new(label, lines, partial || lines.Any(l => l.Incomplete));
    }
}
