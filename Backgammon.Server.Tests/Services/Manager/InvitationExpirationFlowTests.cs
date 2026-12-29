using System;
using System.Collections.Generic;
using System.ServiceModel;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Services.Contracts;
using Backgammon.Server.Services.Data.Invitations;
using Backgammon.Server.Services.Manager;

namespace Backgammon.Server.Tests.Services.Manager
{
    [TestClass]
    public sealed class InvitationExpirationFlowTests
    {
        private static readonly DateTime Deadline = new DateTime(2026, 5, 1, 12, 0, 0, DateTimeKind.Utc);
        private readonly InvitationEvents _events = new InvitationEvents();

        [TestMethod]
        [TestCategory("Normal")]
        public void CloseExpiredInvitations_AtDeadline_NotifiesRecipientAndClearsActiveInvitation()
        {
            var inbox = CreateInbox(_events, CreateInvitation("active", Deadline));

            InvitationManager.CloseExpiredInvitations(new[] { inbox }, Deadline);

            Assert.AreEqual(((InvitationEntry)null, ("Closed", "active")), (inbox.Active, _events.Notices[0]));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public void CloseExpiredInvitations_QueuedInvitationIsStillValid_ClosesThenPromotesNext()
        {
            var inbox = CreateInbox(_events, CreateInvitation("active", Deadline));
            inbox.Pending.Enqueue(CreateInvitation("next", Deadline.AddSeconds(4)));

            InvitationManager.CloseExpiredInvitations(new[] { inbox }, Deadline);

            Assert.AreSequenceEqual(new[] { ("Closed", "active"), ("Received", "next") }, _events.Notices);
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void CloseExpiredInvitations_ExpiredEntriesAreQueued_PromotesOnlyFirstValidEntry()
        {
            var inbox = CreateInbox(_events, CreateInvitation("active", Deadline.AddSeconds(-2)));
            inbox.Pending.Enqueue(CreateInvitation("stale", Deadline));
            inbox.Pending.Enqueue(CreateInvitation("valid", Deadline.AddSeconds(1)));
            inbox.Pending.Enqueue(CreateInvitation("later", Deadline.AddSeconds(2)));

            InvitationManager.CloseExpiredInvitations(new[] { inbox }, Deadline);

            Assert.AreEqual(("valid", "later", 1), (inbox.Active.InvitationId, inbox.Pending.Peek().InvitationId,
                inbox.Pending.Count));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void CloseExpiredInvitations_BeforeDeadline_LeavesActiveAndQueuedInvitationsUntouched()
        {
            var active = CreateInvitation("active", Deadline);
            var inbox = CreateInbox(_events, active);
            inbox.Pending.Enqueue(CreateInvitation("next", Deadline.AddSeconds(1)));

            InvitationManager.CloseExpiredInvitations(new[] { inbox }, Deadline.AddTicks(-1));

            Assert.AreEqual((active, 1, 0), (inbox.Active, inbox.Pending.Count, _events.Notices.Count));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void CloseExpiredInvitations_RepeatedTimerTick_DoesNotSendDuplicateClosure()
        {
            var inbox = CreateInbox(_events, CreateInvitation("active", Deadline));

            InvitationManager.CloseExpiredInvitations(new[] { inbox }, Deadline);
            InvitationManager.CloseExpiredInvitations(new[] { inbox }, Deadline.AddMilliseconds(200));

            Assert.AreSequenceEqual(new[] { ("Closed", "active") }, _events.Notices);
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow(true)]
        [DataRow(false)]
        public void CloseExpiredInvitations_CallbackFails_StillNotifiesOtherRecipients(bool timeout)
        {
            Exception error = timeout ? (Exception)new TimeoutException() : new CommunicationException();
            var failed = CreateInbox(new InvitationEvents { CloseFailure = error }, CreateInvitation("first", Deadline));
            var remaining = CreateInbox(_events, CreateInvitation("second", Deadline));

            InvitationManager.CloseExpiredInvitations(new[] { failed, remaining }, Deadline);

            Assert.AreSequenceEqual(new[] { ("Closed", "second") }, _events.Notices);
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow("")]
        [DataRow("  ")]
        public void Register_MissingSession_RejectsSubscription(string sessionId)
        {
            Assert.ThrowsExactly<ArgumentException>(() => InvitationManager.Register(sessionId, 10, _events));
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow(0)]
        [DataRow(-1)]
        public void Register_InvalidPlayerIdentifier_RejectsSubscription(int playerId)
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(
                () => InvitationManager.Register("test-session", playerId, _events));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void Register_NoCallback_RejectsSubscription()
        {
            Assert.ThrowsExactly<ArgumentNullException>(() => InvitationManager.Register("test-session", 10, null));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void Enqueue_MissingInvitation_RejectsRequest()
        {
            Assert.ThrowsExactly<ArgumentNullException>(() => InvitationManager.Enqueue(null));
        }

        private static InvitationInbox CreateInbox(InvitationEvents events, InvitationEntry active)
        {
            return new InvitationInbox { Callback = events, Active = active };
        }

        private static InvitationEntry CreateInvitation(string id, DateTime expiresAt)
        {
            return new InvitationEntry { InvitationId = id, HostUsername = "Host", ExpiresAtUtc = expiresAt };
        }

        private sealed class InvitationEvents : IInvitationCallback
        {
            public List<(string Event, string InvitationId)> Notices { get; } = new List<(string, string)>();
            public Exception CloseFailure { get; set; }

            public void OnInvitationReceived(Invitation invitation)
            {
                Notices.Add(("Received", invitation.InvitationId));
            }

            public void OnInvitationClosed(string invitationId)
            {
                Notices.Add(("Closed", invitationId));
                if (CloseFailure != null)
                {
                    throw CloseFailure;
                }
            }
        }
    }
}
