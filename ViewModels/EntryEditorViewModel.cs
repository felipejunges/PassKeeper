using System;
using System.Collections.Generic;
using System.Linq;
using PassKeeper.Models;
using PassKeeper.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PassKeeper.ViewModels;

public partial class EntryEditorViewModel(
    VaultEntry? original,
    Vault vault,
    string initialGroup,
    IReadOnlyList<string> groups,
    int retentionDays,
    Action<VaultEntry> save,
    Action<VaultEntry> remove,
    Action close) : ViewModelBase
{
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string? _title = original?.Title ?? "";

    [ObservableProperty] private string? _group = initialGroup;
    [ObservableProperty] private string? _username = original?.Username ?? "";
    [ObservableProperty] private string? _email = original?.Email ?? "";
    [ObservableProperty] private string? _password = original is null ? "" : vault.Reveal(original.Password);
    [ObservableProperty] private string? _url = original?.Url ?? "";
    [ObservableProperty] private string? _notes = original?.Notes ?? "";
    [ObservableProperty] private bool _isConfirmingDelete;
    [ObservableProperty] private string? _error;

    /// <summary>Existing groups, offered as suggestions. Typing any other name creates a group.</summary>
    public IReadOnlyList<string> Groups => groups;

    public bool IsExisting => original is not null;
    public bool IsDeleted => original?.DeletedAt is not null;
    public string Heading => IsDeleted ? "Deleted item" : IsExisting ? "Edit item" : "New item";

    public string DeleteText => IsDeleted ? "Hard delete now" : "Delete";
    public string DeleteQuestion => IsDeleted
        ? "Delete permanently? This cannot be undone."
        : $"Delete this item? You can restore it for {retentionDays} days.";

    /// <summary>The recorded dates, leaving out those that do not apply.</summary>
    public string Dates => string.Join("  ·  ", new[]
    {
        Describe("Created", original?.CreatedAt),
        Describe("Modified", original?.ModifiedAt),
        Describe("Deleted", original?.DeletedAt),
        Describe("Kept until", original?.DeletedAt?.AddDays(retentionDays)),
    }.OfType<string>());

    private static string? Describe(string label, DateTimeOffset? date) =>
        date is { } value ? $"{label} {value.ToLocalTime():g}" : null;

    private bool CanSave => !IsDeleted && !string.IsNullOrWhiteSpace(Title);

    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save()
    {
        var now = DateTimeOffset.UtcNow;
        Persist(() => save((original ?? new VaultEntry { CreatedAt = now, ModifiedAt = now }) with
        {
            Title = Title!.Trim(),
            Group = NormalizeGroup(Group),
            Username = Username ?? "",
            Email = Email ?? "",
            Password = vault.Protect(Password ?? ""),
            Url = Url ?? "",
            Notes = Notes ?? "",
            ModifiedAt = now,
        }));
    }

    [RelayCommand]
    private void AskDelete() => IsConfirmingDelete = true;

    [RelayCommand]
    private void KeepItem() => IsConfirmingDelete = false;

    [RelayCommand]
    private void Delete() => Persist(() =>
    {
        if (IsDeleted)
            remove(original!);
        else
            save(original! with { DeletedAt = DateTimeOffset.UtcNow });
    });

    [RelayCommand]
    private void Restore() => Persist(() => save(original! with { DeletedAt = null }));

    [RelayCommand]
    private void Cancel() => close();

    // Typing "work" when "Work" exists means the existing group, not a second one.
    private string NormalizeGroup(string? name)
    {
        var trimmed = name?.Trim() ?? "";
        return groups.FirstOrDefault(g => g.Equals(trimmed, StringComparison.CurrentCultureIgnoreCase)) ?? trimmed;
    }

    private void Persist(Action action)
    {
        try
        {
            action();
            close();
        }
        catch (VaultException e)
        {
            Error = e.Message;
        }
    }
}
