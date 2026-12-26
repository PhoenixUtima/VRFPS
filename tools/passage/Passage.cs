using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using VRFPS.Core;

[assembly: AssemblyTitle("Mise à jour de VRFPS")]
[assembly: AssemblyProduct("VRFPS")]

/// <summary>
/// Passage des versions 0.6.3 et d'avant à la dernière. Leur bouton « Mise à jour » télécharge en entier le premier fichier « -PC.zip » et remplace
/// ce qu'il contient : on leur donne ce petit programme sous le nom de VRFPS.exe. Il remet tout de suite le vrai jeu à sa place, compare les
/// fichiers installés à la dernière version, ne prend que les blocs manquants (<see cref="UpdatePatch"/>), les met en place et rouvre le jeu.
/// Au moindre ennui l'ancienne version reste, et s'ouvre.
/// </summary>
static class Passage
{
    /// <summary>Nom que prend ce programme dès l'ouverture ; le jeu l'efface plus tard (Updater.Tidy).</summary>
    const string Myself = "VRFPS-maj.exe", Game = "VRFPS.exe", Aside = ".ancienne-version";
    const string Depot = "PhoenixUtima/VRFPS", FullFile = "-Windows.zip";

    static readonly HttpClient s_http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
    static volatile string s_what = "Préparation…";
    static volatile float s_part;

