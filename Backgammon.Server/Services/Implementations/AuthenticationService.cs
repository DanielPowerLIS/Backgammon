using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data.Entity.Core;
using System.Data.Entity.Infrastructure;
using System.Data.Entity.Validation;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.ServiceModel;

using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

using Backgammon.Server.Persistence.Repositories;
using Backgammon.Server.Persistence.Repositories.InterfacesRepositories;
using Backgammon.Server.Services.Contracts;
using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;
using Backgammon.Server.SupportServices.Logging;
using Backgammon.Server.SupportServices.Services;

using Account = Backgammon.Server.Persistence.Data.Account;

namespace Backgammon.Server.Services.Implementations
{
    public class AuthenticationService : IAuthenticationService
    {
        private readonly IAccountRepository _accountRepository;
        private readonly PasswordHashService _passwordHashService;
        private readonly PlayerSessionManager _playerSessionManager;
        private readonly CodeGenerator _codeGenerator;
        private readonly VerificationManager _verificationManager;

        private static readonly int VerificationCodeLength = 6;
        private static readonly int MinimumPasswordLength = 8;

        private static readonly string VerificationEmailSubject = "Backgammon verification code";

        private static readonly string VerificationEmailBody = "Your verification code is: {0}";

        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(AuthenticationService));

        public AuthenticationService()
        {
            _accountRepository = new AccountRepository();
            _passwordHashService = new PasswordHashService();
            _playerSessionManager = new PlayerSessionManager();
            _codeGenerator = new CodeGenerator();
            _verificationManager = new VerificationManager();
        }

