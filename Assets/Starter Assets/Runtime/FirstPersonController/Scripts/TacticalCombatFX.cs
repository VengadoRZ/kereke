using System.Collections;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Utilidad compartida de VFX y audio táctico: materiales cacheados, trazadoras,
    /// fogonazo de cañón, impactos/partículas en paredes y cuerpo, y síntesis de audio (headshot/pasos).
    /// </summary>
    public static class TacticalCombatFX
    {
        private static Material _tracerMat;
        private static Material _muzzleMat;
        private static Material _holeMat;
        private static Material _sparkMat;
        private static Material _bloodMat;
        private static Texture2D _bulletHoleTex;

        private static AudioClip _headshotDinkClip;
        private static AudioClip _bodyHitClip;
        private static AudioClip _jumpClip;
        private static AudioClip _landClip;
        private static readonly AudioClip[] _fallbackStepClips = new AudioClip[4];

        private static Shader GetUnlitShader()
        {
            return Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
        }

        private static Material GetTracerMaterial()
        {
            if (_tracerMat == null)
            {
                _tracerMat = new Material(GetUnlitShader());
                _tracerMat.color = new Color(1f, 0.90f, 0.45f, 0.92f);
            }
            return _tracerMat;
        }

        private static Material GetMuzzleMaterial()
        {
            if (_muzzleMat == null)
            {
                _muzzleMat = new Material(GetUnlitShader());
                _muzzleMat.color = new Color(1f, 0.92f, 0.50f, 0.96f);
            }
            return _muzzleMat;
        }

        private static Material GetBulletHoleMaterial()
        {
            if (_holeMat == null)
            {
                _bulletHoleTex = CreateBulletHoleTexture();
                var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard");
                _holeMat = new Material(sh);
                if (_holeMat.HasProperty("_BaseMap")) _holeMat.SetTexture("_BaseMap", _bulletHoleTex);
                else _holeMat.mainTexture = _bulletHoleTex;
                _holeMat.color = Color.white;
                if (_holeMat.HasProperty("_Surface"))
                {
                    _holeMat.SetFloat("_Surface", 1f);
                    _holeMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    _holeMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    _holeMat.SetInt("_ZWrite", 0);
                    _holeMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    _holeMat.renderQueue = 3000;
                }
            }
            return _holeMat;
        }

        private static Material GetSparkMaterial()
        {
            if (_sparkMat == null)
            {
                _sparkMat = new Material(GetUnlitShader());
                _sparkMat.color = new Color(0.95f, 0.78f, 0.48f, 0.92f);
            }
            return _sparkMat;
        }

        private static Material GetBloodMaterial()
        {
            if (_bloodMat == null)
            {
                _bloodMat = new Material(GetUnlitShader());
                _bloodMat.color = new Color(0.72f, 0.04f, 0.04f, 0.95f);
            }
            return _bloodMat;
        }

        private static Texture2D CreateBulletHoleTexture()
        {
            const int sz = 32;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            float c = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - c) / c;
                    float dy = (y - c) / c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    Color px = new Color(0f, 0f, 0f, 0f);
                    if (r < 0.42f)
                    {
                        px = new Color(0.05f, 0.05f, 0.05f, 0.96f);
                    }
                    else if (r < 0.86f)
                    {
                        float fade = 1f - Mathf.Clamp01((r - 0.42f) / 0.44f);
                        px = new Color(0.24f, 0.22f, 0.19f, fade * 0.65f);
                    }
                    tex.SetPixel(x, y, px);
                }
            }
            tex.Apply();
            return tex;
        }

        public static IEnumerator SpawnMuzzleFlash(Vector3 pos, Quaternion rot, float scale = 0.075f)
        {
            var flashObj = new GameObject("MuzzleFlashFX");
            flashObj.transform.SetPositionAndRotation(pos, rot);

            if (!TacticalGraphicsSettings.IsLowQuality)
            {
                var light = flashObj.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.84f, 0.38f);
                light.range = 4.2f;
                light.intensity = 2.4f;
            }

            Material flashMat = GetMuzzleMaterial();
            float roll = Random.Range(0f, 180f);
            for (int i = 0; i < 2; i++)
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = $"FlashQuad_{i}";
                quad.transform.SetParent(flashObj.transform, false);
                quad.transform.localPosition = Vector3.forward * 0.02f;
                quad.transform.localRotation = Quaternion.Euler(i == 0 ? 0f : 90f, 0f, roll + i * 45f);
                quad.transform.localScale = new Vector3(scale, scale * 0.42f, 1f);
                var col = quad.GetComponent<Collider>();
                if (col != null) Object.Destroy(col);
                quad.GetComponent<Renderer>().sharedMaterial = flashMat;
            }

            yield return new WaitForSeconds(0.028f);
            if (flashObj != null) Object.Destroy(flashObj);
        }

        public static IEnumerator SpawnBulletTracer(Vector3 start, Vector3 end, bool isBot = false)
        {
            var tracerObj = new GameObject(isBot ? "BotTracerFX" : "BulletTracerFX");
            var lr = tracerObj.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.SetPosition(0, start);
            lr.SetPosition(1, start);
            lr.startWidth = isBot ? 0.011f : 0.0024f;
            lr.endWidth = isBot ? 0.003f : 0.0008f;
            lr.sharedMaterial = GetTracerMaterial();

            float totalDist = Vector3.Distance(start, end);
            if (totalDist < 0.05f)
            {
                Object.Destroy(tracerObj);
                yield break;
            }

            Vector3 dir = (end - start) / totalDist;
            float speed = isBot ? 260f : 360f;
            float traveled = 0f;
            float tracerLength = Mathf.Min(isBot ? 2.2f : 1.5f, totalDist * 0.55f);

            while (traveled < totalDist)
            {
                traveled += speed * Time.deltaTime;
                Vector3 head = start + dir * Mathf.Min(traveled, totalDist);
                Vector3 tail = start + dir * Mathf.Max(0f, traveled - tracerLength);
                if (lr != null)
                {
                    lr.SetPosition(0, tail);
                    lr.SetPosition(1, head);
                }
                yield return null;
            }

            if (tracerObj != null) Object.Destroy(tracerObj);
        }

        public static void SpawnWorldImpact(Vector3 point, Vector3 normal)
        {
            Vector3 safeNormal = normal.sqrMagnitude > 1e-4f ? normal.normalized : Vector3.up;

            // 1. Marca de impacto circular (sin emparentar a colliders con escala no uniforme)
            var hole = GameObject.CreatePrimitive(PrimitiveType.Quad);
            hole.name = "BulletHoleFX";
            hole.transform.position = point + safeNormal * 0.003f;
            hole.transform.rotation = Quaternion.LookRotation(-safeNormal);
            hole.transform.Rotate(0f, 0f, Random.Range(0f, 360f), Space.Self);
            hole.transform.localScale = Vector3.one * 0.075f;
            var col = hole.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            hole.GetComponent<Renderer>().sharedMaterial = GetBulletHoleMaterial();
            bool lowGfx = TacticalGraphicsSettings.IsLowQuality;
            Object.Destroy(hole, lowGfx ? 4.5f : 9f);

            // 2. Chispas / polvo corto
            int sparkCount = lowGfx ? 2 : 7;
            SpawnBurstParticles("WorldImpactSparks", point + safeNormal * 0.015f, safeNormal,
                GetSparkMaterial(), new Color(0.95f, 0.78f, 0.45f, 0.9f), sparkCount, 0.032f, 2.2f, 0.24f);
        }

        public static void SpawnBodyImpact(Vector3 point, Vector3 normal, bool isHeadshot)
        {
            Vector3 safeNormal = normal.sqrMagnitude > 1e-4f ? normal.normalized : Vector3.up;
            bool lowGfx = TacticalGraphicsSettings.IsLowQuality;
            int count = lowGfx ? (isHeadshot ? 6 : 3) : (isHeadshot ? 14 : 7);
            float size = isHeadshot ? 0.055f : 0.038f;
            float speed = isHeadshot ? 3.2f : 2.0f;
            SpawnBurstParticles("BodyImpactBlood", point + safeNormal * 0.02f, safeNormal,
                GetBloodMaterial(), new Color(0.75f, 0.05f, 0.05f, 0.95f), count, size, speed, 0.28f);
        }

        private static void SpawnBurstParticles(
            string name,
            Vector3 pos,
            Vector3 normal,
            Material mat,
            Color startColor,
            int burstCount,
            float size,
            float speed,
            float lifetime)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(normal);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = lifetime;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.6f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.55f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.15f);
            main.startColor = startColor;
            main.gravityModifier = 0.65f;
            main.playOnAwake = false;

            var emission = ps.emission;
            emission.enabled = true;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)burstCount) });
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 36f;
            shape.radius = 0.02f;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (pr != null) pr.sharedMaterial = mat;

            go.SetActive(true);
            ps.Play();
            Object.Destroy(go, lifetime + 0.15f);
        }

        public static AudioClip GetHeadshotDinkClip()
        {
            if (_headshotDinkClip != null) return _headshotDinkClip;
            const int sr = 44100;
            int len = (int)(sr * 0.15f);
            float[] samples = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                float snap = Mathf.Exp(-t * 95f) * (Mathf.PerlinNoise(t * 2400f, 0.2f) * 2f - 1f);
                float dink = (Mathf.Sin(2f * Mathf.PI * 1980f * t) * 0.55f +
                              Mathf.Sin(2f * Mathf.PI * 3340f * t) * 0.45f) * Mathf.Exp(-t * 24f);
                samples[i] = Mathf.Clamp((snap * 0.65f + dink * 0.85f), -1f, 1f);
            }
            _headshotDinkClip = AudioClip.Create("HeadshotDink_FX", len, 1, sr, false);
            _headshotDinkClip.SetData(samples, 0);
            return _headshotDinkClip;
        }

        public static AudioClip GetBodyHitConfirmClip()
        {
            if (_bodyHitClip != null) return _bodyHitClip;
            const int sr = 44100;
            int len = (int)(sr * 0.055f);
            float[] samples = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-t * 65f);
                float thump = Mathf.Sin(2f * Mathf.PI * (260f - 110f * t * 14f) * t);
                samples[i] = Mathf.Clamp(thump * env * 0.65f, -1f, 1f);
            }
            _bodyHitClip = AudioClip.Create("BodyHit_FX", len, 1, sr, false);
            _bodyHitClip.SetData(samples, 0);
            return _bodyHitClip;
        }

        public static AudioClip GetFallbackFootstepClip(int variant)
        {
            int idx = Mathf.Abs(variant) % _fallbackStepClips.Length;
            if (_fallbackStepClips[idx] != null) return _fallbackStepClips[idx];

            const int sr = 44100;
            int len = (int)(sr * 0.095f);
            float[] samples = new float[len];
            float seed = 0.17f + idx * 1.31f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Min(t / 0.004f, 1f) * Mathf.Exp(-t * 44f);
                float grit = Mathf.PerlinNoise(t * (720f + idx * 75f), seed) * 2f - 1f;
                float thud = Mathf.Sin(2f * Mathf.PI * (115f + idx * 9f - 450f * t) * t);
                samples[i] = Mathf.Clamp((grit * 0.55f + thud * 0.50f) * env * 0.72f, -1f, 1f);
            }
            var clip = AudioClip.Create($"StepFallback_{idx}", len, 1, sr, false);
            clip.SetData(samples, 0);
            _fallbackStepClips[idx] = clip;
            return clip;
        }

        public static AudioClip GetFallbackJumpClip()
        {
            if (_jumpClip != null) return _jumpClip;
            const int sr = 44100;
            int len = (int)(sr * 0.11f);
            float[] samples = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Min(t / 0.008f, 1f) * Mathf.Exp(-t * 28f);
                float cloth = Mathf.PerlinNoise(t * 480f, 0.7f) * 2f - 1f;
                samples[i] = Mathf.Clamp(cloth * env * 0.45f, -1f, 1f);
            }
            _jumpClip = AudioClip.Create("JumpCloth_FX", len, 1, sr, false);
            _jumpClip.SetData(samples, 0);
            return _jumpClip;
        }

        public static AudioClip GetFallbackLandClip()
        {
            if (_landClip != null) return _landClip;
            const int sr = 44100;
            int len = (int)(sr * 0.14f);
            float[] samples = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Min(t / 0.003f, 1f) * Mathf.Exp(-t * 26f);
                float low = Mathf.Sin(2f * Mathf.PI * (88f - 280f * t) * t);
                float grit = Mathf.PerlinNoise(t * 600f, 1.9f) * 2f - 1f;
                samples[i] = Mathf.Clamp((low * 0.72f + grit * 0.42f) * env * 0.80f, -1f, 1f);
            }
            _landClip = AudioClip.Create("LandThud_FX", len, 1, sr, false);
            _landClip.SetData(samples, 0);
            return _landClip;
        }

        public static void PlayClip3D(AudioClip clip, Vector3 position, float volume, float minDistance, float maxDistance, float pitch = 1f)
        {
            if (clip == null || volume <= 0.001f) return;
            var go = new GameObject("Temp3DAudio");
            go.transform.position = position;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = volume;
            src.pitch = pitch;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = minDistance;
            src.maxDistance = maxDistance;
            src.Play();
            Object.Destroy(go, clip.length / Mathf.Max(0.25f, pitch) + 0.1f);
        }
    }
}
