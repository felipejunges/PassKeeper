using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace PassKeeper.Services;

/// <summary>Puts a secret on the clipboard and removes it after <see cref="Lifetime"/>.</summary>
public sealed partial class SecretClipboard : ObservableObject
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(30);

    private readonly Func<IClipboard?> _getClipboard;
    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _elapsed = new();
    private string? _secret;
    private string _title = "";

    [ObservableProperty] private string? _status;

    /// <summary>Share of <see cref="Lifetime"/> left, from 1 down to 0.</summary>
    [ObservableProperty] private double _remaining;

    public SecretClipboard(Func<IClipboard?> getClipboard)
    {
        _getClipboard = getClipboard;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += async (_, _) => await OnTickAsync();
    }

    public bool HoldsSecret => _secret is not null;

    public async Task CopyAsync(string secret, string title)
    {
        if (_getClipboard() is not { } clipboard)
            return;

        _timer.Stop();
        _secret = secret;
        _title = title;
        try
        {
            var item = DataTransferItem.CreateText(secret);
            AddHistoryExclusionHints(item);
            var data = new DataTransfer();
            data.Add(item);
            await clipboard.SetDataAsync(data);
        }
        catch (Exception e)
        {
            _secret = null;
            Remaining = 0;
            Status = $"Could not copy: {e.Message}";
            return;
        }

        _elapsed.Restart();
        UpdateStatus();
        _timer.Start();
    }

    /// <summary>Clears the clipboard, unless the user has copied something else in the meantime.</summary>
    public async Task ClearAsync()
    {
        _timer.Stop();
        if (_secret is not { } secret)
            return;
        _secret = null;
        Status = null;
        Remaining = 0;

        if (_getClipboard() is not { } clipboard)
            return;
        try
        {
            if (await ReadTextAsync(clipboard) is { } current && current != secret)
                return;
            // A copy made during the read above owns the clipboard now.
            if (_secret is null)
                await clipboard.ClearAsync();
        }
        catch (Exception e)
        {
            Status = $"Could not clear the clipboard: {e.Message}";
        }
    }

    // If the content cannot be read, null makes the caller clear it: the safe direction for a secret.
    private static async Task<string?> ReadTextAsync(IClipboard clipboard)
    {
        try
        {
            return await clipboard.TryGetTextAsync().WaitAsync(TimeSpan.FromSeconds(2)) ?? "";
        }
        catch (Exception)
        {
            return null;
        }
    }

    private async Task OnTickAsync()
    {
        if (_elapsed.Elapsed >= Lifetime)
            await ClearAsync();
        else
            UpdateStatus();
    }

    private void UpdateStatus()
    {
        var left = Lifetime - _elapsed.Elapsed;
        Remaining = left / Lifetime;
        Status = $"Password for “{_title}” copied. Clipboard clears in {(int)Math.Ceiling(left.TotalSeconds)} s.";
    }

    // Conventions that ask clipboard managers and cloud clipboards not to keep the value.
    private static void AddHistoryExclusionHints(DataTransferItem item)
    {
        if (OperatingSystem.IsWindows())
        {
            item.Set(DataFormat.CreateBytesPlatformFormat("ExcludeClipboardContentFromMonitorProcessing"), [1]);
            item.Set(DataFormat.CreateBytesPlatformFormat("CanIncludeInClipboardHistory"), new byte[4]);
            item.Set(DataFormat.CreateBytesPlatformFormat("CanUploadToCloudClipboard"), new byte[4]);
        }
        else if (OperatingSystem.IsMacOS())
        {
            item.Set(DataFormat.CreateBytesPlatformFormat("org.nspasteboard.ConcealedType"), [1]);
        }
        else
        {
            item.Set(DataFormat.CreateBytesPlatformFormat("x-kde-passwordManagerHint"), "secret"u8.ToArray());
        }
    }
}
