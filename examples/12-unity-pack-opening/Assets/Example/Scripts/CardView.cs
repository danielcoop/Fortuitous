using System.Collections;
using Fortuitous.Opening;
using UnityEngine;

namespace PackOpening
{
    /// <summary>
    /// One card on the table. It flies to its slot face down, teases its rarity before it is turned,
    /// flips with an effect scaled to that rarity, and once face up tilts toward the cursor and can
    /// be picked up and dragged.
    /// </summary>
    public sealed class CardView : MonoBehaviour
    {
        public const float Width = 2.5f;
        public const float Height = 3.5f;

        private Material _face;
        private Material _back;
        private Material _halo;
        private Transform _pivot;
        private float _flash;
        private float _tease;
        private Vector3 _dragOffset;
        private bool _animating;

        public RevealedCard Card { get; private set; }

        public bool FaceUp { get; private set; }

        public bool Revealing { get; private set; }

        /// <summary>Where the card rests: set by the director's layout.</summary>
        public Vector3 HomePosition { get; set; }

        public Quaternion HomeRotation { get; set; } = Quaternion.identity;

        public bool Hovered { get; set; }

        public bool Dragging { get; private set; }

        /// <summary>Cursor offset over the card, -1..1 each way, for tilt.</summary>
        public Vector2 Pointer { get; set; }

        public static CardView Create(RevealedCard card, bool gloomwood, Vector3 position)
        {
            var go = new GameObject($"Card {card.Card.Id.Value}");
            go.transform.position = position;
            var view = go.AddComponent<CardView>();
            view.Card = card;
            view.HomePosition = position;

            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(Width, Height, 0.1f);

            view._pivot = new GameObject("pivot").transform;
            view._pivot.SetParent(go.transform, false);

            var rank = card.Rank;
            var color = Painter.RarityColor(rank);
            view._halo = Look.Mat(Look.Glow);
            view._halo.SetVector("_Inner", new Vector4(Width / 4.6f / 2f * 0.98f, Height / 5.8f / 2f * 0.98f, 0, 0));
            view._halo.SetFloat("_Falloff", 9f);
            view._halo.SetFloat("_Prismatic", card.IsSecret ? 1f : 0f);
            view._halo.SetColor("_Color", Color.clear);
            Look.Quad("halo", view._pivot, new Vector3(0, 0, 0.06f), new Vector2(Width + 2.1f, Height + 2.3f), view._halo);

            view._face = Look.Mat(Look.Card, Look.Face(card, gloomwood));
            view._face.SetFloat("_Holo", card.IsFoil || card.IsSecret ? 1f : 0f);
            view._face.SetFloat("_Sheen", rank >= 2 || card.IsFoil ? 0.6f + rank * 0.15f : 0f);
            view._face.SetFloat("_Prismatic", card.IsSecret ? 1f : 0f);
            var face = Look.Quad("face", view._pivot, Vector3.zero, new Vector2(Width, Height), view._face);

            view._back = Look.Mat(Look.Card, Look.Back);
            view._back.SetFloat("_Sheen", 0.35f);
            view._back.SetFloat("_Holo", 0.25f);
            var back = Look.Quad("back", view._pivot, new Vector3(0, 0, 0.004f), new Vector2(Width, Height), view._back);
            back.transform.localRotation = Quaternion.Euler(0, 180, 0);

            // Text sits on the face, in the plates the painter left for it. 716 px = 3.5 units.
            const float px = Height / Painter.LayoutHeight;
            var ft = face.transform.parent;
            var z = -0.003f;
            Vector3 At(float x, float y) => new Vector3((x - Painter.LayoutWidth / 2f) * px, (Painter.LayoutHeight / 2f - y) * px, z);
            var light = new Color(0.95f, 0.93f, 0.88f);
            var name = card.Card.Name;
            Look.Label(ft, name, At(40, 55), name.Length > 20 ? 0.15f : 0.18f, light, TextAnchor.MiddleLeft, FontStyle.Bold);
            Look.Label(ft, card.Design.TypeLine, At(40, 443), 0.12f, light, TextAnchor.MiddleLeft);
            Look.Label(ft, Look.Wrap(card.Design.Flavour, 34), At(256, 560), 0.12f, new Color(0.85f, 0.82f, 0.74f), TextAnchor.MiddleCenter, FontStyle.Italic);
            var variant = card.Card.Variant == null ? string.Empty : $"  ·  {card.Card.Variant.Value.Value.ToUpperInvariant()}";
            Look.Label(ft, $"{card.Number}  ·  {card.Card.Rarity.Value.ToUpperInvariant()}{variant}", At(40, 678), 0.1f,
                Color.Lerp(color, Color.black, 0.55f), TextAnchor.MiddleLeft, FontStyle.Bold);

            go.transform.rotation = Quaternion.Euler(0, 180, 0);
            view.HomeRotation = go.transform.rotation;
            return view;
        }

