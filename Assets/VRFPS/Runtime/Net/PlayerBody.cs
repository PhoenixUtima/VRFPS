using UnityEngine;
using UnityEngine.Rendering;
using VRFPS.Core;
using VRFPS.Player;
using VRFPS.Player.Hands;
using VRFPS.Weapons;

namespace VRFPS.Net
{
    /// <summary>
    /// Corps de soldat de l'avatar, posé à chaque image par <see cref="BodySolver"/> d'après la tête, le lacet des étuis
    /// (<see cref="HolsterRig"/>), la taille (<see cref="BodyHeight"/> : hauteur debout et accroupissement, partagés) et le
    /// poignet des gants affichés : chaque bras vise le gant de sa main, sans lien entre les deux (deux armes, main de
    /// soutien, main libre). Pieds plantés au sol par <see cref="FootPlanter"/> (pas procéduraux, calculés chez chacun).
    /// Tête en cagoule sous le casque. Chez le propriétaire : tête et casque ne projettent que leur ombre, la caméra n'est
    /// dans aucune pièce. La musette du dos se cache chez tous quand le sac est ouvert (état partagé par <see cref="PlayerBag"/>).
    /// Apparence (réglages personnels, partagés par <see cref="HolsterRig"/>) : couleur de la tenue (<see cref="OutfitPalette"/>),
    /// casque ôté (la tête reste), « mains seules » : chez soi seulement, tout le corps caché, ombres comprises.
    /// Les maillages viennent de <see cref="MeshDir"/> (champs remplis par la fabrique dans l'éditeur) ; un cube aux
    /// bonnes cotes les remplace s'ils manquent. Sous-maillage 0 = Tenue (teinte <see cref="OutfitColor"/>), 1 = Équipement.
    /// </summary>
    [DefaultExecutionOrder(210)] // après HandVisual (200) : les gants de cette image sont posés
    public class PlayerBody : MonoBehaviour
    {
        public enum Part { Helmet, Torso, Pelvis, UpperArmL, UpperArmR, ForearmL, ForearmR, ThighL, ThighR, ShinL, ShinR, BootL, BootR, Backpack, Head, Neck }
        public const int PartCount = 16;
        public const string MeshDir = "Assets/VRFPS/Meshes/Body";
        /// <summary>
        /// Poignet du gant derrière le centre de la paume (os racine de la main), le long de −z : environ 7 cm derrière le
        /// centre du poing, à l'entrée de la manchette du gant (z −0,102 à −0,058 dans le repère de la main).
        /// </summary>
        public const float WristBack = 0.058f;
        public static readonly Color DefaultOutfit = OutfitPalette.Color(0); // kaki une fois posé sur la toile (brune) de la tenue

        [Header("Maillages (Assets/VRFPS/Meshes/Body)")]
        public Mesh Helmet;
        [Tooltip("Tête en cagoule et lunettes (sous le casque, qui peut s'ôter).")]
        public Mesh Head;
        [Tooltip("Cou, de la tête au col : il suit le buste qui recule.")]
        public Mesh Neck;
        public Mesh Torso, Pelvis, UpperArm, Forearm, Thigh, Shin, Boot, Backpack;
        [Header("Matériaux")]
        [Tooltip("Tenue (sous-maillage 0), teintée par MaterialPropertyBlock.")]
        public Material Outfit;
        [Tooltip("Équipement (sous-maillage 1), sombre.")]
        public Material Gear;
        public Color OutfitColor = DefaultOutfit;
        /// <summary>Pantalon et casque, s'ils ne sont pas de la couleur de la veste (<see cref="OutfitColor"/>).</summary>
        public Color? LegColor, HelmetColor;
        /// <summary>Camp où il se bat ; null : aucun, un joueur porte alors celui de sa penderie.</summary>
        public byte? Side;
        /// <summary>Couleur de son équipe, par-dessus sa tenue ; null : pas d'équipe.</summary>
        public Color? TeamColor;
        /// <summary>Brassard du camp, au bras droit ; null : aucun.</summary>
        public Color? Armband;
        /// <summary>Teinte du gilet et des bottes ; alpha 0 : d'origine.</summary>
        public Color GearColor = Color.clear;
        Color? _appliedBand;
        Color _appliedGear;
        Color ShownColor => TeamColor ?? OutfitColor;
        Color ShownLegs => TeamColor ?? LegColor ?? OutfitColor;
        Color ShownHelmet => TeamColor ?? HelmetColor ?? OutfitColor;

