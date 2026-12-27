using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.UI;
using VRFPS.Weapons;

namespace VRFPS.Shop
{
    /// <summary>
    /// Établi de peinture, en chaîne d'usine : l'arme est couchée sur un tapis d'acier qui l'emporte pour amener la suivante ; dessous, les parties
    /// de l'arme, une cuve par teinte, une plaque par motif. Une cuve fermée s'achète au comptoir. Le même établi sert dans la pièce et à plat, à
    /// l'écran ; il ne dépend que de la progression du joueur. Cotes : un pixel de la maquette vaut un millimètre (tools/blender/etabli.py).
    /// </summary>
    public sealed class BenchBoard : MonoBehaviour
    {
        /// <summary>Plan des vitres et des boutons, vers le joueur (m) ; plan du tapis.</summary>
        const float Glass = -0.0500f, Face = -0.0592f, Belt = -0.0085f;
        /// <summary>Milieu du tapis : hauteur de l'arme.</summary>
        const float Lane = 0.218f;
        /// <summary>Durée du changement d'arme (s), trajet (m), pas des lames.</summary>
        const float Run = 1.7f, Way = 1.6f, Pitch = 0.08f;
        /// <summary>Place d'une arme couchée (m) : elle doit tenir entière sous le tunnel.</summary>
        const float Longest = 0.97f, Tallest = 0.295f, Biggest = 1.75f;
        static readonly PaintZone[] Order = { PaintZone.Guard, PaintZone.Body, PaintZone.Stock, PaintZone.Magazine, PaintZone.Grip };

        public Material Panel, Segments, Laser, Shadow;
        [Tooltip("Armes, dans l'ordre de WeaponId.")]
        public WeaponView[] Weapons = new WeaponView[0];
        [Tooltip("Lames du tapis ; couvercle d'une cuve, copié sur chaque cuve pas encore à lui ; tunnels et bâti.")]
        public Transform Slats;
        public GameObject Lid, Sides, Foot;

        /// <summary>Ce qui se touche.</summary>
        public ShopScreen Screen { get; private set; }
        public WeaponId Weapon { get; private set; } = WeaponId.Rifle;
        public PaintZone Zone { get; private set; } = PaintZone.Guard;
        /// <summary>Le tapis avance : rien d'autre ne se touche.</summary>
        public bool Moving => Time.unscaledTime - _started < Run;

        sealed class Lying
        {
            public Transform Root;
            public WeaponView View;
            public float Size;
            public int Zones;
            public Bounds Box;
            public readonly List<Renderer> Lines = new List<Renderer>();
        }

        Lying _here, _gone;
        int _step;
        float _started = -99f, _said = -99f;
        bool _landed = true, _late;
        string _word = "", _seen;
        SegmentPanel _lights, _lamp;
        Material _laser, _laserMag, _shadow;
        readonly GameObject[] _lids = new GameObject[32];
        readonly List<TextMeshPro> _names = new List<TextMeshPro>();
        readonly List<ScreenButton> _parts = new List<ScreenButton>();
        Action _back;
        Vector3 _rest;

        static readonly int ToWeapon = Shader.PropertyToID("_ToWeapon"), Cuts = Shader.PropertyToID("_Cuts"), Whole = Shader.PropertyToID("_Whole"), ZoneId = Shader.PropertyToID("_Zone"),
            Wide = Shader.PropertyToID("_Wide"), Plane = Shader.PropertyToID("_Plane"), Slide = Shader.PropertyToID("_Slide"), Ends = Shader.PropertyToID("_Ends"), Middle = Shader.PropertyToID("_Middle");

        static Progress Mine => ProgressFile.Now;
        PaintJob Job => Mine.Paint(Weapon.ToString());

        // ---------- Places ----------

