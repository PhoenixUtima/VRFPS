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
    /// Mise à jour du jeu depuis les versions publiées sur GitHub, sans en sortir. Seuls les blocs qui ont changé sont téléchargés
    /// (<see cref="UpdatePatch"/>) ; s'il y a un ennui, toute la version. PC : un petit script remplace les fichiers une fois le jeu fermé et le
    /// relance. Téléphone : la nouvelle appli est refaite à partir de celle qui est installée, et Android l'installe par-dessus.
    /// </summary>
    public static class Updater
    {
        public const string Depot = "PhoenixUtima/VRFPS";
        public const string Silent = "Impossible de chercher une mise à jour. Vérifie ta connexion Internet.";
        const string LocalOption = "-maj-essai";

        /// <summary>Page des versions, à ouvrir dans un navigateur.</summary>
        public static string Page => "https://github.com/" + Depot + "/releases";

        /// <summary>Essais dans l'éditeur : adresse de ce PC.</summary>
        public static string Trial;

        /// <summary>« -maj-essai http://127.0.0.1:port » : essai complet sur ce PC, sans rien publier. Seulement une adresse de ce PC.</summary>
        static string Local
        {
            get
            {
                if (Application.isEditor && Trial != null) return Trial;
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
            ServicePointManager.DefaultConnectionLimit = Math.Max(8, ServicePointManager.DefaultConnectionLimit); // plusieurs morceaux à la fois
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

        static string Work => Path.Combine(Application.isMobilePlatform ? Application.temporaryCachePath : Path.GetTempPath(), "VRFPS-maj");
        /// <summary>Téléphone : l'appli prête à installer.</summary>
        static string NewApp => Path.Combine(Work, "jeu", "jeu.apk");

        /// <summary>Où en est le téléchargement ; lu par le menu à chaque image.</summary>
        public sealed class Progress
        {
            volatile float _part;
            /// <summary>Part faite de l'étape en cours, 0 à 1.</summary>
            public float Part { get => _part; set => _part = value; }
            /// <summary>Avant de télécharger : compare avec les fichiers d'ici. Après : refait les fichiers.</summary>
            public volatile bool Comparing, Building;
            long _bytes;
            /// <summary>Octets à télécharger ; 0 : pas encore connu.</summary>
            public long Bytes { get => Interlocked.Read(ref _bytes); set => Interlocked.Exchange(ref _bytes, value); }
        }

        const string NotNow = "Le téléchargement n'a pas marché. Réessaie plus tard.";

        /// <summary>Télécharge ce qui manque, refait les fichiers et les vérifie ; rend la raison d'un échec, ou null.</summary>
        public static Task<string> Fetch(Release release, Progress progress, CancellationToken stop)
        {
            string work = Work, game = Path.GetDirectoryName(Application.dataPath), app = Application.dataPath, newApp = NewApp;
            bool phone = Application.isMobilePlatform;
            return Task.Run(async () =>
            {
                try
                {
                    if (Directory.Exists(work)) Directory.Delete(work, true);
                    Directory.CreateDirectory(work);
                    if (release.Blocks != null)
                    {
                        try { if (await Light(release, work, name => phone ? app : Path.Combine(game, name), progress, stop).ConfigureAwait(false)) return null; }
                        catch (Exception e) when (!stop.IsCancellationRequested && (e is HttpRequestException || e is OperationCanceledException || e is IOException || e is InvalidDataException || e is AggregateException || e is UnauthorizedAccessException))
                        { UnityEngine.Debug.LogWarning("[VRFPS] mise à jour légère impossible, tout est téléchargé : " + e.Message); }
                        if (Directory.Exists(Path.Combine(work, "jeu"))) Directory.Delete(Path.Combine(work, "jeu"), true);
                    }
                    progress.Comparing = progress.Building = false;
                    progress.Part = 0f;
                    progress.Bytes = release.Size;
                    string whole = phone ? newApp : Path.Combine(work, "jeu.zip");
                    Directory.CreateDirectory(Path.GetDirectoryName(whole));
                    using (var r = await s_http.GetAsync(release.File, HttpCompletionOption.ResponseHeadersRead, stop).ConfigureAwait(false))
                    {
                        if (!r.IsSuccessStatusCode) return NotNow;
                        using var from = await r.Content.ReadAsStreamAsync().ConfigureAwait(false);
                        using var to = File.Create(whole);
                        var block = new byte[1 << 17];
                        long done = 0;
                        for (int n; (n = await from.ReadAsync(block, 0, block.Length, stop).ConfigureAwait(false)) > 0;)
                        {
                            await to.WriteAsync(block, 0, n, stop).ConfigureAwait(false);
                            done += n;
                            if (release.Size > 0) progress.Part = Mathf.Clamp01((float)done / release.Size);
                        }
                    }
                    progress.Building = true;
                    using (var file = File.OpenRead(whole))
                        if (Print(file) != release.Sha256) return "Le fichier téléchargé est abîmé. Réessaie.";
                    if (phone) return null;
                    ZipFile.ExtractToDirectory(whole, Path.Combine(work, "jeu"));
                    File.Delete(whole);
                    return File.Exists(Path.Combine(work, "jeu", "VRFPS.exe")) ? null : "La mise à jour est incomplète. Réessaie plus tard.";
                }
                catch (OperationCanceledException) { return stop.IsCancellationRequested ? "Téléchargement arrêté." : NotNow; }
                catch (Exception e) when (e is HttpRequestException || e is IOException || e is UnauthorizedAccessException || e is InvalidDataException) { return "La mise à jour n'a pas marché : " + e.Message; }
            });
        }

        /// <summary>Au PC : efface le programme de passage laissé par une mise à jour venue de la 0.6.3 (tools/passage).</summary>
        public static void Tidy()
        {
            if (Application.isEditor || Application.isMobilePlatform) return;
            string left = Path.Combine(Path.GetDirectoryName(Application.dataPath), "VRFPS-maj.exe");
            try { if (File.Exists(left)) File.Delete(left); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } // encore ouvert : la prochaine fois
        }

        static string Print(Stream s)
        {
            using var sha = SHA256.Create();
            return string.Concat(sha.ComputeHash(s).Select(b => b.ToString("x2")));
        }

        /// <summary>Seulement ce qui a changé. Faux : mieux vaut tout prendre.</summary>
        static async Task<bool> Light(Release release, string work, Func<string, string> here, Progress progress, CancellationToken stop)
        {
            progress.Comparing = true;
            UpdateManifest manifest;
            using (var list = new MemoryStream(await Bytes(release.Blocks, null, stop).ConfigureAwait(false)))
            {
                if (Print(list) != release.BlocksSha256) return false;
                list.Position = 0;
                manifest = UpdateManifest.Read(list);
            }
            using var patch = new UpdatePatch(manifest, here, Path.Combine(work, "morceaux"));
            patch.Compare(p => progress.Part = p, stop);
            long all = patch.ToFetch, got = 0;
            UnityEngine.Debug.Log($"[VRFPS] mise à jour légère : {patch.Changed.Count} fichiers, {all / 1024} Ko à prendre sur {release.Size / 1024} ({patch.Ranges.Count} demandes)");
            if (all > release.Size * 0.8) return false;
            progress.Part = 0f;
            progress.Bytes = all;
            progress.Comparing = false;
            var waiting = new System.Collections.Concurrent.ConcurrentQueue<UpdateRange>(patch.Ranges);
            using var any = CancellationTokenSource.CreateLinkedTokenSource(stop);
            async Task Worker()
            {
                while (waiting.TryDequeue(out var range))
                {
                    for (int tries = 1; ; tries++)
                    {
                        try
                        {
                            if (patch.Give(range, await Bytes(release.File, range, any.Token).ConfigureAwait(false))) break;
                            if (tries >= 4) throw new InvalidDataException("morceau abîmé");
                        }
                        catch (Exception e) when (tries < 4 && !any.IsCancellationRequested && (e is HttpRequestException || e is IOException || e is OperationCanceledException))
                        { await Task.Delay(700 * tries, any.Token).ConfigureAwait(false); }
                        catch { any.Cancel(); throw; }
                    }
                    progress.Part = Interlocked.Add(ref got, range.Length) / (float)all;
                }
            }
            await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Worker())).ConfigureAwait(false);
            progress.Building = true;
            return patch.Build(Path.Combine(work, "jeu"), p => progress.Part = p, stop);
        }

        /// <summary>Un petit fichier rangé sur le dépôt du jeu (une cassette), gardé en mémoire et vérifié ; rend aussi la raison d'un échec.</summary>
        public static Task<(byte[] data, string error)> Small(string shelf, string file, long size, string print, Action<float> part, CancellationToken stop)
        {
            string url = (Local ?? "https://github.com/" + Depot + "/releases/download") + "/" + shelf + "/" + file;
            return Task.Run<(byte[], string)>(async () =>
            {
                try
                {
                    using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
                    limit.CancelAfter(TimeSpan.FromSeconds(60));
                    using var r = await s_http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, limit.Token).ConfigureAwait(false);
                    if (r.StatusCode == HttpStatusCode.NotFound) return (null, "PAS DE SIGNAL");
                    if (!r.IsSuccessStatusCode) return (null, "RIEN NE RÉPOND");
                    using var from = await r.Content.ReadAsStreamAsync().ConfigureAwait(false);
                    using var to = new MemoryStream();
                    var block = new byte[1 << 14];
                    for (int n; (n = await from.ReadAsync(block, 0, block.Length, limit.Token).ConfigureAwait(false)) > 0;)
                    {
                        to.Write(block, 0, n);
                        if (to.Length > size) return (null, "BANDE ABÎMÉE");
                        part?.Invoke((float)to.Length / size);
                    }
                    to.Position = 0;
                    return to.Length == size && Print(to) == print ? (to.ToArray(), null) : (null, "BANDE ABÎMÉE");
                }
                catch (Exception e) when (e is HttpRequestException || e is OperationCanceledException || e is IOException) { return (null, stop.IsCancellationRequested ? "" : "PAS DE LIAISON"); }
            });
        }

        /// <summary>Tout un petit fichier, ou un morceau d'un gros.</summary>
        static async Task<byte[]> Bytes(string url, UpdateRange? range, CancellationToken stop)
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
            limit.CancelAfter(TimeSpan.FromSeconds(60));
            using var ask = new HttpRequestMessage(HttpMethod.Get, url);
            if (range is UpdateRange r) ask.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(r.From, r.To - 1);
            using var answer = await s_http.SendAsync(ask, HttpCompletionOption.ResponseHeadersRead, limit.Token).ConfigureAwait(false);
            if (range.HasValue && answer.StatusCode == HttpStatusCode.OK) throw new InvalidDataException("le serveur ne donne pas de morceaux"); // inutile d'insister
            if (answer.StatusCode != (range.HasValue ? HttpStatusCode.PartialContent : HttpStatusCode.OK)) throw new HttpRequestException("réponse " + (int)answer.StatusCode);
            using var from = await answer.Content.ReadAsStreamAsync().ConfigureAwait(false);
            using var to = new MemoryStream();
            await from.CopyToAsync(to, 1 << 16, limit.Token).ConfigureAwait(false);
            return to.ToArray();
        }

        // ---------- Téléphone ----------

        const string Installer = "com.phoenixutima.vrfps.install.Installer";

        /// <summary>Android laisse-t-il le jeu installer sa propre mise à jour ? À accorder une seule fois.</summary>
        public static bool MayInstall
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                using var c = new AndroidJavaClass(Installer);
                return c.CallStatic<bool>("allowed", UnityEngine.Android.AndroidApplication.currentActivity);
