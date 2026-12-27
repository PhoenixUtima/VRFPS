using UnityEngine;

namespace VRFPS.Urban
{
    /// <summary>Objet lâché par un combattant qui tombe : il chute de ses mains, rebondit une fois et se pose. Seulement pour l'œil.</summary>
    public sealed class LootFall : MonoBehaviour
    {
        const float From = 1.1f, Seconds = 0.47f, Bounce = 0.22f;
        Vector3 _rest, _turn;
        float _t;

        void Awake()
        {
            _rest = transform.localPosition;
            _turn = new Vector3(Random.Range(-60f, 60f), Random.Range(-120f, 120f), Random.Range(-60f, 60f));
            Apply();
        }

        bool _waits;

        void Update()
        {
            // Le joueur revoit ses dernières secondes : ce qu'il a lâché tombera avec lui.
            bool waits = Combat.DeathTape.Hides(transform.position);
            if (waits || _waits) foreach (var r in GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = waits;
            _waits = waits;
            if (waits) { _t = 0f; return; }
            _t += Time.deltaTime;
            Apply();
            if (_t >= Seconds + Bounce) Destroy(this);
        }

        void Apply()
        {
            float k = Mathf.Clamp01(_t / Seconds), b = Mathf.Clamp01((_t - Seconds) / Bounce);
            float up = _t < Seconds ? From * (1f - k * k) : 0.05f * 4f * b * (1f - b);
            transform.localPosition = _rest + Vector3.up * up;
            transform.localRotation = Quaternion.Euler(_turn * (1f - k));
        }
    }
}
