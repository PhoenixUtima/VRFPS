using UnityEngine;

namespace VRFPS.Urban
{
    /// <summary>Une caisse qui s'en va : elle s'enfonce dans le sol, puis disparaît.</summary>
    public class LootSink : MonoBehaviour
    {
        const float Seconds = 0.9f, Depth = 1.1f;
        float _t;

        /// <param name="slowly">Faux : tout de suite (on arrive dans une partie déjà commencée).</param>
        public static void Take(GameObject crate, bool slowly)
        {
            if (!slowly || !crate.activeInHierarchy) { Destroy(crate); return; }
            foreach (var c in crate.GetComponentsInChildren<Collider>()) c.enabled = false;
            if (crate.TryGetComponent<UnityEngine.AI.NavMeshObstacle>(out var block)) block.enabled = false;
            crate.AddComponent<LootSink>();
        }

        void Update()
        {
            _t += Time.deltaTime / Seconds;
            transform.position += Vector3.down * (Depth * 2f * _t * Time.deltaTime / Seconds);
            if (_t >= 1f) Destroy(gameObject);
        }
    }
}
