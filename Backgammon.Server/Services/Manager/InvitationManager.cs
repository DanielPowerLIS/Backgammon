using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ServiceModel;
using System.Threading;

using Backgammon.Server.Services.Contracts;
using Backgammon.Server.Services.Data.Invitations;
using Backgammon.Server.SupportServices;
using Backgammon.Server.SupportServices.Logging;

namespace Backgammon.Server.Services.Manager
{
    internal static class InvitationManager
    {
        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(InvitationManager));

        private static readonly TimeSpan InvitationLifetime = TimeSpan.FromSeconds(5);

        private static readonly Entrance _queue = new Entrance();

        private static readonly ConcurrentDictionary<int, InvitationInbox> InvitationInboxes =
            new ConcurrentDictionary<int, InvitationInbox>();

        private static readonly Timer ExpirationTimer =
            new Timer(CheckExpirations, null, 200, 200);

        internal static void Register(string sessionId, int playerId, IInvitationCallback callback)
        {
            if (string.IsNullOrWhiteSpace(sessionId))
            {
                throw new ArgumentException("A session is required.", nameof(sessionId));
            }

            if (playerId <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(playerId));
            }

            if (callback == null)
            {
                throw new ArgumentNullException(nameof(callback));
            }

            InvitationEntry active;
            InvitationInbox inbox;

            lock (_queue)
            {
                if (!InvitationInboxes.ContainsKey(playerId))
                {
                    InvitationInboxes.TryAdd(playerId, new InvitationInbox());
                }

                inbox = GetSavedInbox(playerId);

                lock (inbox.Queue)
                {
                    inbox.PlayerId = playerId;
                    inbox.SessionId = sessionId;
                    inbox.Callback = callback;
                    active = inbox.Active;
                }
            }

