using System;
using System.ServiceModel;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Communication;
using Backgammon.Client.Controllers.Profile;
using Backgammon.Client.ProfileReference;

using ProfileData = Backgammon.Client.ProfileReference.PlayerProfile;

namespace Backgammon.Client.Tests.Controllers.Profile
{
    [TestClass]
    public sealed class ProfileControllerTests
    {
        private const string Session = "profile-session";
        private const int Friend = 75;
        private const int AvatarId = 4;
        private const string Description = "Ready to play.";
        private readonly Client _client = new Client();

        public enum Operation { Own, Friend, Avatars, ChangeAvatar, UpdateDescription }

        [TestMethod]
        [DataRow(Operation.Own)]
        [DataRow(Operation.Friend)]
        [DataRow(Operation.Avatars)]
        [DataRow(Operation.ChangeAvatar)]
        [DataRow(Operation.UpdateDescription)]
        public async Task ProfileOperation_ForwardsExactArgumentsAndPreservesServerData(Operation operation)
        {
            var controller = new ProfileController(_client);

            object result = await Execute(controller, operation);

            Assert.AreEqual((ExpectedRequest(operation), ExpectedReply(operation), 1),
                (_client.Request, result, _client.Calls));
        }

        [TestMethod]
        [DataRow(Operation.Own)]
        [DataRow(Operation.Friend)]
        [DataRow(Operation.Avatars)]
        [DataRow(Operation.ChangeAvatar)]
        [DataRow(Operation.UpdateDescription)]
        public async Task ProfileOperation_WhenServiceRejectsRequest_PropagatesOriginalFault(Operation operation)
        {
            var fault = new FaultException<PlayerProfileFault>(new PlayerProfileFault());
            _client.Error = fault;
            var controller = new ProfileController(_client);
            FaultException<PlayerProfileFault> actual = null;

            try
            {
                await Execute(controller, operation);
            }
            catch (FaultException<PlayerProfileFault> error)
            {
                actual = error;
            }

            Assert.AreEqual((ExpectedRequest(operation), fault, 1), (_client.Request, actual, _client.Calls));
        }

        private static async Task<object> Execute(ProfileController controller, Operation operation)
        {
            switch (operation)
            {
                case Operation.Own: return await controller.GetPlayerProfileAsync(Session);
                case Operation.Friend: return await controller.GetFriendProfileAsync(Session, Friend);
                case Operation.Avatars: return await controller.GetAvailableAvatarsAsync(Session);
                case Operation.ChangeAvatar: return await controller.ChangeAvatarAsync(Session, AvatarId);
                case Operation.UpdateDescription: return await controller.UpdateDescriptionAsync(Session, Description);
                default: throw new ArgumentOutOfRangeException(nameof(operation));
            }
        }

        private object ExpectedReply(Operation operation)
        {
            switch (operation)
            {
                case Operation.Own: return _client.Own;
                case Operation.Friend: return _client.Friend;
                case Operation.Avatars: return _client.Avatars;
                default: return true;
            }
        }

        private static (Operation Operation, string Session, int Id, string Text) ExpectedRequest(Operation operation)
        {
            switch (operation)
            {
                case Operation.Friend: return (operation, Session, Friend, null);
                case Operation.ChangeAvatar: return (operation, Session, AvatarId, null);
                case Operation.UpdateDescription: return (operation, Session, 0, Description);
                default: return (operation, Session, 0, null);
            }
        }

        private sealed class Client : IProfileClient
        {
            public ProfileData Own { get; } = new ProfileData { Points = 23 };
            public ProfileData Friend { get; } = new ProfileData { Points = 54 };
            public Avatar[] Avatars { get; } = new[] { new Avatar { AvatarId = 4 } };
            public Exception Error { get; set; }
            public int Calls { get; private set; }
            public (Operation Operation, string Session, int Id, string Text) Request { get; private set; }

            public Task<ProfileData> GetPlayerProfileAsync(string session) =>
                Record(Operation.Own, session, 0, null, Own);

            public Task<ProfileData> GetFriendProfileAsync(string session, int friend) =>
                Record(Operation.Friend, session, friend, null, Friend);

            public Task<Avatar[]> GetAvailableAvatarsAsync(string session) =>
                Record(Operation.Avatars, session, 0, null, Avatars);

            public Task ChangeAvatarAsync(string session, int avatarId) =>
                Record(Operation.ChangeAvatar, session, avatarId, null, true);

            public Task UpdateDescriptionAsync(string session, string description) =>
                Record(Operation.UpdateDescription, session, 0, description, true);

            private Task<T> Record<T>(Operation operation, string session, int id, string text, T result)
            {
                Request = (operation, session, id, text);
                Calls++;
                return Error == null ? Task.FromResult(result) : Task.FromException<T>(Error);
            }
        }
    }
}
