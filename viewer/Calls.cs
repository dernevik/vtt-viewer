using System.Xml.Linq;
using static Viewer.Table;

namespace Viewer;

static partial class Values
{
    // Only the owning document's explicit library is eligible.
    // A name match is not proof that Vector would bind this call.
    static string MatchDefinition(XElement call, string name, string kind, out XElement? match)
    {
        match = null;
        if (call.Element(Ns+"externalref") != null) return "external reference · unresolved call";
        var root = call.Ancestors().Last();
        var library = root.Elements(Ns+"ttlib").Elements(Ns+ (kind+"_definitions"))
            .Elements(Ns+ (kind+"_definition"));
        var candidates = library.Where(d => Field(d, "name") == name).Take(2).ToList();
        // Call IDs can identify the invocation itself. Never bind on an ID alone.
        if (kind == "tc" && Field(call, "tcid") is string id)
        {
            var byId = library.Where(d => Field(d, "tcid") == id).Take(2).ToList();
            if (byId.Count > 1 || (byId.Count == 1 && !candidates.Contains(byId[0])))
                return "conflicting case ID";
            if (byId.Count == 1) candidates = byId;
        }
        if (candidates.Count == 0) return "unresolved call";
        if (candidates.Count > 1) return "ambiguous local name";
        var definition = candidates[0];
        var parameters = One(definition, "parameters");
        if (parameters == null || !Only(parameters, "parameter_definition")) return "unknown signature";
        var types = parameters.Elements(Ns+"parameter_definition").Select(p => Field(p, "type")).ToArray();
        if (types.Contains(null) || !types.SequenceEqual(call.Elements(Ns+"param").Select(p => Field(p, "type"))))
            return "local signature mismatch";
        if (definition.Elements(Ns+"active").Any(a => a.Value.Trim().ToLowerInvariant() is not ("1" or "true")))
            return "local definition inactive or uncertain";
        match = definition;
        return "local name and parameter types match";
    }

    static ValueSummary Call(XElement e, string tag)
    {
        var name = Field(e, "name");
        var family = tag switch {
            "netfunction" => ".NET", "caplfunction" => "CAPL", "ttfunction" => "Table function",
            "tttestsequence" => "Sequence reference", "tttestcase" => "Case reference",
            "tttestcaselist" => "Case list", "nettestcase" => ".NET test case",
            "nettestcaselist" => ".NET case list", "capltestcase" => "CAPL test case",
            _ => throw new ArgumentException("Unknown call kind")
        };
        bool external = tag is "netfunction" or "nettestcase" or "nettestcaselist" or "caplfunction" or "capltestcase";
        bool dotnet = tag is "netfunction" or "nettestcase" or "nettestcaselist";
        bool list = tag is "tttestcaselist" or "nettestcaselist";
        bool testCase = Table.IsCase(tag);
        string target = name ?? "(missing name)";
        bool incomplete = name == null;
        if (dotnet)
        {
            var qualifier = Field(e, "class");
            var assembly = Field(e, "assembly");
            target = (qualifier ?? "(missing class)") + "." + target;
            if (assembly != null) target += " · " + assembly;
            // External assemblies are optional display metadata. Never load them.
            incomplete |= qualifier == null || e.Elements(Ns+"assembly").Skip(1).Any()
                || e.Elements(Ns+"assembly").Any(a => a.HasElements);
        }
        XElement? definition = null;
        if (!external && name != null)
        {
            var kind = testCase ? "tc" : tag == "tttestsequence" ? "ts" : "function";
            target += " · " + MatchDefinition(e, name, kind, out definition);
            incomplete |= definition == null;
        }
        List<ValueLine> lines = [];
        incomplete |= e.Elements(Ns+"returnvalue").Skip(1).Any();
        int position = 0;
        foreach (var child in e.Elements())
        {
            if (child.Name.Namespace != Ns) { incomplete = true; continue; }
            var part = child.Name.LocalName;
            if (part is "title" or "name" or "active") continue;
            if (dotnet && part is "class" or "assembly") continue;
            if (testCase && part is "attributes" or "traceitems" or "singlecall_traceitems") continue;
            if (testCase && part is "tcid" or "properties_fromdef" or "combinatorics" or "structlistparameter")
            {
                if (part == "structlistparameter" && !child.HasElements && string.IsNullOrWhiteSpace(child.Value)) continue;
                var (captionText, option) = part switch {
                    "tcid" => ("Case ID", Field(e, part)),
                    "properties_fromdef" => ("Properties from definition", Field(child, "bool")),
                    "combinatorics" => ("Combinations", Field(e, part)),
                    _ => ("List", (string?)null)
                };
                var value = part == "structlistparameter" ? Read(child) :
                    option == null ? Operand.Missing("Missing or invalid " + captionText) : new Operand(option);
                lines.Add(new(LineKind.Option, null, value, Caption: captionText));
                incomplete |= value.Unknown;
                continue;
            }
            if (part is not ("param" or "returnvalue")) { incomplete = true; continue; }
            bool argument = part == "param";
            var type = Field(child, "type");
            var operand = list && argument ? ListOperand(child) : Read(One(child, "value"));
            var caption = argument ? $"Arg {++position}" : "Return";
            lines.Add(new(argument ? LineKind.Argument : LineKind.Return, null, operand,
                Caption: $"{caption} ({type ?? "unknown type"})"));
            incomplete |= type == null || operand.Unknown || (!list && !Only(child, "type", "value"));
        }
        if (list) incomplete |= position == 0 || Field(e, "combinatorics") == null;
        return new($"{family} {target}", lines, incomplete, external, definition);
    }

    static Operand ListOperand(XElement parameter)
    {
        if (parameter.Elements().Where(c => c.Name != Ns+"type").ToArray() is not [var payload])
            return Operand.Missing("Missing or multiple list sources");
        if (payload.Name == Ns+"structlistmember_parameter" || payload.Name == Ns+"value") return Read(payload);
        if (payload.Name == Ns+"valuelist" && payload.HasElements && Only(payload, "value"))
            return CombineOperands(payload.Elements().Select(v => Read(v)), null);
        if (payload.Name == Ns+"range" && payload.Elements().Select(c => c.Name)
            .SequenceEqual([Ns+"min", Ns+"max", Ns+"inc"]))
            return CombineOperands(payload.Elements().Select(v => Read(v)), ["min", "max", "increment"]);
        return Operand.Missing("Empty or unsupported list source");
    }
}