#else
                return true;
#endif
            }
        }

        /// <summary>Ouvre la page d'Android où l'accorder.</summary>
        public static void AskToInstall()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using var c = new AndroidJavaClass(Installer);
            c.CallStatic("ask", UnityEngine.Android.AndroidApplication.currentActivity);
#endif
        }

        /// <summary>Donne la nouvelle appli à Android, qui ferme le jeu et la met à sa place ; rend la raison d'un échec.</summary>
        public static string InstallApp()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var c = new AndroidJavaClass(Installer);
                c.CallStatic("install", UnityEngine.Android.AndroidApplication.currentActivity, NewApp);
                return null;
            }
            catch (AndroidJavaException e) { return "Android a refusé la mise à jour : " + e.Message; }
#else
            return "Seulement sur téléphone.";
#endif
        }

        /// <summary>Même appli, par l'installateur habituel du téléphone : certains (Xiaomi…) n'acceptent que lui.</summary>
        public static string OpenApp()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var c = new AndroidJavaClass("com.phoenixutima.vrfps.install.AppFile");
                c.CallStatic("open", UnityEngine.Android.AndroidApplication.currentActivity, NewApp);
                return null;
            }
            catch (AndroidJavaException e) { return "L'installateur du téléphone ne s'ouvre pas : " + e.Message; }
