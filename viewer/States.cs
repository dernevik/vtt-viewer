using System.Xml.Linq;
using static Viewer.Table;

namespace Viewer;

static partial class Values
{
    static bool AddInputs(XElement input, List<ValueLine> lines)
    {
        bool incomplete = !Only(input, "assignment") || !input.HasElements;
        foreach (var a in input.Elements(Ns+"assignment"))
        {
            lines.Add(Assignment(a));
            incomplete |= !Only(a, "sink", "source");
        }
        return incomplete;
    }

    static bool AddDuration(XElement? time, List<ValueLine> lines, string? caption)
    {
        var unit = Field(time, "unit");
        lines.Add(new(LineKind.Duration, null, Read(One(time, "value")), unit ?? "unit unspecified", caption));
        return time == null || !Only(time, "value", "unit") || unit == null;
    }

    static string? ComparisonSymbol(string tag) => tag switch {
        "eq" => "==", "ne" => "!=", "lt" => "<", "le" => "<=",
        "gt" => ">", "ge" => ">=", _ => null
    };

    static ValueLine Comparison(XElement node)
    {
        ValueLine Unknown(string what) => new(LineKind.Comparison, null, Operand.Missing(what));
        XElement left, op;
        Operand rhs;
        if (node.Elements().ToArray() is [var first, var second])
        {
            left = first;
            op = second;
            rhs = Read(op);
        }
        else if (node.Elements().ToArray() is [var wrapper] &&
                 wrapper.Elements().ToArray() is [var target, var value] &&
                 target.Name == Ns+"dbobject" && value.Name == Ns+"value")
        {
            // Older direct-transform examples wrap both operands in the operator.
            left = target;
            op = wrapper;
            rhs = Read(value);
        }
        else return Unknown("Unsupported comparison layout");
        if (op.Name.Namespace != Ns) return Unknown("Unsupported comparison namespace");
        var lhs = left.Name == Ns+"value" ? Read(left) : Leaf(left);
        if (op.Name == Ns+"range" || op.Name == Ns+"one_of")
            return CompoundComparison(lhs, op);
        var symbol = ComparisonSymbol(op.Name.LocalName);
        if (symbol == null)
            return new(LineKind.Comparison, lhs, Operand.Missing("Unsupported " + op.Name.LocalName), Operator: "?");
        return new(LineKind.Comparison, lhs, rhs, Operator: symbol);
    }

    static Operand CombineOperands(IEnumerable<Operand> parts, string[]? labels)
    {
        var values = parts.ToList();
        var text = string.Join(" · ", values.Select((v, i) =>
            (labels == null ? "" : labels[i] + " ") + v.Text + (v.Note == null ? "" : $" ({v.Note})")));
        return new(text, Unknown: values.Any(v => v.Unknown));
    }

    static ValueLine CompoundComparison(Operand lhs, XElement op)
    {
        ValueLine Invalid() => new(LineKind.Comparison, lhs,
            Operand.Missing("Unsupported " + op.Name.LocalName + " layout"), Operator: "?");
        ValueLine Combine(string symbol, IEnumerable<Operand> parts, string[]? labels = null)
            => new(LineKind.Comparison, lhs, CombineOperands(parts, labels), Operator: symbol);

        if (op.Name == Ns+"one_of")
        {
            if (!op.HasElements || !Only(op, "eq")) return Invalid();
            return Combine("one of", op.Elements().Select(eq => Read(eq)));
        }
        if (op.Elements().ToArray() is not [var range]) return Invalid();
        var fields = range.Elements().Select(e => e.Name).ToArray();
        if (range.Name == Ns+"fromto" && fields.SequenceEqual([Ns+"from", Ns+"to"]))
            return Combine("in range", range.Elements().Select(e => Read(e)), ["from", "to"]);
        if (range.Name != Ns+"based") return Invalid();
        bool relative = fields.SequenceEqual([Ns+"base", Ns+"down_tolerance_rel", Ns+"up_tolerance_rel"]);
        if (!relative && !fields.SequenceEqual([Ns+"base", Ns+"down_tolerance", Ns+"up_tolerance"]))
            return Invalid();
        return Combine(relative ? "relative tolerance" : "absolute tolerance",
            range.Elements().Select(e => Read(e)), ["base", "down", "up"]);
    }

    static ValueSummary State(XElement e, string tag)
    {
        var label = tag switch {
            "statechange" => "State change", "statecheck" => "State check", _ => "Await value match"
        };
        List<ValueLine> lines = [];
        bool incomplete = false;
        foreach (var part in e.Elements())
        {
            if (part.Name.Namespace != Ns) { incomplete = true; continue; }
            switch (part.Name.LocalName)
            {
                case "title" or "active": break;
                case "in" when tag == "statechange":
                    incomplete |= AddInputs(part, lines);
                    break;
                case "wait" or "resettime" when tag == "statechange":
                    incomplete |= AddDuration(part, lines, part.Name.LocalName == "wait" ? "Wait" : "Reset time");
                    break;
                case "expected" when tag != "awaitvaluematch":
                    incomplete |= !Only(part, "compare") || !part.HasElements;
                    foreach (var compare in part.Elements(Ns+"compare"))
                        lines.Add(Comparison(compare) with { Caption = "Expect" });
                    break;
                case "timeout" when tag == "awaitvaluematch":
                    incomplete |= AddDuration(part, lines, "Timeout");
                    break;
                case "compare" when tag == "awaitvaluematch":
                    lines.Add(Comparison(part) with { Caption = "Match" });
                    break;
                case "joincondition" or "await_nextupdate" when tag == "awaitvaluematch":
                    bool join = part.Name.LocalName == "joincondition";
                    var option = join ? Field(part, "enum") ?? Field(e, "joincondition") : Field(part, "bool");
                    incomplete |= !Only(part, join ? "enum" : "bool");
                    lines.Add(new(LineKind.Option, null, option == null ? Operand.Missing("Unknown option") :
                        new Operand(option), Caption: join ? "Join" : "Await next update"));
                    break;
                default: incomplete = true; break;
            }
        }
        incomplete |= !lines.Any(l => l.Kind == LineKind.Comparison) || lines.Any(l => l.Incomplete);
        if (tag == "statechange") incomplete |= !lines.Any(l => l.Kind == LineKind.Assignment);
        return new(label, lines, incomplete);
    }
}
