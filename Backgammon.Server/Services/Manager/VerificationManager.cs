using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ServiceModel;

using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.SupportServices;
using Backgammon.Server.SupportServices.Logging;
using Backgammon.Server.SupportServices.Services;

namespace Backgammon.Server.Services.Manager
{
    internal class VerificationManager
    {
        private static readonly TimeSpan VerificationLifetime = TimeSpan.FromMinutes(5);

        private static readonly TimeSpan ResendInterval = TimeSpan.FromSeconds(30);

        private static readonly int MaximumAttempts = 5;

        private static readonly IApplicationLogger ApplicationLogger = 
            new Log4NetApplicationLogger(typeof(VerificationManager));

        private static readonly ConcurrentDictionary<string, Verification> PendingVerifications =
            new ConcurrentDictionary<string, Verification>();

        private static readonly ConcurrentDictionary<int, VerificationState> AccountStates =
            new ConcurrentDictionary<int, VerificationState>();

        private static readonly ConcurrentDictionary<string, VerificationState> RegistrationStates =
             new ConcurrentDictionary<string, VerificationState>(StringComparer.OrdinalIgnoreCase);

        private readonly HashService _hashService;
        private readonly Func<DateTime> _utcNow;

        public VerificationManager()
            : this(() => DateTime.UtcNow)
        {
        }

        internal VerificationManager(Func<DateTime> utcNow)
        {
            _hashService = new HashService();
            _utcNow = utcNow;
        }

        public int VerifySignIn(string verificationId, string code)
        {
            Verification verification = GetSavedVerification(verificationId);
            VerificationState accountState = GetVerificationState(verification);

            lock (accountState.Queue)
            {
                Verification currentVerification = GetSavedVerification(verificationId);
                ValidateCurrentVerification(accountState, currentVerification);
                ValidateVerificationPurpose(currentVerification, VerificationPurpose.SignIn);
                ValidateCode(currentVerification, code);

                CompleteVerification(currentVerification, accountState);

                return currentVerification.AccountId;
            }
        }

        public Verification GetVerificationForResend(string verificationId)
        {
            Verification verification = GetVerificationForOperation(
                verificationId, VerificationPurpose.SignIn, string.Empty);

            return verification;
        }

        public Verification GetPasswordChangeVerificationForResend(
            string verificationId, string sessionId)
        {
            Verification verification = GetVerificationForOperation(
                verificationId, VerificationPurpose.PasswordChange, sessionId);

            return verification;
        }

        public Verification GetRegistrationVerificationForResend(string verificationId)
        {
            Verification verification = GetVerificationForOperation(
                verificationId, VerificationPurpose.Registration, string.Empty);

            return verification;
        }

        public Verification PrepareReplacement(string verificationId, string code)
        {
            Verification currentVerification = GetSavedVerification(verificationId);
            VerificationState accountState = GetVerificationState(currentVerification);

            lock (accountState.Queue)
            {
                currentVerification = GetSavedVerification(verificationId);
                ValidateCurrentVerification(accountState, currentVerification);
                ValidateResendInterval(accountState);

                Verification replacementVerification = BuildVerification(
                    currentVerification.AccountId, code);

                CopyVerificationContext(currentVerification, replacementVerification);
                SaveVerification(replacementVerification);

                accountState.ReplacementVerificationId = replacementVerification.VerificationId;

                Verification verificationCopy = CopyVerification(replacementVerification);

                return verificationCopy;
            }
        }

        public Verification ActivateReplacement(
            string previousVerificationId, string replacementVerificationId)
        {
            Verification previousVerification = GetSavedVerification(previousVerificationId);
            VerificationState accountState = GetVerificationState(previousVerification);

            lock (accountState.Queue)
            {
                previousVerification = GetSavedVerification(previousVerificationId);
                ValidateCurrentVerification(accountState, previousVerification);

                Verification replacementVerification = GetSavedVerification(replacementVerificationId);

                if (replacementVerification.AccountId != previousVerification.AccountId ||
                    accountState.ReplacementVerificationId != replacementVerificationId)
                {
                    ApplicationLogger.LogWarning(
                        "Verification replacement was rejected because it does not match the current request. Code: {0}",
                        ErrorCodes.RequestNotFound);

                    throw CreateVerificationFault(ErrorCodes.RequestNotFound);
                }

                ValidateVerificationAccess(
                    replacementVerification, previousVerification.Purpose, previousVerification.SessionId);

                RemoveVerification(previousVerificationId);

                accountState.CurrentVerificationId = replacementVerificationId;
                accountState.ReplacementVerificationId = string.Empty;
                accountState.LastEmailSentUtc = _utcNow();

                Verification verificationCopy = CopyVerification(replacementVerification);

                return verificationCopy;
            }
        }

