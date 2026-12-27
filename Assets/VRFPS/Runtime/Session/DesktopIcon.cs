using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Session
{
    /// <summary>
    /// Icône « VRFPS » sur le bureau (PC). Jamais créée sans un oui ; si le jeu change de dossier, celle qu'il a faite est réparée. Le raccourci est
    /// écrit par Windows lui-même (IShellLink), sans droits d'administrateur.
    /// </summary>
    public static class DesktopIcon
    {
        const string AskedKey = "vrfps.icone.demandee", MadeKey = "vrfps.icone.faite";

        static string Desktop => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        static string Mine => Path.Combine(Desktop, "VRFPS.lnk");
        static string Game { get { using var p = System.Diagnostics.Process.GetCurrentProcess(); return p.MainModule.FileName; } }

        /// <summary>Le jeu construit, sur Windows.</summary>
        public static bool Possible => Application.platform == RuntimePlatform.WindowsPlayer;

        /// <summary>Au lancement : répare au besoin. <paramref name="ask"/> : poser la question ; rend vrai s'il n'y a pas encore d'icône.</summary>
        public static bool Look(out bool ask)
        {
            ask = false;
            if (!Possible) return false;
            try
            {
                bool trial = IconRules.Trial(Environment.GetCommandLineArgs());
                string game = Game;
                if (!trial && File.Exists(Mine) && IconRules.Repair(PlayerPrefs.GetInt(MadeKey, 0) == 1, TargetOf(Mine), game, File.Exists)) Write(Mine, game);
                bool exists = Exists(game);
                ask = IconRules.Ask(PlayerPrefs.GetInt(AskedKey, 0) == 1, exists, trial);
                return !exists;
            }
            catch (Exception e) { Debug.LogWarning("[VRFPS] icône : " + e.Message); return false; }
        }

        /// <summary>La question vient d'être posée : elle ne le sera plus.</summary>
        public static void Asked() { PlayerPrefs.SetInt(AskedKey, 1); PlayerPrefs.Save(); }

        /// <summary>Le joueur a dit oui.</summary>
        public static bool Make()
        {
            if (!Possible) return false;
            try
            {
                Write(Mine, Game);
                PlayerPrefs.SetInt(MadeKey, 1);
                PlayerPrefs.Save();
                return File.Exists(Mine);
            }
            catch (Exception e) { Debug.LogWarning("[VRFPS] icône : " + e.Message); return false; }
        }

        /// <summary>Une icône vers ce jeu, quel que soit son nom, sur son bureau ou sur celui de tous les comptes.</summary>
        static bool Exists(string game)
        {
            foreach (string folder in new[] { Desktop, Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory) })
            {
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) continue;
                foreach (string link in Directory.GetFiles(folder, "*.lnk")) if (IconRules.Same(TargetOf(link), game)) return true;
            }
            return false;
        }

        // ---------- Raccourcis de Windows, appelés par leur table de fonctions ----------

        static Guid s_link = new Guid("00021401-0000-0000-C000-000000000046"), s_linkW = new Guid("000214F9-0000-0000-C000-000000000046"), s_file = new Guid("0000010B-0000-0000-C000-000000000046");
        const int GetPath = 3, SetDescription = 7, SetFolder = 9, SetIcon = 17, SetPath = 20, Load = 5, Save = 6;

        [DllImport("ole32.dll")] static extern int CoInitializeEx(IntPtr reserved, uint kind);
        [DllImport("ole32.dll")] static extern int CoCreateInstance(ref Guid of, IntPtr outer, uint context, ref Guid asWhat, out IntPtr made);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Text(IntPtr self, [MarshalAs(UnmanagedType.LPWStr)] string s);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int TextAndNumber(IntPtr self, [MarshalAs(UnmanagedType.LPWStr)] string s, int n);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Read(IntPtr self, [MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int most, IntPtr found, uint how);

        static T Call<T>(IntPtr on, int which) where T : Delegate => Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(on), which * IntPtr.Size));
        static void Check(int result) { if (result < 0) Marshal.ThrowExceptionForHR(result); }

        static void Link(Action<IntPtr, IntPtr> use)
        {
            CoInitializeEx(IntPtr.Zero, 2); // déjà fait par Unity le plus souvent : sans effet
            Check(CoCreateInstance(ref s_link, IntPtr.Zero, 1, ref s_linkW, out var link));
            try
            {
                Check(Marshal.QueryInterface(link, ref s_file, out var file));
                try { use(link, file); } finally { Marshal.Release(file); }
            }
            finally { Marshal.Release(link); }
        }

        /// <summary>Programme visé par ce raccourci ; vide s'il est illisible.</summary>
        public static string TargetOf(string path)
        {
            string target = "";
            try
            {
                Link((link, file) =>
                {
                    if (Call<TextAndNumber>(file, Load)(file, path, 0) < 0) return;
                    var s = new StringBuilder(1024);
                    if (Call<Read>(link, GetPath)(link, s, s.Capacity, IntPtr.Zero, 0) >= 0) target = s.ToString();
                });
            }
            catch (COMException) { } // un raccourci illisible n'est pas le nôtre
            return target;
        }

        public static void Write(string path, string game) => Link((link, file) =>
        {
            Check(Call<Text>(link, SetPath)(link, game));
            Check(Call<Text>(link, SetFolder)(link, Path.GetDirectoryName(game)));
            Check(Call<Text>(link, SetDescription)(link, "VRFPS"));
            Check(Call<TextAndNumber>(link, SetIcon)(link, game, 0));
            Check(Call<TextAndNumber>(file, Save)(file, path, 1));
        });
    }
}
