using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Comment cette instance se lance : clavier-souris ou casque, hôte ou client, où est l'hôte.</summary>
    public readonly struct LaunchOptions
    {
        /// <summary>Tag Multiplayer Play Mode : ce joueur virtuel garde le casque au lieu du clavier.</summary>
        public const string VrTag = "VR";
        public const string KeyboardArg = "-clavier", HostArg = "-heberger", JoinArg = "-rejoindre", PortArg = "-port", BotsArg = "-bots",
            BridgeArg = "-pont", MeasureArg = "-mesure", MenuArg = "-menu", CodeArg = "-code", DirectoryArg = "-annuaire", OpenArg = "-ouvrir", CityArg = "-ville", ModeArg = "-mode", LobbyArg = "-prepa", SkyArg = "-ciel", WeatherArg = "-temps";

        public bool Keyboard { get; }
        public bool Client { get; }
        /// <summary>Adresse ou port demandés ; null : ceux de la scène.</summary>
        public string Address { get; }
        public ushort? Port { get; }
        /// <summary>Bots demandés au lancement (hôte) ; 0 : le réglage du menu décide seul.</summary>
        public int Bots { get; }
        /// <summary>Partie à travers un pont Cloudflare ; invité : <see cref="Address"/> est alors un nom de domaine.</summary>
        public bool Bridge { get; }
        /// <summary>Invité : mesurer la liaison pendant ce temps (s), l'écrire au journal, puis quitter ; 0 : non.</summary>
        public int MeasureSeconds { get; }

        /// <summary>Passer par le menu de démarrage : rien n'est demandé, ou « -menu » (au clavier avec « -clavier »).</summary>
        public bool Menu { get; }
        /// <summary>Hôte : à qui ouvrir la partie (« -ouvrir local » ou « -ouvrir internet ») ; sinon ce PC seulement.</summary>
        public MatchAccess Access { get; }
        /// <summary>Code exigé des invités (hôte) ou présenté à l'hôte (invité) ; avec « -menu » : rejoindre cette partie. Null : sans code.</summary>
        public string Code { get; }
        /// <summary>Autre annuaire des codes que celui du jeu (essais) ; null d'ordinaire.</summary>
        public string Directory { get; }

        /// <summary>Jouer en ville sans passer par le menu : graine demandée, 0 pour une ville au hasard ; null : au stand.</summary>
        public int? City { get; }
        /// <summary>Mode de jeu sans passer par le menu (« -mode equipes ») : <see cref="ModeWords"/>.</summary>
        public MatchMode Mode { get; }
        /// <summary>Passer par la salle de préparation sans venir du menu (« -prepa ») ; plus de 0 : la partie se lance seule après tant de secondes. Null : non.</summary>
        public int? Lobby { get; }
        /// <summary>Événement du ciel à jouer dès le début (« -ciel combat ») ; None : au hasard.</summary>
        public SkyEventKind Sky { get; }
        /// <summary>Temps imposé (« -temps pluie »), comme le réglage ; 0 : non.</summary>
        public int Weather { get; }
        public static readonly string[] SkyWords = { "", "patrouille", "transport", "artillerie", "combat" };
        public static readonly string[] ModeWords = { "libre", "melee", "equipes", "drapeau", "drapeaux", "zone", "survie", "royale" };

        public LaunchOptions(bool keyboard, bool client, string address = null, ushort? port = null, int bots = 0,
            bool bridge = false, int measureSeconds = 0, bool menu = false, string code = null, string directory = null,
            MatchAccess access = MatchAccess.Solo, int? city = null, MatchMode mode = MatchMode.Free, int? lobby = null, SkyEventKind sky = SkyEventKind.None, int weather = 0)
        {
            Weather = weather;
            Sky = sky;
            Lobby = lobby;
            Mode = mode;
            City = city;
            Access = access;
            Menu = menu;
            Code = code;
            Directory = directory;
            Bridge = bridge;
            MeasureSeconds = measureSeconds;
            Bots = bots;
            Keyboard = keyboard;
            Client = client;
            Address = address;
            Port = port;
        }

        /// <summary>
        /// Joueur virtuel : client, au clavier sauf tag <see cref="VrTag"/>. Sinon la ligne de commande : « -clavier »
        /// rejoint l'hôte, sauf « -heberger ». Sans rien de cela : le casque, par le menu.
        /// </summary>
        public static LaunchOptions Parse(IReadOnlyList<string> args, bool virtualPlayer, IReadOnlyList<string> tags)
        {
            bool Has(string a) { foreach (var x in args) if (string.Equals(x, a, StringComparison.OrdinalIgnoreCase)) return true; return false; }
            string After(string a)
            {
                for (int i = 0; i + 1 < args.Count; i++)
                    if (string.Equals(args[i], a, StringComparison.OrdinalIgnoreCase) && !args[i + 1].StartsWith("-")) return args[i + 1];
                return null;
            }
            bool vr = false;
            if (tags != null) foreach (var t in tags) vr |= t == VrTag;
            var address = After(JoinArg);
            bool keyboard = Has(KeyboardArg) || (virtualPlayer && !vr);
            bool menu = !virtualPlayer && (Has(MenuArg) || (!keyboard && !Has(HostArg) && address == null));
            bool client = !menu && !Has(HostArg) && (virtualPlayer || keyboard || address != null);
            ushort? port = ushort.TryParse(After(PortArg), NumberStyles.None, CultureInfo.InvariantCulture, out var p) && p > 0 ? p : (ushort?)null;
            int.TryParse(After(BotsArg), NumberStyles.None, CultureInfo.InvariantCulture, out int bots);
            int.TryParse(After(MeasureArg), NumberStyles.None, CultureInfo.InvariantCulture, out int measure);
            int.TryParse(After(CityArg), NumberStyles.None, CultureInfo.InvariantCulture, out int city);
            int.TryParse(After(LobbyArg), NumberStyles.None, CultureInfo.InvariantCulture, out int lobby);
            var code = JoinCode.Clean(After(CodeArg));
            var open = After(OpenArg);
            var access = string.Equals(open, "internet", StringComparison.OrdinalIgnoreCase) ? MatchAccess.Internet
                : string.Equals(open, "local", StringComparison.OrdinalIgnoreCase) ? MatchAccess.Lan : MatchAccess.Solo;
            var bridge = client ? BridgeRules.HostName(address) : null;
            return new LaunchOptions(keyboard, client, bridge ?? address, port, SessionRules.Clamp(SettingId.Bots, bots),
                bridge != null || (!client && Has(BridgeArg)), measure,
                menu, JoinCode.IsComplete(code) ? code : null, After(DirectoryArg), access, Has(CityArg) ? city : (int?)null,
                (MatchMode)Mathf.Max(0, Array.IndexOf(ModeWords, After(ModeArg)?.ToLowerInvariant())), Has(LobbyArg) ? lobby : (int?)null,
                (SkyEventKind)Mathf.Max(0, Array.IndexOf(SkyWords, After(SkyArg)?.ToLowerInvariant())),
                Mathf.Max(0, Array.IndexOf(WeatherRules.Words, After(WeatherArg)?.ToLowerInvariant())));
        }
    }

    public enum HeadsetState { Waiting, Headset, Keyboard }

    /// <summary>
    /// Partie lancée pour le casque : l'attendre tant qu'il peut encore démarrer (Link, SteamVR, casque pas encore mis),
    /// sauf si le joueur demande le clavier. Aucun logiciel de casque : le clavier, tout de suite.
    /// </summary>
    public static class HeadsetWait
    {
        /// <summary>Temps laissé à OpenXR pour se charger (s).</summary>
        public const float StartSeconds = 0.5f;

        public static HeadsetState Decide(bool available, bool running, float waited, bool keyboardAsked) =>
            running ? HeadsetState.Headset
            : keyboardAsked ? HeadsetState.Keyboard
            : available || waited < StartSeconds ? HeadsetState.Waiting
            : HeadsetState.Keyboard;
    }

    /// <summary>Joueur clavier-souris : où tenir l'arme et les mains d'après le regard (calculs purs).</summary>
    public static class DesktopAim
    {
        /// <summary>Poignée de l'arme à la hanche, par rapport aux yeux (m) ; x du côté de la main de tir.</summary>
        public static readonly Vector3 HipGrip = new Vector3(0.15f, -0.22f, 0.34f);
        /// <summary>Poignée devant l'œil en visant : arme longue, pistolet (m).</summary>
        public const float LongGunReach = 0.30f, PistolReach = 0.48f;
        /// <summary>Viseur jamais plus près de l'œil (m).</summary>
        public const float MinSightDistance = 0.08f;
        /// <summary>Jeu entre la bouche et l'écran visé de près (m) : sinon le laser partirait de derrière la tablette.</summary>
        public const float ScreenClearance = 0.10f;

        /// <summary>
        /// Arme à la hanche, bouche pointée sur <paramref name="target"/>. Cible plus proche que la bouche (tablette) :
        /// l'arme recule.
        /// </summary>
        public static Pose Hip(Pose eye, Vector3 gripLocal, Vector3 muzzleLocal, bool rightHand, Vector3 target)
        {
            float ahead = Vector3.Dot(target - eye.position, eye.rotation * Vector3.forward);
            float length = muzzleLocal.z - gripLocal.z;
            var offset = new Vector3(rightHand ? HipGrip.x : -HipGrip.x, HipGrip.y, Mathf.Min(HipGrip.z, ahead - ScreenClearance - length));
            var grip = eye.position + eye.rotation * offset;
            // La bouche n'est pas sur l'axe de la poignée : le point visé, vu de la poignée dans le repère de l'arme, est à
            // (dx, dy, portée). L'arme tourne pour l'amener sur la cible.
            var toTarget = target - grip;
            var m = muzzleLocal - gripLocal;
            float reach = Mathf.Sqrt(Mathf.Max(0.01f, toTarget.sqrMagnitude - m.x * m.x - m.y * m.y));
            var rot = Quaternion.LookRotation(toTarget, eye.rotation * Vector3.up)
                * Quaternion.Inverse(Quaternion.LookRotation(new Vector3(m.x, m.y, reach), Vector3.up));
            return new Pose(grip - rot * gripLocal, rot);
        }

        /// <summary>Arme relevée : poignée près de la poitrine (m, x du côté de la main de tir), canon vers le haut (degrés).</summary>
        public static readonly Vector3 RaisedGrip = new Vector3(0.08f, -0.28f, 0.18f);
        public const float RaisedPitch = 85f;

        /// <summary>
        /// Pas de place devant : l'arme se relève autour de sa poignée au lieu de reculer. <paramref name="amount"/> : 0 rien, 1 relevée.
        /// </summary>
        public static Pose Raise(Pose eye, Pose weapon, Vector3 gripLocal, bool rightHand, float amount)
        {
            // Sans l'inclinaison du regard ; regard vertical : le haut de la tête donne la direction.
            var ahead = Vector3.ProjectOnPlane(eye.rotation * Vector3.forward, Vector3.up);
            if (ahead.sqrMagnitude < 1e-4f) ahead = Vector3.ProjectOnPlane(eye.rotation * Vector3.up, Vector3.up);
            var upright = Quaternion.LookRotation(ahead, Vector3.up);
            var offset = RaisedGrip;
            if (!rightHand) offset.x = -offset.x;
            var grip = Vector3.Lerp(weapon.position + weapon.rotation * gripLocal, eye.position + upright * offset, amount);
            var rot = Quaternion.Slerp(weapon.rotation, upright * Quaternion.Euler(-RaisedPitch, 0f, 0f), amount);
            return new Pose(grip - rot * gripLocal, rot);
        }

        /// <summary>Arme en joue : ligne de visée (repère de l'arme) confondue avec le regard, viseur à cette distance de l'œil.</summary>
        public static Pose Sights(Pose eye, Vector3 sightLocal, Vector3 sightForwardLocal, float distance)
        {
            var rot = eye.rotation * Quaternion.Inverse(Quaternion.LookRotation(sightForwardLocal, Vector3.up));
            return new Pose(eye.position + eye.rotation * Vector3.forward * distance - rot * sightLocal, rot);
        }

        /// <summary>Lunette : sa distance d'œil ; point rouge et mire : la poignée à bout de bras fléchi.</summary>
        public static float SightDistance(Optic optic, bool longGun, Vector3 sightLocal, Vector3 gripLocal) =>
            ScopeOptics.IsScope(optic)
                ? EyeBoxParams.For(optic).EyeRelief
                : Mathf.Max(MinSightDistance, (longGun ? LongGunReach : PistolReach) + sightLocal.z - gripLocal.z);

        /// <summary>
        /// Paume sur la boule d'un verrou levé de <paramref name="liftDeg"/> et reculé de <paramref name="travel"/>, dans le
        /// repère de l'arme (canon sur z).
        /// </summary>
        public static Vector3 BoltPalm(Vector3 restPalm, Vector3 axisPoint, float liftDeg, float travel) =>
            axisPoint + Quaternion.AngleAxis(liftDeg, Vector3.forward) * (restPalm - axisPoint) + Vector3.back * travel;
    }
}
