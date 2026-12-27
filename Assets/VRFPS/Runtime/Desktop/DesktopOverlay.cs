using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using VRFPS.Net;

namespace VRFPS.Desktop
{
    /// <summary>Par-dessus l'image du joueur clavier-souris : messages, cœur, état de la connexion. Ni nom d'arme, ni balles, ni mode : ils se lisent sur l'arme.</summary>
    public class DesktopOverlay : MonoBehaviour
    {
        public DesktopPlayer Player;
        GUIStyle _text, _center, _big, _small;
        readonly CompassBar _compass = new CompassBar();
        readonly OverlayFilm _film = new OverlayFilm();
        FilmLook _look;
        Camera _eye;

        void Awake() => useGUILayout = false; // tout est placé à la main : pas de passe de mise en page

        void OnDestroy() { _compass.Dispose(); _film.Dispose(); if (_heart) Destroy(_heart); if (_shade) Destroy(_shade); }

        void OnGUI()
        {
            if (!Player || UI.LoadingScreen.Covering || UI.CameraStart.Blank || FlatMenu.IsOpen) return;
            float unit = Mathf.Max(12f, Screen.height / (TouchControls.Wanted ? 30f : 48f)); // un téléphone se lit de plus loin que sa taille
            _text ??= new GUIStyle(GUI.skin.label) { richText = false, wordWrap = false };
            _center ??= new GUIStyle(_text) { alignment = TextAnchor.MiddleCenter };
            _big ??= new GUIStyle(_center) { fontStyle = FontStyle.Bold };
            _text.fontSize = _center.fontSize = Mathf.RoundToInt(unit * 0.8f);

            float w = Screen.width, h = Screen.height;
            var nm = NetworkManager.Singleton;
            if (!Player.Ready)
            {
                bool host = nm && nm.IsServer;
                Label(new Rect(0f, h * 0.5f - unit, w, unit * 2f), host ? "Démarrage…" : "Connexion à la partie…", _center);
                return;
            }
            var hud = VRFPS.UI.MatchHud.Current;
            if (hud && !hud.Shown) hud = null;
            bool falls = Combat.CameraBreak.Active; // sa caméra tombe : plus que la date et son numéro
            if (falls) hud = null;
            bool compass = !falls && (hud || !Player.Pointing);
            // Ce que la caméra « incruste » est filmé avec le reste : boussole, date, cœur, manche.
            if (!_look) _look = Player.GetComponent<FilmLook>();
            float filmed = _look ? _look.Weight : 0f;
            bool film = filmed > 0.01f && Event.current.type == EventType.Repaint && _film.Begin();
            if (compass)
            {
                if (!_eye) _eye = Camera.main;
                var eye = _eye ? new Pose(_eye.transform.position, _eye.transform.rotation) : Player.Eye;
                var safe = Screen.safeArea;
                _compass.Draw(new Rect(safe.x, h - safe.yMax, safe.width, safe.height), unit, TouchControls.Wanted, eye, hud, Player.MarkedPlaces);
            }
            // Au doigt, la règle prend le haut : la date descend dessous, sauf quand c'est la règle qui descend sous les boutons.
            if (Preferences.Film && (!Player.Pointing || Player.Riding)) ShowStamp(w, h, unit, TouchControls.Wanted && compass && !_compass.Lowered ? _compass.Bottom + unit * 0.3f : unit * (TouchControls.Wanted ? 0.5f : 1.5f));
            var under = new Rect(0f, _compass.Bottom + unit * (TouchControls.Wanted ? 1.8f : 0.3f), w, unit * 1.5f);
            // À terre, son bilan est plus bas, sous « Retour dans… » : c'est là qu'il regarde.
            if (hud) _compass.Strong(hud.Down ? new Rect(0f, h * 0.22f + unit * 3f, w, unit * 1.5f) : under, hud.Under, unit * (hud.Down ? 1.1f : 0.9f), true, 46f);
            if (!falls) if (!Player.Frozen || (Combat.HeartBeat.Local && Combat.HeartBeat.Local.State != Core.HeartState.Beats)) ShowHealth(w, h, unit);
            bool board = hud && hud.Board.Count > 0;
            if (board) ShowBoard(hud, w, h, unit);
            // « Ennemi abattu » : au-dessus du point visé, entre deux grésillements, courbé par l'objectif. Il laisse la place aux annonces de la manche.
            bool downed = Player.DownedShown is string && !board && !(hud && (hud.Down || hud.Big.Length > 0));
            if (downed) ShowDowned(Player.DownedShown.ToUpperInvariant(), w, h, OverlayFilm.Before(DownedHeight, film ? filmed : 0f) * h);
            if (Urban.CassetteHunt.Flash is string tape)
            {
                Fill(new Rect(0f, h * 0.40f, w, unit * 5.4f), new Color(0.02f, 0.025f, 0.02f, 0.62f));
                _big.fontSize = Mathf.RoundToInt(unit * 1.9f);
                Label(new Rect(0f, h * 0.40f + unit * 0.4f, w, unit * 2.4f), "DONNÉES EXTRAITES", _big);
                Label(new Rect(0f, h * 0.40f + unit * 2.7f, w, unit * 2.4f), tape, _big);
            }
            if (film) _film.End(filmed, board || Urban.CassetteHunt.Flash != null ? 0.9f : hud && hud.Down ? 0.45f : (under.yMax + unit * 2f) / h, unit * 7f / h, DownedHeight - DownedBand, downed ? DownedHeight + DownedBand : 0f, Player.DownedCrackle);
            // Aucun réticule, sur aucune plateforme : pour viser, il faut mettre en joue, comme au casque.
            if (Player.Toast == null && Player.InThrow.HasValue) { if (!TouchControls.Wanted) Label(new Rect(0f, h * 0.62f, w, unit * 2f), Player.PinOut ? KeyMap.NameOf(Core.GameKey.Fire) + "  lancer" : KeyMap.NameOf(Core.GameKey.Aim) + "  goupille", _center); }
            else if (Player.Toast == null && Player.Raising) { if (!Player.Hauling) Label(new Rect(0f, h * 0.62f, w, unit * 2f), "recule pour le traîner", _center); }
            else if (Player.Toast == null && Player.CanRaise) { if (!TouchControls.Wanted) Label(new Rect(0f, h * 0.62f, w, unit * 2f), PressTo("relever"), _center); }
            else if (Player.Toast == null && Player.CanTake) Label(new Rect(0f, h * 0.62f, w, unit * 2f), TouchControls.Wanted ? Player.TakeWhat : PressTo(Player.TakeWhat), _center);
            else if (Player.Toast == null && Player.AimedScreen) Label(new Rect(0f, h * 0.62f, w, unit * 2f), TouchControls.Wanted ? "OUVRIR" : PressTo("ouvrir"), _center);
            else if (Player.Toast == null && !TouchControls.Wanted && Player.DoorHint is string door) Label(new Rect(0f, h * 0.62f, w, unit * 2f), PressTo(door), _center);
            else if (Player.Toast == null && !TouchControls.Wanted && !Player.Nailing && Player.CanNail) Label(new Rect(0f, h * 0.62f, w, unit * 2f), PressTo("clouer"), _center);
            if (Player.Toast is string toast) Label(new Rect(0f, h * 0.62f, w, unit * 2f), toast, _center);
            if (Player.Bagging) ShowBag(w, h, unit);
            else if (Player.Inspecting) ShowInspect(w, h);
            else if (Player.Reloading) ShowReload(w, h, unit);
            else if (Player.Filling) ShowFilling(w, h, unit);
            else if (!TouchControls.Wanted && Cursor.lockState != CursorLockMode.Locked) Label(new Rect(0f, h * 0.55f, w, unit * 2f), "Cliquer pour jouer", _center);
            if (MatchStatus.Line.Length > 0) Label(new Rect(0f, unit * 8f, w, unit * 1.6f), MatchStatus.Line, _center);
            if (!hud && Training.Current && !Player.Frozen)
            {
                var (line, count) = Training.Current.Words();
                float top = Mathf.Max(_compass.Bottom, unit * 2f) + unit * (TouchControls.Wanted ? 2.4f : 1.6f);
                var row = new Rect(0f, top, w, unit * 1.9f);
                _compass.Strong(row, line, unit * 1.15f, true, TouchControls.Wanted ? 36f : 42f);
                _compass.Strong(new Rect(0f, top + unit * 1.8f, w, unit * 1.2f), count, unit * 0.72f, true, 34f);
                Training.Current.Zone = new Rect(w * 0.3f, top - unit * 0.5f, w * 0.4f, unit * 4f);
            }
            if (hud)
            {
                _big.fontSize = Mathf.RoundToInt(unit * 1.5f);
                Label(new Rect(0f, h * 0.22f, w, unit * 3f), hud.Big, _big);
            }
        }

