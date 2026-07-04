using System.Security.Cryptography;
using System.Text;
using LiteDB;
using Microsoft.AspNetCore.Cryptography.KeyDerivation;
using PassKeeper.Gtk.Models;
using PassKeeper.Gtk.Services.Migrations;

namespace PassKeeper.Tests.Services;

public class MigrationV3Tests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"passkeeper-migration-test-{Guid.NewGuid():N}.db");

    [Fact]
    public void Apply_ReencryptsLegacyPasswords_AndTheyDecryptCorrectlyWithNewScheme()
    {
        const string masterPassword = "MasterPassword123!";
        const string plainItemPassword = "S3nhaSuperSecreta!";

        var legacyKeyBytes = Guid.NewGuid().ToByteArray();
        var legacyKeyChars = Encoding.UTF8.GetChars(legacyKeyBytes);
        var itemId = Guid.NewGuid();

        // Arrange: seed a database that looks like one created by the old (pre-fix) code:
        // legacy AES-CBC ciphertext + raw legacy key stored under "PasswordsKey".
        using (var db = new LiteDatabase(new ConnectionString { Filename = _dbPath, Password = masterPassword }))
        {
            var items = db.GetCollection<Item>("items");
            items.Insert(new Item
            {
                Id = itemId,
                Title = "Test Item",
                Password = LegacyEncrypt(plainItemPassword, legacyKeyChars),
                ModifiedAt = DateTime.Now
            });

            var configuration = db.GetCollection<AppConfiguration>("configuration");
            configuration.Insert(new AppConfiguration("PasswordsKey", legacyKeyBytes));
        }

        // Act: run the migration exactly as ValidateAndUpgrade would.
        using (var db = new LiteDatabase(new ConnectionString { Filename = _dbPath, Password = masterPassword }))
        {
            new MigrationV3().Apply(db);
        }

        // Assert: the item's password now decrypts correctly through the new AES-GCM scheme
        // using the freshly generated key stored in configuration.
        using (var db = new LiteDatabase(new ConnectionString { Filename = _dbPath, Password = masterPassword }))
        {
            var configuration = db.GetCollection<AppConfiguration>("configuration");
            var newKeyConfig = configuration.FindOne(c => c.Key == "PasswordsKey");
            var newKey = Assert.IsType<byte[]>(newKeyConfig.Value);

            Assert.NotEqual(legacyKeyBytes, newKey);

            var items = db.GetCollection<Item>("items");
            var item = items.FindById(itemId);

            var decrypted = PassKeeper.Gtk.Services.AesEncryption.Decrypt(item.Password!, newKey);
            Assert.Equal(plainItemPassword, decrypted);
        }
    }

    // Mirrors the pre-fix AesEncryption implementation (AES-256-CBC, PBKDF2-HMACSHA256),
    // used only to seed legacy-format data for this test.
    private static byte[] LegacyEncrypt(string plainText, char[] password)
    {
        const int keySizeBytes = 32;
        const int ivSizeBytes = 16;
        const int saltSizeBytes = 16;
        const int iterations = 100_000;

        var salt = new byte[saltSizeBytes];
        RandomNumberGenerator.Fill(salt);

        var key = KeyDerivation.Pbkdf2(
            password: Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(password)),
            salt: salt,
            prf: KeyDerivationPrf.HMACSHA256,
            iterationCount: iterations,
            numBytesRequested: keySizeBytes);

        using var aes = Aes.Create();
        aes.Key = key;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;

        var iv = new byte[ivSizeBytes];
        RandomNumberGenerator.Fill(iv);
        aes.IV = iv;

        using var ms = new MemoryStream();
        using (var encryptor = aes.CreateEncryptor(aes.Key, aes.IV))
        using (var cs = new CryptoStream(ms, encryptor, CryptoStreamMode.Write))
        using (var sw = new StreamWriter(cs, Encoding.UTF8))
        {
            sw.Write(plainText);
        }

        var cipherBytes = ms.ToArray();
        var result = new byte[salt.Length + iv.Length + cipherBytes.Length];
        Buffer.BlockCopy(salt, 0, result, 0, salt.Length);
        Buffer.BlockCopy(iv, 0, result, salt.Length, iv.Length);
        Buffer.BlockCopy(cipherBytes, 0, result, salt.Length + iv.Length, cipherBytes.Length);
        return result;
    }

    public void Dispose()
    {
        if (File.Exists(_dbPath))
            File.Delete(_dbPath);
    }
}