        /// <summary>Habille selon une penderie (<see cref="Wardrobe"/>), pour ce camp.</summary>
        public void Dress(int kit, byte camp)
        {
            OutfitColor = Wardrobe.Color(kit, camp, OutfitPiece.Top);
            LegColor = Wardrobe.Color(kit, camp, OutfitPiece.Legs);
            HelmetColor = Wardrobe.Color(kit, camp, OutfitPiece.Helmet);
            GearColor = Camps.Gear(camp);
        }
        [Tooltip("Chez soi : corps caché, mains seules (sans effet chez les autres).")]
        public bool HandsOnly;

        /// <summary>Un combattant : corps et tête casquée, de près et de loin, articulés sur les pièces (<see cref="SkinParts"/>).</summary>
        [System.Serializable]
        public sealed class Fighter
        {
            public Mesh Body, Head, FarBody, FarHead;
            public Material Material;
            [Tooltip("Tête et casque : texture à eux, plus fine ; vide : celle du corps.")]
            public Material HeadMaterial;
            public bool Ready => Body && Head && Material;
        }

        [Header("Combattants (homme, femme) ; vide : les pièces simples")]
        public Fighter[] Fighters = new Fighter[0];
        [Tooltip("Lequel des combattants.")]
        public int Figure;
        /// <summary>Toujours le maillage entier : montré de près par une autre caméra que celle du joueur (essayage au magasin).</summary>
        [System.NonSerialized] public bool Detailed;
        /// <summary>Os des maillages articulés, dans l'ordre de leurs poids.</summary>
        public static readonly Part[] SkinParts =
        {
            Part.Torso, Part.Pelvis, Part.UpperArmL, Part.UpperArmR, Part.ForearmL, Part.ForearmR, Part.ThighL, Part.ThighR,
            Part.ShinL, Part.ShinR, Part.BootL, Part.BootR, Part.Neck, Part.Head,
        };
        /// <summary>Au-delà (m), le maillage léger ; plus tôt sur téléphone.</summary>
        static float FarAt => Application.isMobilePlatform ? 5f : 14f;
        SkinnedMeshRenderer _bodySkin, _headSkin;
        int _wornFigure = -1;
        bool _far;
        /// <summary>Corps et tête articulés ; null : pièces simples.</summary>
        public SkinnedMeshRenderer BodySkin => _bodySkin;
        public SkinnedMeshRenderer HeadSkin => _headSkin;

        PlayerAvatar _avatar;
        HolsterRig _holsters;
        BodyHeight _height;
        VRFPS.Player.PlayerBag _bag;
        FeetState _feet;
        readonly HandVisual[] _gloves = new HandVisual[2];
        Transform _root;
        readonly Transform[] _segments = new Transform[PartCount];
        readonly MeshRenderer[] _renderers = new MeshRenderer[PartCount];
        readonly bool[] _fallback = new bool[PartCount];
        MaterialPropertyBlock _block;
        (Color, Color, Color) _appliedColor;
        (bool owner, bool hidden)? _appliedLook;
        static Material _outfitFallback, _gearFallback;
        static Mesh _cube;

        /// <summary>Dernière pose appliquée.</summary>
        public BodyPose Pose { get; private set; }
        /// <summary>Cotes du corps de la dernière pose (échelle d'après la hauteur debout partagée).</summary>
        public BodyDims Dims { get; private set; } = BodyDims.Reference;
        /// <summary>Pieds plantés (état du <see cref="FootPlanter"/>).</summary>
        public FeetState Feet => _feet;
        public bool Built => _root;
        public Transform Segment(Part p) => _segments[(int)p];
        /// <summary>Ce qui montre cette pièce : le corps ou la tête articulés, sinon la pièce simple (sac, tête en cagoule sans casque).</summary>
        public Renderer RendererOf(Part p)
        {
            if (!_bodySkin || p == Part.Backpack) return _renderers[(int)p];
            if (p == Part.Helmet) return _headSkin;
            if (p == Part.Head || p == Part.Neck) return _headSkin;
            return _bodySkin;
        }
        /// <summary>La pièce est rendue par une caméra (active, ni cachée ni réduite à son ombre).</summary>
        public bool IsVisible(Part p)
        {
            var r = RendererOf(p);
            return r && r.enabled && r.gameObject.activeInHierarchy && r.shadowCastingMode != ShadowCastingMode.ShadowsOnly;
        }

