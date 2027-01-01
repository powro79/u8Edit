using EditorIntegration;
using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Modes;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto;

namespace U8Edit
{
    internal sealed class CryptoOptions
    {
        public string Algorithm = "AES-256-GCM", KeyMode = "Password (PBKDF2)", KeyFormat = "Base64", OutputFormat = "Base64", Secret = "", IV = "", Salt = "", Tag = "", AssociatedData = "", Padding = "PKCS7", Prf = "SHA256";
        public int Iterations = 600000, TagBytes = 16;
        public bool Gcm => Algorithm == "AES-256-GCM";
        public int KeySize => Algorithm == "DES" ? 8 : Algorithm == "Triple DES" ? 24 : Algorithm == "AES-128-CBC" ? 16 : 32;
        public int IvSize => Gcm ? 12 : KeySize == 8 || KeySize == 24 ? 8 : 16;

        public static readonly string[] Algorithms =
        {
            "AES-256-GCM",
            "AES-128-CBC",
            "AES-256-CBC",
            "Triple DES",
            "DES"
        };
    }

    internal static class Crypto
    {
        public static byte[] Decode(string value, string format)
        {
            if (format == "UTF-8")
                return Transforms.Utf8.GetBytes(value);
            if (format == "Base64")
                return Convert.FromBase64String(value);
            string hex = string.Concat(value.Where(c => !char.IsWhiteSpace(c)));
            if (hex.Length % 2 != 0 || hex.Any(c => !Uri.IsHexDigit(c)))
                throw new FormatException(Ui.Text["Crypto.InvalidHex"]);
            byte[] b = new byte[hex.Length / 2];
            for (int i = 0; i < b.Length; i++)
                b[i] = Convert.ToByte(hex.Substring(2 * i, 2), 16);
            return b;
        }

        public static string Encode(byte[] b, string format) => format == "Base64" ? Convert.ToBase64String(b) : BitConverter.ToString(b).Replace("-", "");
        static byte[] Parameter(ref string field, int size, bool generate, string name)
        {
            if (generate && field.Trim().Length == 0)
            {
                var data = new byte[size];
                using (var rng = RandomNumberGenerator.Create())
                    rng.GetBytes(data);
                field = Encode(data, "Hex");
                return data;
            }

            var b = Decode(field, "Hex");
            if (name == "Nonce" && b.Length >= 8 && b.Length <= 128)
                return b;
            if (name == "Salt" ? b.Length < 8 || b.Length > 1024 : b.Length != size)
                throw new FormatException(name == "Salt" ? Ui.Text["Crypto.SaltLength"] :
                    name == "Nonce" ? Ui.Text["Crypto.NonceLength"] :
                    Ui.Text.Format(name == "IV" ? "Crypto.IvLength" : "Crypto.TagLength", size));
            return b;
        }

        public static string Transform(string input, CryptoOptions o, bool encrypt)
        {
            if (!CryptoOptions.Algorithms.Contains(o.Algorithm))
                throw new ArgumentException(Ui.Text["Crypto.Unsupported"]);
            if (o.Secret.Length == 0)
                throw new FormatException(Ui.Text["Crypto.Secret"]);
            byte[] key = null, data = null, output = null;
            try
            {
                if (o.KeyMode == "Raw key")
                    key = Decode(o.Secret, o.KeyFormat);
                else
                {
                    if (o.Iterations < 1 || o.Iterations > 10000000)
                        throw new FormatException(Ui.Text["Crypto.IterationsRange"]);
                    var salt = Parameter(ref o.Salt, 16, encrypt, "Salt");
                    using (var kdf = new Rfc2898DeriveBytes(o.Secret, salt, o.Iterations, new HashAlgorithmName(o.Prf)))
                        key = kdf.GetBytes(o.KeySize);
                }

                if (key.Length != o.KeySize && !(o.Algorithm == "Triple DES" && key.Length == 16))
                    throw new FormatException(Ui.Text.Format(o.Algorithm == "Triple DES" ?
                        "Crypto.TripleLength" : "Crypto.KeyLength", o.KeySize));
                byte[] iv = Parameter(ref o.IV, o.IvSize, encrypt, o.Gcm ? "Nonce" : "IV");
                data = encrypt ? Transforms.Utf8.GetBytes(input) : Decode(input, o.OutputFormat);
                if (o.Gcm)
                {
                    if (o.TagBytes < 12 || o.TagBytes > 16)
                        throw new FormatException(Ui.Text["Crypto.GcmLength"]);
                    var g = new GcmBlockCipher(new AesEngine());
                    g.Init(encrypt, new AeadParameters(new KeyParameter(key), o.TagBytes * 8, iv, Decode(o.AssociatedData, "Hex")));
                    byte[] tag = encrypt ? null : Parameter(ref o.Tag, o.TagBytes, false, "Authentication tag");
                    int size = data.Length + (encrypt ? 0 : o.TagBytes);
                    output = new byte[g.GetOutputSize(size)];
                    int n = g.ProcessBytes(data, 0, data.Length, output, 0);
                    if (!encrypt)
                        n += g.ProcessBytes(tag, 0, tag.Length, output, n);
                    n += g.DoFinal(output, n);
                    if (encrypt)
                    {
                        o.Tag = Encode(g.GetMac(), "Hex");
                        return Encode(output.Take(n - o.TagBytes).ToArray(), o.OutputFormat);
                    }

                    return Transforms.Utf8.GetString(output, 0, n);
                }

                using (SymmetricAlgorithm a = o.Algorithm == "DES" ? (SymmetricAlgorithm)DES.Create() : o.Algorithm == "Triple DES" ? (SymmetricAlgorithm)TripleDES.Create() : Aes.Create())
                {
                    a.Mode = CipherMode.CBC;
                    a.Padding = o.Padding == "None" ? PaddingMode.None : PaddingMode.PKCS7;
                    a.Key = key;
                    a.IV = iv;
                    using (var transform = encrypt ? a.CreateEncryptor() : a.CreateDecryptor())
                        output = transform.TransformFinalBlock(data, 0, data.Length);
                }

                return encrypt ? Encode(output, o.OutputFormat) : Transforms.Utf8.GetString(output);
            }
            catch (InvalidCipherTextException)
            {
                throw new FormatException(Ui.Text["Crypto.Authentication"]);
            }
            catch (CryptographicException)
            {
                throw new FormatException(Ui.Text["Crypto.Failure"]);
            }
            finally
            {
                if (key != null)
                    Array.Clear(key, 0, key.Length);
                if (data != null)
                    Array.Clear(data, 0, data.Length);
                if (output != null)
                    Array.Clear(output, 0, output.Length);
            }
        }
    }
}