            if (active != null && active.ExpiresAtUtc > DateTime.UtcNow)
            {
                var notice = new InvitationNotice(callback, active, false);
                SendNotice(notice);
            }
        }

        internal static void Unregister(int playerId, IInvitationCallback callback)
        {
            lock (_queue)
            {
                if (InvitationInboxes.ContainsKey(playerId))
                {
                    InvitationInbox inbox = GetSavedInbox(playerId);

                    lock (inbox.Queue)
                    {
                        if (ReferenceEquals(inbox.Callback, callback))
                        {
                            RemoveInbox(inbox);
                        }
                    }
                }
            }
        }

        internal static void Unregister(string sessionId)
        {
            if (string.IsNullOrWhiteSpace(sessionId))
            {
                return;
            }

            lock (_queue)
            {
                foreach (InvitationInbox inbox in InvitationInboxes.Values)
                {
                    lock (inbox.Queue)
                    {
                        if (string.Equals(inbox.SessionId, sessionId, StringComparison.Ordinal))
                        {
                            RemoveInbox(inbox);
                            break;
                        }
                    }
                }
            }
        }

        private static void RemoveInbox(InvitationInbox inbox)
        {
            inbox.Callback = null;
            inbox.Active = null;
            inbox.Pending.Clear();

            IDictionary<int, InvitationInbox> inboxes = InvitationInboxes;
            inboxes.Remove(inbox.PlayerId);
        }

        internal static void Enqueue(InvitationEntry entry)
        {
            if (entry == null)
            {
                throw new ArgumentNullException(nameof(entry));
            }

            InvitationInbox inbox = GetSavedInbox(entry.RecipientPlayerId);
            var notices = new List<InvitationNotice>();

            lock (inbox.Queue)
            {
                if (inbox.Callback == null)
                {
                    throw new KeyNotFoundException("The recipient is unavailable for invitations.");
                }

                entry.InvitationId = Guid.NewGuid().ToString();
                entry.ExpiresAtUtc = DateTime.UtcNow.Add(InvitationLifetime);
                inbox.Pending.Enqueue(entry);

                if (inbox.Active == null)
                {
                    ActivateNext(inbox, notices, DateTime.UtcNow);
                }
            }

            SendNotices(notices);
        }

        internal static InvitationEntry Accept(int playerId, string invitationId)
        {
            InvitationInbox inbox = GetSavedInbox(playerId);
            InvitationEntry accepted;

            lock (inbox.Queue)
            {
                accepted = GetActiveInvitation(inbox, invitationId);

                if (accepted.ExpiresAtUtc <= DateTime.UtcNow)
                {
                    throw new TimeoutException("The invitation has expired.");
                }

                inbox.Active = null;
                inbox.Pending.Clear();
            }

            return accepted;
        }

        internal static void Reject(int playerId, string invitationId)
        {
            InvitationInbox inbox = GetSavedInbox(playerId);
            var notices = new List<InvitationNotice>();

            lock (inbox.Queue)
            {
                GetActiveInvitation(inbox, invitationId);
                inbox.Active = null;
                ActivateNext(inbox, notices, DateTime.UtcNow);
            }

            SendNotices(notices);
        }

        private static InvitationInbox GetSavedInbox(int playerId)
        {
            InvitationInbox inbox = InvitationInboxes[playerId];

            return inbox;
        }

        private static InvitationEntry GetActiveInvitation(InvitationInbox inbox, string invitationId)
        {
            InvitationEntry active = inbox.Active;

            if (active == null || active.InvitationId != invitationId)
            {
                throw new KeyNotFoundException("The invitation is not active.");
            }

            return active;
        }

        private static void ActivateNext(
            InvitationInbox inbox,
            List<InvitationNotice> notices,
            DateTime currentTimeUtc)
        {
            while (inbox.Active == null && inbox.Pending.Count > 0)
            {
                InvitationEntry next = inbox.Pending.Dequeue();

                if (next.ExpiresAtUtc > currentTimeUtc)
                {
                    inbox.Active = next;
                    notices.Add(new InvitationNotice(inbox.Callback, next, false));
                }
            }
        }

        private static void CheckExpirations(object state)
        {
            DateTime currentTimeUtc = DateTime.UtcNow;
            CloseExpiredInvitations(InvitationInboxes.Values, currentTimeUtc);
        }

        internal static void CloseExpiredInvitations(IEnumerable<InvitationInbox> inboxes, DateTime currentTimeUtc)
        {
            var notices = new List<InvitationNotice>();

            foreach (InvitationInbox inbox in inboxes)
            {
                lock (inbox.Queue)
                {
                    InvitationEntry active = inbox.Active;

                    if (active != null && active.ExpiresAtUtc <= currentTimeUtc)
                    {
                        notices.Add(new InvitationNotice(inbox.Callback, active, true));
                        inbox.Active = null;
                        ActivateNext(inbox, notices, currentTimeUtc);
                    }
                }
            }

            SendNotices(notices);
        }

        private static void SendNotices(List<InvitationNotice> notices)
        {
            foreach (InvitationNotice notice in notices)
            {
                SendNotice(notice);
            }
        }

        private static void SendNotice(InvitationNotice notice)
        {
            try
            {
                if (notice.IsClosing)
                {
                    notice.Callback.OnInvitationClosed(notice.Entry.InvitationId);
                }
                else
                {
                    var invitation = new Invitation
                    {
                        InvitationId = notice.Entry.InvitationId,
                        HostUsername = notice.Entry.HostUsername,
                        ExpiresAtUtc = notice.Entry.ExpiresAtUtc
                    };

                    notice.Callback.OnInvitationReceived(invitation);
                }
            }
            catch (CommunicationException)
            {
                ApplicationLogger.LogWarning(
                    "A communication failure occurred. The invitation callback could not be delivered.");

                Unregister(notice.Entry.RecipientPlayerId, notice.Callback);
            }
            catch (TimeoutException)
            {
                ApplicationLogger.LogWarning("The invitation callback exceeded the time limit.");

                Unregister(notice.Entry.RecipientPlayerId, notice.Callback);
            }
        }
    }
}
