using System.Collections;
using UnityEngine;

namespace PackOpening
{
    /// <summary>
    /// The booster: a puffy foil wrapper built as a mesh, which floats, follows the cursor, shudders
    /// as it is charged, and tears across the top.
    /// </summary>
    public sealed class PackView : MonoBehaviour
    {
        public const float Width = 2.7f;
        public const float Height = 3.9f;

        /// <summary>Where the tear runs, as a fraction of the height from the bottom.</summary>
        private const float TearAt = 0.86f;

        private Transform _body;
        private Transform _top;
        private Material _foil;
        private Material _glow;
        private GameObject _glowQuad;
        private Color _tint;
        private float _charge;
        private bool _torn;
        private Vector3 _home;

        public float Charge => _charge;

        /// <summary>Set by the director: whether the cursor is over the pack.</summary>
        public bool Hovered { get; set; }

        /// <summary>Normalised cursor offset from the pack, for tilt.</summary>
        public Vector2 Pointer { get; set; }

        public static PackView Create(string setName, bool gloomwood, Vector3 position)
        {
            var go = new GameObject("Pack");
            go.transform.position = position;
            var pack = go.AddComponent<PackView>();
            pack._home = position;
            pack._tint = gloomwood ? new Color(0.5f, 1f, 0.7f) : new Color(1f, 0.85f, 0.5f);
            pack._foil = Look.Mat(Look.Foil, Painter.PackArt(gloomwood));
            pack._foil.SetColor("_Tint", pack._tint);

            pack._body = pack.Piece("body", -1f, TearAt * 2 - 1);
            pack._top = pack.Piece("top", TearAt * 2 - 1, 1f);

            var collider = go.AddComponent<BoxCollider>();
            collider.size = new Vector3(Width, Height, 0.6f);

            pack._glow = Look.Mat(Look.Glow);
            pack._glow.SetVector("_Inner", new Vector4(0.27f, 0.32f, 0, 0));
            pack._glow.SetFloat("_Falloff", 7f);
            pack._glow.SetColor("_Color", Color.clear);
            pack._glowQuad = Look.Quad("glow", go.transform, new Vector3(0, 0, 0.3f), new Vector2(Width * 2.2f, Height * 1.9f), pack._glow);

            var trim = gloomwood ? new Color(0.95f, 0.82f, 0.5f) : new Color(1f, 0.93f, 0.7f);
            var front = -0.27f;
            Look.Label(pack._body, setName.ToUpperInvariant(), new Vector3(0, Height * 0.34f, front), 0.36f, trim, style: FontStyle.Bold, boost: 1.6f);
            Look.Label(pack._body, "BOOSTER", new Vector3(0, Height * 0.255f, front), 0.17f, Color.white);
            Look.Label(pack._body, "10 CARDS  ·  FORTUITOUS", new Vector3(0, -Height * 0.36f, front - 0.04f), 0.13f, trim);
            return pack;
        }

