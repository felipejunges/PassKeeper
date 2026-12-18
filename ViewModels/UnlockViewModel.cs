using System;
using System.IO;
using System.Threading.Tasks;
using PassKeeper.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PassKeeper.ViewModels;

public partial class UnlockViewModel(string vaultPath, Action<Vault> onUnlocked) : ViewModelBase
{
    [ObservableProperty] private string _password = "";
    [ObservableProperty] private string _confirmation = "";
    [ObservableProperty] private string? _error;

    public bool IsNew { get; } = !File.Exists(vaultPath);
    public string Heading => IsNew ? "Create your vault" : "Unlock your vault";
    public string SubmitText => IsNew ? "Create vault" : "Unlock";

    [RelayCommand]
    private async Task SubmitAsync()
    {
        Error = IsNew ? NewMasterPassword.Check(Password, Confirmation) : null;
        if (Error is not null)
            return;

        ProcessHardening.Apply();
        try
        {
            var password = Password;
            // Argon2id is slow on purpose; keep it off the UI thread.
            var vault = await Task.Run(() =>
                IsNew ? Vault.Create(vaultPath, password) : Vault.Open(vaultPath, password));
            onUnlocked(vault);
        }
        catch (VaultException e)
        {
            Error = e.Message;
        }
        finally
        {
            Password = "";
            Confirmation = "";
        }
    }
}
