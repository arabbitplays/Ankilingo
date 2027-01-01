using Ankilingo.Models.Collections;
using Ankilingo.Models.Decks;

namespace Ankilingo.Import;

/// <summary>
///     The shared back half of every import path. Each importer (Anki package, CSV, ...) reads its
///     own source and maps it to an <see cref="ImportResult" />; from there, reviewing and committing
///     go through this interface and end up in the shared <see cref="ImportCommitter" />.
/// </summary>
public interface IImporter
{
    /// <summary>Lists the cards and notes that committing <paramref name="result" /> would delete.</summary>
    ImportDeletionPlan PlanDeletions(Collection collection, ImportResult result);

    /// <summary>Persists <paramref name="result" /> into <paramref name="collection" />.</summary>
    void CommitToCollection(Collection collection, ImportResult result, ImportDeletionPlan deletionPlan);
}

/// <summary>How the decks of an <see cref="ImportResult" /> combine with decks already in the collection.</summary>
public enum DeckImportMode
{
    /// <summary>
    ///     An imported deck replaces the existing deck with the same id: notes of that deck that are
    ///     missing from the import are deleted (Anki packages are complete deck snapshots).
    /// </summary>
    Replace,

    /// <summary>
    ///     Imported notes are added to, or moved into, their deck; other notes of the deck stay.
    ///     Only cards an imported note no longer generates are deleted (CSV files are partial).
    /// </summary>
    Merge
}

/// <summary>
///     Importer-specific ids created while mapping that only become permanent once the import is
///     committed, such as the Anki id to Guid mapping.
/// </summary>
public interface IImportIdMap
{
    void Commit();
    void DiscardPending();
}
