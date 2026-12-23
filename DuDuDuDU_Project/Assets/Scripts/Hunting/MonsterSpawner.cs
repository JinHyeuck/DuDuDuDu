using UnityEngine;
using System.Collections.Generic;
using VContainer;
using VContainer.Unity;
using OJ.Bounty;
using OJ.Core;
using OJ.DI;
using OJ.Stage;
using OJ.Tower;
using OJ.Utils;

namespace OJ.Hunting
{
    public class MonsterSpawner : MonoBehaviour
    {
        // 8.3b: 배틀 스코프가 채운다. 이 스포너는 BattleScene 에만 사는 매니저이고
        // 스코프 빌드는 씬의 모든 Start 앞이므로, Start 이후 코드에서는 null 이 될 수 없다.
        // 그래서 아래 호출부에 매니저 존재 여부를 묻는 null 검사를 남기지 않는다 —
        // 남기면 "전투 씬인데 GameManager 가 없다"는 사고를 조용히 삼킨다.
        [Inject] private IBattleRefs battle;

        // 8.3b: 몬스터는 런타임에 찍히므로 스코프가 씬을 훑던 시점에는 존재하지 않는다.
        // 리졸버로 찍어야 Monster 쪽 [Inject] 가 채워진다. 주입 시점이 Awake 뒤라
        // 이 필드는 Start 이후(ConfigureTheme/SpawnNext)에서만 쓴다.
        [Inject] private IObjectResolver resolver;

        /// <summary>
        /// 보스 웨이브의 보스가 나온 순간 운다. 경고 띠(<see cref="UIBattleWarning"/>)를 띄우는
        /// <see cref="GameManager"/> 가 듣는다 — 스포너가 UI 를 직접 부르지 않게 한다
        /// (현상금의 <c>BountyManager.OnSpawned</c> 와 같은 모양).
        /// </summary>
        public event System.Action OnBossSpawned;

        public int poolSize = 20;

        private Dictionary<int, Queue<Monster>> monsterPools = new Dictionary<int, Queue<Monster>>();
        private List<int> monsterIdList = new List<int>();
        private Dictionary<int, Queue<Monster>> bossMonsterPools = new Dictionary<int, Queue<Monster>>();
        private List<int> bossMonsterIdList = new List<int>();
        private readonly HashSet<Monster> bossMonsterInstances = new HashSet<Monster>();

        // 현상금 전용 프리팹(prefabOverride)을 위한 풀. 보스를 빌려 쓰는 기본 경로는
        // 보스 풀을 그대로 타므로 여기 들어오지 않는다.
        // 키는 MonsterID 가 아니라 프리팹 자체다 — 등급별 프리팹이 서로 복제해 만들어져
        // ID 가 같으면, ID 로 묶는 순간 먼저 찍힌 등급의 몸이 모든 등급에 재활용된다.
        private readonly Dictionary<Monster, Queue<Monster>> bountyMonsterPools = new Dictionary<Monster, Queue<Monster>>();
        // 인스턴스 → 그것을 찍은 프리팹. 돌려받을 때 어느 풀로 갈지 여기서 찾는다.
        private readonly Dictionary<Monster, Monster> bountyMonsterInstances = new Dictionary<Monster, Monster>();

        public List<Monster> monsterPrefab;
        public List<Monster> bossMonsterPrefab;
        public float spawnInterval = 2f;
        public float spawnXRange = 7f;
        public float spawnY = 5f;
        [SerializeField] private bool useCameraBoundsForSpawnX = true;
        [SerializeField] private float spawnHorizontalPadding = 0.35f;

        private float timer = 0f;
        private Camera spawnCamera;

        private int regularSpawnCount = 0;

        /// <summary>이번 웨이브에 나온 일반 몬스터 수. 튜토리얼이 "세 마리 나온 뒤" 를 잰다.</summary>
        public int RegularSpawnCount => regularSpawnCount;
        private bool bossSpawnedInWave = false;

