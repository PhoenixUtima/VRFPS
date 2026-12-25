using System;
using System.Collections;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Desktop
{
    /// <summary>Bras le long du corps, armes sorties et rangées par-dessus l'épaule, et dispersion du tir en marchant.</summary>
    public partial class DesktopPlayer
    {
        // ---------- Bras au repos ----------

        /// <summary>Main vide le long du corps, par rapport aux yeux debout ; en courant, coude plié (x du côté de la main).</summary>
        static readonly Vector3 HangingHand = new Vector3(0.25f, -0.86f, 0.03f), RunningHand = new Vector3(0.22f, -0.50f, 0.20f);
        const float HangingPitch = 80f, RunningPitch = 12f, WalkSwing = 0.17f, RunSwing = 0.20f;
        /// <summary>Avance du pied gauche sur le droit, de -1 à 1 : le bras opposé suit.</summary>
        float _stride;
        float _running;

        void StepArms(float dt)
        {
            if (!_avatar) return;
            var feet = _body.Feet;
            var ahead = _rigRoot.rotation * Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward;
            float speed = new Vector2(feet.Velocity.x, feet.Velocity.z).magnitude;
            float gap = speed < 0.3f ? 0f : Vector3.Dot(FootPlanter.Ankle(feet.Left, 1f) - FootPlanter.Ankle(feet.Right, 1f), ahead);
            _stride = Mathf.MoveTowards(_stride, Mathf.Clamp(gap / 0.55f, -1f, 1f), 5f * dt);
            _running = Mathf.MoveTowards(_running, Mathf.InverseLerp(2.4f, 3.6f, speed), 4f * dt);
        }

        Pose Hanging(HandSide h)
        {
            var body = _rigRoot.rotation * Quaternion.Euler(0f, _yaw, 0f);
            float swing = (h == HandSide.Right ? _stride : -_stride) * Mathf.Lerp(WalkSwing, RunSwing, _running);
            var at = Vector3.Lerp(HangingHand, RunningHand, _running);
            at.y *= _eyes / StandingEyes;
            at.z += swing;
            at.y += Mathf.Abs(swing) * Mathf.Lerp(0.15f, 0.45f, _running);
            if (h == HandSide.Left) at.x = -at.x;
            float pitch = Mathf.Lerp(HangingPitch, RunningPitch, _running) - swing * 160f;
            return new Pose(Eye.position + body * at, Upright(h, body * Quaternion.Euler(pitch, 0f, 0f)));
        }

        // ---------- Sortir et ranger une arme ----------

        /// <summary>Main et arme : poignée à cette place par rapport aux yeux (cap du joueur), canon et dessus de l'arme dans ces directions.</summary>
        Func<Pose> Holding(HandSide h, Vector3 at, Vector3 barrel, Vector3 up) => () =>
        {
            var body = _rigRoot.rotation * Quaternion.Euler(0f, _yaw, 0f);
            return HandForFrame(h, new Pose(Eye.position + body * at, body * Quaternion.LookRotation(barrel, up)));
        };

        /// <summary>Main sur l'arme de cet étui, tournée comme elle.</summary>
        Func<Pose> AtHolster(HandSide h, WeaponLocation holster)
        {
            // L'arme rangée garde la même place sur le corps pendant le geste ; vide (on range), la place qu'elle y aura.
            Quaternion Turn()
            {
                var head = _avatar.Head.position;
                var anchors = _holsters.Anchors;
                return HolsterLayout.WeaponPose(holster, Vector3.zero, head, _holsters.BodyYaw, anchors.Hips, _holsters.Fit, anchors.Torso).rotation;
            }
            return () => new Pose(OnBody(_holsters.GrabPoint(holster)).position, HandForFrame(h, new Pose(Vector3.zero, Turn())).rotation);
        }

        /// <summary>
        /// Chemin entre l'étui et la position de tir, dans le sens de la sortie : l'arme monte derrière l'épaule, passe à côté de la tête, au bord de
        /// la vue, canon vers le bas, puis se relève devant.
        /// </summary>
        Func<Pose>[] Path(HandSide h, WeaponLocation holster)
        {
            float s = h == HandSide.Right ? 1f : -1f;
            Vector3 V(float x, float y, float z) => new Vector3(x * s, y, z);
            if (holster == WeaponLocation.Thigh)
                return new[] { Holding(h, V(0.25f, -0.62f, 0.10f), V(0f, -1f, 0.35f), V(0f, 0.35f, 1f)), Holding(h, V(0.20f, -0.40f, 0.30f), V(0f, -0.45f, 1f), V(0f, 1f, 0.45f)) };
            bool own = (holster == WeaponLocation.BackRight) == (h == HandSide.Right);
            return own
                ? new[]
                {
                    Holding(h, V(0.30f, 0.17f, -0.05f), V(0.05f, -1f, -0.25f), V(0.6f, 0f, -1f)),
                    Holding(h, V(0.31f, 0.13f, 0.30f), V(0.12f, -1f, 0.10f), V(1f, 0f, 0.5f)),
                    Holding(h, V(0.24f, -0.06f, 0.42f), V(0.05f, -0.45f, 1f), V(0.15f, 1f, 0.45f)),
                }
                : new[] // l'épaule d'en face : la main passe devant le visage, l'arme par-dessus la tête
                {
                    Holding(h, V(-0.27f, 0.22f, -0.03f), V(-0.15f, -1f, -0.25f), V(-0.6f, 0f, -1f)),
                    Holding(h, V(-0.17f, 0.17f, 0.32f), V(-0.30f, -1f, 0.15f), V(-1f, 0.2f, 0.5f)),
                    Holding(h, V(0.06f, -0.04f, 0.44f), V(-0.25f, -0.5f, 1f), V(-0.15f, 1f, 0.45f)),
                };
        }

        /// <summary>La main suit ces poses d'un seul mouvement, sans s'arrêter en route.</summary>
        IEnumerator Glide(HandSide h, float seconds, params Func<Pose>[] via)
        {
            var t = _inputs.Hand(h);
            var from = Local(new Pose(t.position, t.rotation));
            float start = Time.time;
            Pose At(int i) => i <= 0 ? World(from) : via[Mathf.Min(i, via.Length) - 1]();
            Pose Now()
            {
                float k = Mathf.Clamp01((Time.time - start) / seconds);
                float u = Mathf.Lerp(k, Mathf.SmoothStep(0f, 1f, k), 0.7f) * via.Length;
                int i = Mathf.Min((int)u, via.Length - 1);
                u -= i;
                Pose a = At(i), b = At(i + 1);
                Vector3 before = i > 0 ? At(i - 1).position : a.position, after = i + 2 <= via.Length ? At(i + 2).position : b.position;
                Vector3 ta = (b.position - before) * 0.5f, tb = (after - a.position) * 0.5f; // Catmull-Rom
                float u2 = u * u, u3 = u2 * u;
                var p = (2f * u3 - 3f * u2 + 1f) * a.position + (u3 - 2f * u2 + u) * ta + (3f * u2 - 2f * u3) * b.position + (u3 - u2) * tb;
                return new Pose(p, Quaternion.Slerp(a.rotation, b.rotation, u));
            }
            SetGoal(h, Now, 0f);
            while (Time.time - start < seconds) yield return null;
            yield return null;
            yield return null;
        }

        /// <summary>La main va chercher l'arme : par-dessus l'épaule pour le dos.</summary>
        IEnumerator ReachHolster(HandSide h, WeaponLocation holster)
        {
            if (holster == WeaponLocation.Thigh) { yield return Glide(h, 0.2f, AtHolster(h, holster)); yield break; }
            var path = Path(h, holster);
            yield return Glide(h, 0.34f, path[1], AtHolster(h, holster));
        }

        /// <summary>Le bras qui va à cet étui : celui de son épaule ; à la cuisse, la main de tir.</summary>
        static HandSide ArmFor(WeaponLocation holster, HandSide gun) =>
            holster == WeaponLocation.BackLeft ? HandSide.Left : holster == WeaponLocation.BackRight ? HandSide.Right : gun;

        /// <summary>L'arme change de main : pas de tir pendant ce temps.</summary>
        bool _passing;

        /// <summary>Où une main tient la poignée quand l'arme passe à l'autre : devant la poitrine, canon levé.</summary>
        Func<Pose> Passing(HandSide h) => Holding(h, new Vector3(0f, -0.24f, 0.38f), new Vector3(0f, 0.45f, 1f), new Vector3(0f, 1f, -0.45f));

        /// <summary>L'autre main prend la poignée, la première s'ouvre ensuite. Sans prise, l'arme reste où elle est.</summary>
        IEnumerator PassTo(HandSide from, HandSide to)
        {
            yield return MoveHand(to, Passing(to), 0.16f);
            for (int i = 0; i < 4 && _loadout.SoleGrip?.GripHand != to; i++)
            {
                _pad.SetGrip(to, true);
                yield return null;
                if (_loadout.SoleGrip?.GripHand == to) break;
                _pad.SetGrip(to, false);
                yield return null;
            }
            if (_loadout.SoleGrip?.GripHand == to) _pad.SetGrip(from, false);
        }

        IEnumerator BringOut(HandSide h, WeaponLocation holster, Func<Pose> end = null)
        {
            var path = Path(h, holster);
            var all = new Func<Pose>[path.Length + 1];
            path.CopyTo(all, 0);
            all[path.Length] = end ?? (() => Resting(h));
            yield return Glide(h, holster == WeaponLocation.Thigh ? 0.32f : 0.58f, all);
            if (end == null) Rest(h, 0.05f);
        }

        IEnumerator PutBack(HandSide h, WeaponLocation holster)
        {
            var path = Path(h, holster);
            Array.Reverse(path);
            var all = new Func<Pose>[path.Length + 1];
            path.CopyTo(all, 0);
            all[path.Length] = AtHolster(h, holster);
            yield return Glide(h, holster == WeaponLocation.Thigh ? 0.32f : 0.55f, all);
        }

        // ---------- Dispersion ----------

        /// <summary>
        /// Demi-angle ajouté aux tirs (degrés) : au juger, à l'arrêt, en marchant, en courant. En joue, rien : c'est l'arme qui bouge (<see cref="WeaponWeight"/>). Au juger, rien de sûr au-delà de
        /// quelques mètres : au casque aussi, il faut aligner les organes de visée.
        /// </summary>
        public const float HipSpread = 3f, WalkSpread = 6f, RunSpread = 10f;
        float _scatter;

        void StepScatter(float dt)
        {
            float speed = _avatar ? new Vector2(_body.Feet.Velocity.x, _body.Feet.Velocity.z).magnitude : 0f;
            float walk = Mathf.InverseLerp(0.3f, 1.8f, speed), run = Mathf.InverseLerp(2.4f, 4f, speed);
            float hip = Mathf.Lerp(Mathf.Lerp(HipSpread, WalkSpread, walk), RunSpread, run) * (Crouch ? 0.65f : 1f);
            float wanted = Mathf.Lerp(hip, 0f, _aim);
            _scatter = Mathf.MoveTowards(_scatter, wanted, (wanted > _scatter ? 24f : 30f) * dt);
            if (_firing) _firing.Scatter = _scatter;
        }
    }
}
