using System;
using System.Threading.Tasks;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.FriendReference;
using Backgammon.Client.ProfileReference;
using Backgammon.Client.RegistrationReference;

namespace Backgammon.Client.Tests.Communication
{
    internal sealed class RecordingService : IAuthenticationService, IFriendService, IProfileService, IRegistrationService
    {
        public object Response { get; set; }
        public Exception OperationError { get; set; }
        public object[] Call { get; private set; }

        Task<AuthenticationReference.Verification> IAuthenticationService.SignInAsync(AuthenticationReference.Credentials playerCredentials)
        {
            return Respond<AuthenticationReference.Verification>(nameof(IAuthenticationService.SignInAsync), playerCredentials);
        }

        AuthenticationReference.Verification IAuthenticationService.SignIn(AuthenticationReference.Credentials playerCredentials) => throw new NotSupportedException();

        Task<AuthenticationReference.PlayerSession> IAuthenticationService.ConfirmVerificationAsync(string verificationId, string code)
        {
            return Respond<AuthenticationReference.PlayerSession>(nameof(IAuthenticationService.ConfirmVerificationAsync), verificationId, code);
        }

        AuthenticationReference.PlayerSession IAuthenticationService.ConfirmVerification(string verificationId, string code) => throw new NotSupportedException();

        Task<AuthenticationReference.Verification> IAuthenticationService.ResendVerificationAsync(string verificationId)
        {
            return Respond<AuthenticationReference.Verification>(nameof(IAuthenticationService.ResendVerificationAsync), verificationId);
        }

        AuthenticationReference.Verification IAuthenticationService.ResendVerification(string verificationId) => throw new NotSupportedException();

        Task IAuthenticationService.CancelVerificationAsync(string verificationId)
        {
            return Respond(nameof(IAuthenticationService.CancelVerificationAsync), verificationId);
        }

        void IAuthenticationService.CancelVerification(string verificationId) => throw new NotSupportedException();

        Task<AuthenticationReference.Verification> IAuthenticationService.RequestPasswordChangeAsync(string sessionId, string currentPassword, string newPassword)
        {
            return Respond<AuthenticationReference.Verification>(nameof(IAuthenticationService.RequestPasswordChangeAsync), sessionId, currentPassword, newPassword);
        }

        AuthenticationReference.Verification IAuthenticationService.RequestPasswordChange(string sessionId, string currentPassword, string newPassword) => throw new NotSupportedException();

        Task IAuthenticationService.ConfirmPasswordChangeAsync(string sessionId, string verificationId, string code)
        {
            return Respond(nameof(IAuthenticationService.ConfirmPasswordChangeAsync), sessionId, verificationId, code);
        }

        void IAuthenticationService.ConfirmPasswordChange(string sessionId, string verificationId, string code) => throw new NotSupportedException();

        Task<AuthenticationReference.Verification> IAuthenticationService.ResendPasswordChangeVerificationAsync(string sessionId, string verificationId)
        {
            return Respond<AuthenticationReference.Verification>(nameof(IAuthenticationService.ResendPasswordChangeVerificationAsync), sessionId, verificationId);
        }

        AuthenticationReference.Verification IAuthenticationService.ResendPasswordChangeVerification(string sessionId, string verificationId) => throw new NotSupportedException();

        Task IAuthenticationService.CancelPasswordChangeVerificationAsync(string sessionId, string verificationId)
        {
            return Respond(nameof(IAuthenticationService.CancelPasswordChangeVerificationAsync), sessionId, verificationId);
        }

        void IAuthenticationService.CancelPasswordChangeVerification(string sessionId, string verificationId) => throw new NotSupportedException();

        Task<FriendReference.Friend[]> IFriendService.GetFriendsAsync(string sessionId)
        {
            return Respond<FriendReference.Friend[]>(nameof(IFriendService.GetFriendsAsync), sessionId);
        }

        FriendReference.Friend[] IFriendService.GetFriends(string sessionId) => throw new NotSupportedException();

        Task<FriendReference.PendingFriendRequest[]> IFriendService.GetFriendRequestsAsync(string sessionId)
        {
            return Respond<FriendReference.PendingFriendRequest[]>(nameof(IFriendService.GetFriendRequestsAsync), sessionId);
        }

        FriendReference.PendingFriendRequest[] IFriendService.GetFriendRequests(string sessionId) => throw new NotSupportedException();

        Task IFriendService.AcceptFriendRequestAsync(string sessionId, int friendRequestId)
        {
            return Respond(nameof(IFriendService.AcceptFriendRequestAsync), sessionId, friendRequestId);
        }

