using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.UI
{
    /// <summary>Plusieurs pièces dans un seul maillage : une seule chose à dessiner, et chacune bouge quand même (touche, levier, curseur).</summary>
    public sealed class PartMesh
    {
        readonly Mesh _mesh = new Mesh { name = "Pièces", hideFlags = HideFlags.DontSave };
        readonly List<Vector3> _at = new List<Vector3>(), _normals = new List<Vector3>(), _baseAt = new List<Vector3>(), _baseNormals = new List<Vector3>();
        readonly List<Vector4> _tangents = new List<Vector4>(), _baseTangents = new List<Vector4>();
        readonly List<Vector2> _uvs = new List<Vector2>();
        readonly List<int> _tris = new List<int>(), _first = new List<int>();
        bool _moved;

        public MeshRenderer Seen { get; }

        public PartMesh(string name, Transform on, Material look, bool shadows)
        {
            _mesh.MarkDynamic();
            var go = new GameObject(name);
            go.transform.SetParent(on, false);
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = look;
            Seen = r;
            if (!shadows) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public void Destroy() => Object.Destroy(_mesh);
        public int Count => _first.Count;

        public void Clear()
        {
            foreach (var l in new[] { _at, _normals, _baseAt, _baseNormals }) l.Clear();
            _tangents.Clear(); _baseTangents.Clear(); _uvs.Clear(); _tris.Clear(); _first.Clear();
            _moved = true;
        }

        /// <summary>Ajoute une pièce ; rend son numéro.</summary>
        public int Add(Mesh part, Vector3 at, Quaternion turn)
        {
            int from = _baseAt.Count;
            _first.Add(from);
            _baseAt.AddRange(part.vertices);
            _baseNormals.AddRange(part.normals);
            _baseTangents.AddRange(part.tangents);
            _uvs.AddRange(part.uv);
            foreach (int t in part.triangles) _tris.Add(from + t);
            return Placed(at, turn);
        }

        /// <summary>Ajoute un rectangle à plat, tourné vers −z, avec ce morceau d'image.</summary>
        public int Add(Vector2 size, Rect uv, Vector3 at)
        {
            int from = _baseAt.Count;
            _first.Add(from);
            for (int i = 0; i < 4; i++)
            {
                float u = i > 1 ? 1f : 0f, v = i == 1 || i == 2 ? 1f : 0f;
                _baseAt.Add(new Vector3((u - 0.5f) * size.x, (v - 0.5f) * size.y, 0f));
                _baseNormals.Add(Vector3.back);
                _baseTangents.Add(new Vector4(1f, 0f, 0f, -1f));
                _uvs.Add(new Vector2(Mathf.Lerp(uv.xMin, uv.xMax, u), Mathf.Lerp(uv.yMin, uv.yMax, v)));
            }
            foreach (int t in new[] { 0, 1, 2, 0, 2, 3 }) _tris.Add(from + t);
            return Placed(at, Quaternion.identity);
        }

        int Placed(Vector3 at, Quaternion turn)
        {
            int part = _first.Count - 1;
            for (int i = _at.Count; i < _baseAt.Count; i++) { _at.Add(default); _normals.Add(default); _tangents.Add(default); }
            Put(part, at, turn);
            return part;
        }

        public void Put(int part, Vector3 at, Quaternion turn)
        {
            int end = part + 1 < _first.Count ? _first[part + 1] : _baseAt.Count;
            for (int i = _first[part]; i < end; i++)
            {
                _at[i] = at + turn * _baseAt[i];
                _normals[i] = turn * _baseNormals[i];
                Vector3 t = turn * (Vector3)_baseTangents[i];
                _tangents[i] = new Vector4(t.x, t.y, t.z, _baseTangents[i].w);
            }
            _moved = true;
        }

        /// <summary>Envoie ce qui a bougé à l'écran.</summary>
        public void Show()
        {
            if (!_moved) return;
            _moved = false;
            if (_mesh.vertexCount != _at.Count) _mesh.Clear();
            _mesh.SetVertices(_at);
            _mesh.SetNormals(_normals);
            _mesh.SetTangents(_tangents);
            if (_mesh.GetIndexCount(0) == _tris.Count) return;
            _mesh.SetUVs(0, _uvs);
            _mesh.SetTriangles(_tris, 0);
            _mesh.RecalculateBounds();
        }
    }
}
