using System.Security.Cryptography;
using System.Text;

namespace Energize.Services;

/// <summary>
/// Energize-compatible backup encryption:
/// SHA-256(password) as the AES-256 key, AES-CTR with a random 16-byte IV,
/// serialized as Base64(IV) + Base64(ciphertext).
/// </summary>
public static class EncryptionService
{
    private const int IvLength = 16;

    public static string Encrypt(string plaintext, string password)
    {
        var key = SHA256.HashData(Encoding.UTF8.GetBytes(password));
        var iv = RandomNumberGenerator.GetBytes(IvLength);
        var plaintextBytes = Pad(Encoding.UTF8.GetBytes(plaintext));
        var ciphertext = Transform(plaintextBytes, key, iv);

        return Convert.ToBase64String(iv) + Convert.ToBase64String(ciphertext);
    }

    public static string Decrypt(string encryptedData, string password)
    {
        var trimmed = encryptedData.Trim();
        if (trimmed.Length <= 24)
            throw new InvalidDataException("The encrypted backup is too short.");

        byte[] iv;
        byte[] ciphertext;
        try
        {
            iv = Convert.FromBase64String(trimmed[..24]);
            ciphertext = Convert.FromBase64String(trimmed[24..]);
        }
        catch (FormatException ex)
        {
            throw new InvalidDataException("The encrypted backup is not valid Base64 data.", ex);
        }

        if (iv.Length != IvLength)
            throw new InvalidDataException("The encrypted backup has an invalid IV.");

        var key = SHA256.HashData(Encoding.UTF8.GetBytes(password));
        var paddedPlaintext = Transform(ciphertext, key, iv);
        return Encoding.UTF8.GetString(Unpad(paddedPlaintext));
    }


    private static byte[] Pad(byte[] data)
    {
        var paddingLength = IvLength - (data.Length % IvLength);
        var padded = new byte[data.Length + paddingLength];
        Buffer.BlockCopy(data, 0, padded, 0, data.Length);
        for (var i = data.Length; i < padded.Length; i++)
            padded[i] = (byte)paddingLength;
        return padded;
    }

    private static byte[] Unpad(byte[] data)
    {
        if (data.Length == 0)
            throw new InvalidDataException("The decrypted backup is empty.");

        var paddingLength = data[^1];
        if (paddingLength is < 1 or > IvLength || paddingLength > data.Length)
            throw new InvalidDataException("The backup password is incorrect or the file is corrupted.");

        for (var i = data.Length - paddingLength; i < data.Length; i++)
        {
            if (data[i] != paddingLength)
                throw new InvalidDataException("The backup password is incorrect or the file is corrupted.");
        }

        var result = new byte[data.Length - paddingLength];
        Buffer.BlockCopy(data, 0, result, 0, result.Length);
        return result;
    }
    private static byte[] Transform(byte[] input, byte[] key, byte[] iv)
    {
        var output = new byte[input.Length];
        var counter = (byte[])iv.Clone();

        using var aes = Aes.Create();
        aes.Key = key;
        aes.Mode = CipherMode.ECB;
        aes.Padding = PaddingMode.None;

        for (var offset = 0; offset < input.Length; offset += IvLength)
        {
            var keyStream = aes.EncryptEcb(counter, PaddingMode.None);
            var blockLength = Math.Min(IvLength, input.Length - offset);

            for (var i = 0; i < blockLength; i++)
                output[offset + i] = (byte)(input[offset + i] ^ keyStream[i]);

            IncrementCounter(counter);
        }

        return output;
    }

    private static void IncrementCounter(byte[] counter)
    {
        for (var i = counter.Length - 1; i >= 0; i--)
        {
            if (++counter[i] != 0)
                break;
        }
    }
}
