using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    public enum GoodsKind : byte { Weapon, Kit, Colors, Pattern, Color }

    /// <summary>Une chose à vendre. <see cref="Id"/> est écrit dans la progression du joueur : ne jamais le changer.</summary>
    public sealed class Goods
    {
        public string Id { get; }
        public string Name { get; }
        /// <summary>Ce qu'on y gagne, en une ligne.</summary>
        public string About { get; }
        public GoodsKind Kind { get; }
        public int Price { get; }
        /// <summary>Arme, ou numéro du lot de teintes, du motif ou de la teinte.</summary>
        public byte What { get; }

        public Goods(string id, string name, string about, GoodsKind kind, int price, byte what = 0) =>
            (Id, Name, About, Kind, Price, What) = (id, name, about, kind, price, what);
    }

    /// <summary>Équipement de départ : ce qu'on reçoit en plus du pistolet et de son chargeur. De petites choses : personne ne part gagnant.</summary>
    public readonly struct StartKit
    {
        public readonly byte Magazines, Bandages, Plates, Grenades, Smokes, Planks;
        public StartKit(byte magazines = 0, byte bandages = 0, byte plates = 0, byte grenades = 0, byte smokes = 0, byte planks = 0) =>
            (Magazines, Bandages, Plates, Grenades, Smokes, Planks) = (magazines, bandages, plates, grenades, smokes, planks);
    }

    /// <summary>Magasin : prix, gains d'une partie, teintes et motifs.</summary>
    public static class ShopRules
    {
        /// <summary>Une teinte seule, et la remise du lot (en pour cent) sur celles qui manquent encore.</summary>
        public const int ColorPrice = 200, PackDiscount = 25;

        /// <summary>Lots de teintes : leur prix écrit ici est celui du lot entier ; le vrai prix est <see cref="PriceOf"/>.</summary>
        public static readonly Goods[] All =
        {
            new Goods("depart-tireur", "Tireur", "Deux chargeurs de pistolet de plus", GoodsKind.Kit, 0),
            new Goods("depart-soigneur", "Soigneur", "Deux bandages", GoodsKind.Kit, 0),
            new Goods("depart-eclaireur", "Éclaireur", "Deux fumigènes", GoodsKind.Kit, 0),
            new Goods("depart-bricoleur", "Bricoleur", "Six planches", GoodsKind.Kit, 0),
            new Goods("depart-blinde", "Blindé", "Une plaque", GoodsKind.Kit, 0),
            new Goods("depart-artificier", "Artificier", "Une grenade", GoodsKind.Kit, 0),
            new Goods("teintes-terre", "Teintes de terre", "Sable, brun, rouille, ocre", GoodsKind.Colors, 600, 1),
            new Goods("teintes-vives", "Teintes armée", "Vert forêt, vert sauge, coyote, ardoise, bleu nuit, brique sombre", GoodsKind.Colors, 900, 2),
            new Goods("teintes-metal", "Métaux", "Bronze, acier, laiton, or", GoodsKind.Colors, 600, 3),
            new Goods("motif-taches", "Taches", "Camouflage à grosses taches", GoodsKind.Pattern, 200, 1),
            new Goods("motif-numerique", "Numérique", "Camouflage à petits carrés", GoodsKind.Pattern, 250, 2),
            new Goods("motif-tigre", "Tigre", "Rayures irrégulières", GoodsKind.Pattern, 300, 3),
            new Goods("motif-eclats", "Éclats", "Grands triangles", GoodsKind.Pattern, 300, 4),
            new Goods("motif-usure", "Usure", "Peinture écaillée sur le métal", GoodsKind.Pattern, 150, 5),
            new Goods("teinte-sable", "Sable", "Une teinte", GoodsKind.Color, ColorPrice, 5),
            new Goods("teinte-brun", "Brun", "Une teinte", GoodsKind.Color, ColorPrice, 6),
            new Goods("teinte-rouille", "Rouille", "Une teinte", GoodsKind.Color, ColorPrice, 7),
            new Goods("teinte-ocre", "Ocre", "Une teinte", GoodsKind.Color, ColorPrice, 8),
            // Six teintes d'armée à la place des vives (choix du joueur, 0.7.3f) ; les noms de code restent, qui les avait achetées les garde.
            new Goods("teinte-rouge", "Vert forêt", "Une teinte", GoodsKind.Color, ColorPrice, 9),
            new Goods("teinte-orange", "Vert sauge", "Une teinte", GoodsKind.Color, ColorPrice, 10),
            new Goods("teinte-jaune", "Coyote", "Une teinte", GoodsKind.Color, ColorPrice, 11),
            new Goods("teinte-bleu", "Ardoise", "Une teinte", GoodsKind.Color, ColorPrice, 12),
            new Goods("teinte-violet", "Bleu nuit", "Une teinte", GoodsKind.Color, ColorPrice, 13),
            new Goods("teinte-rose", "Brique sombre", "Une teinte", GoodsKind.Color, ColorPrice, 14),
            new Goods("teinte-bronze", "Bronze", "Une teinte", GoodsKind.Color, ColorPrice, 15),
            new Goods("teinte-acier", "Acier", "Une teinte", GoodsKind.Color, ColorPrice, 16),
            new Goods("teinte-laiton", "Laiton", "Une teinte", GoodsKind.Color, ColorPrice, 17),
            new Goods("teinte-or", "Or", "Une teinte", GoodsKind.Color, ColorPrice, 18),
        };

        public static Goods Find(string id)
        {
            foreach (var g in All) if (g.Id == id) return g;
            return null;
        }

        /// <summary>À lui, ou à tout le monde : rien de ce qui aide en combat ne se paie, le magasin ne vend que de l'apparence.</summary>
        public static bool Has(Progress p, Goods g) => g.Price == 0 || p.Owns(g.Id)
            || g.Kind == GoodsKind.Color && HasColor(p, g.What) || g.Kind == GoodsKind.Colors && Missing(p, g.What) == 0;

        /// <summary>Ce qu'il coûte à ce joueur : un lot ne fait jamais payer une teinte déjà à lui.</summary>
        public static int PriceOf(Progress p, Goods g) =>
            Has(p, g) ? 0 : g.Kind == GoodsKind.Colors ? Missing(p, g.What) * ColorPrice * (100 - PackDiscount) / 100 : g.Price;

        /// <summary>Teintes de ce lot que ce joueur n'a pas.</summary>
        public static int Missing(Progress p, int pack)
        {
            int n = 0;
            for (int c = 1; c < Colors.Length; c++) if (Colors[c].pack == pack && !HasColor(p, c)) n++;
            return n;
        }

        /// <summary>La teinte seule, telle qu'elle se vend ; null pour celles de base.</summary>
        public static Goods Single(int color)
        {
            foreach (var g in All) if (g.Kind == GoodsKind.Color && g.What == color) return g;
            return null;
        }

        /// <summary>Ce qui se vendait avant la 0.6.2 et ne se vend plus : les points dépensés sont rendus à la lecture de la progression.</summary>
        public static readonly (string id, int price)[] Refunded =
        {
            ("arme-carabine", 700), ("arme-semi", 900), ("depart-tireur", 150), ("depart-soigneur", 250), ("depart-eclaireur", 250), ("depart-bricoleur", 250), ("depart-blinde", 400), ("depart-artificier", 400),
        };

        public static StartKit KitOf(string id) => id switch
        {
            "depart-tireur" => new StartKit(magazines: 2),
            "depart-soigneur" => new StartKit(bandages: 2),
            "depart-eclaireur" => new StartKit(smokes: 2),
            "depart-bricoleur" => new StartKit(planks: 6),
            "depart-blinde" => new StartKit(plates: 1),
            "depart-artificier" => new StartKit(grenades: 1),
            _ => default,
        };

        // ---------- Gains ----------

        public const int PerKill = 10, PerWave = 12, ForWinning = 40, PerMinute = 3, MostPerMatch = 400;
        /// <summary>Une partie quittée tout de suite ne rapporte rien.</summary>
        public const float LeastSeconds = 45f;

        /// <summary>Points d'une manche finie : adversaires abattus, vagues tenues, temps joué, victoire. Perdre rapporte aussi.</summary>
        public static int Earned(int kills, int waves, bool won, float seconds)
        {
            if (seconds < LeastSeconds) return 0;
            int minutes = Mathf.Min(20, Mathf.FloorToInt(seconds / 60f));
            return Mathf.Min(MostPerMatch, Mathf.Max(0, kills) * PerKill + Mathf.Max(0, waves) * PerWave + minutes * PerMinute + (won ? ForWinning : 0));
        }

        // ---------- Peinture ----------

        /// <summary>Teintes, dans l'ordre de <see cref="PaintJob.Color"/> ; la première, 0, est « d'origine ». Toujours ajouter à la fin.</summary>
        static readonly (string name, Color color, byte pack, float metal)[] Colors =
        {
            ("D'origine", Color.white, 0, 0f),
            ("Noir", new Color(0.035f, 0.037f, 0.04f), 0, 0f), ("Gris", new Color(0.24f, 0.25f, 0.26f), 0, 0f), ("Olive", new Color(0.17f, 0.19f, 0.09f), 0, 0f),
            ("Blanc cassé", new Color(0.72f, 0.71f, 0.66f), 0, 0f),
            ("Sable", new Color(0.52f, 0.42f, 0.27f), 1, 0f), ("Brun", new Color(0.20f, 0.12f, 0.07f), 1, 0f), ("Rouille", new Color(0.36f, 0.13f, 0.05f), 1, 0f), ("Ocre", new Color(0.50f, 0.30f, 0.08f), 1, 0f),
            ("Vert forêt", new Color(0.1f, 0.17f, 0.1f), 2, 0f), ("Vert sauge", new Color(0.34f, 0.38f, 0.27f), 2, 0f), ("Coyote", new Color(0.4f, 0.3f, 0.19f), 2, 0f),
            ("Ardoise", new Color(0.22f, 0.25f, 0.27f), 2, 0f), ("Bleu nuit", new Color(0.085f, 0.115f, 0.19f), 2, 0f), ("Brique sombre", new Color(0.21f, 0.095f, 0.07f), 2, 0f),
            ("Bronze", new Color(0.36f, 0.22f, 0.11f), 3, 1f), ("Acier", new Color(0.56f, 0.57f, 0.58f), 3, 1f), ("Laiton", new Color(0.66f, 0.52f, 0.24f), 3, 1f), ("Or", new Color(0.90f, 0.66f, 0.20f), 3, 1f),
        };

        static readonly string[] Patterns = { "Uni", "Taches", "Numérique", "Tigre", "Éclats", "Usure" };

        public static int ColorCount => Colors.Length;
        public static int PatternCount => Patterns.Length;
        public static string ColorName(int c) => Colors[Mathf.Clamp(c, 0, Colors.Length - 1)].name;
        public static Color ColorOf(int c) => Colors[Mathf.Clamp(c, 0, Colors.Length - 1)].color;
        public static byte PackOf(int c) => Colors[Mathf.Clamp(c, 0, Colors.Length - 1)].pack;
        public static float Metal(int c) => Colors[Mathf.Clamp(c, 0, Colors.Length - 1)].metal;
        public static string PatternName(int p) => Patterns[Mathf.Clamp(p, 0, Patterns.Length - 1)];
        public static string ZoneName(PaintZone z) => z switch { PaintZone.Body => "Corps", PaintZone.Guard => "Avant", PaintZone.Stock => "Crosse", PaintZone.Grip => "Poignée", _ => "Chargeur" };

        static bool Has(Progress p, GoodsKind kind, int what)
        {
            if (what == 0) return true;
            foreach (var g in All) if (g.Kind == kind && g.What == what) return p.Owns(g.Id);
            return false;
        }

        /// <summary>Teinte à lui, seule ou par son lot : celles de base sont à tout le monde.</summary>
        public static bool HasColor(Progress p, int c) =>
            c >= 0 && c < Colors.Length && (Has(p, GoodsKind.Colors, Colors[c].pack) || Single(c) is Goods g && p.Owns(g.Id));
        public static bool HasPattern(Progress p, int n) => n >= 0 && n < Patterns.Length && Has(p, GoodsKind.Pattern, n);

        /// <summary>Peinture venue d'une autre machine, ou d'une version plus récente : ce qu'on ne connaît pas redevient d'origine.</summary>
        /// <summary>Usure d'une arme après tant de manches : vite au début, puis presque plus. Une arme récente, jamais une épave.</summary>
        public static int WearAfter(int matches) => matches <= 0 ? 0 : Mathf.Clamp(Mathf.RoundToInt(15f * (1f - Mathf.Exp(-matches / 9f))), 1, 15);

        public static PaintJob Clean(PaintJob job)
        {
            for (int z = 0; z < PaintJob.Zones; z++)
            {
                var zone = (PaintZone)z;
                int c = job.Color(zone), n = job.Pattern(zone);
                if (c >= Colors.Length || n >= Patterns.Length) job = job.With(zone, c >= Colors.Length ? 0 : c, n >= Patterns.Length ? 0 : n);
            }
            if ((int)job.Grip >= GripShapes.Count) job = job.With(GripShape.Own, job.Fore);
            return job;
        }

        public static IEnumerable<Goods> Of(GoodsKind kind)
        {
            foreach (var g in All) if (g.Kind == kind) yield return g;
        }
    }
}
