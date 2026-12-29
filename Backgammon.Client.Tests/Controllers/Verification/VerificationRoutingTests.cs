using System;
using System.ServiceModel;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Communication;
using Backgammon.Client.Controllers;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.Controllers.Verification;

using AuthenticationReply = Backgammon.Client.AuthenticationReference.Verification;
using RegistrationReply = Backgammon.Client.RegistrationReference.Verification;
using RegistrationFault = Backgammon.Client.RegistrationReference.VerificationFault;

namespace Backgammon.Client.Tests.Controllers.Verification
{
    [TestClass]
    [DoNotParallelize]
    public sealed class VerificationRoutingTests
    {
        private const string SessionId = "verification-session";
        private const string VerificationId = "current-request";
        private const string Code = "AB123C";
        private const string ReplacementId = "replacement-request";

        private readonly PlayerSession _previous = new PlayerSession { SessionId = SessionId };
        private readonly Gateway _gateway = new Gateway();

        public enum Command
        {
            Confirm,
            Resend,
            Cancel
        }

        [TestInitialize]
        public void SaveSession()
        {
            PlayerSessionContext.SaveSession(_previous);
        }

        [TestCleanup]
        public void ClearSession()
        {
            PlayerSessionContext.ClearSession();
        }

        [TestMethod]
        [DataRow(VerificationPurpose.SignIn, Command.Confirm)]
        [DataRow(VerificationPurpose.SignIn, Command.Resend)]
        [DataRow(VerificationPurpose.SignIn, Command.Cancel)]
        [DataRow(VerificationPurpose.PasswordChange, Command.Confirm)]
        [DataRow(VerificationPurpose.PasswordChange, Command.Resend)]
        [DataRow(VerificationPurpose.PasswordChange, Command.Cancel)]
        [DataRow(VerificationPurpose.Registration, Command.Confirm)]
        [DataRow(VerificationPurpose.Registration, Command.Resend)]
        [DataRow(VerificationPurpose.Registration, Command.Cancel)]
        public async Task VerificationCommand_ForwardsToMatchingServiceAndUpdatesOnlyRelevantState(
            VerificationPurpose purpose, Command command)
        {
            var controller = new VerificationController(purpose, _gateway, _gateway);

            object result = await Execute(controller, command);

            PlayerSession expectedSession = purpose == VerificationPurpose.SignIn && command == Command.Confirm
                ? _gateway.SignedInSession : _previous;
            Assert.AreEqual((ExpectedCall(purpose, command), ExpectedResult(command), expectedSession, 1),
                (_gateway.LastCall, result, PlayerSessionContext.GetSession(), _gateway.Calls));
        }

        [TestMethod]
        [DataRow(VerificationPurpose.SignIn, Command.Confirm, false)]
        [DataRow(VerificationPurpose.SignIn, Command.Confirm, true)]
        [DataRow(VerificationPurpose.SignIn, Command.Resend, false)]
        [DataRow(VerificationPurpose.SignIn, Command.Resend, true)]
        [DataRow(VerificationPurpose.SignIn, Command.Cancel, false)]
        [DataRow(VerificationPurpose.SignIn, Command.Cancel, true)]
        [DataRow(VerificationPurpose.PasswordChange, Command.Confirm, false)]
        [DataRow(VerificationPurpose.PasswordChange, Command.Confirm, true)]
        [DataRow(VerificationPurpose.PasswordChange, Command.Resend, false)]
        [DataRow(VerificationPurpose.PasswordChange, Command.Resend, true)]
        [DataRow(VerificationPurpose.PasswordChange, Command.Cancel, false)]
        [DataRow(VerificationPurpose.PasswordChange, Command.Cancel, true)]
        [DataRow(VerificationPurpose.Registration, Command.Confirm, false)]
        [DataRow(VerificationPurpose.Registration, Command.Confirm, true)]
        [DataRow(VerificationPurpose.Registration, Command.Resend, false)]
        [DataRow(VerificationPurpose.Registration, Command.Resend, true)]
        [DataRow(VerificationPurpose.Registration, Command.Cancel, false)]
        [DataRow(VerificationPurpose.Registration, Command.Cancel, true)]
        public async Task VerificationCommand_WhenServiceFails_PropagatesFaultAndPreservesCurrentSession(
            VerificationPurpose purpose, Command command, bool transport)
        {
            Exception expected = transport ? (Exception)new CommunicationException("Verification channel interrupted.")
                : CreateServiceFault(purpose);
            _gateway.Error = expected;
            var controller = new VerificationController(purpose, _gateway, _gateway);
            Exception actual = null;

            try
            {
                await Execute(controller, command);
            }
            catch (CommunicationException error)
            {
                actual = error;
            }

            Assert.AreEqual((ExpectedCall(purpose, command), expected, _previous, 1),
                (_gateway.LastCall, actual, PlayerSessionContext.GetSession(), _gateway.Calls));
        }

