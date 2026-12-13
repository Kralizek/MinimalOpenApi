using System.Collections.Concurrent;

using MinimalOpenAPI.Samples.AuthenticatedUser.Openapi.Contracts;

namespace MinimalOpenAPI.Samples.AuthenticatedUser;

/// <summary>Thread-safe in-memory note storage for demo purposes.</summary>
public sealed class NoteStore
{
    private readonly ConcurrentDictionary<Guid, Note> _notes = new();

    public Note Add(string owner, string text)
    {
        var note = new Note { Id = Guid.NewGuid(), Owner = owner, Text = text };
        _notes[note.Id] = note;
        return note;
    }

    public Note[] ListByOwner(string owner) => [.. _notes.Values.Where(note => note.Owner == owner)];
}