using System.Xml.Linq;
using static Viewer.Table;

namespace Viewer;

static partial class Values
{
    static Operand MonitorObject(string? raw, XElement context)
    {
        if (string.IsNullOrWhiteSpace(raw)) return Operand.Missing("Missing object");
        var p = raw.TrimEnd('|').Split('|');
        if (p.Length == 15 && p[0] == "DBNode_BEGIN_OF_OBJECT" &&
            p[2] == "NodeOrFrameData_BEGIN_OF_OBJECT" && p[9] == "END_OF_OBJECT_NodeOrFrameData" &&
            p[10] == "NodeData_BEGIN_OF_OBJECT" && p[12] == "END_OF_OBJECT_NodeData" &&
            p[14] == "END_OF_OBJECT_" && p[8].Length > 0)
            return new($"Node {p[5]} / {p[7]} / {p[8]}", "short path");
        if (p.Length == 23 && p[0] == "DBFrameOrPDU_BEGIN_OF_OBJECT" &&
            p[2] == "NodeOrFrameData_BEGIN_OF_OBJECT" && p[9] == "END_OF_OBJECT_NodeOrFrameData" &&
            p[10] == "FrameData_BEGIN_OF_OBJECT" && p[19] == "END_OF_OBJECT_FrameData" &&
            p[22] == "END_OF_OBJECT_" && p[18].Length > 0)
            return new($"{p[5]} / {p[8]} / {p[18]}", "short path");
        if (p is ["Pdu_BEGIN_OF_OBJECT", _, var bus, var frame, "END_OF_OBJECT_Pdu"])
            return new($"{bus} / {frame}");
        return PathLabel(raw, context);
    }

    static Operand Pdu(XElement pdu)
    {
        if (pdu.Name != Ns+"pdu" || !Only(pdu, "dbobject", "payload") ||
            pdu.Elements(Ns+"payload").Skip(1).Any()) return Operand.Missing("Unsupported PDU layout");
        var parts = new List<Operand> { MonitorObject(Field(pdu, "dbobject"), pdu) };
        if (One(pdu, "payload") is XElement payload)
        {
            foreach (var signal in payload.Elements())
            {
                if (signal.Name != Ns+"signal" || !Only(signal, "dbobject", "source"))
                    return Operand.Missing("Unsupported payload");
                var target = MonitorObject(Field(signal, "dbobject"), signal);
                var value = Read(One(signal, "source"));
                parts.Add(new($"{target.Text} = {value.Text}", value.Note, target.Unknown || value.Unknown));
            }
        }
        return CombineOperands(parts, null);
    }