        private List<Monster> defaultMonsterPrefabs;
        private List<Monster> defaultBossMonsterPrefabs;
        private bool poolsInitialized;
        private StageTheme configuredTheme;

        void Awake()
        {
            defaultMonsterPrefabs = monsterPrefab != null
                ? new List<Monster>(monsterPrefab)
                : new List<Monster>();
            defaultBossMonsterPrefabs = bossMonsterPrefab != null
                ? new List<Monster>(bossMonsterPrefab)
                : new List<Monster>();
        }

        private void Start()
        {
            CacheSpawnCamera();
            // 남긴 null 검사는 매니저가 아니라 데이터에 대한 것이다. 스테이지가 아직
            // 정해지지 않은 시점에 Start 가 돌 수 있고, 그때 DarkForest 로 시작하는 것은
            // 기존 동작이다.
            StageTheme theme = battle.Game.CurrentStageData != null
                ? battle.Game.CurrentStageData.theme
                : StageTheme.DarkForest;
            ConfigureTheme(theme);
        }

        public void ConfigureTheme(StageTheme theme)
        {
            if (poolsInitialized && configuredTheme == theme)
                return;

            // ConfigureTheme 은 GameManager.InitializeStage 안에서 불린다. 여기서 터지면
            // 스테이지 초기화가 통째로 끊긴다. StaticResource 부재는 MonoSingleton 이 운다.
            StaticResource staticResource = StaticResource.Instance;
            StageThemeResource resource = staticResource != null
                ? staticResource.GetStageThemeResource(theme)
                : null;
            monsterPrefab = BuildRegularPrefabList(resource);
            bossMonsterPrefab = BuildBossPrefabList(resource);

            RebuildPools();
            configuredTheme = theme;
            poolsInitialized = true;
        }

        public void PlayWave()
        {
            regularSpawnCount = 0;
            bossSpawnedInWave = false;
            timer = 0;
        }

        void Update()
        {
            // Update 는 Start 뒤에만 돌고 주입은 Start 앞에 끝난다. battle.Game 은 여기서 산다.
            if (battle.Game.inGameState != InGameState.Wave)
                return;

            // 무한의 탑은 규칙이 다르다 — 보스도 현상금도 없고, 층 계획이 마리 수와
            // 간격을 정한다. 여기서 갈라 놓지 않으면 아래 세 판정(현상금·보스·일반)이
            // 전부 탑에 맞지 않는 답을 낸다.
            if (battle.Tower.IsActive)
            {
                TickTowerSpawn();
                return;
            }

            if (IsWaveSpawnCompleted())
                return;

            timer += Time.deltaTime;
            if (timer >= GetStageSpawnInterval())
            {
                SpawnNext();
                timer = 0f;
            }
        }

        // ──────────────────────────────────────────────────────────────
        // 무한의 탑
        //
        // <b>풀과 위치는 여기 남는다.</b> 탑이 자기 스포너를 갖게 하면 몬스터 풀이
        // 두 벌이 되고, 화면 밖 이탈·재사용 규칙을 두 곳에서 지켜야 한다.
        // 여기서 정하는 것은 "무엇을 몇 마리, 어떤 간격으로" 뿐이고 그 답은
        // <c>TowerRunManager</c> 가 준다.
        // ──────────────────────────────────────────────────────────────

        private void TickTowerSpawn()
        {
            if (!battle.Tower.HasMoreToSpawn)
                return;

            timer += Time.deltaTime;
            if (timer < battle.Tower.Plan.SpawnInterval)
                return;

            timer = 0f;
            SpawnTowerMonster();
        }

