using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading.Tasks;
using PassKeeper.Models;

namespace PassKeeper.Services;

/// <summary>
/// An unlocked vault. Passwords and the master key stay encrypted in memory, and become unreadable on disposal.
/// </summary>
public sealed class Vault : IDisposable
{
    private const int PaddingBlock = 4096;

    // The file is not HTML. Escaping less also avoids the writer's own temporary buffers for most passwords.
    private static readonly JsonWriterOptions WriterOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly string _path;
    private readonly FileStream _instanceLock;
    private VaultCrypto.KdfParameters _kdf;
    private readonly SecretProtector _protector;
    private ProtectedSecret _masterKey;
    private readonly JsonSerializerOptions _jsonOptions;
    private bool _disposed;

    private Vault(string path, FileStream instanceLock, VaultCrypto.KdfParameters kdf,
        SensitiveBuffer masterKey)
    {
        _path = path;
        _instanceLock = instanceLock;
        _kdf = kdf;
        _protector = new SecretProtector();
        _masterKey = _protector.Protect(masterKey.Span);
        _jsonOptions = new JsonSerializerOptions { Converters = { new ProtectedSecretJsonConverter(_protector) } };
    }

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create),
        "PassKeeper", "vault.dat");

    public IReadOnlyList<VaultEntry> Entries { get; private set; } = [];

    public ProtectedSecret Protect(string secret) => _protector.Protect(secret);

    /// <summary>Decrypts one secret. Call it only for a value the user asked for.</summary>
    public string Reveal(ProtectedSecret secret) => _protector.RevealText(secret);

    public static Vault Create(string path, string masterPassword)
    {
        var instanceLock = AcquireLock(path);
        Vault? vault = null;
        try
        {
            if (File.Exists(path))
                throw new VaultException("A vault already exists. Restart the app to unlock it.");

            var kdf = VaultCrypto.KdfParameters.CreateDefault();
            using var masterKey = VaultCrypto.DeriveMasterKey(masterPassword, kdf);
            vault = new Vault(path, instanceLock, kdf, masterKey);
            vault.Save([]);
            return vault;
        }
        catch
        {
            vault?.Dispose();
            instanceLock.Dispose();
            throw;
        }
    }

    public static Vault Open(string path, string masterPassword)
    {
        var instanceLock = AcquireLock(path);
        Vault? vault = null;
        try
        {
            var file = File.ReadAllBytes(path);
            var kdf = VaultCrypto.ReadKdfParameters(file);
            using var masterKey = VaultCrypto.DeriveMasterKey(masterPassword, kdf);
            using var json = VaultCrypto.Decrypt(file, masterKey.Span);
            vault = new Vault(path, instanceLock, kdf, masterKey);
            vault.Entries = JsonSerializer.Deserialize<List<VaultEntry>>(json.Span, vault._jsonOptions) ?? [];
            return vault;
        }
        catch (Exception e)
        {
            vault?.Dispose();
            instanceLock.Dispose();
            throw e switch
            {
                // An authenticated cipher cannot tell these two apart.
                AuthenticationTagMismatchException =>
                    new VaultException("Wrong master password, or the vault file was altered.", e),
                IOException or UnauthorizedAccessException =>
                    new VaultException($"Could not read the vault: {e.Message}", e),
                VaultException => e,
                _ => new VaultException($"Could not open the vault: {e.Message}", e),
            };
        }
    }

    /// <summary>Writes the given entries. <see cref="Entries"/> changes only if the write succeeds.</summary>
    public void Save(IReadOnlyList<VaultEntry> entries)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        using var masterKey = _protector.Reveal(_masterKey);
        Write(entries, masterKey, _kdf);
        Entries = entries;
    }

    /// <summary>
    /// Encrypts the vault again under a new password, with a new salt. Nothing changes if it fails.
    /// Call it on the UI thread, like every other member: only the slow key derivations leave that thread,
    /// so the vault may be saved or locked while they run.
    /// </summary>
    public async Task ChangeMasterPasswordAsync(string currentPassword, string newPassword)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var currentKdf = _kdf;
        using var typedKey = await Task.Run(() => VaultCrypto.DeriveMasterKey(currentPassword, currentKdf));
        ThrowIfLocked();
        using (var masterKey = _protector.Reveal(_masterKey))
        {
            if (!CryptographicOperations.FixedTimeEquals(typedKey.Span, masterKey.Span))
                throw new VaultException("The current master password is wrong.");
        }

        var newKdf = VaultCrypto.KdfParameters.CreateDefault();
        using var newKey = await Task.Run(() => VaultCrypto.DeriveMasterKey(newPassword, newKdf));
        ThrowIfLocked();

        var protectedKey = _protector.Protect(newKey.Span);
        Write(Entries, newKey, newKdf);
        _masterKey = protectedKey;
        _kdf = newKdf;

        void ThrowIfLocked()
        {
            if (_disposed)
                throw new VaultException("The vault was locked before the password could be changed.");
        }
    }

    private void Write(IReadOnlyList<VaultEntry> entries, SensitiveBuffer masterKey, VaultCrypto.KdfParameters kdf)
    {
        using var json = new SensitiveBuffer(PaddingBlock);
        using (var writer = new Utf8JsonWriter(json, WriterOptions))
            JsonSerializer.Serialize(writer, entries, _jsonOptions);

        try
        {
            // JSON ignores trailing spaces, so padding hides the exact content size from anyone who sees the file.
            PrivateFile.WriteAtomically(_path,
                VaultCrypto.Encrypt(json.PadWritten(PaddingBlock, (byte)' '), masterKey.Span, kdf));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new VaultException($"Could not save the vault: {e.Message}", e);
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _protector.Dispose();
        Entries = [];
        _instanceLock.Dispose();
    }

    // Two running instances would silently overwrite each other's changes.
    private static FileStream AcquireLock(string path)
    {
        try
        {
            var directory = Path.GetDirectoryName(path)!;
            if (OperatingSystem.IsWindows())
                Directory.CreateDirectory(directory);
            else
                Directory.CreateDirectory(directory,
                    UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

            return PrivateFile.Open(path + ".lock", FileMode.OpenOrCreate);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new VaultException("The vault is open in another window, or its folder is not accessible.", e);
        }
    }
}
