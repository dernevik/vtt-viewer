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

    // Only apply defaults documented for the specific command. Missing and malformed differ.
    enum Timing { Explicit, Milliseconds, Await }

    static bool AddDuration(XElement? time, List<ValueLine> lines, string? caption,
                            Timing timing = Timing.Explicit)
    {
        var unit = Field(time, "unit");
        var source = One(time, "value");
        var value = Read(source);
        bool defaultMs = timing != Timing.Explicit && time != null && !value.Unknown &&
                         !time.Elements(Ns+"unit").Any();
        bool invalidUnit = !defaultMs && unit is not ("ms" or "s" or "us" or "µs" or "μs");
        if (defaultMs) unit = "ms (default)";
        if (timing == Timing.Await && !invalidUnit && !value.Unknown &&
            Field(source, "const") is string literal &&
            System.Text.RegularExpressions.Regex.IsMatch(literal, @"^0+(\.0+)?$"))
            value = value with { Note = "no time limit" };
        lines.Add(new(LineKind.Duration, null, value, unit ?? "unit unspecified", caption));
        return time == null || !Only(time, "value", "unit") || invalidUnit;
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
            return Combine("in inclusive range", range.Elements().Select(e => Read(e)), ["from", "to"]);
        if (range.Name != Ns+"based") return Invalid();
        bool relative = fields.SequenceEqual([Ns+"base", Ns+"down_tolerance_rel", Ns+"up_tolerance_rel"]);
        if (!relative && !fields.SequenceEqual([Ns+"base", Ns+"down_tolerance", Ns+"up_tolerance"]))
            return Invalid();
        return Combine(relative ? "inclusive relative tolerance (fractions)" : "inclusive absolute tolerance",
            range.Elements().Select(e => Read(e)), ["base", "down", "up"]);
    }

    static ValueSummary State(XElement e, string tag)
    {
        var label = tag switch {
            "statechange" => "State change", "statecheck" => "Check", _ => "Await value match"
        };
        List<ValueLine> lines = [];
        bool incomplete = false;
        string? review = null;
        if (tag == "awaitvaluematch")
        {
            if (One(e, "timeout") == null)
                review = "Await Value Match requires exactly one timeout.";
            if (e.Elements(Ns+"compare").Skip(1).Any() && !e.Elements(Ns+"joincondition").Any())
                label += " · all conditions at once (default)";
            incomplete |= e.Elements(Ns+"joincondition").Skip(1).Any() ||
                          e.Elements(Ns+"await_nextupdate").Skip(1).Any();
        }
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
                    incomplete |= AddDuration(part, lines, part.Name.LocalName == "wait" ? "Wait" :
                        "After evaluation, restore previous inputs and wait", Timing.Milliseconds);
                    break;
                case "expected" when tag != "awaitvaluematch":
                    incomplete |= !Only(part, "compare") || !part.HasElements;
                    foreach (var compare in part.Elements(Ns+"compare"))
                        lines.Add(Comparison(compare) with { Caption = "Expect" });
                    break;
                case "timeout" when tag == "awaitvaluematch":
                    incomplete |= AddDuration(part, lines, "Timeout", Timing.Await);
                    break;
                case "compare" when tag == "awaitvaluematch":
                    lines.Add(Comparison(part) with { Caption = "Match" });
                    break;
                case "joincondition" or "await_nextupdate" when tag == "awaitvaluematch":
                    bool join = part.Name.LocalName == "joincondition";
                    var option = join ? Field(part, "enum") ?? Field(e, "joincondition") : Field(part, "bool");
                    var normalized = option?.ToLowerInvariant();
                    incomplete |= !Only(part, join ? "enum" : "bool") || (join
                        ? normalized is not ("all" or "any" or "and" or "or")
                        : normalized is not ("true" or "false" or "1" or "0"));
                    if (!join && normalized is ("true" or "1") && review == null && OnlySysVars(e))
                        review = "Waiting for signal updates has no effect on SysVars.";
                    lines.Add(new(LineKind.Option, null, option == null ? Operand.Missing("Unknown option") :
                        new Operand(option), Caption: join ? "Join" : "Wait for signal updates (bus only)"));
                    break;
                default: incomplete = true; break;
            }
        }
        incomplete |= !lines.Any(l => l.Kind == LineKind.Comparison) || lines.Any(l => l.Incomplete);
        if (tag == "statechange") incomplete |= !lines.Any(l => l.Kind == LineKind.Assignment);
        return new(label, lines, incomplete, Review: review);
    }

    static bool OnlySysVars(XElement command)
    {
        var comparisons = command.Elements(Ns+"compare").ToList();
        return comparisons.Count > 0 &&
            !comparisons.Descendants(Ns+"dbobject").Any(o => o.Value.TrimStart().StartsWith("DBSignal_BEGIN_OF_OBJECT|", StringComparison.Ordinal)) &&
            comparisons.All(c =>
            (Field(c, "dbobject") ?? Field(One(c, "value"), "dbobject"))
                ?.StartsWith("SysVar_BEGIN_OF_OBJECT|", StringComparison.Ordinal) == true);
    }
}
