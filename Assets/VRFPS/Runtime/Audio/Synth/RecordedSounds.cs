#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace VRFPS.Audio.Synth
{
    /// <summary>
    /// Enregistrements réels (Freesound CC0, voir Recorded/CREDITS.md) qui remplacent la synthèse d'un son :
    /// fichiers « &lt;SoundId&gt;_&lt;n&gt;.wav » du dossier <see cref="Folder"/>.
    /// </summary>
    public static class RecordedSounds
    {
        public const string Folder = "Assets/VRFPS/Audio/Recorded";
        /// <summary>Durée maximale d'un enregistrement (s), vent compris.</summary>
        public const float MaxSeconds = 12f;

        /// <summary>Fichiers « &lt;id&gt;_&lt;n&gt;.wav » de ce son, chemins en « / », triés par n ; vide si aucun.</summary>
        public static IReadOnlyList<string> For(SoundId id, IEnumerable<string> files)
        {
            string prefix = id + "_";
            var found = new List<(int n, string path)>();
            foreach (var f in files)
            {
                var path = f.Replace('\\', '/');
                var name = Path.GetFileName(path);
                if (!name.EndsWith(".wav") || !name.StartsWith(prefix)) continue;
                var num = name.Substring(prefix.Length, name.Length - prefix.Length - 4);
                if (num.Length == 0 || !num.All(char.IsDigit)) continue;
                found.Add((int.Parse(num), path));
            }
            return found.OrderBy(x => x.n).Select(x => x.path).ToList();
        }

        /// <summary>Enregistrements de ce son présents sur le disque (vide si le dossier n'existe pas).</summary>
        public static IReadOnlyList<string> OnDisk(SoundId id) =>
            Directory.Exists(Folder) ? For(id, Directory.GetFiles(Folder)) : new List<string>();
    }
}
#endif