        private void SpawnTowerMonster()
        {
            TowerFloorPlan plan = battle.Tower.Plan;

            // 덩치가 큰 콘셉트(정예·고방어)는 보스 프리팹을 쓴다. 전용 아트가 없는
            // 지금, 30마리짜리 물량과 1마리짜리 정예가 같은 모습으로 나오면 층의
            // 성격이 화면에서 안 읽힌다 — 기획서 1.3 의 "적 정보를 읽고" 가 무너진다.
            Monster monster = plan.ScaleMultiplier >= TowerBossLookScale
                ? GetBossMonster()
                : GetMonster();

            if (monster == null)
                return;

            TowerMonsterSpec spec = battle.Tower.GetSpawnSpec();

            monster.OnSpawn();
            Vector2 spawnPos = GetSpawnPosition();
            monster.transform.position = spawnPos;
            monster.MarkSpawnPosition(spawnPos);
            monster.transform.rotation = Quaternion.identity;
            monster.SetCombatStats(spec.Hp, spec.Defense, spec.Scale);

            // OnSpawn 이 ApplyMoveSpeed 를 되돌려 놓으므로 반드시 그 뒤다.
            monster.ConfigureAsTowerMonster(spec);

            battle.Tower.NotifySpawned();
        }

        /// <summary>
        /// 분열 자식을 내보낸다. <c>TowerRunManager.NotifyMonsterDefeated</c> 가 부른다.
        ///
        /// <b>부모가 죽은 자리에서 좌우로 흩어 놓는다.</b> 같은 점에 겹쳐 놓으면
        /// 스프라이트가 하나로 보여 두 마리인 줄 모르고, 범위 공격 하나가 언제나
        /// 둘을 같이 맞혀 "단일과 범위의 균형" 이라는 이 기믹의 요구가 사라진다.
        /// </summary>
        /// <returns>
        /// <b>실제로 내보낸 자식 수.</b> 약속한 수보다 적을 수 있고, 그때는 부르는 쪽이
        /// 그만큼 목표 처치 수를 깎아야 한다 — 안 그러면 나오지도 않은 자식을 기다리며
        /// 층이 영영 안 끝난다.
        /// </returns>
        public int SpawnTowerSplitChildren(Monster parent, Vector3 deathPosition)
        {
            if (parent == null || !battle.Tower.IsActive)
                return 0;

            int count = parent.TowerSplitChildCount;
            if (count <= 0)
                return 0;

            TowerFloorPlan plan = battle.Tower.Plan;
            int childHp = plan.SplitChildHp;
            float childScale = Mathf.Max(0.1f, plan.ScaleMultiplier * SplitChildScaleRatio);

            for (int i = 0; i < count; i++)
            {
                Monster child = GetMonster();
                if (child == null)
                {
                    // 풀이 비었고 새로 찍지도 못했다. 여기서 조용히 빠져나가면
                    // <b>목표는 그대로인데 자식이 모자라</b> 층이 끝나지 않는다.
                    // 몇 마리를 못 냈는지 돌려줘 부르는 쪽이 목표를 맞추게 한다.
                    Debug.LogError("[탑] 분열 자식을 " + count + "마리 중 " + i +
                                   "마리만 내보냈다. 목표 처치 수를 그만큼 줄인다.");
                    return i;
                }

                child.OnSpawn();

                float offsetX = (i - (count - 1) * 0.5f) * SplitChildSpreadX;
                var childSpawnPos = new Vector3(deathPosition.x + offsetX, deathPosition.y, deathPosition.z);
                child.transform.position = childSpawnPos;
                // 분열 자식에게는 <b>부모가 죽은 자리가 곧 소환 자리</b>다. 화면 위쪽을
                // 넣으면 되돌리기 연출에서 나온 적 없는 곳으로 올라간다.
                child.MarkSpawnPosition(childSpawnPos);
                child.transform.rotation = Quaternion.identity;

                // 방어력은 부모와 같다. 낮추면 분열 구간이 "부모만 단단한 층" 이 되어
                // 자식을 처리하는 범위 공격의 값어치가 사라진다.
                child.SetCombatStats(childHp, plan.MonsterDefense, childScale);

                // 자식은 조금 빠르다. 부모가 죽은 자리에서 다시 내려오기 시작하므로
                // 같은 속도면 벽까지 가는 시간이 층마다 두 배로 늘어난다.
                child.ConfigureAsTowerSplitChild(plan.MoveSpeedMultiplier * SplitChildSpeedRatio);
            }

            return count;
        }

