using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using VRFPS.Core;
using Debug = UnityEngine.Debug;

namespace VRFPS.Net
{
    public enum BridgeState { Opening, Open, Failed }

    /// <summary>
    /// Hôte d'un pont Cloudflare temporaire : lance son propre <c>cloudflared</c> et lit l'adresse reçue. Windows le ferme avec
    /// le jeu, même si celui-ci plante (groupe de processus). Les autres cloudflared du PC ne sont jamais touchés.
    /// </summary>
    public sealed class BridgeHost : IDisposable
    {
        public const float OpenSeconds = 40f;
        public const string Missing = "Le programme cloudflared manque à côté du jeu : réinstalle le jeu pour ouvrir une partie sur Internet.";
        public const string OnPhone = "Un téléphone ne peut pas ouvrir de partie sur Internet : crée-la sur le PC, puis rejoins-la ici avec son code.";
        public const string Refused = "Cloudflare n'a pas ouvert le pont.";

        readonly Process _process;
        readonly IntPtr _group;
        readonly DateTime _limit = DateTime.UtcNow.AddSeconds(OpenSeconds);
        volatile string _hostName;
        volatile bool _ready, _ended;
        bool _disposed;

        /// <summary>Nom de domaine du pont, connu quand il est ouvert.</summary>
        public string HostName => _ready ? _hostName : null;
        public int ProcessId { get; }

        public BridgeState State => _ended ? BridgeState.Failed
            : _ready && _hostName != null ? BridgeState.Open
            : DateTime.UtcNow > _limit ? BridgeState.Failed : BridgeState.Opening;

        /// <summary>Dossier du programme livré avec le jeu, à côté de VRFPS.exe (KeyboardBuild l'y met).</summary>
        public const string Folder = "cloudflared";

        /// <summary>Le programme livré avec le jeu, sinon celui installé sur ce PC ; null : absent.</summary>
        public static string Find() => Find(Path.GetDirectoryName(UnityEngine.Application.dataPath));

        public static string Find(string gameFolder)
        {
            const string exe = "cloudflared.exe";
            var own = Path.Combine(gameFolder, Folder, exe);
            if (File.Exists(own)) return own;
            foreach (var folder in new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles })
            {
                var path = Path.Combine(Environment.GetFolderPath(folder), "cloudflared", exe);
                if (File.Exists(path)) return path;
            }
            foreach (var folder in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
                try
                {
                    if (folder.Length > 0 && File.Exists(Path.Combine(folder, exe))) return Path.Combine(folder, exe);
                }
                catch (ArgumentException) { /* dossier mal écrit dans le PATH */ }
            return null;
        }

        /// <param name="gamePort">Port WebSocket du jeu, sur ce PC.</param>
        public static BridgeHost Open(string program, ushort gamePort) =>
            new BridgeHost(program, $"tunnel --no-autoupdate --url http://127.0.0.1:{gamePort}");

        /// <exception cref="System.ComponentModel.Win32Exception">Programme impossible à lancer.</exception>
        public BridgeHost(string program, string arguments)
        {
            _process = Process.Start(new ProcessStartInfo(program, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
            });
            ProcessId = _process.Id;
            _group = TieToThisGame(_process);
            new Thread(Read) { IsBackground = true, Name = "pont : cloudflared" }.Start();
        }

        void Read()
        {
            try
            {
                string line;
                while ((line = _process.StandardError.ReadLine()) != null)
                {
                    _hostName ??= BridgeRules.TunnelHost(line);
                    if (BridgeRules.TunnelReady(line)) _ready = true;
                    if (line.Contains(" ERR ") && !_disposed) Debug.LogWarning("[VRFPS] cloudflared : " + line);
                }
            }
            catch (Exception) { /* fermé pendant la lecture */ }
            _ended = true;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try
            {
                if (!_process.HasExited) _process.Kill();
            }
            catch (Exception e) when (e is InvalidOperationException || e is System.ComponentModel.Win32Exception) { /* déjà fermé */ }
            if (_group != IntPtr.Zero) CloseHandle(_group); // ferme aussi ce qui resterait du groupe
            _process.Dispose();
        }

        // ---------- Groupe Windows : sa dernière poignée disparaît avec le jeu, et il ferme alors ses processus ----------

        static IntPtr TieToThisGame(Process child)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            var job = CreateJobObject(IntPtr.Zero, null);
            if (job == IntPtr.Zero) return job;
            var limits = new ExtendedLimits { Basic = { Flags = KillOnClose } };
            if (SetInformationJobObject(job, ExtendedLimitClass, ref limits, (uint)Marshal.SizeOf<ExtendedLimits>())
                && AssignProcessToJobObject(job, child.Handle)) return job;
            Debug.LogWarning("[VRFPS] pont : cloudflared resterait ouvert si le jeu plantait");
            CloseHandle(job);
#endif
            return IntPtr.Zero;
        }

        const uint KillOnClose = 0x2000;
        const int ExtendedLimitClass = 9;

        [StructLayout(LayoutKind.Sequential)]
        struct BasicLimits
        {
            public long ProcessTime, JobTime;
            public uint Flags;
            public UIntPtr MinSet, MaxSet;
            public uint ActiveProcesses;
            public UIntPtr Affinity;
            public uint Priority, Scheduling;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct ExtendedLimits
        {
            public BasicLimits Basic;
            public ulong ReadOps, WriteOps, OtherOps, ReadBytes, WriteBytes, OtherBytes;
            public UIntPtr ProcessMemory, JobMemory, PeakProcessMemory, PeakJobMemory;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr security, string name);
        [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr job, int kind, ref ExtendedLimits info, uint size);
        [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    }
}
