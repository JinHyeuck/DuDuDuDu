using NUnit.Framework;
using OJ.Core;

namespace OJ.Core.Tests
{
    /// <summary>
    /// 저장 동기화 판단. 틀리면 유저의 진행도가 지워지는 자리라 갈래를 전부 잠근다.
    /// </summary>
    public sealed class CloudSyncRulesTests
    {
        private const string Uid = "user-a";
        private const int Schema = 1;

        private static CloudSyncLocal Local(string hash) =>
            new CloudSyncLocal { HasSave = hash != null, Hash = hash };

        private static CloudSyncRemote Remote(string hash, long revision = 1, int schema = Schema) =>
            new CloudSyncRemote { HasSave = hash != null, Hash = hash, Revision = revision, SchemaVersion = schema };

        private static CloudSyncMarker Marker(string hash, long revision, string uid = Uid) =>
            new CloudSyncMarker { UserId = uid, Hash = hash, Revision = revision };

        private static CloudSyncAction Decide(CloudSyncLocal local, CloudSyncRemote remote, CloudSyncMarker marker) =>
            CloudSyncRules.Decide(local, remote, marker, Uid, Schema);

        [Test]
        public void NotSignedIn_DoesNothing()
        {
            Assert.AreEqual(CloudSyncAction.None,
                CloudSyncRules.Decide(Local("a"), Remote(null), null, null, Schema));
        }

        [Test]
        public void EmptyServer_UploadsLocal()
        {
            Assert.AreEqual(CloudSyncAction.Upload, Decide(Local("a"), Remote(null), null));
        }

        [Test]
        public void NothingAnywhere_DoesNothing()
        {
            Assert.AreEqual(CloudSyncAction.None, Decide(Local(null), Remote(null), null));
        }

        [Test]
        public void NewInstall_DownloadsServer()
        {
            Assert.AreEqual(CloudSyncAction.Download, Decide(Local(null), Remote("a"), null));
        }

        [Test]
        public void UnreadableLocal_NeverUploads()
        {
            var local = new CloudSyncLocal { HasSave = true, Unreadable = true, Hash = "defaults" };

            Assert.AreEqual(CloudSyncAction.None, Decide(local, Remote(null), null));
            Assert.AreEqual(CloudSyncAction.None, Decide(local, Remote("a"), Marker("a", 1)));
        }

        [Test]
        public void NewerServerSchema_BlocksEverything()
        {
            var remote = Remote("b", 5, Schema + 1);

            Assert.AreEqual(CloudSyncAction.UpdateRequired, Decide(Local("a"), remote, Marker("a", 4)));
            Assert.AreEqual(CloudSyncAction.UpdateRequired, Decide(Local(null), remote, null));
        }

        [Test]
        public void SameContent_AlreadyRecorded_DoesNothing()
        {
            Assert.AreEqual(CloudSyncAction.None, Decide(Local("a"), Remote("a", 3), Marker("a", 3)));
        }

        [Test]
        public void SameContent_NotRecorded_OnlyMarks()
        {
            Assert.AreEqual(CloudSyncAction.MarkSynced, Decide(Local("a"), Remote("a", 3), null));
            Assert.AreEqual(CloudSyncAction.MarkSynced, Decide(Local("a"), Remote("a", 3), Marker("z", 2)));
        }

        [Test]
        public void OnlyLocalChanged_Uploads()
        {
            Assert.AreEqual(CloudSyncAction.Upload, Decide(Local("b"), Remote("a", 3), Marker("a", 3)));
        }

        [Test]
        public void OnlyServerChanged_Downloads()
        {
            Assert.AreEqual(CloudSyncAction.Download, Decide(Local("a"), Remote("b", 4), Marker("a", 3)));
        }

        [Test]
        public void BothChanged_Conflicts()
        {
            Assert.AreEqual(CloudSyncAction.Conflict, Decide(Local("b"), Remote("c", 4), Marker("a", 3)));
        }

        [Test]
        public void NeverSynced_AndDifferent_Conflicts()
        {
            Assert.AreEqual(CloudSyncAction.Conflict, Decide(Local("a"), Remote("b"), null));
        }

        /// <summary>다른 계정에서 맞춘 기록으로 이 계정의 세이브를 덮으면 안 된다.</summary>
        [Test]
        public void MarkerOfAnotherAccount_IsIgnored()
        {
            Assert.AreEqual(CloudSyncAction.Conflict,
                Decide(Local("b"), Remote("a", 3), Marker("a", 3, "user-b")));
        }

        [Test]
        public void Marker_RoundTrips_AndBrokenTextIsNull()
        {
            CloudSyncMarker back = CloudSyncMarker.Parse(Marker("a", 7).ToJson());

            Assert.AreEqual(Uid, back.UserId);
            Assert.AreEqual(7, back.Revision);
            Assert.AreEqual("a", back.Hash);
            Assert.IsNull(CloudSyncMarker.Parse("{깨짐"));
            Assert.IsNull(CloudSyncMarker.Parse(""));
        }

        [Test]
        public void Hash_IgnoresLineEndings_AndSeesContent()
        {
            Assert.AreEqual(CloudSyncRules.HashOf("{\r\n}"), CloudSyncRules.HashOf("{\n}"));
            Assert.AreNotEqual(CloudSyncRules.HashOf("{\"a\":1}"), CloudSyncRules.HashOf("{\"a\":2}"));
            Assert.IsNull(CloudSyncRules.HashOf(null));
        }
    }
}
