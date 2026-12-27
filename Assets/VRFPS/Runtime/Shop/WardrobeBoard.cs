using System;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.UI;

namespace VRFPS.Shop
{
    /// <summary>
    /// Penderie motorisée : la veste et le pantalon glissent sur leurs rails du côté de la flèche, un bras rentre dans le mur et ressort avec l'autre
    /// casque, deux gyrophares disent si ça bouge. L'ordre et les durées sont dans <see cref="WardrobeMoves"/> ; ici, les objets suivent.
    /// Ne range rien : <see cref="Changed"/> dit ce que porte le joueur, au moment où la glace doit le montrer.
    /// Repère : au sol, contre le mur, sous le milieu de la veste ; +z vers le joueur, sa droite est −x (WardrobeBuilder).
    /// </summary>
    public sealed class WardrobeBoard : MonoBehaviour
    {
        /// <summary>Un vêtement avec son chariot, ses chaînes et son cintre.</summary>
        [Serializable]
        public sealed class Hanger
        {
            public GameObject Root;
            public Transform Carriage;
            public Renderer Cloth;
            public Renderer[] All = new Renderer[0];
            [NonSerialized] public bool Shown = true;
        }

        /// <summary>Un rail : deux exemplaires du vêtement, celui qui part et celui qui arrive.</summary>
        [Serializable]
        public sealed class Rack
        {
            public Hanger Here, Spare;
            public AnimationClip OutLeft, OutRight, InLeft, InRight;
            [NonSerialized] public bool Moved;
        }

        [Serializable]
        public sealed class Beacon
        {
            public Transform Turning;
            public Light Lamp;
            public Renderer Glass;
            public Color Glow = Color.red;
            [Tooltip("Durée d'un tour (s).")]
            public float Turn = 1f;
            [NonSerialized] public float Fire, Speed, Angle;
        }

        [Header("Bras du casque")]
        public GameObject Arm;
        public AnimationClip ArmEnters, ArmLeaves;
        public Renderer Helmet;
        [Header("Vêtements")]
        public Rack Top = new Rack();
        public Rack Legs = new Rack();
        [Tooltip("Un vêtement disparaît quand son milieu est plus loin que ça (m), à gauche et à droite du joueur : il est derrière le passage du mur.")]
        public float HideLeft = 3.10f, HideRight = 1.66f;
        [Header("Boutons : casque, veste, pantalon ; à gauche puis à droite")]
        public Transform[] Pushers = new Transform[6];
        [Tooltip("Garde, Veilleurs, homme, femme.")]
        public Transform[] Plates = new Transform[4];
        public Renderer[] PlateLamps = new Renderer[4];
        public Vector2 PlateSize = new Vector2(0.425f, 0.409f), SmallPlateSize = new Vector2(0.199f, 0.300f);
        [Header("Gyrophares : rouge, vert")]
        public Beacon Red = new Beacon();
        public Beacon Green = new Beacon();
        public float BeaconPower = 2.2f;

        /// <summary>Penderie (<see cref="Wardrobe"/>) et silhouette à porter maintenant.</summary>
        public event Action<int, int> Changed;
        /// <summary>Ce qui s'entend, et où ; à remplacer pour d'autres sons.</summary>
        public Action<WardrobeCue, Vector3> Sound = Play;

        public ShopScreen Screen { get; private set; }
        /// <summary>Règles en cours (essais).</summary>
        public WardrobeMoves Moves => _moves;

        /// <summary>Course d'un poussoir (m) ; il descend, reste au fond, remonte (s).</summary>
        const float Travel = 0.027f, Down = 0.07f, Hold = 0.11f, Up = 0.055f;
        /// <summary>Plan de ce qui se touche, devant le mur (m).</summary>
        const float Face = 0.088f;
        static readonly string[] Arrows = { " <", " >" }, PlateNames = { "Garde", "Veilleurs", "Homme", "Femme" };
        static readonly int BaseId = Shader.PropertyToID("_BaseColor"), LegId = Shader.PropertyToID("_LegColor"), BandId = Shader.PropertyToID("_BandColor"),
            GearId = Shader.PropertyToID("_GearColor"), GlowId = Shader.PropertyToID("_EmissionColor");
        static readonly Color LampOff = new Color(0.30f, 0.13f, 0.03f), LampOn = new Color(1f, 0.86f, 0.55f);

        WardrobeMoves _moves;
        MaterialPropertyBlock _block;
        readonly float[] _pressed = new float[6];
        Vector3[] _pushers;
        readonly float[] _seen = new float[Wardrobe.Pieces];
        int _figure, _helmetKit = -1;
        bool _armMoved;

        // ---------- Monter ----------