        /// <summary>One piece of the wrapper: a pillow-shaped slice between two heights (-1..1).</summary>
        private Transform Piece(string name, float y0, float y1)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = Pillow(y0, y1);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = _foil;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        private static Mesh Pillow(float y0, float y1)
        {
            const int nx = 28;
            var ny = Mathf.Max(4, Mathf.RoundToInt(40 * (y1 - y0) / 2f));
            var vertices = new Vector3[(nx + 1) * (ny + 1) * 2];
            var uvs = new Vector2[vertices.Length];
            var triangles = new int[nx * ny * 12];
            var half = (nx + 1) * (ny + 1);
            for (var side = 0; side < 2; side++)
            {
                for (var j = 0; j <= ny; j++)
                {
                    for (var i = 0; i <= nx; i++)
                    {
                        float x = -1 + 2f * i / nx, y = Mathf.Lerp(y0, y1, (float)j / ny);
                        var bulge = 0.24f * Mathf.Sqrt(Mathf.Max(0, (1 - Mathf.Pow(x, 4)) * (1 - Mathf.Pow(y, 10))));
                        bulge *= 1 + 0.04f * Mathf.Sin(x * 13 + y * 7);
                        var v = side * half + j * (nx + 1) + i;
                        vertices[v] = new Vector3(x * Width / 2, y * Height / 2, side == 0 ? -bulge : bulge);
                        uvs[v] = new Vector2(side == 0 ? (x + 1) / 2 : (1 - x) / 2, (y + 1) / 2);
                    }
                }
            }

            var t = 0;
            for (var side = 0; side < 2; side++)
            {
                for (var j = 0; j < ny; j++)
                {
                    for (var i = 0; i < nx; i++)
                    {
                        var a = side * half + j * (nx + 1) + i;
                        int b = a + 1, c = a + nx + 1, d = c + 1;
                        if (side == 0)
                        {
                            triangles[t++] = a; triangles[t++] = c; triangles[t++] = b;
                            triangles[t++] = b; triangles[t++] = c; triangles[t++] = d;
                        }
                        else
                        {
                            triangles[t++] = a; triangles[t++] = b; triangles[t++] = c;
                            triangles[t++] = b; triangles[t++] = d; triangles[t++] = c;
                        }
                    }
                }
            }

            var mesh = new Mesh { vertices = vertices, uv = uvs, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Charging: 0..1, drives shudder, foil glow and the halo.</summary>
        public void SetCharge(float charge) => _charge = Mathf.Clamp01(charge);

        private void Update()
        {
            if (_torn)
            {
                return;
            }

            var t = Time.time;
            var c = _charge;
            var shudder = c * c * 0.08f;
            var tiltX = -Pointer.y * 18f;
            var tiltY = Pointer.x * 22f;
            var idle = Hovered ? 0.3f : 1f;
            var target = Quaternion.Euler(
                tiltX + Mathf.Sin(t * 0.9f) * 4f * idle + Random.Range(-1f, 1f) * c * c * 6,
                tiltY + Mathf.Sin(t * 0.6f) * 14f * idle,
                Mathf.Sin(t * 0.7f) * 3f * idle + Random.Range(-1f, 1f) * c * c * 5);
            transform.rotation = Quaternion.Slerp(transform.rotation, target, 1 - Mathf.Exp(-Time.deltaTime * 6));
            transform.position = _home + new Vector3(
                Random.Range(-shudder, shudder),
                Mathf.Sin(t * 1.3f) * 0.12f + Random.Range(-shudder, shudder) + (Hovered ? 0.1f : 0),
                Hovered ? -0.25f - c * 0.6f : 0);
            transform.localScale = Vector3.one * (1 + c * 0.05f + (Hovered ? 0.03f : 0));

            _foil.SetFloat("_Charge", c);
            var pulse = 0.6f + 0.4f * Mathf.Sin(t * 3);
            var glow = Look.Hdr(_tint, 0.25f * pulse + c * 2.5f);
            _glow.SetColor("_Color", glow);
        }

        /// <summary>The top tears away, light pours out, and the body drops. Yields while it plays.</summary>
        public IEnumerator Tear(CameraRig rig)
        {
            _torn = true;
            var seam = transform.TransformPoint(new Vector3(0, (TearAt - 0.5f) * Height, 0));

            rig.Shake(0.7f);
            rig.Punch(0.6f);
            rig.BloomBoost = 2.5f;
            Fx.Burst(seam, _tint, 0.85f);
            Fx.Ring(seam, _tint, 0.8f);

            var rays = Look.Mat(Look.Rays);
            rays.SetColor("_Color", Look.Hdr(_tint, 1.6f));
            rays.SetFloat("_Count", 11);
            rays.SetFloat("_Spin", 1.2f);
            var raysQuad = Look.Quad("rays", null, seam + new Vector3(0, 0, 0.4f), new Vector2(14, 14), rays);

            var topStart = _top.localPosition;
            var spin = new Vector3(Random.Range(-200, -120), Random.Range(-90, 90), Random.Range(-260, -160));
            for (var e = 0f; e < 1.1f; e += Time.deltaTime)
            {
                var k = e / 1.1f;
                _top.localPosition = topStart + new Vector3(k * 4.5f, Look.EaseOut(k) * 3.2f - k * k * 5f, -k * 2f);
                _top.localRotation = Quaternion.Euler(spin * k);
                rays.SetColor("_Color", Look.Hdr(_tint, 1.6f * (1 - k * 0.5f)));
                raysQuad.transform.localScale = Vector3.one * (8 + k * 10);
                _glow.SetColor("_Color", Look.Hdr(_tint, 3f * (1 - k)));
                yield return null;
            }

            _top.gameObject.SetActive(false);
            Fader.Fade(raysQuad, rays, "_Color", 0.8f);
        }

        /// <summary>After the cards are out, the empty wrapper falls away.</summary>
        public IEnumerator Discard()
        {
            var start = transform.position;
            var r0 = transform.rotation;
            for (var e = 0f; e < 0.9f; e += Time.deltaTime)
            {
                var k = e / 0.9f;
                transform.position = start + new Vector3(0, -k * k * 9f, k * 1.5f);
                transform.rotation = r0 * Quaternion.Euler(k * 50, 0, k * 25);
                yield return null;
            }

            Destroy(gameObject);
        }

        /// <summary>The point the cards leave the pack from, in world space.</summary>
        public Vector3 Mouth => transform.TransformPoint(new Vector3(0, (TearAt - 0.5f) * Height - 0.3f, 0));
    }
}
