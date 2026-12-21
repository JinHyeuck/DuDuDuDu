using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Firebase;
using Firebase.Auth;
using Firebase.Firestore;
using UnityEngine;
using UnityEngine.Scripting;

namespace OJ.Cloud
{
    /// <summary>Firebase SDK 준비. 프로세스에서 한 번만 확인한다.</summary>
    internal static class FirebaseReady
    {
        private static Task<bool> pending;

        public static Task<bool> EnsureAsync()
        {
            // 실패한 확인을 붙들고 있으면 앱을 껐다 켜기 전까지 다시 시도하지 못한다.
            if (pending == null || (pending.IsCompleted && (pending.Status != TaskStatus.RanToCompletion || !pending.Result)))
                pending = CheckAsync();

            return pending;
        }

        private static async Task<bool> CheckAsync()
        {
            DependencyStatus status = await FirebaseApp.CheckAndFixDependenciesAsync();
            if (status != DependencyStatus.Available)
            {
                Debug.LogWarning("[클라우드] Firebase 를 쓸 수 없다: " + status);
                return false;
            }

            // 기기 저장이 정본이라 Firestore 의 자체 오프라인 캐시는 쓰지 않는다. 첫 사용 전에 꺼야 한다.
            FirebaseFirestore.DefaultInstance.Settings.PersistenceEnabled = false;
            return true;
        }
    }

    /// <summary>Firebase 익명(게스트) 로그인.</summary>
    [Preserve]
    public sealed class FirebaseCloudAuth : ICloudAuth
    {
        public async UniTask<string> SignInGuestAsync(CancellationToken cancellation)
        {
            if (!await FirebaseReady.EnsureAsync().AsUniTask().AttachExternalCancellation(cancellation))
                return null;

            FirebaseAuth auth = FirebaseAuth.DefaultInstance;
            if (auth.CurrentUser != null)
                return auth.CurrentUser.UserId;

            AuthResult result = await auth.SignInAnonymouslyAsync().AsUniTask().AttachExternalCancellation(cancellation);
            return result.User.UserId;
        }
    }

    /// <summary>
    /// <c>users/{uid}/saves/main</c> 문서. 필드는 <c>firebase/firestore.rules</c> 의 <c>validSave</c> 와 같아야 한다.
    /// </summary>
    [Preserve]
    public sealed class FirebaseCloudSaveStore : ICloudSaveStore
    {
        private const string JsonField = "json";
        private const string RevisionField = "revision";
        private const string SchemaField = "schemaVersion";
        private const string AppVersionField = "appVersion";
        private const string UpdatedAtField = "updatedAt";

        private static DocumentReference Document(string userId) =>
            FirebaseFirestore.DefaultInstance.Collection("users").Document(userId).Collection("saves").Document("main");

        public async UniTask<CloudSaveDocument> ReadAsync(string userId, CancellationToken cancellation)
        {
            // Source.Server: 통신이 안 되면 캐시의 "없음"이 아니라 예외가 나야 한다.
            DocumentSnapshot snapshot = await Document(userId)
                .GetSnapshotAsync(Source.Server)
                .AsUniTask()
                .AttachExternalCancellation(cancellation);

            if (!snapshot.Exists)
                return null;

            return new CloudSaveDocument
            {
                Json = snapshot.GetValue<string>(JsonField),
                Revision = snapshot.GetValue<long>(RevisionField),
                SchemaVersion = snapshot.GetValue<int>(SchemaField),
                AppVersion = snapshot.ContainsField(AppVersionField) ? snapshot.GetValue<string>(AppVersionField) : null,
            };
        }

        public async UniTask<bool> TryWriteAsync(
            string userId, CloudSaveDocument document, long expectedRevision, CancellationToken cancellation)
        {
            if (document == null)
                throw new ArgumentNullException(nameof(document));

            DocumentReference reference = Document(userId);
            return await FirebaseFirestore.DefaultInstance
                .RunTransactionAsync(async transaction =>
                {
                    DocumentSnapshot current = await transaction.GetSnapshotAsync(reference);
                    long revision = current.Exists ? current.GetValue<long>(RevisionField) : 0;
                    if (revision != expectedRevision)
                        return false;

                    transaction.Set(reference, new Dictionary<string, object>
                    {
                        { JsonField, document.Json },
                        { RevisionField, document.Revision },
                        { SchemaField, document.SchemaVersion },
                        { AppVersionField, document.AppVersion },
                        { UpdatedAtField, FieldValue.ServerTimestamp },
                    });
                    return true;
                })
                .AsUniTask()
                .AttachExternalCancellation(cancellation);
        }
    }
}
