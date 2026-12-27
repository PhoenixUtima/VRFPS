using System;
using System.Collections.Generic;
using System.IO;

namespace VRFPS.Core
{
    /// <summary>Un passage filmé par une caméra de surveillance : des images JPEG à cadence fixe.</summary>
    public sealed class TapeShot
    {
        public int Camera;
        public DateTime At;
        public float Rate;
        /// <summary>La caméra a été cassée : le passage finit dans la neige.</summary>
        public bool Cut;
        public readonly List<byte[]> Frames = new List<byte[]>();
        /// <summary>Ce qui s'y passe : sert à ne garder que les meilleurs ; n'est pas enregistré.</summary>
        public float Worth;
        public float Seconds => Rate > 0f ? Frames.Count / Rate : 0f;
    }

    /// <summary>Quelques passages d'une partie jouée, pour la télévision de l'accueil. Reste sur cette machine.</summary>
    public sealed class VideoTape
    {
        const uint Mark = 0x54524656; // « VFRT »
        /// <summary>À augmenter si l'écriture change : les anciennes sont alors ignorées, et s'effacent à leur tour.</summary>
        public const byte Version = 1;
        public const int MostShots = 3, MostTapes = 5, MostFrames = 400, HeaviestFrame = 200_000;
        public const string Ending = ".vrtape";

        public MatchMap Map;
        public MatchMode Mode;
        public DateTime Played;
        public readonly List<TapeShot> Shots = new List<TapeShot>();

        public float Seconds { get { float s = 0f; foreach (var x in Shots) s += x.Seconds; return s; } }

        /// <summary>Ajoute un passage ; trop : le moins intéressant s'efface. Faux : c'est celui-ci.</summary>
        public bool Keep(TapeShot shot)
        {
            if (shot.Frames.Count == 0) return false;
            Shots.Add(shot);
            if (Shots.Count <= MostShots) return true;
            int least = 0;
            for (int i = 1; i < Shots.Count; i++) if (Shots[i].Worth < Shots[least].Worth) least = i;
            bool mine = Shots[least] == shot;
            Shots.RemoveAt(least);
            return !mine;
        }

        /// <summary>Passage et image à cet instant (s) ; faux : la fin.</summary>
        public bool At(float time, out TapeShot shot, out int frame)
        {
            foreach (var s in Shots)
            {
                if (time < s.Seconds) { shot = s; frame = Math.Max(0, Math.Min(s.Frames.Count - 1, (int)(time * s.Rate))); return true; }
                time -= s.Seconds;
            }
            (shot, frame) = (null, 0);
            return false;
        }

        // ---------- Fichier ----------

        public byte[] Pack()
        {
            var to = new MemoryStream();
            using (var w = new BinaryWriter(to))
            {
                w.Write(Mark);
                w.Write(Version);
                w.Write((byte)Map);
                w.Write((byte)Mode);
                w.Write(Played.Ticks);
                w.Write((byte)Shots.Count);
                foreach (var s in Shots)
                {
                    w.Write((byte)s.Camera);
                    w.Write(s.At.Ticks);
                    w.Write(s.Rate);
                    w.Write(s.Cut);
                    w.Write((ushort)s.Frames.Count);
                    foreach (var f in s.Frames) { w.Write(f.Length); w.Write(f); }
                }
            }
            return to.ToArray();
        }

        /// <summary>Relit une cassette ; null : abîmée ou d'une autre version.</summary>
        public static VideoTape Unpack(byte[] data)
        {
            try
            {
                using (var r = new BinaryReader(new MemoryStream(data)))
                {
                    if (r.ReadUInt32() != Mark || r.ReadByte() != Version) return null;
                    var t = new VideoTape { Map = (MatchMap)r.ReadByte(), Mode = (MatchMode)r.ReadByte(), Played = new DateTime(r.ReadInt64()) };
                    int shots = r.ReadByte();
                    if (shots == 0 || shots > MostShots || t.Map > MatchMap.Dense || t.Mode > MatchMode.BattleRoyale) return null;
                    for (int i = 0; i < shots; i++)
                    {
                        var s = new TapeShot { Camera = r.ReadByte(), At = new DateTime(r.ReadInt64()), Rate = r.ReadSingle(), Cut = r.ReadBoolean() };
                        int frames = r.ReadUInt16();
                        if (frames == 0 || frames > MostFrames || !(s.Rate > 0.1f && s.Rate <= 60f)) return null;
                        for (int f = 0; f < frames; f++)
                        {
                            int size = r.ReadInt32();
                            if (size <= 0 || size > HeaviestFrame) return null;
                            var image = r.ReadBytes(size);
                            if (image.Length != size) return null;
                            s.Frames.Add(image);
                        }
                        t.Shots.Add(s);
                    }
                    return t;
                }
            }
            catch (Exception e) when (e is IOException || e is ArgumentException) { return null; }
        }

        // ---------- Étagère ----------

        string FileName => Played.ToString("yyyy-MM-dd_HH-mm-ss", System.Globalization.CultureInfo.InvariantCulture) + Ending;

        /// <summary>Range la cassette ; les plus anciennes s'effacent.</summary>
        public void Save(string folder)
        {
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, FileName), draft = path + ".tmp";
            File.WriteAllBytes(draft, Pack());
            if (File.Exists(path)) File.Delete(path);
            File.Move(draft, path);
            var all = Files(folder);
            for (int i = MostTapes; i < all.Count; i++) File.Delete(all[i]);
        }

        /// <summary>Cassettes de ce dossier, la plus récente d'abord.</summary>
        public static List<string> Files(string folder)
        {
            var all = Directory.Exists(folder) ? new List<string>(Directory.GetFiles(folder, "*" + Ending)) : new List<string>();
            all.Sort((a, b) => string.CompareOrdinal(Path.GetFileName(b), Path.GetFileName(a)));
            return all;
        }

        /// <summary>Celles qu'on peut lire, la plus récente d'abord.</summary>
        public static List<VideoTape> Load(string folder)
        {
            var all = new List<VideoTape>();
            foreach (var path in Files(folder))
            {
                VideoTape t = null;
                try { t = Unpack(File.ReadAllBytes(path)); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
                if (t != null && all.Count < MostTapes) all.Add(t);
            }
            return all;
        }
    }
}