        public void DiscardVerification(string verificationId)
        {
            if (string.IsNullOrWhiteSpace(verificationId))
            {
                return;
            }

            Verification verification;

            if (!PendingVerifications.TryGetValue(verificationId, out verification))
            {
                return;
            }

            VerificationState verificationState = GetVerificationState(verification);

            lock (verificationState.Queue)
            {
                RemoveVerification(verificationId);

                if (verificationState.CurrentVerificationId == verificationId)
                {
                    verificationState.CurrentVerificationId = string.Empty;
                }

                if (verificationState.ReplacementVerificationId == verificationId)
                {
                    verificationState.ReplacementVerificationId = string.Empty;
                }
            }
        }

        public void CancelVerification(string verificationId)
        {
            CancelVerification(verificationId, VerificationPurpose.SignIn, string.Empty);
        }

        public void CancelPasswordChangeVerification(string verificationId, string sessionId)
        {
            CancelVerification(verificationId, VerificationPurpose.PasswordChange, sessionId);
        }

        public void CancelRegistrationVerification(string verificationId)
        {
            CancelVerification(verificationId, VerificationPurpose.Registration, string.Empty);
        }

        public Verification CreateVerification(int accountId, string code)
        {
            if (accountId <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(accountId));
            }

            VerificationState accountState = GetAccountState(accountId);
            Verification verificationCopy;

            lock (accountState.Queue)
            {
                Verification verification = BuildVerification(accountId, code);
                SaveVerification(verification);
                RemovePreviousVerification(accountState);
                accountState.CurrentVerificationId = verification.VerificationId;
                accountState.LastEmailSentUtc = _utcNow();
                verificationCopy = CopyVerification(verification);
            }

            return verificationCopy;
        }

        public Verification CreatePasswordChangeVerification(
            Verification verification, string verificationCode)
        {
            ValidatePasswordChangeContext(verification);

            VerificationState accountState = GetAccountState(verification.AccountId);

            lock (accountState.Queue)
            {
                Verification pendingVerification = BuildVerification(
                    verification.AccountId, verificationCode);

                CopyVerificationContext(verification, pendingVerification);
                pendingVerification.Purpose = VerificationPurpose.PasswordChange;

                SaveVerification(pendingVerification);
                RemovePreviousVerification(accountState);

                accountState.CurrentVerificationId = pendingVerification.VerificationId;
                accountState.LastEmailSentUtc = _utcNow();

                Verification verificationCopy = CopyVerification(pendingVerification);

                return verificationCopy;
            }
        }

        public Verification CreateRegistrationVerification(
            RegistrationContext registrationContext, string verificationCode)
        {
            ValidateRegistrationContext(registrationContext);

            if (string.IsNullOrWhiteSpace(verificationCode))
            {
                throw new ArgumentException(
                    "The verification code is required.", nameof(verificationCode));
            }

            Verification pendingVerification = BuildVerification(0, verificationCode);

            pendingVerification.Purpose = VerificationPurpose.Registration;
            pendingVerification.RegistrationContext = CopyRegistrationContext(
                registrationContext);

            VerificationState registrationState = GetVerificationState(pendingVerification);
            Verification verificationCopy;

            lock (registrationState.Queue)
            {
                ValidateResendInterval(registrationState);

                SaveVerification(pendingVerification);
                RemovePreviousVerification(registrationState);

                registrationState.CurrentVerificationId = pendingVerification.VerificationId;
                registrationState.LastEmailSentUtc = _utcNow();

                verificationCopy = CopyVerification(pendingVerification);
            }

            return verificationCopy;
        }

