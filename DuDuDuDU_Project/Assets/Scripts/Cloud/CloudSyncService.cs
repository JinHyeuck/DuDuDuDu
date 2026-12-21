using System;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Scripting;
using OJ.Core;
using OJ.DI;
using OJ.Save;

namespace OJ.Cloud
{
    /// <summary>
    /// 기기 세이브를 서버와 맞춘다. 판단은 <see cref="CloudSyncRules"/>, 전송은 두 포트가 한다.
    ///
    /// <b>기기 저장이 먼저다.</b> 여기서 실패해도 게임은 그대로 돈다.
    ///
    /// <b>아직 내려받아 적용하지는 않는다</b>(시험 연동). <see cref="CloudSyncAction.Download"/> 와
    /// <see cref="CloudSyncAction.Conflict"/> 는 결과만 돌려주고 어느 쪽도 덮지 않는다.
    /// </summary>
    // IL2CPP 스트리핑 대비. 이유는 GameContainer 주석 참고.
    [Preserve]
    public sealed class CloudSyncService : ISaveOnApplicationLifecycle
    {
        private const string MarkerFileName = "cloud_sync.json";

        private readonly ICloudAuth auth;
        private readonly ICloudSaveStore store;
        private readonly SaveService save;

        private bool running;

        public CloudSyncService(ICloudAuth auth, ICloudSaveStore store, SaveService save)
        {
            this.auth = auth;
            this.store = store;
            this.save = save;
        }

        private static string MarkerPath => Path.Combine(Application.persistentDataPath, MarkerFileName);

        /// <summary>앱이 뜰 때와 멈출 때. 던지지 않고 기다리지 않는다.</summary>
        public void SaveAll()
        {
            SyncAndReportAsync().Forget();
        }

        private async UniTaskVoid SyncAndReportAsync()
        {
            CloudSyncAction action = await SyncAsync(Application.exitCancellationToken);
            Debug.Log("[클라우드] 동기화: " + action);
        }

        public async UniTask<CloudSyncAction> SyncAsync(CancellationToken cancellation)
        {
            // 로그인 직후와 앱 일시정지가 겹칠 수 있다. 겹쳐 돌면 자기 자신과 충돌한다.
            if (running)
                return CloudSyncAction.None;

            running = true;
            try
            {
                return await SyncOnceAsync(cancellation);
            }
            catch (OperationCanceledException)
            {
                return CloudSyncAction.None;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[클라우드] 동기화 실패: " + ex.Message);
                return CloudSyncAction.None;
            }
            finally
            {
                running = false;
            }
        }

        private async UniTask<CloudSyncAction> SyncOnceAsync(CancellationToken cancellation)
        {
            string userId = await auth.SignInGuestAsync(cancellation);
            if (string.IsNullOrEmpty(userId))
                return CloudSyncAction.None;

            CloudSaveDocument remote = await store.ReadAsync(userId, cancellation);

            string json = save.WriteBlocked ? null : SaveSerializer.Serialize(save.Capture());
            var local = new CloudSyncLocal
            {
                HasSave = File.Exists(SavePaths.SaveFilePath),
                Unreadable = save.WriteBlocked,
                Hash = CloudSyncRules.HashOf(json),
            };
            var server = new CloudSyncRemote
            {
                HasSave = remote != null,
                Revision = remote?.Revision ?? 0,
                SchemaVersion = remote?.SchemaVersion ?? 0,
                Hash = CloudSyncRules.HashOf(remote?.Json),
            };

            CloudSyncAction action = CloudSyncRules.Decide(
                local, server, ReadMarker(), userId, SaveState.CurrentVersion);

            switch (action)
            {
                case CloudSyncAction.MarkSynced:
                    WriteMarker(userId, server.Revision, local.Hash);
                    break;

                case CloudSyncAction.Upload:
                    var document = new CloudSaveDocument
                    {
                        Json = json,
                        Revision = server.Revision + 1,
                        SchemaVersion = SaveState.CurrentVersion,
                        AppVersion = Application.version,
                    };
                    if (!await store.TryWriteAsync(userId, document, server.Revision, cancellation))
                        return CloudSyncAction.Conflict;
                    WriteMarker(userId, document.Revision, local.Hash);
                    break;
            }

            return action;
        }

        private static CloudSyncMarker ReadMarker()
        {
            try
            {
                return File.Exists(MarkerPath)
                    ? CloudSyncMarker.Parse(File.ReadAllText(MarkerPath))
                    : null;
            }
            catch (Exception ex)
            {
                // 기록을 못 읽으면 "맞춘 적 없음"으로 친다. 덮지 않는 쪽으로 기운다.
                Debug.LogWarning("[클라우드] 동기화 기록을 읽지 못했다: " + ex.Message);
                return null;
            }
        }

        private static void WriteMarker(string userId, long revision, string hash)
        {
            var marker = new CloudSyncMarker { UserId = userId, Revision = revision, Hash = hash };
            File.WriteAllText(MarkerPath, marker.ToJson());
        }
    }
}
