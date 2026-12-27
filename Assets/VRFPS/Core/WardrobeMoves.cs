using System;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Où en est le bras qui tient le casque.</summary>
    public enum ArmPhase : byte { Out, Entering, In, Leaving }

    /// <summary>Ce qui s'entend à la penderie.</summary>
    public enum WardrobeCue : byte { ArmEnters, HatchShuts, ArmLeaves, RailRuns, RailStops }

    /// <summary>
    /// Règles de la penderie motorisée : l'ordre des mouvements et leur durée, rien d'autre. Le bras rentre toujours avant qu'un vêtement glisse et ne
    /// ressort que rail immobile : il traverserait les chaînes. Une flèche touchée pendant un mouvement est gardée pour après (la dernière seulement),
    /// un changement de camp aussi. Droite et gauche sont celles du joueur face au mur.
    /// </summary>
    public sealed class WardrobeMoves
    {
        public const int Left = -1, Right = 1;
        /// <summary>Durées des clips (s) : bras rentré, bras ressorti, rail, puis balancement jusqu'à l'arrêt complet.</summary>
        public const float ArmIn = 0.5f, ArmOut = 0.8f, Rail = 2.5f, Enter = 136f / 30f;
        /// <summary>Volets fermés pendant l'échange du casque ; attente après l'arrêt du rail ; retard du pantalon sur la veste (s).</summary>
        public const float Shut = 0.09f, Rest = 0.5f, Behind = 0.13f;
        /// <summary>Milieu de la glace, à gauche du milieu de la veste (m) ; courses des chariots (m).</summary>
        public const float Mirror = 1.45f, TopRun = 3.108f, LegsRun = 3.283f;
        const float Tick = 0.01f;

        /// <summary>Un vêtement et son remplaçant sur leur rail.</summary>
        public sealed class Slide
        {
            /// <summary>Quelque chose bouge encore, balancement compris ; négatif : départ retardé.</summary>
            public bool Busy { get; internal set; }
            public float Time { get; internal set; }
            public int Way { get; internal set; }
            /// <summary>Penderies d'où viennent les couleurs : pièce qui s'en va, pièce qui reste.</summary>
            public int Old { get; internal set; }
            public int Now { get; internal set; }
            public bool Running => Busy && Time > 0f;
            internal float Pass; // devant la glace
            internal bool Holds => Busy && Time < Rail + Rest;
        }

        readonly Slide[] _slides = { null, new Slide(), new Slide() };
        readonly int[] _next = new int[Wardrobe.Pieces];
        int _camp = -1;
        bool _helmet, _swapped;

        /// <summary>Penderie demandée ; penderie que montre la glace, pièce par pièce, à mesure qu'elles arrivent.</summary>
        public int Wanted { get; private set; }
        public int Worn { get; private set; }
        /// <summary>Camp demandé, même s'il attend son tour : sa plaque est allumée.</summary>
        public int Asked => _camp >= 0 ? _camp : Wardrobe.Camp(Wanted);
        /// <summary>Penderie d'où vient la couleur du casque accroché au bras.</summary>
        public int Helmet { get; private set; }
        public ArmPhase Arm { get; private set; }
        /// <summary>Depuis le début de cette phase (s).</summary>
        public float ArmTime { get; private set; }

        /// <summary>Une pièce est arrivée : <see cref="Worn"/> a changé.</summary>
        public event Action Arrived;
        public event Action<WardrobeCue, OutfitPiece> Cue;

        public WardrobeMoves(int kit) => Reset(kit);

        public Slide Of(OutfitPiece piece) => _slides[(int)piece];
        public bool Busy(OutfitPiece piece) => piece == OutfitPiece.Helmet ? _helmet : Of(piece).Busy;
        /// <summary>Quelque chose bouge : gyrophare rouge.</summary>
        public bool Moving => Arm != ArmPhase.Out || _helmet || _slides[1].Busy || _slides[2].Busy;

        /// <summary>Tout est en place, d'un coup.</summary>
        public void Reset(int kit)
        {
            Wanted = Worn = Helmet = kit;
            Arm = ArmPhase.Out;
            ArmTime = 0f;
            _helmet = _swapped = false;
            _camp = -1;
            Array.Clear(_next, 0, _next.Length);
            for (int i = 1; i < _slides.Length; i++) { var s = _slides[i]; s.Busy = false; s.Time = 0f; s.Old = s.Now = kit; }
        }

        /// <summary>On s'en va : ce qui était demandé est mis tout de suite, sans rien montrer.</summary>
        public void Settle()
        {
            int was = Worn, kit = Wanted;
            for (int i = 0; i < _next.Length; i++) if (_next[i] != 0) kit = Wardrobe.Turn(kit, (OutfitPiece)i);
            if (_camp >= 0) kit = Wardrobe.WithCamp(kit, _camp);
            Reset(kit);
            if (kit != was) Arrived?.Invoke();
        }

        /// <summary>Flèche : l'autre teinte de cette pièce ; way : le côté où elle s'en va (<see cref="Left"/>, <see cref="Right"/>).</summary>
        public void Press(OutfitPiece piece, int way)
        {
            if (Busy(piece)) _next[(int)piece] = way;
            else Change(piece, way, Wardrobe.Turn(Wanted, piece), 0f);
        }

        /// <summary>Les trois pièces passent à l'autre camp : vers la droite pour les Veilleurs, vers la gauche pour la Garde.</summary>
        public void Camp(int camp)
        {
            _camp = -1;
            if (camp == Wardrobe.Camp(Wanted)) return;
            if (Moving) { _camp = camp; return; }
            int kit = Wardrobe.WithCamp(Wanted, camp), way = camp == Camps.Veilleurs ? Right : Left;
            Change(OutfitPiece.Helmet, way, kit, 0f);
            Change(OutfitPiece.Top, way, kit, 0f);
            Change(OutfitPiece.Legs, way, kit, Behind);
        }

        void Change(OutfitPiece piece, int way, int kit, float late)
        {
            Wanted = kit;
            if (piece == OutfitPiece.Helmet) { _helmet = true; _swapped = false; return; }
            var s = Of(piece);
            s.Busy = true;
            s.Way = way;
            s.Time = -late;
            s.Old = s.Now;
            s.Now = kit;
            s.Pass = Passing(piece, way);
        }

        /// <summary>Avance ; un long arrêt d'image ne change pas l'ordre des mouvements.</summary>
        public void Step(float dt)
        {
            for (; dt > 0f && (Moving || _camp >= 0); dt -= Tick) Advance(Mathf.Min(dt, Tick));
        }

        void Advance(float dt)
        {
            MoveArm(dt);
            MoveSlide(OutfitPiece.Top, dt);
            MoveSlide(OutfitPiece.Legs, dt);
            if (_camp >= 0 && !Moving) Camp(_camp);
        }

        bool Held => _slides[1].Holds || _slides[2].Holds;

        void MoveArm(float dt)
        {
            ArmTime += dt;
            switch (Arm)
            {
                case ArmPhase.Out:
                    if (_helmet || Held) Go(ArmPhase.Entering, WardrobeCue.ArmEnters);
                    break;
                case ArmPhase.Entering:
                    if (ArmTime >= ArmIn) Go(ArmPhase.In, WardrobeCue.HatchShuts);
                    break;
                case ArmPhase.In:
                    if (_helmet && !_swapped)
                    {
                        _swapped = true;
                        ArmTime = 0f;
                        Helmet = Wanted;
                        if (Wardrobe.Camp(Worn) == Wardrobe.Camp(Wanted)) Wear(OutfitPiece.Helmet); // d'un camp à l'autre, la veste décide
                    }
                    if (ArmTime < Shut) break;
                    if (!Held) Go(ArmPhase.Leaving, WardrobeCue.ArmLeaves);
                    else if (_helmet) Done(OutfitPiece.Helmet);
                    break;
                case ArmPhase.Leaving:
                    if (ArmTime < ArmOut) break;
                    Arm = ArmPhase.Out;
                    ArmTime = 0f;
                    if (_helmet && _swapped) Done(OutfitPiece.Helmet);
                    break;
            }
        }

        void Go(ArmPhase phase, WardrobeCue cue)
        {
            Arm = phase;
            ArmTime = 0f;
            Cue?.Invoke(cue, OutfitPiece.Helmet);
        }

        void MoveSlide(OutfitPiece piece, float dt)
        {
            var s = Of(piece);
            if (!s.Busy || s.Time <= 0f && Arm != ArmPhase.In) return;
            float was = s.Time;
            s.Time += dt;
            if (was <= 0f && s.Time > 0f) Cue?.Invoke(WardrobeCue.RailRuns, piece);
            if (was < s.Pass && s.Time >= s.Pass) Wear(piece);
            if (was < Rail && s.Time >= Rail) Cue?.Invoke(WardrobeCue.RailStops, piece);
            if (s.Time >= Enter) Done(piece);
        }

        void Done(OutfitPiece piece)
        {
            if (piece == OutfitPiece.Helmet) _helmet = _swapped = false; else Of(piece).Busy = false;
            int way = _next[(int)piece];
            _next[(int)piece] = 0;
            if (way != 0) Press(piece, way);
        }

        /// <summary>La glace montre la nouvelle pièce ; la veste porte le brassard : avec elle, c'est tout le camp qui change.</summary>
        void Wear(OutfitPiece piece)
        {
            int was = Worn;
            byte camp = Wardrobe.Camp(Wanted);
            if (Wardrobe.Camp(Worn) != camp) { if (piece == OutfitPiece.Top) Worn = Wanted; }
            else if (Wardrobe.Shade(Worn, camp, piece) != Wardrobe.Shade(Wanted, camp, piece)) Worn = Wardrobe.Turn(Worn, piece);
            if (Worn != was) Arrived?.Invoke();
        }

        /// <summary>Part de la course faite à cet instant : départ et arrêt doux, la même courbe que le tissu simulé.</summary>
        public static float Travel(float seconds)
        {
            const float all = 3.2f, start = 1.55f, stop = 1.7f, top = 1f / (all - start * 0.5f - stop * 0.5f);
            float t = seconds * all / Rail;
            if (t <= 0f) return 0f;
            if (t >= all) return 1f;
            if (t < start) return top * start * Ease(t / start);
            return t < all - stop ? top * (t - start * 0.5f) : 1f - top * stop * Ease((all - t) / stop);
        }

        static float Ease(float u) => u * u * u - u * u * u * u * 0.5f;

        /// <summary>
        /// Moment où un vêtement cache la glace : vers la gauche, celui qui s'en va ; vers la droite, celui qui arrive. C'est là que le reflet change.
        /// </summary>
        public static float Passing(OutfitPiece piece, int way)
        {
            float part = Mirror / (piece == OutfitPiece.Top ? TopRun : LegsRun), low = 0f, high = Rail;
            if (way == Right) part = 1f - part;
            for (int i = 0; i < 20; i++) { float mid = (low + high) * 0.5f; if (Travel(mid) < part) low = mid; else high = mid; }
            return high;
        }
    }
}