        static Vector3 At(float x, float y, float z) => new Vector3((x - CounterBoard.Across * 0.5f) * 0.001f, (CounterBoard.Down * 0.5f - y) * 0.001f, z);
        static Vector2 TankAt(int c) => new Vector2(78f + c % 10 * 104f, 562f + c / 10 * 182f);
        static Vector2 PlateAt(int n) => new Vector2(1085f + n % 3 * 168f, 594f + n / 3 * 98f);

        ScreenButton Touch(Rect r, string label, Action press) => Screen.Zone(At(r.center.x, r.center.y, Glass), r.size * 0.001f, label, press);

        // ---------- Monter ----------

        /// <param name="back">Ce que fait « Retour » ; null, dans la pièce : pas de bouton.</param>
        public ShopScreen Fill(bool flat, Action back)
        {
            _back = back;
            _rest = transform.localPosition;
            if (Foot) Foot.SetActive(!flat);
            Screen = ShopScreen.Bare(gameObject, new Vector2(CounterBoard.Across, CounterBoard.Down) * 0.001f);
            Screen.Refreshed = Draw;
            _lights = new SegmentPanel(transform, Segments, Glass);
            _lamp = new SegmentPanel(transform, Segments, Glass);
            _laser = new Material(Laser);
            _laserMag = new Material(Laser);
            _shadow = new Material(Shadow);

            Touch(new Rect(22f, 426f, 106f, 72f), "<", () => Next(-1));
            Touch(new Rect(566f, 426f, 106f, 72f), ">", () => Next(1));
            Label("<", 74f, 465f, 78f, 0.42f, new Color(0.11f, 0.07f, 0.02f));
            Label(">", 618f, 465f, 78f, 0.42f, new Color(0.11f, 0.07f, 0.02f));
            for (int i = 0; i < Order.Length; i++)
            {
                var zone = Order[i];
                float x = 690f + i * 178f;
                Touch(new Rect(x - 5f, 428f, 173f, 72f), ShopRules.ZoneName(zone), () => Pick(zone));
                _names.Add(Label(ShopRules.ZoneName(zone).ToUpperInvariant(), x + 81.5f, 465f, 150f, 0.19f, Color.white));
            }
            for (int c = 0; c < ShopRules.ColorCount; c++)
            {
                int color = c;
                var at = TankAt(c);
                Touch(new Rect(at.x - 50f, at.y - 52f, 100f, 168f), ShopRules.ColorName(c), () => Dip(color));
                if (ShopRules.HasColor(new Progress(), c)) continue;
                _lids[c] = Instantiate(Lid, transform, false);
                _lids[c].transform.localPosition = At(at.x, at.y, 0f);
            }
            Lid.SetActive(false);
            for (int n = 0; n < ShopRules.PatternCount; n++)
            {
                int pattern = n;
                var at = PlateAt(n);
                Touch(new Rect(at.x - 4f, at.y - 4f, 162f, 94f), ShopRules.PatternName(n), () => Print(pattern));
            }
            Touch(new Rect(1079f, 792f, 245f, 84f), "TOUT NETTOYER", Clean);
            Label("TOUT NETTOYER", 1201.5f, 833f, 220f, 0.19f, Engraved);
            if (_back != null) Touch(new Rect(1330f, 792f, 251f, 84f), "RETOUR", () => _back());
            Label(_back != null ? "RETOUR" : "PEINTURE", 1455.5f, 833f, 220f, 0.25f, _back != null ? new Color(0.80f, 0.80f, 0.76f) : Dull);
            _here = Lay(Weapon);
            Around();
            Screen.Refresh();
            return Screen;
        }

        static readonly Color Engraved = new Color(0.60f, 0.60f, 0.57f), Dull = new Color(0.20f, 0.20f, 0.195f), Hot = new Color(1f, 0.80f, 0.52f);

