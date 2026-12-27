using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    public enum TouchButton : byte { Fire, Aim, Take, Reload, Cycle, Crouch, BackRight, BackLeft, Thigh, Mode, Optic, Drop, Menu, Bag, Catch, Unmount, LeftHand, LeftFire, Frag, Smoke, Bandage, Plate, Talk, Light, LeanLeft, LeanRight, Strike, Mark, Molotov }

    /// <summary>
    /// Commandes au doigt (calculs purs). Moitié gauche : un manche naît sous le pouce. À droite : le regard, partout où il n'y a pas de bouton.
    /// Chaque doigt garde son rôle jusqu'à ce qu'il se lève. Repère : pixels, origine en bas à gauche.
    /// </summary>
    public sealed class TouchPad
    {
        /// <summary>Course du manche, et au-delà de laquelle on court (parts de la hauteur de l'écran).</summary>
        public const float StickReach = 0.13f, RunAt = 1.45f;
        /// <summary>Degrés tournés pour un glissement de toute la hauteur de l'écran.</summary>
        public const float DegreesPerHeight = 150f;

        public readonly struct Spot
        {
            public readonly TouchButton Button;
            public readonly Vector2 Center;
            public readonly float Radius;
            public Spot(TouchButton button, Vector2 center, float radius) { Button = button; Center = center; Radius = radius; }
        }

        enum Role : byte { Stick, Look, Button, None }
        struct Finger { public Role Role; public TouchButton Button; public Vector2 From, At; public bool Moved; }

        readonly Dictionary<int, Finger> _fingers = new Dictionary<int, Finger>();
        readonly List<Spot> _spots = new List<Spot>();
        readonly List<TouchButton> _pressed = new List<TouchButton>();
        Rect _area;
        TouchLayout _choice;
        readonly HashSet<TouchButton> _hidden = new HashSet<TouchButton>();
        /// <summary>Glissement à partir duquel un bouton de main déplace le bras au lieu de prendre (part de la hauteur).</summary>
        public const float ArmAt = 0.035f;
        /// <summary>Coin du haut à droite, toujours au même endroit : « FERMER » pendant les gestes de près.</summary>
        public Spot Corner { get; private set; }
        float _height = 1f;
        Vector2 _look;

        public IReadOnlyList<Spot> Spots => _spots;
        /// <summary>Déplacement : x à droite, y en avant ; 1 à fond.</summary>
        public Vector2 Move { get; private set; }
        public bool Run { get; private set; }
        /// <summary>Visée : un appui l'allume, le suivant l'éteint.</summary>
        public bool Aim { get; set; }
        public bool Fire => Holds(TouchButton.Fire);
        /// <summary>Manche affiché : son centre et le pouce ; null s'il n'y en a pas.</summary>
        public (Vector2 center, Vector2 thumb)? Stick { get; private set; }

        /// <summary>Place les boutons dans la zone sûre de l'écran (hors encoche et coins ronds).</summary>
        /// <param name="choice">Places choisies par le joueur ; null : d'origine.</param>
        /// <param name="again">Elles viennent de changer.</param>
        public void Layout(Rect safe, TouchLayout choice = null, bool again = false)
        {
            if (safe == _area && choice == _choice && !again) return;
            _area = safe;
            _choice = choice;
            _height = safe.height;
            Release();
            _spots.Clear();
            // x depuis le bord droit, y depuis le bas ; parts de la hauteur.
            void Put(TouchButton b, Vector2 at, float r)
            {
                var own = choice != null ? choice[b] : Vector3.forward;
                r *= own.z;
                at += new Vector2(own.x, own.y) * _height;
                // Autre écran, autre taille : jamais dehors.
                at = new Vector2(Mathf.Clamp(at.x, safe.xMin + r, safe.xMax - r), Mathf.Clamp(at.y, safe.yMin + r, safe.yMax - r));
                _spots.Add(new Spot(b, at, r));
            }
            void Right(TouchButton b, float x, float y, float r) => Put(b, new Vector2(safe.xMax - x * _height, safe.yMin + y * _height), r * _height);
            void Left(TouchButton b, float x, float y, float r) => Put(b, new Vector2(safe.xMin + x * _height, safe.yMin + y * _height), r * _height);
            Corner = new Spot(TouchButton.Thigh, new Vector2(safe.xMax - 0.09f * _height, safe.yMin + 0.9f * _height), 0.06f * _height);
            Right(TouchButton.Fire, FireAt.x, FireAt.y, 0.105f);
            Right(TouchButton.Crouch, FireAt.x, 0.075f, 0.06f);
            foreach (var (b, degrees, far, r) in Arcs) { var at = OnArc(degrees, far); Right(b, at.x, at.y, r); }
            Right(TouchButton.Thigh, 0.09f, 0.90f, 0.06f);
            Right(TouchButton.BackRight, BackNear, 0.90f, 0.06f); // le dos droit à droite, le gauche à gauche
            Right(TouchButton.BackLeft, BackFar, 0.90f, 0.06f);
            for (int i = 0; i < Rare.Length; i++) Left(Rare[i], 0.09f + 0.12f * i, RareHeight, 0.05f);
            Left(TouchButton.LeftHand, 0.10f, 0.56f, 0.068f);
            Left(TouchButton.LeftFire, 0.28f, 0.56f, 0.08f);
            Left(TouchButton.Talk, 0.37f, 0.90f, 0.05f);
            Left(TouchButton.Light, 0.49f, 0.90f, 0.05f);
            Left(TouchButton.LeanLeft, 0.42f, 0.56f, 0.055f);
            Left(TouchButton.LeanRight, 0.545f, 0.56f, 0.055f);
            Left(TouchButton.Menu, 0.09f, 0.90f, 0.06f);
            Left(TouchButton.Bag, 0.23f, 0.90f, 0.06f);
        }

        /// <summary>TIRER, sous le pouce (depuis le bord droit et le bas, parts de la hauteur) : les autres boutons de droite sont en arc autour (choix 4B du joueur).</summary>
        public static readonly Vector2 FireAt = new Vector2(0.25f, 0.255f);
        /// <summary>Distance à TIRER : ce qui sert tout le temps, puis ce qui sert parfois.</summary>
        public const float Near = 0.232f, Far = 0.365f;

        /// <summary>Boutons en arc : angle (0 vers la gauche, 90 vers le haut), distance à TIRER, rayon.</summary>
        public static readonly (TouchButton button, float degrees, float far, float radius)[] Arcs =
        {
            (TouchButton.Cycle, -45f, Near, 0.055f), (TouchButton.Reload, -12f, Near, 0.062f), (TouchButton.Strike, 21f, Near, 0.06f),
            (TouchButton.Aim, 54f, Near, 0.064f), (TouchButton.Take, 88f, Near, 0.064f), (TouchButton.Frag, 121f, Near, 0.058f),
            (TouchButton.Plate, 26f, Far, 0.055f), (TouchButton.Bandage, 47f, Far, 0.055f), (TouchButton.Molotov, 68f, Far, 0.055f),
            (TouchButton.Smoke, 89f, Far, 0.055f), (TouchButton.Mark, 111f, Far, 0.05f),
        };

        static Vector2 OnArc(float degrees, float far) => FireAt + far * new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));

        /// <summary>Places de droite avant l'arc (0.7.2).</summary>
        static readonly (TouchButton button, float x, float y)[] Straight =
        {
            (TouchButton.Fire, 0.21f, 0.33f), (TouchButton.Aim, 0.10f, 0.55f), (TouchButton.Take, 0.42f, 0.42f), (TouchButton.Reload, 0.42f, 0.22f),
            (TouchButton.Crouch, 0.10f, 0.13f), (TouchButton.Cycle, 0.28f, 0.10f), (TouchButton.Frag, 0.265f, 0.58f), (TouchButton.Smoke, 0.41f, 0.62f),
            (TouchButton.Molotov, 0.555f, 0.70f), (TouchButton.Bandage, 0.555f, 0.55f), (TouchButton.Plate, 0.555f, 0.40f),
            (TouchButton.Strike, 0.56f, 0.26f), (TouchButton.Mark, 0.10f, 0.73f),
        };

        /// <summary>Places gardées par une version d'avant l'arc : s'il avait rangé ses boutons, tous restent où il les avait ; sinon il reçoit l'arc.</summary>
        public static void FromStraight(TouchLayout choice)
        {
            if (!choice.Moved) return;
            foreach (var (b, x, y) in Straight)
            {
                var now = b == TouchButton.Fire ? FireAt : new Vector2(FireAt.x, 0.075f);
                foreach (var a in Arcs) if (a.button == b) now = OnArc(a.degrees, a.far);
                var own = choice[b];
                choice.Set(b, new Vector2(own.x + now.x - x, own.y + y - now.y), own.z);
            }
        }

        /// <summary>Boutons rares, de gauche à droite sous le menu ; avant la 0.3.8, en face, depuis le bord droit.</summary>
        static readonly TouchButton[] Rare = { TouchButton.Mode, TouchButton.Optic, TouchButton.Drop, TouchButton.Catch, TouchButton.Unmount };
        const float RareHeight = 0.745f;

        /// <summary>Places gardées par une version d'avant la 0.3.8 : les boutons rares y restent à droite, comme le joueur les avait.</summary>
        public static void FromBefore(TouchLayout choice, Rect safe)
        {
            if (!choice.Changed) return;
            for (int i = 0; i < Rare.Length; i++)
            {
                var own = choice[Rare[i]];
                choice.Set(Rare[i], new Vector2(own.x + safe.width / safe.height - 2f * (0.09f + 0.12f * i), own.y), own.z);
            }
        }

        const float BackNear = 0.23f, BackFar = 0.37f;

        /// <summary>Places gardées par une version d'avant la 0.6.2, où DOS D et DOS G étaient échangés : déplacés par le joueur, ils restent où il les a mis.</summary>
        public static void FromSwapped(TouchLayout choice)
        {
            if (choice[TouchButton.BackLeft] == Vector3.forward && choice[TouchButton.BackRight] == Vector3.forward) return;
            void Shift(TouchButton b, float by) { var own = choice[b]; choice.Set(b, new Vector2(own.x + by, own.y), own.z); }
            Shift(TouchButton.BackLeft, BackFar - BackNear);
            Shift(TouchButton.BackRight, BackNear - BackFar);
        }

        /// <summary>Un bouton montré est sous ce doigt.</summary>
        public bool OnButton(Vector2 at)
        {
            foreach (var s in _spots) if (!Hidden(s.Button) && Vector2.Distance(at, s.Center) < s.Radius * 1.15f) return true;
            return false;
        }

        /// <summary>Bouton qui ne sert pas maintenant : ni dessiné ni touché. Un doigt déjà posé dessus le garde.</summary>
        public void Hide(TouchButton b, bool hidden) { if (hidden) _hidden.Add(b); else _hidden.Remove(b); }
        public bool Hidden(TouchButton b) => _hidden.Contains(b);

        static bool IsHand(TouchButton b) => b == TouchButton.Take || b == TouchButton.LeftHand;
        static bool IsTrigger(TouchButton b) => b == TouchButton.Fire || b == TouchButton.LeftFire || (b > TouchButton.Smoke && b < TouchButton.Light);

        /// <summary>L'appui en cours sur ce bouton de main a déjà servi : le lever ne prend rien.</summary>
        public void Spend(TouchButton hand)
        {
            foreach (var id in new List<int>(_fingers.Keys))
            {
                var f = _fingers[id];
                if (f.Role != Role.Button || f.Button != hand) continue;
                f.Role = Role.None;
                _fingers[id] = f;
            }
        }

        /// <summary>Bras déplacé par ce bouton de main : glissement depuis l'appui (parts de la hauteur) ; null : pas déplacé.</summary>
        public Vector2? Arm(TouchButton hand)
        {
            foreach (var f in _fingers.Values)
                if (f.Role == Role.Button && f.Button == hand && f.Moved) return (f.At - f.From) / _height;
            return null;
        }

        /// <summary>
        /// Déplace un bouton (page « Boutons ») : il reste à l'écran et ne se pose jamais sur un autre. Faux : rien n'a changé.
        /// </summary>
        public static bool TryMove(TouchLayout choice, Rect safe, TouchButton b, Vector2 at, float size)
        {
            var pad = new TouchPad();
            pad.Layout(safe, choice);
            size = Mathf.Clamp(size, TouchLayout.MinSize, TouchLayout.MaxSize);
            var plain = new TouchPad();
            plain.Layout(safe);
            var from = plain.Find(b).Center;
            float r = plain.Find(b).Radius * size;
            at = new Vector2(Mathf.Clamp(at.x, safe.xMin + r, safe.xMax - r), Mathf.Clamp(at.y, safe.yMin + r, safe.yMax - r));
            foreach (var s in pad._spots) if (s.Button != b && Vector2.Distance(s.Center, at) < s.Radius + r + 1f) return false;
            choice.Set(b, (at - from) / safe.height, size);
            return true;
        }

        public Spot Find(TouchButton b)
        {
            foreach (var s in _spots) if (s.Button == b) return s;
            return default;
        }

        public void Down(int finger, Vector2 at)
        {
            var f = new Finger { From = at, At = at, Role = Role.Look };
            float best = 1.15f; // un peu de marge autour des boutons
            foreach (var s in _spots)
            {
                if (Hidden(s.Button)) continue;
                float d = Vector2.Distance(at, s.Center) / s.Radius;
                if (d >= best) continue;
                best = d;
                f.Role = Role.Button;
                f.Button = s.Button;
            }
            if (f.Role == Role.Button)
            {
                if (f.Button == TouchButton.Aim) Aim = !Aim;
                else if (!IsTrigger(f.Button) && !IsHand(f.Button)) _pressed.Add(f.Button);
            }
            else if (at.x < _area.center.x)
            {
                // Le dernier doigt posé prend le manche : un doigt perdu par le téléphone ne peut pas le garder.
                foreach (var id in new List<int>(_fingers.Keys))
                {
                    var old = _fingers[id];
                    if (old.Role != Role.Stick) continue;
                    old.Role = Role.Look;
                    _fingers[id] = old;
                }
                Move = Vector2.zero;
                Run = false;
                f.Role = Role.Stick;
                Stick = (at, at);
            }
            _fingers[finger] = f;
        }

        public void Drag(int finger, Vector2 at)
        {
            if (!_fingers.TryGetValue(finger, out var f)) return;
            // Le doigt qui tire tourne aussi le regard : on suit sa cible sans lâcher.
            if (f.Role == Role.Look || (f.Role == Role.Button && IsTrigger(f.Button))) _look += (at - f.At) * (DegreesPerHeight / _height);
            f.At = at;
            if (f.Role == Role.Button && IsHand(f.Button) && (at - f.From).magnitude > ArmAt * _height) f.Moved = true;
            if (f.Role == Role.Stick)
            {
                float reach = StickReach * _height;
                var push = (at - f.From) / reach;
                Move = push.magnitude < 0.12f ? Vector2.zero : Vector2.ClampMagnitude(push, 1f);
                Run = push.y > RunAt * 0.8f && push.magnitude > RunAt;
                Stick = (f.From, f.From + Vector2.ClampMagnitude(at - f.From, reach));
            }
            _fingers[finger] = f;
        }

        public void Up(int finger)
        {
            if (!_fingers.TryGetValue(finger, out var f)) return;
            _fingers.Remove(finger);
            if (f.Role == Role.Button && IsHand(f.Button) && !f.Moved) _pressed.Add(f.Button);
            if (f.Role != Role.Stick) return;
            Move = Vector2.zero;
            Run = false;
            Stick = null;
        }

        /// <summary>Tous les doigts levés (écran tourné, appli quittée).</summary>
        public void Release()
        {
            foreach (var id in new List<int>(_fingers.Keys)) Up(id);
            _pressed.Clear();
            _look = Vector2.zero;
        }

        public bool Holds(TouchButton button)
        {
            foreach (var f in _fingers.Values) if (f.Role == Role.Button && f.Button == button) return true;
            return false;
        }

        /// <summary>Regard tourné depuis la dernière lecture (degrés).</summary>
        public Vector2 TakeLook()
        {
            var l = _look;
            _look = Vector2.zero;
            return l;
        }

        /// <summary>Boutons touchés depuis la dernière lecture, dans l'ordre.</summary>
        public TouchButton[] TakePressed()
        {
            if (_pressed.Count == 0) return System.Array.Empty<TouchButton>();
            var p = _pressed.ToArray();
            _pressed.Clear();
            return p;
        }
    }
}
