using System;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;

namespace OJ.Core
{
    /// <summary>기기 세이브와 서버 세이브를 맞댔을 때 할 일.</summary>
    public enum CloudSyncAction
    {
        /// <summary>손댈 것이 없다.</summary>
        None,

        /// <summary>내용이 이미 같다. 전송 없이 "여기까지 맞췄다"만 기록한다.</summary>
        MarkSynced,

        /// <summary>기기 것을 서버에 올린다.</summary>
        Upload,

        /// <summary>서버 것을 기기로 가져온다.</summary>
        Download,

        /// <summary>양쪽이 다 바뀌었다. 어느 쪽도 덮지 않고 사람에게 묻는다.</summary>
        Conflict,

        /// <summary>서버 세이브가 더 새 빌드의 것이다. 올리지도 받지도 않는다.</summary>
        UpdateRequired,
    }

    /// <summary>기기 쪽 상태.</summary>
    public struct CloudSyncLocal
    {
        /// <summary>세이브 파일이 있는가.</summary>
        public bool HasSave;

        /// <summary>파일은 있는데 읽지 못했는가. 이때 메모리의 값은 기본값이라 올리면 안 된다.</summary>
        public bool Unreadable;

        public string Hash;
    }

    /// <summary>서버 쪽 상태.</summary>
    public struct CloudSyncRemote
    {
        public bool HasSave;
        public long Revision;
        public int SchemaVersion;
        public string Hash;
    }

    /// <summary>마지막으로 맞췄던 지점. 계정이 다르면 없는 것으로 친다.</summary>
    public sealed class CloudSyncMarker
    {
        public string UserId { get; set; }
        public long Revision { get; set; }
        public string Hash { get; set; }

        public string ToJson() => JsonConvert.SerializeObject(this);

        /// <summary>깨진 기록은 null — "맞춘 적 없음"이 되어 덮지 않는 쪽으로 기운다.</summary>
        public static CloudSyncMarker Parse(string json)
        {
            if (string.IsNullOrEmpty(json))
                return null;

            try
            {
                return JsonConvert.DeserializeObject<CloudSyncMarker>(json);
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }

    /// <summary>
    /// 저장 동기화의 판단. 전송은 모른다.
    ///
    /// <b>원칙: 확실할 때만 덮는다.</b> 시각을 비교해 "최신이 이긴다"로 하지 않는다 —
    /// 기기 시계는 유저가 바꿀 수 있고, 새 기기의 빈 세이브가 가장 "최신"이 된다.
    /// 마지막으로 맞춘 지점에서 <b>어느 쪽이 움직였는지</b>만 본다.
    /// </summary>
    public static class CloudSyncRules
    {
        public static CloudSyncAction Decide(
            CloudSyncLocal local,
            CloudSyncRemote remote,
            CloudSyncMarker marker,
            string userId,
            int appSchemaVersion)
        {
            if (string.IsNullOrEmpty(userId))
                return CloudSyncAction.None;

            // 옛 빌드가 새 형식을 덮으면 새 필드가 사라진다. 다른 모든 판단보다 앞선다.
            if (remote.HasSave && remote.SchemaVersion > appSchemaVersion)
                return CloudSyncAction.UpdateRequired;

            if (local.Unreadable)
                return CloudSyncAction.None;

            if (!remote.HasSave)
                return local.HasSave ? CloudSyncAction.Upload : CloudSyncAction.None;

            if (!local.HasSave)
                return CloudSyncAction.Download;

            bool known = marker != null && string.Equals(marker.UserId, userId, StringComparison.Ordinal);

            if (string.Equals(local.Hash, remote.Hash, StringComparison.Ordinal))
            {
                bool upToDate = known
                                && marker.Revision == remote.Revision
                                && string.Equals(marker.Hash, local.Hash, StringComparison.Ordinal);
                return upToDate ? CloudSyncAction.None : CloudSyncAction.MarkSynced;
            }

            // 맞춘 적이 없는 조합이다. 어느 쪽이 진짜인지 알 방법이 없다.
            if (!known)
                return CloudSyncAction.Conflict;

            bool localMoved = !string.Equals(local.Hash, marker.Hash, StringComparison.Ordinal);
            bool remoteMoved = remote.Revision != marker.Revision;

            if (localMoved && remoteMoved)
                return CloudSyncAction.Conflict;
            if (localMoved)
                return CloudSyncAction.Upload;
            if (remoteMoved)
                return CloudSyncAction.Download;

            // 둘 다 그대로인데 내용이 다르다 — 기록이 어긋난 것이다.
            return CloudSyncAction.Conflict;
        }

        /// <summary>세이브 문자열의 지문. 줄바꿈 차이는 내용 차이로 치지 않는다.</summary>
        public static string HashOf(string json)
        {
            if (json == null)
                return null;

            byte[] bytes = Encoding.UTF8.GetBytes(json.Replace("\r\n", "\n"));
            using (var sha = SHA256.Create())
            {
                byte[] digest = sha.ComputeHash(bytes);
                var text = new StringBuilder(digest.Length * 2);
                for (int i = 0; i < digest.Length; i++)
                    text.Append(digest[i].ToString("x2"));
                return text.ToString();
            }
        }
    }
}
