using System;
using Unity.Netcode;
using VRFPS.Core;
using VRFPS.Fx;
using VRFPS.Net;
using VRFPS.Range;
using VRFPS.Weapons;

namespace VRFPS.Session
{
    /// <summary>
    /// Réglages de la partie (menu ≡), objet réseau de la scène. Seul l'hôte les change ; chacun les lit. L'hôte
    /// applique l'heure (<see cref="TimeOfDay"/>, qui la publie lui-même) ; les douilles lisent <see cref="CasingLife"/>.
    /// Les réglages personnels (<see cref="SessionRules.IsPersonal"/>) ne passent pas par ici.
    /// </summary>
    public class SessionSettings : NetworkBehaviour
    {
        public static SessionSettings Current { get; private set; }

        /// <summary>Partie choisie au menu de démarrage, connue de l'hôte seul (chez un invité : le stand).</summary>
        public static MatchSetup Match { get; set; } = MatchSetup.Range;

        public readonly NetworkVariable<SessionSettingsNet> Net = new NetworkVariable<SessionSettingsNet>(
            new SessionSettingsNet(SessionValues.Defaults), NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public event Action<SessionValues> Changed;

        public SessionValues Values => IsSpawned ? Net.Value.Values : SessionValues.Defaults;

        public static SessionValues CurrentValues => Current ? Current.Values : SessionValues.Defaults;

        /// <summary>Durée de vie d'une douille au sol choisie par l'hôte (défaut hors réseau : <see cref="FxRules.CasingLife"/>).</summary>
        public static float CasingLife => Current && Current.IsSpawned
            ? SessionRules.CasingLifeSeconds(CurrentValues.Get(SettingId.Casings)) : FxRules.CasingLife;

        public override void OnNetworkSpawn()
        {
            if (!Current || IsServer) Current = this; // même processus (tests) : la copie de l'hôte fait foi
            Net.OnValueChanged += OnNetChanged;
            if (IsServer && TimeOfDay.Current)
                Net.Value = new SessionSettingsNet(Net.Value.Values.With(SettingId.Time, (int)TimeOfDay.Current.Preset));
            if (IsServer) ApplyAmmo();
        }

        public override void OnNetworkDespawn()
        {
            Net.OnValueChanged -= OnNetChanged;
            if (Current == this) Current = null;
        }

        void OnNetChanged(SessionSettingsNet before, SessionSettingsNet now) => Changed?.Invoke(now.Values);

        /// <summary>Hôte : applique tout de suite. Invité : ne fait rien (son menu est en lecture seule).</summary>
        public void Request(SettingId id, int value)
        {
            if (!IsSpawned || !IsServer || SessionRules.IsPersonal(id) || (id == SettingId.Bots && MatchRules.SetsBots(Match.Opposition))) return;
            Set(id, value);
        }

        /// <summary>Hôte : bots aux places vides, quand c'est la partie qui en décide et non le menu ≡.</summary>
        public void SetBots(int count)
        {
            if (IsSpawned && IsServer) Set(SettingId.Bots, count);
        }

        void Set(SettingId id, int value)
        {
            var next = Net.Value.Values.With(id, value);
            if (next == Net.Value.Values) return;
            Net.Value = new SessionSettingsNet(next);
            if (id == SettingId.Time && TimeOfDay.Current) TimeOfDay.Current.Preset = (DayPreset)next.Get(SettingId.Time);
            ApplyAmmo();
        }

        /// <summary>Réglages des munitions tirés des réglages actuels.</summary>
        public AmmoSettings ToAmmo() => SessionRules.ToAmmo(Values);

        /// <summary>Hôte : la dotation des prochains joueurs et les règles des joueurs déjà là suivent le menu.</summary>
        void ApplyAmmo()
        {
            var ammo = ToAmmo();
            PlayerMagazines.DefaultSettings = ammo;
            foreach (var o in NetworkManager.SpawnManager.SpawnedObjectsList)
                if (o.TryGetComponent<PlayerMagazines>(out var mags)) mags.ServerApplySettings(ammo);
        }

        /// <summary>Demande venue du réseau : refusée sauf si elle vient de l'hôte lui-même.</summary>
        [Rpc(SendTo.Server)]
        public void RequestChangeRpc(byte id, int value, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != NetworkManager.ServerClientId || id >= SessionValues.Count) return;
            Request((SettingId)id, value);
        }
    }
}
