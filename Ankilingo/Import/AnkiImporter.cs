using System;
using System.Text.RegularExpressions;
using Ankilingo.Models.Collections;

namespace Ankilingo.Import;

static partial class ClozeParser
{
    [GeneratedRegex(@"\{\{c\d+::(.*?)\}\}")]
    private static partial Regex ClozeRegex();

    public static string StripCloze(string input) => ClozeRegex().Replace(input, "$1");
}

/// <summary>Facade over the import pipeline: loading, mapping and committing live in separate services.</summary>
public sealed class AnkiImporter : IImporter
{
    private readonly AnkiImportLoader _loader;
    private readonly AnkiImportMapper _mapper;
    private readonly ImportCommitter _committer;
    private readonly AnkiIdMapper _idMapper;

    public AnkiImporter(AnkiImportLoader loader, AnkiImportMapper mapper, ImportCommitter committer, AnkiIdMapper idMapper)
    {
        _loader = loader ?? throw new ArgumentNullException(nameof(loader));
        _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
        _committer = committer ?? throw new ArgumentNullException(nameof(committer));
        _idMapper = idMapper ?? throw new ArgumentNullException(nameof(idMapper));
    }

    public AnkiImportData Import(string path)
    {
        _idMapper.DiscardPending();
        return _loader.Load(path);
    }

    public ImportResult ApplyMappings(AnkiImportData source, Guid? collectionId = null) =>
        collectionId is { } id ? _mapper.Map(source, id) : _mapper.Map(source);

    /// <summary>Maps <paramref name="source" /> into <paramref name="collection" />, reusing its decks by name.</summary>
    public ImportResult ApplyMappings(AnkiImportData source, Collection collection)
    {
        ArgumentNullException.ThrowIfNull(collection);
        return _mapper.Map(source, collection.Id, collection.Decks);
    }

    public ImportDeletionPlan PlanDeletions(Collection collection, ImportResult result) =>
        _committer.PlanDeletions(collection, result);

    public void CommitToCollection(Collection collection, ImportResult result) =>
        _committer.Commit(collection, result, _idMapper);

    public void CommitToCollection(Collection collection, ImportResult result, ImportDeletionPlan deletionPlan) =>
        _committer.Commit(collection, result, deletionPlan, _idMapper);
}
