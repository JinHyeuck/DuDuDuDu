using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using OJ.ContentUnlock;
using OJ.Core;
using OJ.Point;
using OJ.Synergy;
using OJ.UI;

namespace OJ.Hunting
{
    /// <summary>결과창 한 칸이 날아갈 몫. 출발은 화면 픽셀이다.</summary>
    public struct RewardFlight
    {
        public Vector2 FromScreen;
        public Sprite Icon;
        public RewardHome Home;
        public int Amount;
    }

    /// <summary>
    /// 받은 것을 <b>그것을 쓰는 곳</b>으로 날려 보낸다 — 골드는 상단 골드 칸으로, 다이스 카피는 다이스 탭으로.
    ///
    /// <b>목적지가 지금 화면에서 안 보이면</b>(팝업에 덮였거나, 꺼져 있거나, 화면 밖) 그 입구를 본뜬 그림을 연출 캔버스 위에
    /// 잠깐 세우고 그리로 날린다. 다 들어가면 입구가 튕기고 접혀 사라진다 — "이 화면 뒤의 그 입구로 들어갔다"가 읽힌다.
    /// 본뜬 그림은 진짜 입구를 복제해 스크립트를 떼어 낸 것이라 생김새가 똑같고, 눌리지 않는다.
    ///
    /// 값은 이미 지급된 뒤다. 이 연출은 보기만 한다(<see cref="UIRewardFly"/> 와 같은 약속).
    /// </summary>
    public static class RewardHomeFly
    {
        /// <summary>칸마다 출발을 이만큼 늦춘다. 한꺼번에 터지면 어느 칸이 어디로 갔는지 안 읽힌다.</summary>
        private const float CellStagger = 0.07f;

        /// <summary>결과창 칸 아이콘이 꽤 크다. 날아가는 아이콘도 그만큼 키워 출발이 끊겨 보이지 않게 한다.</summary>
        private const float FlightIconScale = 1.4f;

        private static readonly List<RaycastResult> Hits = new List<RaycastResult>();

        public static void Play(IReadOnlyList<RewardFlight> flights)
        {
            if (flights == null || flights.Count == 0)
                return;

            // 목적지는 한 번만 찾는다. 다이스 카피 다섯 종이 각자 입구를 세우면 다섯 개가 겹친다.
            var destinations = new Dictionary<RewardHome, RectTransform>();
            int order = 0;

            for (int i = 0; i < flights.Count; i++)
            {
                RewardFlight flight = flights[i];
                if (flight.Home == RewardHome.None || flight.Icon == null || flight.Amount <= 0)
                    continue;

                if (!destinations.TryGetValue(flight.Home, out RectTransform destination))
                {
                    destination = ResolveDestination(flight.Home);
                    destinations[flight.Home] = destination;
                }

                if (destination == null)
                    continue;

                // 대신 세운 입구는 날던 것이 다 들어갈 때까지 붙들어 둔다.
                RewardHomeProxy proxy = destination.GetComponentInParent<RewardHomeProxy>();
                proxy?.Hold();

                int left = flight.Amount;
                UIRewardFly.Fly(flight.FromScreen, flight.Icon, destination, flight.Amount,
                    onArrive: share =>
                    {
                        left -= share;
                        if (left <= 0 && proxy != null)
                            proxy.Release();
                    },
                    iconScale: FlightIconScale,
                    delay: order * CellStagger);

                order++;
            }
        }

        /// <summary>
        /// 날아갈 사각형. 진짜 입구가 보이면 그것, 가려졌으면 대신 세운 입구, 로비가 아니어서 입구가 없으면 null(날리지 않는다).
        /// </summary>
        private static RectTransform ResolveDestination(RewardHome home)
        {
            if (!TryLocate(home, out RectTransform root, out RectTransform inner))
                return null;

            if (!IsCovered(root))
                return inner;

            return RewardHomeProxy.Show(home, root, inner);
        }