        public Verification VerifyPasswordChange(
            string verificationId, string code, string sessionId)
        {
            Verification verification = GetSavedVerification(verificationId);
            VerificationState accountState = GetVerificationState(verification);

            lock (accountState.Queue)
            {
                Verification currentVerification = GetSavedVerification(verificationId);
                ValidateCurrentVerification(accountState, currentVerification);
                ValidateVerificationPurpose(currentVerification, VerificationPurpose.PasswordChange);
                ValidateVerificationSession(currentVerification, sessionId);
                ValidateCode(currentVerification, code);

                Verification verifiedVerification = CopyVerification(currentVerification);
                CompleteVerification(currentVerification, accountState);

                return verifiedVerification;
            }
        }

        public RegistrationContext VerifyRegistration(string verificationId, string code)
        {
            Verification verification = GetSavedVerification(verificationId);
            VerificationState registrationState = GetVerificationState(verification);
            RegistrationContext verifiedContext;

            lock (registrationState.Queue)
            {
                Verification currentVerification = GetSavedVerification(verificationId);

                ValidateCurrentVerification(registrationState, currentVerification);
                ValidateVerificationPurpose(currentVerification, VerificationPurpose.Registration);
                ValidateCode(currentVerification, code);

                verifiedContext = CopyRegistrationContext(
                    currentVerification.RegistrationContext);

                CompleteVerification(currentVerification, registrationState);
            }

            return verifiedContext;
        }

        private void CancelVerification(
            string verificationId, VerificationPurpose expectedPurpose, string sessionId)
        {
            Verification verification = GetSavedVerification(verificationId);
            VerificationState accountState = GetVerificationState(verification);

            lock (accountState.Queue)
            {
                Verification currentVerification = GetSavedVerification(verificationId);
                ValidateCurrentVerification(accountState, currentVerification);
                ValidateVerificationAccess(currentVerification, expectedPurpose, sessionId);

                RemoveVerification(currentVerification.VerificationId);
                accountState.CurrentVerificationId = null;
            }
        }

        private void ValidateExpiration(Verification verification)
        {
            if (verification.ExpiresAtUtc <= _utcNow())
            {
                RemoveVerification(verification.VerificationId);
                VerificationState accountState = GetVerificationState(verification);

                if (accountState.CurrentVerificationId == verification.VerificationId)
                {
                    accountState.CurrentVerificationId = null;
                }

                ApplicationLogger.LogWarning("The verification request was rejected because it has expired.");

                throw CreateVerificationFault(ErrorCodes.RequestExpired);
            }
        }

        private void ValidateCode(Verification verification, string code)
        {
            bool codeMatches = false;

            if (code != null)
            {
                codeMatches = _hashService.VerifyHash(code, verification.CodeHash);
            }

            if (!codeMatches)
            {
                RejectCode(verification);
            }
        }

        private void RejectCode(Verification verification)
        {
            verification.RemainingAttempts--;

            string errorCode = ErrorCodes.InvalidCode;

            if (verification.RemainingAttempts <= 0)
            {
                RemoveVerification(verification.VerificationId);
                VerificationState accountState = GetVerificationState(verification);

                if (accountState.CurrentVerificationId == verification.VerificationId)
                {
                    accountState.CurrentVerificationId = null;
                }

                errorCode = ErrorCodes.AttemptsExhausted;
            }

            ApplicationLogger.LogWarning(
                "The verification code was rejected. Code: {0}. Remaining attempts: {1}",
                errorCode, verification.RemainingAttempts);

            throw CreateVerificationFault(errorCode);
        }

        private bool RemoveVerification(string verificationId)
        {
            IDictionary<string, Verification> verifications = PendingVerifications;

            bool verificationRemoved = verifications.Remove(verificationId);

            return verificationRemoved;
        }

        private static VerificationState GetAccountState(int accountId)
        {
            VerificationState accountState = AccountStates.GetOrAdd(
                accountId,
                new VerificationState());

            return accountState;
        }

        private VerificationState GetVerificationState(Verification verification)
        {
            VerificationState verificationState;

            if (verification.Purpose == VerificationPurpose.Registration)
            {
                RegistrationContext registrationContext = verification.RegistrationContext;

                if (registrationContext == null || string.IsNullOrWhiteSpace(registrationContext.Email))
                {
                    ApplicationLogger.LogError(
                        null,
                        "Registration verification failed because its internal context " +
                        "is missing or has no email address. Code: {0}",
                        ErrorCodes.InvalidRequest);

                    throw CreateVerificationFault(ErrorCodes.InvalidRequest);
                }

                string emailAddress = registrationContext.Email.Trim();

                verificationState = RegistrationStates.GetOrAdd(
                    emailAddress, new VerificationState());
            }
            else
            {
                verificationState = GetAccountState(verification.AccountId);
            }

            return verificationState;
        }