        TextMeshPro Label(string text, float x, float y, float wide, float font, Color color)
        {
            var t = PanelKit.Text(text, transform, Vector2.zero, new Vector2(wide * 0.001f, 0.05f), font, TextAlignmentOptions.Center);
            t.transform.localPosition = At(x, y, Face);
            t.text = text;
            t.color = color;
            t.fontStyle = FontStyles.Bold;
            t.characterSpacing = 6f;
            return t;
        }

        // ---------- Arme ----------

        Lying Lay(WeaponId id)
        {
            if ((int)id >= Weapons.Length || !Weapons[(int)id]) return null;
            var l = new Lying { Root = new GameObject(id.ToString()).transform };
            l.Root.SetParent(transform, false);
            l.View = WeaponDisplay.BuildCopy(Weapons[(int)id], null, default, l.Root, false);
            l.Box = WeaponDisplay.LocalBounds(l.View);
            l.Zones = PaintCoat.ZonesOf(l.View);
            l.Size = Mathf.Min(Longest / l.Box.size.z, Tallest / l.Box.size.y, Biggest);
            l.Root.localScale = Vector3.one * l.Size;
            l.Root.localRotation = Quaternion.Euler(0f, -90f, 0f); // couchée sur le flanc, bouche à gauche
            l.View.transform.localPosition = -l.Box.center;
            Put(l, 0f);
            PaintCoat.Set(l.View, Mine.Look(id.ToString()));
            foreach (var (part, magazine) in new List<(MeshFilter, bool)>(PaintCoat.PartsOf(l.View)))
            {
                var go = new GameObject("Laser");
                go.transform.SetParent(part.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = part.sharedMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = Many(part.sharedMesh.subMeshCount, magazine ? _laserMag : _laser);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                l.Lines.Add(r);
                var under = new GameObject("Ombre");
                under.transform.SetParent(part.transform, false);
                under.AddComponent<MeshFilter>().sharedMesh = part.sharedMesh;
                var s = under.AddComponent<MeshRenderer>();
                s.sharedMaterials = Many(part.sharedMesh.subMeshCount, _shadow);
                s.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                foreach (var one in new[] { r, s }) one.enabled = part.GetComponent<MeshRenderer>().enabled;
                if (!part.GetComponent<MeshRenderer>().enabled) l.Lines.Remove(r);
            }
            return l;
        }

        static Material[] Many(int n, Material m)
        {
            var all = new Material[n];
            for (int i = 0; i < n; i++) all[i] = m;
            return all;
        }

        /// <summary>Posée sur le tapis, décalée d'autant.</summary>
        void Put(Lying l, float along) =>
            l.Root.localPosition = new Vector3(along, Lane, Belt - 0.004f - l.Box.extents.x * l.Size);

        /// <summary>Places à toucher sur l'arme elle-même : une par partie qu'elle possède.</summary>
        void Around()
        {
            foreach (var b in _parts) Screen.Drop(b);
            _parts.Clear();
            if (_here == null) return;
            var cuts = PaintCoat.CutsOf(_here.View);
            var box = _here.Box;
            void Add(PaintZone zone, float z0, float z1, float y0, float y1)
            {
                if ((_here.Zones >> (int)zone & 1) == 0 || z1 <= z0) return;
                // La bouche est à gauche : z croissant va vers −x.
                float x = -((z0 + z1) * 0.5f - box.center.z) * _here.Size, y = ((y0 + y1) * 0.5f - box.center.y) * _here.Size;
                _parts.Add(Screen.Zone(new Vector3(x, Lane + y, Glass), new Vector2((z1 - z0) * _here.Size, (y1 - y0) * _here.Size), "arme " + ShopRules.ZoneName(zone), () => Pick(zone)));
            }
            Add(PaintZone.Grip, -0.060f, 0.015f, box.min.y, 0.024f);
            if (_here.View.Magazine)
            {
                var m = _here.View.Magazine.transform;
                var mag = WeaponDisplay.LocalBounds(m, _here.View.transform);
                Add(PaintZone.Magazine, mag.min.z, mag.max.z, mag.min.y, Mathf.Min(mag.max.y, 0.02f));
            }
            Add(PaintZone.Stock, box.min.z, cuts.x, box.min.y, box.max.y);
            Add(PaintZone.Guard, cuts.y, box.max.z, box.min.y, box.max.y);
            Add(PaintZone.Body, Mathf.Max(cuts.x, box.min.z), Mathf.Min(cuts.y, box.max.z), box.min.y, box.max.y);
        }

        // ---------- Toucher ----------

        void Say(string word) { _word = word; _said = Time.unscaledTime; _late = false; }

        void Next(int step)
        {
            if (Moving || _here == null) return;
            int n = Weapons.Length, id = (int)Weapon;
            do id = (id + step + n) % n; while (!Weapons[id]);
            Weapon = (WeaponId)id;
            _step = -step;
            _gone = _here;
            foreach (var r in _gone.Lines) r.enabled = false;
            _here = Lay(Weapon);
            foreach (var r in _here.Lines) r.enabled = false;
            Put(_here, -_step * Way);
            if ((_here.Zones >> (int)Zone & 1) == 0) Zone = PaintZone.Body;
            _said = -99f;
            _started = Time.unscaledTime;
            _landed = false;
            Around();
            Sfx.Play2D(SoundId.BeltRun);
        }

        void Pick(PaintZone zone)
        {
            if (Moving || _here == null) return;
            if (zone == Zone && Turn(zone)) return;
            if ((_here.Zones >> (int)zone & 1) == 0) { Say("Pas de " + ShopRules.ZoneName(zone)); Sfx.Play2D(SoundId.MenuDenied); return; }
            Zone = zone;
            _said = -99f;
            if (HasForms(zone)) Say(zone == PaintZone.Grip ? "Encore - autre forme" : "Encore - poignee avant");
        }

        bool HasForms(PaintZone zone) => zone == PaintZone.Grip ? _here.View.GripForms.Length > 0 : zone == PaintZone.Guard && _here.View.ForeAt != Vector3.zero;

        /// <summary>Toucher encore la partie choisie : une autre poignée, ou la petite poignée à l'avant, mise puis ôtée.</summary>
        bool Turn(PaintZone zone)
        {
            if (!HasForms(zone)) return false;
            var job = zone == PaintZone.Grip ? Job.With((GripShape)(((int)Job.Grip + 1) % GripShapes.Count), Job.Fore) : Job.With(Job.Grip, !Job.Fore);
            ProgressFile.Do(p => { p.SetPaint(Weapon.ToString(), job); return true; });
            // Toute l'arme est reposée : son ombre et les traits du laser suivent sa nouvelle forme.
            _here.Root.gameObject.SetActive(false);
            Destroy(_here.Root.gameObject);
            _here = Lay(Weapon);
            Around();
            Say(zone == PaintZone.Grip ? "Forme " + GripShapes.Name(job.Grip) : job.Fore ? "Poignee avant mise" : "Poignee avant otee");
            Sfx.Play2D(SoundId.OpticAttach);
            return true;
        }

        void Locked(int price)
        {
            Say("Verrouille " + price + " points");
            Sfx.Play2D(SoundId.TankShut);
        }

        void Dip(int color)
        {
            if (Moving) return;
            if (!ShopRules.HasColor(Mine, color)) { Locked(ShopRules.ColorPrice); return; }
            Spray(Job.With(Zone, color, color == 0 ? 0 : Job.Pattern(Zone)));
        }

        void Print(int pattern)
        {
            if (Moving) return;
            if (!ShopRules.HasPattern(Mine, pattern))
            {
                foreach (var g in ShopRules.Of(GoodsKind.Pattern)) if (g.What == pattern) Locked(g.Price);
                return;
            }
            if (Job.Color(Zone) == 0) { Say("Choisis une cuve"); Sfx.Play2D(SoundId.MenuDenied); return; }
            Spray(Job.With(Zone, Job.Color(Zone), pattern));
        }

        void Clean()
        {
            if (Moving) return;
            Spray(Job.Unpainted);
            Say("Arme nettoyee");
        }

        void Spray(PaintJob job)
        {
            _said = -99f;
            ProgressFile.Do(p => { p.SetPaint(Weapon.ToString(), job); return true; });
            Sfx.Play2D(SoundId.PaintSpray);
        }

        // ---------- Dessiner ----------

        /// <summary>Ce qui reste à lire du mot du moment ; il passe à la suite au bout de deux secondes.</summary>
        string Word()
        {
            float t = Time.unscaledTime - _said;
            return t > 4.5f ? "" : _word.StartsWith("Verrouille") && t > 2f ? "A acheter au comptoir" : _word;
        }

        void Draw()
        {
            if (_here != null) PaintCoat.Set(_here.View, Mine.Look(Weapon.ToString()));
            var state = Weapon + "|" + Zone + "|" + Job.Raw + "|" + Word() + "|" + string.Join(",", Mine.Owned);
            if (state == _seen) return;
            _seen = state;
            for (int i = 0; i < Order.Length; i++)
                _names[i].color = _here == null || (_here.Zones >> (int)Order[i] & 1) == 0 ? Dull : Order[i] == Zone ? Hot : Engraved;
            int color = Job.Color(Zone), pattern = Job.Pattern(Zone);
            var l = _lights;
            l.Clear();
            l.Ink = SegmentPanel.Amber;
            int on = Array.IndexOf(Order, Zone);
            l.Glow(690f + on * 178f + 81.5f, 465f, 104f, 40f, new Color(0.42f, 0.13f, 0.010f), 0.0095f);
            l.Write(WeaponCatalog.Get(Weapon).DisplayName, 164f, 451f, 13, 20.5f);
            var word = Word();
            l.Write(word != "" ? word : color == 0 ? "Origine" : ShopRules.ColorName(color) + " - " + ShopRules.PatternName(pattern), 1100f, 534f, 22, 15.2f);
            for (int c = 0; c < ShopRules.ColorCount; c++)
            {
                var at = TankAt(c);
                bool has = ShopRules.HasColor(Mine, c);
                if (_lids[c] && _lids[c].activeSelf == has) _lids[c].SetActive(!has);
                l.Ink = SegmentPanel.Red;
                l.Write((c + 1).ToString("00"), at.x - 20f, at.y + 90.5f, 2, 10.5f, c == color);
                l.Ink = has ? SegmentPanel.Green : SegmentPanel.Red;
                l.Lamp(at.x + 36.5f, at.y + 99.5f, 5f);
            }
            // Une petite lumière ronde au fond de chaque cuve à lui, plus forte dans la cuve choisie : elle éclaire la peinture, donc elle en prend la couleur.
            for (int c = 0; c < ShopRules.ColorCount; c++)
            {
                if (!ShopRules.HasColor(Mine, c)) continue;
                var paint = c == 0 ? new Color(0.42f, 0.42f, 0.40f) : ShopRules.ColorOf(c);
                float power = c == color ? 0.85f : 0.42f;
                l.Glow(TankAt(c).x, TankAt(c).y, 40f, 40f, (paint + new Color(0.04f, 0.045f, 0.05f)) * power, 0.052f);
            }
            for (int n = 0; n < ShopRules.PatternCount; n++)
            {
                var at = PlateAt(n);
                bool has = ShopRules.HasPattern(Mine, n);
                if (has && (color == 0 || n != pattern)) continue;
                l.Ink = has ? SegmentPanel.Green : SegmentPanel.Red;
                l.Lamp(at.x + 76f, at.y + 12f, 5f);
                if (has) l.Glow(at.x + 77f, at.y + 43f, 100f, 62f, new Color(0.16f, 0.12f, 0.07f));
            }
            l.Show();
            _laser.SetFloat(ZoneId, (float)Zone);
            _laserMag.SetFloat(ZoneId, (float)Zone);
        }

        // ---------- Tapis ----------

        /// <summary>Départ lourd, arrêt sec qui rebondit un peu : part du trajet faite à cet instant.</summary>
        static float Travel(float t)
        {
            if (t <= 0f) return 0f;
            if (t >= Run) { float u = (t - Run) * 1000f; return 1f - 0.0045f * Mathf.Exp(-u / 70f) * Mathf.Sin(u / 19f); }
            float k = t / Run;
            return k < 0.5f ? 4f * k * k * k * 0.92f + 0.08f * k : 1f - Mathf.Pow(2f - 2f * k, 2.6f) * 0.5f;
        }

        void LateUpdate()
        {
            if (!Screen || _here == null) return;
            float t = Time.unscaledTime - _started;
            if (t < Run + 0.6f)
            {
                float way = _step * Way * Travel(t);
                Put(_here, way - _step * Way);
                if (_gone != null) Put(_gone, way);
                Slats.localPosition = new Vector3(Mathf.Repeat(way + Pitch * 0.5f, Pitch) - Pitch * 0.5f, Lane, 0f);
                if (!_landed && t >= Run)
                {
                    _landed = true;
                    if (_gone != null) Destroy(_gone.Root.gameObject);
                    _gone = null;
                    foreach (var r in _here.Lines) r.enabled = true;
                }
                // La machine encaisse l'arrêt ; la vue, elle, ne bouge jamais.
                float u = (t - Run) * 1000f, a = u < 0f ? 0f : Mathf.Exp(-u / 45f) * 0.003f;
                transform.localPosition = _rest + transform.localRotation * new Vector3(a * _step * Mathf.Cos(u / 16f) * transform.localScale.x, 0f, 0f);
                // Gyrophare, tant que ça roule.
                _lamp.Clear();
                if (t < Run + 0.2f)
                {
                    float beat = 0.12f + 0.88f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 1000f / 95f)), 2f);
                    _lamp.Glow(1556f, 6f, 150f, 150f, new Color(0.95f, 0.36f, 0.04f) * beat, 0.036f);
                }
                _lamp.Show();
            }
            if (!_late && Time.unscaledTime - _said > 2f || Time.unscaledTime - _said is float s && s > 4.5f && s < 4.7f) { _late = true; Draw(); }
            Follow();
        }

        /// <summary>Le laser et l'ombre se règlent d'après la place de l'arme et du tapis dans le monde.</summary>
        void Follow()
        {
            var view = _here.View.transform;
            var cuts = PaintCoat.CutsOf(_here.View);
            float world = view.lossyScale.x, mine = transform.lossyScale.x;
            foreach (var m in new[] { _laser, _laserMag })
            {
                m.SetMatrix(ToWeapon, view.worldToLocalMatrix);
                m.SetVector(Cuts, cuts);
                m.SetFloat(Wide, 0.0024f * mine);
            }
            _laser.SetFloat(Whole, -1f);
            _laserMag.SetFloat(Whole, (float)PaintZone.Magazine);
            var toMe = -transform.forward;
            var on = transform.TransformPoint(new Vector3(0f, Lane, Belt - 0.0012f));
            _shadow.SetVector(Plane, new Vector4(toMe.x, toMe.y, toMe.z, Vector3.Dot(on, toMe)));
            _shadow.SetVector(Slide, transform.right * 0.22f - transform.up * 0.30f);
            var along = transform.right;
            _shadow.SetVector(Ends, new Vector4(along.x, along.y, along.z, CounterBoard.Across * 0.0005f * mine));
            _shadow.SetVector(Middle, on);
        }

        void OnDestroy()
        {
            _lights?.Destroy();
            _lamp?.Destroy();
            foreach (var m in new[] { _laser, _laserMag, _shadow }) if (m) Destroy(m);
        }
    }
}