        public VerificationRequest SignIn(Credentials playerCredentials)
        {
            ValidateCredentials(playerCredentials);

            try
            {
                VerificationRequest request = AuthenticatePlayer(playerCredentials);

                return request;
            }
            catch (EntityException entityException)
            {
                ApplicationLogger.LogError(entityException,
                    "An Entity Framework failure prevented sign-in from completing.");

                throw CreateAuthenticationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (SqlException databaseException)
            {
                ApplicationLogger.LogError(databaseException,
                    "A SQL Server failure prevented sign-in from completing.");

                throw CreateAuthenticationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (CryptographicException cryptographicException)
            {
                ApplicationLogger.LogError(cryptographicException,
                    "A cryptographic failure prevented sign-in from completing.");

                throw CreateAuthenticationFault(ErrorCodes.ServiceUnavailable);
            }
        }

        public PlayerSession ConfirmVerification(string requestId, string code)
        {
            try
            {
                int accountId = _verificationManager.VerifyRequest(requestId, code);

                PlayerSession playerSession = CreateAuthenticatedSession(accountId);

                ApplicationLogger.LogInformation("Player {0} signed in after completing verification.",
                    playerSession.PlayerId);

                return playerSession;
            }
            catch (EntityException entityException)
            {
                ApplicationLogger.LogError(entityException,
                    "An Entity Framework failure prevented verified sign-in from completing.");

                throw CreateAuthenticationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (SqlException databaseException)
            {
                ApplicationLogger.LogError(databaseException,
                    "A SQL Server failure prevented verified sign-in from completing.");

                throw CreateAuthenticationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (CryptographicException cryptographicException)
            {
                ApplicationLogger.LogError(cryptographicException,
                    "A cryptographic failure prevented verified sign-in from completing.");

                throw CreateAuthenticationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogWarning(
                    "Verified sign-in was rejected because the account was not found. Code: {0}",
                    ErrorCodes.InvalidCredentials);

                throw CreateAuthenticationFault(ErrorCodes.InvalidCredentials);
            }
        }

        public VerificationRequest ResendVerification(string requestId)
        {
            VerificationRequest currentRequest = _verificationManager.GetRequestForResend(requestId);

            VerificationRequest replacementRequest = ResendVerificationRequest(currentRequest);

            return replacementRequest;
        }

        public VerificationRequest ResendPasswordChangeVerification(
            string sessionId, string requestId)
        {
            PlayerSession playerSession = GetPasswordChangeSession(sessionId);

            VerificationRequest currentRequest = _verificationManager.GetPasswordChangeRequestForResend(
                requestId, playerSession.SessionId);

            VerificationRequest replacementRequest = ResendVerificationRequest(currentRequest);

            return replacementRequest;
        }

        public void CancelVerification(string requestId)
        {
            _verificationManager.CancelRequest(requestId);
        }

        public VerificationRequest RequestPasswordChange(
            string sessionId, string currentPassword, string newPassword)
        {
            ValidatePasswordChangeInput(currentPassword, newPassword);

            try
            {
                PlayerSession playerSession = GetPasswordChangeSession(sessionId);

                VerificationRequest verificationRequest = CreatePasswordChangeVerification(
                    playerSession, currentPassword, newPassword);

                return verificationRequest;
            }
            catch (EntityException entityException)
            {
                ApplicationLogger.LogError(entityException,
                    "An Entity Framework failure prevented the password change request.");

                throw CreateAuthenticationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (SqlException databaseException)
            {
                ApplicationLogger.LogError(databaseException,
                    "A SQL Server failure prevented the password change request.");

                throw CreateAuthenticationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (CryptographicException cryptographicException)
            {
                ApplicationLogger.LogError(cryptographicException,
                    "A cryptographic failure prevented the password change request.");

                throw CreateAuthenticationFault(ErrorCodes.ServiceUnavailable);
            }
        }

        public void ConfirmPasswordChange(string sessionId, string requestId, string code)
        {
            try
            {
                CompletePasswordChange(sessionId, requestId, code);
            }
            catch (EntityException entityException)
            {
                ApplicationLogger.LogError(entityException,
                    "An Entity Framework failure prevented password change confirmation.");

                throw CreateAuthenticationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (SqlException databaseException)
            {
                ApplicationLogger.LogError(databaseException,
                    "A SQL Server failure prevented password change confirmation.");

                throw CreateAuthenticationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (DbUpdateException updateException)
            {
                ApplicationLogger.LogError(updateException,
                    "The new password could not be saved to the database.");

                throw CreateAuthenticationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (DbEntityValidationException validationException)
            {
                ApplicationLogger.LogError(validationException,
                    "Entity validation failed while saving the new password.");

                throw CreateAuthenticationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (CryptographicException cryptographicException)
            {
                ApplicationLogger.LogError(cryptographicException,
                    "A cryptographic failure prevented password change confirmation.");

                throw CreateAuthenticationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogWarning(
                    "Password change confirmation was rejected because the account was not found. Code: {0}",
                    ErrorCodes.InvalidRequest);

                throw CreateAuthenticationFault(ErrorCodes.InvalidRequest);
            }
        }

        public void CancelPasswordChangeVerification(string sessionId, string requestId)
        {
            PlayerSession playerSession = GetPasswordChangeSession(sessionId);

            _verificationManager.CancelPasswordChangeRequest(
                requestId, playerSession.SessionId);

            ApplicationLogger.LogInformation(
                "Password change verification was cancelled for player {0}.",
                playerSession.PlayerId);
        }

        private PlayerSession CreateAuthenticatedSession(int accountId)
        {
            Account account = _accountRepository.GetAccountByIdAsync(accountId).GetAwaiter().GetResult();

            if (account.Profile == null)
            {
                ApplicationLogger.LogError(
                    null,
                    "Verified sign-in failed because account {0} has no player profile.",
                    accountId);

                throw CreateAuthenticationFault(ErrorCodes.InvalidCredentials);
            }

            PlayerSession playerSession = _playerSessionManager.CreateSession(account.Profile.IdProfilePK,
                account.Profile.Username);

            return playerSession;
        }

        private VerificationRequest AuthenticatePlayer(Credentials playerCredentials)
        {
            string accountIdentifier = playerCredentials.Identifier.Trim();

            List<Account> matchingAccounts = FindAccounts(accountIdentifier);

            Account authenticatedAccount = GetAuthenticatedAccount(matchingAccounts, playerCredentials.Password);

            VerificationRequest request = CreateVerificationRequest(authenticatedAccount);

            ApplicationLogger.LogInformation("A verification request was created for account {0}.",
                authenticatedAccount.IdAccountPK);

            return request;
        }

        private List<Account> FindAccounts(string accountIdentifier)
        {
            List<Account> matchingAccounts = _accountRepository
                .GetAccountsByIdentifierAsync(accountIdentifier)
                .GetAwaiter()
                .GetResult();

            return matchingAccounts;
        }

        private Account GetAuthenticatedAccount(List<Account> matchingAccounts, string suppliedPassword)
        {
            Account[] authenticatedAccounts = matchingAccounts
                .Where(playerAccount => playerAccount.Profile != null &&
                    _passwordHashService.VerifyPassword(suppliedPassword, playerAccount.Password)).ToArray();

            if (authenticatedAccounts.Length != 1)
            {
                ApplicationLogger.LogWarning(
                    "Sign-in was rejected because the credentials could not be verified. Code: {0}",
                    ErrorCodes.InvalidCredentials);

                throw CreateAuthenticationFault(ErrorCodes.InvalidCredentials);
            }

            Account authenticatedAccount = authenticatedAccounts[0];

            return authenticatedAccount;
        }

        private void ValidateCredentials(Credentials playerCredentials)
        {
            if (playerCredentials == null ||
                string.IsNullOrWhiteSpace(playerCredentials.Identifier) ||
                string.IsNullOrWhiteSpace(playerCredentials.Password))
            {
                ApplicationLogger.LogWarning(
                    "Sign-in was rejected because required credentials are missing. Code: {0}",
                    ErrorCodes.InvalidInput);

                throw CreateAuthenticationFault(ErrorCodes.InvalidInput);
            }
        }

        private VerificationRequest CreateVerificationRequest(Account account)
        {
            string code = _codeGenerator.Generate(VerificationCodeLength);

            SendVerificationCode(account.Email, code);

            VerificationRequest request = _verificationManager.CreateRequest(account.IdAccountPK, code);

            return request;
        }

        private void SendVerificationCode(string recipient, string code)
        {
            try
            {
                string body = string.Format(VerificationEmailBody, code);

                var emailService = new EmailService();

                emailService.Send(recipient, VerificationEmailSubject, body);
            }
            catch (ConfigurationErrorsException configurationException)
            {
                ApplicationLogger.LogError(configurationException,
                    "The email configuration prevented the verification message from being sent.");

                throw CreateAuthenticationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (ParseException addressException)
            {
                ApplicationLogger.LogError(addressException,
                    "The recipient address could not be parsed.");

                throw CreateAuthenticationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (SocketException socketException)
            {
                ApplicationLogger.LogError(socketException,
                    "A network failure prevented connection to the email server.");

                throw CreateAuthenticationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (SslHandshakeException handshakeException)
            {
                ApplicationLogger.LogError(handshakeException,
                    "TLS negotiation with the email server failed.");

                throw CreateAuthenticationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (SaslException saslException)
            {
                ApplicationLogger.LogError(saslException,
                    "A SASL failure prevented authentication with the email server.");

                throw CreateAuthenticationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (MailKit.Security.AuthenticationException authenticationException)
            {
                ApplicationLogger.LogError(authenticationException,
                    "The email server rejected the sender credentials.");

                throw CreateAuthenticationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (SmtpCommandException commandException)
            {
                ApplicationLogger.LogError(commandException,
                    "An SMTP command failed while sending the verification message.");

                throw CreateAuthenticationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (SmtpProtocolException protocolException)
            {
                ApplicationLogger.LogError(protocolException,
                    "An SMTP protocol failure prevented the verification message from being sent.");

                throw CreateAuthenticationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (IOException communicationException)
            {
                ApplicationLogger.LogError(communicationException,
                    "An input/output failure occurred while communicating with the email server.");

                throw CreateAuthenticationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (NotSupportedException securityException)
            {
                ApplicationLogger.LogError(securityException,
                    "The email server does not support the required STARTTLS connection.");

                throw CreateAuthenticationFault(ErrorCodes.ServiceUnavailable);
            }
        }

        private void ValidatePasswordChangeInput(string currentPassword, string newPassword)
        {
            if (string.IsNullOrWhiteSpace(currentPassword) ||
                string.IsNullOrWhiteSpace(newPassword))
            {
                ApplicationLogger.LogWarning(
                    "Password change was rejected because required password fields are missing. Code: {0}",
                    ErrorCodes.InvalidInput);

                throw CreateAuthenticationFault(ErrorCodes.InvalidInput);
            }

            bool hasMinimumLength = newPassword.Length >= MinimumPasswordLength;
            bool hasSpecialCharacter = newPassword.Any(
                passwordCharacter => char.IsPunctuation(passwordCharacter) || char.IsSymbol(passwordCharacter));
            bool passwordsDiffer = !string.Equals(
                currentPassword, newPassword, StringComparison.Ordinal);

            if (!hasMinimumLength || !hasSpecialCharacter || !passwordsDiffer)
            {
                ApplicationLogger.LogWarning(
                    "Password change was rejected because the supplied passwords do not meet the change requirements. Code: {0}",
                    ErrorCodes.InvalidInput);

                throw CreateAuthenticationFault(ErrorCodes.InvalidInput);
            }
        }

        private PlayerSession GetPasswordChangeSession(string sessionId)
        {
            try
            {
                PlayerSession playerSession = _playerSessionManager.GetSession(sessionId, true);

                if (playerSession.IsGuest)
                {
                    ApplicationLogger.LogWarning(
                        "Password change access was rejected because the session belongs to a guest. Code: {0}",
                        ErrorCodes.AccessDenied);

                    throw CreateAuthenticationFault(ErrorCodes.AccessDenied);
                }

                return playerSession;
            }
            catch (UnauthorizedAccessException)
            {
                ApplicationLogger.LogWarning(
                    "Password change access was rejected because the session is unavailable or expired. Code: {0}",
                    ErrorCodes.SessionExpired);

                throw CreateAuthenticationFault(ErrorCodes.SessionExpired);
            }
        }

        private Account GetPasswordChangeAccount(int profileId)
        {
            try
            {
                Account playerAccount = _accountRepository.GetAccountByProfileIdAsync(profileId)
                    .GetAwaiter()
                    .GetResult();

                return playerAccount;
            }
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogWarning(
                    "Password change was rejected because the account was not found. Code: {0}",
                    ErrorCodes.InvalidCredentials);

                throw CreateAuthenticationFault(ErrorCodes.InvalidCredentials);
            }
        }

        private void ValidateCurrentPassword(Account playerAccount, string currentPassword)
        {
            bool passwordMatches = _passwordHashService.VerifyPassword(currentPassword, playerAccount.Password);

            if (!passwordMatches)
            {
                ApplicationLogger.LogWarning(
                    "Password change was rejected because the current password could not be verified. Code: {0}",
                    ErrorCodes.InvalidCredentials);

                throw CreateAuthenticationFault(ErrorCodes.InvalidCredentials);
            }
        }

        private VerificationRequest BuildPasswordChangeContext(
            Account playerAccount, string sessionId, string newPassword)
        {
            var passwordChangeRequest = new VerificationRequest
            {
                AccountId = playerAccount.IdAccountPK,
                Purpose = VerificationPurpose.PasswordChange,
                SessionId = sessionId,
                ExpectedPasswordHash = playerAccount.Password,
                NewPasswordHash = _passwordHashService.HashPassword(newPassword)
            };

            return passwordChangeRequest;
        }

        private VerificationRequest CreatePasswordChangeVerification(
            PlayerSession playerSession, string currentPassword, string newPassword)
        {
            Account playerAccount = GetPasswordChangeAccount(playerSession.PlayerId);

            ValidateCurrentPassword(playerAccount, currentPassword);

            VerificationRequest passwordChangeRequest = BuildPasswordChangeContext(
                playerAccount, playerSession.SessionId, newPassword);

            string verificationCode = _codeGenerator.Generate(VerificationCodeLength);

            SendVerificationCode(playerAccount.Email, verificationCode);

            VerificationRequest verificationRequest = _verificationManager.CreatePasswordChangeRequest(
                passwordChangeRequest, verificationCode);

            return verificationRequest;
        }

        private void CompletePasswordChange(string sessionId, string requestId, string code)
        {
            PlayerSession playerSession = GetPasswordChangeSession(sessionId);

            VerificationRequest verifiedRequest = _verificationManager.VerifyPasswordChangeRequest(
                requestId, code, playerSession.SessionId);

            SavePasswordChange(verifiedRequest);

            ApplicationLogger.LogInformation(
                "The password was changed successfully for account {0}.",
                verifiedRequest.AccountId);
        }

        private void SavePasswordChange(VerificationRequest verifiedRequest)
        {
            bool passwordUpdated = _accountRepository.UpdatePasswordAsync(
                verifiedRequest.AccountId,
                verifiedRequest.ExpectedPasswordHash,
                verifiedRequest.NewPasswordHash)
                .GetAwaiter()
                .GetResult();

            if (!passwordUpdated)
            {
                ApplicationLogger.LogWarning(
                    "Password change was rejected because the stored password changed before confirmation. Code: {0}",
                    ErrorCodes.InvalidRequest);

                throw CreateAuthenticationFault(ErrorCodes.InvalidRequest);
            }
        }

        private VerificationRequest ResendVerificationRequest(VerificationRequest currentRequest)
        {
            try
            {
                Account playerAccount = _accountRepository.GetAccountByIdAsync(currentRequest.AccountId)
                    .GetAwaiter()
                    .GetResult();

                VerificationRequest replacementRequest = SendReplacementVerification(
                    currentRequest, playerAccount);

                return replacementRequest;
            }
            catch (EntityException entityException)
            {
                ApplicationLogger.LogError(entityException,
                    "An Entity Framework failure prevented verification code resend.");

                throw CreateAuthenticationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (SqlException databaseException)
            {
                ApplicationLogger.LogError(databaseException,
                    "A SQL Server failure prevented verification code resend.");

                throw CreateAuthenticationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (CryptographicException cryptographicException)
            {
                ApplicationLogger.LogError(cryptographicException,
                    "A cryptographic failure prevented verification code resend.");

                throw CreateAuthenticationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogWarning(
                    "Verification code resend was rejected because the account was not found. Code: {0}",
                    ErrorCodes.InvalidRequest);

                throw CreateAuthenticationFault(ErrorCodes.InvalidRequest);
            }
        }

        private VerificationRequest SendReplacementVerification(
            VerificationRequest currentRequest, Account playerAccount)
        {
            string verificationCode = _codeGenerator.Generate(VerificationCodeLength);

            VerificationRequest replacementRequest = _verificationManager.PrepareReplacement(
                currentRequest.RequestId, verificationCode);

            bool replacementActivated = false;

            try
            {
                SendVerificationCode(playerAccount.Email, verificationCode);

                VerificationRequest activatedRequest = _verificationManager.ActivateReplacement(
                    currentRequest.RequestId, replacementRequest.RequestId);

                replacementActivated = true;

                return activatedRequest;
            }
            finally
            {
                if (!replacementActivated)
                {
                    _verificationManager.DiscardRequest(replacementRequest.RequestId);
                }
            }
        }

        private FaultException<AuthenticationFault> CreateAuthenticationFault(
            string errorCode)
        {
            var authenticationFault = new AuthenticationFault
            {
                ErrorCode = errorCode
            };

            var faultException = new FaultException<AuthenticationFault>(authenticationFault);

            return faultException;
        }
    }
}
