using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Management;

namespace VRFPS.Desktop
{
    /// <summary>
    /// Démarre le casque quand le joueur le demande, depuis le jeu. Le logiciel du casque peut se figer en répondant, et le jeu avec lui :
    /// un gardien, sur un autre fil, rouvre alors le jeu au clavier avec <see cref="BlockedArg"/> et ferme celui-ci.
    /// </summary>
    public static class XrStart
    {
        public const string BlockedArg = "-casque-bloque";
        /// <summary>Sans réponse pendant ce temps (s), le logiciel du casque est bloqué.</summary>
        public const int PatienceSeconds = 45;

        /// <summary>« -essai-blocage » : fait comme si le logiciel du casque se figeait, pour vérifier le gardien.</summary>
        public static bool Rehearsal => Array.IndexOf(Environment.GetCommandLineArgs() ?? Array.Empty<string>(), "-essai-blocage") >= 0;

        static string s_software;
        static bool s_known;

        /// <summary>Logiciel de casque installé sur ce PC (« Meta Quest Link », « SteamVR »…), sans le démarrer ; null : aucun.</summary>
        public static string Software
        {
            get
            {
                if (s_known) return s_software;
                s_known = true;
                return s_software = Application.isMobilePlatform ? null : NameOf(ActiveRuntime(), File.Exists);
            }
            set { s_software = value; s_known = true; } // tests
        }

        public static void Forget() => s_known = false;

        /// <summary>Le jeu vient d'être rouvert parce que le casque ne répondait pas.</summary>
        public static bool WasBlocked => Array.IndexOf(Environment.GetCommandLineArgs() ?? Array.Empty<string>(), BlockedArg) >= 0;

        public static string NameOf(string manifest, Func<string, bool> exists)
        {
            if (string.IsNullOrEmpty(manifest) || !exists(manifest)) return null;
            var low = manifest.ToLowerInvariant();
            return low.Contains("oculus") || low.Contains("meta") ? "Meta Quest Link"
                : low.Contains("steam") ? "SteamVR"
                : low.Contains("mixedreality") ? "Windows Mixed Reality" : "Casque OpenXR";
        }

        static string ActiveRuntime()
        {
            var forced = Environment.GetEnvironmentVariable("XR_RUNTIME_JSON");
            if (!string.IsNullOrEmpty(forced)) return forced;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            const uint localMachine = 0x80000002, stringValue = 0x00000002;
            var text = new System.Text.StringBuilder(1024);
            int size = text.Capacity * 2;
            if (RegGetValueW(new UIntPtr(localMachine), @"SOFTWARE\Khronos\OpenXR\1", "ActiveRuntime", stringValue, IntPtr.Zero, text, ref size) == 0) return text.ToString();
#endif
            return null;
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegGetValueW(UIntPtr key, string sub, string value, uint flags, IntPtr type, System.Text.StringBuilder data, ref int size);
#endif

        /// <summary>L'image part dans le casque.</summary>
        public static bool Showing
        {
            get
            {
                var displays = new List<XRDisplaySubsystem>();
                SubsystemManager.GetSubsystems(displays);
                foreach (var d in displays) if (d.running) return true;
                return false;
            }
        }

        /// <summary>Démarre OpenXR s'il ne l'est pas. Ensuite <see cref="DesktopMode.HeadsetAvailable"/> dit s'il a répondu.</summary>
        public static IEnumerator Open()
        {
            DesktopMode.AllowXr();
            var manager = XRGeneralSettings.Instance ? XRGeneralSettings.Instance.Manager : null;
            if (!manager || manager.activeLoader || Software == null) yield break;
            using (new Guard())
            {
                if (Rehearsal) Thread.Sleep(Timeout.Infinite);
                yield return manager.InitializeLoader();
                if (manager.activeLoader) manager.StartSubsystems();
            }
        }

        /// <summary>Compte le temps hors du fil du jeu, qui peut être figé.</summary>
        sealed class Guard : IDisposable
        {
            readonly ManualResetEvent _done = new ManualResetEvent(false);

            public Guard()
            {
                if (Application.isEditor || Application.isMobilePlatform) return;
                var args = new List<string>(Environment.GetCommandLineArgs());
                var exe = Process.GetCurrentProcess().MainModule.FileName;
                new Thread(() =>
                {
                    if (_done.WaitOne(PatienceSeconds * 1000)) return;
                    Process.Start(new ProcessStartInfo(exe, Rejoin(args)) { UseShellExecute = false });
                    Process.GetCurrentProcess().Kill();
                }) { IsBackground = true, Name = "Gardien du casque" }.Start();
            }

            public void Dispose() => _done.Set();
        }

        /// <summary>Mêmes options, au clavier, en passant par le menu qui dira pourquoi.</summary>
        public static string Rejoin(IReadOnlyList<string> args)
        {
            var all = new List<string>();
            for (int i = 1; i < args.Count; i++)
            {
                // Le journal de la partie bloquée est encore ouvert : la nouvelle écrit à côté.
                if (args[i] == "-logFile" && i + 1 < args.Count) { all.Add(args[i]); all.Add(Quote(Path.ChangeExtension(args[++i], null) + "-suite.log")); continue; }
                if (args[i] != BlockedArg && args[i] != "-essai-blocage" && args[i] != Core.LaunchOptions.KeyboardArg && args[i] != Core.LaunchOptions.MenuArg) all.Add(Quote(args[i]));
            }
            all.Add(Core.LaunchOptions.KeyboardArg);
            all.Add(Core.LaunchOptions.MenuArg);
            all.Add(BlockedArg);
            return string.Join(" ", all);
        }

        static string Quote(string s) => s.IndexOf(' ') >= 0 ? "\"" + s + "\"" : s;
    }
}
