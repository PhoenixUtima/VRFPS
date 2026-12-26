using System;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Shop
{
    /// <summary>Ce qu'un joueur montre de sa progression : équipement de départ et peinture de chaque modèle d'arme.</summary>
    public struct StyleNet : INetworkSerializeByMemcpy, IEquatable<StyleNet>
    {
        public const int Weapons = 8;
        /// <summary>0 : celui de tout le monde ; sinon sa place dans <see cref="ShopRules.All"/>, plus un.</summary>
        public byte Kit;
        ulong _p0, _p1, _p2, _p3, _p4, _p5, _p6, _p7;

        public PaintJob this[int weapon]
        {
            get => new PaintJob(weapon switch { 0 => _p0, 1 => _p1, 2 => _p2, 3 => _p3, 4 => _p4, 5 => _p5, 6 => _p6, 7 => _p7, _ => 0ul });
            set
            {
                switch (weapon)
                {
                    case 0: _p0 = value.Raw; break;
                    case 1: _p1 = value.Raw; break;
                    case 2: _p2 = value.Raw; break;
                    case 3: _p3 = value.Raw; break;
                    case 4: _p4 = value.Raw; break;
                    case 5: _p5 = value.Raw; break;
                    case 6: _p6 = value.Raw; break;
                    case 7: _p7 = value.Raw; break;
                }
            }
        }

        public static StyleNet From(Progress p)
        {
            var s = new StyleNet();
            for (int i = 0; i < ShopRules.All.Length; i++) if (ShopRules.All[i].Id == p.Kit) s.Kit = (byte)(i + 1);
            for (int w = 0; w < Weapons && Enum.IsDefined(typeof(WeaponId), (WeaponId)w); w++) s[w] = p.Paint(((WeaponId)w).ToString());
            return s;
        }

        public StartKit StartKit => Kit > 0 && Kit <= ShopRules.All.Length ? ShopRules.KitOf(ShopRules.All[Kit - 1].Id) : default;

        public bool Equals(StyleNet o)
        {
            if (Kit != o.Kit) return false;
            for (int i = 0; i < Weapons; i++) if (!this[i].Equals(o[i])) return false;
            return true;
        }
        public override bool Equals(object o) => o is StyleNet s && Equals(s);
        public override int GetHashCode() => Kit ^ _p0.GetHashCode() ^ _p1.GetHashCode();
    }

    /// <summary>
    /// Style du joueur, vu par tous : sa peinture est sur toute arme de ce modèle qu'il porte, même ramassée en ville. Au sol, une arme garde
    /// celle du dernier qui l'a tenue.
    /// </summary>
    public sealed class PlayerStyle : NetworkBehaviour
    {
        readonly NetworkVariable<StyleNet> _style = new NetworkVariable<StyleNet>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        public StyleNet Style => _style.Value;

        public override void OnNetworkSpawn()
        {
            _style.OnValueChanged += Repaint;
            if (!IsOwner) return;
            ProgressFile.Changed += Publish;
            Publish();
        }

        public override void OnNetworkDespawn()
        {
            _style.OnValueChanged -= Repaint;
            ProgressFile.Changed -= Publish;
        }

        void Publish()
        {
            var s = StyleNet.From(ProgressFile.Now);
            if (!s.Equals(_style.Value)) _style.Value = s;
        }

        void Repaint(StyleNet was, StyleNet now)
        {
            foreach (var v in GetComponentsInChildren<WeaponView>(true)) PaintCoat.Set(v, now[(int)v.Id]);
        }

        /// <summary>Une arme de ce joueur vient d'être affichée.</summary>
        public static void Dress(Component player, WeaponView view)
        {
            if (player && view && player.TryGetComponent(out PlayerStyle s) && s.IsSpawned) PaintCoat.Set(view, s.Style[(int)view.Id]);
        }

        /// <summary>Hôte, début de manche : l'équipement choisi au magasin, en plus de celui de tout le monde.</summary>
        public void ServerStartKit()
        {
            var kit = Style.StartKit;
            if (TryGetComponent<PlayerMagazines>(out var mags)) for (int i = 0; i < kit.Magazines; i++) mags.ServerGiveMag(AmmoType.Pistol9);
            if (TryGetComponent<PlayerCare>(out var care))
            {
                for (int i = 0; i < kit.Bandages; i++) care.ServerGive(CareKind.Bandage);
                for (int i = 0; i < kit.Plates; i++) care.ServerGive(CareKind.Plate);
            }
            if (TryGetComponent<PlayerGrenades>(out var grenades))
            {
                for (int i = 0; i < kit.Grenades; i++) grenades.ServerGive(GrenadeKind.Frag);
                for (int i = 0; i < kit.Smokes; i++) grenades.ServerGive(GrenadeKind.Smoke);
            }
            if (kit.Planks > 0 && TryGetComponent<PlayerBoards>(out var boards)) boards.ServerGive(kit.Planks);
        }
    }
}
