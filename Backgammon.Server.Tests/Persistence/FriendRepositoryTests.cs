using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Persistence.Data;
using Backgammon.Server.Persistence.Repositories;

using static Backgammon.Server.Tests.Persistence.FriendRepositoryTestData;

namespace Backgammon.Server.Tests.Persistence
{
    [TestClass]
    public sealed class FriendRepositoryTests
    {
        [TestMethod]
        [TestCategory("Normal")]
        [DataRow(101, 22, 102)]
        [DataRow(102, 11, 101)]
        public async Task GetFriendProfileIdAsync_FindsFriendFromEitherSide(int profileId, int friendAccountId, int expectedProfileId)
        {
            var context = CreateContext();
            AddFriendship(context);
            var repository = new FriendRepository(() => context);

            Assert.AreEqual(expectedProfileId, await repository.GetFriendProfileIdAsync(profileId, friendAccountId));
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow(0)]
        [DataRow(-1)]
        public async Task GetFriendProfileIdAsync_InvalidFriendAccount_Throws(int friendAccountId)
        {
            var repository = new FriendRepository(() => CreateContext());

            await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(
                () => repository.GetFriendProfileIdAsync(101, friendAccountId));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task GetFriendProfileIdAsync_RequestingAccountMissing_Throws()
        {
            var context = CreateContext();
            AddFriendship(context);
            var repository = new FriendRepository(() => context);

            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(
                () => repository.GetFriendProfileIdAsync(999, 22));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task GetFriendProfileIdAsync_ExistingAccountsWithoutFriendship_Throws()
        {
            var repository = new FriendRepository(() => CreateContext());

            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(
                () => repository.GetFriendProfileIdAsync(101, 22));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task GetFriendProfileIdAsync_FriendProfileMissing_Throws()
        {
            var context = CreateContext();
            AddFriendship(context);
            context.Accounts.Single(account => account.IdAccountPK == 22).IdProfileFK = 0;
            var repository = new FriendRepository(() => context);

            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(
                () => repository.GetFriendProfileIdAsync(101, 22));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task GetFriendsAsync_ReturnsBothDirectionsWithoutDuplicatesOrSelf()
        {
            var context = CreateContext();
            AddFriendship(context);
            context.FriendShips.Add(new FriendShip { AccountOneId = 22, AccountTwoId = 33 });
            context.FriendShips.Add(new FriendShip { AccountOneId = 22, AccountTwoId = 11 });
            context.FriendShips.Add(new FriendShip { AccountOneId = 22, AccountTwoId = 22 });
            var repository = new FriendRepository(() => context);

            var friends = await repository.GetFriendsAsync(102);

            Assert.AreSequenceEqual(new[] { 11, 33 }, friends.Select(friend => friend.IdAccountPK),
                SequenceOrder.InAnyOrder);
        }

        [TestMethod]
        [TestCategory("Alternate")]
        [DataRow(103)]
        [DataRow(999)]
        public async Task GetFriendsAsync_NoMatchingFriendships_ReturnsEmpty(int profileId)
        {
            var context = CreateContext();
            AddFriendship(context);
            var repository = new FriendRepository(() => context);

            Assert.IsEmpty(await repository.GetFriendsAsync(profileId));
        }

        [TestMethod]
        [TestCategory("Normal")]
        [DataRow(101, 22)]
        [DataRow(102, 11)]
        public async Task RemoveFriendAsync_RemovesSameRelationshipFromEitherSide(int profileId, int otherAccountId)
        {
            var context = CreateContext();
            AddFriendship(context);
            context.FriendShips.Add(new FriendShip { AccountOneId = 22, AccountTwoId = 33 });
            var repository = new FriendRepository(() => context);

            await repository.RemoveFriendAsync(profileId, otherAccountId);

            FriendShip remaining = context.FriendShips.Single();
            Assert.AreEqual((22, 33, 1), (remaining.AccountOneId, remaining.AccountTwoId, context.Saves));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task RemoveFriendAsync_InvalidFriendAccount_Throws()
        {
            var repository = new FriendRepository(() => CreateContext());

            await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(() => repository.RemoveFriendAsync(101, 0));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task RemoveFriendAsync_UnknownRequestingAccount_Throws()
        {
            var repository = new FriendRepository(() => CreateContext());

            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => repository.RemoveFriendAsync(999, 22));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task RemoveFriendAsync_NoRelationship_Throws()
        {
            var repository = new FriendRepository(() => CreateContext());

            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => repository.RemoveFriendAsync(101, 22));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task RemoveFriendAsync_WriteFails_PropagatesStorageError()
        {
            var context = CreateContext();
            AddFriendship(context);
            context.SaveError = new DataException("Remove write failed.");
            var repository = new FriendRepository(() => context);

            await Assert.ThrowsExactlyAsync<DataException>(() => repository.RemoveFriendAsync(101, 22));
        }
    }
}
