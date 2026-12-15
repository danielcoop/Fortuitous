using UnityEngine;

namespace PackOpening
{
    /// <summary>Particle effects, built in code: bursts for reveals and tears, ambient life for the backdrops.</summary>
    public static class Fx
    {
        private static Material _dot;
        private static Material _glint;

        private static Material DotMaterial => _dot ? _dot : _dot = Material(Look.Dot, 2.5f);

        private static Material GlintMaterial => _glint ? _glint : _glint = Material(Look.Glint, 4f);

        private static Material Material(Texture texture, float boost)
        {
            var m = Look.Mat(Look.Particle, texture);
            m.SetFloat("_Boost", boost);
            return m;
        }

        private static ParticleSystem Create(string name, Vector3 position, bool glint)
        {
            var go = new GameObject(name);
            go.transform.position = position;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = glint ? GlintMaterial : DotMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        private static Gradient Fade(Color a, Color b)
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(a, 0.25f), new GradientColorKey(b, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.5f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        /// <summary>A one-shot explosion of sparks. <paramref name="power"/> 0..1 scales everything.</summary>
        public static void Burst(Vector3 position, Color color, float power, bool prismatic = false)
        {
            var count = (int)Mathf.Lerp(30, 260, power);
            var sparks = Create("burst", position, true);
            var main = sparks.main;
            main.duration = 0.2f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.2f + power);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f + power * 9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f + power * 0.25f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            main.gravityModifier = 0.35f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;
            main.startColor = prismatic
                ? new ParticleSystem.MinMaxGradient(Rainbow())
                : new ParticleSystem.MinMaxGradient(Look.Hdr(color, 1.5f), Look.Hdr(Color.Lerp(color, Color.white, 0.6f), 2f));
            if (prismatic)
            {
                main.startColor = new ParticleSystem.MinMaxGradient(Rainbow()) { mode = ParticleSystemGradientMode.RandomColor };
            }

            var emission = sparks.emission;
            emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.4f;

            var drag = sparks.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 2.2f;

            var col = sparks.colorOverLifetime;
            col.enabled = true;
            col.color = Fade(Color.white, Color.white);

            var size = sparks.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 1, 1, 0));

            sparks.Play();

            // A soft flash of light at the centre, and a slower cloud of motes for the big ones.
            var bloom = Create("burst-glow", position, false);
            var bm = bloom.main;
            bm.duration = 0.1f;
            bm.loop = false;
            bm.startLifetime = 0.5f + power * 0.4f;
            bm.startSpeed = 0;
            bm.startSize = 2.5f + power * 6f;
            bm.startColor = Look.Hdr(color, 0.6f + power);
            bm.stopAction = ParticleSystemStopAction.Destroy;
            var be = bloom.emission;
            be.rateOverTime = 0;
            be.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            var bc = bloom.colorOverLifetime;
            bc.enabled = true;
            bc.color = Fade(Color.white, Color.white);
            var bs = bloom.sizeOverLifetime;
            bs.enabled = true;
            bs.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 0.4f, 1, 1.2f));
            bloom.Play();

            if (power > 0.5f)
            {
                var motes = Create("burst-motes", position, false);
                var mm = motes.main;
                mm.duration = 0.3f;
                mm.loop = false;
                mm.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 3f);
                mm.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 3f);
                mm.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
                mm.gravityModifier = -0.05f;
                mm.stopAction = ParticleSystemStopAction.Destroy;
                mm.startColor = prismatic
                    ? new ParticleSystem.MinMaxGradient(Rainbow()) { mode = ParticleSystemGradientMode.RandomColor }
                    : new ParticleSystem.MinMaxGradient(Look.Hdr(color, 2f));
                var me = motes.emission;
                me.rateOverTime = 0;
                me.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(count / 2)) });
                var ms = motes.shape;
                ms.shapeType = ParticleSystemShapeType.Sphere;
                ms.radius = 1.2f;
                var noise = motes.noise;
                noise.enabled = true;
                noise.strength = 0.8f;
                noise.frequency = 0.6f;
                var mc = motes.colorOverLifetime;
                mc.enabled = true;
                mc.color = Fade(Color.white, Color.white);
                motes.Play();
            }
        }

        /// <summary>An expanding ring of light, for the moment a card lands face up.</summary>
        public static void Ring(Vector3 position, Color color, float power)
        {
            var ring = Create("ring", position, false);
            var main = ring.main;
            main.duration = 0.1f;
            main.loop = false;
            main.startLifetime = 0.7f;
            main.startSpeed = 6f + power * 8f;
            main.startSize = 0.25f;
            main.stopAction = ParticleSystemStopAction.Destroy;
            main.startColor = Look.Hdr(color, 2.5f);
            var emission = ring.emission;
            emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(60 + power * 80)) });
            var shape = ring.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.1f;
            shape.radiusThickness = 0f;
            shape.rotation = Vector3.zero;
            var drag = ring.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 4f;
            var col = ring.colorOverLifetime;
            col.enabled = true;
            col.color = Fade(color, color);
            ring.Play();
        }

        /// <summary>Endless drifting lights: fireflies in the forest, sunlit motes in the sky.</summary>
        public static ParticleSystem Ambient(Transform parent, Color color, bool fireflies)
        {
            var ps = Create("ambient", Vector3.zero, false);
            ps.transform.SetParent(parent, false);
            ps.transform.localPosition = new Vector3(0, 2, 8);
            var main = ps.main;
            main.loop = true;
            main.duration = 5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.3f);
            main.startSize = fireflies ? new ParticleSystem.MinMaxCurve(0.06f, 0.16f) : new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
            main.startColor = new ParticleSystem.MinMaxGradient(Look.Hdr(color, 1.5f), Look.Hdr(color, 4f));
            main.maxParticles = 400;
            main.gravityModifier = fireflies ? 0f : -0.01f;
            main.prewarm = true;
            var emission = ps.emission;
            emission.rateOverTime = fireflies ? 22 : 30;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(34, 14, 16);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = fireflies ? 0.6f : 0.3f;
            noise.frequency = 0.3f;
            noise.scrollSpeed = 0.2f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                fireflies
                    ? new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(0.1f, 0.35f), new GradientAlphaKey(1, 0.55f), new GradientAlphaKey(0, 1) }
                    : new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(0.8f, 0.3f), new GradientAlphaKey(0.8f, 0.7f), new GradientAlphaKey(0, 1) });
            col.color = g;
            ps.Play();
            return ps;
        }

        private static Gradient Rainbow()
        {
            var g = new Gradient();
            var keys = new GradientColorKey[7];
            for (var i = 0; i < keys.Length; i++)
            {
                keys[i] = new GradientColorKey(Look.Hdr(Color.HSVToRGB(i / 7f, 0.7f, 1f), 2.5f), i / 6f);
            }

            g.SetKeys(keys, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
            return g;
        }
    }
}

namespace PackOpening
{
    /// <summary>Fades a colour property to black, then destroys its object. Lives on the object it fades.</summary>
    public sealed class Fader : MonoBehaviour
    {
        private Material _material;
        private string _property;
        private Color _from;
        private float _duration, _elapsed;

        public static void Fade(GameObject target, Material material, string property, float duration)
        {
            var f = target.AddComponent<Fader>();
            f._material = material;
            f._property = property;
            f._from = material.GetColor(property);
            f._duration = duration;
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            _material.SetColor(_property, _from * Mathf.Clamp01(1 - _elapsed / _duration));
            if (_elapsed >= _duration)
            {
                Destroy(gameObject);
            }
        }
    }
}