#else
            return "Seulement sur téléphone.";
#endif
        }

        /// <summary>L'appli déjà téléchargée est toujours là.</summary>
        public static bool AppReady => File.Exists(NewApp);

        /// <summary>Début d'une réponse d'Android quand l'installation a été arrêtée, après sa question au joueur, ou sans la poser (protection du téléphone) ; la raison suit.</summary>
        public const string Halted = "arrêt:", Mute = "muet:";

        /// <summary>Ce qu'Android a répondu : null tant qu'il n'a rien dit ; commence par <see cref="Halted"/> si c'est arrêté.</summary>
        public static string InstallAnswer
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                using var c = new AndroidJavaClass(Installer);
                return c.CallStatic<string>("answer");
#else
                return null;
#endif
            }
        }

        /// <summary>
        /// Attend la fin du jeu, met de côté chaque fichier remplacé, copie le nouveau, relance. Au moindre échec les anciens reviennent : le jeu
        /// se rouvre toujours. Ne touche qu'aux fichiers reçus : les autres restent. $Jeu, $De, $Vers et $Options sont écrits en tête.
        /// </summary>
        const string Script = @"$ErrorActionPreference = 'Stop'
$p = Get-Process -Id $Jeu -ErrorAction SilentlyContinue
if ($p) { $p.WaitForExit(60000) | Out-Null }
$cote = Join-Path $Vers '.ancienne-version'
$faits = @()
$perdu = $false
try {
    if (Test-Path -LiteralPath $cote) { Remove-Item -LiteralPath $cote -Recurse -Force }
    New-Item -ItemType Directory -Path $cote | Out-Null
    # Windows peut donner un chemin court (PRENOM~1) puis rendre les fichiers avec le long : la longueur se compte sur le même.
    $racine = (Get-ChildItem -LiteralPath (Split-Path $De) -Directory | Where-Object { $_.Name -eq (Split-Path $De -Leaf) }).FullName
    foreach ($f in Get-ChildItem -LiteralPath $racine -Force -Recurse -File) {
        $nom = $f.FullName.Substring($racine.Length).TrimStart('\')
        $la = Join-Path $Vers $nom
        $garde = Join-Path $cote $nom
        $avait = Test-Path -LiteralPath $la
        if ($avait) {
            New-Item -ItemType Directory -Force -Path (Split-Path $garde) | Out-Null
            for ($i = 0; ; $i++) { try { Move-Item -LiteralPath $la -Destination $garde; break } catch { if ($i -ge 20) { throw }; Start-Sleep -Milliseconds 500 } }
        }
        $faits += ,@($la, $nom, $avait)
        New-Item -ItemType Directory -Force -Path (Split-Path $la) | Out-Null
        Copy-Item -LiteralPath $f.FullName -Destination $la
    }
} catch {
    $_ | Out-File (Join-Path (Split-Path $De) 'erreur.txt')
    foreach ($x in $faits) {
        if (Test-Path -LiteralPath $x[0]) { Remove-Item -LiteralPath $x[0] -Force -ErrorAction SilentlyContinue }
        if ($x[2]) { Move-Item -LiteralPath (Join-Path $cote $x[1]) -Destination $x[0] -ErrorAction SilentlyContinue; if (-not (Test-Path -LiteralPath $x[0])) { $perdu = $true } }
    }
}
# L'ancienne version n'est effacée que si le jeu est bien en place.
if (-not $perdu -and (Test-Path -LiteralPath $cote) -and (Test-Path -LiteralPath (Join-Path $Vers 'VRFPS.exe'))) { Remove-Item -LiteralPath $cote -Recurse -Force -ErrorAction SilentlyContinue }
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
                string head = $"$Jeu = {Process.GetCurrentProcess().Id}\n$De = {One(Path.GetFullPath(Path.Combine(Work, "jeu")))}\n$Vers = {One(Path.GetFullPath(to))}\n$Options = {One(options)}\n";
                File.WriteAllText(script, head + Script, new System.Text.UTF8Encoding(true));
                Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -File \"{script}\"") { UseShellExecute = false, CreateNoWindow = true });
                return true;
            }
            catch (Exception e) when (e is IOException || e is System.ComponentModel.Win32Exception || e is UnauthorizedAccessException) { UnityEngine.Debug.LogWarning("[VRFPS] mise à jour : " + e.Message); return false; }
        }
    }
}
