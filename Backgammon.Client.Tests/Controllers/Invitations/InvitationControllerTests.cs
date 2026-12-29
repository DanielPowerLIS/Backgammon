using System;
using System.Collections.Generic;
using System.ServiceModel;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Communication;
using Backgammon.Client.Controllers.Invitations;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.InvitationReference;

namespace Backgammon.Client.Tests.Controllers.Invitations
{
    [TestClass]
    [DoNotParallelize]
    public sealed class InvitationControllerTests
    {
        private const string SessionId = "invitation-session";
        private const string InvitationId = "invitation-1";
        private const string Room = "ABC123";
        private const int Friend = 91;
        private readonly Channel _channel = new Channel();
        private InvitationController _controller;

        public enum Command { Send, Accept, Reject }

        [TestInitialize]
        public void OpenController()
        {
            PlayerSessionContext.SaveSession(new PlayerSession { SessionId = SessionId });
            _controller = new InvitationController(context => _channel);
        }

        [TestCleanup]
        public void ClearSession()
        {
            PlayerSessionContext.ClearSession();
        }

        [TestMethod]
        [DataRow(Command.Send)]
        [DataRow(Command.Accept)]
        [DataRow(Command.Reject)]
        public async Task InvitationCommand_ForwardsCorrectIdentifiersAndReadsReply(Command command)
        {
            PlayerSessionContext.SaveSession(new PlayerSession { SessionId = "different-session" });

            string result = await Execute(command);

            Assert.AreEqual((ExpectedCall(command), command == Command.Accept ? Room : null, 1),
                (_channel.Calls[0], result, _channel.Calls.Count));
        }

        [TestMethod]
        [DataRow(Command.Send)]
        [DataRow(Command.Accept)]
        [DataRow(Command.Reject)]
        public async Task InvitationCommand_OnCommunicationError_PropagatesOriginalError(Command command)
        {
            var expected = new CommunicationException("Invitation channel unavailable.");
            _channel.Error = expected;
            _channel.FailOperation = command.ToString();
            CommunicationException actual = null;

            try
            {
                await Execute(command);
            }
            catch (CommunicationException error)
            {
                actual = error;
            }

            Assert.AreSame(expected, actual);
        }

        [TestMethod]
        public async Task Register_AfterAlreadySubscribed_RegistersOnce()
        {
            await _controller.RegisterAsync();

            await _controller.RegisterAsync();

            Assert.AreSequenceEqual(new[] { ("Register", SessionId, (string)null, 0) }, _channel.Calls);
        }

        [TestMethod]
        public async Task Register_WhenFirstAttemptFails_AllowsRetry()
        {
            var error = new TimeoutException();
            _channel.Error = error;
            _channel.FailOperation = "Register";

            try
            {
                await _controller.RegisterAsync();
            }
            catch (TimeoutException)
            {
                _channel.Error = null;
            }
            await _controller.RegisterAsync();

            Assert.AreSequenceEqual(new[] { ("Register", SessionId, (string)null, 0),
                ("Register", SessionId, (string)null, 0) }, _channel.Calls);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task Close_OnlyUnregistersActiveSubscriptionAndClosesChannel(bool registered)
        {
            if (registered)
            {
                await _controller.RegisterAsync();
            }

            await _controller.CloseAsync();

            var expected = registered
                ? new[] { ("Register", SessionId, (string)null, 0), ("Unregister", SessionId, (string)null, 0),
                    ("Close", (string)null, (string)null, 0) }
                : new[] { ("Close", (string)null, (string)null, 0) };
            Assert.AreSequenceEqual(expected, _channel.Calls);
        }

        [TestMethod]
        public async Task Close_WhenUnregisterFails_StillClosesChannel()
        {
            await _controller.RegisterAsync();
            var failure = new TimeoutException();
            _channel.Error = failure;
            _channel.FailOperation = "Unregister";
            TimeoutException actual = null;

            try
            {
                await _controller.CloseAsync();
            }
            catch (TimeoutException error)
            {
                actual = error;
            }

            Assert.AreEqual((failure, "Close"), (actual, _channel.Calls[2].Name));
        }

        [TestMethod]
        public void Callback_ForwardsReceivedAndClosedNotifications()
        {
            var invitation = new Invitation { InvitationId = InvitationId };
            Invitation received = null;
            string closed = null;
            _controller.Callback.InvitationReceived += notice => received = notice;
            _controller.Callback.InvitationClosed += id => closed = id;

            _controller.Callback.OnInvitationReceived(invitation);
            _controller.Callback.OnInvitationClosed(InvitationId);

            Assert.AreEqual((invitation, InvitationId), (received, closed));
        }

        private async Task<string> Execute(Command command)
        {
            switch (command)
            {
                case Command.Send: await _controller.SendInvitationAsync(Room, Friend); return null;
                case Command.Accept: return await _controller.AcceptInvitationAsync(InvitationId);
                case Command.Reject: await _controller.RejectInvitationAsync(InvitationId); return null;
                default: throw new ArgumentOutOfRangeException(nameof(command));
            }
        }

        private static (string Name, string Session, string Identifier, int FriendAccount) ExpectedCall(Command command)
        {
            return command == Command.Send ? ("Send", SessionId, Room, Friend) : (command.ToString(), SessionId, InvitationId, 0);
        }

        private sealed class Channel : IInvitationClient
        {
            public List<(string Name, string Session, string Identifier, int FriendAccount)> Calls { get; } =
                new List<(string, string, string, int)>();
            public Exception Error { get; set; }
            public string FailOperation { get; set; }

            public Task RegisterAsync(string session) => Send("Register", session);

            public Task UnregisterAsync(string session) => Send("Unregister", session);

            public Task SendInvitationAsync(string session, string room, int friend) => Send("Send", session, room, friend);

            public async Task<string> AcceptInvitationAsync(string session, string id)
            {
                await Send("Accept", session, id);
                return Room;
            }

            public Task RejectInvitationAsync(string session, string id) => Send("Reject", session, id);

            public void Close() => Calls.Add(("Close", null, null, 0));

            private Task Send(string name, string session, string id = null, int friend = 0)
            {
                Calls.Add((name, session, id, friend));
                return Error != null && name == FailOperation ? Task.FromException(Error) : Task.CompletedTask;
            }
        }
    }
}
