using Ankilingo.Models.Notes;

namespace Ankilingo.Models.Events.Messages;

/// <summary>Published after a note edit and all resulting card changes have been persisted.</summary>
public sealed record NoteEdited(NoteUpdateResult Result) : EventMessage;
