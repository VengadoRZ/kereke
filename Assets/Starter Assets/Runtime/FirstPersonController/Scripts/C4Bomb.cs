using System.Collections;
using UnityEngine;

namespace StarterAssets
{
    public class C4Bomb : MonoBehaviour
    {
        [Header("Bomb Settings")]
        public float timer = 45f;
        public float defuseDuration = 8f;

        [Header("Explosion Damage (Adjustable per map)")]
        public float explosionRadius = 22f;
        public float lethalInnerRadius = 7f;
        public float explosionDamage = 500f;
        public float minEdgeDamage = 15f;

        [Header("C4 Audio")]
        public AudioClip plantedVoiceClip;
        public AudioClip beepClip;
        public AudioClip explodeClip;

        [Header("State")]
        public bool isPlanted = true;
        public bool isDefused = false;
        public bool isExploded = false;

        private float _timeRemaining;
        private float _nextBeepTime = 0f;
        private Light _ledLight;
        private AudioSource _audioSource;
        private AudioClip _fallbackBeepClip;
        private AudioClip _fallbackExplodeClip;
        private float _lastDefuseStartSoundTime = -10f;

        public float TimeRemaining => _timeRemaining;
        public static C4Bomb Instance { get; private set; }

        public float GetDefuseDuration(bool hasDefuseKit)
        {
            float baseDur = Mathf.Max(defuseDuration, 6.0f);
            return hasDefuseKit ? Mathf.Max(3.5f, baseDur * 0.5f) : baseDur;
        }

        private void Awake()
        {
            Instance = this;
            _timeRemaining = timer;
            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null) _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.spatialBlend = 0.65f;
            _audioSource.minDistance = 6f;
            _audioSource.maxDistance = 45f;
            _audioSource.playOnAwake = false;

            _ledLight = GetComponentInChildren<Light>();
            if (_ledLight == null)
            {
                var lightObj = new GameObject("C4_LED");
                lightObj.transform.SetParent(transform, false);
                lightObj.transform.localPosition = new Vector3(0f, 0.15f, 0f);
                _ledLight = lightObj.AddComponent<Light>();
                _ledLight.type = LightType.Point;
                _ledLight.color = Color.red;
                _ledLight.range = 3.5f;
                _ledLight.intensity = 0f;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Start()
        {
            if (MatchRoundManager.Instance != null)
            {
                var custom = MatchRoundManager.Instance.ActiveCustomMap;
                if (custom != null)
                {
                    explosionRadius = Mathf.Max(custom.c4ExplosionRadius, 46f);
                    lethalInnerRadius = Mathf.Max(custom.c4LethalRadius, 15f);
                    explosionDamage = 550f;
                    minEdgeDamage = 20f;
                }
                else if (MatchRoundManager.Instance.IsTacticalMap)
                {
                    explosionRadius = 42f;
                    lethalInnerRadius = 14f;
                    explosionDamage = 520f;
                    minEdgeDamage = 18f;
                }
                else
                {
                    explosionRadius = 26f;
                    lethalInnerRadius = 8.5f;
                    explosionDamage = 480f;
                    minEdgeDamage = 15f;
                }
            }

            if (isPlanted)
            {
                SnapAboveFloorAndSitePlate();
                AudioClip plantClip = TacticalWeaponAudio.Load("c4_plant");
                if (plantClip != null && _audioSource != null)
                {
                    _audioSource.PlayOneShot(plantClip, 0.90f);
                }
            }

            if (isPlanted && plantedVoiceClip != null)
            {
                PlayClip2D(plantedVoiceClip, 0.95f);
            }
            _nextBeepTime = Time.time + 0.35f;
        }

        private void SnapAboveFloorAndSitePlate()
        {
            float surfaceY = transform.position.y;
            bool foundSurface = false;
            var hits = Physics.RaycastAll(transform.position + Vector3.up * 1.6f, Vector3.down, 4.0f, ~0, QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (col == null || col.transform.IsChildOf(transform)) continue;
                if (col.GetComponentInParent<ICombatant>() != null) continue;
                if (hits[i].distance < bestDist)
                {
                    bestDist = hits[i].distance;
                    surfaceY = hits[i].point.y;
                    foundSurface = true;
                }
            }

            if (MatchRoundManager.Instance != null)
            {
                surfaceY = Mathf.Max(surfaceY, GetThinSitePlateTopY(MatchRoundManager.Instance.bombSiteA, transform.position, surfaceY, ref foundSurface));
                surfaceY = Mathf.Max(surfaceY, GetThinSitePlateTopY(MatchRoundManager.Instance.bombSiteB, transform.position, surfaceY, ref foundSurface));
            }

            if (!foundSurface) return;

            float minY = transform.position.y;
            var renderers = GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                {
                    if (renderers[i] != null) b.Encapsulate(renderers[i].bounds);
                }
                minY = b.min.y;
            }
            else
            {
                var col = GetComponent<Collider>();
                if (col != null) minY = col.bounds.min.y;
            }

            float targetMinY = surfaceY + 0.012f;
            if (minY < targetMinY)
            {
                transform.position += Vector3.up * (targetMinY - minY);
            }
            if (transform.position.y < surfaceY + 0.01f)
            {
                transform.position = new Vector3(transform.position.x, surfaceY + 0.015f, transform.position.z);
            }
        }

