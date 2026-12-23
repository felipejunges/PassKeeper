using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using PassKeeper.Models;
using PassKeeper.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PassKeeper.ViewModels;

public partial class VaultViewModel : ViewModelBase
{
    private readonly Vault _vault;
    private readonly string _settingsPath;
    private readonly SecretClipboard _clipboard;
    private readonly Action<TimeSpan> _setIdleLimit;
    private readonly Action _lockVault;
    private AppSettings _settings = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VisibleEntries), nameof(EmptyMessage))]
    private string? _filter = "";

    // The list control sets this to null while its options are being replaced; null acts as "All groups".
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VisibleEntries), nameof(EmptyMessage))]
    private GroupOption? _selectedGroup = GroupOption.All;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasGroups))]
    private IReadOnlyList<GroupOption> _groupOptions = [GroupOption.All];

    [ObservableProperty] private bool _areMoreOptionsVisible;
    [ObservableProperty] private bool _showDeleted;
    [ObservableProperty] private string? _error;

    /// <summary>The editor, the settings or the password change, shown in place of the list.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsListVisible))]
    private ViewModelBase? _page;

    public VaultViewModel(Vault vault, string settingsPath, SecretClipboard clipboard,
        Action<TimeSpan> setIdleLimit, Action lockVault)
    {
        _vault = vault;
        _settingsPath = settingsPath;
        _clipboard = clipboard;
        _setIdleLimit = setIdleLimit;
        _lockVault = lockVault;

        try
        {
            // If the settings are unreadable this throws before removing anything: the user may have
            // chosen a longer period than the default.
            _settings = AppSettings.Load(settingsPath);
            RemoveExpired();
        }
        catch (VaultException e)
        {
            Error = $"{e.Message} Expired deleted items were not removed.";
        }
        ApplyIdleLimit();
        Refresh();
    }

    public bool IsListVisible => Page is null;

    public bool HasGroups => GroupOptions.Count > 1;

    public IReadOnlyList<VaultEntry> VisibleEntries => ListedEntries
        .Where(entry => SelectedGroup?.Group is not { } group || entry.Group == group)
        .Where(entry => MatchesFilter(entry.Title))
        .OrderBy(entry => entry.Title, StringComparer.CurrentCultureIgnoreCase)
        .ToList();

    public string? EmptyMessage =>
        VisibleEntries.Count > 0 ? null
        : !ListedEntries.Any() ? ShowDeleted
            ? "No deleted items."
            : "No items yet. Select “New item” to add a password."
        : SelectedGroup?.Group is null ? "No title matches the filter."
        : $"No title in “{SelectedGroup.Label}” matches the filter.";

    private IEnumerable<VaultEntry> ListedEntries => ShowDeleted
        ? _vault.Entries.Where(entry => entry.DeletedAt is not null)
        : ActiveEntries;

    private IEnumerable<VaultEntry> ActiveEntries => _vault.Entries.Where(entry => entry.DeletedAt is null);

    // Ignores case and accents, so "cafe" finds "Café".
    private bool MatchesFilter(string title) =>
        string.IsNullOrWhiteSpace(Filter) ||
        CultureInfo.CurrentCulture.CompareInfo.IndexOf(title, Filter.Trim(),
            CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;

    partial void OnShowDeletedChanged(bool value) => Refresh();

    // A filter must not stay active while its control is hidden.
    partial void OnAreMoreOptionsVisibleChanged(bool value)
    {
        if (!value)
            ShowDeleted = false;
    }

    [RelayCommand]
    private void ToggleMoreOptions() => AreMoreOptionsVisible = !AreMoreOptionsVisible;

    [RelayCommand]
    private Task CopyPasswordAsync(VaultEntry entry) =>
        _clipboard.CopyAsync(_vault.Reveal(entry.Password), entry.Title);

    [RelayCommand]
    private void New()
    {
        ShowDeleted = false;
        OpenEditor(null);
    }

    [RelayCommand]
    private void Open(VaultEntry entry) => OpenEditor(entry);

    [RelayCommand]
    private void Restore(VaultEntry entry)
    {
        try
        {
            Error = null;
            SaveEntry(entry with { DeletedAt = null });
        }
        catch (VaultException e)
        {
            Error = e.Message;
        }
    }

    /// <summary>Opens the item with the confirmation already showing.</summary>
    [RelayCommand]
    private void HardDelete(VaultEntry entry) => OpenEditor(entry).IsConfirmingDelete = true;

    [RelayCommand]
    private void OpenSettings() => Page = new SettingsViewModel(_settings,
        days => _vault.Entries.Count(entry => IsExpired(entry, days)), ApplySettings, OpenChangePassword, ClosePage);

    // Returns to the same settings page, so that unsaved changes there are kept.
    private void OpenChangePassword(SettingsViewModel settings) => Page = new ChangePasswordViewModel(_vault,
        onChanged: () =>
        {
            settings.PasswordStatus = "Master password changed.";
            Page = settings;
        },
        close: () => Page = settings);

    [RelayCommand]
    private void Lock() => _lockVault();

    private EntryEditorViewModel OpenEditor(VaultEntry? entry)
    {
        var editor = new EntryEditorViewModel(entry, _vault, entry?.Group ?? SelectedGroup?.Group ?? "",
            GroupNames(ActiveEntries), _settings.DeletedRetentionDays, SaveEntry, RemoveEntry, ClosePage);
        Page = editor;
        return editor;
    }

    private void ClosePage() => Page = null;

    private void ApplySettings(AppSettings settings)
    {
        settings.Save(_settingsPath);
        _settings = settings;
        ApplyIdleLimit();
        Error = null;
        RemoveExpired();
        Refresh();
    }

    private void ApplyIdleLimit() => _setIdleLimit(TimeSpan.FromSeconds(_settings.AutoLockSeconds));

    private void SaveEntry(VaultEntry entry)
    {
        _vault.Save(_vault.Entries.Where(e => e.Id != entry.Id).Append(entry).ToList());
        Refresh();

        // Follow an item saved into another group, so that it does not seem to disappear.
        if (SelectedGroup?.Group is { } group && group != entry.Group)
            SelectedGroup = GroupOptions.FirstOrDefault(option => option.Group == entry.Group) ?? GroupOption.All;
    }

    private void RemoveEntry(VaultEntry entry)
    {
        _vault.Save(_vault.Entries.Where(e => e.Id != entry.Id).ToList());
        Refresh();
    }

    private void RemoveExpired()
    {
        var kept = _vault.Entries.Where(entry => !IsExpired(entry, _settings.DeletedRetentionDays)).ToList();
        if (kept.Count < _vault.Entries.Count)
            _vault.Save(kept);
    }

    private static bool IsExpired(VaultEntry entry, int retentionDays) =>
        entry.DeletedAt is { } deletedAt && DateTimeOffset.UtcNow - deletedAt >= TimeSpan.FromDays(retentionDays);

    private void Refresh()
    {
        var selected = SelectedGroup;
        GroupOptions = BuildGroupOptions(ListedEntries.ToList());
        SelectedGroup = selected is not null && GroupOptions.Contains(selected) ? selected : GroupOption.All;

        OnPropertyChanged(nameof(VisibleEntries));
        OnPropertyChanged(nameof(EmptyMessage));
    }

    // A group exists as long as an item uses it, so there are no empty groups to manage.
    private static IReadOnlyList<string> GroupNames(IEnumerable<VaultEntry> entries) => entries
        .Select(entry => entry.Group)
        .Where(group => group != "")
        .Distinct()
        .Order(StringComparer.CurrentCultureIgnoreCase)
        .ToList();

    private static IReadOnlyList<GroupOption> BuildGroupOptions(IReadOnlyList<VaultEntry> entries)
    {
        var names = GroupNames(entries);
        if (names.Count == 0)
            return [GroupOption.All];

        List<GroupOption> options = [GroupOption.All, .. names.Select(name => new GroupOption(name, name))];
        if (entries.Any(entry => entry.Group == ""))
            options.Add(GroupOption.Ungrouped);
        return options;
    }
}