        /// <summary>이 배수를 넘는 층은 보스 프리팹으로 나온다. 덩치로 콘셉트를 읽히게 하는 값이다.</summary>
        private const float TowerBossLookScale = 1.3f;

        private const float SplitChildScaleRatio = 0.65f;
        private const float SplitChildSpeedRatio = 1.25f;
        private const float SplitChildSpreadX = 0.7f;

        public Monster GetMonster()
        {
            if (monsterIdList.Count == 0)
            {
                Debug.LogError($"No regular monsters are configured for stage theme {configuredTheme}.");
                return null;
            }

            int monsterIdx = monsterIdList[Random.Range(0, monsterIdList.Count)];

            Queue<Monster> pool = monsterPools[monsterIdx];

            if (pool.Count > 0)
            {
                Monster queuebullet = pool.Dequeue();
                queuebullet.gameObject.SetActive(true);
                return queuebullet;
            }

            // 부모를 스포너 자신으로 준다. 부모 없는 오버로드는 resolver.ApplicationOrigin 의
            // IsRoot 를 보고 갈라지는데, VContainerSettings 에셋이 생기는 순간 그 분기가
            // DontDestroyOnLoad 로 넘어가 몬스터가 로비까지 따라온다(BattleScope 주석 참고).
            // 부모를 넘기는 오버로드는 그 분기를 아예 타지 않으므로 에셋 유무에 흔들리지 않는다.
            // 스포너는 씬 루트에 회전 0 / 스케일 1 로 있고, 아래 SpawnRegularMonster 가
            // 월드 position·rotation 을 곧바로 덮어쓰므로 몬스터가 서는 자리는 그대로다.
            GameObject obj = resolver.Instantiate(monsterPrefab.Find(x => x.MonsterID == monsterIdx).gameObject, transform);
            return obj.GetComponent<Monster>();
        }

        public Monster GetBossMonster()
        {
            if (bossMonsterIdList.Count == 0)
                return GetMonster();

            int monsterIdx = bossMonsterIdList[Random.Range(0, bossMonsterIdList.Count)];
            Queue<Monster> pool = bossMonsterPools[monsterIdx];

            if (pool.Count > 0)
            {
                Monster bossMonster = pool.Dequeue();
                bossMonster.gameObject.SetActive(true);
                return bossMonster;
            }

            // 위와 같은 이유로 스포너를 부모로 준다. 보스 스케일은 SetCombatStats 가
            // localScale 로 따로 먹이는데 부모 스케일이 1 이라 lossyScale 도 그대로다.
            GameObject obj = resolver.Instantiate(bossMonsterPrefab.Find(x => x.MonsterID == monsterIdx).gameObject, transform);
            Monster spawnedBoss = obj.GetComponent<Monster>();
            bossMonsterInstances.Add(spawnedBoss);
            return spawnedBoss;
        }

        public void PoolMonster(Monster monster)
        {
            if (monster == null)
                return;

            monster.gameObject.SetActive(false);

            if (bountyMonsterInstances.TryGetValue(monster, out Monster bountyPrefab))
            {
                if (!bountyMonsterPools.TryGetValue(bountyPrefab, out Queue<Monster> bountyPool))
                {
                    bountyPool = new Queue<Monster>();
                    bountyMonsterPools.Add(bountyPrefab, bountyPool);
                }

                bountyPool.Enqueue(monster);
                return;
            }

            if (bossMonsterPools.TryGetValue(monster.MonsterID, out Queue<Monster> bossPool)
                && bossMonsterInstances.Contains(monster))
            {
                bossPool.Enqueue(monster);
                return;
            }

            if (monsterPools.TryGetValue(monster.MonsterID, out Queue<Monster> pool))
                pool.Enqueue(monster);
        }