        void Awake()
        {
            _avatar = GetComponent<PlayerAvatar>();
            _holsters = GetComponent<HolsterRig>();
            _height = GetComponent<BodyHeight>();
            _bag = GetComponent<VRFPS.Player.PlayerBag>();
            _rig = GetComponent<VRFPS.Weapons.WeaponRig>();
            _health = GetComponent<VRFPS.Combat.PlayerHealth>();
        }

        void LateUpdate()
        {
            if (!_avatar || !_avatar.IsSpawned || !_avatar.Head) return;
            var left = Glove(HandSide.Left);
            var right = Glove(HandSide.Right);
            if (!left || !right) return;
            bool owner = _avatar.IsOwner;
            if (_holsters)
            {
                int kit = _holsters.Personal(SettingId.OutfitColor);
                Dress(kit, Side ?? Wardrobe.Camp(kit));
                HandsOnly = _holsters.Personal(SettingId.BodyShown) != 0;
                Figure = _holsters.Personal(SettingId.Figure);
            }
            var dims = _holsters ? _holsters.Dims : BodyDims.Reference;
            var yaw = _holsters ? _holsters.BodyYaw : Quaternion.Euler(0f, HolsterLayout.HeadYaw(_avatar.Head.rotation), 0f);
            float eye = _height ? _height.EyeHeight : HolsterLayout.StandingEyeHeight;
            var chest = _holsters ? _holsters.Fit.ChestOffset : Vector3.zero;
            var head = new UnityEngine.Pose(_avatar.Head.position, _avatar.Head.rotation);
            float aside = _holsters ? _holsters.Aside : 0f;
            var (idealL, idealR) = BodySolver.IdealAnkles(head, yaw, eye, dims, chest, aside);
            _feet = FootPlanter.Update(_feet, idealL, idealR, yaw.eulerAngles.y, Time.deltaTime, dims.Factor,
                owner && UnityEngine.XR.XRSettings.isDeviceActive ? 0f : 1f, _health && _health.Alive && HeartRules.Limps(_health.Health), VRFPS.Combat.Ballistics.Floor,
                _rig && _rig.Current ? WeaponWeight.Load(_rig.Current.Id) : 0f); // au casque, chez soi, le plastron ne bouge pas sous les mains
            // Lissé : une arme dégainée, épaulée ou lâchée ne fait pas sauter le buste.
            float turn = StockAtShoulder() is StockInput stock ? BodySolver.ShoulderTurn(head, yaw, eye, dims, chest, stock, aside) : 0f;
            _shoulderTurn = Mathf.Lerp(_shoulderTurn, turn, 1f - Mathf.Exp(-ShoulderTurnSmoothing * Time.deltaTime));
            var lying = _holsters ? _holsters.Lying : default;
            float up = _holsters ? _holsters.Shouldered : 0f;
            Seat = up > 0f && StockAtShoulder() is StockInput held ? BodySolver.SeatStock(head, yaw, eye, dims, chest, held, up, aside, lying) : default;
            var pose = BodySolver.Solve(head, yaw, eye, dims, GloveWrist(left), GloveWrist(right), chest,
                FeetInput.From(_feet, dims.Factor), _shoulderTurn, aside, lying, Seat, BodySolver.ElbowsUp(head.rotation, up));
            Apply(pose, dims, owner, _bag && _bag.SeenOpen);
        }

        /// <summary>Rapidité du buste qui s'efface devant la crosse (1/s).</summary>
        const float ShoulderTurnSmoothing = 15f;
        float _shoulderTurn;
        /// <summary>Corps calé contre la crosse (en joue, écran et téléphone) : le plastron le suit.</summary>
        public StockSeat Seat { get; private set; }
        /// <summary>Rotation lissée du buste devant la crosse (degrés) : le plastron la suit.</summary>
        public float ShoulderTurn => _shoulderTurn;
        VRFPS.Weapons.WeaponRig _rig;
        VRFPS.Combat.PlayerHealth _health;

        /// <summary>Crosse de l'arme longue tenue (la main forte d'abord s'il y en a deux), vraie chez tous les joueurs.</summary>
        StockInput? StockAtShoulder()
        {
            if (!_rig) return null;
            return Stock(_rig.ViewIn(HandSide.Right), HandSide.Right) ?? Stock(_rig.ViewIn(HandSide.Left), HandSide.Left);
        }

