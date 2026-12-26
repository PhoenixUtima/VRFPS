using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    public enum LeafState : byte { Closed, Open, Broken }

    /// <summary>
    /// Une porte, une fenêtre ou un portail de la ville, avec ses battants. Repère : pied de l'ouverture au nu extérieur du mur, au milieu ;
    /// x le long du mur, z vers dehors.
    /// </summary>
    public readonly struct CityPassage
    {
        public readonly OpeningKind Kind;
        /// <summary>Pied de l'ouverture (repère de la ville).</summary>
        public readonly Vector3 Foot;
        public readonly Quaternion Turn;
        public readonly float Width, Height;
        /// <summary>Hauteur de l'appui au-dessus du plancher.</summary>
        public readonly float Sill;
        public readonly LeafState Start;
        /// <summary>Matière des battants (porte) ou du cadre (fenêtre).</summary>
        public readonly CityMat Mat;
        /// <summary>Rien n'y est accroché : étage en ruine, portail sans place où coulisser. Toujours libre.</summary>
        public readonly bool Bare;
        /// <summary>Portail : côté où il se gare (+1 ou −1 le long de x).</summary>
        public readonly float Slide;
        /// <summary>Fenêtre : vitres déjà brisées au départ (<see cref="CityPassages.LeftPane"/>, <see cref="CityPassages.RightPane"/>) ; le châssis, lui, tient.</summary>
        public readonly byte Lost;

        public CityPassage(OpeningKind kind, Vector3 foot, Quaternion turn, float width, float height, float sill, LeafState start, CityMat mat, bool bare, float slide, byte lost = 0)
        { Lost = lost; Kind = kind; Foot = foot; Turn = turn; Width = width; Height = height; Sill = sill; Start = start; Mat = mat; Bare = bare; Slide = slide; }

        /// <summary>Point du monde de la ville dans le repère de l'ouverture.</summary>
        public Vector3 Local(Vector3 p) => Quaternion.Inverse(Turn) * (p - Foot);
        public Vector3 At(float x, float y, float z) => Foot + Turn * new Vector3(x, y, z);
        public Vector3 Out => Turn * Vector3.forward;
    }

    /// <summary>Toutes les ouvertures d'une ville, dans le même ordre sur chaque machine.</summary>
    public static class CityPassages
    {
        /// <summary>Place des battants fermés, depuis le nu extérieur : fenêtre au milieu du mur, porte au nu intérieur, portail dehors.</summary>
        public static float Plane(OpeningKind kind) => kind == OpeningKind.Window ? -0.115f : kind == OpeningKind.Door ? -0.3f : 0.09f;

        /// <summary>Une balle qui traverse du bois garde cette part de sa force ; une porte cède après tant de dégâts.</summary>
        public const float ThroughWood = 0.65f, DoorHealth = 260f;

        /// <summary>Vitre côté x négatif, côté x positif, les deux.</summary>
        public const byte LeftPane = 1, RightPane = 2, BothPanes = 3;

        /// <summary>Vitre d'une fenêtre à cet endroit de sa largeur.</summary>
        public static byte PaneAt(float x) => x < 0f ? LeftPane : RightPane;

        public static bool Breaks(OpeningKind kind) => kind != OpeningKind.Gate;

        /// <summary>Maisons au-delà des barrages : tout y est fermé, personne n'y entre ; de simples panneaux.</summary>
        public static List<CityPiece> Panels(CityBuilding b)
        {
            var all = new List<CityPiece>();
            foreach (var p in Of(new[] { b }))
                all.Add(new CityPiece(p.Kind == OpeningKind.Window ? CityMat.CarGlass : p.Mat, p.At(0f, p.Height * 0.5f, -0.12f), new Vector3(p.Width, p.Height, 0.04f), new Vector3(0f, p.Turn.eulerAngles.y, 0f), solid: false));
            return all;
        }

        public static List<CityPassage> Of(CityPlan plan) => Of(plan.Buildings);

        public static List<CityPassage> Of(IReadOnlyList<CityBuilding> buildings)
        {
            var all = new List<CityPassage>();
            foreach (var b in buildings)
            {
                var (_, paint) = CityDetail.Palette(b);
                var turn = Quaternion.Euler(0f, b.Ground.Yaw, 0f);
                foreach (var o in b.Openings)
                {
                    var side = turn * Outward(o.Side);
                    var face = Quaternion.LookRotation(side);
                    float half = o.Side < 2 ? b.Ground.Half.y : b.Ground.Half.x;
                    var along = o.Side < 2 ? Vector3.right : Vector3.forward;
                    var foot = b.ToCity(Outward(o.Side) * half + along * o.At + Vector3.up * o.Bottom);
                    bool hangar = b.Kind == BuildingKind.Hangar;
                    bool bare = o.Broken || (o.Kind == OpeningKind.Gate && !CityDetail.GateSlides(b, o));
                    var rng = new CityRandom(unchecked(CityDetail.SeedOf(new Vector2(foot.x, foot.z)) ^ Mathf.RoundToInt(foot.y * 10f) * 83492791));
                    float roll = rng.Range(0f, 1f);
                    var start = bare ? LeafState.Open
                        : o.Kind == OpeningKind.Window ? roll >= 0.5f && roll < 0.8f ? LeafState.Open : LeafState.Closed
                        : o.Kind == OpeningKind.Door ? roll < 0.5f ? LeafState.Closed : roll < 0.92f ? LeafState.Open : LeafState.Broken
                        : roll < 0.4f ? LeafState.Closed : LeafState.Open;
                    var mat = o.Kind == OpeningKind.Door ? paint : o.Kind == OpeningKind.Gate ? CityMat.MetalGreen
                        : hangar || b.Kind == BuildingKind.Tower ? CityMat.Zinc : CityMat.PaintWhite;
                    float slide = Mathf.Sign(Vector3.Dot(face * Vector3.right, turn * along));
                    all.Add(new CityPassage(o.Kind, foot, face, o.Width, o.Top - o.Bottom, o.Bottom - o.Storey * b.StoreyHeight, start, mat, bare, slide,
                        bare || o.Kind != OpeningKind.Window || roll < 0.8f ? (byte)0 : roll < 0.84f ? LeftPane : roll < 0.88f ? RightPane : BothPanes));
                }
            }
            return all;
        }

        static Vector3 Outward(int side) => side == 0 ? Vector3.back : side == 1 ? Vector3.forward : side == 2 ? Vector3.left : Vector3.right;
    }

    /// <summary>
    /// Franchir une fenêtre : courir dedans. En marchant, on s'y poste pour tirer sans jamais basculer. Là où l'on tomberait de haut, il faut pousser
    /// plus longtemps. Une vitre fermée se brise au passage. Le regard ne se lève que du nécessaire, sans à-coup : supportable au casque.
    /// </summary>
    public static class VaultRules
    {
        public const float Seconds = 0.7f;
        /// <summary>Distance au milieu du mur pour commencer, et où l'on se pose de l'autre côté (m).</summary>
        public const float Reach = 0.8f, Beyond = 0.6f;
        /// <summary>Chute sans danger (m, sous l'appui).</summary>
        public const float SafeDrop = 2.1f;
        /// <summary>Blessure de qui passe au travers d'une vitre encore en place.</summary>
        public const float Cut = 8f;
        const float MiddleOfWall = -0.125f, Facing = 0.75f;

        /// <summary>Combien de temps pousser (s) avant de passer.</summary>
        public static float Hold(float drop) => drop <= SafeDrop ? 0.1f : 0.6f;

        /// <summary>Peut-on viser cette ouverture d'ici ?</summary>
        /// <param name="feet">Pieds, dans le repère de la ville.</param>
        /// <param name="toward">Direction de la course, à plat.</param>
        /// <param name="landing">Où l'on se pose (hauteur des pieds de départ, à corriger d'après le sol).</param>
        public static bool Aims(in CityPassage p, Vector3 feet, Vector3 toward, out Vector3 landing)
        {
            landing = default;
            if (p.Kind != OpeningKind.Window) return false;
            var at = p.Local(feet);
            if (at.y > -0.4f || at.y < -1.7f || Mathf.Abs(at.x) > p.Width * 0.5f) return false; // appui entre 0,4 et 1,7 m au-dessus des pieds
            float from = at.z - MiddleOfWall;
            if (Mathf.Abs(from) > Reach || Mathf.Abs(from) < 0.02f) return false;
            float way = -Mathf.Sign(from);
            if (Vector3.Dot(toward, p.Out) * way < Facing) return false;
            float x = Mathf.Clamp(at.x, 0.35f - p.Width * 0.5f, p.Width * 0.5f - 0.35f);
            landing = p.At(x, at.y, MiddleOfWall + way * Beyond);
            return true;
        }

        /// <summary>Combien monter les pieds pour que la tête passe sous le linteau et le buste par-dessus l'appui.</summary>
        public static float Rise(in CityPassage p, float feetBelowSill, float head) =>
            Mathf.Clamp(feetBelowSill + p.Height - 0.2f - head, 0.12f, feetBelowSill + 0.05f);

        /// <summary>Place des pieds à cet instant (0 à 1).</summary>
        public static Vector3 Path(Vector3 from, Vector3 to, float rise, float t)
        {
            float s = Mathf.SmoothStep(0f, 1f, t);
            var p = Vector3.Lerp(from, to, s);
            p.y += rise * Mathf.Sin(Mathf.PI * s);
            return p;
        }
    }
}