        /// <summary>Milieu du message à l'écran, demi-hauteur de sa bande et taille des lettres, en part de la hauteur.</summary>
        const float DownedHeight = 0.26f, DownedBand = 0.075f, DownedSize = 0.0644f;
        GUIStyle _tape;
        Texture2D _shade;

        /// <summary>Le message dans la police du numéro de caméra, lettre à lettre (chasse fixe un peu élargie), sur une bande assombrie qui se perd sur les bords.</summary>
        void ShowDowned(string line, float w, float h, float y)
        {
            _tape ??= new GUIStyle(_center) { font = Resources.Load<Font>(VRFPS.UI.TapeLook.FontPath), fontStyle = FontStyle.Normal, padding = new RectOffset(), clipping = TextClipping.Overflow };
            _tape.fontSize = Mathf.RoundToInt(h * DownedSize);
            float step = _tape.fontSize * 0.56f, x = (w - step * line.Length) * 0.5f, tall = h * DownedBand * 2f, wide = h * 1.7f;
            if (!_shade) _shade = VRFPS.UI.TapeLook.Band();
            var was = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.44f);
            GUI.DrawTexture(new Rect((w - wide) * 0.5f, y - tall * 0.5f, wide, tall), _shade);
            GUI.color = was;
            for (int i = 0; i < line.Length; i++)
                if (line[i] != ' ') Label(new Rect(x + i * step, y - tall * 0.5f, step, tall), Letter(line[i]), _tape, s_bone);
        }

