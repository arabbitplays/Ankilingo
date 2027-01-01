using System;
using Ankilingo.Models.Collections;

namespace Ankilingo.Import;

/// <summary>Imports notes from the CSV format written by the CSV export.</summary>
public sealed class CsvImporter : IImporter
{
    private readonly CsvImportMapper _mapper;
    private readonly ImportCommitter _committer;

    public CsvImporter(CsvImportMapper mapper, ImportCommitter committer)
    {
        _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
        _committer = committer ?? throw new ArgumentNullException(nameof(committer));
    }

    public CsvImportData Load(string path) => CsvNoteReader.Read(path);

    public ImportResult Map(CsvImportData source, Collection collection) => _mapper.Map(source, collection);

    public ImportDeletionPlan PlanDeletions(Collection collection, ImportResult result) =>
        _committer.PlanDeletions(collection, result);

    public void CommitToCollection(Collection collection, ImportResult result) =>
        _committer.Commit(collection, result);

    public void CommitToCollection(Collection collection, ImportResult result, ImportDeletionPlan deletionPlan) =>
        _committer.Commit(collection, result, deletionPlan);
}
