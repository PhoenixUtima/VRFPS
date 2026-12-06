using System;
using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Audio
{
    /// <summary>Règles acoustiques pures : retard de propagation, passe-bas selon la distance, mélange proche/lointain.</summary>
    public static class Acoustics
    {
        public const float SpeedOfSound = 343f;
        /// <summary>Fréquence de coupure « ouverte » (aucun filtrage) et coupure plancher au loin.</summary>
        public const float OpenCutoff = 22000f, FarCutoff = 2500f;
        /// <summary>Distances (m) entre lesquelles la coupure descend de OpenCutoff à FarCutoff.</summary>
        public const float CutoffNear = 5f, CutoffFar = 300f;
        /// <summary>Distances (m) entre lesquelles un tir passe de la version proche à la version lointaine.</summary>
        public const float FarBlendStart = 15f, FarBlendEnd = 70f;

        public static float PropagationDelay(float distance) => Mathf.Max(0f, distance) / SpeedOfSound;
        public static float PropagationDelay(Vector3 source, Vector3 listener) => PropagationDelay(Vector3.Distance(source, listener));

        /// <summary>
        /// Absorption de l'air et du terrain, exagérée pour la lisibilité : coupure interpolée en échelle
        /// logarithmique de fréquence (environ 11 kHz à 50 m, 7 kHz à 100 m, 4 kHz à 200 m, 2,5 kHz à 300 m).
        /// </summary>
        public static float LowPassCutoff(float distance)
        {
            if (distance <= CutoffNear) return OpenCutoff;
            float t = Mathf.Clamp01((distance - CutoffNear) / (CutoffFar - CutoffNear));
            return OpenCutoff * Mathf.Pow(FarCutoff / OpenCutoff, Mathf.Pow(t, 0.6f));
        }

        /// <summary>Part de la version lointaine d'un tir (0 = proche seule, 1 = lointaine seule).</summary>
        public static float FarBlend(float distance)
        {
            float t = Mathf.Clamp01((distance - FarBlendStart) / (FarBlendEnd - FarBlendStart));
            return t * t * (3f - 2f * t);
        }

        public static SoundId ShotSound(WeaponId id) => id switch
        {
            WeaponId.Pistol => SoundId.ShotPistol, WeaponId.Rifle => SoundId.ShotRifle,
            WeaponId.Shotgun => SoundId.ShotShotgun, _ => SoundId.ShotSniper,
        };

        public static SoundId FarShotSound(WeaponId id) => id switch
        {
            WeaponId.Pistol => SoundId.ShotPistolFar, WeaponId.Rifle => SoundId.ShotRifleFar,
            WeaponId.Shotgun => SoundId.ShotShotgunFar, _ => SoundId.ShotSniperFar,
        };

        public static SoundId CasingSound(WeaponId id) => id == WeaponId.Shotgun ? SoundId.CasingShell : SoundId.CasingBrass;

        /// <summary>Hauteur relative de la douille : la .308 du fusil de précision est plus grosse, donc plus grave.</summary>
        public static float CasingPitch(WeaponId id) => id switch
        {
            WeaponId.Pistol => 1.12f, WeaponId.Sniper => 0.82f, _ => 1f,
        };
    }

    /// <summary>Choix d'une variante au hasard, jamais la même deux fois de suite.</summary>
    public static class VariantPicker
    {
        /// <param name="count">Nombre de variantes.</param>
        /// <param name="last">Variante jouée la fois précédente (-1 : aucune).</param>
        /// <param name="random01">Tirage uniforme dans [0, 1).</param>
        public static int Next(int count, int last, float random01)
        {
            if (count <= 1) return 0;
            bool exclude = last >= 0 && last < count;
            int choices = exclude ? count - 1 : count;
            int idx = Mathf.Min(choices - 1, (int)(Mathf.Clamp01(random01) * choices));
            if (exclude && idx >= last) idx++;
            return idx;
        }
    }

    /// <summary>
    /// Déclenche un pas tous les Stride mètres parcourus à l'horizontale par la tête.
    /// Ignore la marche sur place (vitesse trop faible) et les sauts (cran de rotation, téléportation).
    /// </summary>
    public sealed class FootstepTracker
    {
        public float Stride = 0.7f;
        /// <summary>Sous cette vitesse horizontale (m/s), on se penche ou on piétine : pas de pas.</summary>
        public float MinSpeed = 0.25f;
        /// <summary>Au-delà (m/s), c'est un saut de repère, pas une marche.</summary>
        public float MaxSpeed = 5f;

        Vector3 _last;
        bool _hasLast, _moving;
        float _acc;

        public void Reset() { _hasLast = false; _moving = false; _acc = 0f; }

        public bool Feed(Vector3 headPosition, float dt)
        {
            if (!_hasLast) { _last = headPosition; _hasLast = true; return false; }
            var delta = headPosition - _last;
            _last = headPosition;
            delta.y = 0f;
            float meters = delta.magnitude;
            float speed = dt > 1e-5f ? meters / dt : 0f;
            if (speed > MaxSpeed) return false;
            if (speed < MinSpeed)
            {
                _moving = false;
                return false;
            }
            if (!_moving)
            {
                // Le premier pas tombe tôt après la mise en marche, comme un vrai premier pas.
                _moving = true;
                _acc = Mathf.Max(_acc, Stride * 0.5f);
            }
            _acc += meters;
            if (_acc < Stride) return false;
            _acc -= Stride;
            return true;
        }
    }

    /// <summary>
    /// Limite de voix : réserve une voix pour une durée ; si toutes sont occupées, vole la moins importante
    /// (puis la plus ancienne), ou refuse si toutes sont plus importantes que le son demandé.
    /// </summary>
    public sealed class VoiceAllocator
    {
        readonly int[] _importance;
        readonly float[] _start, _end;

        public VoiceAllocator(int voices)
        {
            _importance = new int[voices];
            _start = new float[voices];
            _end = new float[voices];
            for (int i = 0; i < voices; i++) _end[i] = float.NegativeInfinity;
        }

        public int Count => _end.Length;

        public int Allocate(int importance, float now, float duration)
        {
            int slot = -1;
            for (int i = 0; i < _end.Length; i++)
                if (_end[i] <= now) { slot = i; break; }
            if (slot < 0)
            {
                for (int i = 0; i < _end.Length; i++)
                {
                    if (_importance[i] > importance) continue;
                    if (slot < 0 || _importance[i] < _importance[slot] ||
                        (_importance[i] == _importance[slot] && _start[i] < _start[slot]))
                        slot = i;
                }
                if (slot < 0) return -1;
            }
            _importance[slot] = importance;
            _start[slot] = now;
            _end[slot] = now + Mathf.Max(0.01f, duration);
            return slot;
        }

        /// <summary>Réutilise une voix précise (remplacement du plus ancien exemplaire d'un même son).</summary>
        public int Reassign(int slot, int importance, float now, float duration)
        {
            _importance[slot] = importance;
            _start[slot] = now;
            _end[slot] = now + Mathf.Max(0.01f, duration);
            return slot;
        }

        public bool IsActive(int slot, float now) => _end[slot] > now;
        public float StartTime(int slot) => _start[slot];

        public void Release(int slot, float now)
        {
            if (slot >= 0 && slot < _end.Length) _end[slot] = Mathf.Min(_end[slot], now);
        }

        public int Active(float now)
        {
            int n = 0;
            foreach (var e in _end) if (e > now) n++;
            return n;
        }
    }

    /// <summary>Un son à jouer à un instant donné d'une séquence (secondes depuis le début).</summary>
    public readonly struct SoundCue
    {
        public readonly float Time;
        public readonly SoundId Id;
        public SoundCue(float time, SoundId id) { Time = time; Id = id; }
        public override string ToString() => $"{Time:0.00}s {Id}";
    }

    /// <summary>
    /// Séquences de rechargement calées sur WeaponSpec.ReloadSeconds (instants en fraction de la durée).
    /// Rechargement à vide : on relâche aussi la culasse ou la glissière (ou on pompe) ; rechargement tactique : non.
    /// </summary>
    public static class ReloadSequence
    {
        /// <summary>Le dernier son démarre au moins EndMargin avant la fin du rechargement.</summary>
        public const float EndMargin = 0.25f;
        const float InsertSpacingMin = 0.18f;

        public static List<SoundCue> For(WeaponId id, int magazine, int reserve)
        {
            var spec = WeaponCatalog.Get(id);
            float r = spec.ReloadSeconds;
            bool empty = magazine <= 0;
            var cues = new List<SoundCue>();
            switch (id)
            {
                case WeaponId.Pistol:
                    cues.Add(new SoundCue(0.08f * r, SoundId.MagOutPistol));
                    cues.Add(new SoundCue(0.50f * r, SoundId.MagInPistol));
                    if (empty) cues.Add(new SoundCue(0.78f * r, SoundId.SlideRelease));
                    break;
                case WeaponId.Rifle:
                    cues.Add(new SoundCue(0.08f * r, SoundId.MagOutRifle));
                    cues.Add(new SoundCue(0.48f * r, SoundId.MagInRifle));
                    if (empty) cues.Add(new SoundCue(0.72f * r, SoundId.ChargingHandle));
                    break;
                case WeaponId.Sniper:
                    cues.Add(new SoundCue(0.05f * r, SoundId.BoltOpen));
                    cues.Add(new SoundCue(0.22f * r, SoundId.MagOutSniper));
                    cues.Add(new SoundCue(0.52f * r, SoundId.MagInSniper));
                    cues.Add(new SoundCue(0.76f * r, SoundId.BoltClose));
                    break;
                case WeaponId.Shotgun:
                {
                    // Une cartouche glissée dans le magasin tubulaire par cartouche manquante (dans la limite de la réserve).
                    int shells = Mathf.Max(1, Mathf.Min(spec.MagazineSize - Mathf.Max(0, magazine), Mathf.Max(1, reserve)));
                    float start = 0.1f * r;
                    float end = (empty ? 0.72f : 0.86f) * r - EndMargin * 0.5f;
                    float spacing = shells > 1 ? (end - start) / (shells - 1) : 0f;
                    if (shells > 1 && spacing < InsertSpacingMin)
                    {
                        shells = 1 + (int)((end - start) / InsertSpacingMin);
                        spacing = (end - start) / (shells - 1);
                    }
                    spacing = Mathf.Min(spacing, 0.3f);
                    for (int i = 0; i < shells; i++) cues.Add(new SoundCue(start + i * spacing, SoundId.ShellInsert));
                    if (empty) cues.Add(new SoundCue(0.78f * r, SoundId.PumpRack));
                    break;
                }
            }
            return cues;
        }
    }

    /// <summary>Sons de mécanique qui suivent chaque tir : pompe du fusil à pompe, verrou du fusil de précision.</summary>
    public static class ShotCycle
    {
        static readonly List<SoundCue> None = new List<SoundCue>();
        static readonly List<SoundCue> Shotgun = new List<SoundCue> { new SoundCue(0.28f, SoundId.PumpRack) };
        static readonly List<SoundCue> Sniper = new List<SoundCue>
        {
            new SoundCue(0.42f, SoundId.BoltOpen), new SoundCue(0.78f, SoundId.BoltClose),
        };

        public static IReadOnlyList<SoundCue> For(WeaponId id) => id switch
        {
            WeaponId.Shotgun => Shotgun, WeaponId.Sniper => Sniper, _ => None,
        };

        /// <summary>Instant (après le tir) où la douille éjectée touche le sol : chute d'environ 1,3 m, plus l'éjection.</summary>
        public static float CasingLandingTime(WeaponId id) => id switch
        {
            WeaponId.Shotgun => 0.28f + 0.12f + 0.5f, // éjectée par la pompe
            WeaponId.Sniper => 0.42f + 0.15f + 0.5f,  // éjectée à l'ouverture du verrou
            _ => 0.5f,
        };
    }
}
