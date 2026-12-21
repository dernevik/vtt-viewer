using System.Xml.Linq;

namespace Viewer;

// Select after parsing so scope lookup and activation still use the full document.
record Selection(string Description, HashSet<XElement> Included)
{
    public static Selection Create(Item root, string option, string title)
    {
        title = title.Trim();
        if (title.Length == 0) throw new ArgumentException("Supply a non-empty title.");
        var tag = option == "--fixture" ? "tf" : "tc";
        var kind = Table.Sections[tag];
        var matches = root.Walk().Where(item => (tag == "tc" ? Table.IsCase(item.Tag) : item.Tag == tag) &&
            string.Equals(item.Title, title, StringComparison.OrdinalIgnoreCase)).ToList();
        if (matches.Count == 0)
            throw new InvalidDataException($"No {kind.ToLowerInvariant()} titled '{title}'. Render without a filter to see the index.");

        var included = new HashSet<XElement>();
        foreach (var match in matches)
        {
            if (included.Contains(match.Source)) continue; // An enclosing match already includes this subtree.
            included.UnionWith(match.Source.Ancestors());
            included.UnionWith(match.Walk().Select(item => item.Source));
        }
        return new($"{kind} filter · {title} ({matches.Count} matched)", included);
    }
}
