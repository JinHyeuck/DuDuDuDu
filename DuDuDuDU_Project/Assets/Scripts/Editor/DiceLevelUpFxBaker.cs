using System.IO;
using Coffee.UIExtensions;
using UnityEditor;
using UnityEngine;

namespace OJ.EditorTools
{
    /// <summary>
    /// 다이스 레벨업 파티클 프리팹을 만든다. <b>다시 누르면 프리팹에서 손으로 조절한 값이 사라진다</b> —
    /// 그래서 이미 있으면 묻는다. 단위는 캔버스 픽셀(1080 폭)이다.
    /// </summary>
    public static class DiceLevelUpFxBaker
    {
        private const string Folder = "Assets/Resources/Fx/";
        private const string PrefabPath = Folder + "DiceLevelUpFx.prefab";
        private const string GlowTexture = "Assets/Resources/Art/EventMinigame/Fishing/Event_Item_Get_Light.png";
        private const string RingTexture = "Assets/Resources/Art/Fx/Fx_Normal_4.png";
        private const string SparkleTexture = Folder + "LevelUp_Sparkle.png";

        private static readonly Color Gold = new Color(1f, 0.78f, 0.25f);
        private static readonly Color Pale = new Color(1f, 0.96f, 0.8f);
        private static readonly Color Sky = new Color(0.35f, 0.8f, 1f);

        [MenuItem("OJ/개발/다이스 레벨업 파티클 굽기")]
        private static void BakeFromMenu()
        {
            if (File.Exists(PrefabPath) && !EditorUtility.DisplayDialog("다이스 레벨업 파티클",
                    "프리팹이 이미 있습니다. 다시 구우면 손으로 조절한 값이 사라집니다.", "다시 굽기", "취소"))
                return;

            Bake();
        }

        public static void Bake()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(SparkleTexture);
            importer.textureType = TextureImporterType.Default;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();

            Material glow = SaveMaterial("LevelUp_Glow", GlowTexture);
            Material ring = SaveMaterial("LevelUp_Ring", RingTexture);
            Material sparkle = SaveMaterial("LevelUp_Sparkle", SparkleTexture);
            Material pixel = SaveMaterial("LevelUp_Pixel", null);

            var root = new GameObject("DiceLevelUpFx", typeof(RectTransform)) { layer = 5 };
            Transform gather = Group("Gather", root.transform);
            Transform burst = Group("Burst", root.transform);

            // 모이는 빛: 둘레에서 카드로 빨려 든다.
            ParticleSystem p = Emitter("Motes", gather, glow, 18, 0f, 0.1f, 0.16f, -1500f, -1100f, 14f, 24f, Pale, Sky);
            Circle(p, 230f, 0.15f);
            Stretch(p, 0.05f);

            // 터지는 순간의 빛. 두 겹 모두 가장자리가 부드럽다.
            p = Emitter("Halo", burst, glow, 1, 0f, 0.55f, 0.55f, 0f, 0f, 760f, 760f, new Color(0.45f, 0.4f, 1f, 0.45f), new Color(0.45f, 0.4f, 1f, 0.45f));
            SizeCurve(p, 0.6f, 1f);
            Fade(p, 0f);
            p = Emitter("Flash", burst, glow, 1, 0f, 0.24f, 0.24f, 0f, 0f, 520f, 520f, new Color(1f, 0.85f, 0.5f, 0.7f), new Color(1f, 0.85f, 0.5f, 0.7f));
            SizeCurve(p, 0.55f, 1f);
            Fade(p, 0f);

            p = Emitter("Ring", burst, ring, 1, 0.02f, 0.38f, 0.38f, 0f, 0f, 1300f, 1300f, Gold, Gold);
            SizeCurve(p, 0.3f, 1f);
            Fade(p, 0.35f);

            // 가는 불꽃 줄기 — 빠르게 나가 금방 멎는다.
            p = Emitter("Streaks", burst, glow, 34, 0f, 0.22f, 0.5f, 700f, 2300f, 12f, 24f, Pale, Gold, Sky);
            Circle(p, 40f, 1f);
            Drag(p, 5.5f);
            Stretch(p, 0.09f);
            Fade(p, 0.4f);

            // 튀는 픽셀 조각 — 게임 그림체와 같은 네모 점. 떨어지며 작아진다.
            p = Emitter("Pixels", burst, pixel, 40, 0f, 0.45f, 0.95f, 260f, 1150f, 10f, 22f, Pale, Gold, Sky);
            Circle(p, 60f, 1f);
            Drag(p, 3.2f);
            Force(p, -620f);
            SizeCurve(p, 1f, 0.15f);

