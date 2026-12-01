using UnityEngine;
using OJ.Dice;

namespace OJ.Hunting
{
    /// <summary>
    /// 레어·킹 다이스 탄환의 꼬리(트레일)와 불꽃 파티클. 기본 다이스 탄환에는 켜지지 않는다.
    ///
    /// 레어·킹이 기본 다이스와 <b>같은 탄환 스프라이트</b>를 쏴서 특별해 보이지 않았다(2026-11-30 사용자 요청).
    /// 그림을 새로 만들지 않고, 다이스 색으로 꼬리와 흩날리는 사각 불꽃만 붙인다 — 픽셀 아트라 사각 입자가 어울린다.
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
        private const float TrailStartWidth = 0.2f;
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

        private void EnsureBuilt(SpriteRenderer body)
        {
            if (trail != null)
                return;

            Material material = body != null ? body.sharedMaterial : null;
            int sortingLayer = body != null ? body.sortingLayerID : 0;
            int order = body != null ? body.sortingOrder : 0;

            trail = gameObject.AddComponent<TrailRenderer>();
            trail.time = TrailTime;
            trail.minVertexDistance = 0.03f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, TrailStartWidth), new Keyframe(1f, 0f));
            trail.sharedMaterial = material;
            trail.sortingLayerID = sortingLayer;
            trail.sortingOrder = order - 1;
            trail.numCapVertices = 2;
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
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.13f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 40;
            main.gravityModifier = 0f;

            ParticleSystem.EmissionModule emission = sparks.emission;
            emission.rateOverTime = 0f;
            emission.rateOverDistance = SparkPerUnit;

            ParticleSystem.ShapeModule shape = sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.06f;

            // 사라지면서 작아진다.
            ParticleSystem.SizeOverLifetimeModule size = sparks.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));

            var renderer = sparkObject.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingLayerID = sortingLayer;
            renderer.sortingOrder = order + 1;
        }
    }
}
