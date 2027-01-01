using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Ankilingo.Models.Notes;

namespace Ankilingo.Export;

/// <summary>
///     Writes notes in the CSV format used to move notes between collections. Right of the note
///     columns, after an empty spacer column, an Info column explains the ID and Template columns;
///     the importer ignores both.
/// </summary>
public static class NoteCsvExporter
{
    public const string NoteHeader = "ID,Template,Front,Back,Notes,Deck";
    public const string InfoColumn = "Info";
    public const string Header = NoteHeader + ",," + InfoColumn;
    private const string LineEnding = "\r\n";
    private const int NoteColumnCount = 6;

    /// <summary>The lines of the Info column, one per row below the header.</summary>
    public static readonly IReadOnlyList<string> InfoLines =
    [
        "ID: the note's unique ID. When imported into a collection that has a note with this ID the row updates that note and keeps its learning progress.",
        "ID: leave it empty to create a new note. An ID that is not in the collection also creates a new note, so importing into another collection copies the notes. Each ID may appear only once.",
        $"Template: {string.Join(" or ", Enum.GetNames<NoteType>())} (case-insensitive).",
        "Template: Simple makes one card (front -> back). BothDirections makes two cards (front -> back and back -> front).",
        "Template: leave it empty to keep the current template of an existing note. New notes then use Simple.",
        "Columns right of Deck (this one included) are ignored on import.",
    ];

    public static string BuildCsv(
        IEnumerable<Note> notes,
        IReadOnlyDictionary<Guid, string>? deckNames = null)
    {
        ArgumentNullException.ThrowIfNull(notes);

        IReadOnlyList<Note> noteList = notes.ToList();
        var builder = new StringBuilder();
        builder.Append(Header).Append(LineEnding);

        int rowCount = Math.Max(noteList.Count, InfoLines.Count);
        for (int row = 0; row < rowCount; row++)
        {
            if (row < noteList.Count)
                AppendNote(builder, noteList[row], deckNames);
            else
                builder.Append(',', NoteColumnCount - 1);

            builder
                .Append(",,")
                .Append(Escape(row < InfoLines.Count ? InfoLines[row] : string.Empty))
                .Append(LineEnding);
        }

        return builder.ToString();
    }

    public static void Export(
        string path,
        IEnumerable<Note> notes,
        IReadOnlyDictionary<Guid, string>? deckNames = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(notes);

        File.WriteAllText(path, BuildCsv(notes, deckNames), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    private static void AppendNote(StringBuilder builder, Note note, IReadOnlyDictionary<Guid, string>? deckNames)
    {
        string deckName = deckNames is not null && deckNames.TryGetValue(note.Id, out string? name)
            ? name
            : string.Empty;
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
            .Append(',')
            .Append(Escape(deckName));
    }

    private static string Escape(string? value)
    {
        string text = value ?? string.Empty;
        if (text.IndexOfAny([',', '"', '\r', '\n']) < 0)
            return text;

        return "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }
}
