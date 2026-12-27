using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.UI
{
    /// <summary>
    /// Devant la télévision, la pièce s'éteint : il ne reste que la lumière de l'écran, sur le mur, le meuble et ce qui est autour. Tout revient
    /// quand on s'en va.
    /// </summary>
    public sealed class ScreenGlow : MonoBehaviour
    {
        /// <summary>Ce qui reste des autres lumières, et le temps du fondu (s).</summary>
        const float Left = 0.05f, Seconds = 0.7f, Power = 0.62f;
        static readonly Color Menu = new Color(0.50f, 0.57f, 1f), Film = new Color(0.72f, 0.86f, 0.80f);

        static readonly int DimId = Shader.PropertyToID("_HideoutDim");

        /// <summary>Le joueur est devant ; un film passe.</summary>
        public bool On, Playing;
        /// <summary>Avancement, 0 : la pièce est normale, 1 : seul l'écran éclaire.</summary>
        public float Amount { get; private set; }

        readonly List<(Light lamp, float full)> _others = new List<(Light, float)>();
        Light _glow;
        Color _color = Menu;

        public static ScreenGlow Before(Transform screen, Vector3 middle)
        {
            var g = new GameObject("Lueur de l'écran").AddComponent<ScreenGlow>();
            g.transform.SetPositionAndRotation(screen.TransformPoint(middle) - screen.forward * 0.42f, screen.rotation);
            g.transform.SetParent(screen, true);
            g._glow = g.gameObject.AddComponent<Light>();
            g._glow.type = LightType.Point;
            g._glow.range = 3.2f;
            g._glow.shadows = LightShadows.None;
            g._glow.enabled = false;
            return g;
        }

        void Update()
        {
            float to = On ? 1f : 0f;
            if (Amount != to)
            {
                if (Amount == 0f) Gather();
                Amount = Mathf.MoveTowards(Amount, to, Time.unscaledDeltaTime / Seconds);
                Set(Mathf.Lerp(1f, Left, Mathf.SmoothStep(0f, 1f, Amount)));
            }
            _glow.enabled = Amount > 0f;
            if (Amount <= 0f) return;
            _color = Color.Lerp(_color, Playing ? Film : Menu, Time.unscaledDeltaTime * 4f);
            _glow.color = _color;
            _glow.intensity = Power * Amount * (1f + (Playing ? 0.16f : 0.05f) * (Mathf.PerlinNoise(Time.unscaledTime * (Playing ? 5f : 9f), 2f) - 0.5f)); // un tube n'est jamais tout à fait stable
        }

        /// <summary>Les lampes sans <see cref="LampFlicker"/> ; le jour est réglé par <see cref="MenuOutside"/>.</summary>
        void Gather()
        {
            _others.Clear();
            var outside = FindAnyObjectByType<MenuOutside>();
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l != _glow && !l.GetComponent<LampFlicker>() && !(outside && l == outside.Sun)) _others.Add((l, l.intensity));
        }

        void Set(float room)
        {
            LampFlicker.Room = room;
            Shader.SetGlobalFloat(DimId, (1f - room) * 0.95f); // le ciel par la brèche
            foreach (var (lamp, full) in _others) if (lamp) lamp.intensity = full * room;
        }

        void OnDestroy() => Set(1f);
    }
}
