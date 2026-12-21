using System.Threading;
using Cysharp.Threading.Tasks;

namespace OJ.Cloud
{
    /// <summary>
    /// 로그인. SDK 타입을 밖으로 내보내지 않는다 — 게임 코드는 계정 ID 문자열만 안다.
    /// </summary>
    public interface ICloudAuth
    {
        /// <summary>로그인돼 있지 않으면 게스트로 로그인하고 계정 ID 를 돌려준다. 실패하면 null.</summary>
        UniTask<string> SignInGuestAsync(CancellationToken cancellation);
    }

    /// <summary>서버에 있는 세이브 한 벌.</summary>
    public sealed class CloudSaveDocument
    {
        public string Json { get; set; }
        public long Revision { get; set; }
        public int SchemaVersion { get; set; }
        public string AppVersion { get; set; }
    }

    /// <summary>계정별 세이브 문서.</summary>
    public interface ICloudSaveStore
    {
        /// <summary>
        /// 없으면 null. <b>읽기에 실패하면 예외를 던진다</b> — "없다"와 "모른다"를 섞으면
        /// 통신이 끊긴 순간에 서버 세이브를 새로 덮게 된다.
        /// </summary>
        UniTask<CloudSaveDocument> ReadAsync(string userId, CancellationToken cancellation);

        /// <summary>
        /// 서버의 지금 리비전이 <paramref name="expectedRevision"/> 일 때만 쓴다(문서가 없으면 0).
        /// 그사이 다른 기기가 썼으면 false.
        /// </summary>
        UniTask<bool> TryWriteAsync(
            string userId, CloudSaveDocument document, long expectedRevision, CancellationToken cancellation);
    }
}
