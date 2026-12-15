using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace PackOpening
{
    /// <summary>
    /// Shaders, shared textures and small factories for the things every view builds: quads,
    /// labels, materials. Initialised once by <see cref="Bootstrap"/>, whose serialised shader
    /// references are also what keeps the shaders in a player build.
    /// </summary>
    public static class Look
    {
        private static readonly List<Material> TextMaterials = new List<Material>();
        private static readonly Dictionary<string, Texture2D> Faces = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Task<Painter.Canvas>> Painting = new Dictionary<string, Task<Painter.Canvas>>();

        public static Shader Card { get; private set; }
        public static Shader Glow { get; private set; }
        public static Shader Rays { get; private set; }
        public static Shader Sky { get; private set; }
        public static Shader Layer { get; private set; }
        public static Shader Foil { get; private set; }
        public static Shader Particle { get; private set; }

        public static Font Font { get; private set; }
        public static Texture2D Dot { get; private set; }
        public static Texture2D Glint { get; private set; }
        public static Texture2D Back { get; private set; }

        private static Shader _text;

        public static void Init(Bootstrap b)
        {
            Card = b.card;
            Glow = b.glow;
            Rays = b.rays;
            Sky = b.sky;
            Layer = b.layer;
            Foil = b.foil;
            Particle = b.particle;
            _text = b.text;

            Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // A dynamic font adds glyphs on demand and rebuilds its texture when it does, which can
            // leave labels built earlier with stale glyphs. Ask for everything the game prints up front.
            var glyphs = new System.Text.StringBuilder("—·×'’");
            for (var c = ' '; c <= '~'; c++)
            {
                glyphs.Append(c);
            }

            foreach (var style in new[] { FontStyle.Normal, FontStyle.Bold, FontStyle.Italic })
            {
                Font.RequestCharactersInTexture(glyphs.ToString(), 96, style);
            }
            Font.textureRebuilt += font =>
            {
                foreach (var m in TextMaterials)
                {
                    m.mainTexture = font.material.mainTexture;
                }
            };

            Dot = Painter.Dot();
            Glint = Painter.Glint();
            Back = Painter.CardBack();
        }

        /// <summary>
        /// Starts painting the faces of an opening on worker threads. Called the moment a pack is
        /// opened, so the faces are ready by the time the wrapper has torn.
        /// </summary>
        public static void Prepare(IEnumerable<RevealedCard> cards, bool gloomwood)
        {
            foreach (var card in cards)
            {
                var id = card.Card.Id.Value;
                if (!Faces.ContainsKey(id) && !Painting.ContainsKey(id))
                {
                    var c = card;
                    Painting[id] = Task.Run(() => Painter.CardFace(id, c.Design, c.Rank, c.IsFoil, gloomwood));
                }
            }
        }

        public static bool Ready(IEnumerable<RevealedCard> cards) =>
            cards.All(c => Faces.ContainsKey(c.Card.Id.Value)
                || (Painting.TryGetValue(c.Card.Id.Value, out var task) && task.IsCompleted));

        /// <summary>One face texture per printing: taken from the painting started by <see cref="Prepare"/>.</summary>
        public static Texture2D Face(RevealedCard card, bool gloomwood)
        {
            var id = card.Card.Id.Value;
            if (Faces.TryGetValue(id, out var face))
            {
                return face;
            }

            if (!Painting.TryGetValue(id, out var task))
            {
                Prepare(new[] { card }, gloomwood);
                task = Painting[id];
            }

            Painting.Remove(id);
            face = task.Result.ToTexture(id);
            Faces[id] = face;
            return face;
        }

        /// <summary>
        /// Faces are 1024 × 1432 with mipmaps, about 8 MB each. Keeps the cache to the ones on the
        /// table plus a few, so a long session does not grow without bound.
        /// </summary>
        public static void TrimFaces(IEnumerable<string> keep)
        {
            if (Faces.Count <= 24)
            {
                return;
            }

            var kept = new HashSet<string>(keep);
            foreach (var id in Faces.Keys.Where(k => !kept.Contains(k)).ToList())
            {
                Object.Destroy(Faces[id]);
                Faces.Remove(id);
            }
        }

        public static Material Mat(Shader shader, Texture texture = null)
        {
            var m = new Material(shader);
            if (texture != null)
            {
                m.mainTexture = texture;
            }

            return m;
        }

        /// <summary>A quad facing -z (towards the camera), without a collider.</summary>
        public static GameObject Quad(string name, Transform parent, Vector3 position, Vector2 size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = new Vector3(size.x, size.y, 1);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        /// <summary>
        /// A line of text in the world, <paramref name="height"/> units tall per line.
        /// <paramref name="boost"/> above 1 makes it glow through bloom.
        /// </summary>
        public static TextMesh Label(Transform parent, string text, Vector3 position, float height, Color color,
            TextAnchor anchor = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal, float boost = 1f)
        {
            var go = new GameObject("label");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var t = go.AddComponent<TextMesh>();
            t.font = Font;
            t.fontSize = 96;
            t.characterSize = height * 10f / 96f;
            t.anchor = anchor;
            t.alignment = anchor == TextAnchor.MiddleLeft || anchor == TextAnchor.UpperLeft || anchor == TextAnchor.LowerLeft
                ? TextAlignment.Left
                : anchor == TextAnchor.MiddleRight || anchor == TextAnchor.UpperRight || anchor == TextAnchor.LowerRight
                    ? TextAlignment.Right
                    : TextAlignment.Center;
            t.fontStyle = style;
            t.color = color;
            t.text = text;

            var m = new Material(_text) { mainTexture = Font.material.mainTexture };
            m.SetFloat("_Boost", boost);
            TextMaterials.Add(m);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return t;
        }

        /// <summary>Breaks text into lines of at most <paramref name="width"/> characters.</summary>
        public static string Wrap(string text, int width)
        {
            var lines = new List<string>();
            var line = string.Empty;
            foreach (var word in text.Split(' '))
            {
                if (line.Length > 0 && line.Length + 1 + word.Length > width)
                {
                    lines.Add(line);
                    line = word;
                }
                else
                {
                    line = line.Length == 0 ? word : line + " " + word;
                }
            }

            lines.Add(line);
            return string.Join("\n", lines);
        }

        public static void Forget(Material m) => TextMaterials.Remove(m);

        /// <summary>Easing used for most motion: fast out, gentle in.</summary>
        public static float EaseOut(float t) => 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);

        public static float EaseInOut(float t)
        {
            t = Mathf.Clamp01(t);
            return t < 0.5f ? 4 * t * t * t : 1 - Mathf.Pow(-2 * t + 2, 3) / 2;
        }

        /// <summary>Overshoots and settles: for pops and landings.</summary>
        public static float Overshoot(float t)
        {
            t = Mathf.Clamp01(t);
            const float c1 = 1.70158f, c3 = c1 + 1;
            return 1 + c3 * Mathf.Pow(t - 1, 3) + c1 * Mathf.Pow(t - 1, 2);
        }

        public static Color Hdr(Color c, float intensity) => new Color(c.r * intensity, c.g * intensity, c.b * intensity, 1f);
    }
}
