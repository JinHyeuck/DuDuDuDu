using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace OJ.Point
{
    /// <summary>
    /// 랜덤 카피 표지(<see cref="DiceCopyRewards.IsRandom"/>)의 아이콘을 <b>0.7초마다 후보 다이스 중 하나로 바꿔 끼운다</b>.
    /// 그림 한 장으로는 "랜덤한 다이스가 나온다"를 말할 수 없어서다(2026-12-01 사용자 요청, 핀볼 카피 핀).
    ///
    /// <see cref="Attach"/> 로 붙이고, 같은 이미지에 랜덤이 아닌 재화를 다시 그리면 알아서 멈춘다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RandomDiceIconCycle : MonoBehaviour
    {
        public const float Interval = 0.7f;

        private Image image;
        private readonly List<Sprite> sprites = new List<Sprite>();
        private int index;
        private float next;

        /// <summary>
        /// <paramref name="image"/> 에 그 재화 아이콘을 그린다. 랜덤 카피 표지면 후보 다이스를 돌려 보이고,
        /// 아니면 붙어 있던 순환을 멈춘다. 아이콘이 없으면 false.
        /// </summary>
        public static bool Attach(Image image, PointType pointType)
        {
            return Attach(image, new[] { pointType });
        }

        /// <summary>
        /// 여러 보상 중 하나가 나오는 자리(핀볼 카피 핀: 레어·킹 카피 또는 기본 카피)용. 랜덤 표지들의 후보를 모두 모아 돌린다.
        /// 랜덤 표지가 하나도 없으면 첫 재화의 아이콘을 그대로 그린다.
        /// </summary>
        public static bool Attach(Image image, IReadOnlyList<PointType> pointTypes)
        {
            if (image == null || pointTypes == null || pointTypes.Count == 0)
                return false;

            var cycle = image.GetComponent<RandomDiceIconCycle>();
            var pool = new List<Sprite>();
            for (int i = 0; i < pointTypes.Count; i++)
            {
                if (!DiceCopyRewards.IsRandom(pointTypes[i]))
                    continue;

                foreach (PointType candidate in DiceCopyRewards.Candidates(pointTypes[i]))
                {
                    Sprite sprite = PointRewardUtility.GetPointIcon(candidate);
                    if (sprite != null && !pool.Contains(sprite))
                        pool.Add(sprite);
                }
            }

            if (pool.Count == 0)
            {
                if (cycle != null)
                    cycle.enabled = false;

                Sprite icon = PointRewardUtility.GetPointIcon(pointTypes[0]);
                image.sprite = icon;
                return icon != null;
            }

            if (cycle == null)
                cycle = image.gameObject.AddComponent<RandomDiceIconCycle>();

            cycle.image = image;
            cycle.sprites.Clear();
            cycle.sprites.AddRange(pool);
            cycle.enabled = true;
            cycle.index = Random.Range(0, cycle.sprites.Count);
            cycle.Show();
            return true;
        }

        private void OnEnable()
        {
            next = Time.unscaledTime + Interval;
        }

        private void Update()
        {
            if (sprites.Count < 2 || Time.unscaledTime < next)
                return;

            next = Time.unscaledTime + Interval;

            // 같은 그림이 두 번 이어 나오면 멈춘 것처럼 보인다 — 늘 다른 것으로.
            int step = Random.Range(1, sprites.Count);
            index = (index + step) % sprites.Count;
            Show();
        }

        private void Show()
        {
            if (image != null && sprites.Count > 0)
                image.sprite = sprites[index];
        }
    }
}
