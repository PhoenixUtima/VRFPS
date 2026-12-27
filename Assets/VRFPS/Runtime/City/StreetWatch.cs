using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Urban
{
    /// <summary>
    /// Caméras de surveillance des rues : elles balaient lentement, partout pareil, et se cassent d'une balle (partagé par <see cref="CityOpenings"/>).
    /// Ce qu'elles filment : <see cref="TapeRecorder"/>.
    /// </summary>
    public sealed class StreetWatch : MonoBehaviour
    {
        /// <summary>Prefab : « Bras », « Tête ».</summary>
        public const string Model = "VRFPS/StreetCamera";
        public static StreetWatch Current { get; private set; }

        List<StreetCamera> _all;
        Transform[] _heads;
        readonly HashSet<int> _broken = new HashSet<int>();

        public int Count => _all.Count;
        public StreetCamera Get(int i) => _all[i];
        public bool Works(int i) => !_broken.Contains(i);
        /// <summary>Tête, là où une balle la casse (monde).</summary>
        public static Vector3 HeadOf(int i) => Current.transform.TransformPoint(Current._all[i].Pivot + Vector3.down * 0.16f);

        public static StreetWatch Raise(CityPlan plan, Transform city)
        {
            var w = new GameObject("Caméras de surveillance").AddComponent<StreetWatch>();
            w.transform.SetParent(city, false);
            w._all = StreetCameras.Of(plan);
            w._heads = new Transform[w._all.Count];
            var model = Resources.Load<GameObject>(Model);
            for (int i = 0; i < w._all.Count && model; i++)
            {
                var go = Instantiate(model, w.transform);
                go.transform.SetLocalPositionAndRotation(w._all[i].Post, Quaternion.Euler(0f, w._all[i].ArmYaw, 0f));
                w._heads[i] = go.transform.Find("Tête");
            }
            Current = w;
            w.Turn();
            if (Application.isPlaying) w.gameObject.AddComponent<TapeRecorder>();
            return w;
        }

        void OnDestroy() { if (Current == this) Current = null; }

        static float Clock { get { var nm = NetworkManager.Singleton; return nm && nm.IsListening ? nm.ServerTime.TimeAsFloat : Time.time; } }

        /// <summary>Où regarde cette caméra maintenant (monde).</summary>
        public Pose View(int i)
        {
            var look = _all[i].Look(Clock);
            return new Pose(transform.TransformPoint(_all[i].Eye(look)), look);
        }

        void Update() => Turn();

        void Turn()
        {
            float now = Clock;
            for (int i = 0; i < _heads.Length; i++)
                if (_heads[i] && !_broken.Contains(i)) _heads[i].rotation = _all[i].Look(now);
        }

        // ---------- Cassées ----------

        public void Restore() => _broken.Clear();

        /// <summary>Cette caméra est cassée : elle pend, l'objectif vers le sol ; <paramref name="loud"/> : à l'instant.</summary>
        public void Break(int i, bool loud)
        {
            if (i < 0 || i >= _all.Count || !_broken.Add(i)) return;
            if (_heads[i]) _heads[i].rotation = Quaternion.Euler(62f, _all[i].Yaw + 25f, 24f);
            if (!loud) return;
            var at = HeadOf(i);
            Audio.Sfx.PlayPropagated(Audio.SoundId.GlassBreak, at, 0.6f);
            if (Fx.FxManager.Instance) Fx.FxManager.Instance.Shatter(at, Quaternion.LookRotation(Vector3.up), new Vector2(0.15f, 0.2f), true, 0.3f);
        }

        /// <summary>Hôte : les caméras sur le trajet d'une balle.</summary>
        public static void ServerShoot(Vector3 from, Vector3 way, float reach)
        {
            var w = Current;
            if (!w) return;
            for (int i = 0; i < w._all.Count; i++)
                if (w.Works(i) && StreetCameras.Hit(HeadOf(i), from, way, reach)) CityOpenings.ServerBreakWatcher(i);
        }

        /// <summary>Hôte : une explosion casse celles qu'elle voit.</summary>
        public static void ServerBlast(Vector3 at, float reach)
        {
            var w = Current;
            if (!w) return;
            for (int i = 0; i < w._all.Count; i++)
                if (w.Works(i) && (HeadOf(i) - at).sqrMagnitude < reach * reach && Combat.Ballistics.Clear(at + Vector3.up * 0.2f, HeadOf(i))) CityOpenings.ServerBreakWatcher(i);
        }
    }
}
