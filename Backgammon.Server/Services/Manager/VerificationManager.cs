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
        private static readonly TimeSpan RequestLifetime = TimeSpan.FromMinutes(5);

        private static readonly TimeSpan ResendInterval = TimeSpan.FromSeconds(30);

        private static readonly int MaximumAttempts = 5;

        private static readonly IApplicationLogger ApplicationLogger = 
            new Log4NetApplicationLogger(typeof(VerificationManager));

        private static readonly ConcurrentDictionary<string, VerificationRequest> PendingRequests = 
            new ConcurrentDictionary<string, VerificationRequest>();

        private static readonly ConcurrentDictionary<int, VerificationAccountState> AccountStates =
            new ConcurrentDictionary<int, VerificationAccountState>();

        private static readonly ConcurrentDictionary<string, VerificationAccountState> RegistrationStates =
             new ConcurrentDictionary<string, VerificationAccountState>(StringComparer.OrdinalIgnoreCase);

        private readonly HashService _hashService;

        public VerificationManager()
        {
            _hashService = new HashService();
        }

        public int VerifyRequest(string requestId, string code)
        {
            VerificationRequest request = GetSavedRequest(requestId);
            VerificationAccountState accountState = GetRequestState(request);

            lock (accountState.Gate)
            {
                VerificationRequest currentRequest = GetSavedRequest(requestId);
                ValidateCurrentRequest(accountState, currentRequest);
                ValidateRequestPurpose(currentRequest, VerificationPurpose.SignIn);
                ValidateCode(currentRequest, code);

                CompleteVerification(currentRequest, accountState);

                return currentRequest.AccountId;
            }
        }

        public VerificationRequest GetRequestForResend(string requestId)
        {
            VerificationRequest verificationRequest = GetRequestForOperation(
                requestId, VerificationPurpose.SignIn, string.Empty);

            return verificationRequest;
        }

        public VerificationRequest GetPasswordChangeRequestForResend(
            string requestId, string sessionId)
        {
            VerificationRequest verificationRequest = GetRequestForOperation(
                requestId, VerificationPurpose.PasswordChange, sessionId);

            return verificationRequest;
        }

        public VerificationRequest GetRegistrationRequestForResend(string requestId)
        {
            VerificationRequest verificationRequest = GetRequestForOperation(
                requestId, VerificationPurpose.Registration, string.Empty);

            return verificationRequest;
        }

        public VerificationRequest PrepareReplacement(string requestId, string code)
        {
            VerificationRequest currentRequest = GetSavedRequest(requestId);
            VerificationAccountState accountState = GetRequestState(currentRequest);

            lock (accountState.Gate)
            {
                currentRequest = GetSavedRequest(requestId);
                ValidateCurrentRequest(accountState, currentRequest);
                ValidateResendInterval(accountState);

                VerificationRequest replacementRequest = BuildRequest(
                    currentRequest.AccountId, code);

                CopyRequestContext(currentRequest, replacementRequest);
                SaveRequest(replacementRequest);

                accountState.ReplacementRequestId = replacementRequest.RequestId;

                VerificationRequest requestCopy = CopyRequest(replacementRequest);

                return requestCopy;
            }
        }

        public VerificationRequest ActivateReplacement(
            string previousRequestId, string replacementRequestId)
        {
            VerificationRequest previousRequest = GetSavedRequest(previousRequestId);
            VerificationAccountState accountState = GetRequestState(previousRequest);

            lock (accountState.Gate)
            {
                previousRequest = GetSavedRequest(previousRequestId);
                ValidateCurrentRequest(accountState, previousRequest);

                VerificationRequest replacementRequest = GetSavedRequest(replacementRequestId);

                if (replacementRequest.AccountId != previousRequest.AccountId ||
                    accountState.ReplacementRequestId != replacementRequestId)
                {
                    ApplicationLogger.LogWarning(
                        "Verification replacement was rejected because it does not match the current request. Code: {0}",
                        ErrorCodes.RequestNotFound);

                    throw CreateVerificationFault(ErrorCodes.RequestNotFound);
                }

                ValidateRequestAccess(
                    replacementRequest, previousRequest.Purpose, previousRequest.SessionId);

                RemoveRequest(previousRequestId);

                accountState.CurrentRequestId = replacementRequestId;
                accountState.ReplacementRequestId = string.Empty;
                accountState.LastEmailSentUtc = DateTime.UtcNow;

                VerificationRequest requestCopy = CopyRequest(replacementRequest);

                return requestCopy;
            }
        }

        public void DiscardRequest(string requestId)
        {
            if (string.IsNullOrWhiteSpace(requestId))
            {
                return;
            }

            VerificationRequest request;

            if (!PendingRequests.TryGetValue(requestId, out request))
            {
                return;
            }

            VerificationAccountState requestState = GetRequestState(request);

            lock (requestState.Gate)
            {
                RemoveRequest(requestId);

                if (requestState.CurrentRequestId == requestId)
                {
                    requestState.CurrentRequestId = string.Empty;
                }

                if (requestState.ReplacementRequestId == requestId)
                {
                    requestState.ReplacementRequestId = string.Empty;
                }
            }
        }

        public void CancelRequest(string requestId)
        {
            CancelRequest(requestId, VerificationPurpose.SignIn, string.Empty);
        }

        public void CancelPasswordChangeRequest(string requestId, string sessionId)
        {
            CancelRequest(requestId, VerificationPurpose.PasswordChange, sessionId);
        }

        public void CancelRegistrationRequest(string requestId)
        {
            CancelRequest(requestId, VerificationPurpose.Registration, string.Empty);
        }

        public VerificationRequest CreateRequest(int accountId, string code)
        {
            if (accountId <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(accountId));
            }

            VerificationAccountState accountState = GetAccountState(accountId);
            VerificationRequest requestCopy;

            lock (accountState.Gate)
            {
                VerificationRequest request = BuildRequest(accountId, code);
                SaveRequest(request);
                RemovePreviousRequest(accountState);
                accountState.CurrentRequestId = request.RequestId;
                accountState.LastEmailSentUtc = DateTime.UtcNow;
                requestCopy = CopyRequest(request);
            }

            return requestCopy;
        }

        public VerificationRequest CreatePasswordChangeRequest(
            VerificationRequest passwordChangeRequest, string verificationCode)
        {
            ValidatePasswordChangeContext(passwordChangeRequest);

            VerificationAccountState accountState = GetAccountState(passwordChangeRequest.AccountId);

            lock (accountState.Gate)
            {
                VerificationRequest pendingRequest = BuildRequest(
                    passwordChangeRequest.AccountId, verificationCode);

                CopyRequestContext(passwordChangeRequest, pendingRequest);
                pendingRequest.Purpose = VerificationPurpose.PasswordChange;

                SaveRequest(pendingRequest);
                RemovePreviousRequest(accountState);

                accountState.CurrentRequestId = pendingRequest.RequestId;
                accountState.LastEmailSentUtc = DateTime.UtcNow;

                VerificationRequest requestCopy = CopyRequest(pendingRequest);

                return requestCopy;
            }
        }

        public VerificationRequest CreateRegistrationRequest(
            RegistrationContext registrationContext, string verificationCode)
        {
            ValidateRegistrationContext(registrationContext);

            if (string.IsNullOrWhiteSpace(verificationCode))
            {
                throw new ArgumentException(
                    "The verification code is required.", nameof(verificationCode));
            }

            VerificationRequest pendingRequest = BuildRequest(0, verificationCode);

            pendingRequest.Purpose = VerificationPurpose.Registration;
            pendingRequest.RegistrationContext = CopyRegistrationContext(
                registrationContext);

            VerificationAccountState registrationState = GetRequestState(pendingRequest);
            VerificationRequest requestCopy;

            lock (registrationState.Gate)
            {
                ValidateResendInterval(registrationState);

                SaveRequest(pendingRequest);
                RemovePreviousRequest(registrationState);

                registrationState.CurrentRequestId = pendingRequest.RequestId;
                registrationState.LastEmailSentUtc = DateTime.UtcNow;

                requestCopy = CopyRequest(pendingRequest);
            }

            return requestCopy;
        }

        public VerificationRequest VerifyPasswordChangeRequest(
            string requestId, string code, string sessionId)
        {
            VerificationRequest request = GetSavedRequest(requestId);
            VerificationAccountState accountState = GetRequestState(request);

            lock (accountState.Gate)
            {
                VerificationRequest currentRequest = GetSavedRequest(requestId);
                ValidateCurrentRequest(accountState, currentRequest);
                ValidateRequestPurpose(currentRequest, VerificationPurpose.PasswordChange);
                ValidateRequestSession(currentRequest, sessionId);
                ValidateCode(currentRequest, code);

                VerificationRequest verifiedRequest = CopyRequest(currentRequest);
                CompleteVerification(currentRequest, accountState);

                return verifiedRequest;
            }
        }

        public RegistrationContext VerifyRegistrationRequest(string requestId, string code)
        {
            VerificationRequest request = GetSavedRequest(requestId);
            VerificationAccountState registrationState = GetRequestState(request);
            RegistrationContext verifiedContext;

            lock (registrationState.Gate)
            {
                VerificationRequest currentRequest = GetSavedRequest(requestId);

                ValidateCurrentRequest(registrationState, currentRequest);
                ValidateRequestPurpose(currentRequest, VerificationPurpose.Registration);
                ValidateCode(currentRequest, code);

                verifiedContext = CopyRegistrationContext(
                    currentRequest.RegistrationContext);

                CompleteVerification(currentRequest, registrationState);
            }

            return verifiedContext;
        }

        private void CancelRequest(
            string requestId, VerificationPurpose expectedPurpose, string sessionId)
        {
            VerificationRequest request = GetSavedRequest(requestId);
            VerificationAccountState accountState = GetRequestState(request);

            lock (accountState.Gate)
            {
                VerificationRequest currentRequest = GetSavedRequest(requestId);
                ValidateCurrentRequest(accountState, currentRequest);
                ValidateRequestAccess(currentRequest, expectedPurpose, sessionId);

                RemoveRequest(currentRequest.RequestId);
                accountState.CurrentRequestId = null;
            }
        }

        private void ValidateExpiration(VerificationRequest request)
        {
            if (request.ExpiresAtUtc <= DateTime.UtcNow)
            {
                RemoveRequest(request.RequestId);
                VerificationAccountState accountState = GetRequestState(request);

                if (accountState.CurrentRequestId == request.RequestId)
                {
                    accountState.CurrentRequestId = null;
                }

                ApplicationLogger.LogWarning("The verification request was rejected because it has expired.");

                throw CreateVerificationFault(ErrorCodes.RequestExpired);
            }
        }

        private void ValidateCode(VerificationRequest request, string code)
        {
            bool codeMatches = false;

            if (code != null)
            {
                codeMatches = _hashService.VerifyHash(code, request.CodeHash);
            }

            if (!codeMatches)
            {
                RejectCode(request);
            }
        }

        private void RejectCode(VerificationRequest request)
        {
            request.RemainingAttempts--;

            string errorCode = ErrorCodes.InvalidCode;

            if (request.RemainingAttempts <= 0)
            {
                RemoveRequest(request.RequestId);
                VerificationAccountState accountState = GetRequestState(request);

                if (accountState.CurrentRequestId == request.RequestId)
                {
                    accountState.CurrentRequestId = null;
                }

                errorCode = ErrorCodes.AttemptsExhausted;
            }

            ApplicationLogger.LogWarning(
                "The verification code was rejected. Code: {0}. Remaining attempts: {1}",
                errorCode, request.RemainingAttempts);

            throw CreateVerificationFault(errorCode);
        }

        private bool RemoveRequest(string requestId)
        {
            IDictionary<string, VerificationRequest> requests = PendingRequests;

            bool requestRemoved = requests.Remove(requestId);

            return requestRemoved;
        }

        private static VerificationAccountState GetAccountState(int accountId)
        {
            VerificationAccountState accountState = AccountStates.GetOrAdd(
                accountId,
                new VerificationAccountState());

            return accountState;
        }

        private VerificationAccountState GetRequestState(VerificationRequest request)
        {
            VerificationAccountState requestState;

            if (request.Purpose == VerificationPurpose.Registration)
            {
                RegistrationContext registrationContext = request.RegistrationContext;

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

                requestState = RegistrationStates.GetOrAdd(
                    emailAddress, new VerificationAccountState());
            }
            else
            {
                requestState = GetAccountState(request.AccountId);
            }

            return requestState;
        }

        private void ValidateCurrentRequest(
            VerificationAccountState accountState,
            VerificationRequest request)
        {
            if (accountState.CurrentRequestId != request.RequestId)
            {
                ApplicationLogger.LogWarning(
                    "The verification request was rejected because it is no longer the current request. Code: {0}",
                    ErrorCodes.RequestNotFound);

                throw CreateVerificationFault(ErrorCodes.RequestNotFound);
            }

            ValidateExpiration(request);
        }

        private void ValidateResendInterval(VerificationAccountState accountState)
        {
            DateTime currentTimeUtc = DateTime.UtcNow;
            TimeSpan elapsedTime = currentTimeUtc - accountState.LastEmailSentUtc;
            bool hasPendingReplacement = !string.IsNullOrEmpty(accountState.ReplacementRequestId);

            if (hasPendingReplacement || elapsedTime < ResendInterval)
            {
                ApplicationLogger.LogWarning(
                    "Verification resend was rejected because the resend interval has not elapsed or a replacement is pending. Code: {0}",
                    ErrorCodes.ResendTooSoon);

                throw CreateVerificationFault(ErrorCodes.ResendTooSoon);
            }
        }

        private VerificationRequest CopyRequest(VerificationRequest request)
        {
            var requestCopy = new VerificationRequest
            {
                RequestId = request.RequestId,
                AccountId = request.AccountId
            };

            CopyRequestContext(request, requestCopy);

            return requestCopy;
        }

        private void SaveRequest(VerificationRequest request)
        {
            bool requestStored = PendingRequests.TryAdd(request.RequestId, request);

            while (!requestStored)
            {
                request.RequestId = Guid.NewGuid().ToString("N");

                requestStored = PendingRequests.TryAdd(request.RequestId, request);
            }
        }

        private VerificationRequest BuildRequest(int accountId, string code)
        {
            string requestId = Guid.NewGuid().ToString("N");
            byte[] codeHash = _hashService.ComputeHash(code);
            DateTime expiresAtUtc = DateTime.UtcNow.Add(RequestLifetime);

            var request = new VerificationRequest
            {
                RequestId = requestId,
                AccountId = accountId,
                CodeHash = codeHash,
                ExpiresAtUtc = expiresAtUtc,
                RemainingAttempts = MaximumAttempts
            };

            return request;
        }

        private VerificationRequest GetSavedRequest(string requestId)
        {
            if (string.IsNullOrWhiteSpace(requestId))
            {
                ApplicationLogger.LogWarning(
                    "The verification request was rejected because its identifier is missing.");

                throw CreateVerificationFault(ErrorCodes.RequestNotFound);
            }

            try
            {
                VerificationRequest request = PendingRequests[requestId];

                if (request == null)
                {
                    ApplicationLogger.LogWarning("The verification request is unavailable.");

                    throw CreateVerificationFault(ErrorCodes.RequestNotFound);
                }

                return request;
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

        private void CopyRequestContext(
           VerificationRequest sourceRequest, VerificationRequest targetRequest)
        {
            targetRequest.Purpose = sourceRequest.Purpose;
            targetRequest.SessionId = sourceRequest.SessionId;
            targetRequest.ExpectedPasswordHash = sourceRequest.ExpectedPasswordHash;
            targetRequest.NewPasswordHash = sourceRequest.NewPasswordHash;

            targetRequest.RegistrationContext = CopyRegistrationContext(
                sourceRequest.RegistrationContext);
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

        private void ValidatePasswordChangeContext(VerificationRequest passwordChangeRequest)
        {
            if (passwordChangeRequest == null ||
                passwordChangeRequest.AccountId <= 0 ||
                string.IsNullOrWhiteSpace(passwordChangeRequest.SessionId) ||
                string.IsNullOrWhiteSpace(passwordChangeRequest.ExpectedPasswordHash) ||
                string.IsNullOrWhiteSpace(passwordChangeRequest.NewPasswordHash))
            {
                throw new ArgumentException(
                    "The password change context is incomplete.",
                    nameof(passwordChangeRequest));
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

        private void ValidateRequestPurpose(VerificationRequest request, VerificationPurpose expectedPurpose)
        {
            if (request.Purpose != expectedPurpose)
            {
                ApplicationLogger.LogWarning(
                    "The verification request purpose does not match the operation.");

                throw CreateVerificationFault(ErrorCodes.InvalidRequest);
            }
        }

        private void ValidateRequestSession(VerificationRequest request, string sessionId)
        {
            if (string.IsNullOrWhiteSpace(sessionId) ||
                !string.Equals(request.SessionId, sessionId, StringComparison.Ordinal))
            {
                ApplicationLogger.LogWarning(
                    "The verification request does not belong to the supplied session.");

                throw CreateVerificationFault(ErrorCodes.AccessDenied);
            }
        }

        private void CompleteVerification(
            VerificationRequest verifiedRequest, VerificationAccountState accountState)
        {
            bool requestRemoved = RemoveRequest(verifiedRequest.RequestId);

            if (!requestRemoved)
            {
                ApplicationLogger.LogWarning(
                    "Verification could not be completed because the request is no longer available.");

                throw CreateVerificationFault(ErrorCodes.RequestNotFound);
            }

            accountState.CurrentRequestId = null;
        }

        private void ValidateRequestAccess(
            VerificationRequest request, VerificationPurpose expectedPurpose, string sessionId)
        {
            ValidateRequestPurpose(request, expectedPurpose);

            if (expectedPurpose == VerificationPurpose.PasswordChange)
            {
                ValidateRequestSession(request, sessionId);
            }
        }

        private VerificationRequest GetRequestForOperation(
            string requestId, VerificationPurpose expectedPurpose, string sessionId)
        {
            VerificationRequest request = GetSavedRequest(requestId);
            VerificationAccountState accountState = GetRequestState(request);

            lock (accountState.Gate)
            {
                VerificationRequest currentRequest = GetSavedRequest(requestId);
                ValidateCurrentRequest(accountState, currentRequest);
                ValidateRequestAccess(currentRequest, expectedPurpose, sessionId);

                VerificationRequest requestCopy = CopyRequest(currentRequest);

                return requestCopy;
            }
        }

        private void RemovePreviousRequest(VerificationAccountState accountState)
        {
            string previousRequestId = accountState.CurrentRequestId;

            if (!string.IsNullOrWhiteSpace(previousRequestId))
            {
                RemoveRequest(previousRequestId);
            }
        }
    }
}
