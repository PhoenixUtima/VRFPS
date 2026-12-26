using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Sights;
using VRFPS.Urban;

namespace VRFPS.Weapons
{
    /// <summary>Ce qu'une main tient pour barricader.</summary>
    public enum BoardTool : byte { None, Plank, Hammer }

    /// <summary>
    /// Planches et marteau d'un joueur, à la ceinture, vus de tous : planches derrière, marteau devant. Une planche approchée d'une ouverture s'y
    /// cale ; un vrai coup de marteau la cloue. L'hôte compte les planches (<see cref="Barricades"/>).
    /// </summary>
    [DefaultExecutionOrder(112)]
    public class PlayerBoards : NetworkBehaviour
    {
        readonly NetworkVariable<byte> _stock = new NetworkVariable<byte>();
        /// <summary>Dans chaque main (2 bits par main) : <see cref="BoardTool"/>.</summary>
        readonly NetworkVariable<byte> _hands = new NetworkVariable<byte>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        /// <summary>Tête du marteau dans le repère de prise.</summary>
        static readonly Vector3 HeadAt = new Vector3(0f, 0.2f, 0.03f);

        PlayerAvatar _avatar;
        PlayerLoadout _loadout;
        HolsterRig _holsters;
        ChestRig _chest;
        ShellBandolier _shells;
        LooseRounds _rounds;
        RailMount _rail;
        PlayerGrenades _grenades;
        PlayerCare _care;
        PlayerHealth _health;

        readonly Vector3[] _was = new Vector3[2];
        readonly bool[] _ready = { true, true };
        float _nextBlow, _spentAt;
        int _spent;
        Transform _belt, _bundle;
        readonly Transform[] _held = new Transform[4];
        static Mesh s_hammer;
        static Material[] s_hammerPaint;

        void Awake()
        {
            _avatar = GetComponent<PlayerAvatar>();
            _loadout = GetComponent<PlayerLoadout>();
            _holsters = GetComponent<HolsterRig>();
            _chest = GetComponent<ChestRig>();
            _shells = GetComponent<ShellBandolier>();
            _rounds = GetComponent<LooseRounds>();
            _rail = GetComponent<RailMount>();
            _grenades = GetComponent<PlayerGrenades>();
            _care = GetComponent<PlayerCare>();
            _health = GetComponent<PlayerHealth>();
            if (TryGetComponent<HandInteraction>(out var touch)) touch.Register(GrabOrder.Boards, HandGrab.Of(TryTake, (h, _) => Release(h)));
        }

        public override void OnNetworkSpawn() => _stock.OnValueChanged += Counted;
        public override void OnNetworkDespawn() => _stock.OnValueChanged -= Counted;
        void Counted(byte before, byte now) { if (now < before && _spent > 0) _spent--; }

        // ---------- État ----------

        /// <summary>Il y a des ouvertures à barricader ici.</summary>
        static bool Useful => City.Playing && !City.InLobby && Barricades.Current;

        public BoardTool InHand(HandSide hand) => (BoardTool)(_hands.Value >> ((int)hand * 2) & 3);
        public bool Holds(HandSide hand) => InHand(hand) != BoardTool.None;

        /// <summary>Planches encore à la ceinture.</summary>
        public int Left
        {
            get
            {
                int n = _stock.Value - _spent;
                foreach (var h in BothHands.Sides) if (InHand(h) == BoardTool.Plank) n--;
                return Mathf.Max(0, n);
            }
        }

        bool HammerFree => InHand(HandSide.Left) != BoardTool.Hammer && InHand(HandSide.Right) != BoardTool.Hammer;

        Pose Body => _holsters ? _holsters.Anchors.Chest : new Pose(_avatar.Head.position, Quaternion.Euler(0f, HolsterLayout.HeadYaw(_avatar.Head.rotation), 0f));

        /// <summary>Où il est porté (monde).</summary>
        public Pose Place(BoardTool tool)
        {
            var body = Body;
            var at = tool == BoardTool.Hammer ? BoardRules.HammerAt : BoardRules.PlanksAt;
            if (_holsters && _holsters.LeftHanded) at.x = -at.x;
            return new Pose(body.position + body.rotation * at, body.rotation);
        }