        /// <summary>Crosse de cette arme dans cette main, ou null (pas d'arme, arme sans crosse d'épaule).</summary>
        public static StockInput? Stock(VRFPS.Weapons.WeaponView view, HandSide side) =>
            view && view.TryGetButt(out var butt, out float half) ? new StockInput(butt, view.transform.forward, half, side) : (StockInput?)null;

        HandVisual Glove(HandSide side)
        {
            int i = (int)side;
            if (_gloves[i]) return _gloves[i];
            foreach (var h in GetComponentsInChildren<HandVisual>(true))
                if (h.Side == side) return _gloves[i] = h;
            return null;
        }

        /// <summary>Poignet du gant affiché : dans la manchette, derrière la paume (os racine de la main).</summary>
        public static Vector3 GloveWrist(HandVisual glove)
        {
            var palm = glove.Bones != null && glove.Bones.Length > 0 && glove.Bones[HandSkeleton.Palm] ? glove.Bones[HandSkeleton.Palm] : null;
            return palm ? palm.TransformPoint(new Vector3(0f, 0f, -WristBack))
                : glove.transform.TransformPoint(HandSkeleton.PalmOffset + new Vector3(0f, 0f, -WristBack));
        }

        /// <summary>Pose les pièces (construites au premier appel). Appelé chaque image ; public pour les captures.</summary>
        public void Apply(BodyPose pose, BodyDims dims, bool owner, bool bagOpen)
        {
            if (!_root) Build();
            Pose = pose;
            Dims = dims;
            Wear();
            Look(owner);
            if (_appliedColor != (ShownColor, ShownLegs, ShownHelmet) || _appliedBand != Armband || _appliedGear != GearColor) Tint();

            float s = dims.Factor;
            var uniform = Vector3.one * s;
            Place(Part.Helmet, pose.Head.position, pose.Head.rotation, uniform);
            Place(Part.Head, pose.Head.position, pose.Head.rotation, uniform);
            Place(Part.Neck, pose.Neck.position, pose.Neck.rotation, new Vector3(s, pose.NeckLength / BodyDims.RefNeckLength, s));
            Place(Part.Torso, pose.Torso.position, pose.Torso.rotation, uniform);
            Place(Part.Pelvis, pose.Pelvis.position, pose.Pelvis.rotation, uniform);
            var backpack = _segments[(int)Part.Backpack].gameObject;
            if (backpack.activeSelf == bagOpen) backpack.SetActive(!bagOpen);
            Place(Part.Backpack, pose.Backpack.position, pose.Backpack.rotation, uniform);
            PlaceArm(Part.UpperArmL, Part.ForearmL, pose.Left, s);
            PlaceArm(Part.UpperArmR, Part.ForearmR, pose.Right, s);
            PlaceLeg(Part.ThighL, Part.ShinL, Part.BootL, pose.LeftLeg, s);
            PlaceLeg(Part.ThighR, Part.ShinR, Part.BootR, pose.RightLeg, s);
        }

        /// <summary>
        /// Pièces rendues : chez soi, tête, cou et casque en ombre seule ; casque toujours porté ; « mains seules » chez soi :
        /// toutes les pièces éteintes, ombres comprises.
        /// </summary>
        void Look(bool owner)
        {
            var look = (owner, owner && HandsOnly);
            if (_appliedLook == look) return;
            _appliedLook = look;
            var self = owner ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            _renderers[(int)Part.Helmet].shadowCastingMode = self;
            _renderers[(int)Part.Head].shadowCastingMode = self;
            _renderers[(int)Part.Neck].shadowCastingMode = self;
            for (int i = 0; i < PartCount; i++) _renderers[i].enabled = !look.Item2;
            if (!_bodySkin) return;
            for (int i = 0; i < PartCount; i++)
                _renderers[i].enabled &= (Part)i == Part.Backpack;
            _bodySkin.enabled = !look.Item2;
            _headSkin.enabled = !look.Item2;
            _headSkin.shadowCastingMode = self;
        }

        /// <summary>Le sac au dos, et ce qui y tient.</summary>
        public bool IsPack(Renderer r) => _segments != null && _segments[(int)Part.Backpack] && r.transform.IsChildOf(_segments[(int)Part.Backpack]);

