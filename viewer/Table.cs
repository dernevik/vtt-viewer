using System.Xml;
using System.Xml.Linq;

namespace Viewer;

enum Status { Normal, Inactive, Inherited, Unknown }

record Item(string Tag, string Label, string Title, Status Status,
            XElement Source, List<Item> Children, bool Unsupported)
{
    public IEnumerable<Item> Walk() => Children.SelectMany(c => c.Walk()).Prepend(this);
}

static class Table
{
    public static readonly XNamespace Ns = "http://www.vector-informatik.de/ITE/TestTable/1.0";
    public static readonly Dictionary<string,string> Sections = new()
    {
        ["ttroot"]="Document", ["tt"]="Test table", ["ttlib"]="Library",
        ["tf"]="Fixture", ["tc"]="Test case", ["tg"]="Group", ["ts"]="Sequence",
        ["tc_definitions"]="Test case definitions", ["tc_definition"]="Case definition",
        ["function_definitions"]="Functions", ["function_definition"]="Function definition",
        ["ts_definitions"]="Sequence definitions", ["ts_definition"]="Sequence definition",
        ["preparation"]="Preparation", ["completion"]="Completion",
        ["if"]="If", ["elseif"]="Else if", ["else"]="Else",
        ["for"]="For", ["foreach"]="For each", ["while"]="While"
    };

    // These are fields of containers. Operation payloads remain available as XML.
    public static readonly HashSet<string> Metadata = [
        "title","name","active","tcid","attributes","traceitems","description","export","breakonfail"
    ];

    public static XElement Read(string path)
    {
        using var stream = File.OpenRead(path);
        using var reader = XmlReader.Create(stream, new XmlReaderSettings {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null,
            MaxCharactersInDocument = 100_000_000
        });
        var root = XDocument.Load(reader).Root!;
        if (root.Name != Ns+"ttroot" && root.Name != Ns+"tt")
            throw new InvalidDataException("Expected a Vector TestTable 1.0 ttroot or tt document.");
        // Bound both recursive walks, including payloads kept only as source XML.
        using var tree = root.CreateReader();
        while (tree.Read())
            if (tree.Depth > 128) throw new InvalidDataException("Nesting exceeds the viewer limit.");
        return root;
    }

    public static Item Parse(XElement source) => Build(source, false);

    static bool IsSection(XElement e) => e.Name.Namespace == Ns && Sections.ContainsKey(e.Name.LocalName);

    static Item Build(XElement e, bool inherited)
    {
        var tag = e.Name.Namespace == Ns ? e.Name.LocalName : e.Name.ToString();
        if (e.Name.Namespace == XNamespace.None) tag = "{}" + tag;
        var flags = e.Elements(Ns+"active").Select(a => a.Value.Trim().ToLowerInvariant()).ToArray();
        var status = flags switch {
            ["false" or "0"] => Status.Inactive,
            [] or ["true" or "1"] => inherited ? Status.Inherited : Status.Normal,
            _ => Status.Unknown
        };
        bool off = inherited || status == Status.Inactive;
        var children = new List<Item>();
        var section = Sections.TryGetValue(tag, out var label);
        foreach (var child in e.Elements())
        {
            // Recover structural nodes even under unfamiliar wrappers.
            bool entry = section && !(child.Name.Namespace == Ns && Metadata.Contains(child.Name.LocalName));
            if (entry || IsSection(child) || child.Descendants().Any(IsSection) || child.Descendants(Ns+"active").Any())
                children.Add(Build(child, off));
        }

        string Field(string name) => e.Element(Ns+name)?.Value.Trim() ?? "";
        var title = Field("title");
        var name = Field("name");
        if (title.Length == 0) title = name;
        if (title.Length == 0 && tag is "tc" or "tc_definition") title = Field("tcid");
        bool unsupported = false;
        if (!section)
        {
            label = tag;
            if (tag == "wait" && e.Elements(Ns+"time").ToArray() is [var time] &&
                time.Elements(Ns+"value").ToArray() is [var operand] &&
                operand.Elements().ToArray() is [var value] && value.Name == Ns+"const" &&
                !string.IsNullOrWhiteSpace(value.Value))
            {
                label = "Wait";
                title = (value.Value.Trim()+" "+time.Element(Ns+"unit")?.Value.Trim()).Trim();
            }
            else if (tag is "ttfunction" or "tttestcase" or "tttestcaselist" or "tttestsequence"
                     or "netfunction" or "nettestcase" or "nettestcaselist" or "caplfunction" or "capltestcase")
            {
                label = tag + " · unresolved call";
                if (name.Length > 0 && title != name) title += " · " + name;
                unsupported = true;
            }
            else
            {
                unsupported = true;
                if (tag is "compare" or "condition") label = "Condition · " + tag;
                if (tag is "loopvar" or "loopvartype" or "startvalue" or "stopvalue" or "increment" or "listparameter")
                    title = string.Join(" · ", e.DescendantsAndSelf().Where(x => !x.HasElements).Select(x => x.Value.Trim()));
            }
        }
        return new(tag, label!, title, status, e, children, unsupported);
    }
}