        static readonly Color s_bone = new Color(0.914f, 0.894f, 0.847f);
        static readonly System.Collections.Generic.Dictionary<char, string> s_letters = new System.Collections.Generic.Dictionary<char, string>();
        static string Letter(char c) => s_letters.TryGetValue(c, out var s) ? s : s_letters[c] = c.ToString();

        GUIStyle _cell;

        /// <summary>Fin de manche : le tableau, comme incrusté par la caméra.</summary>
        void ShowBoard(VRFPS.UI.MatchHud hud, float w, float h, float unit)
        {
            _cell ??= new GUIStyle(_text) { fontStyle = FontStyle.Bold };
            int rows = hud.Board.Count + 1;
            float line = Mathf.Min(unit * 1.55f, h * 0.46f / (rows + 2)), wide = Mathf.Min(w * 0.8f, line * 27f), x = (w - wide) * 0.5f, y = h * 0.33f, pad = line * 0.8f;
            _cell.fontSize = Mathf.RoundToInt(line * 0.66f);
            Fill(new Rect(x - pad, y - pad * 0.5f, wide + pad * 2f, line * (rows + (hud.Best.Length > 0 ? 1.6f : 0f)) + pad), new Color(0.02f, 0.025f, 0.02f, 0.62f));
            void Row(int i, System.Func<int, string> cell, Color color)
            {
                for (int c = 0; c < VRFPS.UI.MatchHud.Columns.Length; c++)
                {
                    float to = VRFPS.UI.MatchHud.Edges[c], from = c == 0 ? 0f : VRFPS.UI.MatchHud.Edges[c - 1];
                    _cell.alignment = c == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
                    Tinted(new Rect(x + from * wide, y + i * line, (to - from) * wide, line), cell(c), color);
                }
            }
            Row(0, c => VRFPS.UI.MatchHud.Columns[c], new Color(0.72f, 0.77f, 0.74f));
            Fill(new Rect(x, y + line - 1f, wide, 1f), new Color(0.72f, 0.77f, 0.74f, 0.6f));
            for (int i = 0; i < hud.Board.Count; i++) { var r = hud.Board[i]; Row(i + 1, c => VRFPS.UI.MatchHud.Cell(r, c), r.Mine ? Amber : Color.white); }
            if (hud.Best.Length == 0) return;
            float foot = y + (rows + 0.5f) * line;
            _cell.alignment = TextAnchor.MiddleLeft;
            Tinted(new Rect(x, foot, wide, line), "MEILLEUR MOMENT", new Color(0.72f, 0.77f, 0.74f));
            _cell.alignment = TextAnchor.MiddleRight;
            Tinted(new Rect(x, foot, wide, line), hud.Best, Color.white);
        }