        /// <summary>Glace du magasin : chez soi, la tête n'est visible que dans la glace.</summary>
        public void InMirror(bool on)
        {
            if (_renderers == null || !_renderers[(int)Part.Head] || !_avatar.IsOwner) return;
            var how = on ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
            _renderers[(int)Part.Helmet].shadowCastingMode = how;
            _renderers[(int)Part.Head].shadowCastingMode = how;
            _renderers[(int)Part.Neck].shadowCastingMode = how;
            if (_headSkin) _headSkin.shadowCastingMode = how;
        }

        /// <summary>On regarde par sa caméra : sa propre tête ne doit pas boucher la vue.</summary>
        public void Behind(bool on)
        {
            if (!Built || _avatar && _avatar.IsOwner) return;
            var how = on ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            foreach (var p in new[] { Part.Helmet, Part.Head, Part.Neck }) _renderers[(int)p].shadowCastingMode = how;
            if (_headSkin) _headSkin.shadowCastingMode = how;
        }

        /// <summary>Habille du bon combattant, au détail qui convient à la distance.</summary>
        void Wear()
        {
            if (Fighters == null || Fighters.Length == 0) return;
            int figure = Mathf.Clamp(Figure, 0, Fighters.Length - 1);
            var f = Fighters[figure];
            if (f == null || !f.Ready) return;
            if (!_bodySkin)
            {
                _bodySkin = Skin("Corps");
                _headSkin = Skin("Tête");
                _appliedLook = null;
            }
            var eye = Camera.main;
            float d = eye ? Vector3.Distance(eye.transform.position, Pose.Torso.position) : 0f;
            bool far = !Detailed && f.FarBody && f.FarHead && d > (_far ? FarAt * 0.9f : FarAt);
            if (figure == _wornFigure && far == _far) return;
            bool changed = figure != _wornFigure;
            _wornFigure = figure;
            _far = far;
            _bodySkin.sharedMesh = far ? f.FarBody : f.Body;
            _headSkin.sharedMesh = far ? f.FarHead : f.Head;
            if (!changed) return;
            _bodySkin.sharedMaterial = f.Material;
            _headSkin.sharedMaterial = f.HeadMaterial ? f.HeadMaterial : f.Material;
            Tint();
        }

        SkinnedMeshRenderer Skin(string name)
        {
            var r = new GameObject(name).AddComponent<SkinnedMeshRenderer>();
            r.transform.SetParent(_root, false);
            var bones = new Transform[SkinParts.Length];
            for (int i = 0; i < bones.Length; i++) bones[i] = _segments[(int)SkinParts[i]];
            r.bones = bones;
            r.rootBone = _segments[(int)Part.Torso];
            r.localBounds = new Bounds(new Vector3(0f, -0.45f, 0f), new Vector3(2f, 2.6f, 2f)); // toutes les poses y tiennent
            r.quality = SkinQuality.Bone4;
            r.forceMatrixRecalculationPerRender = !Application.isPlaying; // captures de l'éditeur : plusieurs poses dans la même image
            r.lightProbeUsage = LightProbeUsage.BlendProbes;
            return r;
        }

        void PlaceArm(Part upper, Part lower, ArmPose arm, float s)
        {
            Place(upper, arm.Shoulder, arm.Upper, new Vector3(s, s * arm.Stretch, s));
            Place(lower, arm.Elbow, arm.Lower, new Vector3(s, s * arm.ForearmStretch, s));
        }

        void PlaceLeg(Part thigh, Part shin, Part boot, LegPose leg, float s)
        {
            var scale = Vector3.one * s;
            Place(thigh, leg.Hip, leg.Upper, scale);
            Place(shin, leg.Knee, leg.Lower, scale);
            Place(boot, leg.Ankle, leg.Foot, scale);
        }

        void Place(Part p, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            var t = _segments[(int)p];
            t.SetPositionAndRotation(pos, rot);
            t.localScale = scale;
        }

        // ───────────── construction ─────────────

        static bool IsLeft(Part p) => p == Part.UpperArmL || p == Part.ForearmL || p == Part.ThighL || p == Part.ShinL || p == Part.BootL;