        /// <summary>
        /// 목적지 입구를 찾는다. <paramref name="root"/> 는 입구 전체(가림 판정과 복제에 쓴다),
        /// <paramref name="inner"/> 는 그 안에서 실제로 아이콘이 닿을 곳(HUD 칸이면 재화 아이콘)이다.
        /// </summary>
        private static bool TryLocate(RewardHome home, out RectTransform root, out RectTransform inner)
        {
            root = null;
            inner = null;

            if (RewardHomeRules.TryGetHudPoint(home, out PointType pointType))
            {
                UIPointItem item = FindHudItem(pointType);
                if (item == null)
                    return false;

                root = item.transform as RectTransform;
                inner = item.Icon != null ? item.Icon.rectTransform : root;
                return root != null;
            }

            if (home == RewardHome.Synergy)
            {
                UISynergyEntryButton entry = Object.FindFirstObjectByType<UISynergyEntryButton>(FindObjectsInactive.Include);
                root = entry != null ? entry.transform as RectTransform : null;
                inner = root;
                return root != null;
            }

            LobbyContentGate gate = LobbyContentGate.Current;
            if (gate == null || !TryGetContent(home, out ContentId id))
                return false;

            root = gate.TargetOf(id);
            inner = root;
            return root != null;
        }

        private static bool TryGetContent(RewardHome home, out ContentId id)
        {
            switch (home)
            {
                case RewardHome.Dice: id = ContentId.Dice; return true;
                case RewardHome.Equipment: id = ContentId.Equipment; return true;
                case RewardHome.Relic: id = ContentId.Relic; return true;
                case RewardHome.Pinball: id = ContentId.Pinball; return true;
                case RewardHome.EventMinigame: id = ContentId.EventMinigame; return true;
                default: id = default; return false;
            }
        }

        /// <summary>그 재화의 HUD 칸. 켜져 있는 것을 먼저 고른다.</summary>
        private static UIPointItem FindHudItem(PointType pointType)
        {
            UIPointItem fallback = null;
            UIPointItem[] items = Object.FindObjectsByType<UIPointItem>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            for (int i = 0; i < items.Length; i++)
            {
                UIPointItem item = items[i];
                if (item == null || item.pointType != pointType)
                    continue;

                if (item.gameObject.activeInHierarchy)
                    return item;

                if (fallback == null)
                    fallback = item;
            }

            return fallback;
        }

        /// <summary>
        /// 지금 화면에서 그 입구가 안 보이는가.
        ///
        /// <b>레이캐스트로 본다.</b> 입구 한가운데를 쏴서 맨 위에 맞은 것이 입구 자신이 아니면 무언가 덮고 있다.
        /// 어느 팝업이 덮었는지·어느 탭 페이지가 덮었는지를 따로 알 필요가 없다 — 덮은 것이 무엇이든 같은 답이 나온다.
        ///
        /// 입구에 광선을 받는 그림이 하나도 없으면(그림만 있는 칸) 자기 자신이 맞을 수 없다. 그때는
        /// <b>더 높은 캔버스(팝업)</b>에 맞았을 때만 가려진 것으로 본다.
        /// </summary>
        private static bool IsCovered(RectTransform root)
        {
            if (!root.gameObject.activeInHierarchy)
                return true;

            Vector2 point = UIRewardFly.ScreenPointOf(root);
            if (point.x < 0f || point.y < 0f || point.x > Screen.width || point.y > Screen.height)
                return true;

            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
                return false;

            Hits.Clear();
            eventSystem.RaycastAll(new PointerEventData(eventSystem) { position = point }, Hits);

            bool catchesRays = HasRaycastGraphic(root);
            Canvas rootCanvas = RootCanvasOf(root);

            for (int i = 0; i < Hits.Count; i++)
            {
                GameObject hit = Hits[i].gameObject;
                if (hit == null)
                    continue;

                if (hit.transform.IsChildOf(root))
                    return false;

                if (catchesRays)
                    return true;

                Canvas hitCanvas = RootCanvasOf(hit.transform);
                return hitCanvas != null && rootCanvas != null && hitCanvas != rootCanvas
                       && hitCanvas.sortingOrder > rootCanvas.sortingOrder;
            }

            return false;
        }

        private static bool HasRaycastGraphic(RectTransform root)
        {
            Graphic[] graphics = root.GetComponentsInChildren<Graphic>(false);
            for (int i = 0; i < graphics.Length; i++)
            {
                if (graphics[i].raycastTarget && graphics[i].enabled)
                    return true;
            }

            return false;
        }

        private static Canvas RootCanvasOf(Transform transform)
        {
            Canvas canvas = transform.GetComponentInParent<Canvas>();
            return canvas != null ? canvas.rootCanvas : null;
        }
    }

