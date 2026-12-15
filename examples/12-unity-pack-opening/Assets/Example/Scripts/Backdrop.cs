using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PackOpening
{
    /// <summary>The world behind the table: a moonlit forest for Gloomwood, an open sky for Skyreach.</summary>
    public static class Backdrop
    {
        public static GameObject Build(bool gloomwood)
        {
            var root = new GameObject(gloomwood ? "Backdrop Gloomwood" : "Backdrop Skyreach");

            var sky = Look.Mat(Look.Sky);
            if (gloomwood)
            {
                sky.SetColor("_Top", new Color(0.005f, 0.02f, 0.03f));
                sky.SetColor("_Bottom", new Color(0.06f, 0.16f, 0.13f));
                sky.SetColor("_Mist", new Color(0.25f, 0.5f, 0.4f, 0.5f));
                sky.SetColor("_Orb", new Color(0.8f, 1f, 0.9f, 1f));
                sky.SetVector("_OrbPos", new Vector4(0.72f, 0.74f, 0.035f, 0));
                sky.SetFloat("_Stars", 1f);
            }
            else
            {
                sky.SetColor("_Top", new Color(0.06f, 0.2f, 0.55f));
                sky.SetColor("_Bottom", new Color(1f, 0.62f, 0.42f));
                sky.SetColor("_Mist", new Color(1f, 0.85f, 0.8f, 0.35f));
                sky.SetColor("_Orb", new Color(1.6f, 1.3f, 0.8f, 1f));
                sky.SetVector("_OrbPos", new Vector4(0.25f, 0.62f, 0.03f, 0));
                sky.SetFloat("_Stars", 0f);
            }

            Look.Quad("sky", root.transform, new Vector3(0, 8, 45), new Vector2(170, 95), sky);

            // Three silhouette layers, far to near, each with its own texture so they do not repeat.
            var depths = new[] { 30f, 20f, 11f };
            var sizes = new[] { new Vector2(130, 26), new Vector2(105, 20), new Vector2(85, 15) };
            var heights = new[] { -4.5f, -5.5f, -7.2f };
            for (var i = 0; i < 3; i++)
            {
                var m = Look.Mat(Look.Layer, Painter.Horizon(gloomwood, i));
                m.mainTextureScale = new Vector2(1.4f, 1f);
                m.SetFloat("_Drift", gloomwood ? 0f : 1f + i);
                if (gloomwood)
                {
                    var k = new[] { 0.55f, 0.28f, 0.1f }[i];
                    m.SetColor("_Tint", new Color(0.06f * k * 2, 0.14f * k * 2, 0.12f * k * 2, 1f));
                    m.SetColor("_Rim", new Color(0.3f, 0.7f, 0.55f, 0.35f - i * 0.15f));
                }
                else
                {
                    var tints = new[] { new Color(1f, 0.78f, 0.75f, 0.85f), new Color(1f, 0.88f, 0.86f, 0.9f), new Color(1.05f, 1.02f, 1f, 0.95f) };
                    m.SetColor("_Tint", tints[i]);
                    m.SetColor("_Rim", new Color(1.6f, 1.2f, 0.7f, 0.8f));
                }

                m.renderQueue = 2900 + i;
                Look.Quad($"layer {i}", root.transform, new Vector3(0, heights[i], depths[i]), sizes[i], m);
            }

            Fx.Ambient(root.transform, gloomwood ? new Color(0.7f, 1f, 0.45f) : new Color(1f, 0.85f, 0.55f), gloomwood);
            return root;
        }

        /// <summary>Bloom, tonemapping, vignette and the chromatic aberration the camera punches with.</summary>
        public static VolumeProfile PostProcessing()
        {
            var go = new GameObject("Post-processing");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();

            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(1.0f);
            bloom.threshold.Override(1.0f);
            bloom.scatter.Override(0.72f);
            bloom.highQualityFiltering.Override(true);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.32f);
            vignette.smoothness.Override(0.5f);

            var aberration = profile.Add<ChromaticAberration>(true);
            aberration.intensity.Override(0f);

            var color = profile.Add<ColorAdjustments>(true);
            color.saturation.Override(12f);
            color.contrast.Override(10f);
            color.postExposure.Override(0.1f);

            volume.sharedProfile = profile;
            return profile;
        }
    }
}