        Mesh MeshFor(Part p)
        {
            switch (p)
            {
                case Part.Helmet: return Helmet;
                case Part.Head: return Head;
                case Part.Neck: return Neck;
                case Part.Torso: return Torso;
                case Part.Pelvis: return Pelvis;
                case Part.UpperArmL: case Part.UpperArmR: return UpperArm;
                case Part.ForearmL: case Part.ForearmR: return Forearm;
                case Part.ThighL: case Part.ThighR: return Thigh;
                case Part.ShinL: case Part.ShinR: return Shin;
                case Part.BootL: case Part.BootR: return Boot;
                case Part.Backpack: return Backpack;
                default: return null;
            }
        }

        /// <summary>Pavé de remplacement (repère de la pièce, corps de référence) : centre et taille.</summary>
        public static (Vector3 center, Vector3 size) FallbackBox(Part p)
        {
            switch (p)
            {
                case Part.Helmet: return (new Vector3(0f, 0.075f, -0.05f), new Vector3(0.25f, 0.15f, 0.29f)); // calotte au-dessus des yeux
                case Part.Head: return (new Vector3(0f, -0.01f, -0.07f), new Vector3(0.18f, 0.22f, 0.22f));    // tête sous la calotte
                case Part.Neck: return (new Vector3(0f, -BodyDims.RefNeckLength / 2f, 0f), new Vector3(0.10f, BodyDims.RefNeckLength, 0.10f));
                case Part.Torso: return (new Vector3(0f, -BodyDims.RefTorsoLength / 2f, 0f), new Vector3(BodyDims.RefTorsoWidth, BodyDims.RefTorsoLength, BodyDims.RefTorsoDepth));
                case Part.Pelvis: return (new Vector3(0f, -BodyDims.RefPelvisHeight / 2f, 0f), new Vector3(BodyDims.RefPelvisWidth, BodyDims.RefPelvisHeight, BodyDims.RefPelvisDepth));
                case Part.UpperArmL: case Part.UpperArmR: return (new Vector3(0f, -BodyDims.RefUpperArm / 2f, 0f), new Vector3(0.10f, BodyDims.RefUpperArm, 0.10f));
                case Part.ForearmL: case Part.ForearmR: return (new Vector3(0f, -BodyDims.RefForearm / 2f, 0f), new Vector3(0.085f, BodyDims.RefForearm, 0.085f));
                case Part.ThighL: case Part.ThighR: return (new Vector3(0f, -BodyDims.RefThigh / 2f, 0f), new Vector3(0.15f, BodyDims.RefThigh, 0.15f));
                case Part.ShinL: case Part.ShinR: return (new Vector3(0f, -BodyDims.RefShin / 2f, 0f), new Vector3(0.115f, BodyDims.RefShin, 0.115f));
                case Part.BootL: case Part.BootR: return (new Vector3(0f, -BodyDims.RefAnkleHeight / 2f, 0.06f), new Vector3(0.11f, BodyDims.RefAnkleHeight, BodyDims.RefFootLength));
                default: return (new Vector3(0f, 0f, -0.06f), new Vector3(0.26f, 0.15f, 0.12f)); // musette, centrée sur l'accroche
            }
        }

        static bool IsGear(Part p) => p == Part.Helmet || p == Part.BootL || p == Part.BootR;

        void Build()
        {
            _root = new GameObject("Body").transform;
            _root.SetParent(transform, false);
            _block = new MaterialPropertyBlock();
            var outfit = Outfit ? Outfit : OutfitFallback();
            var gear = Gear ? Gear : GearFallback();
            for (int i = 0; i < PartCount; i++)
            {
                var p = (Part)i;
                var seg = new GameObject(p.ToString()).transform;
                seg.SetParent(_root, false);
                var model = new GameObject("Model");
                model.transform.SetParent(seg, false);
                var mesh = MeshFor(p);
                _fallback[i] = !mesh;
                if (!mesh)
                {
                    mesh = Cube();
                    var (c, size) = FallbackBox(p);
                    model.transform.localPosition = c;
                    model.transform.localScale = size;
                }
                else if (IsLeft(p)) model.transform.localScale = new Vector3(-1f, 1f, 1f); // pièce droite en miroir
                model.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = model.AddComponent<MeshRenderer>();
                r.sharedMaterials = mesh.subMeshCount >= 2 ? new[] { outfit, gear } : new[] { IsGear(p) && _fallback[i] ? gear : outfit };
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
                r.lightProbeUsage = LightProbeUsage.BlendProbes;
                _segments[i] = seg;
                _renderers[i] = r;
            }
            _appliedLook = null;
            Tint();
        }

