using System;
using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Sights;
using VRFPS.Weapons;

namespace VRFPS.Range
{
    /// <summary>
    /// Casier du coin équipement (R3, objet local, pas réseau) : un pour les viseurs, un pour les accessoires (silencieux, lampe, laser). Une case par
    /// objet, ouverte vers le tireur (côté −z local), une copie posée de profil dans chacune.
    /// Main libre fermée sur une case → cet objet tenu (stock sans fin) ; lâché devant la case de son type →
    /// rangé (il disparaît). Ailleurs, il tombe (<see cref="RailMount.Release"/>).
    /// </summary>
    public class OpticLocker : MonoBehaviour
    {
        public static readonly List<OpticLocker> All = new List<OpticLocker>();

        public static readonly Optic[] Sights = { Optic.RedDot, Optic.Holo, Optic.Scope4x, Optic.Scope8x, Optic.NightVision, Optic.Thermal };
        public static readonly Optic[] Accessories = { Optic.Suppressor, Optic.Flashlight, Optic.Laser };

        /// <summary>Ce que le casier contient, de gauche à droite et de haut en bas, et sur combien de colonnes.</summary>
        public Optic[] Holds = Sights;
        public int Columns = 2;
        public int Rows => (Holds.Length + Columns - 1) / Columns;
        /// <summary>Largeur d'une case.</summary>
        public const float SlotSpacing = 0.55f;
        /// <summary>Hauteur du fond des cases du bas (dessus du meuble).</summary>
        public const float LowerShelf = 0.80f;
        /// <summary>Hauteur d'une case (plus que <see cref="RackRules.ReturnReach"/> : une seule case de ce type à portée).</summary>
        public const float RowHeight = 0.26f;
        public float Width => Columns * SlotSpacing + 0.04f;
        public const float Depth = 0.3f;

        /// <summary>Point de pose de chaque viseur (sa base), dans l'ordre de <see cref="Holds"/>.</summary>
        public Transform[] Slots = new Transform[0];

        OpticView[] _copies;
        OpticMount _local;
        float _nextSearch;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        /// <summary>Une case par objet de <see cref="Holds"/>.</summary>
        public void CreateSlots()
        {
            Slots = new Transform[Holds.Length];
            for (int i = 0; i < Slots.Length; i++)
            {
                int col = i % Columns, row = i / Columns;
                var s = new GameObject($"Slot {Holds[i]}").transform;
                s.SetParent(transform, false);
                s.localPosition = new Vector3((col - (Columns - 1) * 0.5f) * SlotSpacing, LowerShelf + (Rows - 1 - row) * RowHeight + 0.01f, 0f);
                s.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.up); // de profil vers le tireur
                Slots[i] = s;
            }
        }

        /// <summary>Casier nu (cases, sans maillage) pour les tests : tous les viseurs et accessoires, dans l'ordre du catalogue.</summary>
        public static OpticLocker CreateForTests(Vector3 position, Quaternion rotation)
        {
            var go = new GameObject("OpticLocker");
            go.transform.SetPositionAndRotation(position, rotation);
            var l = go.AddComponent<OpticLocker>();
            l.Holds = new Optic[Enum.GetValues(typeof(Optic)).Length - 1];
            for (int i = 0; i < l.Holds.Length; i++) l.Holds[i] = (Optic)(i + 1);
            l.CreateSlots();
            return l;
        }

        Transform SlotOf(Optic optic)
        {
            int i = Array.IndexOf(Holds, optic);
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
                if (d <= bestD) { bestD = d; best = Holds[i]; }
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
        public OpticView CopyOf(Optic optic) => _copies != null && Array.IndexOf(Holds, optic) is int i && i >= 0 && i < _copies.Length ? _copies[i] : null;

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
                var prefab = prefabs != null && (int)Holds[i] < prefabs.Length ? prefabs[(int)Holds[i]] : null;
                if (!prefab || !Slots[i]) continue;
                var copy = WeaponDisplay.BuildOpticCopy(prefab, Slots[i]);
                copy.name = $"Copy {Holds[i]}";
                var b = WeaponDisplay.LocalBounds(copy.transform, Slots[i]); // centrée dans sa case, posée sur sa base
                copy.transform.localPosition = new Vector3(-b.center.x, Mathf.Max(0f, -b.min.y - 0.006f), -b.center.z);
                _copies[i] = copy;
            }
        }
    }
}
