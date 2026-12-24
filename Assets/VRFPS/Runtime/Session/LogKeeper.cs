using System;
using System.IO;
using UnityEngine;

namespace VRFPS.Session
{
    /// <summary>« -journaux dossier » : garde un journal par lancement, au lieu du dernier seulement ; les vingt plus récents.</summary>
    static class LogKeeper
    {
        const int Keep = 20;
        static StreamWriter s_file;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Start()
        {
            var args = Environment.GetCommandLineArgs() ?? Array.Empty<string>();
            int i = Array.IndexOf(args, "-journaux");
            if (Application.isEditor || i < 0 || i + 1 >= args.Length) return;
            try
            {
                var folder = Directory.CreateDirectory(args[i + 1]);
                var old = folder.GetFiles("jeu_*.log");
                Array.Sort(old, (a, b) => string.CompareOrdinal(b.Name, a.Name));
                for (int k = Keep - 1; k < old.Length; k++) old[k].Delete();
                s_file = new StreamWriter(Path.Combine(folder.FullName, $"jeu_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.log")) { AutoFlush = true };
                Application.logMessageReceivedThreaded += Write;
                Debug.Log($"[VRFPS] {Application.version}, {SystemInfo.graphicsDeviceName}, {string.Join(" ", args)}");
            }
            catch (Exception e) { Debug.LogWarning("[VRFPS] pas de journal : " + e.Message); }
        }

        static void Write(string text, string stack, LogType type)
        {
            lock (s_file) s_file.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {text}{(type == LogType.Log ? "" : "\n" + stack)}");
        }
    }
}
