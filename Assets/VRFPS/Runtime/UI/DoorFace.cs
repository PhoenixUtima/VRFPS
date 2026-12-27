using UnityEngine;
using VRFPS.Core;

namespace VRFPS.UI
{
    /// <summary>Écriteau de la porte (« Quitter ») : mots au pochoir ; celui qu'on vise s'éclaire comme sous une lampe.</summary>
    public class DoorFace : MonoBehaviour
    {
        const float Rest = 0.62f, Lit = 1.55f;
        const float Depth = 0.022f;
        public Material Letters, Light;

        static readonly int s_color = Shader.PropertyToID("_BaseColor");
        readonly PartMesh[] _words = new PartMesh[3];
        MaterialPropertyBlock _tint;
        GlowMesh _glow;
        float _leave, _stay;
        StartAction _aimed;

        void OnDestroy()
        {
            _glow?.Destroy();
            foreach (var w in _words) w?.Destroy();
        }

        /// <summary>Les trois morceaux de la planche de tools/menu_porte.py (2048 × 1024, deux pixels pour un de la maquette).</summary>
        public void Build()
        {
            if (_glow != null) return;
            _glow = new GlowMesh(transform, Light);
            void Word(int i, string name, float y, float left, float top, float wide, float high)
            {
                _words[i] = new PartMesh(name, transform, Letters, false);
                Vector3 at = TerminalPage.Point(788f, y);
                at.z = Depth;
                _words[i].Add(new Vector2(wide, high) * 0.5f * TerminalPage.Pixel, new Rect(left / 2048f, 1f - (top + high) / 1024f, wide / 2048f, high / 1024f), at);
                _words[i].Show();
            }
            Word(0, "Question", 309f, 0f, 10f, 1520f, 180f);
            Word(1, "Quitter", 425f, 60f, 220f, 1280f, 280f);
            Word(2, "Rester", 600f, 60f, 560f, 1280f, 280f);
            Paint();
        }

        public void Point(StartAction aimed)
        {
            Build();
            _aimed = aimed;
            if (!Application.isPlaying) Step(9f);
        }

        void Start() => Build();
        void Update() => Step(Time.unscaledDeltaTime);

        void Step(float dt)
        {
            float a = Mathf.MoveTowards(_leave, _aimed == StartAction.Quit ? 1f : 0f, dt * 8f), b = Mathf.MoveTowards(_stay, _aimed == StartAction.Back ? 1f : 0f, dt * 8f);
            if (a == _leave && b == _stay) return;
            (_leave, _stay) = (a, b);
            Paint();
        }

        void Paint()
        {
            _glow.Clear();
            void One(int word, float y, float power)
            {
                _tint ??= new MaterialPropertyBlock();
                float k = Mathf.Lerp(Rest, Lit, power);
                _tint.SetVector(s_color, new Vector4(k, k, k, 1f));
                _words[word].Seen.SetPropertyBlock(_tint);
                var p = TerminalPage.Point(788f, y);
                if (power > 0f) _glow.Oval(p.x, p.y, Depth + 0.001f, 0.62f, 0.20f, new Color(0.050f, 0.040f, 0.026f) * power);
            }
            One(0, 309f, 0f);
            One(1, 425f, _leave);
            One(2, 600f, _stay);
            _glow.Show(new Bounds(Vector3.zero, new Vector3(1.4f, 0.9f, 0.1f)));
        }
    }
}
