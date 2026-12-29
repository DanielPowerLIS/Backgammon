using System;
using System.Collections.Generic;
using System.Data.Entity.Core;
using System.Data.Entity.Infrastructure;
using System.Data.Entity.Validation;
using System.Linq;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.Services.Implementations;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;

using AccountRecord = Backgammon.Server.Persistence.Data.Account;
using AvatarRecord = Backgammon.Server.Persistence.Data.Avatar;
using ProfileRecord = Backgammon.Server.Persistence.Data.Profile;

namespace Backgammon.Server.Tests.Services.Implementations
{
    [TestClass]
    public sealed class ProfileRepositoryFlowTests
    {
        private const int OwnProfile = 950100;
        private const int FriendProfile = 950101;
        private const int FriendAccount = 71;
        private readonly PlayerSessionManager _sessions = new PlayerSessionManager();
        private readonly ProfileRepositoryStub _profiles = new ProfileRepositoryStub();
        private readonly FriendRepositoryStub _friends = new FriendRepositoryStub();
        private ProfileService _service;
        private string _sessionId;
        private (int Own, int Friend) _friendLookup;
        private int _profileRead;

        public enum ReadOperation { Profile, FriendProfile, Avatars }

        public enum RelationshipFailure { BadIdentifier, MissingFriendship, StoreUnavailable }

        public enum StorageFailure { EntityFailure, WriteFailure, ValidationFailure }

        [TestInitialize]
        public void OpenProfile()
        {
            _sessionId = _sessions.CreateSession(OwnProfile, "Profile reader").SessionId;
            _friends.ReadFriendProfileId = ResolveFriend;
            _profiles.ReadProfile = RememberProfileRead;
            _service = new ProfileService(_profiles, _friends);
        }

        [TestCleanup]
        public void CloseProfile()
        {
            _sessions.RemoveSession(_sessionId);
        }

        [TestMethod]
        [DataRow(false, false)]
        [DataRow(false, true)]
        [DataRow(true, false)]
        [DataRow(true, true)]
        public void GetProfile_MapsCorrectProfileAndKeepsOptionalAvatar(bool friend, bool hasAvatar)
        {
            ProfileRecord CreateRecord(int id)
            {
                _profileRead = id;
                return new ProfileRecord
                {
                    Points = id == OwnProfile ? 90 : 15,
                    Avatar = hasAvatar ? new AvatarRecord { IdAvatarPK = 3, AvailableAvatar = new byte[] { 5 } } : null
                };
            }
            _profiles.ReadProfile = CreateRecord;

            PlayerProfile data = ReadProfile(friend);

            var lookup = friend ? (OwnProfile, FriendAccount) : (0, 0);
            Assert.AreEqual((lookup, friend ? FriendProfile : OwnProfile, friend ? 15 : 90, hasAvatar ? (int?)3 : null),
                (_friendLookup, _profileRead, data.Points, data.Avatar?.AvatarId));
        }

        [TestMethod]
        [DataRow(RelationshipFailure.BadIdentifier, ErrorCodes.InvalidRequest)]
        [DataRow(RelationshipFailure.MissingFriendship, ErrorCodes.AccessDenied)]
        [DataRow(RelationshipFailure.StoreUnavailable, ErrorCodes.ServiceUnavailable)]
        public void GetFriendProfile_WhenRelationshipCannotBeResolved_DoesNotReadPrivateProfile(
            RelationshipFailure failure, string expected)
        {
            _friends.ReadFriendProfileId = (own, friend) => throw RelationshipError(failure);

            string code = Fault(() => _service.GetFriendProfile(_sessionId, FriendAccount));

            Assert.AreEqual((expected, 0), (code, _profileRead));
        }

        [TestMethod]
        public void GetFriendProfile_AuthorizedFriendRecordMissing_ReturnsProfileNotFound()
        {
            string code = Fault(() => _service.GetFriendProfile(_sessionId, FriendAccount));

            Assert.AreEqual((ErrorCodes.ProfileNotFound, (OwnProfile, FriendAccount), FriendProfile),
                (code, _friendLookup, _profileRead));
        }

        [TestMethod]
        public void GetProfile_WithBlankAccountCode_UsesEmptyCodeButKeepsRegistrationDate()
        {
            var date = new DateTime(2025, 5, 20);
            var record = new ProfileRecord();
            record.Accounts.Add(new AccountRecord { RegistrationDate = date, AccountCode = "  " });
            _profiles.ReadProfile = id => record;

            PlayerProfile data = _service.GetPlayerProfile(_sessionId);

            Assert.AreEqual((string.Empty, date), (data.AccountCode, data.RegistrationDate));
        }

        [TestMethod]
        [DataRow(ReadOperation.Profile)]
        [DataRow(ReadOperation.FriendProfile)]
        [DataRow(ReadOperation.Avatars)]
        public void ReadProfileData_WhenEntityStoreFails_ReturnsServiceUnavailable(ReadOperation operation)
        {
            var error = new EntityException("Profile storage unavailable.");
            _profiles.ReadProfile = id => throw error;
            _profiles.ReadAvatars = () => throw error;

            string code = Fault(() => Read(operation));

            Assert.AreEqual(ErrorCodes.ServiceUnavailable, code);
        }

