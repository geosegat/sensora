using System.IO;
using System.Net;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Documents;

namespace MonitorSensores;

/// <summary>One version's entry in the list the site shows.</summary>
public sealed record VersionNotes(Version Version, string Title, IReadOnlyList<string> Changes);

/// <summary>
/// What changed, shown once after an update. The text comes from site/versoes.js, built into the app, so the
/// notes are written in one place and work offline.
/// </summary>
public static class WhatsNew
{
    /// <summary>
    /// The versions to show, newest first: everything after the last one seen. Someone coming from a version
    /// that didn't keep track (<paramref name="lastSeen"/> null) sees only the current one.
    /// </summary>
    public static List<VersionNotes> Since(string? lastSeen, string current)
    {
        if (!Version.TryParse(current, out Version? now)) return [];
        bool known = Version.TryParse(lastSeen, out Version? last);
        return All().Where(n => known ? n.Version > last && n.Version <= now : n.Version == now).ToList();
    }

    public static List<VersionNotes> All()
    {
        using Stream? file = Assembly.GetExecutingAssembly().GetManifestResourceStream("versoes.js");
        if (file is null) return [];
        return Parse(new StreamReader(file).ReadToEnd());
    }

    private const string Quoted = @"""(?:[^""\\]|\\.)*""";

    /// <summary>
    /// Reads the fields used here out of the JavaScript; an entry it can't read is left out. The Portuguese text
    /// comes first in each entry and the English one after "en:"; an entry without English shows in Portuguese.
    /// </summary>
    private static List<VersionNotes> Parse(string js)
    {
        var notes = new List<VersionNotes>();
        foreach (string entry in Regex.Split(js, @"(?=\bv: ""[\d.]+"")"))
        {
            if (!Version.TryParse(Regex.Match(entry, @"^v: ""([\d.]+)""").Groups[1].Value, out Version? version)) continue;
            int english = entry.IndexOf(" en: {", StringComparison.Ordinal);
            string text = english < 0 ? entry : L.English ? entry[english..] : entry[..english];
            Match m = Regex.Match(text, $@"\btitle: (?<title>{Quoted}).*?\bchanges: \[(?<changes>(?:\s*{Quoted},?)*)\s*\]", RegexOptions.Singleline);
            if (!m.Success) continue;
            var changes = Regex.Matches(m.Groups["changes"].Value, Quoted).Select(c => Text(c.Value)).ToList();
            notes.Add(new VersionNotes(version, Text(m.Groups["title"].Value), changes));
        }
        return notes;
    }

    private static string Text(string quoted) => JsonSerializer.Deserialize<string>(quoted) ?? "";

    /// <summary>The notes as text for the dialog, keeping the site's bold; other tags are dropped.</summary>
    public static IEnumerable<Inline> ToInlines(IReadOnlyList<VersionNotes> notes)
    {
        bool first = true;
        foreach (VersionNotes n in notes)
        {
            if (!first) { yield return new LineBreak(); yield return new LineBreak(); }
            first = false;
            yield return new Run(notes.Count > 1 ? $"{n.Version} · {n.Title}" : n.Title) { FontWeight = FontWeights.SemiBold, FontSize = 14 };
            foreach (string change in n.Changes)
            {
                yield return new LineBreak();
                yield return new Run("•  ");
                bool bold = false;
                foreach (string part in Regex.Split(change, "(</?[a-z][^>]*>)"))
                {
                    if (part == "<b>") bold = true;
                    else if (part == "</b>") bold = false;
                    else if (part.Length > 0 && !part.StartsWith('<'))
                        yield return new Run(WebUtility.HtmlDecode(part)) { FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal };
                }
            }
        }
    }
}
