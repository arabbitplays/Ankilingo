using Ankilingo.Models.notes;

namespace Ankilingo.Models.events;

/// <summary>Published after a note edit and all resulting card changes have been persisted.</summary>
public sealed record NoteEdited(NoteUpdateResult Result) : EventMessage;
