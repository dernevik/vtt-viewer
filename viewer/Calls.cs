using System.Xml.Linq;
using static Viewer.Table;

namespace Viewer;

static partial class Values
{
    // Only the owning document's explicit function library is eligible.
    // A name match is not proof that Vector would bind this call.
    static string MatchFunction(XElement call, string name, out bool matched)
    {
        matched = false;
        var root = call.Ancestors().Last();
        var candidates = root.Elements(Ns+"ttlib").Elements(Ns+"function_definitions")
            .Elements(Ns+"function_definition").Where(d => Field(d, "name") == name).Take(2).ToList();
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
        matched = true;
        return "local name and parameter types match";
    }

    static ValueSummary Call(XElement e, string tag)
    {
        var name = Field(e, "name");
        var family = tag switch { "netfunction" => ".NET", "caplfunction" => "CAPL", _ => "Table function" };
        bool external = tag != "ttfunction";
        string target = name ?? "(missing name)";
        bool incomplete = name == null;
        if (tag == "netfunction")
        {
            var qualifier = Field(e, "class");
            var assembly = Field(e, "assembly");
            target = (qualifier ?? "(missing class)") + "." + target;
            if (assembly != null) target += " · " + assembly;
            // External assemblies are optional display metadata. Never load them.
            incomplete |= qualifier == null || e.Elements(Ns+"assembly").Skip(1).Any()
                || e.Elements(Ns+"assembly").Any(a => a.HasElements);
        }
        if (!external && name != null)
        {
            target += " · " + MatchFunction(e, name, out var matched);
            incomplete |= !matched;
        }
        List<ValueLine> lines = [];
        incomplete |= e.Elements(Ns+"returnvalue").Skip(1).Any();
        int position = 0;
        foreach (var child in e.Elements())
        {
            if (child.Name.Namespace != Ns) { incomplete = true; continue; }
            var part = child.Name.LocalName;
            if (part is "title" or "name" or "active") continue;
            if (tag == "netfunction" && part is "class" or "assembly") continue;
            if (part is not ("param" or "returnvalue")) { incomplete = true; continue; }
            bool argument = part == "param";
            var type = Field(child, "type");
            var operand = Read(One(child, "value"));
            var caption = argument ? $"Arg {++position}" : "Return";
            lines.Add(new(argument ? LineKind.Argument : LineKind.Return, null, operand,
                Caption: $"{caption} ({type ?? "unknown type"})"));
            incomplete |= type == null || operand.Unknown || !Only(child, "type", "value");
        }
        return new($"{family} {target}", lines, incomplete, external);
    }
}
