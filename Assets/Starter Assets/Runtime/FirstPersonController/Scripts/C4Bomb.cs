using System.Collections;
using UnityEngine;

namespace StarterAssets
{
    public class C4Bomb : MonoBehaviour
    {
        [Header("Bomb Settings")]
        public float timer = 45f;
        public float defuseDuration = 5f;
        public float explosionRadius = 25f;
        public float explosionDamage = 500f;

        [Header("State")]
        public bool isPlanted = true;
        public bool isDefused = false;
        public bool isExploded = false;

        private float _timeRemaining;
        private float _nextBeepTime = 0f;
        private Light _ledLight;
        private AudioSource _audioSource;

        public float TimeRemaining => _timeRemaining;
        public static C4Bomb Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
            _timeRemaining = timer;
            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null) _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.spatialBlend = 1.0f; // 3D sound

            _ledLight = GetComponentInChildren<Light>();
            if (_ledLight == null)
            {
                var lightObj = new GameObject("C4_LED");
                lightObj.transform.SetParent(transform, false);
                lightObj.transform.localPosition = new Vector3(0f, 0.15f, 0f);
                _ledLight = lightObj.AddComponent<Light>();
                _ledLight.type = LightType.Point;
                _ledLight.color = Color.red;
                _ledLight.range = 3f;
                _ledLight.intensity = 0f;
            }
        }

        private void Update()
        {
            if (!isPlanted || isDefused || isExploded) return;

            _timeRemaining -= Time.deltaTime;

            // Beep interval accelerates as time runs out
            float beepInterval = Mathf.Lerp(0.18f, 1.2f, _timeRemaining / timer);
            if (Time.time >= _nextBeepTime)
            {
                _nextBeepTime = Time.time + beepInterval;
                StartCoroutine(FlashLed());
            }

            if (_timeRemaining <= 0f)
            {
                Explode();
            }
        }

        private IEnumerator FlashLed()
        {
            if (_ledLight != null) _ledLight.intensity = 2.5f;
            yield return new WaitForSeconds(0.08f);
            if (_ledLight != null) _ledLight.intensity = 0f;
        }

        public void Defuse()
        {
            if (isDefused || isExploded) return;
            isDefused = true;
            if (_ledLight != null)
            {
                _ledLight.color = Color.green;
                _ledLight.intensity = 2f;
            }
            Debug.Log("[Kereke] ¡BOMBA DESACTIVADA! LOS ANTITERRORISTAS GANAN.");
        }

        private void Explode()
        {
            isExploded = true;
            Debug.Log("[Kereke] ¡LA BOMBA EXPLOTÓ! TERRORISTAS GANAN.");

            // Spawn explosion effect
            var boom = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            boom.name = "ExplosionVisual";
            boom.transform.position = transform.position;
            boom.transform.localScale = Vector3.one * 8f;
            var col = boom.GetComponent<Collider>();
            if (col != null) Destroy(col);

            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"));
            mat.color = new Color(1f, 0.4f, 0.05f, 0.9f);
            boom.GetComponent<Renderer>().sharedMaterial = mat;

            Destroy(boom, 0.5f);
            Destroy(gameObject, 1.0f);
        }
    }
}
