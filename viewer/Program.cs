using System.Xml;
using Viewer;

try
{
    string? libraryPath = null;
    if (args is [.., "--library", var path] && args.Length >= 4)
    {
        libraryPath = path;
        args = args[..^2];
    }
    if (args is ["validate", var directory])
        return Validation.Batch(directory, libraryPath == null ? null : Library.Load(libraryPath));
    if (args is not ["render", var input, var output, ..] ||
        (args.Length != 3 && args is not [_, _, _, "--fixture" or "--case", _]) ||
        !Path.GetExtension(output).Equals(".html", StringComparison.OrdinalIgnoreCase))
    {
        Console.Error.WriteLine("Usage: Viewer render INPUT.vtt OUTPUT.html [--fixture TITLE | --case TITLE] [--library PATH] | Viewer validate DIRECTORY [--library PATH]");
        return 2;
    }
    var source = Table.Read(input);
    var model = Table.Parse(source, libraryPath == null ? null : Library.Load(libraryPath));
    var selection = args.Length == 5 ? Selection.Create(model, args[3], args[4]) : null;
    var html = Report.Render(model, selection);
    Validation.Check(source, html, selection);
    var destination = Path.GetFullPath(output);
    if (destination.Equals(Path.GetFullPath(input), StringComparison.OrdinalIgnoreCase))
        throw new InvalidDataException("Input and output must differ.");
    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
    var temp = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
    try {
        File.WriteAllText(temp, html);
        File.Move(temp, destination, true);
    } finally { File.Delete(temp); }
    Console.WriteLine($"Wrote {destination}");
    return 0;
}
catch (Exception ex) when (ex is IOException or InvalidDataException or XmlException or UnauthorizedAccessException or ArgumentException)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}
