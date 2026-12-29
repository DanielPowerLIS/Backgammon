using System;
using System.Configuration;
using System.Data.Entity.Core;
using System.Data.Entity.Infrastructure;
using System.Data.Entity.Validation;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using System.Net.Mail;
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
using Backgammon.Server.SupportServices.Exceptions;
using Backgammon.Server.SupportServices.Logging;
using Backgammon.Server.SupportServices.Services;

using AccountEntity = Backgammon.Server.Persistence.Data.Account;
using ProfileEntity = Backgammon.Server.Persistence.Data.Profile;

namespace Backgammon.Server.Services.Implementations
{
    public class RegistrationService : IRegistrationService
    {
        private readonly IAccountRepository _accountRepository;
        private readonly PasswordHashService _passwordHashService;

        private readonly CodeGenerator _codeGenerator;
        private readonly VerificationManager _verificationManager;
        private readonly Action<string, string> _sendVerificationCode;
        private readonly Action<string, string, string> _deliverEmail;

        private static readonly int VerificationCodeLength = 6;

        private static readonly string VerificationEmailSubject = "Backgammon verification code";

        private static readonly string VerificationEmailBody = "Your verification code is: {0}";

        private static readonly int DuplicateIndexErrorNumber = 2601;
        private static readonly int DuplicateConstraintErrorNumber = 2627;
        private static readonly int MaximumTextFieldLength = 100;
        private static readonly int MinimumPasswordLength = 8;
        private static readonly int DefaultAvatarId = 1;

        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(RegistrationService));

        public RegistrationService()
            : this(new AccountRepository())
        {
        }

        internal RegistrationService(IAccountRepository accountRepository,
            Action<string, string> sendVerificationCode = null, VerificationManager verificationManager = null,
            Action<string, string, string> deliverEmail = null)
        {
            _accountRepository = accountRepository;
            _passwordHashService = new PasswordHashService();
            _codeGenerator = new CodeGenerator();
            _verificationManager = verificationManager ?? new VerificationManager();
            _sendVerificationCode = sendVerificationCode ?? SendVerificationCode;
            _deliverEmail = deliverEmail ?? EmailService.SendMessage;
        }

