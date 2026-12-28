using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.ProfileReference;
using Backgammon.Client.Views.Models;
using Backgammon.Client.Views.Pages;

namespace Backgammon.Client.Tests.Views.Pages
{
    [STATestClass]
    [DoNotParallelize]
    public sealed class AvatarsTests
    {
        private const string SessionId = "avatar-test-session";
        private const int AvatarId = 7;

        [TestInitialize]
        public void PrepareView()
        {
            WpfTestApplication.LoadResources();
            PlayerSessionContext.SaveSession(new PlayerSession { SessionId = SessionId });
        }

        [TestCleanup]
        public void ClearSession()
        {
            PlayerSessionContext.ClearSession();
        }

        [TestMethod]
        public void LoadAvatarsAsync_ValidImages_BindsAllOptionsInServiceOrder()
        {
            var images = new[] { CreateAvatar(AvatarId), CreateAvatar(AvatarId + 1) };
            Avatars page = CreatePage(images);

            Load(page);

            int[] ids = page.listBoxAvatars.Items.Cast<AvatarOption>().Select(option => option.Id).ToArray();
            CollectionAssert.AreEqual(new[] { AvatarId, AvatarId + 1 }, ids);
        }

        [TestMethod]
        public void LoadAvatarsAsync_SecondSnapshot_ReplacesPriorOptions()
        {
            var snapshots = new Queue<Task<Avatar[]>>();
            snapshots.Enqueue(Task.FromResult(new[] { CreateAvatar(AvatarId) }));
            snapshots.Enqueue(Task.FromResult(new[] { CreateAvatar(AvatarId + 1) }));
            var page = new Avatars(session => snapshots.Dequeue(), IgnoreChange);
            Load(page);

            Load(page);

            CollectionAssert.AreEqual(new[] { AvatarId + 1 }, page.AvailableAvatars.Select(item => item.Id).ToArray());
        }

        [TestMethod]
        [DataRow("missing")]
        [DataRow("invalid-id")]
        [DataRow("missing-data")]
        [DataRow("empty-data")]
        public void LoadAvatarsAsync_IncompleteOption_SkipsItAndKeepsValidOption(string error)
        {
            Avatar invalid = null;
            switch (error)
            {
                case "invalid-id":
                    invalid = CreateAvatar(0);
                    break;
                case "missing-data":
                    invalid = new Avatar { AvatarId = AvatarId + 1 };
                    break;
                case "empty-data":
                    invalid = new Avatar { AvatarId = AvatarId + 1, ImageBytes = Array.Empty<byte>() };
                    break;
            }
            Avatars page = CreatePage(new[] { invalid, CreateAvatar(AvatarId) });

            Load(page);

            CollectionAssert.AreEqual(new[] { AvatarId }, page.AvailableAvatars.Select(item => item.Id).ToArray());
        }

        [TestMethod]
        public void LoadAvatarsAsync_NoSession_DoesNotRequestOptions()
        {
            PlayerSessionContext.ClearSession();
            var requestedSessions = new List<string>();
            Task<Avatar[]> GetAvatars(string session)
            {
                requestedSessions.Add(session);
                return Task.FromResult(Array.Empty<Avatar>());
            }
            var page = new Avatars(GetAvatars, IgnoreChange);

            Load(page);

            Assert.HasCount(0, requestedSessions);
        }

        [TestMethod]
        public void LoadAvatarsAsync_RefreshTimesOut_PreservesVisibleOptions()
        {
            var snapshots = new Queue<Task<Avatar[]>>();
            snapshots.Enqueue(Task.FromResult(new[] { CreateAvatar(AvatarId) }));
            snapshots.Enqueue(Task.FromException<Avatar[]>(new TimeoutException("Simulated avatar timeout.")));
            var page = new Avatars(session => snapshots.Dequeue(), IgnoreChange);
            Load(page);

            Load(page);

            CollectionAssert.AreEqual(new[] { AvatarId }, page.AvailableAvatars.Select(item => item.Id).ToArray());
        }

        [TestMethod]
        public void SaveAvatarAsync_ChangeInProgress_DisablesSelectionUntilServiceResponds()
        {
            var completion = new TaskCompletionSource<bool>();
            var changes = new List<(string SessionId, int AvatarId)>();
            Task<bool> Save(string session, int avatar)
            {
                changes.Add((session, avatar));
                return completion.Task;
            }
            var page = new Avatars(session => Task.FromResult(Array.Empty<Avatar>()), Save);
            Load(page);

            Task pending = DispatcherWait.StartTask(() => page.SaveAvatarAsync(AvatarId));
            bool enabledWhileSaving = page.listBoxAvatars.IsEnabled;
            completion.SetResult(true);
            DispatcherWait.Until(() => pending.IsCompleted);
            pending.GetAwaiter().GetResult();

            Assert.AreEqual((false, true, 1, (SessionId, AvatarId)),
                (enabledWhileSaving, page.listBoxAvatars.IsEnabled, changes.Count, changes.Single()));
        }

        private static void Load(Avatars page)
        {
            page.LoadAvatarsAsync().GetAwaiter().GetResult();
        }

        private static Avatars CreatePage(Avatar[] options)
        {
            return new Avatars(session => Task.FromResult(options), IgnoreChange);
        }

        private static Avatar CreateAvatar(int id)
        {
            return new Avatar { AvatarId = id, ImageBytes = AvatarImageTestData.CreatePng() };
        }

        private static Task<bool> IgnoreChange(string session, int avatar)
        {
            return Task.FromResult(false);
        }
    }
}
