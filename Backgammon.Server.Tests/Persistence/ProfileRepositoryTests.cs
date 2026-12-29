using System.Data;
using System.Linq;
using System.Threading.Tasks;

using Backgammon.Server.Persistence.Data;
using Backgammon.Server.Persistence.Repositories;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Backgammon.Server.Tests.Persistence
{
    [TestClass]
    public sealed class ProfileRepositoryTests
    {
        [TestMethod]
        [TestCategory("Normal")]
        public async Task GetAllProfilesAsync_ReturnsEveryStoredProfile()
        {
            var context = CreateContext();
            var repository = new ProfileRepository(() => context);

            var profiles = await repository.GetAllProfilesAsync();

            Assert.AreSequenceEqual(new[] { 101, 102 }, profiles.Select(profile => profile.IdProfilePK),
                SequenceOrder.InAnyOrder);
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public async Task GetAllProfilesAsync_NoProfiles_ReturnsEmpty()
        {
            var context = new InMemoryDataContext();
            var repository = new ProfileRepository(() => context);

            Assert.IsEmpty(await repository.GetAllProfilesAsync());
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task GetFullProfileAsync_ExistingProfile_ReturnsAssociatedData()
        {
            var context = CreateContext();
            var repository = new ProfileRepository(() => context);

            Profile profile = await repository.GetFullProfileAsync(101);

            Assert.AreEqual((101, 201, 11),
                (profile.IdProfilePK, profile.Avatar.IdAvatarPK, profile.Accounts.Single().IdAccountPK));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public async Task GetFullProfileAsync_UnknownProfile_ReturnsNull()
        {
            var context = CreateContext();
            var repository = new ProfileRepository(() => context);

            Assert.IsNull(await repository.GetFullProfileAsync(999));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task GetAvatarsAsync_ReturnsAvailableAvatars()
        {
            var context = CreateContext();
            var repository = new ProfileRepository(() => context);

            var avatars = await repository.GetAvatarsAsync();

            Assert.AreSequenceEqual(new[] { 201, 202, 203 }, avatars.Select(avatar => avatar.IdAvatarPK),
                SequenceOrder.InAnyOrder);
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public async Task GetAvatarsAsync_NoAvatars_ReturnsEmpty()
        {
            var context = new InMemoryDataContext();
            var repository = new ProfileRepository(() => context);

            Assert.IsEmpty(await repository.GetAvatarsAsync());
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task ChangeAvatarAsync_ExistingProfile_WritesOnlySelectedProfile()
        {
            var context = CreateContext();
            var repository = new ProfileRepository(() => context);

            await repository.ChangeAvatarAsync(101, 203);

            Assert.AreEqual((203, 202, 1),
                (context.Profiles.First().IdAvatarFK, context.Profiles.Last().IdAvatarFK, context.Saves));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public async Task ChangeAvatarAsync_UnknownProfile_DoesNotWrite()
        {
            var context = CreateContext();
            var repository = new ProfileRepository(() => context);

            await repository.ChangeAvatarAsync(999, 202);

            Assert.AreEqual(0, context.Saves);
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task ChangeAvatarAsync_WriteFails_PropagatesStorageError()
        {
            var context = CreateContext();
            context.SaveError = new DataException("Avatar write failed.");
            var repository = new ProfileRepository(() => context);

            await Assert.ThrowsExactlyAsync<DataException>(() => repository.ChangeAvatarAsync(101, 202));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task UpdateDescriptionAsync_ExistingProfile_PersistsDescription()
        {
            var context = CreateContext();
            var repository = new ProfileRepository(() => context);

            await repository.UpdateDescriptionAsync(101, "Ready for a match");

            Assert.AreEqual(("Ready for a match", 1), (context.Profiles.First().Description, context.Saves));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public async Task UpdateDescriptionAsync_EmptyDescription_ClearsPreviousText()
        {
            var context = CreateContext();
            var repository = new ProfileRepository(() => context);

            await repository.UpdateDescriptionAsync(101, string.Empty);

            Assert.AreEqual(string.Empty, context.Profiles.First().Description);
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public async Task UpdateDescriptionAsync_UnknownProfile_DoesNotWrite()
        {
            var context = CreateContext();
            var repository = new ProfileRepository(() => context);

            await repository.UpdateDescriptionAsync(999, "Ready for a match");

            Assert.AreEqual(0, context.Saves);
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task UpdateDescriptionAsync_WriteFails_PropagatesStorageError()
        {
            var context = CreateContext();
            context.SaveError = new DataException("Description write failed.");
            var repository = new ProfileRepository(() => context);

            await Assert.ThrowsExactlyAsync<DataException>(
                () => repository.UpdateDescriptionAsync(101, "Ready for a match"));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public void GetAvatarBytes_AvatarFound_ReturnsTheStoredBytes()
        {
            var context = CreateContext();
            var repository = new ProfileRepository(() => context);

            Assert.AreSequenceEqual(new byte[] { 1, 3, 5 }, repository.GetAvatarBytes(101));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        [DataRow(102)]
        [DataRow(999)]
        public void GetAvatarBytes_BytesUnavailable_ReturnsEmpty(int profileId)
        {
            var context = CreateContext();
            var repository = new ProfileRepository(() => context);

            Assert.IsEmpty(repository.GetAvatarBytes(profileId));
        }

        private static InMemoryDataContext CreateContext()
        {
            var context = new InMemoryDataContext();
            var firstAvatar = new Avatar { IdAvatarPK = 201, AvailableAvatar = new byte[] { 1, 3, 5 } };
            var secondAvatar = new Avatar { IdAvatarPK = 202 };
            context.Avatars.Add(firstAvatar);
            context.Avatars.Add(secondAvatar);
            context.Avatars.Add(new Avatar { IdAvatarPK = 203 });
            var firstProfile = new Profile
            {
                IdProfilePK = 101,
                IdAvatarFK = 201,
                Avatar = firstAvatar,
                Description = "Available"
            };
            firstProfile.Accounts.Add(new Account { IdAccountPK = 11, IdProfileFK = 101 });
            context.Profiles.Add(firstProfile);
            context.Profiles.Add(new Profile { IdProfilePK = 102, IdAvatarFK = 202, Avatar = secondAvatar });
            return context;
        }
    }
}