        private void SpawnNext()
        {
            if (ShouldSpawnBossNow())
            {
                SpawnBossMonster();
                return;
            }

            if (regularSpawnCount < GetRegularSpawnTarget())
                SpawnRegularMonster();
        }

        /// <summary>
        /// 현상금을 <b>지금 바로</b> 내보낸다(<c>BountyManager.TrySummon</c> 이 부른다). 소환된 개체를 돌려주고,
        /// 정의가 없거나 풀이 비어 못 냈으면 null.
        ///
        /// <b>일반·보스와 달리 웨이브 목표 수를 늘리지 않는다</b> — <c>regularSpawnCount</c> 를 건드리지 않는
        /// 것이 그 뜻이다. 현상금은 웨이브와 분리되어 있다.
        ///
        /// 프리팹은 정의에 따로 꽂아 두지 않았으면 그 테마의 보스를 빌려 쓴다.
        /// 전용 아트가 붙기 전까지 크기로만 구분되는데, 아무것도 안 나오는 것보다는 낫고
        /// 정의에 <c>prefabOverride</c> 를 꽂는 순간 이 경로는 지나가지 않는다.
        /// </summary>
        public Monster SpawnBountyNow(int grade)
        {
            BountyManager bounty = battle.Bounty;
            BountyDefinition definition = bounty.GetDefinition(grade);
            if (definition == null)
            {
                Debug.LogError("[현상금] 등급 " + grade + " 의 정의가 없어 소환하지 않는다.");
                return null;
            }

            Monster monster = GetBountyMonster(definition);
            if (monster == null)
                return null;

            monster.OnSpawn();
            Vector2 spawnPos = GetSpawnPosition();
            monster.transform.position = spawnPos;
            monster.MarkSpawnPosition(spawnPos);
            monster.transform.rotation = Quaternion.identity;

            // 방어력은 0 이다. 값을 주면 아머브레이크 계통이 사실상 강제 채용이 되어
            // "무엇을 잡을까" 가 "무엇을 뽑았나" 로 바뀐다.
            monster.SetCombatStats(bounty.GetHp(grade), 0, definition.scaleMultiplier);

            // OnSpawn 이 ApplyMoveSpeed 를 되돌려 놓으므로 반드시 그 뒤다.
            monster.ConfigureAsBounty(definition.moveSpeedMultiplier, battle.Game.GetBossContactDamage());
            return monster;
        }

        private Monster GetBountyMonster(BountyDefinition definition)
        {
            if (definition.prefabOverride == null)
                return GetBossMonster();

            Monster prefab = definition.prefabOverride;
            if (bountyMonsterPools.TryGetValue(prefab, out Queue<Monster> pool) && pool.Count > 0)
            {
                Monster pooled = pool.Dequeue();
                pooled.gameObject.SetActive(true);
                return pooled;
            }

            // 풀에 없으면 그 자리에서 찍는다. 현상금은 웨이브당 한 마리라 예열 없이도
            // 늘어나지 않는다 — 그래서 RebuildPools 가 미리 만들어 두지 않는다.
            GameObject obj = resolver.Instantiate(prefab.gameObject, transform);
            Monster spawned = obj.GetComponent<Monster>();
            if (!bountyMonsterPools.ContainsKey(prefab))
                bountyMonsterPools.Add(prefab, new Queue<Monster>());

            bountyMonsterInstances.Add(spawned, prefab);
            return spawned;
        }