        private static float GetThinSitePlateTopY(Transform siteAnchor, Vector3 bombPos, float currentSurfaceY, ref bool foundSurface)
        {
            if (siteAnchor == null) return currentSurfaceY;
            float bestY = currentSurfaceY;
            foreach (var r in siteAnchor.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.enabled) continue;
                Bounds b = r.bounds;
                if (b.size.y > 0.35f) continue;
                if (bombPos.x >= b.min.x - 0.1f && bombPos.x <= b.max.x + 0.1f &&
                    bombPos.z >= b.min.z - 0.1f && bombPos.z <= b.max.z + 0.1f &&
                    Mathf.Abs(b.max.y - bombPos.y) < 1.5f)
                {
                    bestY = Mathf.Max(bestY, b.max.y);
                    foundSurface = true;
                }
            }
            return bestY;
        }

        private void Update()
        {
            if (!isPlanted || isDefused || isExploded) return;

            _timeRemaining -= Time.deltaTime;

            // El intervalo entre pitidos y destellos de LED se acelera progresivamente al acercarse a 0
            float frac = Mathf.Clamp01(_timeRemaining / Mathf.Max(0.01f, timer));
            float beepInterval = Mathf.Lerp(0.09f, 1.15f, Mathf.Pow(frac, 1.35f));

            if (Time.time >= _nextBeepTime)
            {
                _nextBeepTime = Time.time + beepInterval;
                float flashOnTime = Mathf.Min(0.08f, beepInterval * 0.45f);
                StartCoroutine(FlashLed(flashOnTime));
                PlayBeep();
            }

            if (_timeRemaining <= 0f)
            {
                Explode();
            }
        }

        private void PlayBeep()
        {
            if (_audioSource == null) return;
            float frac = Mathf.Clamp01(_timeRemaining / Mathf.Max(0.01f, timer));
            string beepName = frac > 0.72f ? "c4_beep1" :
                              (frac > 0.50f ? "c4_beep2" :
                              (frac > 0.30f ? "c4_beep3" :
                              (frac > 0.14f ? "c4_beep4" : "c4_beep5")));
            AudioClip clip = TacticalWeaponAudio.Load(beepName)
                ?? (beepClip != null ? beepClip : GetFallbackBeepClip());
            if (clip != null)
            {
                _audioSource.PlayOneShot(clip, 0.95f);
            }
        }

        public void PlayDefuseStartSound()
        {
            if (isDefused || isExploded || Time.time - _lastDefuseStartSoundTime < 0.35f) return;
            _lastDefuseStartSoundTime = Time.time;
            AudioClip disarmClip = TacticalWeaponAudio.Load("c4_disarm");
            if (disarmClip != null && _audioSource != null)
            {
                _audioSource.PlayOneShot(disarmClip, 0.92f);
            }
        }

        private IEnumerator FlashLed(float duration)
        {
            if (_ledLight != null) _ledLight.intensity = 3.5f;
            yield return new WaitForSeconds(Mathf.Max(0.025f, duration));
            if (_ledLight != null && !isDefused) _ledLight.intensity = 0f;
        }

        public void Defuse()
        {
            if (isDefused || isExploded) return;
            isDefused = true;
            StopAllCoroutines();
            AudioClip disarmedClip = TacticalWeaponAudio.Load("c4_disarmed");
            if (disarmedClip != null)
            {
                PlayClip2D(disarmedClip, 0.90f);
            }
            if (_ledLight != null)
            {
                _ledLight.color = Color.green;
                _ledLight.intensity = 2f;
            }
            Debug.Log("[Kereke] ¡BOMBA DESACTIVADA! LOS ANTITERRORISTAS GANAN.");
        }

        public float CalculateDamageAtDistance(float distance)
        {
            if (distance > explosionRadius) return 0f;
            if (distance <= lethalInnerRadius) return explosionDamage;

            float range = Mathf.Max(0.01f, explosionRadius - lethalInnerRadius);
            float t = Mathf.Clamp01((distance - lethalInnerRadius) / range);
            float blastFactor = Mathf.Pow(1f - t, 1.8f);
            return Mathf.Lerp(minEdgeDamage, explosionDamage, blastFactor);
        }

