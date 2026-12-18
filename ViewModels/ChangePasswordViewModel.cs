using System;
using System.Threading.Tasks;
using PassKeeper.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PassKeeper.ViewModels;

public partial class ChangePasswordViewModel(Vault vault, Action onChanged, Action close) : ViewModelBase
{
    [ObservableProperty] private string? _currentPassword = "";
    [ObservableProperty] private string? _newPassword = "";
    [ObservableProperty] private string? _confirmation = "";
    [ObservableProperty] private string? _error;

    [RelayCommand]
    private async Task SubmitAsync()
    {
        var current = CurrentPassword ?? "";
        var replacement = NewPassword ?? "";
        Error = current == "" ? "Enter your current master password."
            : NewMasterPassword.Check(replacement, Confirmation ?? "")
              ?? (replacement == current ? "The new password is the same as the current one." : null);
        if (Error is not null)
            return;

        try
        {
            await vault.ChangeMasterPasswordAsync(current, replacement);
            NewPassword = "";
            Confirmation = "";
            onChanged();
        }
        catch (VaultException e)
        {
            Error = e.Message;
        }
        finally
        {
            CurrentPassword = "";
        }
    }

    [RelayCommand]
    private void Cancel() => close();
}
