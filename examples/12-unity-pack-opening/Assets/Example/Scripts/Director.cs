using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace PackOpening
{
    /// <summary>
    /// Runs the experience: choose a booster, charge and tear it, reveal the cards, admire them, go
    /// again. Owns input, the HUD and the unattended demo (<c>-demo</c>), which plays two openings
    /// and saves a screenshot at each stage.
    /// </summary>
    public sealed class Director : MonoBehaviour
    {
        private enum Stage { Pack, Opening, Revealing, Done, Clearing }

        private static readonly Vector3 PackPosition = new Vector3(0, 1.9f, 0);
        private static readonly Vector3 RowCentre = new Vector3(0, 1.75f, 0);

        /// <summary>Two rows of five: commons and the first uncommon above, the rest below.</summary>
        private const int Columns = 5;
        private const float ColumnStep = 2.8f;
        private const float RowStep = 4.25f;

        /// <summary>Where the camera looks while the cards are out: a little below the rows' centre.</summary>
        private static readonly Vector3 TableFocus = RowCentre + new Vector3(0, -0.15f, 0);
        private const float TableDistance = 17.8f;

        private readonly List<CardView> _cards = new List<CardView>();
        private GameState _game;
        private GameObject _backdrop;
        private PackView _pack;
        private Stage _stage;
        private string _setId = "gloomwood";
        private OpeningInfo _last;
        private CardView _hovered;
        private CardView _dragged;
        private Vector2 _pressAt;
        private bool _bigReveal;
        private float _flash;
        private Color _flashColor = Color.white;
        private bool _revealingAll;

        // The demo drives the same input paths as a player would.
        private bool _demo;
        private Vector2? _demoPointer;
        private bool _demoHold;
        private ulong? _seedOverride;
        private string _shots;
        private int _shot;

        public CameraRig Rig { get; private set; }

        /// <summary>Where a big reveal is staged: between the row and the camera.</summary>
        public Vector3 SpotlightPoint => RowCentre + new Vector3(0, 0.25f, -4.2f);

        private Vector2 Pointer => _demoPointer ?? (Vector2)Input.mousePosition;

        private void Start()
        {
            _game = new GameState();
            Rig = CameraRig.Create(Backdrop.PostProcessing());

            var args = Environment.GetCommandLineArgs();
            _demo = args.Contains("-demo");
            var shotsAt = Array.IndexOf(args, "-shots");
            _shots = shotsAt >= 0 && shotsAt + 1 < args.Length
                ? args[shotsAt + 1]
                : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screens"));

            BuildSet(_setId);
            Rig.Frame(PackPosition, 9.5f, 38f, snap: true);

            if (_demo)
            {
                Directory.CreateDirectory(_shots);
                StartCoroutine(Demo());
            }
        }

        // ------------------------------------------------------------------ stages

        private void BuildSet(string setId)
        {
            _setId = setId;
            if (_backdrop != null)
            {
                Destroy(_backdrop);
            }

            if (_pack != null)
            {
                Destroy(_pack.gameObject);
            }

            var gloomwood = setId == "gloomwood";
            _backdrop = Backdrop.Build(gloomwood);
            _pack = PackView.Create(_game.SetName(setId), gloomwood, PackPosition + new Vector3(0, 0, 0));
            StartCoroutine(PackEntrance(_pack));
            _stage = Stage.Pack;
            Rig.OrbitEnabled = false;
            Rig.Frame(PackPosition, 9.5f, 38f);
        }

        private static IEnumerator PackEntrance(PackView pack)
        {
            var t = pack.transform;
            for (var e = 0f; e < 0.7f && t != null; e += Time.deltaTime)
            {
                t.localScale = Vector3.one * Look.Overshoot(e / 0.7f);
                yield return null;
            }

            if (t != null)
            {
                t.localScale = Vector3.one;
            }
        }

        private IEnumerator Open()
        {
            _stage = Stage.Opening;
            _last = _game.Open(_setId, _seedOverride);
            _seedOverride = null;
            var gloomwood = _setId == "gloomwood";

            // The pack is decided; paint its faces on worker threads while the wrapper tears.
            Look.Prepare(_last.Cards, gloomwood);
            Shot("charged");

            yield return _pack.Tear(Rig);
            Shot("torn");
            while (!Look.Ready(_last.Cards))
            {
                yield return null;
            }

            var n = _last.Cards.Count;
            var mouth = _pack.Mouth;
            for (var i = 0; i < n; i++)
            {
                var card = CardView.Create(_last.Cards[i], gloomwood, mouth);
                Place(card, i, n, fanned: true);
                _cards.Add(card);
                StartCoroutine(card.Deal(mouth, 0.08f + i * 0.11f));
            }

            Rig.Frame(TableFocus, TableDistance, 38f);
            StartCoroutine(_pack.Discard());
            _pack = null;

            for (var e = 0f; e < 0.9f + n * 0.11f; e += Time.deltaTime)
            {
                yield return null;
            }

            _stage = Stage.Revealing;
        }

        /// <summary>
        /// Lays a card out in its row, in slot order: a gentle fan per row while face down, straight
        /// lines after.
        /// </summary>
        private static void Place(CardView card, int i, int n, bool fanned)
        {
            var row = i / Columns;
            var rows = (n + Columns - 1) / Columns;
            var inRow = Mathf.Min(Columns, n - row * Columns);
            var c = i % Columns - (inRow - 1) / 2f;
            var y = ((rows - 1) / 2f - row) * RowStep;
            card.HomePosition = RowCentre + new Vector3(c * ColumnStep, y + (fanned ? -c * c * 0.1f : 0), fanned ? Mathf.Abs(c) * 0.05f : 0);
            if (!card.FaceUp)
            {
                card.HomeRotation = Quaternion.Euler(0, 180, c * 4f);
            }
        }

        private IEnumerator RevealAll()
        {
            if (_revealingAll)
            {
                yield break;
            }

            _revealingAll = true;
            foreach (var card in _cards.Where(c => !c.FaceUp && !c.Revealing).OrderBy(c => c.Card.Rank).ThenBy(c => c.Card.IsFoil ? 1 : 0).ToList())
            {
                while (_bigReveal)
                {
                    yield return null;
                }

                StartCoroutine(card.Reveal(this));
                var wait = card.Card.Rank >= 3 ? 0.1f : 0.32f;
                for (var e = 0f; e < wait; e += Time.deltaTime)
                {
                    yield return null;
                }
            }

            _revealingAll = false;
        }

        public void BigRevealStarted(CardView card) => _bigReveal = true;

        public void RevealFinished(CardView card)
        {
            if (card.Card.Rank >= 3)
            {
                _bigReveal = false;
            }

            if (_stage == Stage.Revealing && _cards.All(c => c.FaceUp && !c.Revealing))
            {
                _stage = Stage.Done;
                for (var i = 0; i < _cards.Count; i++)
                {
                    Place(_cards[i], i, _cards.Count, fanned: false);
                }

                Rig.OrbitEnabled = true;
            }
        }

        private IEnumerator NextPack(string setId)
        {
            _stage = Stage.Clearing;
            Rig.OrbitEnabled = false;
            Rig.ResetOrbit();
            var target = Rig.Camera.ViewportToWorldPoint(new Vector3(0.93f, 0.88f, 8f));
            for (var i = 0; i < _cards.Count; i++)
            {
                StartCoroutine(_cards[i].Collect(target, i * 0.07f));
            }

            _cards.Clear();
            Look.TrimFaces(Array.Empty<string>());
            for (var e = 0f; e < 0.8f; e += Time.deltaTime)
            {
                yield return null;
            }

            BuildSet(setId);
        }

        public void Flash(float amount, Color color)
        {
            _flash = amount;
            _flashColor = Color.Lerp(color, Color.white, 0.6f);
        }

        // ------------------------------------------------------------------ input

        private void Update()
        {
            _flash = Mathf.Max(0, _flash - Time.unscaledDeltaTime * 2.2f);
            var ray = Rig.Camera.ScreenPointToRay(Pointer);
            Physics.Raycast(ray, out var hit, 100f);

            if (Input.GetKeyDown(KeyCode.Escape) && !Application.isEditor)
            {
                Application.Quit();
            }

            if (Input.GetKeyDown(KeyCode.P))
            {
                _game.Protection = !_game.Protection;
            }

            if (Input.GetKeyDown(KeyCode.R))
            {
                Rig.ResetOrbit();
            }

            switch (_stage)
            {
                case Stage.Pack:
                    UpdatePack(hit);
                    break;
                case Stage.Revealing:
                case Stage.Done:
                    UpdateCards(ray, hit);
                    break;
            }
        }

        private void UpdatePack(RaycastHit hit)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1) && _setId != "gloomwood")
            {
                BuildSet("gloomwood");
                return;
            }

            if (Input.GetKeyDown(KeyCode.Alpha2) && _setId != "skyreach")
            {
                BuildSet("skyreach");
                return;
            }

            var over = hit.collider != null && hit.collider.GetComponent<PackView>() == _pack;
            _pack.Hovered = over || _demoHold;
            var screen = Rig.Camera.WorldToScreenPoint(_pack.transform.position);
            _pack.Pointer = new Vector2(
                Mathf.Clamp((Pointer.x - screen.x) / (Screen.height * 0.3f), -1, 1),
                Mathf.Clamp((Pointer.y - screen.y) / (Screen.height * 0.3f), -1, 1));

            var held = _demoHold || Input.GetKey(KeyCode.Space) || (over && Input.GetMouseButton(0) && !MouseOverHud());
            var charge = _pack.Charge + (held ? Time.deltaTime / 0.9f : -Time.deltaTime * 1.6f);
            _pack.SetCharge(charge);
            Rig.Shake(held ? Time.deltaTime * charge * 0.25f : 0);
            if (charge >= 1f)
            {
                StartCoroutine(Open());
            }
        }

        private void UpdateCards(Ray ray, RaycastHit hit)
        {
            var card = hit.collider != null ? hit.collider.GetComponent<CardView>() : null;
            if (_dragged != null)
            {
                card = _dragged;
            }

            if (_hovered != card)
            {
                if (_hovered != null)
                {
                    _hovered.Hovered = false;
                }

                _hovered = card;
            }

            if (card != null)
            {
                card.Hovered = true;
                var local = card.transform.InverseTransformPoint(hit.point);
                card.Pointer = new Vector2(Mathf.Clamp(local.x / (CardView.Width / 2), -1, 1), Mathf.Clamp(local.y / (CardView.Height / 2), -1, 1));
            }

            if (Input.GetMouseButtonDown(0) && !MouseOverHud())
            {
                _pressAt = Pointer;
                if (card != null && !card.FaceUp && !_bigReveal)
                {
                    StartCoroutine(card.Reveal(this));
                }
                else if (card != null && card.FaceUp && !card.Revealing)
                {
                    _dragged = card;
                    card.BeginDrag();
                }
            }

            if (_dragged != null)
            {
                // Drag on a plane in front of the row, so a held card rides above the others.
                var plane = new Plane(Vector3.forward, RowCentre + new Vector3(0, 0, -1.8f));
                if (plane.Raycast(ray, out var enter))
                {
                    _dragged.DragTo(ray.GetPoint(enter));
                }

                if (!Input.GetMouseButton(0))
                {
                    _dragged.EndDrag();
                    _dragged = null;
                }
            }

            if (Input.GetKeyDown(KeyCode.Space) && _stage == Stage.Revealing)
            {
                StartCoroutine(RevealAll());
            }

            if (_stage == Stage.Done && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)))
            {
                StartCoroutine(NextPack(_setId));
            }
        }

        // ------------------------------------------------------------------ HUD

        private GUIStyle _title, _text, _small, _button, _hint, _tip;
        private Texture2D _panel;
        private readonly List<Rect> _hudRects = new List<Rect>();

        private bool MouseOverHud()
        {
            var p = new Vector2(Pointer.x, Screen.height - Pointer.y);
            return _hudRects.Any(r => r.Contains(p));
        }

        private void Styles()
        {
            if (_title != null)
            {
                return;
            }

            _panel = new Texture2D(1, 1);
            _panel.SetPixel(0, 0, new Color(0.02f, 0.03f, 0.05f, 0.62f));
            _panel.Apply();
            var scale = Mathf.Max(1f, Screen.height / 900f);
            _title = new GUIStyle(GUI.skin.label) { fontSize = (int)(30 * scale), fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.9f, 0.7f) } };
            _text = new GUIStyle(GUI.skin.label) { fontSize = (int)(16 * scale), normal = { textColor = new Color(0.92f, 0.94f, 0.96f) }, richText = true };
            _small = new GUIStyle(_text) { fontSize = (int)(13 * scale), normal = { textColor = new Color(0.7f, 0.75f, 0.8f) } };
            _hint = new GUIStyle(_text) { fontSize = (int)(19 * scale), alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(1, 1, 1, 0.9f) } };
            _tip = new GUIStyle(_text) { wordWrap = true, padding = new RectOffset(14, 14, 10, 10) };
            _button = new GUIStyle(GUI.skin.button) { fontSize = (int)(16 * scale), fontStyle = FontStyle.Bold, fixedHeight = 38 * scale };
        }

        private void Panel(Rect r)
        {
            GUI.DrawTexture(r, _panel);
            _hudRects.Add(r);
        }

        private void OnGUI()
        {
            Styles();
            _hudRects.Clear();
            var s = Mathf.Max(1f, Screen.height / 900f);

            if (_flash > 0)
            {
                GUI.color = new Color(_flashColor.r, _flashColor.g, _flashColor.b, Mathf.Clamp01(_flash));
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }

            // Title and set choice.
            Panel(new Rect(18 * s, 14 * s, 270 * s, 70 * s));
            GUI.Label(new Rect(28 * s, 18 * s, 600 * s, 44 * s), "FORTUITOUS", _title);
            GUI.Label(new Rect(30 * s, 56 * s, 600 * s, 24 * s), "pack opening  ·  example 12  ·  Unity", _small);
            if (_stage == Stage.Pack)
            {
                var r = new Rect(28 * s, 92 * s, 380 * s, 46 * s);
                _hudRects.Add(r);
                GUI.enabled = _setId != "gloomwood";
                if (GUI.Button(new Rect(r.x, r.y, 180 * s, 40 * s), "1 · Gloomwood", _button))
                {
                    BuildSet("gloomwood");
                }

                GUI.enabled = _setId != "skyreach";
                if (GUI.Button(new Rect(r.x + 190 * s, r.y, 180 * s, 40 * s), "2 · Skyreach", _button))
                {
                    BuildSet("skyreach");
                }

                GUI.enabled = true;
            }

            // Collection and protection.
            var stats = new Rect(Screen.width - 330 * s, 18 * s, 310 * s, 128 * s);
            Panel(stats);
            GUI.Label(new Rect(stats.x + 16 * s, stats.y + 10 * s, 290 * s, 24 * s), $"<b>{_game.PacksOpened}</b> pack{(_game.PacksOpened == 1 ? "" : "s")}   ·   <b>{_game.TotalCards}</b> cards", _text);
            GUI.Label(new Rect(stats.x + 16 * s, stats.y + 36 * s, 290 * s, 24 * s), $"Collection  <b>{_game.Unique}</b> / {_game.Pullable} printings", _text);
            if (GUI.Button(new Rect(stats.x + 14 * s, stats.y + 74 * s, 282 * s, 40 * s),
                    _game.Protection ? "Duplicate protection: ON  (P)" : "Duplicate protection: off  (P)", _button))
            {
                _game.Protection = !_game.Protection;
            }

            // Bad-luck counters for the current booster.
            var meters = _game.PityMeters(_setId);
            var pity = new Rect(20 * s, Screen.height - (40 + meters.Count * 46) * s, 330 * s, (24 + meters.Count * 46) * s);
            Panel(pity);
            GUI.Label(new Rect(pity.x + 16 * s, pity.y + 8 * s, 300 * s, 22 * s), "BAD-LUCK PROTECTION", _small);
            for (var i = 0; i < meters.Count; i++)
            {
                var m = meters[i];
                var y = pity.y + (30 + i * 46) * s;
                GUI.Label(new Rect(pity.x + 16 * s, y, 300 * s, 22 * s),
                    $"<b>{m.Tier}</b>  {m.Odds} {Below(m.Tier)}s  ·  sure within {m.Threshold - m.Misses} more", _text);
                var bar = new Rect(pity.x + 16 * s, y + 24 * s, 296 * s, 8 * s);
                GUI.color = new Color(1, 1, 1, 0.15f);
                GUI.DrawTexture(bar, Texture2D.whiteTexture);
                GUI.color = Painter.RarityColor(m.Tier == "secret" ? 4 : 3);
                GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * m.Misses / m.Threshold, bar.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }

            // The last opening's provenance: enough to replay it.
            if (_last != null)
            {
                var record = _last.Result.ReplayRecord;
                var r = new Rect(Screen.width - 430 * s, Screen.height - 74 * s, 410 * s, 56 * s);
                Panel(r);
                GUI.Label(new Rect(r.x + 14 * s, r.y + 6 * s, 390 * s, 22 * s), $"seed <b>{_last.Seed}</b>", _small);
                GUI.Label(new Rect(r.x + 14 * s, r.y + 28 * s, 390 * s, 22 * s), $"{record?.AlgorithmId}  ·  content {record?.ContentId}", _small);
            }

            // What to do now.
            var hint = _stage switch
            {
                Stage.Pack => "Click and hold the pack to tear it open  ·  or hold Space",
                Stage.Revealing => "Click a card to turn it  ·  Space reveals the rest",
                Stage.Done => "Drag cards around  ·  right-drag to orbit  ·  scroll to zoom  ·  Space for the next pack",
                _ => string.Empty,
            };
            GUI.Label(new Rect(0, Screen.height - 120 * s, Screen.width, 30 * s), hint, _hint);
            if (_stage == Stage.Done)
            {
                var b = new Rect(Screen.width / 2f - 130 * s, Screen.height - 84 * s, 260 * s, 44 * s);
                _hudRects.Add(b);
                if (GUI.Button(b, "Open another pack", _button))
                {
                    StartCoroutine(NextPack(_setId));
                }
            }

            // Hovered card: what it is and how the engine produced it.
            if (_hovered != null && _hovered.FaceUp && !_hovered.Revealing)
            {
                var card = _hovered.Card;
                // Beside the card, on the side facing the middle of the screen.
                var w = 340 * s;
                var centre = Rig.Camera.WorldToScreenPoint(_hovered.transform.position);
                var leftSide = centre.x > Screen.width / 2f;
                var edge = Rig.Camera.WorldToScreenPoint(_hovered.transform.TransformPoint(new Vector3((leftSide ? -1 : 1) * CardView.Width * 0.55f, 0, 0)));
                var x = Mathf.Clamp(leftSide ? edge.x - w - 8 * s : edge.x + 8 * s, 10, Screen.width - w - 10);

                var text = $"<b>{card.Card.Name}</b>\n{card.Card.Rarity.Value}{(card.IsFoil ? " · foil" : "")}  ·  {card.Number}\n" +
                    $"{card.Provenance()}\nOwned ×{_game.CountOf(card.Card.Id)}{(card.IsNew ? "  ·  new to the collection" : "")}";
                var h = _tip.CalcHeight(new GUIContent(text), w);
                var r = new Rect(x, Mathf.Clamp(Screen.height - centre.y - h / 2, 10, Screen.height - h - 10), w, h);
                GUI.DrawTexture(r, _panel);
                GUI.Label(r, text, _tip);
            }
        }

        /// <summary>The tier a tier's odds are counted in: a mythic is one rare in N, a secret one mythic in N.</summary>
        private static string Below(string tier) => tier == "secret" ? "mythic" : "rare";

        // ------------------------------------------------------------------ demo

        /// <summary>Saves a screenshot when running with -demo.</summary>
        public void Shot(string name)
        {
            if (_demo)
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(_shots, $"{++_shot:D2}-{_setId}-{name}.png"));
            }
        }

        private static IEnumerator Wait(float seconds)
        {
            for (var e = 0f; e < seconds; e += Time.unscaledDeltaTime)
            {
                yield return null;
            }
        }

        private IEnumerator Demo()
        {
            var runs = new[] { ("gloomwood", 3), ("skyreach", 4) };
            for (var run = 0; run < runs.Length; run++)
            {
                var (setId, minRank) = runs[run];
                if (_setId != setId)
                {
                    BuildSet(setId);
                }

                yield return Wait(2f);
                _seedOverride = _game.FindSeed(setId, minRank);
                var centre = Rig.Camera.WorldToScreenPoint(PackPosition);
                _demoPointer = new Vector2(centre.x + Screen.height * 0.12f, centre.y + Screen.height * 0.08f);
                yield return Wait(1f);
                Shot("pack");

                _demoHold = true;
                while (_stage == Stage.Pack)
                {
                    yield return null;
                }

                _demoHold = false;
                _demoPointer = new Vector2(10, 10);
                while (_stage != Stage.Revealing)
                {
                    yield return null;
                }

                yield return Wait(0.8f);
                Shot("dealt");
                StartCoroutine(RevealAll());
                while (_stage != Stage.Done)
                {
                    yield return null;
                }

                yield return Wait(1.5f);
                var best = _cards.OrderByDescending(c => c.Card.Rank).First();
                var at = Rig.Camera.WorldToScreenPoint(best.HomePosition + new Vector3(0.6f, 0.8f, 0));
                _demoPointer = new Vector2(at.x, at.y);
                yield return Wait(1.2f);
                Shot("grid");
                _demoPointer = new Vector2(10, 10);

                if (run + 1 < runs.Length)
                {
                    StartCoroutine(NextPack(runs[run + 1].Item1));
                    while (_stage != Stage.Pack)
                    {
                        yield return null;
                    }
                }
            }

            yield return Wait(0.5f);
            Debug.Log($"[example-demo] {_shot} screenshots in {_shots}");
            Application.Quit(0);
        }
    }
}
