using System;
using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Formes de réticule. Valeurs lues par ReflexSight.shader (<c>_ReticleType</c>) : ne pas renuméroter.</summary>
    public enum Reticle : byte { Dot, DotCircle, Chevron, CircleDot, CircleCross, Triangle, Horseshoe }

    public enum ReticleColor : byte { Red, Green }

    /// <summary>
    /// Palette d'une lunette numérique : vision nocturne Normal = phosphore vert, Alternate = blanc ;
    /// thermique Normal = blanc-chaud, Alternate = noir-chaud.
    /// </summary>
    public enum LensPalette : byte { Normal, Alternate }

    /// <summary>Réglages d'un viseur point rouge / holo.</summary>
    public readonly struct SightSettings : IEquatable<SightSettings>
    {
        public readonly Reticle Reticle;
        public readonly ReticleColor Color;

        public SightSettings(Reticle reticle, ReticleColor color) { Reticle = reticle; Color = color; }

        public bool Equals(SightSettings o) => Reticle == o.Reticle && Color == o.Color;
        public override bool Equals(object obj) => obj is SightSettings o && Equals(o);
        public override int GetHashCode() => (int)Reticle | (int)Color << 8;
        public override string ToString() => $"{Reticle} {Color}";
    }

    /// <summary>Réticules proposés par viseur, couleurs, tailles (en degrés, lisibles au casque).</summary>
    public static class SightReticles
    {
        static readonly Reticle[] RedDot = { Reticle.Dot, Reticle.DotCircle, Reticle.Chevron };
        static readonly Reticle[] Holo = { Reticle.CircleDot, Reticle.CircleCross, Reticle.Triangle, Reticle.Horseshoe };
        static readonly Reticle[] None = Array.Empty<Reticle>();

        public static readonly Color Red = new Color(1f, 0.12f, 0.06f, 1f);
        public static readonly Color Green = new Color(0.2f, 1f, 0.25f, 1f);

        public static IReadOnlyList<Reticle> For(Optic optic) =>
            optic == Optic.RedDot ? RedDot : optic == Optic.Holo ? Holo : None;

        public static bool IsAdjustable(Optic optic) => For(optic).Count > 0;

        /// <summary>Lunettes numériques : le bouton change la palette.</summary>
        public static bool HasPalette(Optic optic) => optic == Optic.NightVision || optic == Optic.Thermal;

        /// <summary>Viseur qui a un bouton de réglage (réticule et couleur, ou palette).</summary>
        public static bool IsTunable(Optic optic) => IsAdjustable(optic) || HasPalette(optic);

        /// <summary>Réticule de départ : le look d'avant les réglages (point ; cercle + point pour le holo), en rouge.</summary>
        public static SightSettings Default(Optic optic)
        {
            var list = For(optic);
            return new SightSettings(list.Count > 0 ? list[0] : Reticle.Dot, ReticleColor.Red);
        }

        /// <summary>Réticule suivant dans la liste du viseur (un réticule étranger repart du premier).</summary>
        public static Reticle Next(Optic optic, Reticle current)
        {
            var list = For(optic);
            if (list.Count == 0) return current;
            for (int i = 0; i < list.Count; i++)
                if (list[i] == current) return list[(i + 1) % list.Count];
            return list[0];
        }

        public static bool Contains(Optic optic, Reticle r)
        {
            var list = For(optic);
            for (int i = 0; i < list.Count; i++) if (list[i] == r) return true;
            return false;
        }

        public static ReticleColor NextColor(ReticleColor c) => c == ReticleColor.Red ? ReticleColor.Green : ReticleColor.Red;

        public static Color ToColor(ReticleColor c) => c == ReticleColor.Green ? Green : Red;

        /// <summary>Rayon angulaire du cercle (0 = pas de cercle).</summary>
        public static float RingRadiusDeg(Reticle r) => r switch
        {
            Reticle.DotCircle => 0.9f,
            Reticle.CircleDot => 1.08f,
            Reticle.CircleCross => 1.08f,
            Reticle.Horseshoe => 1.08f,
            _ => 0f,
        };
    }

    /// <summary>
    /// Réglages des viseurs d'un joueur. Aujourd'hui un joueur a un seul exemplaire de chaque type : le réglage est
    /// rangé par type (l'étape des viseurs physiques le rattachera à l'objet).
    /// </summary>
    public sealed class SightSettingsBook
    {
        readonly Dictionary<Optic, SightSettings> _settings = new Dictionary<Optic, SightSettings>();
        readonly Dictionary<Optic, LensPalette> _palettes = new Dictionary<Optic, LensPalette>();

        public LensPalette GetPalette(Optic optic) => _palettes.TryGetValue(optic, out var p) ? p : LensPalette.Normal;

        public bool NextPalette(Optic optic)
        {
            if (!SightReticles.HasPalette(optic)) return false;
            _palettes[optic] = GetPalette(optic) == LensPalette.Normal ? LensPalette.Alternate : LensPalette.Normal;
            return true;
        }

        public SightSettings Get(Optic optic) => _settings.TryGetValue(optic, out var s) ? s : SightReticles.Default(optic);

        /// <summary>Remet des réglages (reçus du réseau) ; un réticule qui n'existe pas sur ce viseur redevient celui par défaut.</summary>
        public void Set(Optic optic, SightSettings s)
        {
            if (!SightReticles.IsAdjustable(optic)) return;
            var r = SightReticles.Contains(optic, s.Reticle) ? s.Reticle : SightReticles.Default(optic).Reticle;
            _settings[optic] = new SightSettings(r, s.Color);
        }

        public bool NextReticle(Optic optic)
        {
            if (!SightReticles.IsAdjustable(optic)) return false;
            var s = Get(optic);
            _settings[optic] = new SightSettings(SightReticles.Next(optic, s.Reticle), s.Color);
            return true;
        }

        public bool NextColor(Optic optic)
        {
            if (!SightReticles.IsAdjustable(optic)) return false;
            var s = Get(optic);
            _settings[optic] = new SightSettings(s.Reticle, SightReticles.NextColor(s.Color));
            return true;
        }
    }
}
