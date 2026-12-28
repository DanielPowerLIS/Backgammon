using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.ServiceModel;
using System.Threading;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Services.Contracts;
using Backgammon.Server.Services.Data.Invitations;
using Backgammon.Server.Services.Manager;

namespace Backgammon.Server.Tests.Services.Manager
{
    [TestClass]
    public sealed class InvitationManagerTests
    {
        private const int HostPlayerId = 1000;
        private const string HostUsername = "RoomHost";

        private static int _lastRecipientId = HostPlayerId;

        private int _recipientId;
        private string _sessionId;
        private InvitationRecorder _callback;

        [TestInitialize]
        public void RegisterRecipient()
        {
            _recipientId = Interlocked.Increment(ref _lastRecipientId);
            _sessionId = Guid.NewGuid().ToString();
            _callback = new InvitationRecorder();
            InvitationManager.Register(_sessionId, _recipientId, _callback);
        }

        [TestCleanup]
        public void UnregisterRecipient()
        {
            InvitationManager.Unregister(_sessionId);
        }

        // CP-021.
        [TestMethod]
        public void Enqueue_RecipientHasNoActiveInvitation_NotifiesRecipient()
        {
            InvitationEntry entry = CreateEntry();

            InvitationManager.Enqueue(entry);

            Invitation received = _callback.Received.Single();
            Assert.AreEqual(
                (entry.InvitationId, HostUsername, entry.ExpiresAtUtc),
                (received.InvitationId, received.HostUsername, received.ExpiresAtUtc));
        }

        // CP-022.
        [TestMethod]
        public void Enqueue_RecipientHasActiveInvitation_KeepsNextPending()
        {
            InvitationEntry active = CreateEntry();
            InvitationEntry pending = CreateEntry();
            InvitationManager.Enqueue(active);

            InvitationManager.Enqueue(pending);

            CollectionAssert.AreEqual(new[] { active.InvitationId }, _callback.ReceivedIds());
        }

        // CP-023.
        [TestMethod]
        public void Reject_SecondInvitationQueued_NotifiesRecipientOfNextInvitation()
        {
            InvitationEntry first = CreateEntry();
            InvitationEntry second = CreateEntry();
            InvitationManager.Enqueue(first);
            InvitationManager.Enqueue(second);

            InvitationManager.Reject(_recipientId, first.InvitationId);

            CollectionAssert.AreEqual(new[] { first.InvitationId, second.InvitationId }, _callback.ReceivedIds());
        }

        // CP-024.
        [TestMethod]
        public void Accept_ActiveInvitation_ReturnsInvitedRoomId()
        {
            InvitationEntry entry = CreateEntry();
            InvitationManager.Enqueue(entry);

            InvitationEntry accepted = InvitationManager.Accept(_recipientId, entry.InvitationId);

            Assert.AreEqual(entry.RoomId, accepted.RoomId);
        }

        // CP-025.
        [TestMethod]
        public void Accept_OtherInvitationQueued_ClearsQueue()
        {
            InvitationEntry active = CreateEntry();
            InvitationEntry queued = CreateEntry();
            InvitationEntry next = CreateEntry();
            InvitationManager.Enqueue(active);
            InvitationManager.Enqueue(queued);

            InvitationManager.Accept(_recipientId, active.InvitationId);

            InvitationManager.Enqueue(next);
            CollectionAssert.AreEqual(new[] { active.InvitationId, next.InvitationId }, _callback.ReceivedIds());
        }

        // CP-026.
        [TestMethod]
        public void Accept_UnknownInvitationId_ThrowsKeyNotFoundException()
        {
            InvitationEntry active = CreateEntry();
            InvitationManager.Enqueue(active);
            string unknownInvitationId = Guid.NewGuid().ToString();

            Assert.Throws<KeyNotFoundException>(() => InvitationManager.Accept(_recipientId, unknownInvitationId));
        }

        // CP-027.
        [TestMethod]
        public void Unregister_SessionMatches_StopsReceivingInvitations()
        {
            InvitationEntry next = CreateEntry();

            InvitationManager.Unregister(_sessionId);

            Assert.Throws<KeyNotFoundException>(() => InvitationManager.Enqueue(next));
        }

        // CP-028.
        [TestMethod]
        public void Register_RecipientReconnects_DeliversActiveInvitationToNewCallback()
        {
            InvitationEntry active = CreateEntry();
            InvitationManager.Enqueue(active);
            var replacement = new InvitationRecorder();

            InvitationManager.Register(_sessionId, _recipientId, replacement);

            CollectionAssert.AreEqual(new[] { active.InvitationId }, replacement.ReceivedIds());
        }

        // CP-029.
        [TestMethod]
        public void Unregister_PreviousCallbackDisconnects_KeepsReplacementSubscribed()
        {
            var replacement = new InvitationRecorder();
            InvitationManager.Register(_sessionId, _recipientId, replacement);
            InvitationEntry entry = CreateEntry();

            InvitationManager.Unregister(_recipientId, _callback);

            InvitationManager.Enqueue(entry);
            CollectionAssert.AreEqual(new[] { entry.InvitationId }, replacement.ReceivedIds());
        }

        // CP-030.
        [TestMethod]
        public void Enqueue_NotificationFails_RemovesFailedSubscription()
        {
            var failedCallback = new InvitationRecorder(failDelivery: true);
            InvitationManager.Register(_sessionId, _recipientId, failedCallback);
            InvitationEntry first = CreateEntry();
            InvitationEntry next = CreateEntry();

            InvitationManager.Enqueue(first);

            Assert.Throws<KeyNotFoundException>(() => InvitationManager.Enqueue(next));
        }

        private InvitationEntry CreateEntry()
        {
            return new InvitationEntry
            {
                RoomId = Guid.NewGuid().ToString(),
                HostPlayerId = HostPlayerId,
                HostUsername = HostUsername,
                RecipientPlayerId = _recipientId
            };
        }

        private sealed class InvitationRecorder : IInvitationCallback
        {
            private readonly bool _failDelivery;

            public InvitationRecorder(bool failDelivery = false)
            {
                _failDelivery = failDelivery;
            }

            public ConcurrentQueue<Invitation> Received { get; } = new ConcurrentQueue<Invitation>();

            public string[] ReceivedIds()
            {
                var ids = new List<string>();
                foreach (Invitation invitation in Received)
                {
                    ids.Add(invitation.InvitationId);
                }

                return ids.ToArray();
            }

            public void OnInvitationReceived(Invitation invitation)
            {
                if (_failDelivery)
                {
                    throw new CommunicationException("Simulated invitation delivery failure.");
                }

                Received.Enqueue(invitation);
            }

            public void OnInvitationClosed(string invitationId)
            {
            }
        }
    }
}
