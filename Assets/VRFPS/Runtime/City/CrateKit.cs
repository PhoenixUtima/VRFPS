using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Urban
{
    /// <summary>
    /// Caisses à trouver en ville (tools/blender/caisses.py) : longue pour une arme ou des planches, courte pour le reste. Le nom est au pochoir devant,
    /// un trait de couleur dit le calibre.
    /// </summary>
    public sealed class CrateKit : ScriptableObject
    {
        public const string ResourcePath = "VRFPS/CrateKit";
        /// <summary>Lignes de la planche de mots (tools/caisses_mots.py).</summary>
        public const int Rows = 14;
        public Mesh Long, Short;
        public Material Look, Words;

        /// <summary>Largeur entre les poignées, profondeur du corps (m).</summary>
        public const float LongWide = 1.28f, ShortWide = 0.66f, Deep = 0.44f;

        public static bool IsLong(LootKind kind) => kind == LootKind.Weapon || kind == LootKind.Planks;
        public static float Wide(LootKind kind) => IsLong(kind) ? LongWide : ShortWide;

        /// <summary>Quelle ligne de la planche : les armes d'abord, puis les sortes d'objets.</summary>
        public static int WordOf(LootItem item)
        {
            switch (item.Kind)
            {
                case LootKind.Weapon: return item.What;
                case LootKind.Optic: return 7;
                case LootKind.Magazine: return 8;
                case LootKind.Shells: return 9;
                case LootKind.Rounds: return 10;
                case LootKind.Grenade: return 11;
                case LootKind.Care: return 12;
                default: return 13;
            }
        }

        /// <summary>La cartouche que promet le trait de couleur ; null : pas de trait.</summary>
        public static AmmoType? RoundOf(LootItem item)
        {
            switch (item.Kind)
            {
                case LootKind.Weapon: return WeaponCatalog.RoundOf(WeaponCatalog.Get((WeaponId)item.What).Ammo);
                case LootKind.Magazine:
                case LootKind.Shells:
                case LootKind.Rounds: return WeaponCatalog.RoundOf((AmmoType)item.What);
                default: return null;
            }
        }

        public static Color Tint(AmmoType round) => round == AmmoType.Shell12 ? new Color(0.10f, 0.22f, 0.42f)
            : round == AmmoType.Rifle556 ? new Color(0.62f, 0.27f, 0.04f)
            : round == AmmoType.Sniper308 ? new Color(0.62f, 0.60f, 0.52f) : new Color(0.62f, 0.48f, 0.08f);

        /// <summary>Le mot de cette ligne, sur un rectangle debout tourné vers +z.</summary>
        public static Mesh Word(int row, float wide)
        {
            float x = wide * 0.5f, y = wide * 0.5f * (1024f / Rows) / 512f, top = 1f - row / (float)Rows, low = top - 1f / Rows;
            var m = new Mesh { name = "Mot " + row };
            m.vertices = new[] { new Vector3(x, -y), new Vector3(-x, -y), new Vector3(-x, y), new Vector3(x, y) };
            m.normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward };
            m.uv = new[] { new Vector2(0f, low), new Vector2(1f, low), new Vector2(1f, top), new Vector2(0f, top) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            return m;
        }
    }
}
