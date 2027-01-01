using System;
using System.ServiceModel;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Communication;
using Backgammon.Client.Controllers.Friends;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.FriendReference;

namespace Backgammon.Client.Tests.Controllers.Friends
{
    [TestClass]
    [DoNotParallelize]
    public sealed class FriendControllerTests
    {
        private const string SessionId = "friends-current";
        private const string OtherSession = "friends-explicit";
        private const int RequestId = 92;
        private const int AccountId = 74;
        private const string Email = "friend@example.test";
        private const string AccountCode = "PLAY9382";
        private readonly Client _client = new Client();
        private FriendController _controller;

        public enum Command { CurrentFriends, OtherSessionFriends, Pending, Accept, Reject, SendByEmail, SendByCode, Remove }

        [TestInitialize]
        public void SignIn()
        {
            _controller = new FriendController(_client);
            PlayerSessionContext.SaveSession(new PlayerSession { SessionId = SessionId });
        }

        [TestCleanup]
        public void SignOut()
        {
            PlayerSessionContext.ClearSession();
        }

        [TestMethod]
        [DataRow(Command.CurrentFriends)]
        [DataRow(Command.OtherSessionFriends)]
        [DataRow(Command.Pending)]
        [DataRow(Command.Accept)]
        [DataRow(Command.Reject)]
        [DataRow(Command.SendByEmail)]
        [DataRow(Command.SendByCode)]
        [DataRow(Command.Remove)]
        public async Task FriendshipOperation_ForwardsSessionAndExactArguments(Command command)
        {
            object result = await Execute(command);
            object expectedResult = command == Command.Pending ? (object)_client.Requests
                : command == Command.CurrentFriends || command == Command.OtherSessionFriends ? _client.Friends : null;

            Assert.AreEqual((ExpectedCall(command), expectedResult, 1), (_client.Call, result, _client.Calls));
        }

        [TestMethod]
        public async Task GetFriends_WithExpiredLocalSession_DoesNotCallTransport()
        {
            PlayerSessionContext.ClearSession();
            Exception actual = null;

            try
            {
                await _controller.GetFriendsAsync();
            }
            catch (NullReferenceException error)
            {
                actual = error;
            }

            Assert.AreEqual((typeof(NullReferenceException), 0), (actual?.GetType(), _client.Calls));
        }

        [TestMethod]
        public async Task SendFriendRequest_WhenServerRejectsRecipient_ExposesOriginalFaultToCaller()
        {
            var fault = new FaultException<FriendFault>(new FriendFault());
            _client.Error = fault;
            FaultException<FriendFault> actual = null;

            try
            {
                await _controller.SendFriendRequestAsync(AccountCode, byEmail: false);
            }
            catch (FaultException<FriendFault> error)
            {
                actual = error;
            }

            Assert.AreEqual((ExpectedCall(Command.SendByCode), fault), (_client.Call, actual));
        }

        private async Task<object> Execute(Command command)
        {
            switch (command)
            {
                case Command.CurrentFriends: return await _controller.GetFriendsAsync();
                case Command.OtherSessionFriends: return await _controller.GetFriendsAsync(OtherSession);
                case Command.Pending: return await _controller.GetFriendRequestsAsync();
                case Command.Accept: await _controller.AcceptFriendRequestAsync(RequestId); break;
                case Command.Reject: await _controller.RejectFriendRequestAsync(RequestId); break;
                case Command.SendByEmail: await _controller.SendFriendRequestAsync(Email, true); break;
                case Command.SendByCode: await _controller.SendFriendRequestAsync(AccountCode, false); break;
                case Command.Remove: await _controller.RemoveFriendAsync(AccountId); break;
                default: throw new ArgumentOutOfRangeException(nameof(command));
            }
            return null;
        }

        private static (string Method, string Session, int Id, string Identifier, bool ByEmail) ExpectedCall(Command command)
        {
            switch (command)
            {
                case Command.CurrentFriends: return ("Friends", SessionId, 0, null, false);
                case Command.OtherSessionFriends: return ("Friends", OtherSession, 0, null, false);
                case Command.Pending: return ("Pending", SessionId, 0, null, false);
                case Command.Accept: return ("Accept", SessionId, RequestId, null, false);
                case Command.Reject: return ("Reject", SessionId, RequestId, null, false);
                case Command.SendByEmail: return ("Send", SessionId, 0, Email, true);
                case Command.SendByCode: return ("Send", SessionId, 0, AccountCode, false);
                case Command.Remove: return ("Remove", SessionId, AccountId, null, false);
                default: throw new ArgumentOutOfRangeException(nameof(command));
            }
        }

        private sealed class Client : IFriendClient
        {
            public Friend[] Friends { get; } = new[] { new Friend { Username = "Rosa" } };
            public PendingFriendRequest[] Requests { get; } = new[] { new PendingFriendRequest { FriendRequestId = RequestId } };
            public Exception Error { get; set; }
            public int Calls { get; private set; }
            public (string Method, string Session, int Id, string Identifier, bool ByEmail) Call { get; private set; }

            public Task<Friend[]> GetFriendsAsync(string session) =>
                Record("Friends", session, 0, null, false, Friends);

            public Task<PendingFriendRequest[]> GetFriendRequestsAsync(string session) =>
                Record("Pending", session, 0, null, false, Requests);

            public Task AcceptFriendRequestAsync(string session, int request) =>
                Record("Accept", session, request, null, false, true);

            public Task RejectFriendRequestAsync(string session, int request) =>
                Record("Reject", session, request, null, false, true);

            public Task SendFriendRequestAsync(string session, string identifier, bool byEmail) =>
                Record("Send", session, 0, identifier, byEmail, true);

            public Task RemoveFriendAsync(string session, int account) =>
                Record("Remove", session, account, null, false, true);

            private Task<T> Record<T>(string method, string session, int id, string identifier, bool byEmail, T reply)
            {
                Call = (method, session, id, identifier, byEmail);
                Calls++;
                return Error == null ? Task.FromResult(reply) : Task.FromException<T>(Error);
            }
        }
    }
}