        void IFriendService.AcceptFriendRequest(string sessionId, int friendRequestId) => throw new NotSupportedException();

        Task IFriendService.RejectFriendRequestAsync(string sessionId, int friendRequestId)
        {
            return Respond(nameof(IFriendService.RejectFriendRequestAsync), sessionId, friendRequestId);
        }

        void IFriendService.RejectFriendRequest(string sessionId, int friendRequestId) => throw new NotSupportedException();

        Task IFriendService.SendFriendRequestAsync(string sessionId, string identifier, bool byEmail)
        {
            return Respond(nameof(IFriendService.SendFriendRequestAsync), sessionId, identifier, byEmail);
        }

        void IFriendService.SendFriendRequest(string sessionId, string identifier, bool byEmail) => throw new NotSupportedException();

        Task IFriendService.RemoveFriendAsync(string sessionId, int friendAccountId)
        {
            return Respond(nameof(IFriendService.RemoveFriendAsync), sessionId, friendAccountId);
        }

        void IFriendService.RemoveFriend(string sessionId, int friendAccountId) => throw new NotSupportedException();

        Task<ProfileReference.PlayerProfile> IProfileService.GetPlayerProfileAsync(string sessionId)
        {
            return Respond<ProfileReference.PlayerProfile>(nameof(IProfileService.GetPlayerProfileAsync), sessionId);
        }

        ProfileReference.PlayerProfile IProfileService.GetPlayerProfile(string sessionId) => throw new NotSupportedException();

        Task<ProfileReference.PlayerProfile> IProfileService.GetFriendProfileAsync(string sessionId, int friendAccountId)
        {
            return Respond<ProfileReference.PlayerProfile>(nameof(IProfileService.GetFriendProfileAsync), sessionId, friendAccountId);
        }

        ProfileReference.PlayerProfile IProfileService.GetFriendProfile(string sessionId, int friendAccountId) => throw new NotSupportedException();

        Task<ProfileReference.Avatar[]> IProfileService.GetAvailableAvatarsAsync(string sessionId)
        {
            return Respond<ProfileReference.Avatar[]>(nameof(IProfileService.GetAvailableAvatarsAsync), sessionId);
        }

        ProfileReference.Avatar[] IProfileService.GetAvailableAvatars(string sessionId) => throw new NotSupportedException();

        Task IProfileService.ChangeAvatarAsync(string sessionId, int idAvatar)
        {
            return Respond(nameof(IProfileService.ChangeAvatarAsync), sessionId, idAvatar);
        }

        void IProfileService.ChangeAvatar(string sessionId, int idAvatar) => throw new NotSupportedException();

        Task IProfileService.UpdateDescriptionAsync(string sessionId, string description)
        {
            return Respond(nameof(IProfileService.UpdateDescriptionAsync), sessionId, description);
        }

        void IProfileService.UpdateDescription(string sessionId, string description) => throw new NotSupportedException();

        Task<RegistrationReference.Verification> IRegistrationService.RegisterAccountAsync(RegistrationReference.Account accountInformation)
        {
            return Respond<RegistrationReference.Verification>(nameof(IRegistrationService.RegisterAccountAsync), accountInformation);
        }

        RegistrationReference.Verification IRegistrationService.RegisterAccount(RegistrationReference.Account accountInformation) => throw new NotSupportedException();

        Task IRegistrationService.ConfirmRegistrationAsync(string verificationId, string code)
        {
            return Respond(nameof(IRegistrationService.ConfirmRegistrationAsync), verificationId, code);
        }

        void IRegistrationService.ConfirmRegistration(string verificationId, string code) => throw new NotSupportedException();

        Task<RegistrationReference.Verification> IRegistrationService.ResendRegistrationVerificationAsync(string verificationId)
        {
            return Respond<RegistrationReference.Verification>(nameof(IRegistrationService.ResendRegistrationVerificationAsync), verificationId);
        }

        RegistrationReference.Verification IRegistrationService.ResendRegistrationVerification(string verificationId) => throw new NotSupportedException();

        Task IRegistrationService.CancelRegistrationVerificationAsync(string verificationId)
        {
            return Respond(nameof(IRegistrationService.CancelRegistrationVerificationAsync), verificationId);
        }

        void IRegistrationService.CancelRegistrationVerification(string verificationId) => throw new NotSupportedException();

        private Task<T> Respond<T>(params object[] call)
        {
            Call = call;
            return OperationError == null ? Task.FromResult((T)Response) : Task.FromException<T>(OperationError);
        }

        private Task Respond(params object[] call)
        {
            Call = call;
            return OperationError == null ? Task.CompletedTask : Task.FromException(OperationError);
        }
    }
}