        private void Explode()
        {
            isExploded = true;
            Debug.Log("[Kereke] ¡LA BOMBA EXPLOTÓ! TERRORISTAS GANAN.");

            // Reproducir sonido de explosion en objeto independiente para que no se corte al destruir la bomba
            AudioClip expClip = explodeClip != null
                ? explodeClip
                : (TacticalWeaponAudio.Load("c4_explode1") ?? GetFallbackExplodeClip());
            if (expClip != null)
            {
                var sfxObj = new GameObject("C4_Explosion_SFX");
                sfxObj.transform.position = transform.position;
                var src = sfxObj.AddComponent<AudioSource>();
                src.clip = expClip;
                src.spatialBlend = 0.35f;
                src.minDistance = 8f;
                src.maxDistance = 60f;
                src.volume = 1.0f;
                src.Play();
                Destroy(sfxObj, expClip.length + 0.25f);
            }

            // Aplicar daño por distancia a todos los combatientes (bots y jugador) dentro del radio de explosion
            if (MatchRoundManager.Instance != null && MatchRoundManager.Instance.Combatants.Count > 0)
            {
                var list = MatchRoundManager.Instance.Combatants;
                for (int i = 0; i < list.Count; i++)
                {
                    var c = list[i];
                    if (c == null || !c.IsAlive) continue;
                    float dist = Vector3.Distance(transform.position, c.Transform.position);
                    float dmg = CalculateDamageAtDistance(dist);
                    if (dmg > 0f)
                    {
                        if (c is WeaponManager pWm) pWm.SetLastHitMetadata("C4", false, transform.position);
                        else if (c is BotAgent pBot) pBot.SetPendingDamageWeapon("C4");
                        c.ReceiveExplosionDamage(dmg, dist);
                    }
                }
            }
            else
            {
                var players = FindObjectsByType<WeaponManager>();
                for (int i = 0; i < players.Length; i++)
                {
                    var wm = players[i];
                    if (wm == null) continue;
                    float dist = Vector3.Distance(transform.position, wm.transform.position);
                    float dmg = CalculateDamageAtDistance(dist);
                    if (dmg > 0f)
                    {
                        wm.ApplyExplosionDamage(dmg, dist);
                    }
                }
            }

            // Efecto visual de explosion
            var boom = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            boom.name = "ExplosionVisual";
            boom.transform.position = transform.position;
            boom.transform.localScale = Vector3.one * 8f;
            var col = boom.GetComponent<Collider>();
            if (col != null) Destroy(col);

            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color"));
            mat.color = new Color(1f, 0.4f, 0.05f, 0.9f);
            boom.GetComponent<Renderer>().sharedMaterial = mat;

            Destroy(boom, 0.5f);
            Destroy(gameObject, 0.5f);
        }

        private static void PlayClip2D(AudioClip clip, float volume)
        {
            var go = new GameObject("C4_Voice_2D");
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.spatialBlend = 0f;
            src.volume = volume;
            src.Play();
            Destroy(go, clip.length + 0.2f);
        }

        private AudioClip GetFallbackBeepClip()
        {
            if (_fallbackBeepClip != null) return _fallbackBeepClip;
            const int sr = 44100;
            int len = (int)(sr * 0.07f);
            float[] samples = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Min(t / 0.003f, 1f) * Mathf.Exp(-Mathf.Max(t - 0.015f, 0f) / 0.018f);
                samples[i] = Mathf.Sin(2f * Mathf.PI * 2920f * t) * env * 0.8f;
            }
            _fallbackBeepClip = AudioClip.Create("C4_Beep_Fallback", len, 1, sr, false);
            _fallbackBeepClip.SetData(samples, 0);
            return _fallbackBeepClip;
        }

        private AudioClip GetFallbackExplodeClip()
        {
            if (_fallbackExplodeClip != null) return _fallbackExplodeClip;
            const int sr = 44100;
            int len = (int)(sr * 0.9f);
            float[] samples = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-t * 4.5f);
                float sub = Mathf.Sin(2f * Mathf.PI * (65f - 35f * t) * t);
                float noise = (Mathf.PerlinNoise(t * 900f, 0.5f) * 2f - 1f);
                samples[i] = Mathf.Clamp((sub * 0.55f + noise * 0.55f) * env, -1f, 1f);
            }
            _fallbackExplodeClip = AudioClip.Create("C4_Explode_Fallback", len, 1, sr, false);
            _fallbackExplodeClip.SetData(samples, 0);
            return _fallbackExplodeClip;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.1f, 0.1f, 0.7f);
            Gizmos.DrawWireSphere(transform.position, lethalInnerRadius);
            Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.45f);
            Gizmos.DrawWireSphere(transform.position, explosionRadius);
        }
    }
}
