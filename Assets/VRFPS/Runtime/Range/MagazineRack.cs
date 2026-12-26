using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Range
{
    /// <summary>
    /// Râteliers à chargeurs du coin équipement (objet local, pas réseau) : un par sorte de chargeur, deux par rangée, tournés vers le
    /// joueur (côté −z local). Main libre fermée sur l'un → un chargeur plein ; chargeur lâché devant le sien → rangé. L'hôte compte.
    /// </summary>
    public class MagazineRack : MonoBehaviour
    {
        public static readonly List<MagazineRack> All = new List<MagazineRack>();

        /// <summary>Un râtelier par chargeur, de gauche à droite, la rangée du haut d'abord. Les cartouches du fusil à pompe n'ont pas de chargeur.</summary>
        public static readonly AmmoType[] Types =
            { AmmoType.Pistol9, AmmoType.Smg9, AmmoType.Rifle556, AmmoType.Sniper308, AmmoType.RifleShort, AmmoType.RifleDrum };

        public const int Columns = 2, Rows = 3;
        /// <summary>Écarts entre deux râteliers (plus que <see cref="RackRules.ReturnReach"/>).</summary>
        public const float Pitch = 0.32f, RowHeight = 0.345f;
        /// <summary>Hauteur des plateaux du bas ; milieu des chargeurs au-dessus de leur plateau.</summary>
        public const float LowerTray = 0.74f, Middle = 0.09f;

        /// <summary>Point de prise de chaque râtelier, dans l'ordre de <see cref="Types"/>.</summary>
        public Transform[] Slots = new Transform[0];

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        /// <summary>Milieu du plateau de ce râtelier (repère du meuble).</summary>
        public static Vector3 TrayOf(int i) =>
            new Vector3((i % Columns - (Columns - 1) * 0.5f) * Pitch, LowerTray + (Rows - 1 - i / Columns) * RowHeight, 0f);

        public void CreateSlots()
        {
            Slots = new Transform[Types.Length];
            for (int i = 0; i < Slots.Length; i++)
            {
                var s = new GameObject($"Slot {Types[i]}").transform;
                s.SetParent(transform, false);
                s.localPosition = TrayOf(i) + Vector3.up * Middle;
                Slots[i] = s;
            }
        }

        /// <summary>Râteliers nus (sans maillage) pour les tests.</summary>
        public static MagazineRack CreateForTests(Vector3 position, Quaternion rotation)
        {
            var go = new GameObject("MagazineRack");
            go.transform.SetPositionAndRotation(position, rotation);
            var r = go.AddComponent<MagazineRack>();
            r.CreateSlots();
            return r;
        }

        /// <summary>Sorte de chargeur du râtelier le plus proche de la paume, à moins de <paramref name="reach"/>.</summary>
        public static AmmoType? AnySlotAt(Vector3 palm, float reach)
        {
            AmmoType? best = null;
            foreach (var r in All)
                for (int i = 0; r && i < r.Slots.Length; i++)
                {
                    float d = r.Slots[i] ? Vector3.Distance(r.Slots[i].position, palm) : float.MaxValue;
                    if (d <= reach) { reach = d; best = Types[i]; }
                }
            return best;
        }

        public static bool AnyNear(Vector3 palm, AmmoType type, float reach)
        {
            int i = System.Array.IndexOf(Types, type);
            foreach (var r in All)
                if (r && i >= 0 && i < r.Slots.Length && r.Slots[i] && Vector3.Distance(r.Slots[i].position, palm) <= reach) return true;
            return false;
        }
    }
}
