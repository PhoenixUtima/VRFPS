#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using VRFPS.Core;

namespace VRFPS.Audio.Synth
{
    /// <summary>Définition d'un son : recette de synthèse, nombre de variantes, durée et réglages de lecture.</summary>
    public sealed class SoundDef
    {
        public SoundId Id;
        public string Folder;
        public int Variants = 1;
        /// <summary>Durée exacte du clip (s).</summary>
        public float Duration;
        /// <summary>Remplit le tampon (déjà à la bonne longueur) pour une variante.</summary>
        public Action<float[], int, Rng> Render;
        public float Peak = 0.89f; // -1 dBFS
        public bool Loop;

        // Réglages de lecture recopiés dans la banque.
        public float Volume = 1f, MinDistance = 2f, MaxDistance = 100f, PitchJitter = 0.03f, VolumeJitter = 0.08f;
        public bool Spatial = true;
        public int Importance = 50;
        /// <summary>Exemplaires simultanés au plus (0 = sans limite) : au-delà, le plus ancien est remplacé.</summary>
        public int MaxInstances = 3;

        public string FileName(int variant) => $"{Id}_{variant + 1}.wav";
    }

    /// <summary>
    /// Catalogue de tous les sons. Les recettes détaillées (couches, enveloppes, filtres) sont commentées
    /// dans GunSynth, MechSynth, TargetSynth, UiSynth et AmbienceSynth.
    /// </summary>
    public static class SoundCatalog
    {
        static List<SoundDef> s_All;

        public static IReadOnlyList<SoundDef> All => s_All ??= Build();

        public static SoundDef Get(SoundId id) => All.First(d => d.Id == id);

        /// <summary>
        /// Calcule une variante : tampon de la bonne longueur, recette, puis finition commune
        /// (nettoyage, suppression du continu, fondu de fin anti-clic, normalisation du pic).
        /// Les boucles ne reçoivent que la normalisation (un gain unique ne casse pas le raccord).
        /// </summary>
        public static float[] Render(SoundDef def, int variant)
        {
            var buf = new float[Dsp.Samples(def.Duration)];
            var rng = new Rng((int)def.Id * 7919 + variant * 104729 + 17);
            def.Render(buf, variant, rng);
            Dsp.Sanitize(buf);
            if (!def.Loop)
            {
                Dsp.RemoveDc(buf, 20);
                Dsp.FadeOut(buf, Math.Clamp(def.Duration * 0.12, 0.005, 0.25));
            }
            Dsp.Normalize(buf, def.Peak);
            return buf;
        }

