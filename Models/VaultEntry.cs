using System;

namespace PassKeeper.Models;

public sealed record VaultEntry
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Title { get; init; } = "";
    public string Group { get; init; } = "";
    public string Username { get; init; } = "";
    public string Email { get; init; } = "";
    public ProtectedSecret Password { get; init; } = ProtectedSecret.Empty;
    public string Url { get; init; } = "";
    public string Notes { get; init; } = "";

    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>The last edit. Deleting and restoring do not count.</summary>
    public required DateTimeOffset ModifiedAt { get; init; }

    /// <summary>Set while the item is soft deleted.</summary>
    public DateTimeOffset? DeletedAt { get; init; }

    // The ToString() generated for records would print every field.
    public override string ToString() => Title;
}