    /// <summary>
    /// 가려진 입구 대신 연출 캔버스 위에 잠깐 세우는 그림. 진짜 입구를 복제하고 스크립트·광선 받기를 떼어 낸 것이다.
    /// 튀어나와 → 날아온 것을 받고(받을 때마다 <see cref="UIRewardFly"/> 가 튕긴다) → 잠깐 머물다 접혀 사라진다.
    /// </summary>
    internal sealed class RewardHomeProxy : MonoBehaviour
    {
        private const float PopInTime = 0.24f;
        private const float PopOutTime = 0.18f;

        /// <summary>마지막 아이콘이 닿은 뒤 머무는 시간. 튕김(0.22초)보다 길어야 튕긴 크기로 접히지 않는다.</summary>
        private const float LingerTime = 0.45f;

        /// <summary>어떤 이유로든 놓아 주지 않으면 이 시간 뒤에 스스로 접힌다. 화면에 영영 남는 것을 막는 안전핀이다.</summary>
        private const float MaxLifetime = 6f;

        /// <summary>화면 가장자리에서 이만큼(화면 픽셀 비율) 안쪽에 세운다. 화면 밖 입구도 보이게.</summary>
        private const float EdgeMargin = 0.08f;

        private static readonly Dictionary<RewardHome, RewardHomeProxy> Live = new Dictionary<RewardHome, RewardHomeProxy>();

        private RewardHome home;
        private Vector3 baseScale;
        private int pending;

        /// <summary>그 목적지의 대신 입구를 세우고(이미 있으면 그것을) 아이콘이 닿을 곳을 돌려준다.</summary>
        public static RectTransform Show(RewardHome home, RectTransform source, RectTransform sourceInner)
        {
            if (Live.TryGetValue(home, out RewardHomeProxy live) && live != null)
                return live.CounterpartRect(source, sourceInner);

            RectTransform clone = CloneVisual(source);
            if (clone == null)
                return null;

            RewardHomeProxy proxy = clone.gameObject.AddComponent<RewardHomeProxy>();
            proxy.home = home;
            proxy.baseScale = clone.localScale;
            Live[home] = proxy;

            proxy.RunAsync().Forget();
            return proxy.CounterpartRect(source, sourceInner);
        }

        public void Hold()
        {
            pending++;
        }

        public void Release()
        {
            pending = Mathf.Max(0, pending - 1);
        }

        /// <summary>원본 입구 안의 <paramref name="sourceInner"/> 와 같은 자리의 복제본 자식. 못 찾으면 복제본 전체.</summary>
        private RectTransform CounterpartRect(RectTransform source, RectTransform sourceInner)
        {
            var self = (RectTransform)transform;
            if (sourceInner == null || sourceInner == source)
                return self;

            var path = new List<int>();
            for (Transform t = sourceInner; t != source; t = t.parent)
            {
                if (t == null)
                    return self;

                path.Add(t.GetSiblingIndex());
            }

            Transform cursor = transform;
            for (int i = path.Count - 1; i >= 0; i--)
            {
                if (path[i] >= cursor.childCount)
                    return self;

                cursor = cursor.GetChild(path[i]);
            }

            return cursor as RectTransform ?? self;
        }

        private async UniTaskVoid RunAsync()
        {
            Transform self = transform;
            self.localScale = Vector3.zero;

            float elapsed = 0f;
            while (elapsed < PopInTime)
            {
                await UniTask.Yield(PlayerLoopTiming.Update);
                if (this == null)
                    return;

                elapsed += Time.unscaledDeltaTime;
                self.localScale = baseScale * UIEase.OutBack(Mathf.Clamp01(elapsed / PopInTime));
            }

            self.localScale = baseScale;

            float life = elapsed;
            float idle = 0f;
            while (life < MaxLifetime)
            {
                await UniTask.Yield(PlayerLoopTiming.Update);
                if (this == null)
                    return;

                float dt = Time.unscaledDeltaTime;
                life += dt;
                idle = pending > 0 ? 0f : idle + dt;

                if (idle >= LingerTime)
                    break;
            }

            // 접히는 동안 같은 목적지로 또 날아오면 새 입구를 세운다. 접히는 그림에 넣으면 안 보인다.
            if (Live.TryGetValue(home, out RewardHomeProxy current) && current == this)
                Live.Remove(home);

            Vector3 from = self.localScale;
            elapsed = 0f;
            while (elapsed < PopOutTime)
            {
                await UniTask.Yield(PlayerLoopTiming.Update);
                if (this == null)
                    return;

                elapsed += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(elapsed / PopOutTime);
                self.localScale = from * (1f - k * k);
            }

            Destroy(gameObject);
        }