        private void Update()
        {
            var t = Time.time;
            var color = Painter.RarityColor(Card.Rank);

            // Face down, a rare-or-better card hints at itself: a pulse of its colour, stronger
            // the rarer it is, with a tremble for the top two tiers.
            var hint = !FaceUp && Card.Rank >= 2 ? (Card.Rank - 1) * 0.35f : 0f;
            var pulse = 0.5f + 0.5f * Mathf.Sin(t * (2.5f + Card.Rank));
            var halo = FaceUp ? 0.35f + Card.Rank * 0.25f + (Hovered ? 0.4f : 0) : hint * pulse + _tease;
            _halo.SetColor("_Color", Look.Hdr(color, halo * (Card.Rank == 0 && FaceUp ? 0.4f : 1f)));

            _flash = Mathf.Max(0, _flash - Time.unscaledDeltaTime * 2.5f);
            _face.SetFloat("_Flash", _flash);

            if (_animating)
            {
                return;
            }

            var lift = Hovered && FaceUp ? 1f : 0f;
            var target = HomePosition + new Vector3(0, lift * 0.25f, -lift * 1.2f);
            if (Dragging)
            {
                target = _dragOffset;
            }

            var tremble = !FaceUp && Card.Rank >= 3 ? 0.015f * (Card.Rank - 2) : 0f;
            target += new Vector3(Mathf.Sin(t * 37) * tremble, Mathf.Cos(t * 41) * tremble, 0);
            transform.position = Vector3.Lerp(transform.position, target, 1 - Mathf.Exp(-Time.deltaTime * (Dragging ? 18 : 9)));

            var rotation = HomeRotation;
            if (FaceUp && (Hovered || Dragging))
            {
                rotation *= Quaternion.Euler(Pointer.y * 16f, -Pointer.x * 20f, 0);
            }
            else if (!FaceUp)
            {
                rotation *= Quaternion.Euler(0, Mathf.Sin(t * 1.1f + HomePosition.x) * 4f, 0);
            }

            transform.rotation = Quaternion.Slerp(transform.rotation, rotation, 1 - Mathf.Exp(-Time.deltaTime * 10));
            var scale = Hovered && FaceUp ? 1.1f : 1f;
            transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * scale, 1 - Mathf.Exp(-Time.deltaTime * 10));
        }

        public void BeginDrag() => Dragging = FaceUp;

        public void DragTo(Vector3 world) => _dragOffset = world;

        public void EndDrag() => Dragging = false;

        /// <summary>Flies the card from <paramref name="from"/> to its slot, spinning in face down.</summary>
        public IEnumerator Deal(Vector3 from, float delay)
        {
            _animating = true;
            transform.position = from;
            transform.localScale = Vector3.one * 0.6f;
            for (var e = 0f; e < delay; e += Time.deltaTime)
            {
                yield return null;
            }

            var start = transform.position;
            var r0 = Quaternion.Euler(-70, 180, 0);
            var up = start + Vector3.up * 3.2f;
            for (var e = 0f; e < 0.75f; e += Time.deltaTime)
            {
                var k = Look.EaseOut(e / 0.75f);
                var arc = Vector3.Lerp(Vector3.Lerp(start, up, k), Vector3.Lerp(up, HomePosition, k), k);
                transform.position = arc;
                transform.rotation = Quaternion.Slerp(r0, HomeRotation, k) * Quaternion.Euler(0, 0, (1 - k) * 360);
                transform.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, k);
                yield return null;
            }

