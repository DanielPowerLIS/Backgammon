using System;
using System.Collections.Generic;
using System.Data.Entity.Infrastructure;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Persistence.Repositories.InterfacesRepositories;
using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.Services.Implementations;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;

using ProfileRecord = Backgammon.Server.Persistence.Data.Profile;
using AccountRecord = Backgammon.Server.Persistence.Data.Account;
using AvatarRecord = Backgammon.Server.Persistence.Data.Avatar;

namespace Backgammon.Server.Tests.Services.Implementations
{
    [TestClass]
    public sealed class ProfileServiceTests
    {
        private readonly ProfileService _service = new ProfileService();
        private readonly PlayerSessionManager _sessions = new PlayerSessionManager();
        private readonly ProfileRepositoryStub _profiles = new ProfileRepositoryStub();
        private readonly FriendRepositoryStub _friends = new FriendRepositoryStub();
        private const int ProfileId = 920072;
        private string _sessionId;

        [TestCleanup]
        public void ClearProfileSession()
        {
            _sessions.RemoveSession(_sessionId);
        }

        [TestMethod]
        public void GetPlayerProfile_WithStoredAccount_TrimsAccountCodeAndMapsStats()
        {
            ProfileService service = OpenProfileSession();
            var date = new DateTime(2026, 1, 1);
            var record = new ProfileRecord { Points = 70, Wins = 4, Description = "Ready." };
            record.Accounts.Add(new AccountRecord { AccountCode = "PLAYER01  ", RegistrationDate = date });
            _profiles.ReadProfile = id => id == ProfileId ? record : null;

            PlayerProfile result = service.GetPlayerProfile(_sessionId);

            Assert.AreEqual(("PLAYER01", date, 70, 4, "Ready."),
                (result.AccountCode, result.RegistrationDate, result.Points, result.Wins, result.Description));
        }

        [TestMethod]
        public void GetPlayerProfile_AccountHasNoProfile_ReturnsProfileNotFound()
        {
            ProfileService service = OpenProfileSession();
            _profiles.ReadProfile = id => null;

            string code = ReadFault(() => service.GetPlayerProfile(_sessionId));

            Assert.AreEqual(ErrorCodes.ProfileNotFound, code);
        }

        [TestMethod]
        public void GetFriendProfile_WithoutFriendship_DeniesAccessBeforeFetchingProfile()
        {
            ProfileService service = OpenProfileSession();
            _friends.ReadFriendProfileId = (profile, friend) => throw new KeyNotFoundException();

            string code = ReadFault(() => service.GetFriendProfile(_sessionId, 100));

            Assert.AreEqual(ErrorCodes.AccessDenied, code);
        }

        [TestMethod]
        public void GetAvailableAvatars_StoredAvatar_MapsIdAndImageBytes()
        {
            ProfileService service = OpenProfileSession();
            byte[] image = { 1, 2, 3 };
            _profiles.ReadAvatars = () => new List<AvatarRecord>
            {
                new AvatarRecord { IdAvatarPK = 5, AvailableAvatar = image }
            };

            List<Avatar> result = service.GetAvailableAvatars(_sessionId);

            Assert.AreEqual((1, 5, image), (result.Count, result[0].AvatarId, result[0].ImageBytes));
        }

        [TestMethod]
        public void ChangeAvatar_CurrentSession_UpdatesRequestedAvatarForOwnProfile()
        {
            ProfileService service = OpenProfileSession();
            (int Profile, int Avatar) sent = default;
            _profiles.SetAvatar = (profile, avatar) => sent = (profile, avatar);

            service.ChangeAvatar(_sessionId, 5);

            Assert.AreEqual((ProfileId, 5), sent);
        }

        [TestMethod]
        public void UpdateDescription_WhenStorageFails_ReturnsServiceUnavailable()
        {
            ProfileService service = OpenProfileSession();
            _profiles.SetDescription = (profile, description) => throw new DbUpdateException();

            string code = ReadFault(() => service.UpdateDescription(_sessionId, "Ready."));

            Assert.AreEqual(ErrorCodes.ServiceUnavailable, code);
        }

        private ProfileService OpenProfileSession()
        {
            _sessionId = _sessions.CreateSession(ProfileId, "Rosa").SessionId;
            return new ProfileService(_profiles, _friends);
        }

        private static string ReadFault(Action operation)
        {
            return ServiceFaultCode.Read<PlayerProfileFault>(operation, fault => fault.ErrorCode);
        }

        private sealed class ProfileRepositoryStub : IProfileRepository
        {
            public Func<int, ProfileRecord> ReadProfile { get; set; }
            public Func<List<AvatarRecord>> ReadAvatars { get; set; }
            public Action<int, int> SetAvatar { get; set; }
            public Action<int, string> SetDescription { get; set; }

            public Task<List<ProfileRecord>> GetAllProfilesAsync()
            {
                throw new NotSupportedException();
            }

            public Task<ProfileRecord> GetFullProfileAsync(int profileId)
            {
                return Task.FromResult(ReadProfile(profileId));
            }

            public Task<List<AvatarRecord>> GetAvatarsAsync()
            {
                return Task.FromResult(ReadAvatars());
            }

            public Task ChangeAvatarAsync(int profileId, int avatarId)
            {
                SetAvatar(profileId, avatarId);
                return Task.CompletedTask;
            }

            public Task UpdateDescriptionAsync(int profileId, string description)
            {
                SetDescription(profileId, description);
                return Task.CompletedTask;
            }

            public byte[] GetAvatarBytes(int profileId)
            {
                throw new NotSupportedException();
            }
        }

        [TestMethod]
        public void GetPlayerProfile_UnknownSession_ReturnsSessionExpired()
        {
            string unknownSessionId = Guid.NewGuid().ToString();

            string code = ServiceFaultCode.Read<PlayerProfileFault>(
                () => _service.GetPlayerProfile(unknownSessionId),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.SessionExpired, code);
        }

        [TestMethod]
        public void GetFriendProfile_AccountIdIsZero_ReturnsInvalidRequest()
        {
            const int ownProfileId = 910002;
            const int invalidFriendAccountId = 0;
            var sessions = new PlayerSessionManager();
            PlayerSession session = sessions.CreateSession(ownProfileId, "ProfileTestPlayer");
            string sessionId = session.SessionId;

            try
            {
                string code = ServiceFaultCode.Read<PlayerProfileFault>(
                    () => _service.GetFriendProfile(sessionId, invalidFriendAccountId),
                    detail => detail.ErrorCode);

                Assert.AreEqual(ErrorCodes.InvalidRequest, code);
            }
            finally
            {
                sessions.RemoveSession(sessionId);
            }
        }

        [TestMethod]
        public void ChangeAvatar_BlankSession_ReturnsSessionExpired()
        {
            const int avatarId = 1;

            string code = ServiceFaultCode.Read<PlayerProfileFault>(
                () => _service.ChangeAvatar(string.Empty, avatarId),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.SessionExpired, code);
        }

        [TestMethod]
        public void UpdateDescription_MissingSession_ReturnsSessionExpired()
        {
            string code = ServiceFaultCode.Read<PlayerProfileFault>(
                () => _service.UpdateDescription(null, "Ready for a match."),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.SessionExpired, code);
        }
    }
}