        /// <summary>Pose ce qui se touche, une seule fois ; l'écran rendu se vise comme ceux des deux autres postes.</summary>
        public ShopScreen Fill()
        {
            if (Screen) return Screen;
            _block = new MaterialPropertyBlock();
            _moves = new WardrobeMoves(Wardrobe.Default);
            _moves.Arrived += Tell;
            _moves.Cue += Hear;
            _pushers = new Vector3[Pushers.Length];
            for (int i = 0; i < Pushers.Length; i++) { _pushers[i] = Pushers[i].localPosition; _pressed[i] = -9f; }

            // L'écran regarde là où regarde le joueur : il est retourné par rapport à la penderie.
            var middle = new Vector3(0.72f, 1.25f, Face);
            var frame = new GameObject("Touches");
            frame.transform.SetParent(transform, false);
            frame.transform.localPosition = middle;
            frame.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            Screen = ShopScreen.Bare(frame, new Vector2(4.2f, 2f));
            void Zone(Transform on, Vector2 size, string label, Action press)
            {
                var at = transform.InverseTransformPoint(on.position);
                Screen.Zone(new Vector3(middle.x - at.x, at.y - middle.y, 0f), size, label, press);
            }
            for (int i = 0; i < Pushers.Length; i++)
            {
                int n = i;
                Zone(Pushers[i], Vector2.one * 0.24f, Wardrobe.PieceNames[i / 2] + Arrows[i % 2], () => Push(n));
            }
            for (int i = 0; i < Plates.Length; i++)
            {
                int n = i;
                Zone(Plates[i], i < 2 ? PlateSize : SmallPlateSize, PlateNames[i], () => Choose(n));
            }
            ToRest();
            return Screen;
        }

        /// <summary>Ce que porte le joueur ; venu d'ailleurs que d'ici, tout se met en place d'un coup.</summary>
        public void Show(int kit, int figure)
        {
            if (!Screen) Fill();
            bool other = figure != _figure;
            _figure = figure;
            if (kit != _moves.Worn) { _moves.Reset(kit); ToRest(); }
            else if (other) LightPlates();
        }

        /// <summary>On quitte la pièce en plein mouvement : ce qui était demandé est porté quand même.</summary>
        void OnDisable()
        {
            if (!Screen || !gameObject.scene.isLoaded) return;
            _moves.Settle();
            ToRest();
        }

        void OnEnable()
        {
            if (Screen) ToRest(); // une pose prise pièce éteinte peut s'être perdue
        }

        void Push(int button)
        {
            _pressed[button] = Time.unscaledTime;
            _moves.Press((OutfitPiece)(button / 2), button % 2 == 0 ? WardrobeMoves.Left : WardrobeMoves.Right);
        }

        void Choose(int plate)
        {
            if (plate < 2) { _moves.Camp(plate); LightPlates(); return; }
            if (_figure == plate - 2) return;
            _figure = plate - 2;
            LightPlates();
            Tell();
        }

        void Tell() => Changed?.Invoke(_moves.Worn, _figure);

        void Hear(WardrobeCue cue, OutfitPiece piece) =>
            Sound?.Invoke(cue, piece == OutfitPiece.Helmet ? Helmet.bounds.center : (piece == OutfitPiece.Top ? Top : Legs).Here.Carriage.position);

        /// <summary>Sons déjà dans le jeu, en attendant les siens.</summary>
        static void Play(WardrobeCue cue, Vector3 at)
        {
            switch (cue)
            {
                case WardrobeCue.RailRuns: Sfx.Play(SoundId.BeltRun, at, 0.8f); break;
                case WardrobeCue.HatchShuts: Sfx.Play(SoundId.TankShut, at, 0.7f); break;
                case WardrobeCue.RailStops: Sfx.Play(SoundId.BoltClose, at, 0.35f); break;
            }
        }

        // ---------- Chaque image ----------

        void Update()
        {
            if (!Screen) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            _moves.Step(dt);
            PoseArm();
            PoseRack(Top, _moves.Of(OutfitPiece.Top), OutfitPiece.Top);
            PoseRack(Legs, _moves.Of(OutfitPiece.Legs), OutfitPiece.Legs);
            for (int i = 0; i < Pushers.Length; i++) PosePusher(i);
            bool moving = _moves.Moving;
            Spin(Red, moving, dt);
            Spin(Green, !moving, dt);
        }

        void ToRest()
        {
            Settle(Top, _moves.Of(OutfitPiece.Top).Now, OutfitPiece.Top);
            Settle(Legs, _moves.Of(OutfitPiece.Legs).Now, OutfitPiece.Legs);
            ArmEnters.SampleAnimation(Arm, 0f);
            _armMoved = false;
            DressHelmet();
            LightPlates();
        }

        void PoseArm()
        {
            if (_moves.Arm == ArmPhase.Out)
            {
                if (_armMoved) { ArmEnters.SampleAnimation(Arm, 0f); _armMoved = false; }
                return;
            }
            _armMoved = true;
            if (_moves.Arm == ArmPhase.Leaving) ArmLeaves.SampleAnimation(Arm, Within(ArmLeaves, _moves.ArmTime));
            else ArmEnters.SampleAnimation(Arm, Within(ArmEnters, _moves.Arm == ArmPhase.In ? WardrobeMoves.ArmIn : _moves.ArmTime));
            if (_moves.Helmet != _helmetKit) DressHelmet();
        }

        static float Within(AnimationClip clip, float t) => Mathf.Clamp(t, 0f, clip.length - 1e-4f);