        [TestMethod]
        public void ListAvatars_EmptyCatalog_ReturnsEmptyList()
        {
            _profiles.ReadAvatars = () => new List<AvatarRecord>();

            List<Avatar> avatars = _service.GetAvailableAvatars(_sessionId);

            Assert.IsEmpty(avatars);
        }

        [TestMethod]
        public void ListAvatars_WithSeveralImages_KeepsImagePairedWithItsId()
        {
            _profiles.ReadAvatars = () => new List<AvatarRecord>
            {
                new AvatarRecord { IdAvatarPK = 6, AvailableAvatar = new byte[] { 9 } },
                new AvatarRecord { IdAvatarPK = 4, AvailableAvatar = new byte[] { 2 } }
            };

            var values = _service.GetAvailableAvatars(_sessionId).Select(avatar => (avatar.AvatarId, avatar.ImageBytes[0]));

            Assert.AreSequenceEqual(new[] { (6, (byte)9), (4, (byte)2) }, values);
        }

        [TestMethod]
        public void ListAvatars_WithMissingCatalogEntry_UsesDefaultAvatarData()
        {
            _profiles.ReadAvatars = () => new List<AvatarRecord> { null };

            Avatar avatar = _service.GetAvailableAvatars(_sessionId).Single();

            Assert.AreEqual((0, (byte[])null), (avatar.AvatarId, avatar.ImageBytes));
        }

        [TestMethod]
        [DataRow(false, "Ready to play.")]
        [DataRow(false, "")]
        [DataRow(true, null)]
        public void UpdateProfile_ForwardsSelectedAvatarOrDescriptionToOwnRecord(bool avatar, string description)
        {
            (int Profile, int Avatar, string Description) write = default;
            _profiles.SetAvatar = (id, selected) => write = (id, selected, null);
            _profiles.SetDescription = (id, value) => write = (id, 0, value);

            Write(avatar, _sessionId, description);

            Assert.AreEqual((OwnProfile, avatar ? 7 : 0, description), write);
        }

        [TestMethod]
        [DataRow(true, StorageFailure.EntityFailure)]
        [DataRow(true, StorageFailure.WriteFailure)]
        [DataRow(true, StorageFailure.ValidationFailure)]
        [DataRow(false, StorageFailure.EntityFailure)]
        [DataRow(false, StorageFailure.WriteFailure)]
        [DataRow(false, StorageFailure.ValidationFailure)]
        public void UpdateProfile_WhenStorageRejectsWrite_ReturnsServiceUnavailable(bool avatar, StorageFailure failure)
        {
            Exception error = StorageError(failure);
            _profiles.SetAvatar = (profile, selected) => throw error;
            _profiles.SetDescription = (profile, value) => throw error;

            string code = Fault(() => Write(avatar, _sessionId, "Ready."));

            Assert.AreEqual(ErrorCodes.ServiceUnavailable, code);
        }

        [TestMethod]
        [DataRow(true, null)]
        [DataRow(true, " ")]
        [DataRow(true, "expired-profile-session")]
        [DataRow(false, null)]
        [DataRow(false, " ")]
        [DataRow(false, "expired-profile-session")]
        public void UpdateProfile_InvalidSession_RejectsBeforeCallingRepository(bool avatar, string session)
        {
            _profiles.SetAvatar = (profile, selected) => throw new InvalidOperationException("Unexpected avatar write.");
            _profiles.SetDescription = (profile, value) => throw new InvalidOperationException("Unexpected description write.");

            string code = Fault(() => Write(avatar, session, "Ready."));

            Assert.AreEqual(ErrorCodes.SessionExpired, code);
        }

        private PlayerProfile ReadProfile(bool friend)
        {
            return friend ? _service.GetFriendProfile(_sessionId, FriendAccount) : _service.GetPlayerProfile(_sessionId);
        }

        private int ResolveFriend(int own, int friend)
        {
            _friendLookup = (own, friend);
            return FriendProfile;
        }

        private ProfileRecord RememberProfileRead(int id)
        {
            _profileRead = id;
            return null;
        }

        private void Read(ReadOperation operation)
        {
            if (operation == ReadOperation.Avatars)
            {
                _service.GetAvailableAvatars(_sessionId);
            }
            else
            {
                ReadProfile(operation == ReadOperation.FriendProfile);
            }
        }

        private void Write(bool avatar, string session, string description)
        {
            if (avatar)
            {
                _service.ChangeAvatar(session, 7);
            }
            else
            {
                _service.UpdateDescription(session, description);
            }
        }

        private static string Fault(Action operation)
        {
            return ServiceFaultCode.Read<PlayerProfileFault>(operation, fault => fault.ErrorCode);
        }

        private static Exception StorageError(StorageFailure failure)
        {
            switch (failure)
            {
                case StorageFailure.EntityFailure: return new EntityException("Profile storage unavailable.");
                case StorageFailure.WriteFailure: return new DbUpdateException();
                case StorageFailure.ValidationFailure: return new DbEntityValidationException();
                default: throw new ArgumentOutOfRangeException(nameof(failure));
            }
        }

        private static Exception RelationshipError(RelationshipFailure failure)
        {
            switch (failure)
            {
                case RelationshipFailure.BadIdentifier: return new ArgumentException();
                case RelationshipFailure.MissingFriendship: return new KeyNotFoundException();
                case RelationshipFailure.StoreUnavailable: return new EntityException("Friendship storage unavailable.");
                default: throw new ArgumentOutOfRangeException(nameof(failure));
            }
        }
    }
}