        void Tinted(Rect r, string s, Color color)
        {
            _cell.normal.textColor = Color.black;
            GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), s, _cell);
            _cell.normal.textColor = color;
            GUI.Label(r, s, _cell);
        }

        float _fineSince;
        Material _heart;

        /// <summary>
        /// Le cœur en bas à gauche, discret quand tout va bien : la gravité se voit à sa forme et à sa couleur. Ni plaques, ni bandages :
        /// ils se voient sur soi. Au doigt, sous le manche, au ras du bord.
        /// </summary>
        void ShowHealth(float w, float h, float unit)
        {
            float health = Player.HealthShare;
            if (health < 0.995f || Player.CareShare > 0f) _fineSince = Time.time;
            float strong = Mathf.Lerp(1f, 0.75f, (Time.time - _fineSince - 2.5f) / 1.5f);
            var safe = Screen.safeArea;
            bool touch = TouchControls.Wanted;
            float x = touch ? safe.xMin + unit * 2f : unit * 2f, wide = unit * 9f, trace = unit * (touch ? 1.5f : 2.1f);
            float y = touch ? h - safe.yMin - unit * 0.5f - trace : h - unit * 1.2f - trace; // haut du tracé
            if (Event.current.type == EventType.Repaint && Combat.HeartBeat.Local is Combat.HeartBeat heart && heart)
            {
                if (!_heart) _heart = Combat.HeartBeat.Look(wide / trace, 0.05f, 0.42f);
                heart.Paint(_heart, strong);
                Graphics.DrawTexture(new Rect(x, y, wide, trace), Texture2D.whiteTexture, _heart);
            }
        }

        static int s_takeCode;
        static string s_take;

        static string s_takeWhat;

        /// <summary>« E  prendre », avec la touche choisie.</summary>
        static string PressTo(string what)
        {
            int code = KeyMap.Now[Core.GameKey.Interact];
            if (s_take == null || code != s_takeCode || what != s_takeWhat) s_take = KeyMap.NameOf(s_takeCode = code, Keyboard.current) + "  " + (s_takeWhat = what);
            return s_take;
        }

        string _stamp;
        int _stampSecond = -1, _stampCamera;

        /// <summary>Incrustation de la caméra portée : point rouge qui bat, date et heure. En haut à droite ; au doigt, entre le sac et le milieu.</summary>
        void ShowStamp(float w, float h, float unit, float y)
        {
            var now = System.DateTime.Now.AddSeconds(-Combat.DeathTape.Behind); // ce qu'on revoit a sa propre heure
            if (now.Second != _stampSecond || Core.CameraTag.Now != _stampCamera) { (_stampSecond, _stampCamera) = (now.Second, Core.CameraTag.Now); _stamp = now.ToString("yyyy-MM-dd  HH:mm:ss") + $"\n{Core.CameraTag.Text}   VRFPS"; }
            _small ??= new GUIStyle(_text) { alignment = TextAnchor.UpperLeft, font = Resources.Load<Font>(VRFPS.UI.TapeLook.FontPath), fontStyle = FontStyle.Normal };
            _small.fontSize = Mathf.RoundToInt(unit * (TouchControls.Wanted ? 0.55f : 0.72f));
            float wide = _small.fontSize * 12.5f, dot = _small.fontSize * 0.6f;
            var safe = Screen.safeArea;
            float x = TouchControls.Wanted ? safe.xMin + 0.60f * safe.height : w - wide - unit * 2f;
            if (now.Millisecond < 600) Fill(new Rect(x - dot * 1.7f, y + _small.fontSize * 0.42f, dot, dot), new Color(0.9f, 0.08f, 0.05f, 0.95f));
            Label(new Rect(x, y, wide, unit * 2.4f), _stamp, _small);
        }

        static readonly string[] OpticNames = { "", "Point rouge", "Holographique", "Lunette x4", "Lunette x8", "Vision nocturne", "Thermique", "Silencieux", "Lampe", "Laser" };
        public static string NameOf(Core.Optic o) => (int)o < OpticNames.Length ? OpticNames[(int)o] : o.ToString();

        void ShowInspect(float w, float h)
        {
            var at = Event.current.mousePosition;
            var choices = Player.InspectChoices();
            var mounted = Player.MountedRect();
            var muffler = Player.MufflerRect();
            if (muffler is Rect mr && mr.Contains(at) || !mounted.HasValue) mounted = muffler;
            var side = Player.SideRect();
            if (side is Rect sr && sr.Contains(at) || !mounted.HasValue) mounted = side;
            bool on = mounted.HasValue && mounted.Value.Contains(at);
            for (int i = 0; i < choices.Count; i++)
            {
                var r = DesktopPlayer.ChoiceRect(i, choices.Count, w, h);
                bool over = r.Contains(at) && Player.Dragged == null;
                Fill(r, over ? new Color(0.85f, 0.55f, 0.15f, 0.9f) : new Color(0.08f, 0.09f, 0.1f, 0.8f));
                Label(r, NameOf(choices[i].optic) + (choices[i].count > 1 ? $"  x{choices[i].count}" : ""), _center);
            }
            if (Player.Dragged != null) { if (Player.OverWeapon && Player.WeaponRect() is Rect gun) Frame(gun, Amber); }
            else if (on) Frame(mounted.Value, Amber);
            if (choices.Count == 0 && !mounted.HasValue) Label(new Rect(0f, h * 0.755f, w, h * 0.05f), "Aucun accessoire dans l'inventaire", _center);
        }

        void ShowBag(float w, float h, float unit)
        {
            if (Player.BagEmpty) Label(new Rect(0f, h * 0.86f, w, h * 0.05f), "Inventaire vide", _center);
            if (Player.BagLabel is string name) Label(new Rect(Player.Pointer.x - w * 0.25f, Player.Pointer.y - unit * 2.2f, w * 0.5f, unit * 1.6f), name, _center);
        }

        static readonly Color Amber = new Color(1f, 0.7f, 0.25f, 0.95f);

        /// <summary>Rechargement : la pièce à attraper, et les chargeurs qu'il reste.</summary>
        void ShowReload(float w, float h, float unit)
        {
            var step = Player.Step;
            var stock = Player.Stock();
            bool shells = Player.LoadsShells;
            var kinds = Player.StockMags();
            float beat = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 6f);
            var lit = new Color(Amber.r, Amber.g, Amber.b, beat);
            for (int i = 0; i < stock.Count; i++)
            {
                var r = DesktopPlayer.StockRect(i, stock.Count, w, h);
                Fill(r, new Color(0.08f, 0.09f, 0.1f, 0.8f));
                // Un petit chargeur (ou une cartouche) dessiné, et ses balles.
                float bw = r.width * (shells ? 0.34f : 0.42f), bh = r.height * 0.56f;
                if (!shells && kinds[i].type == Core.AmmoType.RifleDrum) bw = r.width * 0.8f;
                if (!shells && kinds[i].type == Core.AmmoType.RifleShort) bh *= 0.5f;
                var body = new Rect(r.center.x - bw * 0.5f, r.y + r.height * 0.08f, bw, bh);
                Fill(body, shells ? new Color(0.62f, 0.16f, 0.10f) : new Color(0.36f, 0.38f, 0.40f));
                Fill(shells ? new Rect(body.x, body.yMax - bh * 0.24f, bw, bh * 0.24f) : new Rect(body.x + bw * 0.12f, body.y - 3f, bw * 0.76f, 5f), new Color(0.85f, 0.66f, 0.32f));
                if (!shells) Label(new Rect(r.x, r.yMax - r.height * 0.32f, r.width, r.height * 0.3f), stock[i].ToString(), _center);
                if (i == 0 && step == ReloadStep.Insert && !Player.PointerHeld) Frame(r, lit);
            }
            if (Player.HeldMagRect() is Rect held && !Player.PointerHeld) Frame(held, lit);
            if (Player.StepRect() is Rect target && (step != ReloadStep.Insert || Player.PointerHeld)) Frame(target, lit);
        }

        /// <summary>Boîte et chargeur : ce qu'il faut attraper, puis où le poser ; les balles déjà dedans.</summary>
        void ShowFilling(float w, float h, float unit)
        {
            var lit = new Color(Amber.r, Amber.g, Amber.b, 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 6f));
            if ((Player.RoundHeld ? Player.MagazineRect() : Player.BoxRect()) is Rect r) Frame(r, lit);
            if (Player.FillLine is string line) Label(new Rect(0f, h * 0.86f, w, unit * 1.6f), line, _center);
        }

        static void Frame(Rect m, Color c)
        {
            Fill(new Rect(m.x, m.y, m.width, 2f), c);
            Fill(new Rect(m.x, m.yMax, m.width, 2f), c);
            Fill(new Rect(m.x, m.y, 2f, m.height), c);
            Fill(new Rect(m.xMax, m.y, 2f, m.height), c);
        }

        static void Fill(Rect r, Color c)
        {
            var was = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = was;
        }

        /// <summary>Texte blanc ombré, lisible sur le ciel comme dans le noir.</summary>
        static void Label(Rect r, string s, GUIStyle style) => Label(r, s, style, Color.white);

        static void Label(Rect r, string s, GUIStyle style, Color color)
        {
            style.normal.textColor = Color.black;
            GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), s, style);
            style.normal.textColor = color;
            GUI.Label(r, s, style);
        }
    }
}
