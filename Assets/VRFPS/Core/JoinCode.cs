using System;
using System.Text;

namespace VRFPS.Core
{
    /// <summary>Code d'une partie : 6 caractères faciles à dicter (ni 0 ni O, ni 1 ni I ni L).</summary>
    public static class JoinCode
    {
        public const string Alphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";
        public const int Length = 6;

        public static string Create(Func<int, int> random)
        {
            var c = new char[Length];
            for (int i = 0; i < Length; i++) c[i] = Alphabet[random(Alphabet.Length)];
            return new string(c);
        }

        /// <summary>Ne garde que les caractères d'un code, en majuscules, 6 au plus (« abc-234 » → « ABC234 »).</summary>
        public static string Clean(string typed)
        {
            var b = new StringBuilder(Length);
            foreach (var raw in typed ?? "")
            {
                var c = char.ToUpperInvariant(raw);
                if (b.Length < Length && Alphabet.IndexOf(c) >= 0) b.Append(c);
            }
            return b.ToString();
        }

        public static bool IsComplete(string code) => code != null && code.Length == Length && Clean(code) == code;

        /// <summary>« ABC 234 », plus facile à lire et à dicter.</summary>
        public static string Pretty(string code) => IsComplete(code) ? code.Substring(0, 3) + " " + code.Substring(3) : code ?? "";
    }
}
