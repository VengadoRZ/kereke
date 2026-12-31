using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
    public enum GrenadeType
    {
        HE,
        Flash,
        Smoke
    }

    /// <summary>
    /// Granada táctica física lanzada por jugador o bot (HE explosiva o Flashbang cegadora).
    /// </summary>
    public class ThrownGrenade : MonoBehaviour
    {
        public struct SmokeCloudZone
        {
            public Vector3 Center;
            public float Radius;
            public float ExpiresAt;
        }

        public static readonly List<ThrownGrenade> ActiveGrenades = new List<ThrownGrenade>();
        public static readonly List<SmokeCloudZone> ActiveSmokeClouds = new List<SmokeCloudZone>();

        public static void ClearActiveSmokeClouds()
        {
            ActiveSmokeClouds.Clear();
            var existing = GameObject.FindObjectsByType<ParticleSystem>();
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] != null && existing[i].gameObject.name == "SmokeCloud_FX")
                {
                    Destroy(existing[i].gameObject);
                }
            }
        }

        public static bool SegmentIntersectsAnySmoke(Vector3 a, Vector3 b)
        {
            float now = Time.time;
            for (int i = ActiveSmokeClouds.Count - 1; i >= 0; i--)
            {
                var z = ActiveSmokeClouds[i];
                if (now >= z.ExpiresAt)
                {
                    ActiveSmokeClouds.RemoveAt(i);
                    continue;
                }
                Vector3 ab = b - a;
                float abLenSq = ab.sqrMagnitude;
                if (abLenSq < 1e-6f) continue;
                float t = Mathf.Clamp01(Vector3.Dot(z.Center - a, ab) / abLenSq);
                Vector3 closest = a + ab * t;
                if (Vector3.Distance(closest, z.Center) <= z.Radius)
                {
                    return true;
                }
            }
            return false;
        }

        public GrenadeType type;
        public ICombatant thrower;

        private float _detonateAt;
        private bool _detonated;
        private AudioSource _audio;
        private AudioClip _bounceClip;
        private AudioClip _bangClip;

        private void OnEnable()
        {
            if (!ActiveGrenades.Contains(this)) ActiveGrenades.Add(this);
        }

        private void OnDisable()
        {
            ActiveGrenades.Remove(this);
        }

        public static ThrownGrenade Spawn(
            GrenadeType type,
            Vector3 origin,
            Vector3 velocity,
            ICombatant thrower,
            Transform ignoreRoot)
        {
            var go = new GameObject(
                type == GrenadeType.HE ? "Thrown_HE_Grenade" :
                (type == GrenadeType.Flash ? "Thrown_Flash_Grenade" : "Thrown_Smoke_Grenade"));
            go.transform.position = origin;

            var col = go.AddComponent<SphereCollider>();
            col.radius = 0.07f;
            var physMat = new PhysicsMaterial("GrenadeBounce")
            {
                bounciness = 0.45f,
                dynamicFriction = 0.4f,
                staticFriction = 0.4f,
                bounceCombine = PhysicsMaterialCombine.Maximum
            };
            col.sharedMaterial = physMat;

            if (ignoreRoot != null)
            {
                foreach (var c in ignoreRoot.GetComponentsInChildren<Collider>(true))
                {
                    if (c != null) Physics.IgnoreCollision(col, c, true);
                }
            }

            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.4f;
            rb.linearDamping = 0.2f;
            rb.angularDamping = 0.5f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.linearVelocity = velocity;
            rb.angularVelocity = new Vector3(Random.Range(-8f, 8f), Random.Range(-8f, 8f), Random.Range(-8f, 8f));

            BuildWorldVisual(go.transform, type);
            AttachFlightTrail(go, type);

            var g = go.AddComponent<ThrownGrenade>();
            g.type = type;
            g.thrower = thrower;
            g._detonateAt = Time.time + (type == GrenadeType.HE ? 2.0f : (type == GrenadeType.Smoke ? 1.65f : 1.45f));
            g._audio = go.AddComponent<AudioSource>();
            g._audio.spatialBlend = 0.8f;
            g._audio.minDistance = 2.5f;
            g._audio.maxDistance = 30f;
            g._audio.playOnAwake = false;

            return g;
        }

        private static void BuildWorldVisual(Transform parent, GrenadeType t)
        {
            if (TryBuildGrenadeSkinVisual(t, parent, 0.125f, Vector3.zero))
            {
                return;
            }

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(parent, false);
            body.transform.localScale = new Vector3(0.08f, 0.065f, 0.08f);
            var col = body.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var bodyMat = new Material(lit);
            bodyMat.color = t == GrenadeType.HE ? new Color(0.22f, 0.30f, 0.18f) : new Color(0.26f, 0.28f, 0.32f);
            body.GetComponent<Renderer>().sharedMaterial = bodyMat;

            var band = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            band.name = "Band";
            band.transform.SetParent(parent, false);
            band.transform.localPosition = new Vector3(0f, 0.015f, 0f);
            band.transform.localScale = new Vector3(0.084f, 0.014f, 0.084f);
            var bCol = band.GetComponent<Collider>();
            if (bCol != null) Destroy(bCol);
            var bandMat = new Material(lit);
            bandMat.color = t == GrenadeType.HE ? new Color(0.85f, 0.18f, 0.12f) : new Color(0.18f, 0.72f, 0.95f);
            band.GetComponent<Renderer>().sharedMaterial = bandMat;
        }

        public static bool TryBuildGrenadeSkinVisual(GrenadeType type, Transform parent, float targetMaxDim, Vector3 centerOffset)
        {
            string modelPath;
            string albedoPath;
            string normalPath;
            string metallicPath = null;
            if (type == GrenadeType.HE)
            {
                modelPath = "Grenades/Frag/source/frag granade";
                albedoPath = "Grenades/Frag/textures/frag_granade_lambert1_BaseColor.1001";
                normalPath = "Grenades/Frag/textures/frag_granade_lambert1_Normal.1001";
                metallicPath = "Grenades/Frag/textures/frag_granade_lambert1_Metallic.1001";
            }
            else if (type == GrenadeType.Smoke)
            {
                modelPath = "Grenades/Smoke/source/M18_Smoke";
                albedoPath = "Grenades/Smoke/textures/M18_01_01_D.tga";
                normalPath = "Grenades/Smoke/textures/M18_01_01_N.tga";
            }
            else
            {
                modelPath = "Grenades/Flash/source/flash";
                albedoPath = "Grenades/Flash/textures/None_Base_Color";
                normalPath = "Grenades/Flash/textures/None_Normal_OpenGL";
                metallicPath = "Grenades/Flash/textures/None_Metallic";
            }

            GameObject prefab = Resources.Load<GameObject>(modelPath);
            if (prefab == null) return false;

            GameObject instance = Instantiate(prefab, parent, false);
            instance.name = type == GrenadeType.HE ? "Frag_Skin" : (type == GrenadeType.Smoke ? "Smoke_Skin" : "Flash_Skin");

            foreach (var col in instance.GetComponentsInChildren<Collider>(true))
            {
                if (col != null) Destroy(col);
            }

            Texture2D albedo = Resources.Load<Texture2D>(albedoPath);
            Texture2D normal = Resources.Load<Texture2D>(normalPath);
            Texture2D metallic = string.IsNullOrEmpty(metallicPath) ? null : Resources.Load<Texture2D>(metallicPath);

            if (albedo != null)
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                Material mat = new Material(lit);
                mat.mainTexture = albedo;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                if (normal != null && mat.HasProperty("_BumpMap"))
                {
                    mat.SetTexture("_BumpMap", normal);
                    mat.EnableKeyword("_NORMALMAP");
                }
                if (metallic != null && mat.HasProperty("_MetallicGlossMap"))
                {
                    mat.SetTexture("_MetallicGlossMap", metallic);
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
                mat.SetFloat("_Smoothness", 0.45f);
                foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
                {
                    if (r != null) r.sharedMaterial = mat;
                }
            }

            var renderers = instance.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                {
                    if (renderers[i] != null) b.Encapsulate(renderers[i].bounds);
                }
                float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (maxDim > 1e-4f)
                {
                    float scaleFactor = targetMaxDim / maxDim;
                    instance.transform.localScale *= scaleFactor;
                }

                Bounds bScaled = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                {
                    if (renderers[i] != null) bScaled.Encapsulate(renderers[i].bounds);
                }
                Vector3 localCenter = parent.InverseTransformPoint(bScaled.center);
                instance.transform.localPosition -= localCenter;
                instance.transform.localPosition += centerOffset;
            }

            return true;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (_detonated || _audio == null) return;
            if (collision.relativeVelocity.magnitude < 1.2f) return;
            if (_bounceClip == null)
            {
                _bounceClip = TacticalWeaponAudio.Load("he_bounce-1")
                    ?? TacticalWeaponAudio.Load("grenade_hit3")
                    ?? CreateBounceClip();
            }
            _audio.pitch = Random.Range(0.92f, 1.08f);
            _audio.PlayOneShot(_bounceClip, Mathf.Clamp01(collision.relativeVelocity.magnitude / 12f) * 0.6f);
        }

        private void Update()
        {
            if (!_detonated && Time.time >= _detonateAt)
            {
                Detonate();
            }
        }

        private void Detonate()
        {
            _detonated = true;
            if (type == GrenadeType.HE)
            {
                DetonateHE();
            }
            else if (type == GrenadeType.Smoke)
            {
                DetonateSmoke();
            }
            else
            {
                DetonateFlash();
            }
            Destroy(gameObject);
        }

        private void DetonateSmoke()
        {
            Vector3 pos = transform.position;
            if (Physics.Raycast(pos + Vector3.up * 0.6f, Vector3.down, out RaycastHit gh, 2.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                pos = gh.point;
            }

            const float smokeDuration = 16.0f;
            const float smokeRadius = 4.6f;

            ActiveSmokeClouds.Add(new SmokeCloudZone
            {
                Center = pos + Vector3.up * 1.45f,
                Radius = smokeRadius,
                ExpiresAt = Time.time + smokeDuration
            });

            var mgr = MatchRoundManager.Instance;
            if (mgr != null && thrower != null)
            {
                mgr.BroadcastNoise(pos, 18f, thrower.Team, thrower);
            }

            PlaySmokeAudio(pos);
            SpawnDenseSmokeCloud(pos, smokeRadius, smokeDuration);
        }

        private static Texture2D _smokeSoftTex;
        private static Texture2D GetSmokeSoftTexture()
        {
            if (_smokeSoftTex != null) return _smokeSoftTex;
            const int size = 128;
            _smokeSoftTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            _smokeSoftTex.wrapMode = TextureWrapMode.Clamp;
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float falloff = Mathf.Clamp01(1f - r);
                    float alpha = Mathf.Pow(falloff, 1.55f);
                    float shade = Mathf.Lerp(0.82f, 1.0f, falloff);
                    _smokeSoftTex.SetPixel(x, y, new Color(shade, shade, shade, alpha));
                }
            }
            _smokeSoftTex.Apply();
            return _smokeSoftTex;
        }

        private static void SpawnDenseSmokeCloud(Vector3 pos, float radius, float duration)
        {
            var root = new GameObject("SmokeCloud_FX");
            root.transform.position = pos + Vector3.up * 0.35f;

            Shader particleShader = Shader.Find("Sprites/Default")
                ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Unlit");
            Material mat = new Material(particleShader);
            Texture2D tex = GetSmokeSoftTexture();
            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            mat.color = Color.white;
            mat.renderQueue = 3000;

            var preset = TacticalGraphicsSettings.CurrentPreset;
            bool lowGfx = preset == GraphicsQualityPreset.BajoCanaima;
            bool medGfx = preset == GraphicsQualityPreset.Medio;

            // Capa densa central (bloquea la vista; reducida en Modo Canaima para evitar caída de FPS por overdraw)
            var corePs = root.AddComponent<ParticleSystem>();
            var coreMain = corePs.main;
            coreMain.duration = duration;
            coreMain.loop = false;
            coreMain.startLifetime = new ParticleSystem.MinMaxCurve(4.2f, 5.8f);
            coreMain.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.75f);
            coreMain.startSize = lowGfx
                ? new ParticleSystem.MinMaxCurve(3.6f, 5.1f)
                : new ParticleSystem.MinMaxCurve(3.0f, 4.6f);
            coreMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            coreMain.startColor = new Color(0.74f, 0.76f, 0.79f, 0.94f);
            coreMain.maxParticles = lowGfx ? 46 : (medGfx ? 96 : 180);
            coreMain.simulationSpace = ParticleSystemSimulationSpace.World;
            coreMain.gravityModifier = -0.025f;

            var coreEmission = corePs.emission;
            coreEmission.rateOverTime = lowGfx ? 8f : (medGfx ? 15f : 26f);
            short burstCount = (short)(lowGfx ? 12 : (medGfx ? 22 : 36));
            coreEmission.SetBursts(new[]
            {
                new ParticleSystem.Burst(0.0f, burstCount),
                new ParticleSystem.Burst(0.25f, burstCount)
            });

            var coreShape = corePs.shape;
            coreShape.shapeType = ParticleSystemShapeType.Sphere;
            coreShape.radius = radius * 0.58f;

            var coreCol = corePs.colorOverLifetime;
            coreCol.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.78f, 0.80f, 0.83f), 0f),
                    new GradientColorKey(new Color(0.68f, 0.70f, 0.74f), 0.7f),
                    new GradientColorKey(new Color(0.62f, 0.64f, 0.68f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.95f, 0.14f),
                    new GradientAlphaKey(0.92f, 0.72f),
                    new GradientAlphaKey(0f, 1f)
                });
            coreCol.color = grad;

            var coreSize = corePs.sizeOverLifetime;
            coreSize.enabled = true;
            coreSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.55f),
                new Keyframe(0.22f, 1.0f),
                new Keyframe(0.85f, 1.15f),
                new Keyframe(1f, 0.85f)));

            var coreRend = corePs.GetComponent<ParticleSystemRenderer>();
            coreRend.material = mat;
            coreRend.sortingFudge = 0f;

            corePs.Play();
            Destroy(root, duration + 6.0f);
        }

        private static void PlaySmokeAudio(Vector3 pos)
        {
            var sfxGo = new GameObject("Smoke_Hiss_SFX");
            sfxGo.transform.position = pos;
            var src = sfxGo.AddComponent<AudioSource>();
            src.spatialBlend = 0.65f;
            src.minDistance = 4f;
            src.maxDistance = 32f;
            src.volume = 0.75f;
            var clip = TacticalWeaponAudio.Load("sg_explode");
            if (clip == null)
            {
                int sr = 44100;
                float dur = 2.4f;
                int len = Mathf.RoundToInt(sr * dur);
                clip = AudioClip.Create("Smoke_Hiss", len, 1, sr, false);
                float[] data = new float[len];
                for (int i = 0; i < len; i++)
                {
                    float t = i / (float)sr;
                    float env = Mathf.Clamp01(t / 0.08f) * Mathf.Exp(-t * 1.4f);
                    float pop = t < 0.06f ? Mathf.Sin(2f * Mathf.PI * 160f * t) * 0.4f : 0f;
                    data[i] = (Random.Range(-1f, 1f) * 0.45f + pop) * env;
                }
                clip.SetData(data, 0);
            }
            src.clip = clip;
            src.Play();
            Destroy(sfxGo, clip.length + 0.2f);
        }

        private void DetonateHE()
        {
            Vector3 pos = transform.position;
            PlayDetonationAudio(true, pos);
            if (!SpawnAnimatedHEExplosion(pos))
            {
                SpawnDetonationVisual(pos, new Color(1f, 0.45f, 0.1f, 0.9f), 4.6f, 0.32f);
            }

            const float radius = 9.0f;
            const float innerRadius = 2.5f;
            const float maxDmg = 98f;
            const float minDmg = 10f;

            var mgr = MatchRoundManager.Instance;
            if (mgr == null) return;
            if (thrower != null) mgr.BroadcastNoise(pos, 32f, thrower.Team, thrower);

            var list = mgr.Combatants;
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                if (c == null || !c.IsAlive) continue;

                float dist = Vector3.Distance(pos, c.AimOrigin);
                if (dist > radius) continue;

                if (IsOccludedByWall(pos + Vector3.up * 0.12f, c.AimOrigin, c.Transform)) continue;

                float t = Mathf.Clamp01((dist - innerRadius) / Mathf.Max(0.01f, radius - innerRadius));
                float dmg = dist <= innerRadius ? maxDmg : Mathf.Lerp(minDmg, maxDmg, Mathf.Pow(1f - t, 1.5f));

                if (c is WeaponManager wm)
                {
                    wm.SetLastHitMetadata("Granada HE", false, pos);
                    wm.ReceiveDamage(dmg, c.AimOrigin, (c.AimOrigin - pos).normalized, false, thrower);
                }
                else if (c is BotAgent bot)
                {
                    bot.SetPendingDamageWeapon("Granada HE");
                    bot.ReceiveDamage(dmg, c.AimOrigin, (c.AimOrigin - pos).normalized, false, thrower);
                }
            }
        }

        private void DetonateFlash()
        {
            Vector3 pos = transform.position;
            PlayDetonationAudio(false, pos);
            SpawnDetonationVisual(pos, new Color(0.95f, 0.98f, 1f, 0.95f), 2.4f, 0.18f);

            const float radius = 55.0f;
            var mgr = MatchRoundManager.Instance;
            if (mgr == null) return;
            if (thrower != null) mgr.BroadcastNoise(pos, 36f, thrower.Team, thrower);

            Vector3 flashOrigin = pos + Vector3.up * 0.28f;
            var list = mgr.Combatants;
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                if (c == null || !c.IsAlive) continue;

                Vector3 eye = c.AimOrigin;
                float dist = Vector3.Distance(pos, eye);
                if (dist > radius) continue;

                if (IsOccludedByWall(flashOrigin, eye, c.Transform)) continue;

                Vector3 lookFwd = c.Transform.forward;
                if (c is WeaponManager wmCam && wmCam.playerCamera != null)
                {
                    lookFwd = wmCam.playerCamera.transform.forward;
                }
                Vector3 toFlash = (flashOrigin - eye).normalized;
                float facingDot = Vector3.Dot(lookFwd, toFlash);
                if (facingDot <= -0.25f && dist >= 16f) continue;

                float distFactor = Mathf.Clamp01(1f - dist / radius);
                float baseDur = facingDot > 0.15f ? 3.8f : (facingDot > -0.25f ? 2.1f : 0.95f);
                float finalDur = baseDur * Mathf.Lerp(0.55f, 1.0f, distFactor);

                if (c is WeaponManager wm)
                {
                    wm.TriggerFlashBlind(finalDur);
                }
                else if (c is BotAgent bot)
                {
                    bot.ApplyFlashBlind(finalDur);
                }
            }
        }

        private bool IsOccludedByWall(Vector3 from, Vector3 to, Transform targetRoot)
        {
            Vector3 diff = to - from;
            float dist = diff.magnitude;
            if (dist < 0.05f) return false;

            var hits = Physics.RaycastAll(from, diff / dist, dist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                var c = hits[i].collider;
                if (c == null || c.transform.IsChildOf(transform)) continue;
                if (targetRoot != null && c.transform.IsChildOf(targetRoot)) continue;
                if (c.GetComponentInParent<ICombatant>() != null || c.GetComponentInParent<DroppedWeaponPickup>() != null || c.GetComponentInParent<ThrownGrenade>() != null) continue;
                return true;
            }
            return false;
        }

        private void PlayDetonationAudio(bool isHE, Vector3 pos)
        {
            var sfxGo = new GameObject(isHE ? "HE_Boom_SFX" : "Flash_Bang_SFX");
            sfxGo.transform.position = pos;
            var src = sfxGo.AddComponent<AudioSource>();
            src.spatialBlend = 0.45f;
            src.minDistance = 6f;
            src.maxDistance = 48f;
            src.volume = isHE ? 0.95f : 0.85f;
            AudioClip clip = TacticalWeaponAudio.Load(isHE ? "hegrenade-2" : "flashbang-1") ?? CreateDetonationClip(isHE);
            src.clip = clip;
            src.Play();
            Destroy(sfxGo, clip.length + 0.2f);
        }

        private static Material _trailMat;
        private static void AttachFlightTrail(GameObject go, GrenadeType type)
        {
            var tr = go.AddComponent<TrailRenderer>();
            tr.time = 0.42f;
            tr.minVertexDistance = 0.12f;
            tr.startWidth = 0.048f;
            tr.endWidth = 0.004f;
            tr.numCornerVertices = 2;
            tr.numCapVertices = 2;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;
            if (_trailMat == null)
            {
                var sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                _trailMat = new Material(sh);
            }
            tr.sharedMaterial = _trailMat;

            Color c = type == GrenadeType.HE
                ? new Color(1.00f, 0.34f, 0.18f, 0.62f)
                : (type == GrenadeType.Flash
                    ? new Color(0.84f, 0.94f, 1.00f, 0.56f)
                    : new Color(0.74f, 0.80f, 0.86f, 0.44f));
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                new[] { new GradientAlphaKey(c.a, 0f), new GradientAlphaKey(0f, 1f) });
            tr.colorGradient = grad;
        }

        private static GameObject _heExplosionPrefab;
        private static bool SpawnAnimatedHEExplosion(Vector3 pos)
        {
            if (_heExplosionPrefab == null)
            {
                _heExplosionPrefab = Resources.Load<GameObject>("FX/HE_Explosion");
            }
            if (_heExplosionPrefab == null) return false;

            Vector3 spawnPos = pos;
            if (Physics.Raycast(pos + Vector3.up * 0.4f, Vector3.down, out RaycastHit gh, 1.4f, ~0, QueryTriggerInteraction.Ignore))
            {
                spawnPos = gh.point;
            }
            Instantiate(_heExplosionPrefab, spawnPos, Quaternion.identity);
            return true;
        }

        private static void SpawnDetonationVisual(Vector3 pos, Color col, float scale, float life)
        {
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "GrenadeDetonationFX";
            sphere.transform.position = pos;
            sphere.transform.localScale = Vector3.one * scale;
            var sc = sphere.GetComponent<Collider>();
            if (sc != null) Destroy(sc);
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color"));
            mat.color = col;
            sphere.GetComponent<Renderer>().sharedMaterial = mat;

            var light = sphere.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = col;
            light.range = scale * 2.5f;
            light.intensity = 6f;

            Destroy(sphere, life);
        }

        private static AudioClip CreateBounceClip()
        {
            const int sr = 22050;
            int len = (int)(sr * 0.06f);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                data[i] = Mathf.Sin(2f * Mathf.PI * 1150f * t) * Mathf.Exp(-t * 60f) * 0.5f;
            }
            var clip = AudioClip.Create("GrenadeBounce", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateDetonationClip(bool isHE)
        {
            const int sr = 44100;
            float dur = isHE ? 0.7f : 0.45f;
            int len = (int)(sr * dur);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                float env = isHE ? Mathf.Exp(-t * 5.2f) : Mathf.Exp(-t * 9.5f);
                float tone = isHE ? Mathf.Sin(2f * Mathf.PI * (78f - 40f * t) * t) : Mathf.Sin(2f * Mathf.PI * 2200f * t) * 0.25f;
                float noise = (Mathf.PerlinNoise(t * (isHE ? 850f : 2400f), 0.3f) * 2f - 1f);
                data[i] = Mathf.Clamp((tone * 0.55f + noise * 0.65f) * env, -1f, 1f);
            }
            var clip = AudioClip.Create(isHE ? "HE_Boom" : "Flash_Bang", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