    static ValueSummary Automotive(XElement e, string tag)
    {
        var label = tag switch {
            "faultmem_dtcs" => "Fault memory", "awaitsignalsavailable" => "Await signals available · since measurement start",
            "isalive" => "Background check · node active", "occurrence_count" => "Background check · total occurrence count",
            "check_deactivation" => "Deactivate check", _ => "Background check · no value change"
        };
        string? review = null;
        if (tag == "occurrence_count" && e.Element(Ns+"mincount") != null && One(e, "timeout") == null)
            review = "A minimum occurrence count requires a timeout.";
        bool incomplete = tag switch {
            "faultmem_dtcs" => One(e, "ecu") == null || !e.Elements(Ns+"dtc_content").Any(),
            "awaitsignalsavailable" => !e.Elements(Ns+"signal").Any() || One(e, "timeout") == null,
            "isalive" => One(e, "object") == null || One(e, "time") == null,
            "occurrence_count" => One(e, "objects") == null ||
                (!e.Elements(Ns+"mincount").Any() && !e.Elements(Ns+"maxcount").Any()),
            "novaluechange" => One(e, "dbobject") == null,
            _ => Field(e, "checkid") == null
        };
        var lines = new List<ValueLine>();
        void Add(string caption, Operand value) => lines.Add(new(LineKind.Option, null, value, Caption: caption));
        void Literal(string caption, string? value) =>
            Add(caption, string.IsNullOrEmpty(value) ? Operand.Missing("Missing value") : new(value));

        foreach (var part in e.Elements())
        {
            var name = part.Name.Namespace == Ns ? part.Name.LocalName : part.Name.ToString();
            if (part.Name.Namespace != Ns) { Add(name, Operand.Missing("Unsupported namespace")); continue; }
            switch (name)
            {
                case "title" or "active": break;
                case "checkid" when tag is "check_deactivation" or "occurrence_count" or "isalive" or "novaluechange":
                    if (!part.HasElements && string.IsNullOrWhiteSpace(part.Value))
                        Add("Check ID", new("unspecified", Unknown: tag == "check_deactivation"));
                    else Literal("Check ID", Field(e, name));
                    break;
                case "time" when tag == "isalive":
                case "timeout" when tag is "occurrence_count" or "awaitsignalsavailable":
                    incomplete |= AddDuration(part, lines, name == "time" ? "Time" : "Timeout",
                        tag == "awaitsignalsavailable" ? Timing.Await : Timing.Explicit);
                    break;
                case "mincount" or "maxcount" when tag == "occurrence_count":
                    Add(name == "mincount" ? "Minimum" : "Maximum", Read(part));
                    break;
                case "objects" when tag == "occurrence_count":
                    foreach (var pdu in part.Elements()) Add("PDU", Pdu(pdu));
                    if (!part.HasElements) Add("PDU", Operand.Missing("Missing objects"));
                    break;
                case "object" when tag == "isalive":
                    Add("Object", MonitorObject(Field(part, "node"), part));
                    incomplete |= !Only(part, "node");
                    break;
                case "dbobject" when tag == "novaluechange":
                case "signal" when tag == "awaitsignalsavailable":
                    Add("Object", MonitorObject(part.HasElements ? null : part.Value.Trim(), part));
                    break;
                case "ecu" when tag == "faultmem_dtcs":
                    var raw = Field(e, "ecu");
                    var p = raw?.TrimEnd('|').Split('|');
                    if (p is ["DiaObj_BEGIN_OF_OBJECT", _, _, var target, "", "", "", "", _, "", "END_OF_OBJECT_DiaObj"])
                        Literal("Target", target);
                    else Add("Target", DiagnosticPath(part));
                    break;
                case "reportservicedetails" when tag == "faultmem_dtcs":
                    Literal("Report details", Field(part, "enum"));
                    incomplete |= !Only(part, "enum");
                    break;
                case "dtcstatusuds" when tag == "faultmem_dtcs":
                    if (!part.HasElements) Add("UDS status", Operand.Missing("Missing status flags"));
                    foreach (var flag in part.Elements())
                    {
                        if (flag.Name.Namespace != Ns || flag.Name.LocalName is not ("status_test_failed" or
                            "status_test_failed_this_operation_cycle" or "status_pending" or "status_confirmed")
                            || !Only(flag, "bool"))
                            Add("UDS status", Operand.Missing("Unsupported " + flag.Name));
                        else Literal("UDS " + flag.Name.LocalName[7..].Replace('_',' '), Field(flag, "bool"));
                    }
                    break;
                case "dtc_content" when tag == "faultmem_dtcs":
                    var dtc = One(part, "dtc");
                    var occurrence = One(part, "occurrence");
                    var mode = part.Element(Ns+"occurrence") == null ? "mandatory (default)" : Field(occurrence, "enum");
                    var code = Read(One(dtc, "dtcraw"));
                    incomplete |= (occurrence != null && mode?.ToLowerInvariant() is not
                        ("mandatory" or "optional" or "xor" or "notallowed" or "not allowed")) ||
                        mode == null || !Only(part, "occurrence", "dtc") ||
                        dtc == null || !Only(dtc, "dtcraw") || occurrence != null && !Only(occurrence, "enum");
                    Add("DTC · " + (mode ?? "invalid occurrence"), code);
                    break;
                default:
                    Add(name, Operand.Missing("Unsupported field"));
                    break;
            }
        }
        return new(label, lines, incomplete || lines.Any(l => l.Incomplete), Review: review);
    }
}
