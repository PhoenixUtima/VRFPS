using System;
using System.IO;
using System.Text;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Shop
{
    /// <summary>
    /// Progression du joueur sur cet appareil, hors du dossier du jeu : une nouvelle version la retrouve. Écrite à côté puis mise en place d'un
    /// coup, l'ancienne devenant la copie de secours : une coupure de courant ne la perd pas.
    /// </summary>
    public static class ProgressFile
    {
        const string Name = "progression.txt", Spare = ".secours", Fresh = ".nouveau", Broken = ".illisible";

        static Progress s_now;
        static string s_folder;

        /// <summary>Dossier ; dans l'éditeur et les essais, un dossier à part : jamais la vraie progression du joueur.</summary>
        public static string Folder
        {
            get => s_folder ??= Application.isEditor ? Path.Combine(Application.temporaryCachePath, "progression") : Application.persistentDataPath;
            set { s_folder = value; s_now = null; }
        }

        public static string FilePath => Path.Combine(Folder, Name);
        public static event Action Changed;

        public static Progress Now => s_now ??= Load();

        static Progress Load()
        {
            var good = Read(FilePath);
            if (good != null) return good;
            var spare = Read(FilePath + Spare);
            if (spare != null) Debug.LogWarning("[VRFPS] progression abîmée : copie de secours reprise");
            else if (File.Exists(FilePath)) Debug.LogWarning("[VRFPS] progression illisible : mise de côté, on repart de zéro");
            // L'abîmée est gardée à part, jamais effacée.
            try { if (File.Exists(FilePath)) File.Copy(FilePath, FilePath + Broken, true); } catch (Exception e) { Debug.LogWarning("[VRFPS] " + e.Message); }
            return spare ?? new Progress();
        }

        static Progress Read(string path)
        {
            try { return File.Exists(path) ? Progress.Read(File.ReadAllText(path, Encoding.UTF8)) : null; }
            catch (Exception e) { Debug.LogWarning("[VRFPS] progression : " + e.Message); return null; }
        }

        /// <summary>Change la progression, l'écrit et prévient. Faux si le changement est refusé.</summary>
        public static bool Do(Func<Progress, bool> change)
        {
            if (!change(Now)) return false;
            Save();
            Changed?.Invoke();
            return true;
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(FilePath + Fresh, Now.Write(), new UTF8Encoding(false));
                // Une progression abîmée ne remplace pas la bonne copie de secours.
                if (Read(FilePath) != null) File.Copy(FilePath, FilePath + Spare, true);
                if (File.Exists(FilePath)) File.Replace(FilePath + Fresh, FilePath, null);
                else File.Move(FilePath + Fresh, FilePath);
            }
            catch (Exception e) { Debug.LogError("[VRFPS] progression pas enregistrée : " + e.Message); }
        }
    }
}
