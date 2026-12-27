using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Ce qui arrête et ce qui laisse passer dans une voiture : moteur, coffre et roues arrêtent les balles ; tôle et sièges les freinent ; les vitres, non. Mêmes places
    /// que les modèles dessinés par l'éditeur (CarMeshes). Repère : milieu au sol, avant en +x.
    /// </summary>
    public static class CarShape
    {
        /// <summary>Vitres : devant, derrière, à gauche, à droite.</summary>
        public const int Panes = 4;
        /// <summary>Dessus de la banquette où l'on peut trouver une arme.</summary>
        static readonly Vector3 CarSeat = new Vector3(-0.98f, 0.63f, 0.26f), VanSeat = new Vector3(0.98f, 0.95f, 0.3f);

        public static Quaternion Turn(CityProp p) => Quaternion.FromToRotation(Vector3.up, p.Up) * Quaternion.Euler(0f, p.Ground.Yaw, 0f);

        public static bool Is(PropKind kind) => kind == PropKind.Car || kind == PropKind.Van;

        /// <summary>Fourgon tôlé : des vitres seulement à l'avant.</summary>
        static bool Closed(CityProp p) => p.Kind == PropKind.Van && CityDetail.CarLook(p).model == 0;

        /// <summary>Où poser une arme dans ce véhicule ; null : ce n'en est pas un, ou il a brûlé.</summary>
        public static Vector3? Seat(CityProp p) => !Is(p.Kind) || CityDetail.CarLook(p).paint < 0 ? (Vector3?)null : p.Kind == PropKind.Van ? VanSeat : CarSeat;

        /// <summary>Place et taille de chaque vitre, dans l'ordre ; taille nulle : ce véhicule n'en a pas là.</summary>
        public static (Vector3 at, Vector3 size)[] Glass(CityProp p)
        {
            if (p.Kind == PropKind.Car)
                return new[]
                {
                    (new Vector3(0.6f, 1.16f, 0f), new Vector3(0.5f, 0.42f, 1.36f)), (new Vector3(-1.3f, 1.16f, 0f), new Vector3(0.4f, 0.38f, 1.3f)),
                    (new Vector3(-0.35f, 1.16f, 0.74f), new Vector3(1.75f, 0.4f, 0.08f)), (new Vector3(-0.35f, 1.16f, -0.74f), new Vector3(1.75f, 0.4f, 0.08f)),
                };
            bool closed = Closed(p);
            float from = closed ? 0.6f : -2.85f, middle = (from + 1.6f) * 0.5f;
            return new[]
            {
                (new Vector3(1.45f, 1.8f, 0f), new Vector3(0.7f, 0.85f, 1.8f)), (new Vector3(-2.93f, 1.8f, 0f), closed ? Vector3.zero : new Vector3(0.1f, 0.75f, 1.6f)),
                (new Vector3(middle, 1.75f, 0.98f), new Vector3(1.6f - from, 0.72f, 0.1f)), (new Vector3(middle, 1.75f, -0.98f), new Vector3(1.6f - from, 0.72f, 0.1f)),
            };
        }

        /// <summary>Tout ce qui arrête ou freine une balle.</summary>
        internal static IEnumerable<CityPiece> Solids(CityProp p)
        {
            const CityMat m = CityMat.MetalWhite;
            CityPiece Box(float x0, float x1, float y0, float y1, float z0, float z1, CityMat of = m) => new CityPiece(of, new Vector3(x0 + x1, y0 + y1, z0 + z1) * 0.5f, new Vector3(x1 - x0, y1 - y0, z1 - z0));
            CityPiece Bar(float xa, float ya, float xb, float yb, float z) => new CityPiece(m, new Vector3((xa + xb) * 0.5f, (ya + yb) * 0.5f, z),
                new Vector3(new Vector2(xb - xa, yb - ya).magnitude, 0.07f, 0.09f), new Vector3(0f, 0f, Mathf.Atan2(yb - ya, xb - xa) * Mathf.Rad2Deg));
            if (p.Kind == PropKind.Car)
            {
                yield return Box(0.8f, 2.12f, 0.24f, 0.88f, -0.86f, 0.86f); // moteur
                yield return Box(-2.12f, -1.42f, 0.24f, 0.93f, -0.86f, 0.86f); // coffre
                yield return Box(-1.42f, 0.8f, 0.22f, 0.38f, -0.86f, 0.86f); // plancher
                yield return Box(-1.2f, -0.68f, 0.38f, 0.61f, -0.7f, 0.7f); // banquette
                yield return Box(-1.42f, -1.2f, 0.38f, 1.02f, -0.7f, 0.7f);
                yield return Box(-1f, 0.12f, 1.35f, 1.43f, -0.64f, 0.64f); // toit
                foreach (int s in new[] { -1, 1 })
                {
                    yield return Box(-1.42f, 0.8f, 0.3f, 0.95f, s * 0.84f - 0.05f, s * 0.84f + 0.05f); // portières
                    yield return Box(-0.24f, 0.2f, 0.38f, 0.58f, s * 0.38f - 0.24f, s * 0.38f + 0.24f); // sièges
                    yield return Box(-0.38f, -0.24f, 0.38f, 1.2f, s * 0.38f - 0.23f, s * 0.38f + 0.23f);
                    yield return Bar(0.92f, 0.93f, 0.15f, 1.38f, s * 0.7f);
                    yield return Bar(-0.92f, 1.38f, -1.55f, 0.95f, s * 0.7f);
                    yield return Box(-0.34f, -0.24f, 0.95f, 1.38f, s * 0.71f - 0.04f, s * 0.71f + 0.04f);
                    foreach (float x in new[] { -1.33f, 1.33f }) yield return Box(x - 0.3f, x + 0.3f, 0f, 0.6f, s * 0.78f - 0.11f, s * 0.78f + 0.11f, CityMat.Dark);
                }
                yield break;
            }
            bool closed = Closed(p);
            yield return Box(1.85f, 2.92f, 0.3f, 1.2f, -1.02f, 1.02f);
            yield return Box(-2.98f, 1.85f, 0.28f, 0.48f, -1.02f, 1.02f);
            yield return Box(-2.95f, 0.98f, 2.27f, 2.36f, -0.95f, 0.95f);
            yield return Box(-2.99f, -2.9f, 0.48f, closed ? 2.3f : 1.38f, -1.02f, 1.02f);
            yield return Box(0.72f, 1.25f, 0.48f, 0.93f, -0.9f, 0.9f); // banquette avant
            yield return Box(closed ? 0.5f : 0.6f, 0.72f, 0.48f, closed ? 2.3f : 1.62f, -0.92f, 0.92f);
            if (!closed)
                foreach (float x in new[] { -0.6f, -1.7f }) // deux rangées derrière
                {
                    yield return Box(x, x + 0.48f, 0.48f, 0.93f, -0.9f, 0.9f);
                    yield return Box(x - 0.12f, x, 0.48f, 1.55f, -0.9f, 0.9f);
                }
            foreach (int s in new[] { -1, 1 })
            {
                yield return Box(-2.95f, 1.85f, 0.4f, 1.4f, s * 1f - 0.05f, s * 1f + 0.05f);
                yield return Bar(1.86f, 1.36f, 1f, 2.26f, s * 0.96f);
                if (closed) yield return Box(-2.95f, 0.58f, 1.4f, 2.3f, s * 0.97f - 0.05f, s * 0.97f + 0.05f);
                else
                    foreach (float x in new[] { 0.56f, -0.57f, -1.69f, -2.85f }) yield return Box(x - 0.05f, x + 0.05f, 1.4f, 2.3f, s * 0.97f - 0.05f, s * 0.97f + 0.05f);
                foreach (float x in new[] { -1.95f, 2f }) yield return Box(x - 0.34f, x + 0.34f, 0f, 0.7f, s * 0.92f - 0.13f, s * 0.92f + 0.13f, CityMat.Dark);
            }
        }
    }
}