        static List<SoundDef> Build()
        {
            var list = new List<SoundDef>();

            // ---------- Tirs ----------
            foreach (var w in new[] { WeaponId.Pistol, WeaponId.Rifle, WeaponId.Shotgun, WeaponId.Sniper, WeaponId.Smg })
            {
                var p = GunSynth.Params(w);
                var weapon = w;
                float vol = w switch { WeaponId.Pistol => 0.8f, WeaponId.Smg => 0.8f, WeaponId.Rifle => 0.9f, _ => 1f };
                list.Add(new SoundDef
                {
                    Id = Acoustics.ShotSound(w), Folder = "Shots", Variants = 3, Duration = p.Duration,
                    Render = (b, v, r) => GunSynth.Render(b, weapon, v, r, far: false),
                    Volume = vol, MinDistance = 6f, MaxDistance = 600f, PitchJitter = 0.025f, VolumeJitter = 0.06f, Importance = 90, MaxInstances = 6,
                });
                list.Add(new SoundDef
                {
                    Id = Acoustics.FarShotSound(w), Folder = "Shots", Variants = 2, Duration = p.FarDuration,
                    Render = (b, v, r) => GunSynth.Render(b, weapon, v, r, far: true),
                    Volume = vol, MinDistance = 6f, MaxDistance = 600f, PitchJitter = 0.03f, VolumeJitter = 0.06f, Importance = 85, MaxInstances = 4,
                });
            }

            foreach (var w in new[] { WeaponId.Pistol, WeaponId.Rifle, WeaponId.Sniper })
            {
                var weapon = w;
                list.Add(new SoundDef
                {
                    Id = Acoustics.QuietShotSound(w), Folder = "Shots", Variants = 2, Duration = 0.5f,
                    Render = (b, v, r) => GunSynth.RenderQuiet(b, weapon, v, r),
                    Volume = 0.5f, MinDistance = 2f, MaxDistance = 90f, PitchJitter = 0.03f, VolumeJitter = 0.06f, Importance = 88, MaxInstances = 6,
                });
            }

            // ---------- Mécanique ----------
            SoundDef Mech(SoundId id, float duration, Action<float[], int, Rng> render, int variants = 1, float volume = 0.6f) =>
                new SoundDef
                {
                    Id = id, Folder = "Mechanics", Variants = variants, Duration = duration, Render = render, Volume = volume,
                    MinDistance = 0.6f, MaxDistance = 25f, PitchJitter = 0.03f, VolumeJitter = 0.08f, Importance = 70, MaxInstances = 3,
                };
            list.Add(Mech(SoundId.MagOutPistol, 0.45f, (b, v, r) => MechSynth.MagOut(b, r, 0.72f)));
            list.Add(Mech(SoundId.MagInPistol, 0.4f, (b, v, r) => MechSynth.MagIn(b, r, 0.72f)));
            list.Add(Mech(SoundId.SlideRelease, 0.4f, (b, v, r) => MechSynth.SlideRelease(b, r)));
            list.Add(Mech(SoundId.MagOutRifle, 0.45f, (b, v, r) => MechSynth.MagOut(b, r, 1f)));
            list.Add(Mech(SoundId.MagInRifle, 0.4f, (b, v, r) => MechSynth.MagIn(b, r, 1f)));
            list.Add(Mech(SoundId.ChargingHandle, 0.6f, (b, v, r) => MechSynth.ChargingHandle(b, r)));
            list.Add(Mech(SoundId.ShellInsert, 0.32f, (b, v, r) => MechSynth.ShellInsert(b, r), variants: 3));
            list.Add(Mech(SoundId.PumpRack, 0.6f, (b, v, r) => MechSynth.PumpRack(b, r), variants: 2, volume: 0.75f));
            list.Add(Mech(SoundId.MagOutSniper, 0.45f, (b, v, r) => MechSynth.MagOut(b, r, 1.15f)));
            list.Add(Mech(SoundId.MagInSniper, 0.4f, (b, v, r) => MechSynth.MagIn(b, r, 1.15f)));
            list.Add(Mech(SoundId.BoltOpen, 0.42f, (b, v, r) => MechSynth.BoltOpen(b, r), volume: 0.7f));
            list.Add(Mech(SoundId.BoltClose, 0.42f, (b, v, r) => MechSynth.BoltClose(b, r), volume: 0.7f));
            list.Add(Mech(SoundId.DryFire, 0.18f, (b, v, r) => MechSynth.DryFire(b, r), variants: 2, volume: 0.55f));
            list.Add(Mech(SoundId.FireSelector, 0.15f, (b, v, r) => MechSynth.FireSelector(b, r), volume: 0.45f));
            list.Add(new SoundDef
            {
                Id = SoundId.CasingBrass, Folder = "Mechanics", Variants = 4, Duration = 0.7f,
                Render = (b, v, r) => MechSynth.CasingBrass(b, r),
                Volume = 0.35f, MinDistance = 0.8f, MaxDistance = 20f, PitchJitter = 0.07f, VolumeJitter = 0.2f, Importance = 40, MaxInstances = 4,
            });
            list.Add(new SoundDef
            {
                Id = SoundId.CasingShell, Folder = "Mechanics", Variants = 3, Duration = 0.5f,
                Render = (b, v, r) => MechSynth.CasingShell(b, r),
                Volume = 0.4f, MinDistance = 0.8f, MaxDistance = 20f, PitchJitter = 0.07f, VolumeJitter = 0.2f, Importance = 40, MaxInstances = 3,
            });

            // ---------- Cibles ----------
            list.Add(new SoundDef
            {
                Id = SoundId.SteelDing, Folder = "Targets", Variants = 4, Duration = 2.4f,
                Render = (b, v, r) => TargetSynth.SteelDing(b, v, r),
                Volume = 1f, MinDistance = 25f, MaxDistance = 600f, PitchJitter = 0.03f, VolumeJitter = 0.08f, Importance = 88, MaxInstances = 4,
            });
            list.Add(new SoundDef
            {
                Id = SoundId.TargetFall, Folder = "Targets", Variants = 2, Duration = 1f,
                Render = (b, v, r) => TargetSynth.Fall(b, v, r),
                Volume = 0.8f, MinDistance = 15f, MaxDistance = 500f, PitchJitter = 0.04f, Importance = 60, MaxInstances = 3,
            });
            list.Add(new SoundDef
            {
                Id = SoundId.TargetRaise, Folder = "Targets", Variants = 1, Duration = 1f,
                Render = (b, v, r) => TargetSynth.Raise(b, v, r),
                Volume = 0.6f, MinDistance = 10f, MaxDistance = 400f, PitchJitter = 0.04f, Importance = 55, MaxInstances = 3,
            });
            list.Add(new SoundDef
            {
                Id = SoundId.ImpactDirt, Folder = "Targets", Variants = 3, Duration = 0.6f,
                Render = (b, v, r) => TargetSynth.Dirt(b, r),
                Volume = 0.5f, MinDistance = 8f, MaxDistance = 300f, PitchJitter = 0.08f, VolumeJitter = 0.15f, Importance = 45, MaxInstances = 3,
            });

            list.Add(new SoundDef
            {
                Id = SoundId.BulletCrack, Folder = "Targets", Variants = 4, Duration = 0.4f,
                Render = (b, v, r) => TargetSynth.Crack(b, r),
                Volume = 0.8f, MinDistance = 1.5f, MaxDistance = 12f, PitchJitter = 0.08f, VolumeJitter = 0.12f, Importance = 90, MaxInstances = 3,
            });

            // ---------- Interface ----------
            SoundDef Ui(SoundId id, float duration, Action<float[], int, Rng> render, float volume = 0.5f, bool spatial = false) =>
                new SoundDef
                {
                    Id = id, Folder = "UI", Duration = duration, Render = render, Volume = volume, Spatial = spatial,
                    MinDistance = 0.5f, MaxDistance = 15f, PitchJitter = 0.01f, VolumeJitter = 0.03f, Importance = 100, MaxInstances = 2,
                };
            list.Add(Ui(SoundId.RangeBeep, 0.16f, (b, v, r) => UiSynth.Beep(b, 1900, 0.09), volume: 0.6f, spatial: true));
            list.Add(Ui(SoundId.RangeGo, 0.5f, (b, v, r) => UiSynth.Beep(b, 2700, 0.4), volume: 0.8f, spatial: true));
            list.Add(Ui(SoundId.RangeEnd, 0.95f, (b, v, r) => UiSynth.Beep(b, 2700, 0.24, 0.36, 2), volume: 0.8f, spatial: true));
            list.Add(Ui(SoundId.MenuOpen, 0.36f, (b, v, r) => UiSynth.Whoosh(b, r, rising: true)));
            list.Add(Ui(SoundId.MenuClose, 0.3f, (b, v, r) => UiSynth.Whoosh(b, r, rising: false)));
            list.Add(Ui(SoundId.MenuHover, 0.06f, (b, v, r) => UiSynth.Hover(b, r), volume: 0.3f));
            list.Add(Ui(SoundId.TapeBurst, 0.95f, (b, v, r) => UiSynth.Burst(b, r), volume: 0.42f));
            list.Add(Ui(SoundId.MenuTape, 0.24f, (b, v, r) => UiSynth.Tape(b, r), volume: 0.16f));
            list.Add(Ui(SoundId.MenuSelect, 0.5f, (b, v, r) => UiSynth.Select(b, r), volume: 0.35f));
            list.Add(Ui(SoundId.MenuDenied, 0.24f, (b, v, r) => UiSynth.Denied(b, r), volume: 0.25f));
            list.Add(Ui(SoundId.Confirm, 0.22f, (b, v, r) => UiSynth.Confirm(b, r), volume: 0.6f));
            list.Add(Ui(SoundId.Stamp, 1f, (b, v, r) => UiSynth.Confirm(b, r), volume: 0.7f));
            list.Add(Ui(SoundId.TicketPrint, 0.42f, (b, v, r) => UiSynth.Tape(b, r), volume: 0.22f));
            list.Add(Ui(SoundId.BeltRun, 2.1f, (b, v, r) => UiSynth.Belt(b, r), volume: 0.5f));
            list.Add(Ui(SoundId.PaintSpray, 0.5f, (b, v, r) => UiSynth.Spray(b, r), volume: 0.3f));
            list.Add(Ui(SoundId.TankShut, 0.3f, (b, v, r) => MechSynth.Clack(b, 0, 0.5f, 1.4f, 1f, r), volume: 0.5f));
            list.Add(Ui(SoundId.PenStroke, 0.26f, (b, v, r) => UiSynth.Rub(b, r, 3, 4300, 0.9f), volume: 0.22f));
            list.Add(Ui(SoundId.Corrector, 0.42f, (b, v, r) => UiSynth.Rub(b, r, 5, 1500, 0.6f), volume: 0.16f));
            list.Add(Ui(SoundId.OpticAttach, 0.36f, (b, v, r) => UiSynth.OpticAttach(b, r), volume: 0.8f, spatial: true));
            list.Add(Ui(SoundId.OpticDetach, 0.3f, (b, v, r) => UiSynth.OpticDetach(b, r), volume: 0.5f, spatial: true));
            list.Add(Ui(SoundId.WeaponGrab, 0.26f, (b, v, r) => UiSynth.Grab(b, r), volume: 0.45f, spatial: true));
            list.Add(Ui(SoundId.WeaponRelease, 0.2f, (b, v, r) => UiSynth.Release(b, r), volume: 0.35f, spatial: true));

            // ---------- Ambiance ----------
            list.Add(new SoundDef
            {
                Id = SoundId.WindLoop, Folder = "Ambience", Duration = AmbienceSynth.WindLoopSeconds, Loop = true, Peak = 0.7f,
                Render = (b, v, r) => AmbienceSynth.Wind(b, r),
                Volume = 0.12f, Spatial = false, PitchJitter = 0f, VolumeJitter = 0f, Importance = 100, MaxInstances = 1,
            });
            list.Add(new SoundDef
            {
                Id = SoundId.BirdCall, Folder = "Ambience", Variants = 4, Duration = 2f,
                Render = (b, v, r) => AmbienceSynth.Bird(b, v, r),
                Volume = 0.35f, MinDistance = 8f, MaxDistance = 150f, PitchJitter = 0.05f, VolumeJitter = 0.2f, Importance = 20, MaxInstances = 2,
            });
            list.Add(new SoundDef
            {
                Id = SoundId.FootstepGravel, Folder = "Ambience", Variants = 4, Duration = 0.42f,
                Render = (b, v, r) => AmbienceSynth.Footstep(b, r),
                Volume = 0.45f, MinDistance = 1.5f, MaxDistance = 25f, PitchJitter = 0.06f, VolumeJitter = 0.15f, Importance = 35, MaxInstances = 6, // 10 joueurs et bots
            });

            // ---------- Alentours ----------
            SoundDef Around(SoundId id, string folder, float duration, Action<float[], int, Rng> render, float volume, float near, float far, int importance, int instances = 2) =>
                new SoundDef { Id = id, Folder = folder, Duration = duration, Render = render, Volume = volume, MinDistance = near, MaxDistance = far, PitchJitter = 0.05f, VolumeJitter = 0.12f, Importance = importance, MaxInstances = instances };
            list.Add(Around(SoundId.DogBark, "Ambience", 1.2f, (b, v, r) => WorldSynth.Bark(b, r), 0.35f, 14f, 220f, 18, 1));
            list.Add(Around(SoundId.CrowCall, "Ambience", 1f, (b, v, r) => WorldSynth.Caw(b, r), 0.3f, 12f, 200f, 18));
            list.Add(Around(SoundId.WingBurst, "Ambience", 2.2f, (b, v, r) => WorldSynth.Wings(b, r), 0.55f, 5f, 90f, 55, 3));
            list.Add(Around(SoundId.DistantBattle, "Ambience", 6f, (b, v, r) => WorldSynth.Rumble(b, r), 0.8f, 150f, 1500f, 25));
            var night = Around(SoundId.NightLoop, "Ambience", 10f, (b, v, r) => WorldSynth.Crickets(b, r), 0.09f, 1f, 10f, 100, 1);
            (night.Loop, night.Spatial, night.Peak) = (true, false, 0.7f);
            list.Add(night);
            var rain = Around(SoundId.RainLoop, "Ambience", 10f, (b, v, r) => WorldSynth.Rain(b, r), 0.34f, 1f, 10f, 100, 1);
            (rain.Loop, rain.Spatial, rain.Peak) = (true, false, 0.7f);
            list.Add(rain);
            list.Add(Around(SoundId.Thunder, "Sky", 6f, (b, v, r) => WorldSynth.Rumble(b, r), 0.95f, 120f, 2500f, 90));
            list.Add(Around(SoundId.DoorOpen, "World", 1f, (b, v, r) => WorldSynth.Creak(b, r), 0.55f, 2f, 45f, 60));
            list.Add(Around(SoundId.DoorClose, "World", 0.6f, (b, v, r) => WorldSynth.Thud(b, r), 0.6f, 2.5f, 55f, 60));
            list.Add(Around(SoundId.GlassBreak, "World", 1.4f, (b, v, r) => WorldSynth.Glass(b, r), 0.8f, 5f, 140f, 80, 4));
            list.Add(Around(SoundId.WoodBreak, "World", 0.8f, (b, v, r) => WorldSynth.Splinter(b, r), 0.75f, 4f, 110f, 75, 3));
            list.Add(Around(SoundId.PowerCut, "World", 2.2f, (b, v, r) => WorldSynth.PowerCut(b, r), 0.95f, 9f, 260f, 88));
            list.Add(Around(SoundId.JetPass, "Sky", 8f, (b, v, r) => WorldSynth.Jet(b, r), 0.9f, 140f, 2500f, 92));
            list.Add(Around(SoundId.PlaneDrone, "Sky", 10f, (b, v, r) => WorldSynth.Drone(b, r), 0.9f, 140f, 2500f, 92));
            list.Add(Around(SoundId.AirGuns, "Sky", 1f, (b, v, r) => WorldSynth.Guns(b, r), 0.8f, 90f, 1500f, 70));
            list.Add(Around(SoundId.Explosion, "Sky", 4f, (b, v, r) => WorldSynth.Boom(b, r), 1f, 45f, 2000f, 98));
            var fire = Around(SoundId.FireLoop, "Sky", 10f, (b, v, r) => WorldSynth.Fire(b, r), 0.6f, 5f, 90f, 60, 1);
            (fire.Loop, fire.Peak) = (true, 0.7f);
            list.Add(fire);

            return list;
        }
    }
}
#endif