        public Verification RegisterAccount(Account accountInformation)
        {
            ValidateAccountInformation(accountInformation);

            try
            {
                Verification verification =
                    CreateRegistrationVerification(accountInformation);

                return verification;
            }
            catch (EntityException entityException)
            {
                ApplicationLogger.LogError(entityException,
                    "An Entity Framework failure prevented the registration verification request.");

                throw CreateRegistrationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (SqlException databaseException)
            {
                ApplicationLogger.LogError(databaseException,
                    "A SQL Server failure prevented the registration verification request.");

                throw CreateRegistrationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (CryptographicException cryptographicException)
            {
                ApplicationLogger.LogError(cryptographicException,
                    "A cryptographic failure prevented the registration verification request.");

                throw CreateRegistrationFault(ErrorCodes.ServiceUnavailable);
            }
        }

        public void ConfirmRegistration(string verificationId, string code)
        {
            try
            {
                RegistrationContext registrationContext =
                    _verificationManager.VerifyRegistration(verificationId, code);

                RegisterValidatedAccount(registrationContext);

                ApplicationLogger.LogInformation(
                    "Account registration completed after email verification.");
            }
            catch (EntityException entityException)
            {
                throw CreateRegistrationConfirmationFault(entityException);
            }
            catch (SqlException databaseException)
            {
                throw CreateRegistrationConfirmationFault(databaseException);
            }
            catch (DbUpdateException updateException)
            {
                throw CreateRegistrationConfirmationFault(updateException);
            }
            catch (DbEntityValidationException validationException)
            {
                throw CreateRegistrationConfirmationFault(validationException);
            }
            catch (CryptographicException cryptographicException)
            {
                throw CreateRegistrationConfirmationFault(cryptographicException);
            }
            catch (AccountCodeUnavailableException accountCodeException)
            {
                throw CreateRegistrationConfirmationFault(accountCodeException);
            }
        }

        public Verification ResendRegistrationVerification(string verificationId)
        {
            try
            {
                Verification currentVerification =
                    _verificationManager.GetRegistrationVerificationForResend(verificationId);

                Verification replacementVerification =
                    SendRegistrationReplacement(currentVerification);

                return replacementVerification;
            }
            catch (CryptographicException cryptographicException)
            {
                ApplicationLogger.LogError(cryptographicException,
                    "A cryptographic failure prevented registration verification resend.");

                throw CreateRegistrationFault(ErrorCodes.ServiceUnavailable);
            }
        }

        public void CancelRegistrationVerification(string verificationId)
        {
            _verificationManager.CancelRegistrationVerification(verificationId);

            ApplicationLogger.LogInformation(
                "Registration verification was cancelled.");
        }

        private Verification SendRegistrationReplacement(
            Verification currentVerification)
        {
            string verificationCode = _codeGenerator.Generate(VerificationCodeLength);

            Verification replacementVerification =
                _verificationManager.PrepareReplacement(
                    currentVerification.VerificationId, verificationCode);

            bool replacementActivated = false;

            try
            {
                _sendVerificationCode(
                    currentVerification.RegistrationContext.Email, verificationCode);

                Verification activatedVerification =
                    _verificationManager.ActivateReplacement(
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

        private AccountEntity CreateAccount(RegistrationContext registrationContext)
        {
            ProfileEntity playerProfile = CreateProfile(registrationContext.Username);

            var playerAccount = new AccountEntity
            {
                Email = registrationContext.Email,
                Password = registrationContext.PasswordHash,
                RegistrationDate = DateTime.UtcNow,
                Name = registrationContext.Name,
                PaternalSurname = registrationContext.PaternalSurname,
                MaternalSurname = registrationContext.MaternalSurname,
                Profile = playerProfile
            };

            return playerAccount;
        }

        private ProfileEntity CreateProfile(string playerUsername)
        {
            var playerProfile = new ProfileEntity
            {
                Username = playerUsername,
                Wins = 0,
                Points = 0,
                IdAvatarFK = DefaultAvatarId,
            };

            return playerProfile;
        }

        private void ValidateAccountInformation(Account accountInformation)
        {
            ValidateRequiredFields(accountInformation);
            ValidateFieldLengths(accountInformation);
            ValidateUsernameFormat(accountInformation.Username);

            string emailAddress = accountInformation.Email.Trim();

            if (!HasValidEmailFormat(emailAddress))
            {
                ApplicationLogger.LogWarning(
                    "Account registration was rejected because the email address format is invalid. Code: {0}",
                    ErrorCodes.InvalidInput);

                throw CreateRegistrationFault(ErrorCodes.InvalidInput);
            }

            ValidatePasswordFormat(accountInformation.Password);
        }

        private void ValidateUsernameFormat(string playerUsername)
        {
            if (playerUsername.Contains("@"))
            {
                ApplicationLogger.LogWarning(
                    "Account registration was rejected because the username format is invalid. Code: {0}",
                    ErrorCodes.InvalidInput);

                throw CreateRegistrationFault(ErrorCodes.InvalidInput);
            }
        }

        private void ValidateAvailability(string emailAddress, string playerUsername)
        {
            string normalizedEmail = emailAddress.Trim();
            string normalizedUsername = playerUsername.Trim();

            bool emailRegistered = _accountRepository
                .IsEmailRegisteredAsync(normalizedEmail).GetAwaiter().GetResult();

            if (emailRegistered)
            {
                ApplicationLogger.LogWarning(
                    "Account registration was rejected because the email address is already registered. Code: {0}",
                    ErrorCodes.EmailAlreadyRegistered);

                throw CreateRegistrationFault(ErrorCodes.EmailAlreadyRegistered);
            }

            bool usernameRegistered = _accountRepository
                .IsUsernameRegisteredAsync(normalizedUsername).GetAwaiter().GetResult();

            if (usernameRegistered)
            {
                ApplicationLogger.LogWarning(
                    "Account registration was rejected because the username is already in use. Code: {0}",
                    ErrorCodes.UsernameAlreadyTaken);

                throw CreateRegistrationFault(ErrorCodes.UsernameAlreadyTaken);
            }
        }

        private void ValidateRequiredFields(Account accountInformation)
        {
            if (accountInformation == null ||
                string.IsNullOrWhiteSpace(accountInformation.Email) ||
                string.IsNullOrWhiteSpace(accountInformation.Password) ||
                string.IsNullOrWhiteSpace(accountInformation.Username) ||
                string.IsNullOrWhiteSpace(accountInformation.Name) ||
                string.IsNullOrWhiteSpace(accountInformation.PaternalSurname) ||
                string.IsNullOrWhiteSpace(accountInformation.MaternalSurname))
            {
                ApplicationLogger.LogWarning(
                    "Account registration was rejected because required fields are missing. Code: {0}",
                    ErrorCodes.InvalidInput);

                throw CreateRegistrationFault(ErrorCodes.InvalidInput);
            }
        }

        private void ValidateFieldLengths(Account accountInformation)
        {
            string[] registrationFields =
            {
                accountInformation.Email,
                accountInformation.Username,
                accountInformation.Name,
                accountInformation.PaternalSurname,
                accountInformation.MaternalSurname
            };

            foreach (string registrationField in registrationFields)
            {
                if (registrationField.Trim().Length > MaximumTextFieldLength)
                {
                    ApplicationLogger.LogWarning(
                        "Account registration was rejected because a text field exceeds the allowed length. Code: {0}",
                        ErrorCodes.InvalidInput);

                    throw CreateRegistrationFault(ErrorCodes.InvalidInput);
                }
            }
        }

        private bool HasValidEmailFormat(string emailAddress)
        {
            if (string.IsNullOrWhiteSpace(emailAddress) ||
                emailAddress.Any(char.IsWhiteSpace))
            {
                return false;
            }

            try
            {
                var parsedAddress = new MailAddress(emailAddress);

                bool validEmailFormat =
                    string.Equals(parsedAddress.Address, emailAddress, StringComparison.Ordinal) &&
                    Uri.CheckHostName(parsedAddress.Host) == UriHostNameType.Dns &&
                    !parsedAddress.Host.Contains("_") &&
                    parsedAddress.Host.Contains(".") &&
                    !parsedAddress.Host.EndsWith(".", StringComparison.Ordinal) &&
                    !parsedAddress.Host.Contains("..");

                return validEmailFormat;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        private void ValidatePasswordFormat(string suppliedPassword)
        {
            bool hasMinimumLength = suppliedPassword.Length >= MinimumPasswordLength;

            bool hasSpecialCharacter = suppliedPassword.Any(
                passwordCharacter => char.IsPunctuation(passwordCharacter) ||
                    char.IsSymbol(passwordCharacter));

            if (!hasMinimumLength || !hasSpecialCharacter)
            {
                ApplicationLogger.LogWarning(
                    "Account registration was rejected because the password does not meet the format requirements. Code: {0}",
                    ErrorCodes.InvalidInput);

                throw CreateRegistrationFault(ErrorCodes.InvalidInput);
            }
        }

        private FaultException<RegistrationFault> CreateRegistrationFault(
            string errorCode)
        {
            var registrationFault = new RegistrationFault
            {
                ErrorCode = errorCode
            };

            var faultException = new FaultException<RegistrationFault>(registrationFault);

            return faultException;
        }

        private bool IsUniqueViolation(Exception errorException)
        {
            for (Exception currentException = errorException;
                currentException != null;
                currentException = currentException.InnerException)
            {
                if (currentException is SqlException databaseException)
                {
                    bool duplicateDetected = databaseException.Errors.Cast<SqlError>()
                        .Any(databaseError =>
                            databaseError.Number == DuplicateIndexErrorNumber ||
                            databaseError.Number == DuplicateConstraintErrorNumber);

                    if (duplicateDetected)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private void RegisterValidatedAccount(RegistrationContext accountInformation)
        {
            ValidateAvailability(accountInformation.Email, accountInformation.Username);

            AccountEntity playerAccount = CreateAccount(accountInformation);

            try
            {
                _accountRepository.CreateAccountAsync(playerAccount).GetAwaiter().GetResult();
            }
            catch (DbUpdateException updateException)
            {
                bool duplicateDetected = IsUniqueViolation(updateException);

                if (!duplicateDetected)
                {
                    throw;
                }

                ValidateAvailability(accountInformation.Email, accountInformation.Username);

                ApplicationLogger.LogError(
                    updateException,
                    "Account creation was blocked by a database uniqueness conflict.");

                throw CreateRegistrationFault(ErrorCodes.ServiceUnavailable);
            }
            catch (SqlException databaseException)
            {
                bool duplicateDetected = IsUniqueViolation(databaseException);

                if (!duplicateDetected)
                {
                    throw;
                }

                ValidateAvailability(accountInformation.Email, accountInformation.Username);

                ApplicationLogger.LogError(
                    databaseException,
                    "Account creation was blocked by a SQL uniqueness conflict.");

                throw CreateRegistrationFault(ErrorCodes.ServiceUnavailable);
            }
        }

        private RegistrationContext BuildRegistrationContext(Account accountInformation)
        {
            string passwordHash = _passwordHashService.HashPassword(
                accountInformation.Password);

            var registrationContext = new RegistrationContext
            {
                Email = accountInformation.Email.Trim(),
                Username = accountInformation.Username.Trim(),
                Name = accountInformation.Name.Trim(),
                PaternalSurname = accountInformation.PaternalSurname.Trim(),
                MaternalSurname = accountInformation.MaternalSurname.Trim(),
                PasswordHash = passwordHash
            };

            return registrationContext;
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
                throw CreateVerificationEmailFault(configurationException);
            }
            catch (ParseException addressException)
            {
                throw CreateVerificationEmailFault(addressException);
            }
            catch (SocketException socketException)
            {
                throw CreateVerificationEmailFault(socketException);
            }
            catch (SslHandshakeException handshakeException)
            {
                throw CreateVerificationEmailFault(handshakeException);
            }
            catch (SaslException saslException)
            {
                throw CreateVerificationEmailFault(saslException);
            }
            catch (MailKit.Security.AuthenticationException authenticationException)
            {
                throw CreateVerificationEmailFault(authenticationException);
            }
            catch (SmtpCommandException commandException)
            {
                throw CreateVerificationEmailFault(commandException);
            }
            catch (SmtpProtocolException protocolException)
            {
                throw CreateVerificationEmailFault(protocolException);
            }
            catch (IOException communicationException)
            {
                throw CreateVerificationEmailFault(communicationException);
            }
            catch (NotSupportedException securityException)
            {
                throw CreateVerificationEmailFault(securityException);
            }
        }

        private Verification CreateRegistrationVerification(Account accountInformation)
        {
            ValidateAvailability(accountInformation.Email, accountInformation.Username);

            RegistrationContext registrationContext = BuildRegistrationContext(
                accountInformation);

            string verificationCode = _codeGenerator.Generate(VerificationCodeLength);

            Verification verification =
                _verificationManager.CreateRegistrationVerification(
                    registrationContext, verificationCode);

            bool verificationSent = false;

            try
            {
                _sendVerificationCode(registrationContext.Email, verificationCode);
                verificationSent = true;

                return verification;
            }
            finally
            {
                if (!verificationSent)
                {
                    _verificationManager.DiscardVerification(verification.VerificationId);
                }
            }
        }

        private FaultException<RegistrationFault> CreateRegistrationConfirmationFault(
            Exception confirmationException)
        {
            ApplicationLogger.LogError(confirmationException,
                "An infrastructure failure prevented registration confirmation.");

            FaultException<RegistrationFault> registrationException =
                CreateRegistrationFault(ErrorCodes.ServiceUnavailable);

            return registrationException;
        }

        private FaultException<RegistrationFault> CreateVerificationEmailFault(
            Exception emailException)
        {
            ApplicationLogger.LogError(emailException,
                "The registration verification email could not be sent.");

            FaultException<RegistrationFault> registrationException =
                CreateRegistrationFault(ErrorCodes.ServiceUnavailable);

            return registrationException;
        }
    }
}
