using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Net;
using VRFPS.UI;

namespace VRFPS.Combat
{
    /// <summary>
    /// Lieux signalés par son camp, chez ce joueur : « ICI » et la distance, vus à travers les murs quelques secondes, et un repère sur la
    /// boussole. Un lieu, jamais quelqu'un : le repère ne suit personne.
    /// </summary>
    [DefaultExecutionOrder(330)]
    public sealed class PlaceMarks : MonoBehaviour
    {
        /// <summary>Durée d'un repère, temps entre deux du même joueur (s), et distance au plus (m).</summary>
        public const float Seconds = 7f, Every = 0.8f, Farthest = 300f;
        const float Degrees = 1.3f, Fade = 0.6f;
        static readonly Color Tint = new Color(1f, 0.93f, 0.7f);

        sealed class Mark { public ulong By; public Vector3 At; public float Until; public TextMeshPro Label; public int Meters = -1; }

        readonly List<Mark> _marks = new List<Mark>();
        readonly List<Vector3> _places = new List<Vector3>();
        /// <summary>Lieux montrés en ce moment (boussole).</summary>
        public IReadOnlyList<Vector3> Places => _places;
        Camera _eye;

        public static void Attach(PlayerAvatar avatar) => avatar.gameObject.AddComponent<PlaceMarks>();

        void OnDestroy()
        {
            foreach (var m in _marks) if (m.Label) Destroy(m.Label.gameObject);
        }

        /// <summary>Un seul repère par joueur : le nouveau remplace l'ancien.</summary>
        public void Show(ulong by, Vector3 at, bool quiet = false)
        {
            var mark = _marks.Find(m => m.By == by);
            if (mark == null) _marks.Add(mark = new Mark { By = by, Label = Make() });
            mark.At = at;
            mark.Until = Time.time + Seconds;
            mark.Meters = -1;
            List();
            if (!quiet) Sfx.Play2D(SoundId.MenuHover);
        }

        void List()
        {
            _places.Clear();
            foreach (var m in _marks) _places.Add(m.At);
        }

        TextMeshPro Make()
        {
            var t = new GameObject("Lieu signalé").AddComponent<TextMeshPro>();
            var hud = GetComponent<AimHud>();
            if (hud && hud.OverlayMaterial) t.fontSharedMaterial = hud.OverlayMaterial;
            t.alignment = TextAlignmentOptions.Bottom;
            t.rectTransform.pivot = new Vector2(0.5f, 0f);
            t.rectTransform.sizeDelta = new Vector2(12f, 2f);
            t.fontSize = 10f;
            t.fontStyle = FontStyles.Bold;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            MatchHud.Outline(t);
            return t;
        }

        void LateUpdate()
        {
            if (_marks.Count == 0) return;
            for (int i = _marks.Count - 1; i >= 0; i--)
            {
                if (Time.time < _marks[i].Until) continue;
                if (_marks[i].Label) Destroy(_marks[i].Label.gameObject);
                _marks.RemoveAt(i);
                List();
            }
            if (!_eye) _eye = Camera.main;
            if (!_eye) return;
            float zoom = _eye.stereoEnabled ? 1f : Mathf.Min(1f, _eye.fieldOfView / 60f); // la lunette ne le grossit pas
            foreach (var m in _marks)
            {
                var at = m.At + Vector3.up * 0.25f;
                var to = at - _eye.transform.position;
                float far = Mathf.Max(0.5f, to.magnitude);
                m.Label.transform.SetPositionAndRotation(at, Quaternion.LookRotation(to.sqrMagnitude > 1e-4f ? to : Vector3.forward));
                m.Label.transform.localScale = Vector3.one * (far * Mathf.Tan(Degrees * Mathf.Deg2Rad) * zoom);
                m.Label.color = new Color(Tint.r, Tint.g, Tint.b, Mathf.Clamp01((m.Until - Time.time) / Fade));
                int meters = Mathf.RoundToInt(far);
                if (meters == m.Meters) continue;
                m.Meters = meters;
                m.Label.SetText("ICI\n<size=70%>{0} m</size>", meters);
            }
        }
    }
}
