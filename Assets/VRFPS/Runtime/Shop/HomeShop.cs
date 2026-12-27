using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using VRFPS.Audio;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.UI;

namespace VRFPS.Shop
{
    /// <summary>
    /// Magasin de l'accueil : la pièce derrière la planque, avec la penderie et la glace, l'établi et le comptoir côte à côte. Les mêmes plateaux que dans la pièce du
    /// stand, sans partie ni réseau. Elle n'est là que lorsqu'on y va. C'est <see cref="StartMenu"/> qui y emmène le joueur et qui dit où il vise.
    /// </summary>
    public sealed class HomeShop : MonoBehaviour
    {
        /// <summary>La porte s'ouvre quand on en est à cette distance (m), en tant de secondes.</summary>
        const float DoorNear = 2.3f, DoorSeconds = 0.55f, DoorAngle = 112f;

        public GameObject Room;
        public CounterBoard TableModel;
        public BenchBoard BenchModel;
        public Transform TablePlace, BenchPlace, Door;
        public ShopMirror Mirror;
        [Tooltip("Penderie motorisée, à côté de la glace.")]
        public WardrobeBoard Rack;
        /// <summary>Tenue et silhouette choisies à la penderie : à porter tout de suite.</summary>
        public System.Action<int, int> Dressed;
        [Tooltip("Corps des combattants : celui qu'on voit dans la glace.")]
        public GameObject Body;
        [Tooltip("Où l'on se tient devant la glace, les pieds au sol, tourné vers elle.")]
        public Transform Standing;

        public ShopScreen Counter { get; private set; }
        public BenchBoard Bench { get; private set; }
        public bool Shown => Room.activeSelf;

        /// <summary>Le menu, qui flotte devant les yeux : il ne se voit pas dans la glace.</summary>
        public Transform Unseen { get; set; }
        readonly List<Renderer> _menu = new List<Renderer>();

        FighterPuppet _me;
        Renderer[] _mine;
        WeaponId _held;
        float _next, _open;
        bool _wasNear;

        /// <summary>Lampes au plus sur un même objet : cinq éclairent la pièce, le réglage du jeu (4) en éteindrait une au hasard.</summary>
        const int Lamps = 8;
        int _lamps;

        void Light(bool on)
        {
            var urp = UniversalRenderPipeline.asset;
            if (urp && on && _lamps == 0) { _lamps = urp.maxAdditionalLightsCount; urp.maxAdditionalLightsCount = Mathf.Max(_lamps, Lamps); }
            if (urp && !on && _lamps > 0) { urp.maxAdditionalLightsCount = _lamps; _lamps = 0; }
            if (!on) (LampFlicker.Shut, MenuOutside.Indoors) = (false, 0f);
        }

        void Awake()
        {
            Room.SetActive(false);
            Mirror.Reveal = Reveal;
        }

        void OnEnable() => ProgressFile.Changed += Refresh;
        void OnDisable() { ProgressFile.Changed -= Refresh; Light(false); }

        /// <summary>On y va : la pièce apparaît derrière la porte encore fermée.</summary>
        public void Enter()
        {
            Room.SetActive(true);
            Light(true);
            if (Counter) return;
            Counter = Instantiate(TableModel, TablePlace, false).Fill(false, null);
            Bench = Instantiate(BenchModel, BenchPlace, false);
            Bench.Fill(false, null);
            Rack.Fill();
            Rack.Changed += (kit, figure) => Dressed?.Invoke(kit, figure);
            var body = Instantiate(Body, Room.transform, false).transform;
            body.gameObject.SetActive(true);
            _me = new FighterPuppet(body);
            _me.Body.Detailed = true;
            Hold(Bench.Weapon);
        }

        /// <summary>Revenu dans la planque, porte refermée : plus rien à dessiner.</summary>
        public void Leave()
        {
            Room.SetActive(false);
            Light(false);
            _open = 0f;
            _wasNear = false;
            Door.localRotation = Quaternion.identity;
        }

        void Hold(WeaponId id)
        {
            _held = id;
            _me.Arm(BenchModel.Weapons[(int)id]);
            PaintCoat.Set(_me.Gun, ProgressFile.Now.Look(id.ToString()));
            _mine = null;
        }

        void Refresh()
        {
            if (!Counter || !Shown) return;
            Counter.Refresh();
            Bench.Screen.Refresh();
            PaintCoat.Set(_me.Gun, ProgressFile.Now.Look(_held.ToString()));
            _mine = null; // la peinture ajoute des pièces
        }

        void Reveal(bool on)
        {
            if (_me == null) return;
            if (_mine == null)
            {
                var all = new List<Renderer>();
                foreach (var r in _me.Visual.GetComponentsInChildren<Renderer>(true)) all.Add(r);
                _mine = all.ToArray();
            }
            foreach (var r in _mine) if (r) r.forceRenderingOff = !on;
            if (on && Unseen) Unseen.GetComponentsInChildren(_menu);
            foreach (var r in _menu) if (r) r.forceRenderingOff = on;
        }

        /// <summary>Bouton d'un plateau sur ce rayon, ou null.</summary>
        public ScreenButton Under(Ray ray)
        {
            if (!Counter || !Shown) return null;
            foreach (var s in new[] { Counter, Bench.Screen, Rack.Screen })
            {
                var screen = s.GetComponent<PointerScreen>();
                if (!ScreenRay.Hit(ray.origin, ray.direction, screen.Pose, screen.Size * screen.Scale, out _, out var local, 4f)) continue;
                var b = screen.ButtonAt(local / screen.Scale);
                if (b) return b;
            }
            return null;
        }

        /// <param name="eyes">Tête du joueur, au casque ; null, à l'écran : il se tient à sa place devant la glace.</param>
        public void Step(Vector3 viewer, Pose? eyes, int outfit, int figure, float dt)
        {
            if (!Shown || _me == null) return;
            var way = viewer - Door.position;
            way.y = 0f;
            bool near = way.magnitude < DoorNear;
            if (near != _wasNear) { _wasNear = near; Sfx.Play(near ? SoundId.DoorOpen : SoundId.DoorClose, Door.position + Vector3.up); }
            _open = Mathf.MoveTowards(_open, near ? 1f : 0f, dt / DoorSeconds);
            // La pièce est du côté −z de la porte. Sa lumière ne dépend ni de l'heure du dehors ni des lampes de la planque.
            float inside = Door.position.z - viewer.z;
            MenuOutside.Indoors = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.6f, 0.8f, inside));
            LampFlicker.Shut = inside > 0f && _open <= 0f;
            Door.localRotation = Quaternion.Euler(0f, DoorAngle * _open * _open * (3f - 2f * _open), 0f);
            if (Time.unscaledTime >= _next)
            {
                _next = Time.unscaledTime + 0.25f;
                Counter.Refresh();
                Bench.Screen.Refresh();
            }
            if (!Bench.Moving && Bench.Weapon != _held) Hold(Bench.Weapon);
            Rack.Show(outfit, figure);
            _me.Body.Dress(outfit, Wardrobe.Camp(outfit));
            _me.Body.Figure = figure;
            float breath = Mathf.Sin(Time.unscaledTime * 1.5f);
            if (eyes is Pose head) _me.Pose(head, Quaternion.Euler(0f, head.rotation.eulerAngles.y, 0f), 0f, dt);
            else _me.Pose(Standing.position + Vector3.up * (0.004f * breath), new Vector2(Standing.eulerAngles.y + 4f * Mathf.Sin(Time.unscaledTime * 0.31f), 3f + breath * 0.5f), 0f, dt);
        }
    }
}
