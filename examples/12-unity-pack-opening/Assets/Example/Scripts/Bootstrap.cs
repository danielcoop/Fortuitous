using UnityEngine;

namespace PackOpening
{
    /// <summary>
    /// The scene's only authored object. Its shader fields are set by the editor setup, and are what
    /// keeps those shaders in a player build: nothing else references them as assets.
    /// </summary>
    public sealed class Bootstrap : MonoBehaviour
    {
        public Shader card;
        public Shader glow;
        public Shader rays;
        public Shader sky;
        public Shader layer;
        public Shader foil;
        public Shader text;
        public Shader particle;

        private void Awake()
        {
            Application.targetFrameRate = 120;
            Look.Init(this);
            gameObject.AddComponent<Director>();
        }
    }
}