        private void SpawnRegularMonster()
        {
            Vector2 spawnPos = GetSpawnPosition();

            Monster monster = GetMonster();
            if (monster == null)
                return;

            monster.OnSpawn();
            monster.transform.position = spawnPos;
            monster.MarkSpawnPosition(spawnPos);
            monster.transform.rotation = Quaternion.identity;
            // 폴백 1/0 은 GameManager 가 없을 때만 쓰이던 값이다. 전투 씬에서 그 상황은
            // 성립하지 않으므로 폴백을 지운다 — 남기면 스탯 0 짜리 몬스터로 조용히 굴러간다.
            // 웨이브 이벤트가 건 "다음 웨이브" 효과(체력·이동속도). 아무것도 안 걸렸으면 1 이다.
            int monsterHp = Mathf.Max(1, Mathf.RoundToInt(battle.Game.GetCurrentWaveMonsterHp() * WaveBuffs.MonsterHpMultiplier));
            int monsterDefense = battle.Game.GetCurrentWaveMonsterDefense();
            StageData stage = battle.Game.CurrentStageData;
            monster.SetCombatStats(monsterHp, monsterDefense, stage != null ? stage.monsterScaleMultiplier : 1f);
            // OnSpawn 이 ApplyMoveSpeed 를 되돌려 놓으므로 반드시 그 뒤다.
            monster.ConfigureStageSpeed((stage != null ? stage.monsterMoveSpeedMultiplier : 1f) * WaveBuffs.MonsterSpeedMultiplier);

            regularSpawnCount++;
        }

        private void SpawnBossMonster()
        {
            Vector2 spawnPos = GetSpawnPosition();
            Monster monster = GetBossMonster();
            if (monster == null)
                return;

            monster.OnSpawn();
            monster.transform.position = spawnPos;
            monster.MarkSpawnPosition(spawnPos);
            monster.transform.rotation = Quaternion.identity;
            // 위와 같은 이유로 폴백(1/0/1.45)을 지운다. 보스가 스탯 없이 나오는 것보다
            // GameManager 가 없다는 사실이 그 자리에서 터지는 편이 낫다.
            int monsterHp = battle.Game.GetCurrentWaveBossHp();
            int monsterDefense = battle.Game.GetCurrentWaveBossDefense();
            float monsterScale = battle.Game.GetCurrentWaveBossScale();
            monster.SetCombatStats(monsterHp, monsterDefense, monsterScale);
            StageData stage = battle.Game.CurrentStageData;
            monster.ConfigureStageSpeed(stage != null ? stage.monsterMoveSpeedMultiplier : 1f);

            // 역할 표시. 통과했을 때의 벽 피해가 일반 몬스터의 5배다
            // (OJ.Core.WallLeakFormula). OnSpawn 이 끈 뒤이므로 이 자리여야 한다 —
            // ConfigureStageSpeed 와 같은 제약이고 같은 이유다.
            monster.ConfigureAsStageBoss(battle.Game.GetBossContactDamage());
            bossSpawnedInWave = true;

            OnBossSpawned?.Invoke();
        }

        private void InitializePools(
            List<Monster> prefabs,
            Dictionary<int, Queue<Monster>> pools,
            List<int> idList,
            bool isBossPool)
        {
            if (prefabs == null)
                return;

            for (int i = 0; i < prefabs.Count; ++i)
            {
                Monster monster = prefabs[i];
                if (monster == null || pools.ContainsKey(monster.MonsterID))
                    continue;

                pools.Add(monster.MonsterID, new Queue<Monster>());
                idList.Add(monster.MonsterID);

                for (int j = 0; j < poolSize; j++)
                {
                    // 풀에 재워두는 몬스터도 리졸버로 찍는다. 나중에 꺼내 쓸 때만의 문제가
                    // 아니라 바로 아래 SetActive(false) 가 Monster.OnDisable 을 돌리는데,
                    // 거기서 battle.Monsters 를 만진다 — 주입 없이 찍으면 그 자리에서 터진다.
                    // 부모는 스포너 — 위 GetMonster 와 같은 이유이고, 위치는 꺼내 쓰는
                    // 쪽(SpawnRegular/BossMonster)이 정하므로 여기선 상관없다.
                    GameObject obj = resolver.Instantiate(monster.gameObject, transform);
                    obj.SetActive(false);
                    Monster instance = obj.GetComponent<Monster>();
                    pools[monster.MonsterID].Enqueue(instance);
                    if (isBossPool)
                        bossMonsterInstances.Add(instance);
                }
            }
        }

