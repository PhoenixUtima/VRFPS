using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Weapons
{
    /// <summary>
    /// Volet de la fenêtre d'éjection (famille du fusil d'assaut) : fermé tant qu'on n'a ni tiré ni tiré la culasse, puis ouvert d'un coup sec, et il
    /// le reste. Une autre arme prise dans la même vue le retrouve comme il était. Ne coûte rien au repos.
    /// </summary>
    public sealed class PortCover : MonoBehaviour
    {
        /// <summary>Ouvert, il pend dehors sans toucher la carcasse (degrés autour de son axe).</summary>
        public const float OpenDegrees = -170f;
        const float Seconds = 0.06f;

        public Transform Moving;

        ItemId _item;
        bool _known, _open;
        float _at;

        public bool Open => _open;

        /// <summary>Volet de cet exemplaire. Il ne se referme jamais seul : le même exemplaire ouvert le reste.</summary>
        public void Show(ItemId item, bool open)
        {
            if (!_known || item != _item)
            {
                (_known, _item, _open, _at) = (true, item, open, open ? 1f : 0f);
                enabled = false;
                Place(_at);
                return;
            }
            if (!open || _open) return;
            _open = true;
            enabled = true;
        }

        void Awake() { if (!_known) enabled = false; }

        void Update()
        {
            _at = Mathf.Min(1f, _at + Time.deltaTime / Seconds);
            Place(_at * _at); // le ressort l'emporte de plus en plus vite
            if (_at >= 1f) enabled = false;
        }

        public void Place(float open) { if (Moving) Moving.localRotation = Quaternion.Euler(0f, 0f, OpenDegrees * open); }
    }
}
