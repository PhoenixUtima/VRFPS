using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Sights;
using VRFPS.Weapons;

namespace VRFPS.Player
{
    /// <summary>
    /// Sac d'inventaire (R4), visible chez son seul propriétaire. Une main vide gardée <see cref="HoldSeconds"/> derrière
    /// le bas du dos, gâchette latérale relâchée, l'ouvre devant soi (un anneau se remplit autour de la main) ; il suit le
    /// joueur jusqu'à ce qu'on le ferme : sa poignée attrapée, ou le même geste.
    /// Repère de la vue : celui de <see cref="BagLayout.BagPose"/> ; quadrillage sous <see cref="Grid"/> (origine au coin
    /// du haut à gauche, x = colonnes, −z = rangées).
    /// </summary>
    [DefaultExecutionOrder(112)]
    public class PlayerBag : NetworkBehaviour
    {
        /// <summary>Main à moins de 8 cm de la poignée : elle ferme le sac.</summary>
        public const float HandleReach = 0.08f;
        /// <summary>Anneau du geste : rayon (m).</summary>
        public const float RingRadius = 0.035f;

        /// <summary>Modèle du sac ouvert (fond, parois, rabat, poignée), posé dans le repère de la vue.</summary>
        public GameObject BagPrefab;
        /// <summary>Durée du geste (les tests la raccourcissent).</summary>
        public float HoldSeconds = BagGesture.HoldSeconds;

        public InventoryBag Contents { get; private set; } = new InventoryBag(GameMode.Real);

        PlayerAvatar _avatar;
        HolsterRig _holsters;
        PlayerLoadout _loadout;
        ChestRig _chest;
        ShellBandolier _shells;
        LooseRounds _rounds;
        RailMount _rail;
        CasingHands _casings;
        HandInteraction _hands;
        readonly BagGesture[] _gestures = { new BagGesture(), new BagGesture() };
        readonly LineRenderer[] _rings = new LineRenderer[2];
        Material _ringMaterial;
        Transform _view, _grid, _handle;

        public bool IsOpen => _view && _view.gameObject.activeSelf;
        public Transform View => IsOpen ? _view : null;
        public Transform Grid => IsOpen ? _grid : null;
        public Transform Handle => IsOpen ? _handle : null;

        /// <summary>Largeur et hauteur du quadrillage (m).</summary>
        public static Vector2 GridSize => new Vector2(InventoryBag.Columns, InventoryBag.Rows) * BagLayout.CellSize;

        public float RingProgress(HandSide hand) => _gestures[(int)hand].Progress;

        void Awake()
        {
            _avatar = GetComponent<PlayerAvatar>();
            _holsters = GetComponent<HolsterRig>();
            _loadout = GetComponent<PlayerLoadout>();
            _chest = GetComponent<ChestRig>();
            _shells = GetComponent<ShellBandolier>();
            _rounds = GetComponent<LooseRounds>();
            _rail = GetComponent<RailMount>();
            _casings = GetComponent<CasingHands>();
            _hands = GetComponent<HandInteraction>();
        }

        Quaternion BodyYaw() =>
            _holsters ? _holsters.BodyYaw : Quaternion.Euler(0f, HolsterLayout.HeadYaw(_avatar.Head.rotation), 0f);

        /// <summary>La main ne tient rien (arme, chargeur, cartouche, viseur, douille).</summary>
        public bool HandEmpty(HandSide hand) =>
            !(_loadout && _loadout.Grip.Value.Holds(hand)) && !(_chest && _chest.Carries(hand)) && !(_shells && _shells.Holds(hand))
            && !(_rounds && _rounds.Holds(hand)) && !(_rail && _rail.Busy(hand)) && !(_casings && _casings.Shown(hand));

        void Update()
        {
            if (!IsSpawned || !IsOwner || !_avatar || !_avatar.Head) return;
            var head = _avatar.Head.position;
            var yaw = BodyYaw();
            for (int i = 0; i < 2; i++)
            {
                var hand = (HandSide)i;
                var palm = _avatar.Hand(hand);
                bool eligible = palm && BagLayout.InZone(palm.position, head, yaw) && HandEmpty(hand)
                    && !(_hands && _hands.GripHeld(hand));
                if (_gestures[i].Tick(eligible, Time.deltaTime, HoldSeconds))
                {
                    if (IsOpen) Close(); else Open();
                    Haptics.Pulse(hand, 0.4f, 0.06f);
                }
                ShowRing(hand, palm, head);
            }
        }