        private void RebuildPools()
        {
            DestroyPooledMonsters(monsterPools);
            DestroyPooledMonsters(bossMonsterPools);
            DestroyPooledMonsters(bountyMonsterPools);
            monsterPools.Clear();
            bossMonsterPools.Clear();
            bountyMonsterPools.Clear();
            bountyMonsterInstances.Clear();
            monsterIdList.Clear();
            bossMonsterIdList.Clear();
            bossMonsterInstances.Clear();

            InitializePools(monsterPrefab, monsterPools, monsterIdList, false);
            InitializePools(bossMonsterPrefab, bossMonsterPools, bossMonsterIdList, true);
        }

        private static void DestroyPooledMonsters<TKey>(Dictionary<TKey, Queue<Monster>> pools)
        {
            foreach (Queue<Monster> pool in pools.Values)
            {
                while (pool.Count > 0)
                {
                    Monster monster = pool.Dequeue();
                    if (monster != null)
                        Destroy(monster.gameObject);
                }
            }
        }

        private List<Monster> BuildRegularPrefabList(StageThemeResource resource)
        {
            var result = new List<Monster>();
            if (resource != null && resource.Monsters != null)
            {
                for (int i = 0; i < resource.Monsters.Length; i++)
                {
                    if (resource.Monsters[i] != null)
                        result.Add(resource.Monsters[i]);
                }
            }

            if (result.Count == 0)
                result.AddRange(defaultMonsterPrefabs);

            return result;
        }

        private List<Monster> BuildBossPrefabList(StageThemeResource resource)
        {
            var result = new List<Monster>();
            if (resource != null && resource.BossMonster != null)
                result.Add(resource.BossMonster);
            else
                result.AddRange(defaultBossMonsterPrefabs);

            return result;
        }

        private bool IsWaveSpawnCompleted()
        {
            int regularTarget = GetRegularSpawnTarget();
            return regularSpawnCount >= regularTarget && (!IsBossWave() || bossSpawnedInWave);
        }

        private bool ShouldSpawnBossNow()
        {
            if (!IsBossWave() || bossSpawnedInWave)
                return false;

            // 단독 보스 웨이브는 기다릴 일반 몬스터가 없다 — 간격이 한 번 차면 바로 나온다.
            if (battle.Game.IsSoloBossWave())
                return true;

            // CurrentStageData 는 매니저가 아니라 데이터다. 아직 안 정해졌을 수 있으므로
            // 계산식 폴백은 그대로 둔다.
            int threshold = battle.Game.CurrentStageData != null
                ? battle.Game.CurrentStageData.GetBossSpawnThreshold()
                : Mathf.Max(1, Mathf.CeilToInt(GetRegularSpawnTarget() * 0.5f));

            return regularSpawnCount >= threshold;
        }

        private bool IsBossWave()
        {
            return battle.Game.IsBossWave();
        }

        // 스테이지 콘셉트의 등장 간격. 정예는 듬성듬성, 물량은 촘촘하게.
        private float GetStageSpawnInterval()
        {
            StageData stage = battle.Game.CurrentStageData;
            float baseInterval = stage != null ? spawnInterval * stage.spawnIntervalMultiplier : spawnInterval;

            // 초반 3웨이브는 몬스터가 덜 나오고 더 느리게 나온다(EarlyWaveRelief).
            return baseInterval * battle.Game.SpawnIntervalScaleFor(battle.Game.CurrentWaveIndex);
        }

