using System.Xml.Linq;
using static Viewer.Table;

namespace Viewer;

// Store only signatures and relative locations. Never interpret a VTT field as a file path.
sealed class Library
{
    record Export(string File, string[] Types);
    readonly Dictionary<(string Kind, string Name), List<Export>> exports = new();

    public static IEnumerable<string> Files(string directory) =>
        Directory.EnumerateFiles(directory, "*.vtt", new EnumerationOptions {
            RecurseSubdirectories = true, IgnoreInaccessible = false,
            AttributesToSkip = FileAttributes.ReparsePoint, MatchCasing = MatchCasing.CaseInsensitive
        });

    public static Library Load(string location)
    {
        var root = Path.GetFullPath(location);
        if (root.StartsWith(@"\\", StringComparison.Ordinal) ||
            (File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("Choose a local VTT or library directory without links.");
        bool single = File.Exists(root);
        if (single && !Path.GetExtension(root).Equals(".vtt", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("A single library file must have the .vtt extension.");
        var result = new Library();
        foreach (var path in single ? new[] { root } : Files(root))
        {
            var relative = single ? Path.GetFileName(path) : Path.GetRelativePath(root, path);
            var document = Read(path);
            foreach (var kind in new[] { "function", "tc", "ts" })
            {
                foreach (var definition in Definitions(document, kind))
                {
                    if (Values.Field(definition, "export") is not ("true" or "1") ||
                        Values.Field(definition, "name") is not string name ||
                        !Active(definition) || Signature(definition) is not string[] types) continue;
                    if (!result.exports.TryGetValue((kind, name), out var entries))
                        result.exports[(kind, name)] = entries = [];
                    entries.Add(new(relative, types));
                }
            }
        }
        return result;
    }

    public static IEnumerable<XElement> Definitions(XElement root, string kind) =>
        root.Elements(Ns+"ttlib").Elements(Ns+(kind+"_definitions")).Elements(Ns+(kind+"_definition"));

    public static bool Active(XElement definition) =>
        definition.AncestorsAndSelf().All(d => d.Elements(Ns+"active").Select(a =>
            a.Value.Trim().ToLowerInvariant()).ToArray() is [] or ["true" or "1"]);

    public static string[]? Signature(XElement definition)
    {
        if (definition.Elements(Ns+"parameters").ToArray() is not [var parameters] ||
            parameters.Elements().Any(p => p.Name != Ns+"parameter_definition")) return null;
        var types = new List<string>();
        foreach (var parameter in parameters.Elements())
        {
            if (Values.Field(parameter, "type") is not string type) return null;
            types.Add(type);
        }
        return types.ToArray();
    }

    public string Lookup(string kind, string name, string[] types, out string? file)
    {
        file = null;
        if (!exports.TryGetValue((kind, name), out var entries)) return "unresolved call";
        var exact = entries.Where(e => e.Types.SequenceEqual(types)).ToList();
        if (exact.Count == 0) return "exported signature mismatch";
        if (exact.Count > 1)
        {
            var paths = exact.Select(e => e.File).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
            var preview = string.Join(" · ", paths.Take(3));
            if (paths.Count > 3) preview += $" · {paths.Count - 3} more files";
            return $"ambiguous exported signature · {exact.Count} definitions · {preview}";
        }
        file = exact[0].File;
        return "matching export · " + file;
    }
}