        void LateUpdate()
        {
            if (!IsOpen || !_avatar.Head) return;
            var pose = BagLayout.BagPose(_avatar.Head.position, BodyYaw());
            _view.SetPositionAndRotation(pose.position, pose.rotation);
        }

        public void Open()
        {
            if (!IsOwner) return;
            EnsureView();
            _view.gameObject.SetActive(true);
            LateUpdate();
        }

        public void Close()
        {
            if (_view) _view.gameObject.SetActive(false);
        }

        /// <summary>Propriétaire : gâchette latérale sur la poignée du sac ouvert → il se ferme.</summary>
        public bool TryGrab(HandSide hand, Vector3 palm)
        {
            if (!IsOwner || !IsOpen) return false;
            if (Vector3.Distance(palm, _handle.position) > HandleReach) return false;
            Close();
            Haptics.Pulse(hand, 0.3f, 0.04f);
            return true;
        }

        /// <summary>Propriétaire : la main relâche au-dessus du sac (rangement : tâches suivantes).</summary>
        public bool Release(HandSide hand, Vector3 velocity) => false;

        void EnsureView()
        {
            if (_view) return;
            _view = new GameObject("InventoryBag").transform;
            if (BagPrefab)
            {
                var model = Instantiate(BagPrefab, _view, false);
                model.name = "Model";
                foreach (var c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);
            }
            var size = GridSize;
            _grid = new GameObject("Grid").transform;
            _grid.SetParent(_view, false);
            _grid.localPosition = new Vector3(-size.x * 0.5f, 0.004f, size.y * 0.5f);
            _handle = new GameObject("Handle").transform;
            _handle.SetParent(_view, false);
            _handle.localPosition = HandleLocal;
            _view.gameObject.SetActive(false);
        }

        /// <summary>Poignée : au-dessus du bord du haut du sac (loin du joueur).</summary>
        public static Vector3 HandleLocal => new Vector3(0f, 0.07f, GridSize.y * 0.5f + 0.045f);

        void ShowRing(HandSide hand, Transform palm, Vector3 head)
        {
            int i = (int)hand;
            float p = _gestures[i].Progress;
            if (p <= 0f || !palm)
            {
                if (_rings[i]) _rings[i].gameObject.SetActive(false);
                return;
            }
            var ring = Ring(i);
            ring.gameObject.SetActive(true);
            int n = Mathf.Max(2, Mathf.CeilToInt(p * 32f) + 1);
            ring.positionCount = n;
            var center = palm.position;
            var normal = (head - center).normalized;
            var right = Vector3.Cross(Vector3.up, normal);
            if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
            right.Normalize();
            var up = Vector3.Cross(normal, right);
            for (int k = 0; k < n; k++)
            {
                float a = p * Mathf.PI * 2f * k / (n - 1);
                ring.SetPosition(k, center + (up * Mathf.Cos(a) + right * Mathf.Sin(a)) * RingRadius);
            }
        }

        LineRenderer Ring(int i)
        {
            if (_rings[i]) return _rings[i];
            if (!_ringMaterial)
            {
                var shader = Shader.Find("VRFPS/Panel");
                _ringMaterial = shader ? new Material(shader) : null;
                if (_ringMaterial)
                {
                    _ringMaterial.SetColor("_Color", new Color(0.55f, 0.85f, 0.45f, 0.9f));
                    _ringMaterial.SetFloat("_Edge", 0f);
                    _ringMaterial.SetFloat("_EdgeGlow", 0f);
                }
            }
            var line = new GameObject("BagRing " + (HandSide)i).AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.startWidth = line.endWidth = 0.004f;
            line.sharedMaterial = _ringMaterial;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            _rings[i] = line;
            return line;
        }

        public override void OnNetworkDespawn()
        {
            if (_view) Destroy(_view.gameObject);
            foreach (var r in _rings) if (r) Destroy(r.gameObject);
            if (_ringMaterial) Destroy(_ringMaterial);
        }
    }
}