        private int GetRegularSpawnTarget()
        {
            // 스테이지 데이터가 없으면 0 을 돌려 스폰을 멈추는 기존 동작은 유지한다.
            if (battle.Game.CurrentStageData == null)
                return 0;

            // 보스 단독 웨이브는 일반 몬스터가 0 마리다(최소 1 로 올리면 안 된다).
            if (battle.Game.IsSoloBossWave())
                return 0;

            // 스테이지 값에 초반 3웨이브 완화를 적용한 수. 처치 목표(GameManager.GetWaveTargetCount)와 같은 함수다.
            return Mathf.Max(1, battle.Game.RegularMonstersFor(battle.Game.CurrentWaveIndex));
        }

        private Vector2 GetSpawnPosition()
        {
            float minX = -spawnXRange;
            float maxX = spawnXRange;

            if (TryGetVisibleSpawnBounds(out float visibleMinX, out float visibleMaxX))
            {
                minX = visibleMinX;
                maxX = visibleMaxX;
            }

            if (minX > maxX)
            {
                float centerX = (minX + maxX) * 0.5f;
                minX = centerX;
                maxX = centerX;
            }

            return new Vector2(Random.Range(minX, maxX), GetSpawnY());
        }

        /// <summary>
        /// 세로가 긴 기기에서는 카메라가 위로 늘어나므로(<see cref="BattleViewFit"/>) 고정 높이에서
        /// 나오면 화면 한가운데에서 불쑥 나타난다. 카메라 윗변보다 낮아지지 않게 올린다.
        /// </summary>
        private float GetSpawnY()
        {
            CacheSpawnCamera();
            float y = spawnY;
            if (spawnCamera != null && spawnCamera.orthographic)
                y = Mathf.Max(spawnY, spawnCamera.transform.position.y + spawnCamera.orthographicSize);

            // 다이스가 칠 수 있는 높이(교전선)보다 화면 위쪽에서 한참 걸어 내려오면 그동안 아무도 못 친다.
            // 교전선 바로 뒤(0.5)에서 나와 곧장 사정거리에 들어오게 한다. 교전선을 알 수 없으면(무한) 그대로 둔다.
            float engageLine = battle.Monsters != null ? battle.Monsters.EngageLineY : float.PositiveInfinity;
            if (!float.IsInfinity(engageLine) && !float.IsNaN(engageLine))
                y = Mathf.Min(y, engageLine + SpawnBehindEngageLine);

            return y;
        }

        /// <summary>몬스터가 교전선(다이스가 칠 수 있는 높이)보다 이만큼 위에서 나온다.</summary>
        private const float SpawnBehindEngageLine = 0.5f;

        private bool TryGetVisibleSpawnBounds(out float minX, out float maxX)
        {
            minX = -spawnXRange;
            maxX = spawnXRange;

            if (!useCameraBoundsForSpawnX)
                return false;

            CacheSpawnCamera();
            if (spawnCamera == null)
                return false;

            Vector3 leftEdge = spawnCamera.ViewportToWorldPoint(new Vector3(0f, 0.5f, GetCameraDepth()));
            Vector3 rightEdge = spawnCamera.ViewportToWorldPoint(new Vector3(1f, 0.5f, GetCameraDepth()));
            minX = leftEdge.x + spawnHorizontalPadding;
            maxX = rightEdge.x - spawnHorizontalPadding;
            return true;
        }

        private void CacheSpawnCamera()
        {
            if (spawnCamera != null)
                return;

            spawnCamera = Camera.main;
        }

        private float GetCameraDepth()
        {
            if (spawnCamera == null)
                return 0f;

            if (spawnCamera.orthographic)
                return 0f;

            return Mathf.Abs(transform.position.z - spawnCamera.transform.position.z);
        }

        // Backward-compatible wrappers (remove after call sites are fully migrated).
        public Monster GetBullet() => GetMonster();
        public void PoolBullet(Monster monster) => PoolMonster(monster);
    }

}
