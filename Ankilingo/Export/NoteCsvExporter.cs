using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Ankilingo.Models.notes;

namespace Ankilingo.Export;

/// <summary>Writes notes in the CSV format used to move notes between collections.</summary>
public static class NoteCsvExporter
{
    public const string Header = "ID,Template,Front,Back,Notes";
    private const string LineEnding = "\r\n";

    public static string BuildCsv(IEnumerable<Note> notes)
    {
        ArgumentNullException.ThrowIfNull(notes);

        var builder = new StringBuilder();
        builder.Append(Header).Append(LineEnding);

        foreach (Note note in notes)
        {
            builder
                .Append(Escape(note.Id.ToString()))
                .Append(',')
                .Append(Escape(note.Type.ToString()))
                .Append(',')
                .Append(Escape(note.Frontside))
                .Append(',')
                .Append(Escape(note.Backside))
                .Append(',')
                .Append(Escape(note.Notes))
                .Append(LineEnding);
        }

        return builder.ToString();
    }

    public static void Export(string path, IEnumerable<Note> notes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(notes);

        File.WriteAllText(path, BuildCsv(notes), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    private static string Escape(string? value)
    {
        string text = value ?? string.Empty;
        if (text.IndexOfAny([',', '"', '\r', '\n']) < 0)
            return text;

        return "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }
}
