using System;
using System.Threading.Tasks;

using Backgammon.Client.PreinitiationReference;
using Backgammon.Client.ChatReference;
using Backgammon.Client.InvitationReference;
using Backgammon.Client.MatchReference;
using Backgammon.Client.LobbyReference;

namespace Backgammon.Client.Tests.Communication
{
    internal sealed class RecordingRoomServices : RecordedServiceCall, IPreinitiationService, IChatService, IInvitationService, IMatchService, ILobbyService
    {
        PreinitiationReference.Lobby IPreinitiationService.CreateLobby(string sessionId)
        {
            return RespondSynchronously<PreinitiationReference.Lobby>(nameof(IPreinitiationService.CreateLobby), sessionId);
        }

        Task<PreinitiationReference.Lobby> IPreinitiationService.CreateLobbyAsync(string sessionId) => throw new NotSupportedException();

        Task<PreinitiationReference.Lobby> IPreinitiationService.JoinLobbyAsync(string sessionId, string roomId)
        {
            return Respond<PreinitiationReference.Lobby>(nameof(IPreinitiationService.JoinLobbyAsync), sessionId, roomId);
        }

        PreinitiationReference.Lobby IPreinitiationService.JoinLobby(string sessionId, string roomId) => throw new NotSupportedException();

        ChatReference.ChatMessage[] IChatService.JoinLobbyChat(string sessionId, string roomId)
        {
            return RespondSynchronously<ChatReference.ChatMessage[]>(nameof(IChatService.JoinLobbyChat), sessionId, roomId);
        }

        Task<ChatReference.ChatMessage[]> IChatService.JoinLobbyChatAsync(string sessionId, string roomId) => throw new NotSupportedException();

        Task IChatService.SendMessageAsync(string sessionId, string roomId, string message)
        {
            return Respond(nameof(IChatService.SendMessageAsync), sessionId, roomId, message);
        }

        void IChatService.SendMessage(string sessionId, string roomId, string message) => throw new NotSupportedException();

        void IChatService.LeaveLobbyChat(string sessionId, string roomId)
        {
            RespondSynchronously(nameof(IChatService.LeaveLobbyChat), sessionId, roomId);
        }

        Task IChatService.LeaveLobbyChatAsync(string sessionId, string roomId) => throw new NotSupportedException();

        Task IInvitationService.RegisterAsync(string sessionId)
        {
            return Respond(nameof(IInvitationService.RegisterAsync), sessionId);
        }

        void IInvitationService.Register(string sessionId) => throw new NotSupportedException();

        Task IInvitationService.UnregisterAsync(string sessionId)
        {
            return Respond(nameof(IInvitationService.UnregisterAsync), sessionId);
        }

        void IInvitationService.Unregister(string sessionId) => throw new NotSupportedException();

        Task IInvitationService.SendInvitationAsync(string sessionId, string roomId, int friendAccountId)
        {
            return Respond(nameof(IInvitationService.SendInvitationAsync), sessionId, roomId, friendAccountId);
        }

        void IInvitationService.SendInvitation(string sessionId, string roomId, int friendAccountId) => throw new NotSupportedException();

        Task<string> IInvitationService.AcceptInvitationAsync(string sessionId, string invitationId)
        {
            return Respond<string>(nameof(IInvitationService.AcceptInvitationAsync), sessionId, invitationId);
        }

        string IInvitationService.AcceptInvitation(string sessionId, string invitationId) => throw new NotSupportedException();

        Task IInvitationService.RejectInvitationAsync(string sessionId, string invitationId)
        {
            return Respond(nameof(IInvitationService.RejectInvitationAsync), sessionId, invitationId);
        }

        void IInvitationService.RejectInvitation(string sessionId, string invitationId) => throw new NotSupportedException();

        Task<MatchReference.MatchSession> IMatchService.FindActiveMatchAsync(string sessionId)
        {
            return Respond<MatchReference.MatchSession>(nameof(IMatchService.FindActiveMatchAsync), sessionId);
        }

        MatchReference.MatchSession IMatchService.FindActiveMatch(string sessionId) => throw new NotSupportedException();

        Task<MatchReference.MatchSession> IMatchService.StartMatchAsync(string sessionId, string roomId)
        {
            return Respond<MatchReference.MatchSession>(nameof(IMatchService.StartMatchAsync), sessionId, roomId);
        }

        MatchReference.MatchSession IMatchService.StartMatch(string sessionId, string roomId) => throw new NotSupportedException();

        Task<MatchReference.MatchSession> IMatchService.JoinMatchAsync(string sessionId, string roomId, string matchId)
        {
            return Respond<MatchReference.MatchSession>(nameof(IMatchService.JoinMatchAsync), sessionId, roomId, matchId);
        }

        MatchReference.MatchSession IMatchService.JoinMatch(string sessionId, string roomId, string matchId) => throw new NotSupportedException();

        Task ILobbyService.LeaveLobbyAsync(string sessionId, string roomId)
        {
            return Respond(nameof(ILobbyService.LeaveLobbyAsync), sessionId, roomId);
        }

        void ILobbyService.LeaveLobby(string sessionId, string roomId) => throw new NotSupportedException();

        Task ILobbyService.KickGuestAsync(string sessionId, string roomId)
        {
            return Respond(nameof(ILobbyService.KickGuestAsync), sessionId, roomId);
        }

        void ILobbyService.KickGuest(string sessionId, string roomId) => throw new NotSupportedException();
    }
}
