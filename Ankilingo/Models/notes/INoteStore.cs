using System;

namespace Ankilingo.Models.notes;

public interface INoteStore
{
    Note? Read(Guid id);
    void Upsert(Note note);
    void Delete(Guid id);
}
