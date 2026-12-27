using System;
using System.IO;
using System.Security.Cryptography;

namespace VRFPS.Core
{
    /// <summary>
    /// Enregistrements chiffrés : le dépôt est public, on ne les écoute qu'avec le code de la cassette, donné quand on la trouve. AES-256 puis sceau
    /// HMAC-SHA256 ; le sceau couvre aussi le numéro et l'usure, un fichier mis à la place d'un autre est refusé.
    /// </summary>
    public static class TapeCode
    {
        public const int KeyBytes = 32;
        const int Iv = 16, Mac = 32;

        /// <summary>Code de cette cassette dans la liste gardée par le jeu (32 octets chacune, dans l'ordre) ; null : absent.</summary>
        public static byte[] Of(byte[] all, int number)
        {
            if (all == null || number < 1 || all.Length < number * KeyBytes) return null;
            var key = new byte[KeyBytes];
            Buffer.BlockCopy(all, (number - 1) * KeyBytes, key, 0, KeyBytes);
            return key;
        }

        static byte[] Part(byte[] key, string use) { using var h = new HMACSHA256(key); return h.ComputeHash(System.Text.Encoding.ASCII.GetBytes(use)); }

        static byte[] Sign(byte[] key, byte[] data, int length, int number, bool again)
        {
            using var h = new HMACSHA256(Part(key, "sceau"));
            h.TransformBlock(new[] { (byte)number, (byte)(number >> 8), (byte)(again ? 1 : 0) }, 0, 3, null, 0);
            h.TransformFinalBlock(data, 0, length);
            return h.Hash;
        }

        static AesManaged Cipher(byte[] key) => new AesManaged { KeySize = 256, Mode = CipherMode.CBC, Padding = PaddingMode.PKCS7, Key = Part(key, "chiffre") };

        public static byte[] Seal(byte[] plain, byte[] key, int number, bool again)
        {
            using var aes = Cipher(key);
            aes.GenerateIV();
            using var shut = aes.CreateEncryptor();
            var body = shut.TransformFinalBlock(plain, 0, plain.Length);
            var all = new byte[Iv + body.Length + Mac];
            Buffer.BlockCopy(aes.IV, 0, all, 0, Iv);
            Buffer.BlockCopy(body, 0, all, Iv, body.Length);
            Buffer.BlockCopy(Sign(key, all, Iv + body.Length, number, again), 0, all, Iv + body.Length, Mac);
            return all;
        }

        /// <summary>L'enregistrement en clair ; null : mauvais code, ou fichier abîmé.</summary>
        public static byte[] Open(byte[] sealedTape, byte[] key, int number, bool again)
        {
            if (sealedTape == null || key == null || key.Length != KeyBytes || sealedTape.Length < Iv + 16 + Mac) return null;
            int length = sealedTape.Length - Mac, wrong = 0;
            var sign = Sign(key, sealedTape, length, number, again);
            for (int i = 0; i < Mac; i++) wrong |= sign[i] ^ sealedTape[length + i];
            if (wrong != 0) return null;
            using var aes = Cipher(key);
            var iv = new byte[Iv];
            Buffer.BlockCopy(sealedTape, 0, iv, 0, Iv);
            aes.IV = iv;
            try { using var open = aes.CreateDecryptor(); return open.TransformFinalBlock(sealedTape, Iv, length - Iv); }
            catch (CryptographicException) { return null; }
        }
    }
}
