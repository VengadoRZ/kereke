using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Reproduce la animacion cuadro por cuadro (12 mallas) de la explosion de granada HE.
    /// </summary>
    public class TimeframeExplosionFX : MonoBehaviour
    {
        public Mesh[] frames;
        public Material explosionMaterial;
        public float frameDuration = 0.075f;
        public float targetScale = 1.55f;

        private MeshFilter _mf;
        private MeshRenderer _mr;
        private Light _flashLight;
        private float _elapsed;
        private int _lastFrame = -1;

        private void Awake()
        {
            _mf = GetComponent<MeshFilter>();
            if (_mf == null) _mf = gameObject.AddComponent<MeshFilter>();
            _mr = GetComponent<MeshRenderer>();
            if (_mr == null) _mr = gameObject.AddComponent<MeshRenderer>();
            if (explosionMaterial != null) _mr.sharedMaterial = explosionMaterial;
            _mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _mr.receiveShadows = false;

            _flashLight = GetComponent<Light>();
            if (_flashLight == null) _flashLight = gameObject.AddComponent<Light>();
            _flashLight.type = LightType.Point;
            _flashLight.color = new Color(1f, 0.56f, 0.16f, 1f);
            _flashLight.range = 14f;
            _flashLight.intensity = 11f;

            transform.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            transform.localScale = Vector3.one * targetScale;
            ApplyFrame(0);
        }

        private void Update()
        {
            if (frames == null || frames.Length == 0)
            {
                Destroy(gameObject);
                return;
            }

            _elapsed += Time.deltaTime;
            float totalDur = frames.Length * Mathf.Max(0.02f, frameDuration);
            int idx = Mathf.FloorToInt(_elapsed / Mathf.Max(0.02f, frameDuration));

            if (idx >= frames.Length)
            {
                Destroy(gameObject);
                return;
            }

            if (idx != _lastFrame)
            {
                ApplyFrame(idx);
            }

            float norm = Mathf.Clamp01(_elapsed / totalDur);
            if (_flashLight != null)
            {
                _flashLight.intensity = Mathf.Lerp(11.5f, 0f, Mathf.Pow(norm, 0.55f));
            }
            if (norm > 0.72f)
            {
                float tail = (norm - 0.72f) / 0.28f;
                transform.localScale = Vector3.one * (targetScale * Mathf.Lerp(1.0f, 1.16f, tail));
            }
        }

        private void ApplyFrame(int idx)
        {
            if (frames == null || idx < 0 || idx >= frames.Length || frames[idx] == null) return;
            _lastFrame = idx;
            if (_mf != null) _mf.sharedMesh = frames[idx];
        }
    }
}