        /// <summary>Teinte de la tenue sur le sous-maillage 0 de chaque pièce (sans copier de matériau).</summary>
        void Tint()
        {
            _appliedColor = (ShownColor, ShownLegs, ShownHelmet);
            _appliedBand = Armband;
            _appliedGear = GearColor;
            var outfit = Outfit ? Outfit : OutfitFallback();
            for (int i = 0; i < PartCount; i++)
            {
                var r = _renderers[i];
                var p = (Part)i;
                if (!r || r.sharedMaterials.Length == 0 || r.sharedMaterials[0] != outfit) continue;
                var own = p == Part.Helmet ? ShownHelmet : p == Part.Pelvis || p == Part.ThighL || p == Part.ThighR || p == Part.ShinL || p == Part.ShinR ? ShownLegs : ShownColor;
                r.GetPropertyBlock(_block, 0);
                if (_block.isEmpty) r.GetPropertyBlock(_block); // garde la chaleur (lunette thermique) déjà posée
                _block.SetColor("_BaseColor", own);
                _block.SetColor("_Color", own);
                r.SetPropertyBlock(_block, 0);
            }
            foreach (var r in new[] { _bodySkin, _headSkin })
            {
                if (!r) continue;
                r.GetPropertyBlock(_block, 0);
                if (_block.isEmpty) r.GetPropertyBlock(_block);
                _block.SetColor("_BaseColor", r == _headSkin ? ShownHelmet : ShownColor);
                _block.SetColor("_LegColor", r == _headSkin ? ShownHelmet : ShownLegs);
                _block.SetColor("_BandColor", Armband is Color b ? new Color(b.r, b.g, b.b, 1f) : Color.clear);
                _block.SetColor("_GearColor", r == _bodySkin ? GearColor : Color.clear);
                r.SetPropertyBlock(_block, 0);
            }
        }

        static Mesh Cube()
        {
            if (_cube) return _cube;
            _cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            if (!_cube)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _cube = go.GetComponent<MeshFilter>().sharedMesh;
                Destroy(go);
            }
            return _cube;
        }

        static Material Lit(string name, Color color, float smoothness)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader) { name = name, enableInstancing = true };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            m.color = color;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            return m;
        }

        /// <summary>Matériaux créés à l'exécution quand le prefab n'en fournit pas (tests, prefab construit par code).</summary>
        static Material OutfitFallback() => _outfitFallback ? _outfitFallback : (_outfitFallback = Lit("Tenue (exécution)", Color.white, 0.15f));
        static Material GearFallback() => _gearFallback ? _gearFallback : (_gearFallback = Lit("Équipement (exécution)", new Color(0.11f, 0.11f, 0.10f), 0.3f));

        void OnDestroy()
        {
            if (_root) Destroy(_root.gameObject);
        }

#if UNITY_EDITOR
        /// <summary>Éditeur : remplit les maillages depuis <see cref="MeshDir"/> (ceux qui manquent restent vides : pavés).</summary>
        public void LoadMeshesFromAssets()
        {
            Mesh Load(string name) => UnityEditor.AssetDatabase.LoadAssetAtPath<Mesh>($"{MeshDir}/{name}.asset");
            Helmet = Load("Helmet");
            Head = Load("Head");
            Neck = Load("Neck");
            Torso = Load("Torso");
            Pelvis = Load("Pelvis");
            UpperArm = Load("UpperArm");
            Forearm = Load("Forearm");
            Thigh = Load("Thigh");
            Shin = Load("Shin");
            Boot = Load("Boot");
            Backpack = Load("Backpack");
            Fighters = new Fighter[2];
            for (int i = 0; i < 2; i++)
            {
                var n = i == 0 ? "Man" : "Woman";
                Fighters[i] = new Fighter
                {
                    Body = Load("Fighter" + n + "Body"), Head = Load("Fighter" + n + "Head"),
                    FarBody = Load("Fighter" + n + "BodyFar"), FarHead = Load("Fighter" + n + "HeadFar"),
                    Material = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/VRFPS/Materials/Fighter" + n + ".mat"),
                    HeadMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/VRFPS/Materials/Fighter" + n + "Head.mat"),
                };
            }
        }
#endif
    }
}
