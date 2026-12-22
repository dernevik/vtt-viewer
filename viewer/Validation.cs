using System.Xml;
using System.Xml.Linq;

namespace Viewer;

static class Validation
{
    // Independent source walk. Compare boundaries as well as counts so that moving
    // a case outside its parent or swapping unlike siblings fails validation.
    public static void Check(XElement source, string html, Selection? selection = null)
    {
        var expected = new Queue<(string Tag, bool End, string Title, string Status, int Rows)>();
        // Include direct operations, plus paths to flags or sections embedded
        // inside otherwise opaque payloads. Build this set from the XML alone.
        var visible = new HashSet<XElement>();
        foreach (var e in source.DescendantsAndSelf())
        {
            if (e.Name.Namespace != Table.Ns) continue;
            if (Table.Sections.ContainsKey(e.Name.LocalName))
            {
                visible.UnionWith(e.AncestorsAndSelf());
                visible.UnionWith(e.Elements().Where(c => c.Name.Namespace != Table.Ns ||
                    !Table.Metadata.Contains(c.Name.LocalName)));
            }
            if (e.Name == Table.Ns+"active") visible.UnionWith(e.Ancestors());
        }
        void Visit(XElement node, bool disabled)
        {
            var ns = Table.Ns;
            var tag = node.Name.Namespace == ns ? node.Name.LocalName :
                node.Name.Namespace == XNamespace.None ? "{}"+node.Name.LocalName : node.Name.ToString();
            bool section = Table.Sections.ContainsKey(tag);
            var active = node.Elements(ns+"active").ToArray();
            var flag = active.FirstOrDefault()?.Value.Trim().ToLowerInvariant();
            bool inactive = flag is "false" or "0";
            string status = active.Length > 1 || flag is not (null or "true" or "false" or "1" or "0")
                ? "Unknown" : inactive ? "Inactive" : disabled ? "Inherited" : "Normal";
            var title = node.Element(ns+"title")?.Value.Trim();
            if (string.IsNullOrEmpty(title)) title = node.Element(ns+"name")?.Value.Trim();
            int rows = tag switch {
                "loopvar" or "loopvartype" or "startvalue" or "stopvalue" or "increment" or "listparameter" => 1,
                "condition" => node.Elements(ns+"compare").Count(),
                "faultmem_dtcs" or "awaitsignalsavailable" or "isalive" or "occurrence_count"
                    or "check_deactivation" or "novaluechange" =>
                    node.Elements().Where(c => c.Name != ns+"active" && c.Name != ns+"title")
                        .Sum(c => tag == "occurrence_count" && c.Name == ns+"objects" || tag == "faultmem_dtcs" && c.Name == ns+"dtcstatusuds"
                            ? Math.Max(1, c.Elements().Count()) : 1),
                "diagservice" => node.Elements().Where(c => c.Name.Namespace == ns &&
                    c.Name.LocalName is not ("title" or "active")).Sum(c =>
                        c.Name.LocalName is "diagrequest" or "diagresponse" ? Math.Max(1, c.Elements().Count()) : 1),
                "report" => 1 + node.Elements(ns+"object").Count(),
                "caplinline" => 1,
                "variables" => node.Elements(ns+"variable_definition").Count(),
                "parameters" => node.Elements(ns+"parameter_definition").Count(),
                "tttestcase" or "tttestcaselist" or "nettestcase" or "nettestcaselist" or "capltestcase" =>
                    node.Elements().Count(c => c.Name.Namespace == ns &&
                        (c.Name.LocalName is "param" or "returnvalue" or "tcid" or "properties_fromdef" or "combinatorics"
                        || c.Name.LocalName == "structlistparameter" && (c.HasElements || !string.IsNullOrWhiteSpace(c.Value)))),
                "ttfunction" or "netfunction" or "caplfunction" or "tttestsequence" =>
                    node.Elements(ns+"param").Count() + node.Elements(ns+"returnvalue").Count(),
                "assignment" or "wait" or "compare" => 1,
                "set" => node.Elements(ns+"in").Elements(ns+"assignment").Count(),
                "statechange" => node.Elements(ns+"in").Elements(ns+"assignment").Count()
                    + node.Elements(ns+"wait").Count() + node.Elements(ns+"resettime").Count()
                    + node.Elements(ns+"expected").Elements(ns+"compare").Count(),
                "statecheck" => node.Elements(ns+"expected").Elements(ns+"compare").Count(),
                "awaitvaluematch" => node.Elements().Count(c => c.Name.Namespace == ns &&
                    c.Name.LocalName is "timeout" or "compare" or "joincondition" or "await_nextupdate"),
                _ => 0
            };
            expected.Enqueue((tag, false, section ? title ?? "" : "", status, rows));
            foreach (var child in node.Elements().Where(visible.Contains))
                if (selection == null || selection.Included.Contains(child)) Visit(child, disabled || inactive);
            expected.Enqueue((tag, true, "", "", 0));
        }
        Visit(source, false);

        using var reader = XmlReader.Create(new StringReader(html), new XmlReaderSettings {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null
        });
        var open = new Stack<string>();
        string? titleToCheck = null;
        int remaining = 0;
        while (reader.Read())
        {
            if (reader.Name == "span" && reader.NodeType == XmlNodeType.Element && reader.GetAttribute("data-kind") != null)
                remaining--;
            if (reader.Name == "summary" && reader.NodeType == XmlNodeType.Element && titleToCheck != null)
            {
                var text = XElement.Load(reader.ReadSubtree()).Value;
                if (!text.EndsWith(titleToCheck, StringComparison.Ordinal))
                    throw new InvalidDataException("Section title mismatch.");
                titleToCheck = null;
            }
            if (reader.Name != "details") continue;
            if (remaining != 0) throw new InvalidDataException("Value row count mismatch.");
            bool end = reader.NodeType == XmlNodeType.EndElement;
            string tag = end ? open.Pop() : reader.GetAttribute("data-tag")!;
            if (!end) open.Push(tag);
            if (!expected.TryDequeue(out var next) || next.Tag != tag || next.End != end ||
                (!end && next.Status != reader.GetAttribute("data-status")))
                throw new InvalidDataException("Entry order, nesting or activation mismatch.");
            if (!end && next.Title.Length > 0) titleToCheck = next.Title;
            remaining = next.Rows;
        }
        if (expected.Count != 0) throw new InvalidDataException("Missing sections.");
    }

