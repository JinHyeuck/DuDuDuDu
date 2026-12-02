#if UNITY_EDITOR || DEV_DEFINE
using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OJ.Dev
{
    /// <summary>
    /// 개발용 프레임 표시. 화면 구석에 FPS · 프레임 시간 · 느린 프레임 수 · GC 를 띄운다.
    ///
    /// <b>왜 만들었나.</b> "기기에서만 프레임이 떨어진다" 는 PC 에디터로 재현이 안 된다
    /// (에디터는 폰보다 5~15배 빠르다). 프로파일러를 물리기 전에, 어느 화면의 어느 순간부터
    /// 떨어지는지부터 눈으로 봐야 한다.
    ///
    /// <b>평균만 보여주지 않는다.</b> 한 프레임이 120ms 걸려도 평균 FPS 는 거의 안 움직인다.
    /// 그래서 이번 창의 최대 프레임 시간, 50ms·100ms 를 넘긴 횟수, 장면에서 가장 느렸던 프레임을
    /// 같이 보인다. GC 가 몇 번 돌았는지도 같이 보이는데 — "끊김" 의 흔한 범인이 GC 라서,
    /// 느린 프레임과 GC 가 같이 오르면 할당부터 의심하면 된다.
    ///
    /// <b>100ms 를 넘긴 프레임은 로그로도 남긴다</b> (<c>[Dev][Frame]</c>). 화면을 계속 볼 수 없으니
    /// 끝난 뒤 logcat 에서 장면·시점을 건질 수 있어야 한다.
    ///
    /// <b>측정이 측정 대상을 흔들지 않게.</b> 글자는 0.5초에 한 번만 바꾸고(<c>SetText</c> 숫자 인자는
    /// 할당이 없다), 꺼 두면 프레임 수집도 멈춘다. 시간은 <c>Time.unscaledDeltaTime</c> 이 아니라
    /// 실시간 시계의 차이로 잰다 — 시간 정지(튜토리얼)와 델타 상한에 영향받지 않는다.
    ///
    /// 장면이 바뀐 직후와 앱이 백그라운드에서 돌아온 직후 두 프레임은 센다 말고 버린다 —
    /// 로딩과 복귀는 프레임이 아니라 이벤트라서 통계를 오염시킨다.
    ///
    /// 조작: 치트창 '모드' 탭, 또는 F12(에디터). 표시 상자를 누르면 위/아래로 옮겨 간다 —
    /// 전투 상단 HUD 를 가리면 아래로 내린다.
    /// </summary>
    internal sealed class DevFpsOverlay : MonoBehaviour, IPointerClickHandler
    {
        private const string PrefsKeyVisible = "OJ.Dev.FpsOverlay";
        private const string PrefsKeyBottom = "OJ.Dev.FpsOverlay.Bottom";

        private const float WindowSeconds = 0.5f;
        private const float SlowFrameMs = 50f;
        private const float HitchMs = 100f;
        private const int SkipFramesAfterEvent = 2;

        private static readonly Vector2 PanelSize = new Vector2(520f, 164f);
        private static readonly Color PanelColor = new Color(0f, 0f, 0f, 0.82f);
        private static readonly Color GoodColor = new Color(0.45f, 0.95f, 0.5f, 1f);
        private static readonly Color WarnColor = new Color(1f, 0.85f, 0.3f, 1f);
        private static readonly Color BadColor = new Color(1f, 0.4f, 0.4f, 1f);

        private static DevFpsOverlay instance;

        private Canvas canvas;
        private RectTransform panel;
        private TMP_Text statsText;
        private TMP_Text infoText;

        private bool visible;
        private bool atBottom;

        private double lastTime;
        private int lastGc;
        private int skipFrames;

        private int windowFrames;
        private float windowSeconds;
        private float windowMaxMs;
        private int windowGc;

        private int slowCount;
        private int hitchCount;
        private float worstMs;

        private int colorState = -1;
        private string sceneName = string.Empty;
        private string infoScene;
        private int infoTarget = int.MinValue;
        private int infoVsync = int.MinValue;

        /// <summary>
        /// 켜져 있나. 기본값은 <b>기기 빌드에서 켬, 에디터에서 끔</b> — 기기에서 쓰려고 만든 도구라
        /// 켜는 것을 잊으면 의미가 없고, 에디터는 스크린샷에 끼어드는 쪽이 더 번거롭다.
        /// </summary>
        internal static bool Visible
        {
            get => instance != null ? instance.visible : DefaultVisible();
            set
            {
                PlayerPrefs.SetInt(PrefsKeyVisible, value ? 1 : 0);
                PlayerPrefs.Save();

                if (instance != null)
                    instance.SetVisible(value);
            }
        }

        /// <summary>"제한 안함" 으로 쓰는 목표 값. 모바일은 -1 이 "기본(30)" 이라 큰 수를 직접 걸어야 풀린다.</summary>
        internal const int UnlimitedTarget = 1000;

        /// <summary>
        /// 프레임 상한을 건다. <b>vsync 도 같이 끈다</b> — <c>vSyncCount</c> 가 0 이 아니면
        /// <c>targetFrameRate</c> 는 무시되어 버튼을 눌러도 아무 일이 없다.
        /// 저장하지 않는다 — 앱을 다시 켜면 게임 원래 값으로 돌아와야 "원래는 어땠나" 를 잴 수 있다.
        /// </summary>
        internal static void SetFrameCap(int target)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = target;
        }

        /// <summary>장면 단위 통계(느린 프레임 수 · 최악 프레임)를 비운다.</summary>
        internal static void ResetStats()
        {
            if (instance != null)
                instance.ClearStats();
        }

        private static bool DefaultVisible()
        {
            return PlayerPrefs.HasKey(PrefsKeyVisible)
                ? PlayerPrefs.GetInt(PrefsKeyVisible) == 1
                : !Application.isEditor;
        }

        // ── 설치 ───────────────────────────────────────────────────────

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (instance != null)
                return;

            var go = new GameObject(nameof(DevFpsOverlay));
            DontDestroyOnLoad(go);
            instance = go.AddComponent<DevFpsOverlay>();
        }

        private void Awake()
        {
            // 치트창(ListSortingOrder - 3) 보다 아래다. 치트를 열면 이 표시가 창을 가리면 안 된다.
            canvas = DevCheatUI.CreateCanvas("DevFpsCanvas", DevCheatDropdown.ListSortingOrder - 10);
            canvas.transform.SetParent(transform, false);

            Image background = DevCheatUI.CreateImage("Panel", canvas.transform, PanelColor);
            background.raycastTarget = true;
            panel = background.rectTransform;
            panel.sizeDelta = PanelSize;

            statsText = DevCheatUI.CreateLabel("Stats", panel, string.Empty, 26f, GoodColor);
            statsText.textWrappingMode = TextWrappingModes.NoWrap;
            statsText.rectTransform.anchorMin = new Vector2(0f, 0.34f);
            statsText.rectTransform.anchorMax = Vector2.one;
            statsText.rectTransform.offsetMin = new Vector2(12f, 0f);
            statsText.rectTransform.offsetMax = new Vector2(-12f, -6f);

            infoText = DevCheatUI.CreateLabel("Info", panel, string.Empty, 22f, DevCheatUI.MutedColor);
            infoText.textWrappingMode = TextWrappingModes.NoWrap;
            infoText.rectTransform.anchorMin = Vector2.zero;
            infoText.rectTransform.anchorMax = new Vector2(1f, 0.34f);
            infoText.rectTransform.offsetMin = new Vector2(12f, 6f);
            infoText.rectTransform.offsetMax = new Vector2(-12f, 0f);

            sceneName = SceneManager.GetActiveScene().name;
            atBottom = PlayerPrefs.GetInt(PrefsKeyBottom, 0) == 1;
            ApplyPosition();

            SceneManager.sceneLoaded += OnSceneLoaded;
            SetVisible(DefaultVisible());
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;

            if (instance == this)
                instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // Scene.name 은 부를 때마다 문자열을 만든다. 갈릴 때 한 번만 읽어 둔다.
            if (mode == LoadSceneMode.Single)
                sceneName = scene.name;

            skipFrames = SkipFramesAfterEvent;
            ClearStats();
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused)
                skipFrames = SkipFramesAfterEvent;
        }

        // ── 표시 · 위치 ────────────────────────────────────────────────

        private void SetVisible(bool value)
        {
            visible = value;
            canvas.enabled = value;

            if (value)
            {
                lastTime = Time.realtimeSinceStartupAsDouble;
                lastGc = GC.CollectionCount(0);
                skipFrames = SkipFramesAfterEvent;
                colorState = -1;
                infoScene = null;
                ClearStats();
            }
        }

        /// <summary>
        /// 안전 영역의 위/아래 왼쪽 모서리에 붙인다. 노치 뒤로 들어가면 첫 줄이 안 보인다.
        /// </summary>
        private void ApplyPosition()
        {
            Rect safe = Screen.safeArea;
            float x = Screen.width > 0 ? safe.xMin / Screen.width : 0f;
            float y = Screen.height > 0 ? (atBottom ? safe.yMin : safe.yMax) / Screen.height : (atBottom ? 0f : 1f);

            panel.anchorMin = new Vector2(x, y);
            panel.anchorMax = new Vector2(x, y);
            panel.pivot = new Vector2(0f, atBottom ? 0f : 1f);
            panel.anchoredPosition = new Vector2(8f, atBottom ? 8f : -8f);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            atBottom = !atBottom;
            PlayerPrefs.SetInt(PrefsKeyBottom, atBottom ? 1 : 0);
            PlayerPrefs.Save();
            ApplyPosition();
        }

        // ── 측정 ───────────────────────────────────────────────────────

        private void ClearStats()
        {
            slowCount = 0;
            hitchCount = 0;
            worstMs = 0f;
            windowFrames = 0;
            windowSeconds = 0f;
            windowMaxMs = 0f;
            windowGc = 0;
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F12))
                Visible = !visible;

            if (!visible)
                return;

            double now = Time.realtimeSinceStartupAsDouble;
            float dt = (float)(now - lastTime);
            lastTime = now;

            int gc = GC.CollectionCount(0);
            int gcDelta = gc - lastGc;
            lastGc = gc;

            if (skipFrames > 0)
            {
                skipFrames--;
                return;
            }

            float ms = dt * 1000f;
            windowFrames++;
            windowSeconds += dt;
            windowGc += gcDelta;

            if (ms > windowMaxMs)
                windowMaxMs = ms;
            if (ms > worstMs)
                worstMs = ms;
            if (ms >= SlowFrameMs)
                slowCount++;

            if (ms >= HitchMs)
            {
                hitchCount++;
                Debug.LogWarning(
                    $"[Dev][Frame] {ms:0}ms 한 프레임 | 장면 {sceneName} | " +
                    $"GC {(gcDelta > 0 ? "있음" : "없음")} | frame {Time.frameCount} | timeScale {Time.timeScale:0.##}");
            }

            if (windowSeconds >= WindowSeconds)
                Publish();
        }

        private void Publish()
        {
            float fps = windowFrames / windowSeconds;
            float avgMs = windowSeconds / windowFrames * 1000f;
            float memoryMb = GC.GetTotalMemory(false) / 1048576f;

            statsText.SetText(
                "{0:1} fps  {1:1} ms  max {2:0}\n>50ms {3:0}   >100ms {4:0}   worst {5:0}\nGC +{6:0}   heap {7:1} MB",
                fps, avgMs, windowMaxMs, slowCount, hitchCount, worstMs, windowGc, memoryMb);

            SetColor(fps);
            RefreshInfo();

            windowFrames = 0;
            windowSeconds = 0f;
            windowMaxMs = 0f;
            windowGc = 0;
        }

        /// <summary>
        /// 목표 대비 몇 %인가로 색을 가른다. 목표는 <c>targetFrameRate</c>, 없으면 화면 주사율이다 —
        /// 30fps 로 고정된 기기에서 30 이 나오면 초록이어야 한다(60 기준이면 늘 빨강이다).
        /// </summary>
        private void SetColor(float fps)
        {
            int target = Application.targetFrameRate;
            if (target <= 0 || target >= UnlimitedTarget)
                target = Mathf.Max(30, Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value));

            float ratio = fps / target;
            int state = ratio >= 0.9f ? 0 : ratio >= 0.6f ? 1 : 2;
            if (state == colorState)
                return;

            colorState = state;
            statsText.color = state == 0 ? GoodColor : state == 1 ? WarnColor : BadColor;
        }

        /// <summary>
        /// 장면 · 목표 FPS · vsync · 해상도 · 품질. 값이 바뀔 때만 문자열을 다시 만든다 —
        /// 해상도와 품질 단계는 "기기에서만 느리다" 의 단골 원인이라 같이 적어 둔다.
        /// </summary>
        private void RefreshInfo()
        {
            string scene = sceneName;
            int target = Application.targetFrameRate;
            int vsync = QualitySettings.vSyncCount;

            if (scene == infoScene && target == infoTarget && vsync == infoVsync)
                return;

            infoScene = scene;
            infoTarget = target;
            infoVsync = vsync;

            infoText.SetText(
                scene + "   target " + target + "   vsync " + vsync + "   " +
                Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value) + "Hz\n" +
                Screen.width + "x" + Screen.height + "   Q" + QualitySettings.GetQualityLevel() +
                "   (tap: move)");
        }
    }
}
#endif
