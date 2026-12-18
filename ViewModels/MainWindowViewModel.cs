using System;
using System.IO;
using Avalonia.Threading;
using PassKeeper.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace PassKeeper.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    private readonly string _vaultPath;
    private readonly DispatcherTimer _idleTimer;
    private Vault? _vault;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsUnlocked))]
    private ViewModelBase _current;

    public MainWindowViewModel(string vaultPath, SecretClipboard clipboard)
    {
        _vaultPath = vaultPath;
        Clipboard = clipboard;
        _idleTimer = new DispatcherTimer();
        _idleTimer.Tick += (_, _) => Lock();
        _current = CreateUnlockViewModel();
    }

    public SecretClipboard Clipboard { get; }

    public bool IsUnlocked => Current is VaultViewModel;

    /// <summary>Postpones the automatic lock.</summary>
    public void NotifyActivity()
    {
        if (_vault is null)
            return;
        _idleTimer.Stop();
        _idleTimer.Start();
    }

    /// <summary>Forgets the key. A copied password still keeps its 30 seconds on the clipboard.</summary>
    public void Lock()
    {
        _idleTimer.Stop();
        if (_vault is null)
            return;
        _vault.Dispose();
        _vault = null;
        Current = CreateUnlockViewModel();
    }

    private UnlockViewModel CreateUnlockViewModel() => new(_vaultPath, vault =>
    {
        _vault = vault;
        var settingsPath = Path.Combine(Path.GetDirectoryName(_vaultPath)!, "settings.json");
        Current = new VaultViewModel(vault, settingsPath, Clipboard,
            limit => _idleTimer.Interval = limit, Lock);
        NotifyActivity();
    });
}
