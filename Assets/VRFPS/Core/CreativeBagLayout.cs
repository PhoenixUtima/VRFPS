using System;
using UnityEngine;

namespace VRFPS.Core
{
    public enum CreativeHitKind : byte { None, Tab, Tile, Previous, Next }

    public readonly struct CreativeHit : IEquatable<CreativeHit>
    {
        public readonly CreativeHitKind Kind;
        public readonly int Index;
        public CreativeHit(CreativeHitKind kind, int index) { Kind = kind; Index = index; }
        public bool Equals(CreativeHit o) => Kind == o.Kind && Index == o.Index;
        public override bool Equals(object o) => o is CreativeHit h && Equals(h);
        public override int GetHashCode() => ((int)Kind << 8) ^ Index;
        public override string ToString() => $"{Kind} {Index}";
    }

    /// <summary>
    /// Sac créatif (R4) sur le fond du sac (mêmes dimensions que le quadrillage réel ; repère : x à droite depuis le bord
    /// gauche, y vers le bas depuis le bord du haut). Trois onglets en haut (ARMES, CHARGEURS, VISEURS), 4 × 3 tuiles
    /// (ARMES : 2 × 3 tuiles deux fois plus larges, une arme est longue), flèches ◀ ▶ dans les coins du bas.
    /// </summary>
    public static class CreativeBagLayout
    {
        public const int TileColumns = 4, TileRows = 3, TilesPerPage = TileColumns * TileRows;
        public const float TabHeight = 0.045f, ArrowHeight = 0.045f, ArrowWidth = 0.08f;

        public static Vector2 Size => new Vector2(InventoryBag.Columns, InventoryBag.Rows) * BagLayout.CellSize;

        public static Rect Tab(int i) => new Rect(i * Size.x / 3f, 0f, Size.x / 3f, TabHeight);

        static int ColumnsOf(BagPage page) => page == BagPage.Weapons ? TileColumns / 2 : TileColumns;

        public static int TilesPerPageOf(BagPage page) => ColumnsOf(page) * TileRows;

        public static Rect Tile(int i, BagPage page = BagPage.Magazines)
        {
            int columns = ColumnsOf(page);
            float w = Size.x / columns, h = (Size.y - TabHeight - ArrowHeight) / TileRows;
            return new Rect(i % columns * w, TabHeight + i / columns * h, w, h);
        }

        public static Rect Previous => new Rect(0f, Size.y - ArrowHeight, ArrowWidth, ArrowHeight);
        public static Rect Next => new Rect(Size.x - ArrowWidth, Size.y - ArrowHeight, ArrowWidth, ArrowHeight);

        public static int PageCount(int items, BagPage page = BagPage.Magazines) =>
            Mathf.Max(1, (items + TilesPerPageOf(page) - 1) / TilesPerPageOf(page));

        public static CreativeHit Hit(Vector2 p, BagPage page = BagPage.Magazines)
        {
            for (int i = 0; i < 3; i++) if (Tab(i).Contains(p)) return new CreativeHit(CreativeHitKind.Tab, i);
            for (int i = 0; i < TilesPerPageOf(page); i++) if (Tile(i, page).Contains(p)) return new CreativeHit(CreativeHitKind.Tile, i);
            if (Previous.Contains(p)) return new CreativeHit(CreativeHitKind.Previous, 0);
            if (Next.Contains(p)) return new CreativeHit(CreativeHitKind.Next, 0);
            return default;
        }
    }
}
