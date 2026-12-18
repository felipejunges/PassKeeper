using System;
using System.IO;
using System.Text.Json;

namespace PassKeeper.Services;

/// <summary>Preferences, kept unencrypted next to the vault. Nothing secret belongs here.</summary>
public sealed record AppSettings
{
    public const int MinimumRetentionDays = 1;
    public const int MaximumRetentionDays = 3650;
    public const int MinimumAutoLockSeconds = 10;
    public const int MaximumAutoLockSeconds = 24 * 60 * 60;

    /// <summary>How long soft deleted items are kept before they are removed for good.</summary>
    public int DeletedRetentionDays { get; init; } = 90;

    /// <summary>How long the vault stays unlocked without any interaction.</summary>
    public int AutoLockSeconds { get; init; } = 5 * 60;

    public static AppSettings Load(string path)
    {
        try
        {
            if (!File.Exists(path))
                return new AppSettings();
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllBytes(path));
            return settings is
            {
                DeletedRetentionDays: >= MinimumRetentionDays and <= MaximumRetentionDays,
                AutoLockSeconds: >= MinimumAutoLockSeconds and <= MaximumAutoLockSeconds,
            }
                ? settings
                : throw new VaultException("The settings file has invalid values.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            throw new VaultException("The settings file could not be read.", e);
        }
    }

    public void Save(string path)
    {
        try
        {
            PrivateFile.WriteAtomically(path, JsonSerializer.SerializeToUtf8Bytes(this));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new VaultException($"Could not save the settings: {e.Message}", e);
        }
    }
}