            transform.position = HomePosition;
            transform.rotation = HomeRotation;
            transform.localScale = Vector3.one;
            _animating = false;
        }

        /// <summary>
        /// Turns the card over. Commons flip quickly; the rarer the card, the longer the build-up,
        /// the bigger the burst. Mythics and secrets come forward, shake, slow time and flash.
        /// </summary>
        public IEnumerator Reveal(Director director)
        {
            if (FaceUp || Revealing)
            {
                yield break;
            }

            Revealing = true;
            _animating = true;
            var rank = Card.Rank;
            var color = Painter.RarityColor(rank);
            var big = rank >= 3;
            var start = transform.position;
            var stage = big ? director.SpotlightPoint : start + new Vector3(0, 0.3f, -0.8f);
            var faceUp = Quaternion.Euler(0, 0, 0);

            // Build-up: rare cards gather light; big ones come forward and shake.
            var buildUp = rank switch { 0 => 0f, 1 => 0.1f, 2 => 0.35f, 3 => 1.0f, _ => 1.5f };
            GameObject rays = null;
            Material raysMat = null;
            if (big)
            {
                director.BigRevealStarted(this);
                raysMat = Look.Mat(Look.Rays);
                raysMat.SetFloat("_Prismatic", Card.IsSecret ? 1f : 0f);
                raysMat.SetFloat("_Count", Card.IsSecret ? 13 : 9);
                raysMat.SetFloat("_Spin", 0.6f);
                raysMat.SetColor("_Color", Color.clear);
                rays = Look.Quad("rays", null, stage + new Vector3(0, 0, 1.2f), new Vector2(16, 16), raysMat);
            }

            for (var e = 0f; e < buildUp; e += Time.deltaTime)
            {
                var k = e / buildUp;
                _tease = k * (rank - 1) * 1.2f;
                if (big)
                {
                    var p = Vector3.Lerp(start, stage, Look.EaseInOut(Mathf.Min(1, k * 1.6f)));
                    var shake = k * k * 0.09f;
                    transform.position = p + new Vector3(Random.Range(-shake, shake), Random.Range(-shake, shake), 0);
                    transform.rotation = Quaternion.Euler(0, 180, Random.Range(-shake, shake) * 40);
                    transform.localScale = Vector3.one * (1 + k * 0.25f);
                    raysMat.SetColor("_Color", Look.Hdr(color, k * 0.9f));
                    director.Rig.Shake(Time.deltaTime * k * 0.8f);
                }
                else
                {
                    transform.position = Vector3.Lerp(start, stage, Look.EaseOut(k));
                }

                yield return null;
            }

            if (big)
            {
                Time.timeScale = 0.35f;
            }

            // The flip.
            var flipFrom = transform.rotation;
            var lifted = transform.position;
            var flipTime = big ? 0.45f : 0.32f;
            var landed = false;
            for (var e = 0f; e < flipTime; e += Time.deltaTime)
            {
                var k = Look.EaseInOut(e / flipTime);
                transform.rotation = Quaternion.Slerp(flipFrom, faceUp, k) * Quaternion.Euler(Mathf.Sin(k * Mathf.PI) * -20f, 0, 0);
                transform.position = Vector3.Lerp(lifted, big ? stage : stage, k) + new Vector3(0, Mathf.Sin(k * Mathf.PI) * 0.5f, 0);
                if (!landed && k > 0.5f)
                {
                    landed = true;
                    FaceUp = true;
                    Land(director, rank, color);
                }

                yield return null;
            }

            transform.rotation = faceUp;
            _tease = 0;

            if (big)
            {
                // Hold the moment, then let time run again.
                for (var e = 0f; e < 0.55f; e += Time.unscaledDeltaTime)
                {
                    Time.timeScale = Mathf.Lerp(0.35f, 1f, e / 0.55f);
                    yield return null;
                }

                Time.timeScale = 1f;
                director.Shot(Card.IsSecret ? "secret" : "mythic");
                for (var e = 0f; e < 1.2f; e += Time.deltaTime)
                {
                    yield return null;
                }

                Fader.Fade(rays, raysMat, "_Color", 0.9f);
            }

            // Back to the slot, face up.
            HomeRotation = Quaternion.identity;
            var from = transform.position;
            var s0 = transform.localScale.x;
            for (var e = 0f; e < 0.45f; e += Time.deltaTime)
            {
                var k = Look.EaseOut(e / 0.45f);
                transform.position = Vector3.Lerp(from, HomePosition, k);
                transform.localScale = Vector3.one * Mathf.Lerp(s0, 1f, k);
                yield return null;
            }

            transform.localScale = Vector3.one;
            Revealing = false;
            _animating = false;
            director.RevealFinished(this);
        }

        private void Land(Director director, int rank, Color color)
        {
            var power = rank switch { 0 => 0.1f, 1 => 0.25f, 2 => 0.55f, 3 => 0.85f, _ => 1f };
            _flash = rank >= 2 ? 0.8f + rank * 0.4f : 0.4f;
            Fx.Burst(transform.position + new Vector3(0, 0, -0.3f), color, power, Card.IsSecret);
            if (rank >= 1)
            {
                Fx.Ring(transform.position, color, power);
            }

            director.Rig.Shake(0.1f + power * 0.55f);
            director.Rig.Punch(rank >= 2 ? power : 0f);
            director.Rig.BloomBoost = rank >= 3 ? 4f : rank * 0.6f;
            if (rank >= 3)
            {
                director.Flash(Card.IsSecret ? 1f : 0.75f, color);
            }

            var badges = _pivot.Find("badges");
            if (badges == null)
            {
                var parent = new GameObject("badges").transform;
                parent.SetParent(_pivot, false);
                if (Card.IsNew)
                {
                    Look.Label(parent, "NEW", new Vector3(Width / 2 - 0.15f, Height / 2 + 0.22f, -0.05f), 0.22f,
                        new Color(0.45f, 1f, 0.6f), TextAnchor.MiddleRight, FontStyle.Bold, 2.5f);
                }

                if (Card.IsFoil)
                {
                    Look.Label(parent, "FOIL", new Vector3(-Width / 2 + 0.15f, Height / 2 + 0.22f, -0.05f), 0.22f,
                        new Color(0.75f, 0.9f, 1f), TextAnchor.MiddleLeft, FontStyle.Bold, 2.2f);
                }

                if (Card.Opened.UpgradeSource == UpgradeSource.Pity)
                {
                    Look.Label(parent, "BAD-LUCK PROTECTION", new Vector3(0, -Height / 2 - 0.22f, -0.05f), 0.15f,
                        color, TextAnchor.MiddleCenter, FontStyle.Bold, 2f);
                }
                else if (Card.Opened.UpgradeTier > 0)
                {
                    Look.Label(parent, Card.Opened.UpgradeTier > 1 ? "DOUBLE UPGRADE" : "UPGRADE", new Vector3(0, -Height / 2 - 0.22f, -0.05f), 0.15f,
                        color, TextAnchor.MiddleCenter, FontStyle.Bold, 2f);
                }
            }
        }

        /// <summary>Clears the table: the card shrinks and streaks off toward the collection counter.</summary>
        public IEnumerator Collect(Vector3 target, float delay)
        {
            _animating = true;
            for (var e = 0f; e < delay; e += Time.deltaTime)
            {
                yield return null;
            }

            var start = transform.position;
            var r0 = transform.rotation;
            for (var e = 0f; e < 0.5f; e += Time.deltaTime)
            {
                var k = Look.EaseInOut(e / 0.5f);
                transform.position = Vector3.Lerp(start, target, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 1.5f;
                transform.rotation = r0 * Quaternion.Euler(0, 0, k * 40);
                transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.1f, k);
                yield return null;
            }

            Fx.Burst(target, Painter.RarityColor(Card.Rank), 0.05f);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            // Every label owns a material registered for font rebuilds; let them all go.
            foreach (var text in GetComponentsInChildren<TextMesh>(true))
            {
                var m = text.GetComponent<MeshRenderer>().sharedMaterial;
                Look.Forget(m);
                Destroy(m);
            }

            Destroy(_face);
            Destroy(_back);
            Destroy(_halo);
        }
    }
}
