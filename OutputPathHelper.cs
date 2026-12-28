using HostMgd.ApplicationServices;

namespace DrawingQA;

public static class OutputPathHelper
{
    public static string Resolve(Document doc, string defaultBaseName, string extension)
    {
        if (!extension.StartsWith('.'))
            extension = "." + extension;

        var drawingPath = doc.Name;
        var dir = Path.GetDirectoryName(drawingPath);
        var name = Path.GetFileNameWithoutExtension(drawingPath);

        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
            dir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

        if (string.IsNullOrWhiteSpace(name) ||
            name.Equals("Drawing1", StringComparison.OrdinalIgnoreCase))
            name = defaultBaseName;

        foreach (var c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');

        return Path.Combine(dir, name + extension);
    }
}
