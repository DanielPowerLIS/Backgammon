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
    public sealed class FriendRequestInboxRepositoryTests
    {
        [TestMethod]
        [TestCategory("Normal")]
        public async Task GetIncomingRequestsAsync_FiltersRecipientAndSortsByRequestId()
        {
            var context = CreateContext();
            AddRequest(context, 9, 11, 22);
            AddRequest(context, 2, 33, 22);
            AddRequest(context, 1, 22, 33);
            var repository = new FriendRepository(() => context);

            var requests = await repository.GetIncomingRequestsAsync(102);

            Assert.AreSequenceEqual(new[] { (2, 33), (9, 11) },
                requests.Select(request => (request.IdFriendRequestPK, request.Account.IdAccountPK)));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        [DataRow(101)]
        [DataRow(999)]
        public async Task GetIncomingRequestsAsync_NoIncomingRequests_ReturnsEmpty(int profileId)
        {
            var context = CreateContext();
            AddRequest(context, 7, 11, 22);
            var repository = new FriendRepository(() => context);

            Assert.IsEmpty(await repository.GetIncomingRequestsAsync(profileId));
        }

        [TestMethod]
        [TestCategory("Normal")]
        [DataRow(11, 22, 102)]
        [DataRow(22, 11, 101)]
        public async Task AcceptFriendRequestAsync_AddsCanonicalPairAndRemovesRequest(int sender, int receiver, int recipientProfile)
        {
            var context = CreateContext();
            AddRequest(context, 7, sender, receiver);
            var repository = new FriendRepository(() => context);

            await repository.AcceptFriendRequestAsync(recipientProfile, 7);

            FriendShip friendship = context.FriendShips.Single();
            Assert.AreEqual((11, 22, 0, 1, 1), (friendship.AccountOneId, friendship.AccountTwoId,
                context.FriendRequests.Count(), context.Saves, context.Commits));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public async Task AcceptFriendRequestAsync_AlreadyFriends_RejectsDuplicate()
        {
            var context = CreateContext();
            AddFriendship(context);
            AddRequest(context, 7, 11, 22);
            var repository = new FriendRepository(() => context);

            await Assert.ThrowsExactlyAsync<ArgumentException>(() => repository.AcceptFriendRequestAsync(102, 7));
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow(103, 7)]
        [DataRow(102, 8)]
        public async Task AcceptFriendRequestAsync_RequestUnavailableToRecipient_Throws(int recipientProfile, int requestId)
        {
            var context = CreateContext();
            AddRequest(context, 7, 11, 22);
            var repository = new FriendRepository(() => context);

            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(
                () => repository.AcceptFriendRequestAsync(recipientProfile, requestId));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task AcceptFriendRequestAsync_InvalidRequestId_Throws()
        {
            var repository = new FriendRepository(() => CreateContext());

            await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(
                () => repository.AcceptFriendRequestAsync(102, 0));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task AcceptFriendRequestAsync_WriteFails_DisposesWithoutCommitting()
        {
            var context = CreateContext();
            AddRequest(context, 7, 11, 22);
            context.SaveError = new DataException("Accept write failed.");
            var repository = new FriendRepository(() => context);

            try
            {
                await repository.AcceptFriendRequestAsync(102, 7);
            }
            catch (DataException)
            {
            }

            Assert.AreEqual((1, 0, 1, 1),
                (context.Saves, context.Commits, context.TransactionDisposals, context.Disposals));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task RejectFriendRequestAsync_RemovesOnlyTheChosenRequest()
        {
            var context = CreateContext();
            AddRequest(context, 7, 11, 22);
            AddRequest(context, 8, 33, 22);
            var repository = new FriendRepository(() => context);

            await repository.RejectFriendRequestAsync(102, 7);

            Assert.AreEqual((8, 0, 1), (context.FriendRequests.Single().IdFriendRequestPK,
                context.FriendShips.Count(), context.Saves));
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow(101, 7)]
        [DataRow(102, 8)]
        public async Task RejectFriendRequestAsync_RequestUnavailableToRecipient_Throws(int recipientProfile, int requestId)
        {
            var context = CreateContext();
            AddRequest(context, 7, 11, 22);
            var repository = new FriendRepository(() => context);

            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(
                () => repository.RejectFriendRequestAsync(recipientProfile, requestId));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task RejectFriendRequestAsync_InvalidRequestId_Throws()
        {
            var repository = new FriendRepository(() => CreateContext());

            await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(
                () => repository.RejectFriendRequestAsync(102, -1));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task RejectFriendRequestAsync_WriteFails_PropagatesStorageError()
        {
            var context = CreateContext();
            AddRequest(context, 7, 11, 22);
            context.SaveError = new DataException("Reject write failed.");
            var repository = new FriendRepository(() => context);

            await Assert.ThrowsExactlyAsync<DataException>(() => repository.RejectFriendRequestAsync(102, 7));
        }
    }
}