        private void ValidateCurrentVerification(
            VerificationState accountState,
            Verification verification)
        {
            if (accountState.CurrentVerificationId != verification.VerificationId)
            {
                ApplicationLogger.LogWarning(
                    "The verification request was rejected because it is no longer the current request. Code: {0}",
                    ErrorCodes.RequestNotFound);

                throw CreateVerificationFault(ErrorCodes.RequestNotFound);
            }

            ValidateExpiration(verification);
        }

        private void ValidateResendInterval(VerificationState accountState)
        {
            DateTime currentTimeUtc = _utcNow();
            TimeSpan elapsedTime = currentTimeUtc - accountState.LastEmailSentUtc;
            bool hasPendingReplacement = !string.IsNullOrEmpty(accountState.ReplacementVerificationId);

            if (hasPendingReplacement || elapsedTime < ResendInterval)
            {
                ApplicationLogger.LogWarning(
                    "Verification resend was rejected because the resend interval has not elapsed or a replacement is pending. Code: {0}",
                    ErrorCodes.ResendTooSoon);

                throw CreateVerificationFault(ErrorCodes.ResendTooSoon);
            }
        }

        private Verification CopyVerification(Verification verification)
        {
            var verificationCopy = new Verification
            {
                VerificationId = verification.VerificationId,
                AccountId = verification.AccountId
            };

            CopyVerificationContext(verification, verificationCopy);

            return verificationCopy;
        }

        private void SaveVerification(Verification verification)
        {
            bool verificationStored = PendingVerifications.TryAdd(verification.VerificationId, verification);

            while (!verificationStored)
            {
                verification.VerificationId = Guid.NewGuid().ToString("N");

                verificationStored = PendingVerifications.TryAdd(verification.VerificationId, verification);
            }
        }

        private Verification BuildVerification(int accountId, string code)
        {
            string verificationId = Guid.NewGuid().ToString("N");
            byte[] codeHash = _hashService.ComputeHash(code);
            DateTime expiresAtUtc = _utcNow().Add(VerificationLifetime);

            var verification = new Verification
            {
                VerificationId = verificationId,
                AccountId = accountId,
                CodeHash = codeHash,
                ExpiresAtUtc = expiresAtUtc,
                RemainingAttempts = MaximumAttempts
            };

            return verification;
        }

        private Verification GetSavedVerification(string verificationId)
        {
            if (string.IsNullOrWhiteSpace(verificationId))
            {
                ApplicationLogger.LogWarning(
                    "The verification request was rejected because its identifier is missing.");

                throw CreateVerificationFault(ErrorCodes.RequestNotFound);
            }

            try
            {
                Verification verification = PendingVerifications[verificationId];

                if (verification == null)
                {
                    ApplicationLogger.LogWarning("The verification request is unavailable.");

                    throw CreateVerificationFault(ErrorCodes.RequestNotFound);
                }

                return verification;
            }
            catch (KeyNotFoundException)
            {
                ApplicationLogger.LogWarning(
                    "The verification request was not found. Code: {0}",
                    ErrorCodes.RequestNotFound);

                throw CreateVerificationFault(ErrorCodes.RequestNotFound);
            }
        }

        private FaultException<VerificationFault> CreateVerificationFault(string errorCode)
        {
            var verificationFault = new VerificationFault
            {
                ErrorCode = errorCode
            };

            var faultException = new FaultException<VerificationFault>(verificationFault);

            return faultException;
        }

        private void CopyVerificationContext(
           Verification sourceVerification, Verification targetVerification)
        {
            targetVerification.Purpose = sourceVerification.Purpose;
            targetVerification.SessionId = sourceVerification.SessionId;
            targetVerification.ExpectedPasswordHash = sourceVerification.ExpectedPasswordHash;
            targetVerification.NewPasswordHash = sourceVerification.NewPasswordHash;

            targetVerification.RegistrationContext = CopyRegistrationContext(
                sourceVerification.RegistrationContext);
        }