        // ---------- Mains (propriétaire) ----------

        bool Free(HandSide h) => !Holds(h) && _loadout.HandFree(h) && !(_chest && _chest.Carries(h)) && !(_shells && _shells.Holds(h)) && !(_rounds && _rounds.Holds(h))
            && !(_rail && _rail.Busy(h)) && !(_grenades && _grenades.Holds(h)) && !(_care && _care.Holds(h));

        /// <summary>Met ceci dans cette main, ou la vide. Faux : elle est prise, ou il n'y en a plus.</summary>
        public bool Hold(HandSide hand, BoardTool tool)
        {
            if (!IsOwner || !IsSpawned) return false;
            if (tool != BoardTool.None && (!Free(hand) || (_health && _health.Out) || (tool == BoardTool.Plank ? Left <= 0 : !HammerFree))) return false;
            int shift = (int)hand * 2;
            _hands.Value = (byte)(_hands.Value & ~(3 << shift) | (int)tool << shift);
            _ready[(int)hand] = false; // un marteau qu'on vient de prendre ne frappe pas
            return true;
        }

        public bool TryTake(HandSide hand, Vector3 palm)
        {
            if (!Useful) return false;
            foreach (var tool in new[] { BoardTool.Hammer, BoardTool.Plank })
            {
                if (Vector3.Distance(palm, Place(tool).position) > (tool == BoardTool.Hammer ? BoardRules.HammerReach : BoardRules.PlankReach) || !Hold(hand, tool)) continue;
                Haptics.Pulse(hand, 0.35f, 0.04f);
                ManeuverSounds.Play(this, SoundId.WeaponGrab, palm, 0.4f);
                return true;
            }
            return false;
        }

        public bool Release(HandSide hand) => IsOwner && Holds(hand) && Hold(hand, BoardTool.None);

        /// <summary>La planche tenue par cette main se cale ici.</summary>
        public void Put(HandSide hand, int index, int slot)
        {
            if (InHand(hand) != BoardTool.Plank) return;
            Hold(hand, BoardTool.None);
            _spent++;
            _spentAt = Time.time;
            Barricades.Put(index, slot);
        }

        void Update()
        {
            if (!IsSpawned || !IsOwner) return;
            if (_spent > 0 && Time.time - _spentAt > 2f) _spent = 0; // refusé par l'hôte
            foreach (var h in BothHands.Sides)
            {
                int i = (int)h;
                var tool = InHand(h);
                if (tool == BoardTool.None) continue;
                if ((_health && _health.Out) || !Useful) { Hold(h, BoardTool.None); continue; }
                if (VRFPS.UI.HudEye.Centered) continue; // à l'écran, le geste s'en charge
                var frame = _avatar.GripFrame(h);
                if (tool == BoardTool.Plank)
                {
                    if (!Barricades.FreeSlot(frame.position, out int index, out int slot)) continue;
                    Put(h, index, slot);
                    Haptics.Pulse(h, 0.6f, 0.06f);
                    continue;
                }
                var head = frame.position + frame.rotation * HeadAt;
                float speed = Time.deltaTime > 0f ? (head - _was[i]).magnitude / Time.deltaTime : 0f;
                _was[i] = head;
                bool on = Barricades.Touched(head, BoardRules.StrikeReach, out int board, out int which);
                if (!on) { _ready[i] = true; continue; }
                if (!_ready[i] || speed < BoardRules.StrikeSpeed || Time.time < _nextBlow) continue;
                _ready[i] = false; // reculer avant de frapper encore
                _nextBlow = Time.time + BoardRules.StrikeEvery;
                Barricades.Strike(board, which);
                Haptics.Pulse(h, 0.9f, 0.05f);
            }
        }

        // ---------- Hôte ----------

        public void ServerStartKit() => _stock.Value = 0;
        public bool HasRoom => _stock.Value < BoardRules.Most;

        public bool ServerGive(int count)
        {
            if (!HasRoom) return false;
            _stock.Value = (byte)Mathf.Min(BoardRules.Most, _stock.Value + count);
            return true;
        }