    public static int Batch(string directory, Library? library = null)
    {
        int ok = 0, failed = 0, fixtures = 0, cases = 0, inactive = 0, inherited = 0;
        var unknown = new Dictionary<string,int>();
        var reviews = new Dictionary<string,int>();
        int assignments = 0, incomplete = 0, declarations = 0, sourceAssignments = 0;
        int external = 0, incompleteExternal = 0;
        int references = 0, candidates = 0, externalCases = 0, incompleteCases = 0;
        int functions = 0, localFunctions = 0, sharedFunctions = 0, sharedCases = 0, incompleteMatches = 0;
        foreach (var path in Library.Files(directory))
        {
            try {
                var source = Table.Read(path);
                var model = Table.Parse(source, library);
                Check(source, Report.Render(model));
                sourceAssignments += source.Descendants(Table.Ns+"assignment").Count();
                foreach (var item in model.Walk()) {
                    if (item.Tag == "tf") fixtures++;
                    if (item.Tag == "tc") cases++;
                    if (item.Status == Status.Inactive) inactive++;
                    if (item.Status == Status.Inherited) inherited++;
                    if (item.Unsupported) unknown[item.Tag] = unknown.GetValueOrDefault(item.Tag) + 1;
                    if (item.Values?.Review is string reason) reviews[reason] = reviews.GetValueOrDefault(reason) + 1;
                    if (item.Tag == "ttfunction")
                    {
                        functions++;
                        if (item.Values?.Definition != null) localFunctions++;
                        if (item.Values?.ExportFile != null) sharedFunctions++;
                        if (item.Unsupported && (item.Values?.Definition != null || item.Values?.ExportFile != null))
                            incompleteMatches++;
                    }
                    if (item.Tag is "tttestcase" or "tttestcaselist")
                    {
                        references++;
                        if (item.Values?.Definition != null) candidates++;
                        if (item.Values?.ExportFile != null) sharedCases++;
                    }
                    if (item.Values?.External == true && Table.IsCase(item.Tag))
                    {
                        externalCases++;
                        if (item.Unsupported) incompleteCases++;
                    }
                    else if (item.Values?.External == true)
                    {
                        external++;
                        if (item.Unsupported) incompleteExternal++;
                    }
                    if (item.Values != null)
                        foreach (var line in item.Values.Lines)
                        {
                            if (line.Kind == LineKind.Declaration) declarations++;
                            if (line.Kind != LineKind.Assignment) continue;
                            assignments++;
                            if (line.Incomplete) incomplete++;
                        }
                }
                ok++;
            }
            catch (Exception ex) when (ex is IOException or XmlException or InvalidDataException or UnauthorizedAccessException) {
                failed++;
                Console.Error.WriteLine($"{Path.GetRelativePath(directory,path)}: {ex.GetType().Name}");
            }
        }
        Console.WriteLine($"Passed {ok}, failed {failed}. Fixtures {fixtures}, cases {cases}, inactive {inactive}, inherited {inherited}.");
        Console.WriteLine($"Assignment rows {assignments} / {sourceAssignments} source assignments, incomplete operands {incomplete}. Declarations {declarations}.");
        Console.WriteLine($"Table functions {functions}, local candidates {localFunctions}, exported candidates {sharedFunctions}.");
        Console.WriteLine($"Table functions without a unique candidate {functions-localFunctions-sharedFunctions}, incomplete despite a candidate {incompleteMatches}.");
        Console.WriteLine($"Case references and lists {references}, local candidates {candidates}, exported candidates {sharedCases}. External cases and lists {externalCases}, incomplete {incompleteCases}.");
        Console.WriteLine($"External functions {external}, incomplete {incompleteExternal}. Targets unverified.");
        Console.WriteLine($"Command settings for review: {reviews.Values.Sum()}");
        foreach (var pair in reviews) Console.WriteLine($"{pair.Key} {pair.Value}");
        Console.WriteLine($"Incomplete or unsupported entries: {unknown.Values.Sum()}");
        foreach (var pair in unknown.OrderByDescending(p => p.Value)) Console.WriteLine($"{pair.Key} {pair.Value}");
        return failed > 0 || ok == 0 ? 1 : 0;
    }
}