        private static async Task<object> Execute(VerificationController controller, Command command)
        {
            switch (command)
            {
                case Command.Confirm:
                    return (await controller.ConfirmVerificationAsync(VerificationId, Code)).IsValid;
                case Command.Resend:
                    return await controller.ResendVerificationAsync(VerificationId);
                case Command.Cancel:
                    await controller.CancelVerificationAsync(VerificationId);
                    return null;
                default:
                    throw new ArgumentOutOfRangeException(nameof(command));
            }
        }

        private static object ExpectedResult(Command command)
        {
            switch (command)
            {
                case Command.Confirm: return true;
                case Command.Resend: return ReplacementId;
                default: return null;
            }
        }

        private static (VerificationPurpose Purpose, Command Command, string Session, string Request, string Code)
            ExpectedCall(VerificationPurpose purpose, Command command)
        {
            string session = purpose == VerificationPurpose.PasswordChange ? SessionId : null;
            return (purpose, command, session, VerificationId, command == Command.Confirm ? Code : null);
        }

        private static Exception CreateServiceFault(VerificationPurpose purpose)
        {
            if (purpose == VerificationPurpose.Registration)
            {
                return new FaultException<RegistrationFault>(new RegistrationFault { ErrorCode = ErrorCodes.RequestExpired });
            }
            return new FaultException<VerificationFault>(new VerificationFault { ErrorCode = ErrorCodes.RequestExpired });
        }

        private sealed class Gateway : IVerificationAuthenticationClient, IVerificationRegistrationClient
        {
            public (VerificationPurpose Purpose, Command Command, string Session, string Request, string Code) LastCall
                { get; private set; }
            public int Calls { get; private set; }
            public Exception Error { get; set; }
            public PlayerSession SignedInSession { get; } = new PlayerSession { SessionId = "signed-in" };

            public Task<PlayerSession> ConfirmVerificationAsync(string id, string code)
            {
                return Record(VerificationPurpose.SignIn, Command.Confirm, null, id, code, SignedInSession);
            }

            public Task<AuthenticationReply> ResendVerificationAsync(string id)
            {
                return Record(VerificationPurpose.SignIn, Command.Resend, null, id, null,
                    new AuthenticationReply { VerificationId = ReplacementId });
            }

            public Task CancelVerificationAsync(string id)
            {
                return Record(VerificationPurpose.SignIn, Command.Cancel, null, id, null, true);
            }

            public Task ConfirmPasswordChangeAsync(string session, string id, string code)
            {
                return Record(VerificationPurpose.PasswordChange, Command.Confirm, session, id, code, true);
            }

            public Task<AuthenticationReply> ResendPasswordChangeVerificationAsync(string session, string id)
            {
                return Record(VerificationPurpose.PasswordChange, Command.Resend, session, id, null,
                    new AuthenticationReply { VerificationId = ReplacementId });
            }

            public Task CancelPasswordChangeVerificationAsync(string session, string id)
            {
                return Record(VerificationPurpose.PasswordChange, Command.Cancel, session, id, null, true);
            }

            public Task ConfirmRegistrationAsync(string id, string code)
            {
                return Record(VerificationPurpose.Registration, Command.Confirm, null, id, code, true);
            }

            public Task<RegistrationReply> ResendRegistrationVerificationAsync(string id)
            {
                return Record(VerificationPurpose.Registration, Command.Resend, null, id, null,
                    new RegistrationReply { VerificationId = ReplacementId });
            }

            public Task CancelRegistrationVerificationAsync(string id)
            {
                return Record(VerificationPurpose.Registration, Command.Cancel, null, id, null, true);
            }

            private Task<T> Record<T>(VerificationPurpose purpose, Command command, string session, string id, string code, T result)
            {
                LastCall = (purpose, command, session, id, code);
                Calls++;
                return Error == null ? Task.FromResult(result) : Task.FromException<T>(Error);
            }
        }
    }
}
