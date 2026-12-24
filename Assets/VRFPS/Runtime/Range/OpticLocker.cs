using System;
using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Sights;
using VRFPS.Weapons;

namespace VRFPS.Range
{
    /// <summary>
    /// Casier de viseurs d'un poste (R3, objet local, pas réseau) : une case par viseur (point rouge à thermique),
    /// 2 colonnes sur 4 rangées, la dernière pour le silencieux (cases larges : les lunettes y tiennent couchées), ouvertes vers le tireur (côté −z local), une copie posée de profil dans chacune.
    /// Main libre fermée sur une case → ce viseur tenu (stock sans fin) ; viseur lâché devant la case de son type →
    /// rangé (il disparaît). Ailleurs, il tombe (<see cref="RailMount.Release"/>).
    /// </summary>
    public class OpticLocker : MonoBehaviour
    {
        public static readonly List<OpticLocker> All = new List<OpticLocker>();

        public const int Columns = 2;
        public const int Rows = 4;
        /// <summary>Largeur d'une case.</summary>
        public const float SlotSpacing = 0.55f;
        /// <summary>Hauteur du fond des cases du bas (dessus du meuble).</summary>
        public const float LowerShelf = 0.80f;
        /// <summary>Hauteur d'une case (plus que <see cref="RackRules.ReturnReach"/> : une seule case de ce type à portée).</summary>
        public const float RowHeight = 0.26f;
        public const float Width = Columns * SlotSpacing + 0.04f;
        public const float Depth = 0.3f;

        /// <summary>Point de pose de chaque viseur (sa base), indice = <c>(int)optic - 1</c>.</summary>
        public Transform[] Slots = new Transform[0];

        OpticView[] _copies;
        OpticMount _local;
        float _nextSearch;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public static int SlotCount => Enum.GetValues(typeof(Optic)).Length - 1;

        /// <summary>Cases standards, de haut en bas : point rouge et holo ; lunettes ×4 et ×8 ; vision nocturne et thermique ; silencieux.</summary>
        public void CreateSlots()
        {
            Slots = new Transform[SlotCount];
            for (int i = 0; i < Slots.Length; i++)
            {
                int col = i % Columns, row = i / Columns;
                var s = new GameObject($"Slot {(Optic)(i + 1)}").transform;
                s.SetParent(transform, false);
                s.localPosition = new Vector3((col - (Columns - 1) * 0.5f) * SlotSpacing, LowerShelf + (Rows - 1 - row) * RowHeight + 0.01f, 0f);
                s.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.up); // de profil vers le tireur
                Slots[i] = s;
            }
        }

        /// <summary>Casier nu (cases, sans maillage) pour les tests.</summary>
        public static OpticLocker CreateForTests(Vector3 position, Quaternion rotation)
        {
            var go = new GameObject("OpticLocker");
            go.transform.SetPositionAndRotation(position, rotation);
            var l = go.AddComponent<OpticLocker>();
            l.CreateSlots();
            return l;
        }

        Transform SlotOf(Optic optic)
        {
            int i = (int)optic - 1;
            return i >= 0 && i < Slots.Length ? Slots[i] : null;
        }

        /// <summary>Viseur de la case la plus proche de la paume, à moins de <paramref name="reach"/>.</summary>
        public Optic? SlotAt(Vector3 palm, float reach)
        {
            Optic? best = null;
            float bestD = reach;
            for (int i = 0; i < Slots.Length; i++)
            {
                if (!Slots[i]) continue;
                float d = Vector3.Distance(Slots[i].position, palm);
                if (d <= bestD) { bestD = d; best = (Optic)(i + 1); }
            }
            return best;
        }

        /// <summary>Paume à moins de <paramref name="reach"/> de la case de ce viseur.</summary>
        public bool Near(Vector3 palm, Optic optic, float reach)
        {
            var s = SlotOf(optic);
            return s && Vector3.Distance(s.position, palm) <= reach;
        }

        public static Optic? AnySlotAt(Vector3 palm, float reach)
        {
            foreach (var l in All) if (l && l.SlotAt(palm, reach) is Optic o) return o;
            return null;
        }

        public static bool AnyNear(Vector3 palm, Optic optic, float reach)
        {
            foreach (var l in All) if (l && l.Near(palm, optic, reach)) return true;
            return false;
        }

        /// <summary>Copie exposée de ce viseur (null avant la première construction).</summary>
        public OpticView CopyOf(Optic optic) => _copies != null && (int)optic - 1 is int i && i >= 0 && i < _copies.Length ? _copies[i] : null;

        void Update()
        {
            if (_copies != null) return;
            if ((!_local || !_local.IsSpawned) && Time.unscaledTime >= _nextSearch)
            {
                _nextSearch = Time.unscaledTime + 0.5f;
                _local = null;
                foreach (var m in FindObjectsByType<OpticMount>(FindObjectsSortMode.None))
                    if (m.IsSpawned && m.IsOwner) { _local = m; break; }
            }
            if (_local) BuildCopies(_local.Prefabs);
        }

        /// <summary>Pose une copie inerte de chaque viseur dans sa case.</summary>
        public void BuildCopies(OpticView[] prefabs)
        {
            if (_copies != null)
                foreach (var c in _copies) if (c) { if (Application.isPlaying) Destroy(c.gameObject); else DestroyImmediate(c.gameObject); }
            _copies = new OpticView[Slots.Length];
            for (int i = 0; i < Slots.Length; i++)
            {
                var prefab = prefabs != null && i + 1 < prefabs.Length ? prefabs[i + 1] : null;
                if (!prefab || !Slots[i]) continue;
                var copy = WeaponDisplay.BuildOpticCopy(prefab, Slots[i]);
                copy.name = $"Copy {(Optic)(i + 1)}";
                var b = WeaponDisplay.LocalBounds(copy.transform, Slots[i]); // centrée dans sa case, posée sur sa base
                copy.transform.localPosition = new Vector3(-b.center.x, Mathf.Max(0f, -b.min.y - 0.006f), -b.center.z);
                _copies[i] = copy;
            }
        }
    }
}
