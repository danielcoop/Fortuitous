using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PackOpening
{
    /// <summary>
    /// The camera: glides between framings, orbits on a right-drag, and takes shake and punch.
    /// Runs on unscaled time, so a slow-motion reveal does not slow the camera's reactions.
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        private Camera _camera;
        private Vector3 _focus, _focusTarget;
        private float _distance, _distanceTarget;
        private float _yaw, _pitch, _yawTarget, _pitchTarget;
        private float _fov, _fovTarget;
        private float _trauma, _punch;
        private ChromaticAberration _aberration;
        private Vignette _vignette;
        private Bloom _bloom;
        private float _bloomBase;

        public Camera Camera => _camera;

        /// <summary>Whether a right-drag orbits the view.</summary>
        public bool OrbitEnabled { get; set; }

        public static CameraRig Create(VolumeProfile profile)
        {
            var go = new GameObject("Camera");
            var rig = go.AddComponent<CameraRig>();
            rig._camera = go.AddComponent<Camera>();
            rig._camera.clearFlags = CameraClearFlags.SolidColor;
            rig._camera.backgroundColor = Color.black;
            rig._camera.allowHDR = true;
            rig._camera.nearClipPlane = 0.1f;
            rig._camera.farClipPlane = 200f;
            var data = rig._camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            // MSAA (set on the pipeline asset) only: post-process antialiasing softens the whole image.
            data.antialiasing = AntialiasingMode.None;
            go.tag = "MainCamera";

            profile.TryGet(out rig._aberration);
            profile.TryGet(out rig._vignette);
            profile.TryGet(out rig._bloom);
            rig._bloomBase = rig._bloom != null ? rig._bloom.intensity.value : 1f;
            return rig;
        }

        /// <summary>Sets where the camera should glide to. <paramref name="snap"/> jumps there.</summary>
        public void Frame(Vector3 focus, float distance, float fov, bool snap = false)
        {
            _focusTarget = focus;
            _distanceTarget = distance;
            _fovTarget = fov;
            _yawTarget = 0;
            _pitchTarget = 4;
            if (snap)
            {
                _focus = focus;
                _distance = distance;
                _fov = fov;
                _yaw = 0;
                _pitch = 4;
            }
        }

        public void ResetOrbit()
        {
            _yawTarget = 0;
            _pitchTarget = 4;
        }

        /// <summary>Adds screen shake, 0..1. Shake is the square of trauma, so small hits stay small.</summary>
        public void Shake(float amount) => _trauma = Mathf.Clamp01(_trauma + amount);

        /// <summary>A sudden zoom-in that springs back, with a moment of chromatic aberration.</summary>
        public void Punch(float amount) => _punch = Mathf.Max(_punch, amount);

        /// <summary>A temporary bloom swell, for flashes.</summary>
        public float BloomBoost { get; set; }

        private void LateUpdate()
        {
            var dt = Time.unscaledDeltaTime;
            if (OrbitEnabled && Input.GetMouseButton(1))
            {
                _yawTarget = Mathf.Clamp(_yawTarget + Input.GetAxis("Mouse X") * 3f, -40, 40);
                _pitchTarget = Mathf.Clamp(_pitchTarget - Input.GetAxis("Mouse Y") * 3f, -15, 30);
            }

            if (OrbitEnabled)
            {
                _distanceTarget = Mathf.Clamp(_distanceTarget - Input.mouseScrollDelta.y * 0.8f, 8f, 22f);
            }

            var k = 1 - Mathf.Exp(-dt * 3.5f);
            _focus = Vector3.Lerp(_focus, _focusTarget, k);
            _distance = Mathf.Lerp(_distance, _distanceTarget, k);
            _fov = Mathf.Lerp(_fov, _fovTarget, k);
            var o = 1 - Mathf.Exp(-dt * 8f);
            _yaw = Mathf.Lerp(_yaw, _yawTarget, o);
            _pitch = Mathf.Lerp(_pitch, _pitchTarget, o);

            // Idle breathing, so the scene is never quite still.
            var t = Time.unscaledTime;
            var breathe = new Vector2(Mathf.Sin(t * 0.31f) * 0.6f, Mathf.Sin(t * 0.23f) * 0.4f);

            var rotation = Quaternion.Euler(_pitch + breathe.y, _yaw + breathe.x, 0);
            var shake = _trauma * _trauma;
            var shakeRot = Quaternion.Euler(
                (Mathf.PerlinNoise(t * 25, 1) - 0.5f) * 6f * shake,
                (Mathf.PerlinNoise(t * 25, 2) - 0.5f) * 6f * shake,
                (Mathf.PerlinNoise(t * 25, 3) - 0.5f) * 8f * shake);

            transform.position = _focus - rotation * Vector3.forward * _distance;
            transform.rotation = rotation * shakeRot;
            _camera.fieldOfView = _fov * (1 - _punch * 0.12f);

            if (_aberration != null)
            {
                _aberration.intensity.value = Mathf.Clamp01(_punch * 1.2f + shake * 0.5f);
            }

            if (_vignette != null)
            {
                _vignette.intensity.value = 0.32f + _punch * 0.15f;
            }

            if (_bloom != null)
            {
                _bloom.intensity.value = _bloomBase + BloomBoost;
            }

            _trauma = Mathf.Max(0, _trauma - dt * 1.4f);
            _punch = Mathf.Max(0, _punch - dt * 2.2f);
            BloomBoost = Mathf.Max(0, BloomBoost - dt * 3f);
        }
    }
}
