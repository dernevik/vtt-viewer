using System.Xml.Linq;
using static Viewer.Table;

namespace Viewer;

static partial class Values
{
    // Keep the readable path fields in source order without assigning meaning to numeric IDs.
    static Operand DiagnosticPath(XElement e)
    {
        if (e.HasElements || string.IsNullOrWhiteSpace(e.Value))
            return Operand.Missing("Missing or invalid " + e.Name.LocalName);
        var text = e.Value.Trim();
        if (!text.Contains('|') && !text.Contains("_OF_OBJECT")) return new(text);
        var parts = text.TrimEnd('|').Split('|');
        var kind = e.Name == Ns+"qualifier" ? "DiaVal" : "DiaObj";
        if (parts.Length != 12 || parts[0] != kind+"_BEGIN_OF_OBJECT" || parts[11] != "END_OF_OBJECT_"+kind
            || parts[5].Length == 0 || kind == "DiaVal" && parts[7].Length == 0)
            return new(text, "unrecognized diagnostic path", true);
        return new(string.Join(" / ", parts[3..8].Concat(parts[9..11]).Where(p => p.Length != 0)), "short path");
    }

    static ValueLine DiagnosticParameter(XElement node, bool request)
    {
        string caption = request ? "Request" : "Response";
        ValueLine Invalid() => new(LineKind.Diagnostic, null,
            Operand.Missing("Unsupported parameter layout"), Caption: caption);
        if (node.Elements().ToArray() is not [var qualifier, var field] || qualifier.Name != Ns+"qualifier")
            return Invalid();
        var target = DiagnosticPath(qualifier);
        if (node.Name == Ns+"diagparam_read")
        {
            if (request || field.Name != Ns+"copytovar" || !Only(field, "variable")) return Invalid();
            return new(LineKind.Diagnostic, Read(field, true), target, Caption: "Copy response");
        }
        if (node.Name != Ns+"diagparam") return Invalid();
        if (field.Name == Ns+"bytesequence")
            return new(LineKind.Diagnostic, target, Read(field), Caption: caption+" bytes", Operator: ":");
        if (field.Name != Ns+"phys" || field.Elements().ToArray() is not [var value]) return Invalid();
        var symbol = value.Name.Namespace == Ns ? ComparisonSymbol(value.Name.LocalName) : null;
        if (symbol != null)
            return new(LineKind.Diagnostic, target, Read(value), Caption: caption+" physical", Operator: symbol);
        return new(LineKind.Diagnostic, target, Leaf(value), Caption: caption+" physical", Operator: ":");
    }

    static ValueSummary Diagnostic(XElement e)
    {
        List<ValueLine> lines = [];
        bool incomplete = One(e, "service") == null || One(e, "diagrequest") == null ||
                          One(e, "diagresponse") == null;
        foreach (var child in e.Elements())
        {
            if (child.Name.Namespace != Ns) { incomplete = true; continue; }
            var tag = child.Name.LocalName;
            switch (tag)
            {
                case "title" or "active": break;
                case "service":
                    lines.Add(new(LineKind.Diagnostic, null, DiagnosticPath(child), Caption: "Service"));
                    break;
                case "timeout" or "p2" or "p2ext":
                    incomplete |= AddDuration(child, lines, tag switch {
                        "timeout" => "Timeout", "p2" => "P2", _ => "P2 extended"
                    }, Timing.Milliseconds);
                    break;
                case "diagrequest" or "diagresponse":
                    bool request = tag == "diagrequest";
                    if (!child.HasElements)
                    {
                        bool empty = string.IsNullOrWhiteSpace(child.Value);
                        lines.Add(new(LineKind.Diagnostic, null, empty ? new("No fields specified") :
                            Operand.Missing("Unsupported content"), Caption: request ? "Request" : "Response"));
                    }
                    foreach (var part in child.Elements())
                    {
                        if (!request && part.Name == Ns+"primitive")
                            lines.Add(new(LineKind.Diagnostic, null, DiagnosticPath(part), Caption: "Response"));
                        else lines.Add(DiagnosticParameter(part, request));
                    }
                    break;
                default:
                    var caption = tag switch {
                        "result" => "Result setting", "sendingmode" => "Sending mode",
                        "reportservicedetails" => "Report details",
                        "suppresspositiveresponsebit" => "Suppress positive response bit",
                        "verdictoninvalidvalues" => "Verdict on invalid values", _ => null
                    };
                    var option = Field(child, "enum");
                    lines.Add(new(LineKind.Option, null, caption == null || option == null || !Only(child, "enum")
                        ? Operand.Missing("Unsupported setting") : new(option), Caption: caption ?? tag));
                    break;
            }
        }
        var label = e.Element(Ns+"timeout") == null
            ? "Diagnostic service · response timeout 60000 ms (default)" : "Diagnostic service";
        return new(label, lines, incomplete || lines.Any(l => l.Incomplete));
    }
}
