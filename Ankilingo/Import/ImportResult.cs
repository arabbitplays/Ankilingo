using Ankilingo.Models;

namespace Ankilingo.Import;

public sealed record ImportResult(
    int ImportedNoteCount,
    int ImportedCardCount,
    int SkippedNoteCount,
    int SkippedCardCount);