        private RegistrationContext CopyRegistrationContext(RegistrationContext sourceContext)
        {
            RegistrationContext contextCopy = null;

            if (sourceContext != null)
            {
                contextCopy = new RegistrationContext
                {
                    Email = sourceContext.Email,
                    Username = sourceContext.Username,
                    Name = sourceContext.Name,
                    PaternalSurname = sourceContext.PaternalSurname,
                    MaternalSurname = sourceContext.MaternalSurname,
                    PasswordHash = sourceContext.PasswordHash
                };
            }

            return contextCopy;
        }

        private void ValidatePasswordChangeContext(Verification verification)
        {
            if (verification == null ||
                verification.AccountId <= 0 ||
                string.IsNullOrWhiteSpace(verification.SessionId) ||
                string.IsNullOrWhiteSpace(verification.ExpectedPasswordHash) ||
                string.IsNullOrWhiteSpace(verification.NewPasswordHash))
            {
                throw new ArgumentException(
                    "The password change context is incomplete.",
                    nameof(verification));
            }
        }

        private void ValidateRegistrationContext(RegistrationContext registrationContext)
        {
            if (registrationContext == null ||
                string.IsNullOrWhiteSpace(registrationContext.Email) ||
                string.IsNullOrWhiteSpace(registrationContext.Username) ||
                string.IsNullOrWhiteSpace(registrationContext.Name) ||
                string.IsNullOrWhiteSpace(registrationContext.PaternalSurname) ||
                string.IsNullOrWhiteSpace(registrationContext.MaternalSurname) ||
                string.IsNullOrWhiteSpace(registrationContext.PasswordHash))
            {
                throw new ArgumentException(
                    "The registration context is incomplete.",
                    nameof(registrationContext));
            }
        }

        private void ValidateVerificationPurpose(Verification verification, VerificationPurpose expectedPurpose)
        {
            if (verification.Purpose != expectedPurpose)
            {
                ApplicationLogger.LogWarning(
                    "The verification request purpose does not match the operation.");

                throw CreateVerificationFault(ErrorCodes.InvalidRequest);
            }
        }

        private void ValidateVerificationSession(Verification verification, string sessionId)
        {
            if (string.IsNullOrWhiteSpace(sessionId) ||
                !string.Equals(verification.SessionId, sessionId, StringComparison.Ordinal))
            {
                ApplicationLogger.LogWarning(
                    "The verification request does not belong to the supplied session.");

                throw CreateVerificationFault(ErrorCodes.AccessDenied);
            }
        }

        private void CompleteVerification(
            Verification verifiedVerification, VerificationState accountState)
        {
            bool verificationRemoved = RemoveVerification(verifiedVerification.VerificationId);

            if (!verificationRemoved)
            {
                ApplicationLogger.LogWarning(
                    "Verification could not be completed because the request is no longer available.");

                throw CreateVerificationFault(ErrorCodes.RequestNotFound);
            }

            accountState.CurrentVerificationId = null;
        }

        private void ValidateVerificationAccess(
            Verification verification, VerificationPurpose expectedPurpose, string sessionId)
        {
            ValidateVerificationPurpose(verification, expectedPurpose);

            if (expectedPurpose == VerificationPurpose.PasswordChange)
            {
                ValidateVerificationSession(verification, sessionId);
            }
        }

        private Verification GetVerificationForOperation(
            string verificationId, VerificationPurpose expectedPurpose, string sessionId)
        {
            Verification verification = GetSavedVerification(verificationId);
            VerificationState accountState = GetVerificationState(verification);

            lock (accountState.Queue)
            {
                Verification currentVerification = GetSavedVerification(verificationId);
                ValidateCurrentVerification(accountState, currentVerification);
                ValidateVerificationAccess(currentVerification, expectedPurpose, sessionId);

                Verification verificationCopy = CopyVerification(currentVerification);

                return verificationCopy;
            }
        }

        private void RemovePreviousVerification(VerificationState accountState)
        {
            string previousVerificationId = accountState.CurrentVerificationId;

            if (!string.IsNullOrWhiteSpace(previousVerificationId))
            {
                RemoveVerification(previousVerificationId);
            }
        }
    }
}
