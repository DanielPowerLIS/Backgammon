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

        [TestMethod]
        public void Enqueue_RecipientHasActiveInvitation_KeepsNextPending()
        {
            InvitationEntry active = CreateEntry();
            InvitationEntry pending = CreateEntry();
            InvitationManager.Enqueue(active);

            InvitationManager.Enqueue(pending);

            Assert.AreSequenceEqual(new[] { active.InvitationId }, _callback.ReceivedIds());
        }

        [TestMethod]
        public void Reject_SecondInvitationQueued_NotifiesRecipientOfNextInvitation()
        {
            InvitationEntry first = CreateEntry();
            InvitationEntry second = CreateEntry();
            InvitationManager.Enqueue(first);
            InvitationManager.Enqueue(second);

            InvitationManager.Reject(_recipientId, first.InvitationId);

            Assert.AreSequenceEqual(new[] { first.InvitationId, second.InvitationId }, _callback.ReceivedIds());
        }

        [TestMethod]
        public void Accept_ActiveInvitation_ReturnsInvitedRoomId()
        {
            InvitationEntry entry = CreateEntry();
            InvitationManager.Enqueue(entry);

            InvitationEntry accepted = InvitationManager.Accept(_recipientId, entry.InvitationId);

            Assert.AreEqual(entry.RoomId, accepted.RoomId);
        }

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
            Assert.AreSequenceEqual(new[] { active.InvitationId, next.InvitationId }, _callback.ReceivedIds());
        }

        [TestMethod]
        public void Accept_UnknownInvitationId_ThrowsKeyNotFoundException()
        {
            InvitationEntry active = CreateEntry();
            InvitationManager.Enqueue(active);
            string unknownInvitationId = Guid.NewGuid().ToString();

            Assert.Throws<KeyNotFoundException>(() => InvitationManager.Accept(_recipientId, unknownInvitationId));
        }

        [TestMethod]
        public void Unregister_SessionMatches_StopsReceivingInvitations()
        {
            InvitationEntry next = CreateEntry();

            InvitationManager.Unregister(_sessionId);

            Assert.Throws<KeyNotFoundException>(() => InvitationManager.Enqueue(next));
        }

        [TestMethod]
        public void Register_RecipientReconnects_DeliversActiveInvitationToNewCallback()
        {
            InvitationEntry active = CreateEntry();
            InvitationManager.Enqueue(active);
            var replacement = new InvitationRecorder();

            InvitationManager.Register(_sessionId, _recipientId, replacement);

            Assert.AreSequenceEqual(new[] { active.InvitationId }, replacement.ReceivedIds());
        }

        [TestMethod]
        public void Unregister_PreviousCallbackDisconnects_KeepsReplacementSubscribed()
        {
            var replacement = new InvitationRecorder();
            InvitationManager.Register(_sessionId, _recipientId, replacement);
            InvitationEntry entry = CreateEntry();

            InvitationManager.Unregister(_recipientId, _callback);

            InvitationManager.Enqueue(entry);
            Assert.AreSequenceEqual(new[] { entry.InvitationId }, replacement.ReceivedIds());
        }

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

        [TestMethod]
        public void Reject_ThreeInvitations_DeliversInArrivalOrder()
        {
            InvitationEntry first = CreateEntry();
            InvitationEntry second = CreateEntry();
            InvitationEntry third = CreateEntry();
            InvitationManager.Enqueue(first);
            InvitationManager.Enqueue(second);
            InvitationManager.Enqueue(third);

            InvitationManager.Reject(_recipientId, first.InvitationId);
            InvitationManager.Reject(_recipientId, second.InvitationId);

            Assert.AreSequenceEqual(
                new[] { first.InvitationId, second.InvitationId, third.InvitationId },
                _callback.ReceivedIds());
        }

        [TestMethod]
        public void Accept_QueuedInvitation_RejectsRequest()
        {
            InvitationManager.Enqueue(CreateEntry());
            InvitationEntry queued = CreateEntry();
            InvitationManager.Enqueue(queued);

            Assert.Throws<KeyNotFoundException>(() =>
                InvitationManager.Accept(_recipientId, queued.InvitationId));
        }

        [TestMethod]
        public void Reject_QueuedInvitation_RejectsRequest()
        {
            InvitationManager.Enqueue(CreateEntry());
            InvitationEntry queued = CreateEntry();
            InvitationManager.Enqueue(queued);

            Assert.Throws<KeyNotFoundException>(() =>
                InvitationManager.Reject(_recipientId, queued.InvitationId));
        }

        [TestMethod]
        public void Accept_OtherRecipientInvitation_RejectsRequest()
        {
            InvitationEntry entry = CreateEntry();
            InvitationManager.Enqueue(entry);
            int otherRecipient = _recipientId + 1000000;
            string otherSession = Guid.NewGuid().ToString();
            InvitationManager.Register(otherSession, otherRecipient, new InvitationRecorder());

            try
            {
                Assert.Throws<KeyNotFoundException>(() =>
                    InvitationManager.Accept(otherRecipient, entry.InvitationId));
            }
            finally
            {
                InvitationManager.Unregister(otherSession);
            }
        }

        [TestMethod]
        public void Accept_ExpiredBeforeTimer_RejectsInvitation()
        {
            InvitationEntry entry = CreateEntry();
            InvitationManager.Enqueue(entry);
            entry.ExpiresAtUtc = DateTime.UtcNow.AddSeconds(-1);

            bool rejected = false;

            try
            {
                InvitationManager.Accept(_recipientId, entry.InvitationId);
            }
            catch (TimeoutException)
            {
                rejected = true;
            }
            catch (KeyNotFoundException)
            {
                rejected = true;
            }

            Assert.IsTrue(rejected);
        }

        [TestMethod]
        public void Register_ExpiredActive_DoesNotDeliverToReplacement()
        {
            InvitationEntry entry = CreateEntry();
            InvitationManager.Enqueue(entry);
            entry.ExpiresAtUtc = DateTime.UtcNow.AddSeconds(-1);
            var replacement = new InvitationRecorder();

            InvitationManager.Register(_sessionId, _recipientId, replacement);

            Assert.IsEmpty(replacement.Received);
        }

        [TestMethod]
        public void Accept_WithTwoQueued_ClearsEntireQueue()
        {
            InvitationEntry active = CreateEntry();
            InvitationManager.Enqueue(active);
            InvitationManager.Enqueue(CreateEntry());
            InvitationManager.Enqueue(CreateEntry());
            InvitationManager.Accept(_recipientId, active.InvitationId);
            InvitationEntry next = CreateEntry();

            InvitationManager.Enqueue(next);

            Assert.AreSequenceEqual(new[] { active.InvitationId, next.InvitationId },
                _callback.ReceivedIds());
        }

        [TestMethod]
        public void Reject_ExpiredQueuedInvitation_SkipsIt()
        {
            InvitationEntry active = CreateEntry();
            InvitationEntry expired = CreateEntry();
            InvitationEntry valid = CreateEntry();
            InvitationManager.Enqueue(active);
            InvitationManager.Enqueue(expired);
            InvitationManager.Enqueue(valid);
            expired.ExpiresAtUtc = DateTime.UtcNow.AddSeconds(-1);

            InvitationManager.Reject(_recipientId, active.InvitationId);

            Assert.AreSequenceEqual(new[] { active.InvitationId, valid.InvitationId },
                _callback.ReceivedIds());
        }

        [TestMethod]
        public void Unregister_OldSession_DoesNotRemoveReplacement()
        {
            string replacementSession = Guid.NewGuid().ToString();
            var replacement = new InvitationRecorder();
            InvitationManager.Register(replacementSession, _recipientId, replacement);
            InvitationEntry entry = CreateEntry();

            try
            {
                InvitationManager.Unregister(_sessionId);
                InvitationManager.Enqueue(entry);

                Assert.AreSequenceEqual(new[] { entry.InvitationId }, replacement.ReceivedIds());
            }
            finally
            {
                InvitationManager.Unregister(replacementSession);
            }
        }

        [TestMethod]
        public void Enqueue_FailedRecipient_DoesNotBlockAnotherRecipient()
        {
            var failure = new InvitationRecorder(failDelivery: true);
            InvitationManager.Register(_sessionId, _recipientId, failure);
            InvitationManager.Enqueue(CreateEntry());
            int otherRecipient = _recipientId + 1000000;
            string otherSession = Guid.NewGuid().ToString();
            var otherCallback = new InvitationRecorder();
            InvitationManager.Register(otherSession, otherRecipient, otherCallback);
            var otherEntry = new InvitationEntry
            {
                RoomId = Guid.NewGuid().ToString(),
                HostPlayerId = HostPlayerId,
                HostUsername = HostUsername,
                RecipientPlayerId = otherRecipient
            };

            try
            {
                InvitationManager.Enqueue(otherEntry);

                Assert.AreSequenceEqual(new[] { otherEntry.InvitationId }, otherCallback.ReceivedIds());
            }
            finally
            {
                InvitationManager.Unregister(otherSession);
            }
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
