using System.Collections;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Urban;
using VRFPS.Weapons;

namespace VRFPS.Desktop
{
    /// <summary>
    /// Barricader à l'écran : touche tenue devant une ouverture, les mêmes gestes qu'au casque, dans le même temps (3 s par planche). L'arme est
    /// rangée le temps du travail, et reprise ensuite.
    /// </summary>
    public partial class DesktopPlayer
    {
        PlayerBoards _boards;
        /// <summary>Touche tenue devant une ouverture.</summary>
        public bool Nailing;
        bool _nailing;
        float _facingAt;
        int _facing = -1;

        public int PlanksLeft => Ready && _boards ? _boards.Left : 0;

        /// <summary>Une planche à poser ou à reclouer ici.</summary>
        public bool CanNail => Ready && _boards && !_frozen && !CanRaise && (!Busy || _nailing) && Work(out _, out _, out _);

        bool Work(out int index, out int slot, out bool place)
        {
            if (Time.time >= _facingAt)
            {
                _facingAt = Time.time + 0.15f;
                _facing = Barricades.Facing(Eye.position, Eye.rotation * Vector3.forward, _rigRoot.position.y);
            }
            index = _facing;
            slot = -1;
            place = false;
            if (index < 0) return false;
            int stock = _boards.Left;
            foreach (var h in Hands) if (_boards.InHand(h) == BoardTool.Plank) stock++;
            return (slot = BoardRules.Next(Barricades.At(index), stock, out place)) >= 0;
        }

        void StepNail()
        {
            if (!_boards) return;
            if (!Busy && _nailing) { _nailing = false; Empty(); } // geste interrompu
            if (Nailing && !CanNail) Nailing = false;
            if (Nailing && !_nailing && !Busy) Begin(Nail());
        }

        void Empty() { foreach (var h in Hands) if (_boards.Holds(h)) _boards.Hold(h, BoardTool.None); }

        /// <summary>Vers ce point, pas plus loin que le bras.</summary>
        Pose Toward(HandSide h, Vector3 point)
        {
            var eye = Eye;
            var from = eye.position + Vector3.down * 0.2f;
            return HandForFrame(h, new Pose(from + Vector3.ClampMagnitude(point - from, 0.72f), Quaternion.Euler(0f, eye.rotation.eulerAngles.y, 0f)));
        }

        IEnumerator Nail()
        {
            _nailing = true;
            WeaponLocation? back = null;
            if (MainItem.HasValue)
            {
                back = FreeHolster(_view.Id);
                yield return Stow();
                if (MainItem.HasValue) { _nailing = false; yield break; } // aucun étui libre : c'est dit
            }
            HandSide strong = GunHand, weak = FreeHand;
            if (HoldsAnything(strong) || HoldsAnything(weak)) { Say("Mains prises"); _nailing = false; yield break; }
            while (Nailing && !_frozen && Work(out int index, out int slot, out bool place))
            {
                var at = Barricades.Place(index, slot, out var size);
                // Chaque main de son côté : les bras ne se croisent pas devant les yeux.
                float mine = Mathf.Sign(Vector3.Dot(at.rotation * Vector3.right, Eye.rotation * Vector3.right)) * (strong == HandSide.Right ? 1f : -1f) * size.x;
                var held = at.position - at.rotation * new Vector3(mine * 0.3f, 0f, 0f);
                if (place)
                {
                    yield return MoveHand(weak, () => OnBody(_boards.Place(BoardTool.Plank).position), 0.2f);
                    if (!_boards.Hold(weak, BoardTool.Plank)) break;
                    yield return MoveHand(weak, () => Toward(weak, held), 0.35f);
                    if (!Nailing || _boards.InHand(weak) != BoardTool.Plank) break;
                    _boards.Put(weak, index, slot);
                    yield return Until(() => Barricades.At(index)[slot] > 0, 0.6f);
                    if (Barricades.At(index)[slot] == 0) break;
                }
                if (_boards.InHand(strong) != BoardTool.Hammer)
                {
                    yield return MoveHand(strong, () => OnBody(_boards.Place(BoardTool.Hammer).position), 0.2f);
                    if (!_boards.Hold(strong, BoardTool.Hammer)) break;
                }
                for (int blow = 0; blow < 5 && Nailing && !_frozen && BoardRules.BlowsLeft(Barricades.At(index)[slot]) is int left && left > 0; blow++)
                {
                    // Deux coups au milieu, deux au bout.
                    var nail = at.position + at.rotation * new Vector3(mine * (left > 2 ? 0.08f : 0.34f), -0.2f, 0f);
                    yield return MoveHand(strong, () => { var p = Toward(strong, nail); p.position -= Eye.rotation * Vector3.forward * 0.2f; p.rotation *= Quaternion.Euler(-35f, 0f, 0f); return p; }, 0.3f);
                    yield return MoveHand(strong, () => Toward(strong, nail), 0.09f);
                    byte before = Barricades.At(index)[slot];
                    Barricades.Strike(index, slot);
                    yield return Until(() => Barricades.At(index)[slot] != before, 0.4f);
                }
            }
            Empty();
            foreach (var h in Hands) Rest(h, 0.2f);
            _nailing = false;
            if (back is WeaponLocation l && !MainItem.HasValue && _loadout.Inventory.At(l).HasValue) yield return DrawOrStow(l);
        }
    }
}
