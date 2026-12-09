using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LavaGalli.EditorTools
{
    /// <summary>
    /// The "make it pretty" half of the level builder: post-processing, sky, lighting,
    /// procedural textures, lava particles and static-mesh merging.
    /// </summary>
    public static partial class LevelBuilder
    {
        const string TexDir = Root + "/Textures/Generated";
        const string MeshDir = Root + "/Meshes/Generated";
        const string ProfilePath = Root + "/Settings/LavaGalliVolume.asset";

        static readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>();

        // ================================================================ pipeline + post

        static void TunePipeline()
        {
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.msaaSampleCount = 4;
                urp.shadowDistance = 80f;            // shorter range = crisper shadows near the player
                urp.shadowCascadeCount = 4;
                urp.supportsCameraOpaqueTexture = true; // heat haze reads the screen behind it
                EditorUtility.SetDirty(urp);
            }
        }

        // ================================================================ custom shaders

        static Material WindMat(string name, Color color, float sway, float flutter, float speed = 1.3f)
        {
            var m = Mat(name, color, 0.2f);
            var s = Shader.Find("LavaGalli/WindLit");
            if (s == null) return m;
            m.shader = s;
            m.SetColor("_BaseColor", color);
            m.SetFloat("_WindStrength", sway);
            m.SetFloat("_Flutter", flutter);
            m.SetFloat("_WindSpeed", speed);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material GlowMat(string name, Color hdr, float shape, float softness)
        {
            string path = $"{MatDir}/G_{name}.mat";
            var shader = Shader.Find("LavaGalli/Glow");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            else m.shader = shader;
            m.SetColor("_Color", hdr);
            m.SetFloat("_Shape", shape);
            m.SetFloat("_Softness", softness);
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>A soft camera-facing halo (kept outside the merged city so it can billboard).</summary>
        static void Halo(Transform parent, Vector3 pos, float size, Material mat)
        {
            var go = Prim(PrimitiveType.Quad, "Halo", parent, pos, Vector3.one * size, mat);
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>Faint sunbeams slanting down into the lane, lined up with the sun.</summary>
        static void AddLightShafts(Transform parent, List<Vector3> path, float z0, float z1)
        {
            Vector3 sunDir = (Quaternion.Euler(38f, -30f, 0f) * Vector3.forward).normalized;
            Vector3 normal = Vector3.Cross(Vector3.right, sunDir).normalized;
            var mat = GlowMat("Sunbeam", new Color(1f, 0.8f, 0.55f) * 0.11f, 1f, 1.4f);
            for (float z = z0 + 12f; z < z1 - 8f; z += Lerp(14f, 22f, (float)rng.NextDouble()))
            {
                float len = Lerp(22f, 32f, (float)rng.NextDouble());
                Vector3 centre = new Vector3(Lerp(-3f, 3f, (float)rng.NextDouble()), PathHeightAt(path, z) + 5f, z);
                var go = Prim(PrimitiveType.Quad, "Sun Shaft", parent, centre, new Vector3(Lerp(1.5f, 3.5f, (float)rng.NextDouble()), len, 1f), mat);
                go.transform.rotation = Quaternion.LookRotation(normal, -sunDir);
                var r = go.GetComponent<MeshRenderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        /// <summary>Upright shimmer sheets riding on the lava surface along the lane.</summary>
        static void AddHeatHaze(GameObject lava, float z0, float z1)
        {
            var shader = Shader.Find("LavaGalli/HeatHaze");
            if (shader == null) return;
            string path = $"{MatDir}/HeatHaze.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            else m.shader = shader;
            m.SetTexture("_NoiseTex", Tex("HazeNoise", 128, (u, v) => new Color(Fractal(u, v, 4, 3), Fractal(u + 0.43f, v + 0.17f, 4, 3), 0.5f)));
            m.renderQueue = (int)RenderQueue.Transparent - 10;
            EditorUtility.SetDirty(m);

            Vector3 s = lava.transform.lossyScale;
            for (float z = z0; z < z1; z += 7f)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = "Heat Haze";
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(lava.transform, false);
                go.transform.localPosition = lava.transform.InverseTransformPoint(new Vector3(0f, lava.transform.position.y, z));
                go.transform.localScale = new Vector3(LaneHalfWidth * 2f / s.x, 2.6f / s.y, 1f);
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        // ================================================================ bump maps

        /// <summary>Tangent-space normal map from a tileable height field (wraps at the edges).</summary>
        static Texture2D NormalTex(string name, int size, System.Func<float, float, float> height, float strength)
        {
            if (Textures.TryGetValue(name, out var cached) && cached != null) return cached;
            var h = new float[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                h[y * size + x] = height((x + 0.5f) / size, (y + 0.5f) / size);
            float H(int x, int y) => h[((y % size + size) % size) * size + ((x % size + size) % size)];

            Directory.CreateDirectory(TexDir);
            string path = $"{TexDir}/{name}.png";
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (H(x + 1, y) - H(x - 1, y)) * strength;
                float dy = (H(x, y + 1) - H(x, y - 1)) * strength;
                Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                px[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
            t.SetPixels(px);
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(path) is TextureImporter imp)
            {
                imp.textureType = TextureImporterType.NormalMap;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.mipmapEnabled = true;
                imp.anisoLevel = 4;
                imp.SaveAndReimport();
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Textures[name] = tex;
            return tex;
        }

        /// <summary>The bump map that goes with one of the generated colour textures, if any.</summary>
        static (Texture2D map, float scale) NormalFor(Texture tex)
        {
            if (tex == null) return (null, 0f);
            switch (tex.name)
            {
                case "Plaster": return (NormalTex("Plaster_N", 256, PlasterHeight, 3f), 0.3f);
                case "Asphalt": return (NormalTex("Asphalt_N", 256, AsphaltHeight, 4f), 0.5f);
                case "Wood": return (NormalTex("Wood_N", 128, WoodHeight, 3f), 0.5f);
                case "Brick": return (NormalTex("Brick_N", 512, BrickHeight, 10f), 1f);
                default: return (null, 0f);
            }
        }

        static float PlasterHeight(float u, float v)
        {
            float fine = Fractal(u, v, 64, 2);   // sand-grain roughness only; big blotches read as rot
            float crack = Mathf.Pow(1f - Mathf.Abs(Fractal(u + 0.61f, v + 0.13f, 6, 3) * 2f - 1f), 40f);
            return fine * 0.6f - crack * 0.25f;
        }

        static float AsphaltHeight(float u, float v)
        {
            float grain = Fractal(u, v, 64, 2);
            float crack = Mathf.Pow(1f - Mathf.Abs(Fractal(u + 0.2f, v, 4, 3) * 2f - 1f), 30f);
            return grain * 0.7f - crack;
        }

        static float WoodHeight(float u, float v)
        {
            float grain = Mathf.Sin((v * 40f + Fractal(u, v, 4, 3) * 6f) * Mathf.PI) * 0.5f + 0.5f;
            return grain * 0.6f + Fractal(u, v, 32, 2) * 0.4f;
        }

        // ---- exposed brick (old-city houses): 32 courses x 8 bricks per tile, half-brick bond

        const int BrickRows = 32, BrickCols = 8;

        static float BrickHeight(float u, float v)
        {
            float row = v * BrickRows;
            int r = Mathf.FloorToInt(row);
            float col = u * BrickCols + (r % 2 == 0 ? 0f : 0.5f);
            float fy = row - r, fx = col - Mathf.Floor(col);
            float mortar = Mathf.Min(Mathf.Min(fy, 1f - fy) * 4f, Mathf.Min(fx, 1f - fx) * 16f); // ~0 in the joints
            float face = Mathf.SmoothStep(0f, 0.35f, mortar);
            return face * (0.8f + 0.2f * Fractal(u, v, 64, 2));
        }

        static Texture2D BrickTex() => Tex("Brick", 512, (u, v) =>
        {
            float row = v * BrickRows;
            int r = Mathf.FloorToInt(row);
            float col = u * BrickCols + (r % 2 == 0 ? 0f : 0.5f);
            int c = Mathf.FloorToInt(col);
            float face = BrickHeight(u, v);
            float tone = Hash(((c % BrickCols) + BrickCols) % BrickCols, r);
            Color brick = Color.Lerp(new Color(0.62f, 0.27f, 0.18f), new Color(0.78f, 0.42f, 0.28f), tone);
            brick *= 0.85f + 0.15f * Fractal(u, v, 32, 3);
            Color mortar = new Color(0.78f, 0.74f, 0.66f);
            return Color.Lerp(mortar, brick, Mathf.SmoothStep(0.2f, 0.6f, face));
        });

        static VolumeProfile BuildVolumeProfile()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ProfilePath));
            AssetDatabase.DeleteAsset(ProfilePath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);

            var tm = Add<Tonemapping>(profile);
            tm.mode.Override(TonemappingMode.ACES);

            var bloom = Add<Bloom>(profile);
            bloom.threshold.Override(1.3f);
            bloom.intensity.Override(0.75f);
            bloom.scatter.Override(0.55f);
            bloom.tint.Override(new Color(1f, 0.85f, 0.75f));

            var ca = Add<ColorAdjustments>(profile);
            ca.postExposure.Override(0.45f);
            ca.contrast.Override(18f);
            ca.saturation.Override(10f);
            ca.colorFilter.Override(Color.white);

            var wb = Add<WhiteBalance>(profile);
            wb.temperature.Override(3f);

            var vig = Add<Vignette>(profile);
            vig.intensity.Override(0.18f);
            vig.smoothness.Override(0.45f);
            vig.color.Override(Color.black);

            var lgg = Add<LiftGammaGain>(profile);
            lgg.lift.Override(new Vector4(1f, 0.97f, 1.02f, 0f));     // slightly cool shadows
            lgg.gain.Override(new Vector4(1.02f, 1f, 0.98f, 0f));     // warm highlights

            var grain = Add<FilmGrain>(profile);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.12f);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        static T Add<T>(VolumeProfile profile) where T : VolumeComponent
        {
            var c = profile.Add<T>(true);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }

        static void AddGlobalVolume(VolumeProfile profile)
        {
            var go = new GameObject("Post Processing");
            var v = go.AddComponent<Volume>();
            v.isGlobal = true;
            v.priority = 1;
            v.sharedProfile = profile;
        }

        static void SetupCamera(Camera cam)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            data.renderShadows = true;
            cam.allowHDR = true;
            cam.allowMSAA = true;
        }

        // ================================================================ sky + light

        static Light SetupSkyAndLight(bool level)
        {
            var sky = Mat("Sky", Color.white);
            sky.shader = Shader.Find("Skybox/Procedural");
            sky.SetFloat("_SunDisk", 2f);
            sky.SetFloat("_SunSize", 0.05f);
            sky.SetFloat("_SunSizeConvergence", 4f);
            sky.SetFloat("_AtmosphereThickness", 1.35f);
            sky.SetColor("_SkyTint", new Color(0.75f, 0.6f, 0.55f));
            sky.SetColor("_GroundColor", new Color(0.35f, 0.16f, 0.1f));
            sky.SetFloat("_Exposure", 1.25f);
            RenderSettings.skybox = sky;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.88f, 0.72f);
            sun.intensity = 2.1f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sun.transform.eulerAngles = new Vector3(38f, -30f, 0f);
            RenderSettings.sun = sun;

            // Warm "lava bounce" from below, cool sky from above.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.58f, 0.66f, 0.82f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.55f, 0.5f);
            RenderSettings.ambientGroundColor = new Color(0.5f, 0.25f, 0.12f);
            RenderSettings.ambientIntensity = 1f;

            RenderSettings.fog = level;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0035f;
            RenderSettings.fogColor = new Color(0.8f, 0.66f, 0.58f);
            return sun;
        }

        // ================================================================ lava look

        static Material LavaMat()
        {
            var m = Mat("Lava", Color.white, 0.82f, new Color(2.6f, 0.8f, 0.12f),
                Tex("LavaBase", 256, LavaBasePixel), new Vector2(8f, 8f));
            m.SetTexture("_EmissionMap", Tex("LavaGlow", 256, LavaGlowPixel));
            var molten = Shader.Find("LavaGalli/Lava");
            if (molten != null && m.shader != molten)
            {
                m.shader = molten;
                m.SetColor("_BaseColor", Color.white);
                m.SetColor("_EmissionColor", new Color(2.6f, 0.8f, 0.12f));
                EditorUtility.SetDirty(m);
            }
            return m;
        }

        static float LavaField(float u, float v)
        {
            // ridged noise: bright where the fractal crosses 0.5 -> thin glowing cracks between crusty plates
            float n = Fractal(u, v, 6, 4);
            float ridge = 1f - Mathf.Abs(n * 2f - 1f);
            return Mathf.Pow(Mathf.Clamp01(ridge), 6f);
        }

        static Color LavaBasePixel(float u, float v)
        {
            float crack = LavaField(u, v);
            float crust = 0.08f + 0.1f * Fractal(u + 0.37f, v + 0.11f, 16, 3);
            Color rock = new Color(crust * 1.1f, crust * 0.6f, crust * 0.45f);
            return Color.Lerp(rock, new Color(1f, 0.45f, 0.08f), crack);
        }

        static Color LavaGlowPixel(float u, float v)
        {
            float crack = LavaField(u, v);
            float pool = Mathf.SmoothStep(0.62f, 0.85f, Fractal(u + 0.5f, v + 0.2f, 3, 2)); // a few molten pools
            float g = Mathf.Clamp01(crack + pool * 0.8f);
            return new Color(g, g * 0.75f, g * 0.35f);
        }

        static void AddLavaParticles(GameObject lava, float laneWidth)
        {
            Vector3 s = lava.transform.localScale;
            float shapeX = laneWidth / Mathf.Max(0.01f, s.x);      // plane mesh is 10 units wide in local space

            // glowing embers
            var embers = NewParticles("Embers", lava.transform, ParticleMat("Ember", true, new Color(3f, 1.6f, 0.6f)));
            var main = embers.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 6.5f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.8f, 0.3f), new Color(1f, 0.35f, 0.05f));
            main.maxParticles = 2500;
            var em = embers.emission; em.rateOverTime = 260f;
            var sh = embers.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(shapeX, 0.05f, 10f);
            var vel = embers.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            vel.y = new ParticleSystem.MinMaxCurve(0.8f, 3f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            var noise = embers.noise; noise.enabled = true; noise.strength = 0.6f; noise.frequency = 0.6f; noise.scrollSpeed = 0.4f;
            var col = embers.colorOverLifetime; col.enabled = true;
            col.color = Fade(new Color(1f, 0.9f, 0.5f), new Color(1f, 0.25f, 0.02f), 0.1f, 1f, 0f);
            var size = embers.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

            // heat smoke
            var smoke = NewParticles("Smoke", lava.transform, ParticleMat("Smoke", false, new Color(0.25f, 0.18f, 0.16f, 1f)));
            main = smoke.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 11f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(3f, 7f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.14f), new Color(0.8f, 0.7f, 0.65f, 0.08f));
            main.maxParticles = 400;
            em = smoke.emission; em.rateOverTime = 22f;
            sh = smoke.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(shapeX * 1.3f, 0.05f, 10f);
            vel = smoke.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            vel.y = new ParticleSystem.MinMaxCurve(0.3f, 0.9f); // smoke
            vel.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            var rot = smoke.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            col = smoke.colorOverLifetime; col.enabled = true;
            col.color = Fade(Color.white, new Color(0.6f, 0.55f, 0.55f), 0.25f, 1f, 0f);
            size = smoke.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));
        }

        static ParticleSystem NewParticles(string name, Transform parent, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        static ParticleSystem.MinMaxGradient Fade(Color a, Color b, float fadeIn, float peak, float end)
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peak, fadeIn), new GradientAlphaKey(peak * 0.8f, 0.7f), new GradientAlphaKey(end, 1f) });
            return new ParticleSystem.MinMaxGradient(g);
        }

        static Material ParticleMat(string name, bool additive, Color color)
        {
            string path = $"{MatDir}/P_{name}.mat";
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            else m.shader = shader;
            m.SetTexture("_BaseMap", Tex("SoftDot", 64, SoftDotPixel));
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Surface", 1f);                       // transparent
            m.SetFloat("_Blend", additive ? 2f : 0f);         // additive / alpha
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Color SoftDotPixel(float u, float v)
        {
            float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
            float a = Mathf.Clamp01(1f - d);
            a = a * a * (3f - 2f * a);
            return new Color(1f, 1f, 1f, a);
        }

        // ================================================================ surface textures

        static Texture2D PlasterTex() => Tex("Plaster", 256, (u, v) =>
        {
            float n = Fractal(u, v, 8, 4);
            float streak = Fractal(u * 1f, 0.5f, 24, 2);                        // vertical rain stains
            float stain = Mathf.SmoothStep(0.55f, 0.8f, streak) * (0.4f + 0.6f * v);
            float patch = Mathf.SmoothStep(0.6f, 0.7f, Fractal(u + 0.3f, v + 0.7f, 4, 3)); // peeled paint
            float g = 0.88f + 0.12f * n - 0.22f * stain - 0.12f * patch;
            return new Color(g, g * 0.98f, g * 0.95f);
        });

        static Texture2D AsphaltTex() => Tex("Asphalt", 256, (u, v) =>
        {
            float n = Fractal(u, v, 32, 3);
            float speck = Hash(Mathf.FloorToInt(u * 256), Mathf.FloorToInt(v * 256)) > 0.93f ? 0.12f : 0f;
            float crack = Mathf.Pow(1f - Mathf.Abs(Fractal(u + 0.2f, v, 4, 3) * 2f - 1f), 30f) * 0.4f;
            float g = 0.55f + 0.35f * n + speck - crack;
            return new Color(g, g, g);
        });

        static Texture2D WoodTex() => Tex("Wood", 128, (u, v) =>
        {
            float grain = Mathf.Sin((v * 40f + Fractal(u, v, 4, 3) * 6f) * Mathf.PI) * 0.5f + 0.5f;
            float g = 0.72f + 0.28f * grain * (0.6f + 0.4f * Fractal(u, v, 16, 2));
            return new Color(g, g * 0.95f, g * 0.9f);
        });

        static Texture2D Tex(string name, int size, System.Func<float, float, Color> pixel)
        {
            if (Textures.TryGetValue(name, out var cached) && cached != null) return cached;
            Directory.CreateDirectory(TexDir);
            string path = $"{TexDir}/{name}.png";
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                px[y * size + x] = pixel((x + 0.5f) / size, (y + 0.5f) / size);
            t.SetPixels(px);
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(path) is TextureImporter imp)
            {
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.mipmapEnabled = true;
                imp.anisoLevel = 4;
                imp.alphaIsTransparency = name == "SoftDot";
                imp.SaveAndReimport();
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Textures[name] = tex;
            return tex;
        }

        // ---- tileable value noise (period in cells, so every texture wraps seamlessly)

        static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return (h ^ (h >> 16)) / (float)uint.MaxValue;
            }
        }

        static float ValueNoise(float u, float v, int period)
        {
            float x = u * period, y = v * period;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int Wrap(int i) => ((i % period) + period) % period;
            float a = Hash(Wrap(x0), Wrap(y0)), b = Hash(Wrap(x0 + 1), Wrap(y0));
            float c = Hash(Wrap(x0), Wrap(y0 + 1)), d = Hash(Wrap(x0 + 1), Wrap(y0 + 1));
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Fractal(float u, float v, int basePeriod, int octaves)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int p = basePeriod;
            for (int o = 0; o < octaves; o++)
            {
                sum += ValueNoise(u, v, p) * amp;
                norm += amp;
                amp *= 0.5f;
                p *= 2;
            }
            return sum / norm;
        }

        // ================================================================ static mesh merging

        /// <summary>
        /// Merges every collider-free decorative mesh under root into one mesh per material.
        /// Thousands of windows/signs become a handful of draw calls.
        /// </summary>
        static void CombineStatic(Transform root, string sceneName)
        {
            string dir = $"{MeshDir}/{sceneName}";
            AssetDatabase.DeleteAsset(dir);
            Directory.CreateDirectory(dir);
            AssetDatabase.Refresh();

            var groups = new Dictionary<Material, List<CombineInstance>>();
            var toDelete = new List<GameObject>();
            Matrix4x4 toLocal = root.worldToLocalMatrix;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || mf.sharedMesh == null || mr.sharedMaterial == null) continue;
                if (!groups.TryGetValue(mr.sharedMaterial, out var list)) groups[mr.sharedMaterial] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = mf.sharedMesh, transform = toLocal * mf.transform.localToWorldMatrix });
                if (mf.GetComponent<Collider>() != null) { Object.DestroyImmediate(mr); Object.DestroyImmediate(mf); }
                else toDelete.Add(mf.gameObject);
            }
            foreach (var go in toDelete) if (go != null && go.transform.childCount == 0) Object.DestroyImmediate(go);

            int i = 0;
            foreach (var kv in groups)
            {
                var mesh = new Mesh { name = $"{sceneName}_{kv.Key.name}", indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(kv.Value.ToArray(), true, true);
                mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, $"{dir}/{i++:000}_{kv.Key.name}.asset");
                var go = new GameObject("Merged " + kv.Key.name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                go.GetComponent<MeshRenderer>().sharedMaterial = kv.Key;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            }
        }
    }
}
