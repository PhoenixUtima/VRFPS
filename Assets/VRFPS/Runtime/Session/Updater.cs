using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Session
{
    /// <summary>
    /// Mise à jour du jeu depuis les versions publiées sur GitHub. PC (casque ou clavier) : l'archive est téléchargée, vérifiée, puis un petit
    /// script remplace les fichiers une fois le jeu fermé et le relance. Téléphone : le navigateur télécharge l'appli, Android l'installe.
    /// </summary>
    public static class Updater
    {
        public const string Depot = "PhoenixUtima/VRFPS";
        public const string Silent = "Impossible de chercher une mise à jour. Vérifie ta connexion Internet.";
        const string LocalOption = "-maj-essai";

        /// <summary>Page des versions, à ouvrir dans un navigateur.</summary>
        public static string Page => "https://github.com/" + Depot + "/releases";

        /// <summary>« -maj-essai http://127.0.0.1:port » : essai complet sur ce PC, sans rien publier. Seulement une adresse de ce PC.</summary>
        static string Local
        {
            get
            {
                var args = Environment.GetCommandLineArgs() ?? Array.Empty<string>();
                int i = Array.IndexOf(args, LocalOption);
                return i >= 0 && i + 1 < args.Length && Uri.TryCreate(args[i + 1], UriKind.Absolute, out var u) && u.Host == "127.0.0.1" ? args[i + 1].TrimEnd('/') : null;
            }
        }

        /// <summary>Essai demandé : la mise à jour part toute seule à l'ouverture du menu.</summary>
        public static bool Rehearsal => Local != null;

        public readonly struct Answer
        {
            /// <summary>Version plus récente que celle-ci ; null : aucune.</summary>
            public readonly Release Found;
            public readonly string Error;
            /// <summary>Les versions ne se lisent pas sans compte (dépôt privé) ou aucune n'est publiée : seule la page peut servir.</summary>
            public readonly bool PageOnly;
            public Answer(Release found, string error, bool pageOnly) { Found = found; Error = error; PageOnly = pageOnly; }
        }

        static readonly HttpClient s_http = Client();

        static HttpClient Client()
        {
            var c = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            c.DefaultRequestHeaders.UserAgent.ParseAdd("game-updater/1.0");
            return c;
        }

        /// <summary>Ne lance jamais d'erreur : elle rend une raison à montrer.</summary>
        public static Task<Answer> Check()
        {
            string local = Local, here = Application.version;
            bool phone = Application.isMobilePlatform;
            string url = local != null ? local + "/latest" : "https://api.github.com/repos/" + Depot + "/releases/latest";
            string source = local ?? "https://github.com/" + Depot + "/releases/download/";
            return Task.Run(async () =>
            {
                try
                {
                    using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                    using var r = await s_http.GetAsync(url, limit.Token).ConfigureAwait(false);
                    if (r.StatusCode == HttpStatusCode.NotFound) return new Answer(null, null, true);
                    if (!r.IsSuccessStatusCode) return new Answer(null, Silent, false);
                    var release = UpdateRules.Read(await r.Content.ReadAsStringAsync().ConfigureAwait(false), phone, source);
                    if (release == null) return new Answer(null, null, true);
                    return new Answer(UpdateRules.Newer(release.Version, here) ? release : null, null, false);
                }
                catch (Exception e) when (e is HttpRequestException || e is OperationCanceledException || e is IOException) { return new Answer(null, Silent, false); }
            });
        }

        static string Work => Path.Combine(Path.GetTempPath(), "VRFPS-maj");

        /// <summary>Télécharge, vérifie et ouvre l'archive ; rend la raison d'un échec, ou null.</summary>
        public static Task<string> Fetch(Release release, Action<float> progress, CancellationToken stop)
        {
            string work = Work;
            return Task.Run(async () =>
            {
                try
                {
                    if (Directory.Exists(work)) Directory.Delete(work, true);
                    Directory.CreateDirectory(work);
                    string zip = Path.Combine(work, "jeu.zip");
                    using (var r = await s_http.GetAsync(release.File, HttpCompletionOption.ResponseHeadersRead, stop).ConfigureAwait(false))
                    {
                        if (!r.IsSuccessStatusCode) return "Le téléchargement n'a pas marché. Réessaie plus tard.";
                        using var from = await r.Content.ReadAsStreamAsync().ConfigureAwait(false);
                        using var to = File.Create(zip);
                        var block = new byte[1 << 17];
                        long done = 0;
                        for (int n; (n = await from.ReadAsync(block, 0, block.Length, stop).ConfigureAwait(false)) > 0;)
                        {
                            await to.WriteAsync(block, 0, n, stop).ConfigureAwait(false);
                            done += n;
                            if (release.Size > 0) progress(Mathf.Clamp01((float)done / release.Size));
                        }
                    }
                    using (var sha = SHA256.Create())
                    using (var file = File.OpenRead(zip))
                        if (string.Concat(sha.ComputeHash(file).Select(b => b.ToString("x2"))) != release.Sha256) return "Le fichier téléchargé est abîmé. Réessaie.";
                    ZipFile.ExtractToDirectory(zip, Path.Combine(work, "jeu"));
                    File.Delete(zip);
                    return File.Exists(Path.Combine(work, "jeu", "VRFPS.exe")) ? null : "La mise à jour est incomplète. Réessaie plus tard.";
                }
                catch (OperationCanceledException) { return "Téléchargement arrêté."; }
                catch (Exception e) when (e is HttpRequestException || e is IOException || e is UnauthorizedAccessException || e is InvalidDataException) { return "La mise à jour n'a pas marché : " + e.Message; }
            });
        }

        /// <summary>
        /// Attend la fin du jeu, met l'ancienne version de côté, copie la nouvelle, relance. Au moindre échec l'ancienne revient : le jeu se rouvre toujours.
        /// Ne touche qu'aux fichiers de la nouvelle version : les autres (journaux…) restent. $Jeu, $De, $Vers et $Options sont écrits en tête.
        /// </summary>
        const string Script = @"$ErrorActionPreference = 'Stop'
$p = Get-Process -Id $Jeu -ErrorAction SilentlyContinue
if ($p) { $p.WaitForExit(60000) | Out-Null }
$cote = Join-Path $Vers '.ancienne-version'
$faits = @()
try {
    if (Test-Path -LiteralPath $cote) { Remove-Item -LiteralPath $cote -Recurse -Force }
    New-Item -ItemType Directory -Path $cote | Out-Null
    foreach ($f in Get-ChildItem -LiteralPath $De -Force) {
        $la = Join-Path $Vers $f.Name
        $avait = Test-Path -LiteralPath $la
        if ($avait) { for ($i = 0; ; $i++) { try { Move-Item -LiteralPath $la -Destination $cote; break } catch { if ($i -ge 20) { throw }; Start-Sleep -Milliseconds 500 } } }
        $faits += ,@($la, $f.Name, $avait)
        Copy-Item -LiteralPath $f.FullName -Destination $la -Recurse
    }
} catch {
    $_ | Out-File (Join-Path (Split-Path $De) 'erreur.txt')
    foreach ($x in $faits) {
        if (Test-Path -LiteralPath $x[0]) { Remove-Item -LiteralPath $x[0] -Recurse -Force -ErrorAction SilentlyContinue }
        if ($x[2]) { Move-Item -LiteralPath (Join-Path $cote $x[1]) -Destination $x[0] -ErrorAction SilentlyContinue }
    }
}
# L'ancienne version n'est effacée que si le jeu est bien en place.
if ((Test-Path -LiteralPath $cote) -and (Test-Path -LiteralPath (Join-Path $Vers 'VRFPS.exe'))) { Remove-Item -LiteralPath $cote -Recurse -Force -ErrorAction SilentlyContinue }
if ($Options) { Start-Process (Join-Path $Vers 'VRFPS.exe') -ArgumentList $Options -WorkingDirectory $Vers } else { Start-Process (Join-Path $Vers 'VRFPS.exe') -WorkingDirectory $Vers }
Remove-Item -LiteralPath $De -Recurse -Force -ErrorAction SilentlyContinue
";

        /// <summary>L'archive est prête : lance le remplacement ; il ne reste qu'à quitter. Faux si le script ne démarre pas.</summary>
        public static bool Install()
        {
            string to = Path.GetDirectoryName(Application.dataPath), script = Path.Combine(Work, "maj.ps1");
            // Les mêmes options qu'au lancement, sauf l'adresse d'essai.
            var args = Environment.GetCommandLineArgs().Skip(1).ToList();
            int i = args.IndexOf(LocalOption);
            if (i >= 0) args.RemoveRange(i, Math.Min(2, args.Count - i));
            // Entre apostrophes pour PowerShell ; une option avec une espace garde ses guillemets pour le jeu.
            string One(string s) => "'" + s.Replace("'", "''") + "'";
            string options = string.Join(" ", args.Select(a => a.Contains(" ") ? "\"" + a + "\"" : a));
            try
            {
                string head = $"$Jeu = {Process.GetCurrentProcess().Id}\n$De = {One(Path.Combine(Work, "jeu"))}\n$Vers = {One(Path.GetFullPath(to))}\n$Options = {One(options)}\n";
                File.WriteAllText(script, head + Script, new System.Text.UTF8Encoding(true));
                Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -File \"{script}\"") { UseShellExecute = false, CreateNoWindow = true });
                return true;
            }
            catch (Exception e) when (e is IOException || e is System.ComponentModel.Win32Exception || e is UnauthorizedAccessException) { UnityEngine.Debug.LogWarning("[VRFPS] mise à jour : " + e.Message); return false; }
        }
    }
}
