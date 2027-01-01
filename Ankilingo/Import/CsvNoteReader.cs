using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Ankilingo.Models.Notes;

namespace Ankilingo.Import;

/// <summary>
///     One data row of a note CSV. Values whose column is missing (or, for <see cref="Type" /> and
///     <see cref="DeckName" />, whose cell is empty) are <c>null</c>, meaning "keep what the note has".
/// </summary>
public sealed record CsvNoteRow(
    int LineNumber,
    Guid? Id,
    NoteType? Type,
    string Front,
    string Back,
    string? Notes,
    string? DeckName);

public sealed record CsvImportData(IReadOnlyList<CsvNoteRow> Rows);

/// <summary>
///     Reads notes in the CSV format written by <see cref="Export.NoteCsvExporter" />. Columns are
///     matched by header name, case-insensitively and in any order. Front and Back are required;
///     ID, Template, Notes and Deck are optional. Unknown columns are ignored, and so are rows whose
///     known columns are all blank (such as the rows that only carry the exporter's Info column).
/// </summary>
public static class CsvNoteReader
{
    public const string IdColumn = "ID";
    public const string TemplateColumn = "Template";
    public const string FrontColumn = "Front";
    public const string BackColumn = "Back";
    public const string NotesColumn = "Notes";
    public const string DeckColumn = "Deck";

    public static CsvImportData Read(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string text;
        try
        {
            text = File.ReadAllText(path, Encoding.UTF8);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ImportException($"Could not read the CSV file '{path}'.", ex);
        }

        return Parse(text);
    }

    public static CsvImportData Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        List<(int Line, string[] Fields)> records = ParseRecords(text.TrimStart('﻿'));
        if (records.Count == 0)
            throw new ImportException("The CSV file is empty; expected a header row.");

        Dictionary<string, int> columns = ReadHeader(records[0].Fields);
        int front = columns[FrontColumn];
        int back = columns[BackColumn];
        int? id = columns.TryGetValue(IdColumn, out int idIndex) ? idIndex : null;
        int? template = columns.TryGetValue(TemplateColumn, out int templateIndex) ? templateIndex : null;
        int? notes = columns.TryGetValue(NotesColumn, out int notesIndex) ? notesIndex : null;
        int? deck = columns.TryGetValue(DeckColumn, out int deckIndex) ? deckIndex : null;
        int columnCount = records[0].Fields.Length;
        int[] knownColumns = columns.Values.ToArray();

        var rows = new List<CsvNoteRow>();
        foreach ((int line, string[] fields) in records.Skip(1))
        {
            if (fields.Length != columnCount)
                throw new ImportException(
                    $"Line {line}: expected {columnCount} columns but found {fields.Length}.");
            if (knownColumns.All(index => string.IsNullOrWhiteSpace(fields[index])))
                continue;

            rows.Add(new CsvNoteRow(
                line,
                id is { } i ? ParseId(fields[i], line) : null,
                template is { } t ? ParseType(fields[t], line) : null,
                fields[front],
                fields[back],
                notes is { } n ? fields[n] : null,
                deck is { } d && !string.IsNullOrWhiteSpace(fields[d]) ? fields[d].Trim() : null));
        }

        return new CsvImportData(rows);
    }

    private static Dictionary<string, int> ReadHeader(string[] header)
    {
        string[] known = [IdColumn, TemplateColumn, FrontColumn, BackColumn, NotesColumn, DeckColumn];
        var columns = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < header.Length; index++)
        {
            string name = header[index].Trim();
            string? column = known.FirstOrDefault(k => k.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (column is null)
                continue;
            if (!columns.TryAdd(column, index))
                throw new ImportException($"The CSV header contains the column '{column}' more than once.");
        }

        string[] missing = new[] { FrontColumn, BackColumn }.Where(c => !columns.ContainsKey(c)).ToArray();
        if (missing.Length > 0)
            throw new ImportException(
                $"The CSV header is missing the required column(s) {string.Join(", ", missing)}.");

        return columns;
    }

    private static Guid? ParseId(string value, int line)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        if (Guid.TryParse(value.Trim(), out Guid id) && id != Guid.Empty)
            return id;
        throw new ImportException($"Line {line}: '{value}' is not a valid note ID.");
    }

    private static NoteType? ParseType(string value, int line)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        string name = value.Trim();
        foreach (NoteType type in Enum.GetValues<NoteType>())
        {
            if (type.ToString().Equals(name, StringComparison.OrdinalIgnoreCase))
                return type;
        }

        throw new ImportException(
            $"Line {line}: unknown template '{value}'; expected {string.Join(" or ", Enum.GetNames<NoteType>())}.");
    }

    /// <summary>
    ///     Splits RFC 4180 CSV into records. Quoted fields may contain commas, line breaks and
    ///     doubled quotes. Blank lines are skipped; records end at CRLF or LF.
    /// </summary>
    private static List<(int Line, string[] Fields)> ParseRecords(string text)
    {
        var records = new List<(int, string[])>();
        var fields = new List<string>();
        var field = new StringBuilder();
        int line = 1;
        int recordLine = 1;
        bool inQuotes = false;
        bool fieldWasQuoted = false;

        void EndField()
        {
            fields.Add(field.ToString());
            field.Clear();
            fieldWasQuoted = false;
        }

        void EndRecord()
        {
            EndField();
            if (fields.Count > 1 || fields[0].Length > 0)
                records.Add((recordLine, fields.ToArray()));
            fields.Clear();
        }

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    if (c == '\n')
                        line++;
                    field.Append(c);
                }

                continue;
            }

            switch (c)
            {
                case '"' when field.Length == 0 && !fieldWasQuoted:
                    inQuotes = true;
                    fieldWasQuoted = true;
                    break;
                case '"':
                    throw new ImportException($"Line {line}: unexpected quote inside an unquoted or closed field.");
                case ',':
                    EndField();
                    break;
                case '\r' when i + 1 < text.Length && text[i + 1] == '\n':
                    break;
                case '\n':
                    EndRecord();
                    line++;
                    recordLine = line;
                    break;
                default:
                    if (fieldWasQuoted)
                        throw new ImportException($"Line {line}: unexpected text after a closing quote.");
                    field.Append(c);
                    break;
            }
        }

        if (inQuotes)
            throw new ImportException($"Line {recordLine}: a quoted field is never closed.");

        if (field.Length > 0 || fieldWasQuoted || fields.Count > 0)
            EndRecord();

        return records;
    }
}
