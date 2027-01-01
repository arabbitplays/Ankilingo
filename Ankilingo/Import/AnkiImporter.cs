using System;
using System.Text.RegularExpressions;
using Ankilingo.Models.Cards;
using Ankilingo.Models.Collections;
using Ankilingo.Models.Decks;
using Ankilingo.Models.Events;
using Ankilingo.Models.Notes;
using Ankilingo.Models.Scheduling;

namespace Ankilingo.Import;

static partial class ClozeParser
{
    [GeneratedRegex(@"\{\{c\d+::(.*?)\}\}")]
    private static partial Regex ClozeRegex();

    public static string StripCloze(string input) => ClozeRegex().Replace(input, "$1");
}

// Compatibility facade. Loading, mapping, and committing live in separate services.
public sealed class AnkiImporter
{
    private readonly AnkiImportLoader _loader;
    private readonly AnkiImportMapper _mapper;
    private readonly ImportCommitter _committer;
    private readonly AnkiIdMapper _idMapper;

    public AnkiImporter(AnkiImportLoader loader, AnkiImportMapper mapper, ImportCommitter committer, AnkiIdMapper idMapper)
    {
        _loader = loader;
        _mapper = mapper;
        _committer = committer;
        _idMapper = idMapper;
    }

    public AnkiImporter(ProgressService progressService, AnkiIdMapper idMapper,
        IDeckStore deckStore, INoteStore noteStore, ICardStore cardStore,
        EventMessageQueue? eventQueue = null)
        : this(new AnkiImportLoader(), new AnkiImportMapper(progressService, idMapper),
            new ImportCommitter(idMapper, deckStore, noteStore, cardStore, eventQueue), idMapper)
    {
    }

    public AnkiImportData Import(string path)
    {
        _idMapper.DiscardPending();
        return _loader.Load(path);
    }

    public ImportResult ApplyMappings(AnkiImportData source, Guid? collectionId = null) =>
        collectionId is { } id ? _mapper.Map(source, id) : _mapper.Map(source);

    public ImportDeletionPlan PlanDeletions(Collection collection, ImportResult result) =>
        _committer.PlanDeletions(collection, result);

    public void CommitToCollection(Collection collection, ImportResult result) => _committer.Commit(collection, result);

    public void CommitToCollection(Collection collection, ImportResult result, ImportDeletionPlan deletionPlan) =>
        _committer.Commit(collection, result, deletionPlan);
}
