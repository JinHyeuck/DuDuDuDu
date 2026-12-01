using UnityEngine;
using UnityEngine.UI;

namespace OJ.SceneFlow
{
    /// <summary>
    /// 인트로 숲속의 빨간 눈들을 제각각 깜빡이게 한다. 시안 주석 "껐다켰다 하면 됨" 그대로 —
    /// 그림을 바꾸지 않고 켰다 끈다.
    ///
    /// 눈마다 따로 시계를 돌려 한꺼번에 깜빡이지 않게 한다. 대부분은 짧게 감았다 뜨고,
    /// 가끔은 한동안 사라졌다가 다시 나타난다(숲속에서 무언가 움직이는 느낌).
    /// 로딩 중 장식이라 실제 시간으로 돈다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class IntroEyeBlink : MonoBehaviour
    {
        [SerializeField] private Graphic[] eyes = new Graphic[0];
        [SerializeField] private Vector2 openSeconds = new Vector2(1.2f, 4f);
        [SerializeField] private Vector2 blinkSeconds = new Vector2(0.1f, 0.22f);
        [SerializeField] private Vector2 hideSeconds = new Vector2(0.8f, 2f);
        [SerializeField, Range(0f, 1f)] private float hideChance = 0.2f;

        private float[] nextToggle = new float[0];
        private bool scheduled;

        private void OnEnable()
        {
            if (eyes == null)
                eyes = new Graphic[0];

            foreach (Graphic eye in eyes)
            {
                if (eye != null)
                    eye.enabled = true;
            }

            // 시계는 첫 Update 에서 잡는다. 첫 씬의 OnEnable 에서는 unscaledTime 이 아직 0 인데
            // 첫 Update 에선 로딩 시간만큼 앞서 있어, 여기서 잡으면 눈이 전부 첫 프레임에 한꺼번에 꺼진다.
            scheduled = false;
        }

        private void Schedule(float now)
        {
            nextToggle = new float[eyes.Length];
            for (int i = 0; i < eyes.Length; i++)
            {
                // 처음 깜빡임을 흩어 놓는다. 다 같이 시작하면 첫 깜빡임이 한 박자로 겹친다.
                nextToggle[i] = now + Random.Range(0.2f, openSeconds.y);
            }

            scheduled = true;
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            if (!scheduled)
            {
                Schedule(now);
                return;
            }

            for (int i = 0; i < nextToggle.Length; i++)
            {
                Graphic eye = eyes[i];
                if (eye == null || now < nextToggle[i])
                    continue;

                if (eye.enabled)
                {
                    eye.enabled = false;
                    Vector2 off = Random.value < hideChance ? hideSeconds : blinkSeconds;
                    nextToggle[i] = now + Random.Range(off.x, off.y);
                }
                else
                {
                    eye.enabled = true;
                    nextToggle[i] = now + Random.Range(openSeconds.x, openSeconds.y);
                }
            }
        }

        /// <summary>에디터 굽기 전용. 씬에 저장될 눈 목록을 넣는다.</summary>
        public void BakeSetup(Graphic[] bakedEyes)
        {
            eyes = bakedEyes;
        }
    }
}
