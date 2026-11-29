using System.Xml.Linq;

namespace NPPE.Tests;

public class FrenchResourceTests
{
    private static string ResxPath()
    {
        // Walk up from the test output folder to the repo root.
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "NPPE.ExamPrep.sln")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "NPPE.Web", "Resources", "SharedResource.fr.resx");
    }

    /// <summary>
    /// The resource compiler keeps only the FIRST of two keys that differ just by letter case
    /// ("Email" / "EMAIL") and silently drops the other (warning MSB3568), so the dropped string
    /// renders in English in French mode. Keys must therefore be unique case-insensitively.
    /// </summary>
    [Fact]
    public void French_resource_keys_are_unique_ignoring_case()
    {
        var dupes = XDocument.Load(ResxPath()).Root!
            .Elements("data")
            .Select(d => (string)d.Attribute("name")!)
            .GroupBy(k => k, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => string.Join(" / ", g))
            .ToList();

        Assert.True(dupes.Count == 0, "Case-variant duplicate keys in fr.resx: " + string.Join("; ", dupes));
    }

    [Fact]
    public void French_values_keep_every_placeholder()
    {
        var bad = XDocument.Load(ResxPath()).Root!
            .Elements("data")
            .Select(d => (Key: (string)d.Attribute("name")!, Value: (string?)d.Element("value") ?? ""))
            .Where(e => Placeholders(e.Key) != Placeholders(e.Value))
            .Select(e => e.Key)
            .ToList();

        Assert.True(bad.Count == 0, "French values missing/adding {n} placeholders: " + string.Join("; ", bad));
    }

    private static string Placeholders(string s) =>
        string.Join(",", System.Text.RegularExpressions.Regex.Matches(s, @"\{\d+\}").Select(m => m.Value).OrderBy(x => x));
}
