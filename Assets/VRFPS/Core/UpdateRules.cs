using System;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Une version publiée : son numéro, sa page, et le fichier pour cet appareil.</summary>
    public sealed class Release
    {
        public string Version, Page, File, Sha256;
        public long Size;
        /// <summary>Sommaire des blocs, pour ne télécharger que ce qui a changé ; null : absent, tout se télécharge.</summary>
        public string Blocks, BlocksSha256;
    }

    /// <summary>Lecture de la réponse de GitHub et comparaison des versions, sans réseau.</summary>
    public static class UpdateRules
    {
        /// <summary>« -PC.zip » est pris : c'est le petit passage que reçoivent les versions 0.6.3 et d'avant (tools/passage).</summary>
        public const string PhoneFile = ".apk", ComputerFile = "-Windows.zip", BlocksFile = ".blocs";

        [Serializable] class Answer { public string tag_name, html_url; public Asset[] assets; }
        [Serializable] class Asset { public string name, digest, browser_download_url; public long size; }

        /// <summary>« v0.3.0 » ou « 0.3 » ; null si ce n'est pas un numéro.</summary>
        public static Version Number(string text) =>
            System.Version.TryParse((text ?? "").Trim().TrimStart('v', 'V'), out var v) ? new Version(v.Major, v.Minor, Mathf.Max(0, v.Build)) : null;

        public static bool Newer(string there, string here) => Number(there) is Version t && Number(here) is Version h && t > h;

        /// <summary>Numéro qu'Android compare avant d'installer par-dessus : 0.3.1 donne 301.</summary>
        public static int Code(string version) => Number(version) is Version v ? v.Major * 10000 + v.Minor * 100 + v.Build : 1;

        /// <summary>« 22,0 Mo ».</summary>
        public static string Megabytes(long bytes) => (bytes / 1048576.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') + " Mo";

        /// <summary>« (3 Mo) » ; rien tant qu'on ne sait pas.</summary>
        public static string Weight(long bytes) => bytes <= 0 ? "" : bytes < 1 << 20 ? " (moins de 1 Mo)" : $" ({(bytes + (1 << 19)) >> 20} Mo)";

        /// <summary>null si la réponse est illisible, sans fichier pour cet appareil, ou si le fichier n'a pas d'empreinte ou vient d'ailleurs.</summary>
        public static Release Read(string json, bool phone, string source)
        {
            Answer a;
            try { a = JsonUtility.FromJson<Answer>(json); }
            catch (ArgumentException) { return null; }
            if (a?.assets == null || Number(a.tag_name) == null) return null;
            foreach (var f in a.assets)
            {
                if (f.name == null || !f.name.EndsWith(phone ? PhoneFile : ComputerFile, StringComparison.OrdinalIgnoreCase)) continue;
                const string kind = "sha256:";
                if (f.digest == null || !f.digest.StartsWith(kind) || f.digest.Length != kind.Length + 64) return null;
                if (f.browser_download_url == null || !f.browser_download_url.StartsWith(source, StringComparison.Ordinal)) return null;
                var found = new Release { Version = Number(a.tag_name).ToString(3), Page = a.html_url, File = f.browser_download_url, Sha256 = f.digest.Substring(kind.Length).ToLowerInvariant(), Size = f.size };
                foreach (var b in a.assets)
                    if (b.name == f.name + BlocksFile && b.digest != null && b.digest.StartsWith(kind) && b.digest.Length == kind.Length + 64 && b.browser_download_url == f.browser_download_url + BlocksFile)
                        (found.Blocks, found.BlocksSha256) = (b.browser_download_url, b.digest.Substring(kind.Length).ToLowerInvariant());
                return found;
            }
            return null;
        }
    }
}