        /// <summary>
        /// 입구를 복제해 연출 캔버스에 세운다. <b>꺼진 그릇 안에서 복제한다</b> — 켜진 채로 복제하면
        /// 입구 스크립트의 Awake·OnEnable 이 복제본에서 돌아(이벤트 구독·자동 팝업) 진짜 입구처럼 굴어 버린다.
        /// 그림을 그리는 것(Graphic·레이아웃·마스크·외곽선)만 남기고 나머지 스크립트는 떼어 낸 뒤에 켠다.
        /// </summary>
        private static RectTransform CloneVisual(RectTransform source)
        {
            RectTransform overlay = UIRewardFly.OverlayRoot;
            if (source == null || overlay == null)
                return null;

            Vector2 center = UIRewardFly.ScreenPointOf(source);
            float screenWidth = ScreenWidthOf(source);

            var holder = new GameObject("RewardHomeProxyHolder");
            holder.SetActive(false);

            GameObject copy = Instantiate(source.gameObject, holder.transform, false);
            copy.name = source.name + " (Proxy)";
            Strip(copy);

            var rect = (RectTransform)copy.transform;
            Vector2 size = source.rect.size;

            rect.SetParent(overlay, false);
            Destroy(holder);

            // 날아가는 아이콘보다 아래에 그린다. 아이콘이 입구 뒤로 숨으면 "들어갔다" 가 안 보인다.
            rect.SetAsFirstSibling();

            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.localRotation = Quaternion.identity;

            float overlayScale = Mathf.Max(0.0001f, UIRewardFly.OverlayScale);
            float scale = size.x > 1f && screenWidth > 1f ? screenWidth / (size.x * overlayScale) : 1f;
            rect.localScale = Vector3.one * scale;

            float marginX = Screen.width * EdgeMargin;
            float marginY = Screen.height * EdgeMargin * 0.6f;
            center.x = Mathf.Clamp(center.x, marginX, Screen.width - marginX);
            center.y = Mathf.Clamp(center.y, marginY, Screen.height - marginY);
            rect.position = center;

            copy.SetActive(true);
            return rect;
        }

        private static void Strip(GameObject copy)
        {
            // 뒤에서부터 뗀다. RequireComponent 로 묶인 스크립트는 대개 의존 대상보다 나중에 붙어 있다.
            MonoBehaviour[] behaviours = copy.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = behaviours.Length - 1; i >= 0; i--)
            {
                MonoBehaviour behaviour = behaviours[i];
                if (behaviour == null)
                    continue;

                if (behaviour is Graphic graphic)
                {
                    graphic.raycastTarget = false;
                    continue;
                }

                if (behaviour is BaseMeshEffect || behaviour is Mask || behaviour is RectMask2D ||
                    behaviour is LayoutGroup || behaviour is ContentSizeFitter || behaviour is LayoutElement ||
                    behaviour is AspectRatioFitter)
                    continue;

                DestroyImmediate(behaviour);
            }

            Animator[] animators = copy.GetComponentsInChildren<Animator>(true);
            for (int i = 0; i < animators.Length; i++)
                DestroyImmediate(animators[i]);

            // 안쪽 캔버스가 자기 정렬 순서를 들고 있으면 연출 캔버스 밖 순서로 그려져 팝업 뒤로 숨는다.
            Canvas[] canvases = copy.GetComponentsInChildren<Canvas>(true);
            for (int i = 0; i < canvases.Length; i++)
                canvases[i].overrideSorting = false;

            CanvasGroup[] groups = copy.GetComponentsInChildren<CanvasGroup>(true);
            for (int i = 0; i < groups.Length; i++)
            {
                groups[i].blocksRaycasts = false;
                groups[i].interactable = false;
            }
        }

        private static float ScreenWidthOf(RectTransform rect)
        {
            Canvas canvas = rect.GetComponentInParent<Canvas>(true);
            Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? (canvas.worldCamera != null ? canvas.worldCamera : Camera.main)
                : null;

            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            Vector2 left = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
            Vector2 right = RectTransformUtility.WorldToScreenPoint(camera, corners[3]);
            return Mathf.Abs(right.x - left.x);
        }
    }
}
