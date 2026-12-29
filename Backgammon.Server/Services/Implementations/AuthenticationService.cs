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
        private readonly Action<string, string> _sendVerificationCode;
        private readonly Action<string, string, string> _deliverEmail;

        private static readonly int VerificationCodeLength = 6;
        private static readonly int MinimumPasswordLength = 8;

        private static readonly string VerificationEmailSubject = "Backgammon verification code";

        private static readonly string VerificationEmailBody = "Your verification code is: {0}";

        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(AuthenticationService));

        public AuthenticationService()
            : this(new AccountRepository())
        {
        }

        internal AuthenticationService(IAccountRepository accountRepository,
            Action<string, string> sendVerificationCode = null, VerificationManager verificationManager = null,
            Action<string, string, string> deliverEmail = null)
        {
            _accountRepository = accountRepository;
            _passwordHashService = new PasswordHashService();
            _playerSessionManager = new PlayerSessionManager();
            _codeGenerator = new CodeGenerator();
            _verificationManager = verificationManager ?? new VerificationManager();
            _sendVerificationCode = sendVerificationCode ?? SendVerificationCode;
            _deliverEmail = deliverEmail ?? EmailService.SendMessage;
        }

        public Verification SignIn(Credentials playerCredentials)
        {
            ValidateCredentials(playerCredentials);

            try
            {
                Verification verification = AuthenticatePlayer(playerCredentials);

                return verification;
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

        public PlayerSession ConfirmVerification(string verificationId, string code)
        {
            try
            {
                int accountId = _verificationManager.VerifySignIn(verificationId, code);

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

        public Verification ResendVerification(string verificationId)
        {
            Verification currentVerification = _verificationManager.GetVerificationForResend(verificationId);

            Verification replacementVerification = ResendAccountVerification(currentVerification);

            return replacementVerification;
        }

        public Verification ResendPasswordChangeVerification(
            string sessionId, string verificationId)
        {
            PlayerSession playerSession = GetPasswordChangeSession(sessionId);

            Verification currentVerification = _verificationManager.GetPasswordChangeVerificationForResend(
                verificationId, playerSession.SessionId);

            Verification replacementVerification = ResendAccountVerification(currentVerification);

            return replacementVerification;
        }

        public void CancelVerification(string verificationId)
        {
            _verificationManager.CancelVerification(verificationId);
        }

        public Verification RequestPasswordChange(
            string sessionId, string currentPassword, string newPassword)
        {
            ValidatePasswordChangeInput(currentPassword, newPassword);

            try
            {
                PlayerSession playerSession = GetPasswordChangeSession(sessionId);

                Verification verification = CreatePasswordChangeVerification(
                    playerSession, currentPassword, newPassword);

                return verification;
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

        public void ConfirmPasswordChange(string sessionId, string verificationId, string code)
        {
            try
            {
                CompletePasswordChange(sessionId, verificationId, code);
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

        public void CancelPasswordChangeVerification(string sessionId, string verificationId)
        {
            PlayerSession playerSession = GetPasswordChangeSession(sessionId);

            _verificationManager.CancelPasswordChangeVerification(
                verificationId, playerSession.SessionId);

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

        private Verification AuthenticatePlayer(Credentials playerCredentials)
        {
            string accountIdentifier = playerCredentials.Identifier.Trim();

            List<Account> matchingAccounts = FindAccounts(accountIdentifier);

            Account authenticatedAccount = GetAuthenticatedAccount(matchingAccounts, playerCredentials.Password);

            Verification verification = CreateVerification(authenticatedAccount);

            ApplicationLogger.LogInformation("A verification request was created for account {0}.",
                authenticatedAccount.IdAccountPK);

            return verification;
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

        private Verification CreateVerification(Account account)
        {
            string code = _codeGenerator.Generate(VerificationCodeLength);

            _sendVerificationCode(account.Email, code);

            Verification verification = _verificationManager.CreateVerification(account.IdAccountPK, code);

            return verification;
        }

        private void SendVerificationCode(string recipient, string code)
        {
            try
            {
                string body = string.Format(VerificationEmailBody, code);

                _deliverEmail(recipient, VerificationEmailSubject, body);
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

        private Verification BuildPasswordChangeContext(
            Account playerAccount, string sessionId, string newPassword)
        {
            var verification = new Verification
            {
                AccountId = playerAccount.IdAccountPK,
                Purpose = VerificationPurpose.PasswordChange,
                SessionId = sessionId,
                ExpectedPasswordHash = playerAccount.Password,
                NewPasswordHash = _passwordHashService.HashPassword(newPassword)
            };

            return verification;
        }

        private Verification CreatePasswordChangeVerification(
            PlayerSession playerSession, string currentPassword, string newPassword)
        {
            Account playerAccount = GetPasswordChangeAccount(playerSession.PlayerId);

            ValidateCurrentPassword(playerAccount, currentPassword);

            Verification verification = BuildPasswordChangeContext(
                playerAccount, playerSession.SessionId, newPassword);

            string verificationCode = _codeGenerator.Generate(VerificationCodeLength);

            _sendVerificationCode(playerAccount.Email, verificationCode);

            Verification pendingVerification = _verificationManager.CreatePasswordChangeVerification(
                verification, verificationCode);

            return pendingVerification;
        }

        private void CompletePasswordChange(string sessionId, string verificationId, string code)
        {
            PlayerSession playerSession = GetPasswordChangeSession(sessionId);

            Verification verifiedVerification = _verificationManager.VerifyPasswordChange(
                verificationId, code, playerSession.SessionId);

            SavePasswordChange(verifiedVerification);

            ApplicationLogger.LogInformation(
                "The password was changed successfully for account {0}.",
                verifiedVerification.AccountId);
        }

        private void SavePasswordChange(Verification verifiedVerification)
        {
            bool passwordUpdated = _accountRepository.UpdatePasswordAsync(
                verifiedVerification.AccountId,
                verifiedVerification.ExpectedPasswordHash,
                verifiedVerification.NewPasswordHash)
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

        private Verification ResendAccountVerification(Verification currentVerification)
        {
            try
            {
                Account playerAccount = _accountRepository.GetAccountByIdAsync(currentVerification.AccountId)
                    .GetAwaiter()
                    .GetResult();

                Verification replacementVerification = SendReplacementVerification(
                    currentVerification, playerAccount);

                return replacementVerification;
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

        private Verification SendReplacementVerification(
            Verification currentVerification, Account playerAccount)
        {
            string verificationCode = _codeGenerator.Generate(VerificationCodeLength);

            Verification replacementVerification = _verificationManager.PrepareReplacement(
                currentVerification.VerificationId, verificationCode);

            bool replacementActivated = false;

            try
            {
                _sendVerificationCode(playerAccount.Email, verificationCode);

                Verification activatedVerification = _verificationManager.ActivateReplacement(
                    currentVerification.VerificationId, replacementVerification.VerificationId);

                replacementActivated = true;

                return activatedVerification;
            }
            finally
            {
                if (!replacementActivated)
                {
                    _verificationManager.DiscardVerification(replacementVerification.VerificationId);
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
