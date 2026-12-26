using UnityEngine;
using VRFPS.Core;

namespace VRFPS.UI
{
    /// <summary>Fondu linéaire des HUD : 0 → 1 (ou 1 → 0) en 0,15 s.</summary>
    public static class HudFade
    {
        public const float FadeSeconds = 0.15f;

        public static float Step(float current, bool visible, float dt) =>
            Mathf.Clamp01(current + (visible ? 1f : -1f) * dt / FadeSeconds);
    }

    public static class HudText
    {
        /// <summary>Balles dans l'arme : « 29+1 » (chargeur + chambre), ou « 12 » sans cartouche chambrée.</summary>
        public static string Loaded(AmmoState a) => a.Chambered ? $"{a.Magazine}+1" : a.Magazine.ToString();

        public static string Ammo(AmmoState a) => $"{Loaded(a)} / {a.Reserve}";

        public static string Mode(FireMode m) => m switch
        {
            FireMode.Burst => "RAFALE",
            FireMode.Auto => "AUTO",
            FireMode.Safe => "SÛR",
            _ => "SEMI",
        };

        public static string Optic(Optic o) => o switch
        {
            Core.Optic.RedDot => "Point rouge ×1",
            Core.Optic.Holo => "Holo ×1",
            Core.Optic.Scope4x => "Lunette ×4",
            Core.Optic.Scope8x => "Lunette ×8",
            Core.Optic.NightVision => "Vision nocturne ×4",
            Core.Optic.Thermal => "Thermique ×3",
            Core.Optic.Suppressor => "Silencieux",
            Core.Optic.Flashlight => "Lampe",
            Core.Optic.Laser => "Laser",
            _ => "Mire",
        };

        public static string Distance(float? meters) => meters.HasValue ? $"{Mathf.RoundToInt(meters.Value)} m" : "— m";
    }

    /// <summary>Œil directeur (réglage PlayerPrefs « vrfps.dominantEye » = left/right, droit par défaut).</summary>
    public static class HudEye
    {
        public const string PrefKey = "vrfps.dominantEye";
        public const float HalfIpd = 0.032f;

        public static bool LeftDominant => PlayerPrefs.GetString(PrefKey, "right") == "left";

        /// <summary>Un seul œil, au milieu : joueur à l'écran (clavier-souris).</summary>
        public static bool Centered;

        public static Vector3 Position(Pose head) => Centered ? head.position :
            head.position + head.rotation * Vector3.right * (LeftDominant ? -HalfIpd : HalfIpd);
    }
}