            // 카드 둘레에 남는 반짝임.
            p = Emitter("Sparkles", burst, sparkle, 0, 0.1f, 0.3f, 0.65f, 0f, 40f, 32f, 74f, Pale, Gold, Sky);
            Circle(p, 190f, 0.75f);
            Rate(p, 28f, 0.6f);
            Twinkle(p);

            // 카드에서 천천히 떠오르는 알갱이.
            p = Emitter("Rise", burst, pixel, 0, 0.12f, 0.5f, 0.95f, 0f, 0f, 8f, 14f, Gold, Pale);
            ParticleSystem.ShapeModule box = p.shape;
            box.enabled = true;
            box.shapeType = ParticleSystemShapeType.Box;
            box.scale = new Vector3(230f, 200f, 0f);
            Rate(p, 36f, 0.7f);
            Force(p, 420f);
            Fade(p, 0.4f);

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log("[레벨업 연출] 파티클 프리팹을 구웠다: " + PrefabPath);
        }

        private static Material SaveMaterial(string name, string texturePath)
        {
            string path = Folder + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("UI/Additive");
                if (shader == null)
                    throw new System.InvalidOperationException("[레벨업 연출] UI/Additive 셰이더가 없다. UIParticle 패키지를 볼 것.");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            if (texturePath != null)
            {
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
                if (texture == null)
                    throw new System.InvalidOperationException("[레벨업 연출] 그림이 없다: " + texturePath);
                material.mainTexture = texture;
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static Transform Group(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(UIParticle)) { layer = 5 };
            go.transform.SetParent(parent, false);
            var particle = go.GetComponent<UIParticle>();
            // 캔버스 단위 그대로 그린다. 해상도가 달라도 카드에 대한 크기가 같다.
            particle.autoScalingMode = UIParticle.AutoScalingMode.UIParticle;
            particle.scale = 1f;
            particle.raycastTarget = false;
            particle.maskable = false;
            return go.transform;
        }

        private static ParticleSystem Emitter(string name, Transform parent, Material material, int count, float delay,
            float lifeMin, float lifeMax, float speedMin, float speedMax, float sizeMin, float sizeMax, params Color[] colors)
        {
            var go = new GameObject(name) { layer = 5 };
            go.transform.SetParent(parent, false);
            ParticleSystem system = go.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.useUnscaledTime = true;
            main.startDelay = delay;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 80;

            // 여러 색 중 하나를 고른다. 이어진 그라데이션에서 뽑으면 노랑과 하늘색 사이의 탁한 색이 섞인다.
            var keys = new GradientColorKey[colors.Length];
            for (int i = 0; i < colors.Length; i++)
                keys[i] = new GradientColorKey(colors[i], (i + 1f) / colors.Length);
            var gradient = new Gradient { mode = GradientMode.Fixed };
            gradient.SetKeys(keys, new[] { new GradientAlphaKey(colors[0].a, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(gradient) { mode = ParticleSystemGradientMode.RandomColor };

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 0f;
            if (count > 0)
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.maxParticleSize = 100f;
            return system;
        }

        private static void Circle(ParticleSystem system, float radius, float thickness)
        {
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius;
            shape.radiusThickness = thickness;
        }

        private static void Rate(ParticleSystem system, float perSecond, float duration)
        {
            ParticleSystem.MainModule main = system.main;
            main.duration = duration;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = perSecond;
        }

        private static void Stretch(ParticleSystem system, float velocityScale)
        {
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = velocityScale;
            renderer.lengthScale = 1.5f;
        }

        private static void Drag(ParticleSystem system, float drag)
        {
            ParticleSystem.LimitVelocityOverLifetimeModule limit = system.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 100000f;
            limit.dampen = 0f;
            limit.drag = drag;
            limit.multiplyDragByParticleSize = false;
            limit.multiplyDragByParticleVelocity = false;
        }

        private static void Force(ParticleSystem system, float y)
        {
            ParticleSystem.ForceOverLifetimeModule force = system.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.Local;
            force.y = y;
        }

        private static void SizeCurve(ParticleSystem system, float from, float to)
        {
            // 처음에 빠르고 끝에 느리다.
            var curve = new AnimationCurve(new Keyframe(0f, from, 0f, (to - from) * 2.4f), new Keyframe(1f, to, 0f, 0f));
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, curve);
        }

        private static void Twinkle(ParticleSystem system)
        {
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0f), new Keyframe(0.35f, 1f), new Keyframe(0.6f, 0.55f), new Keyframe(0.75f, 0.85f), new Keyframe(1f, 0f)));
        }

        /// <summary><paramref name="hold"/> 까지는 그대로, 그 뒤로 사라진다.</summary>
        private static void Fade(ParticleSystem system, float hold)
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, hold), new GradientAlphaKey(0f, 1f) });
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            color.color = gradient;
        }
    }
}