        public bool ServerSpend()
        {
            if (_stock.Value == 0) return false;
            _stock.Value--;
            return true;
        }

        // ---------- Affichage ----------

        void LateUpdate()
        {
            if (!IsSpawned || !_avatar.Head) return;
            bool body = Useful && !(_health && _health.Out);
            var belt = Place(BoardTool.Hammer);
            // Pendu tête en haut, contre le ventre.
            Show(ref _belt, true, body && HammerFree, belt.position - belt.rotation * new Vector3(0f, 0.12f, 0f), belt.rotation * Quaternion.Euler(0f, 90f, 0f), Vector3.one);
            var back = Place(BoardTool.Plank);
            Show(ref _bundle, false, body && Left > 0, back.position, back.rotation, new Vector3(0.36f, 0.7f, 0.9f * Mathf.Max(1, Left)));
            foreach (var h in BothHands.Sides)
            {
                var frame = _avatar.GripFrame(h);
                var tool = InHand(h);
                Show(ref _held[(int)h], true, body && tool == BoardTool.Hammer, frame.position, frame.rotation, Vector3.one);
                Show(ref _held[2 + (int)h], false, body && tool == BoardTool.Plank, frame.position, frame.rotation * Quaternion.Euler(0f, h == HandSide.Left ? -20f : 20f, 0f), Vector3.one);
            }
        }

        void Show(ref Transform model, bool hammer, bool on, Vector3 at, Quaternion turn, Vector3 size)
        {
            if (!on) { if (model && model.gameObject.activeSelf) model.gameObject.SetActive(false); return; }
            if (!model)
            {
                Material[] paint;
                Mesh mesh;
                if (hammer) { if (!s_hammer || s_hammerPaint == null || !s_hammerPaint[0]) Hammer(); (mesh, paint) = (s_hammer, s_hammerPaint); }
                else mesh = Barricades.Current.Plank(1.38f, out paint);
                model = new GameObject(hammer ? "Marteau" : "Planche").transform;
                model.SetParent(transform, false);
                model.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                model.gameObject.AddComponent<MeshRenderer>().sharedMaterials = paint;
            }
            if (!model.gameObject.activeSelf) model.gameObject.SetActive(true);
            model.SetPositionAndRotation(at, turn);
            model.localScale = size;
        }

        /// <summary>Marteau de charpentier : manche, tête ronde devant, panne fendue derrière.</summary>
        static void Hammer()
        {
            if (VRFPS.Fx.HeldModels.Find("Marteau", out s_hammer, out s_hammerPaint)) return;
            var mats = new List<CityMat>();
            s_hammer = CityMesher.Bake("Marteau", new List<CityPiece>
            {
                new CityPiece(CityMat.PaintRed, new Vector3(0f, -0.02f, 0f), new Vector3(0.026f, 0.13f, 0.034f), solid: false),
                new CityPiece(CityMat.Wood, new Vector3(0f, 0.115f, 0f), new Vector3(0.02f, 0.15f, 0.026f), solid: false),
                new CityPiece(CityMat.Zinc, new Vector3(0f, 0.2f, 0f), new Vector3(0.026f, 0.034f, 0.036f), solid: false),
                new CityPiece(CityMat.Zinc, new Vector3(0f, 0.2f, 0.032f), new Vector3(0.024f, 0.024f, 0.03f), solid: false, shape: CityShape.Wheel),
                new CityPiece(CityMat.Zinc, new Vector3(0f, 0.2f, 0.052f), new Vector3(0.032f, 0.032f, 0.012f), solid: false, shape: CityShape.Wheel),
                new CityPiece(CityMat.Zinc, new Vector3(-0.008f, 0.196f, -0.045f), new Vector3(0.009f, 0.014f, 0.06f), new Vector3(-16f, 0f, 0f), solid: false),
                new CityPiece(CityMat.Zinc, new Vector3(0.008f, 0.196f, -0.045f), new Vector3(0.009f, 0.014f, 0.06f), new Vector3(-16f, 0f, 0f), solid: false),
            }, mats);
            var all = Barricades.Current.GetComponent<City>().Materials;
            s_hammerPaint = mats.ConvertAll(m => all[(int)m]).ToArray();
        }
    }
}
