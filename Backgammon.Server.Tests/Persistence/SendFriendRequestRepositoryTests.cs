using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Persistence.Data;
using Backgammon.Server.Persistence.Repositories;
using Backgammon.Server.SupportServices;
using Backgammon.Server.SupportServices.Exceptions;

using static Backgammon.Server.Tests.Persistence.FriendRepositoryTestData;

namespace Backgammon.Server.Tests.Persistence
{
    [TestClass]
    public sealed class SendFriendRequestRepositoryTests
    {
        [TestMethod]
        [TestCategory("Normal")]
        [DataRow(true, " leo@example.test ")]
        [DataRow(false, " leocode1 ")]
        public async Task SendFriendRequestAsync_FindsRecipientByEmailOrAccountCode(bool byEmail, string identifier)
        {
            var context = CreateContext();
            AddRequest(context, 7, 11, 33);
            var repository = new FriendRepository(() => context);

            await repository.SendFriendRequestAsync(101, identifier, byEmail);

            FriendRequest request = context.FriendRequests.Single(item => item.ReceivingAccountFK == 22);
            Assert.AreEqual((11, 22, 1, 1, (IsolationLevel?)IsolationLevel.Serializable),
                (request.IssuingAccountFK, request.ReceivingAccountFK, context.Saves, context.Commits,
                    context.TransactionIsolation));
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow(true, null)]
        [DataRow(true, "   ")]
        [DataRow(true, "missing-at")]
        [DataRow(false, "SHORT")]
        [DataRow(false, "LONGCODE1")]
        public async Task SendFriendRequestAsync_InvalidIdentifier_ReturnsInvalidInputCode(bool byEmail, string identifier)
        {
            var repository = new FriendRepository(() => CreateContext());

            string errorCode = await ReadRejectionCodeAsync(() => repository.SendFriendRequestAsync(101, identifier, byEmail));

            Assert.AreEqual(ErrorCodes.InvalidInput, errorCode);
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task SendFriendRequestAsync_EmailExceedsMaximum_ReturnsInvalidInputCode()
        {
            var repository = new FriendRepository(() => CreateContext());
            string email = new string('a', 100) + "@example.test";

            string errorCode = await ReadRejectionCodeAsync(() => repository.SendFriendRequestAsync(101, email, true));

            Assert.AreEqual(ErrorCodes.InvalidInput, errorCode);
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task SendFriendRequestAsync_UnknownSender_Throws()
        {
            var repository = new FriendRepository(() => CreateContext());

            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(
                () => repository.SendFriendRequestAsync(999, "leo@example.test", true));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        [DataRow(true, "missing@example.test")]
        [DataRow(false, "UNKNOWN1")]
        public async Task SendFriendRequestAsync_UnknownRecipient_ReturnsRecipientNotFoundCode(bool byEmail, string identifier)
        {
            var repository = new FriendRepository(() => CreateContext());

            string errorCode = await ReadRejectionCodeAsync(() => repository.SendFriendRequestAsync(101, identifier, byEmail));

            Assert.AreEqual(ErrorCodes.FriendRecipientNotFound, errorCode);
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public async Task SendFriendRequestAsync_RecipientIsSender_ReturnsCannotAddSelfCode()
        {
            var repository = new FriendRepository(() => CreateContext());

            string errorCode = await ReadRejectionCodeAsync(() => repository.SendFriendRequestAsync(101, "ANACODE1", false));

            Assert.AreEqual(ErrorCodes.CannotAddSelf, errorCode);
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public async Task SendFriendRequestAsync_ExistingFriendship_ReturnsAlreadyFriendsCode()
        {
            var context = CreateContext();
            AddFriendship(context);
            var repository = new FriendRepository(() => context);

            string errorCode = await ReadRejectionCodeAsync(() => repository.SendFriendRequestAsync(102, "ANACODE1", false));

            Assert.AreEqual(ErrorCodes.AlreadyFriends, errorCode);
        }

        [TestMethod]
        [TestCategory("Alternate")]
        [DataRow(11, 22)]
        [DataRow(22, 11)]
        public async Task SendFriendRequestAsync_PendingRequestInEitherDirection_ReturnsPendingCode(int fromAccount, int toAccount)
        {
            var context = CreateContext();
            AddRequest(context, 7, fromAccount, toAccount);
            var repository = new FriendRepository(() => context);

            string errorCode = await ReadRejectionCodeAsync(() => repository.SendFriendRequestAsync(101, "leo@example.test", true));

            Assert.AreEqual(ErrorCodes.FriendRequestAlreadyPending, errorCode);
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task SendFriendRequestAsync_WriteFails_PropagatesStorageError()
        {
            var context = CreateContext();
            context.SaveError = new DataException("Request write failed.");
            var repository = new FriendRepository(() => context);

            await Assert.ThrowsExactlyAsync<DataException>(
                () => repository.SendFriendRequestAsync(101, "leo@example.test", true));
        }

        private static async Task<string> ReadRejectionCodeAsync(Func<Task> send)
        {
            try
            {
                await send();
                return null;
            }
            catch (FriendRequestRejectedException exception)
            {
                return exception.ErrorCode;
            }
        }
    }
}
