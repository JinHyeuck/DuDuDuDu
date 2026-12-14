using UnityEngine;
using OJ.Dice;

namespace OJ.Hunting
{
    /// <summary>
    /// 레어·킹 다이스 탄환의 꼬리(트레일)와 불꽃 파티클. 기본 다이스 탄환에는 켜지지 않는다.
    ///
    /// 레어·킹이 기본 다이스와 <b>같은 탄환 스프라이트</b>를 쏴서 특별해 보이지 않았다(2026-11-30 사용자 요청).
    /// 그림을 새로 만들지 않고, 다이스 색으로 꼬리와 흩날리는 뭉게 입자만 붙인다.
    /// 처음엔 사각 입자였는데 사용자가 구름 모양을 골랐다(2026-12-01) — 자리 효과 입자와 같은 <see cref="SoftPuffSprite"/> 를 쓴다.
    /// 레어와 킹은 같은 위상이라 연출도 같다(색만 다이스마다 다르다).
    ///
    /// 탄환은 풀에서 재사용되므로(<c>BulletPool</c>) 처음 쓸 때 한 번만 만들고, 쏠 때마다 꼬리를 비운다 —
    /// 안 비우면 풀에서 꺼낸 자리에서 날아온 자리까지 긴 선이 그어진다.
    /// 재질은 탄환 스프라이트의 것(Sprites-Default)을 그대로 빌린다. 셰이더를 이름으로 찾으면 빌드에서 빠질 수 있다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BulletFx : MonoBehaviour
    {
        private const float TrailTime = 0.16f;
        private const float TrailStartWidth = 0.26f; // 가장자리가 흐려 보이는 폭이 줄어서 조금 넓혔다.
        private const float SparkPerUnit = 14f;
        private const float SparkLifetime = 0.28f;

        private TrailRenderer trail;
        private ParticleSystem sparks;
        private bool active;

        /// <summary>이 탄환의 다이스에 맞춰 켜거나 끈다. <c>Bullet.SetBulletStat</c> 이 부른다.</summary>
        public void Apply(DiceType diceType, SpriteRenderer body)
        {
            active = DiceEvolution.GetTier(diceType) != DiceTier.Base;
            if (!active)
            {
                SetEmitting(false);
                return;
            }

            EnsureBuilt(body);

            Color color = DiceMetaDataProvider.GetColor(diceType);
            Color head = new Color(color.r, color.g, color.b, 0.85f);
            Color tail = new Color(color.r, color.g, color.b, 0f);

            trail.startColor = head;
            trail.endColor = tail;

            ParticleSystem.MainModule main = sparks.main;
            main.startColor = new ParticleSystem.MinMaxGradient(Color.Lerp(color, Color.white, 0.45f), color);
        }

        /// <summary>발사 순간. 꼬리를 비우고 새로 그리기 시작한다. <c>Bullet.Shoot</c> 이 위치를 잡은 뒤에 부른다.</summary>
        public void OnShoot()
        {
            if (!active || trail == null)
                return;

            trail.Clear();
            sparks.Clear();
            SetEmitting(true);
        }

        private void OnDisable()
        {
            SetEmitting(false);
        }

        private void SetEmitting(bool on)
        {
            if (trail != null)
            {
                trail.emitting = on;
                if (!on)
                    trail.Clear();
            }

            if (sparks != null)
            {
                if (on)
                    sparks.Play(true);
                else
                    sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private static Material softTrailMaterial;

        /// <summary>
        /// 꼬리 재질. 탄환 재질(Sprites-Default)을 복사해 <b>폭 방향 가장자리가 흐려지는 띠 그림</b>을 입힌다 —
        /// 그림 없이 그리면 꼬리 가장자리와 끝이 칼로 자른 듯 각져 보였다(2026-12-01 사용자 지적).
        /// 색은 꼬리의 정점 색(startColor/endColor)이 곱해지므로 다이스마다 재질을 따로 만들 필요가 없다.
        /// </summary>
        private static Material SoftTrailMaterial(Material source)
        {
            if (softTrailMaterial != null)
                return softTrailMaterial;

            if (source == null)
                return null;

            const int length = 32;
            const int width = 32;
            var texture = new Texture2D(length, width, TextureFormat.RGBA32, false);
            texture.name = "SoftTrail";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[length * width];
            for (int y = 0; y < width; y++)
            {
                // 폭 방향: 가운데 진하고 양 가장자리로 부드럽게 사라진다.
                float v = Mathf.Abs((y + 0.5f) / width * 2f - 1f);
                float edge = 1f - v * v * (3f - 2f * v);
                for (int x = 0; x < length; x++)
                {
                    // 길이 방향(0 = 머리): 머리 바로 뒤를 살짝 흐려 탄환과 꼬리의 이음매가 안 보이게 한다.
                    float u = (x + 0.5f) / length;
                    float head = Mathf.Clamp01(u / 0.12f);
                    pixels[y * length + x] = new Color32(255, 255, 255, (byte)(edge * head * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);

            softTrailMaterial = new Material(source) { name = "SoftTrail" };
            softTrailMaterial.mainTexture = texture;
            return softTrailMaterial;
        }

        private void EnsureBuilt(SpriteRenderer body)
        {
            if (trail != null)
                return;

            Material material = body != null ? body.sharedMaterial : null;
            int sortingLayer = body != null ? body.sortingLayerID : 0;
            int order = body != null ? body.sortingOrder : 0;

            trail = gameObject.AddComponent<TrailRenderer>();
            trail.time = TrailTime;
            trail.minVertexDistance = 0.015f;
            // 머리에서 굵고 꼬리로 갈수록 부드럽게 가늘어진다(직선으로 줄면 끝이 송곳처럼 각져 보인다).
            trail.widthCurve = new AnimationCurve(
                new Keyframe(0f, TrailStartWidth * 0.85f, 0f, 0f),
                new Keyframe(0.15f, TrailStartWidth, 0f, 0f),
                new Keyframe(1f, 0f, -0.6f, 0f));
            trail.sharedMaterial = SoftTrailMaterial(material);
            trail.textureMode = LineTextureMode.Stretch;
            trail.sortingLayerID = sortingLayer;
            trail.sortingOrder = order - 1;
            trail.numCapVertices = 8;
            trail.numCornerVertices = 6;
            trail.emitting = false;

            var sparkObject = new GameObject("Sparks");
            sparkObject.layer = gameObject.layer;
            sparkObject.transform.SetParent(transform, false);
            sparks = sparkObject.AddComponent<ParticleSystem>();
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = sparks.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(SparkLifetime * 0.6f, SparkLifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.13f, 0.24f); // 가장자리가 흐려 사각보다 작아 보여서 키웠다.
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 40;
            main.gravityModifier = 0f;

            ParticleSystem.EmissionModule emission = sparks.emission;
            emission.rateOverTime = 0f;
            emission.rateOverDistance = SparkPerUnit;

            ParticleSystem.ShapeModule shape = sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.06f;

            // 연기처럼 조금 부풀었다가 옅어지며 사라진다.
            ParticleSystem.SizeOverLifetimeModule size = sparks.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.5f, 1.15f), new Keyframe(1f, 0.6f)));

            ParticleSystem.ColorOverLifetimeModule fade = sparks.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            // 둥근 뭉게 그림. 스프라이트 모드라 재질(Sprites-Default)은 그대로 두고 그림만 입자마다 바뀐다.
            ParticleSystem.TextureSheetAnimationModule sheet = sparks.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Sprites;
            sheet.AddSprite(OJ.Dice.SoftPuffSprite.Get());

            var renderer = sparkObject.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingLayerID = sortingLayer;
            renderer.sortingOrder = order + 1;
        }
    }
}