    [STAThread]
    static void Main(string[] args)
    {
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        ServicePointManager.DefaultConnectionLimit = 8;
        s_http.DefaultRequestHeaders.UserAgent.ParseAdd("game-updater/1.0");
        string me = Assembly.GetExecutingAssembly().Location, dir = Path.GetDirectoryName(me), problem = null;
        Application.EnableVisualStyles();
        var form = new Form { Text = "VRFPS", ClientSize = new Size(460, 110), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, StartPosition = FormStartPosition.CenterScreen, BackColor = Color.FromArgb(24, 26, 28), ForeColor = Color.FromArgb(230, 225, 212) };
        var label = new Label { Left = 20, Top = 20, Width = 420, Height = 26, Font = new Font("Segoe UI", 11f) };
        var bar = new ProgressBar { Left = 20, Top = 58, Width = 420, Height = 18, Maximum = 1000 };
        form.Controls.Add(label);
        form.Controls.Add(bar);
        using (var stop = new CancellationTokenSource())
        {
            Task work = null;
            var timer = new System.Windows.Forms.Timer { Interval = 60 };
            timer.Tick += (s, e) =>
            {
                label.Text = s_what;
                bar.Value = Math.Max(0, Math.Min(1000, (int)(s_part * 1000f)));
                if (work != null && work.IsCompleted) { timer.Stop(); form.Close(); }
            };
            form.Shown += (s, e) => { work = Task.Run(() => Run(me, dir, stop.Token)); timer.Start(); };
            form.FormClosing += (s, e) =>
            {
                if (work == null || work.IsCompleted) return;
                e.Cancel = true; // fermée par le joueur : on s'arrête proprement, puis le jeu s'ouvre comme il était
                s_what = "Arrêt…";
                stop.Cancel();
            };
            Application.Run(form);
            try { work.GetAwaiter().GetResult(); }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
            catch (Exception e) { problem = e.Message; }
        }
        if (problem != null)
        {
            try { File.WriteAllText(Path.Combine(Path.GetTempPath(), "VRFPS-passage-erreur.txt"), problem); } catch (IOException) { }
            if (Local == null) MessageBox.Show("La mise à jour n'a pas marché : " + problem + "\n\nLe jeu s'ouvre comme avant. Tu peux réessayer plus tard.", "VRFPS", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        string line = string.Join(" ", args.Select(a => a.Contains(" ") ? "\"" + a + "\"" : a));
        if (File.Exists(Path.Combine(dir, Game))) Process.Start(new ProcessStartInfo(Path.Combine(dir, Game), line) { WorkingDirectory = dir, UseShellExecute = false });
    }

    /// <summary>Essai sur ce PC (tools/essai-passage.sh) : seulement une adresse d'ici.</summary>
    static string Local
    {
        get
        {
            string v = Environment.GetEnvironmentVariable("VRFPS_MAJ_ESSAI");
            return v != null && Uri.TryCreate(v, UriKind.Absolute, out var u) && u.Host == "127.0.0.1" ? v.TrimEnd('/') : null;
        }
    }

    static async Task Run(string me, string dir, CancellationToken stop)
    {
        PutGameBack(me, dir);
        string work = Path.Combine(Path.GetTempPath(), "VRFPS-passage");
        if (Directory.Exists(work)) Directory.Delete(work, true);
        Directory.CreateDirectory(work);
        try
        {
            var (version, file, list, print) = await Latest(stop);
            var packed = await Bytes(list, null, stop);
            if (Print(packed) != print) throw new InvalidDataException("sommaire abîmé");
            var manifest = UpdateManifest.Read(new MemoryStream(packed));
            if (!manifest.Files.Any(f => f.Path == Game)) throw new InvalidDataException("version incomplète");
            using (var patch = new UpdatePatch(manifest, n => Path.Combine(dir, n), Path.Combine(work, "morceaux")))
            {
                s_what = "Comparaison avec ta version…";
                patch.Compare(p => s_part = p, stop);
                await Fetch(patch, file, version, stop);
                s_what = "Préparation…";
                string fresh = Path.Combine(work, "jeu");
                Directory.CreateDirectory(fresh);
                if (!patch.Build(fresh, p => s_part = p, stop)) throw new InvalidDataException("un fichier n'est pas le bon");
                stop.ThrowIfCancellationRequested();
                s_what = "Mise en place…";
                Swap(patch.Changed.Select(f => f.Path.Replace('/', '\\')).ToList(), fresh, dir);
            }
        }
        finally { try { Directory.Delete(work, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    /// <summary>Prend un autre nom, et rend le sien au vrai jeu : à partir d'ici, le dossier se lance comme avant.</summary>
    static void PutGameBack(string me, string dir)
    {
        if (!string.Equals(Path.GetFileName(me), Game, StringComparison.OrdinalIgnoreCase)) return;
        string aside = Path.Combine(dir, Myself), game = Path.Combine(dir, Game), next = game + ".neuf";
        using (var from = Assembly.GetExecutingAssembly().GetManifestResourceStream("jeu.exe"))
        using (var to = File.Create(next)) from.CopyTo(to);
        if (File.Exists(aside)) File.Delete(aside);
        File.Move(me, aside); // Windows laisse renommer un programme ouvert
        File.Move(next, game);
    }

    static async Task<(string version, string file, string list, string print)> Latest(CancellationToken stop)
    {
        string local = Local, source = local != null ? local + "/" : "https://github.com/" + Depot + "/releases/download/";
        var text = System.Text.Encoding.UTF8.GetString(await Bytes(local != null ? local + "/latest" : "https://api.github.com/repos/" + Depot + "/releases/latest", null, stop));
        var answer = (Dictionary<string, object>)new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(text);
        var assets = ((object[])answer["assets"]).Cast<Dictionary<string, object>>().ToList();
        var full = assets.FirstOrDefault(a => ((string)a["name"]).EndsWith(FullFile, StringComparison.OrdinalIgnoreCase));
        var list = full == null ? null : assets.FirstOrDefault(a => (string)a["name"] == (string)full["name"] + ".blocs");
        if (list == null) throw new InvalidDataException("cette version ne se prend pas par morceaux");
        string file = (string)full["browser_download_url"], where = (string)list["browser_download_url"], print = list["digest"] as string;
        if (!file.StartsWith(source, StringComparison.Ordinal) || !where.StartsWith(source, StringComparison.Ordinal) || print == null || !print.StartsWith("sha256:")) throw new InvalidDataException("adresse inattendue");
        return (((string)answer["tag_name"]).TrimStart('v'), file, where, print.Substring(7).ToLowerInvariant());
    }

    static async Task Fetch(UpdatePatch patch, string file, string version, CancellationToken stop)
    {
        long all = patch.ToFetch, got = 0;
        s_part = 0f;
        s_what = "Téléchargement de la version " + version + " (" + (all < 1 << 20 ? "moins de 1" : ((all + (1 << 19)) >> 20).ToString()) + " Mo)";
        var waiting = new ConcurrentQueue<UpdateRange>(patch.Ranges);
        using (var any = CancellationTokenSource.CreateLinkedTokenSource(stop))
        {
            async Task Worker()
            {
                while (waiting.TryDequeue(out var range))
                {
                    for (int tries = 1; ; tries++)
                    {
                        bool again = false;
                        try
                        {
                            if (patch.Give(range, await Bytes(file, range, any.Token))) break;
                            if (tries >= 4) throw new InvalidDataException("téléchargement abîmé");
                        }
                        catch (Exception e) when (tries < 4 && !any.IsCancellationRequested && (e is HttpRequestException || e is IOException || e is OperationCanceledException)) { again = true; }
                        catch { any.Cancel(); throw; }
                        if (again) await Task.Delay(700 * tries, any.Token);
                    }
                    s_part = Interlocked.Add(ref got, range.Length) / (float)all;
                }
            }
            var workers = Enumerable.Range(0, 4).Select(_ => Task.Run(Worker)).ToArray();
            try { await Task.WhenAll(workers); }
            catch
            {
                // La vraie raison, pas l'arrêt des autres.
                var why = workers.Where(w => w.IsFaulted).Select(w => w.Exception.InnerException).FirstOrDefault();
                if (why != null) throw why;
                throw;
            }
        }
    }

    static async Task<byte[]> Bytes(string url, UpdateRange? range, CancellationToken stop)
    {
        using (var limit = CancellationTokenSource.CreateLinkedTokenSource(stop))
        using (var ask = new HttpRequestMessage(HttpMethod.Get, url))
        {
            limit.CancelAfter(TimeSpan.FromSeconds(60));
            if (range is UpdateRange r) ask.Headers.Range = new RangeHeaderValue(r.From, r.To - 1);
            using (var answer = await s_http.SendAsync(ask, HttpCompletionOption.ResponseHeadersRead, limit.Token))
            {
                if (answer.StatusCode != (range.HasValue ? HttpStatusCode.PartialContent : HttpStatusCode.OK)) throw new HttpRequestException("le serveur répond " + (int)answer.StatusCode);
                using (var to = new MemoryStream())
                {
                    using (var from = await answer.Content.ReadAsStreamAsync()) await from.CopyToAsync(to, 1 << 16, limit.Token);
                    return to.ToArray();
                }
            }
        }
    }

    static string Print(byte[] b)
    {
        using (var sha = SHA256.Create()) return string.Concat(sha.ComputeHash(b).Select(x => x.ToString("x2")));
    }

    /// <summary>Met les fichiers refaits à leur place ; au moindre échec, tous les anciens reviennent.</summary>
    static void Swap(List<string> names, string fresh, string dir)
    {
        string aside = Path.Combine(dir, Aside);
        if (Directory.Exists(aside)) Directory.Delete(aside, true);
        var done = new List<(string name, bool had)>();
        bool lost = false;
        try
        {
            foreach (string name in names)
            {
                string there = Path.Combine(dir, name), kept = Path.Combine(aside, name);
                Directory.CreateDirectory(Path.GetDirectoryName(there));
                bool had = File.Exists(there);
                if (had)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(kept));
                    Again(() => File.Move(there, kept));
                }
                done.Add((name, had));
                File.Copy(Path.Combine(fresh, name), there);
                s_part = done.Count / (float)names.Count;
            }
        }
        catch
        {
            foreach (var (name, had) in done)
            {
                string there = Path.Combine(dir, name);
                try
                {
                    if (File.Exists(there)) File.Delete(there);
                    if (had) File.Move(Path.Combine(aside, name), there);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { lost = true; }
            }
            if (!lost && Directory.Exists(aside)) Directory.Delete(aside, true);
            throw;
        }
        try { if (Directory.Exists(aside)) Directory.Delete(aside, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    /// <summary>Un fichier peut rester pris un instant (antivirus, jeu qui finit de se fermer).</summary>
    static void Again(Action what)
    {
        for (int i = 0; ; i++)
        {
            try { what(); return; }
            catch (Exception e) when (i < 20 && (e is IOException || e is UnauthorizedAccessException)) { Thread.Sleep(500); }
        }
    }
}