        void PoseRack(Rack rack, WardrobeMoves.Slide slide, OutfitPiece piece)
        {
            if (!slide.Running)
            {
                if (rack.Moved && !slide.Busy) Settle(rack, slide.Now, piece);
                return;
            }
            // Un mouvement a pu suivre l'autre dans la même image : les deux exemplaires échangent alors leur rôle.
            if (rack.Moved && slide.Time < _seen[(int)piece]) (rack.Here, rack.Spare) = (rack.Spare, rack.Here);
            if (!rack.Moved || slide.Time < _seen[(int)piece])
            {
                rack.Moved = true;
                Dress(rack.Here.Cloth, slide.Old, piece);
                Dress(rack.Spare.Cloth, slide.Now, piece);
            }
            _seen[(int)piece] = slide.Time;
            bool left = slide.Way == WardrobeMoves.Left;
            var gone = left ? rack.OutLeft : rack.OutRight;
            if (slide.Time < gone.length) gone.SampleAnimation(rack.Here.Root, slide.Time);
            var come = left ? rack.InLeft : rack.InRight;
            come.SampleAnimation(rack.Spare.Root, Within(come, slide.Time));
            Hide(rack.Here, slide.Time >= gone.length);
            Hide(rack.Spare, false);
        }

        /// <summary>Au repos : un seul exemplaire, pendu droit.</summary>
        void Settle(Rack rack, int kit, OutfitPiece piece)
        {
            if (rack.Moved) (rack.Here, rack.Spare) = (rack.Spare, rack.Here);
            rack.Moved = false;
            rack.OutLeft.SampleAnimation(rack.Here.Root, 0f);
            Dress(rack.Here.Cloth, kit, piece);
            Hide(rack.Here, false);
            Hide(rack.Spare, true);
        }

        /// <summary>Caché si on le demande, ou dès que son milieu est derrière un passage.</summary>
        void Hide(Hanger h, bool away)
        {
            float x = transform.InverseTransformPoint(h.Carriage.position).x;
            bool shown = !away && x < HideLeft && x > -HideRight;
            if (h.Shown == shown) return;
            h.Shown = shown;
            foreach (var r in h.All) r.enabled = shown;
        }

        void PosePusher(int i)
        {
            float t = Time.unscaledTime - _pressed[i];
            if (t > 1f) return;
            float deep = t < Down ? t / Down : t < Down + Hold ? 1f : Mathf.Max(0f, 1f - (t - Down - Hold) / Up);
            Pushers[i].localPosition = _pushers[i] - new Vector3(0f, 0f, Travel * deep);
        }

        // ---------- Couleurs, lampes ----------

        void Dress(Renderer cloth, int kit, OutfitPiece piece)
        {
            byte camp = Wardrobe.Camp(kit);
            var color = Wardrobe.Color(kit, camp, piece);
            cloth.GetPropertyBlock(_block);
            _block.SetColor(BaseId, color);
            _block.SetColor(LegId, color);
            _block.SetColor(BandId, piece == OutfitPiece.Top ? Camps.Armband(camp) : Color.clear);
            _block.SetColor(GearId, piece == OutfitPiece.Helmet ? Color.clear : Camps.Gear(camp));
            cloth.SetPropertyBlock(_block);
        }

        void DressHelmet()
        {
            _helmetKit = _moves.Helmet;
            Dress(Helmet, _helmetKit, OutfitPiece.Helmet);
        }

        void LightPlates()
        {
            int camp = _moves.Asked;
            for (int i = 0; i < PlateLamps.Length; i++)
            {
                bool on = i < 2 ? camp == i : _figure == i - 2;
                PlateLamps[i].GetPropertyBlock(_block);
                _block.SetColor(BaseId, on ? LampOn : LampOff);
                _block.SetColor(GlowId, on ? LampOn * 4f : LampOff * 0.05f);
                PlateLamps[i].SetPropertyBlock(_block);
            }
        }

        /// <summary>L'ampoule s'allume vite, le réflecteur prend son élan ; le verre éclate quand il passe face au joueur.</summary>
        void Spin(Beacon b, bool on, float dt)
        {
            float want = on ? 1f : 0f;
            if (!on && b.Fire <= 0f) return;
            b.Fire += (want - b.Fire) * (1f - Mathf.Exp(-dt / (on ? 0.07f : 0.13f)));
            b.Speed += (want - b.Speed) * (1f - Mathf.Exp(-dt / 0.28f));
            if (!on && b.Fire < 0.01f) b.Fire = 0f;
            b.Angle = Mathf.Repeat(b.Angle + dt * b.Speed * 360f / b.Turn, 360f);
            b.Turning.localRotation = Quaternion.Euler(0f, b.Angle, 0f);
            b.Lamp.enabled = b.Fire > 0f;
            b.Lamp.intensity = BeaconPower * b.Fire;
            float facing = Mathf.Max(0f, Vector3.Dot(b.Lamp.transform.forward, transform.forward));
            b.Glass.GetPropertyBlock(_block);
            _block.SetColor(GlowId, b.Glow * (b.Fire * (0.35f + 2.6f * facing * facing * facing)));
            b.Glass.SetPropertyBlock(_block);
        }
    }
}
