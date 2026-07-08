using System.Security.Cryptography;
using System.Text;
using LiteDB;
using Microsoft.AspNetCore.Cryptography.KeyDerivation;
using PassKeeper.Gtk.Models;

namespace PassKeeper.Gtk.Services.Migrations;

// Migra as senhas dos itens do esquema antigo (AES-256-CBC, sem autenticação, chave
// derivada com perda de entropia) para o novo esquema (AES-256-GCM, autenticado,
// chave de 32 bytes gerada por CSPRNG e usada sem conversão para char[]/string).
public class MigrationV3 : IDbMigration
{
    public int TargetVersion => 3;

    private const int LegacyKeySizeBytes = 32;
    private const int LegacyIvSizeBytes = 16;
    private const int LegacySaltSizeBytes = 16;
    private const int LegacyIterations = 100_000;

    private const int NewKeySizeBytes = 32;

    public void Apply(LiteDatabase db)
    {
        var configuration = db.GetCollection<AppConfiguration>("configuration");
        var items = db.GetCollection<Item>("items");

        var oldKeyConfig = configuration.FindOne(c => c.Key == "PasswordsKey");
        if (oldKeyConfig?.Value is not byte[] oldKeyBytes)
            return; // nenhuma chave legada: não há senhas de itens para reencriptar

        var legacyPassword = Encoding.UTF8.GetChars(oldKeyBytes);
        var newKey = RandomNumberGenerator.GetBytes(NewKeySizeBytes);

        // carrega os ids e depois cada doc, pois ocorre problema se items da lista são modificados dentro do loop
        var ids = items.FindAll().Select(x => x.Id).ToList();

        foreach (var id in ids)
        {
            var item = items.FindById(id);
            if (item?.Password is null)
                continue;

            var plainText = LegacyDecrypt(item.Password, legacyPassword);
            item.Password = AesEncryption.Encrypt(plainText, newKey);
            items.Update(item);
        }

        // AppConfiguration não tem [BsonId], então Upsert sempre insere um novo documento
        // em vez de substituir o existente; removemos a(s) entrada(s) antiga(s) explicitamente.
        configuration.DeleteMany(c => c.Key == "PasswordsKey");
        configuration.Insert(new AppConfiguration("PasswordsKey", newKey));
    }

    // Reimplementação do esquema antigo de AesEncryption, mantida apenas para conseguir
    // ler dados existentes durante esta migração única.
    private static string LegacyDecrypt(byte[] combined, char[] password)
    {
        var salt = new byte[LegacySaltSizeBytes];
        Buffer.BlockCopy(combined, 0, salt, 0, salt.Length);

        var iv = new byte[LegacyIvSizeBytes];
        Buffer.BlockCopy(combined, salt.Length, iv, 0, iv.Length);

        var cipherBytes = new byte[combined.Length - salt.Length - iv.Length];
        Buffer.BlockCopy(combined, salt.Length + iv.Length, cipherBytes, 0, cipherBytes.Length);

        var key = KeyDerivation.Pbkdf2(
            password: Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(password)),
            salt: salt,
            prf: KeyDerivationPrf.HMACSHA256,
            iterationCount: LegacyIterations,
            numBytesRequested: LegacyKeySizeBytes);

        using var aes = Aes.Create();
        aes.Key = key;
        aes.IV = iv;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;

        using var ms = new MemoryStream(cipherBytes);
        using var decryptor = aes.CreateDecryptor(aes.Key, aes.IV);
        using var cs = new CryptoStream(ms, decryptor, CryptoStreamMode.Read);
        using var sr = new StreamReader(cs, Encoding.UTF8);
        return sr.ReadToEnd();
    }
}
