using System;
using PassKeeper.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PassKeeper.ViewModels;

public partial class SettingsViewModel(
    AppSettings current,
    Func<int, int> countExpired,
    Action<AppSettings> save,
    Action<SettingsViewModel> openChangePassword,
    Action close) : ViewModelBase
{
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    [NotifyPropertyChangedFor(nameof(Warning))]
    private decimal? _retentionDays = current.DeletedRetentionDays;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private decimal? _autoLockSeconds = current.AutoLockSeconds;

    [ObservableProperty] private string? _error;
    [ObservableProperty] private string? _passwordStatus;

    public decimal MinimumDays => AppSettings.MinimumRetentionDays;
    public decimal MaximumDays => AppSettings.MaximumRetentionDays;
    public decimal MinimumSeconds => AppSettings.MinimumAutoLockSeconds;
    public decimal MaximumSeconds => AppSettings.MaximumAutoLockSeconds;

    /// <summary>Tells how many items a shorter period would remove right away.</summary>
    public string? Warning => !IsRetentionValid ? null : countExpired((int)RetentionDays!) switch
    {
        0 => null,
        1 => "Saving will permanently delete 1 item that was deleted longer ago than this.",
        var count => $"Saving will permanently delete {count} items that were deleted longer ago than this.",
    };

    private bool IsRetentionValid =>
        RetentionDays is >= AppSettings.MinimumRetentionDays and <= AppSettings.MaximumRetentionDays;

    private bool CanSave => IsRetentionValid
        && AutoLockSeconds is >= AppSettings.MinimumAutoLockSeconds and <= AppSettings.MaximumAutoLockSeconds;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save()
    {
        try
        {
            save(current with
            {
                DeletedRetentionDays = (int)RetentionDays!,
                AutoLockSeconds = (int)AutoLockSeconds!,
            });
            close();
        }
        catch (VaultException e)
        {
            Error = e.Message;
        }
    }

    [RelayCommand]
    private void ChangePassword()
    {
        PasswordStatus = null;
        openChangePassword(this);
    }

    [RelayCommand]
    private void Cancel() => close();
}
