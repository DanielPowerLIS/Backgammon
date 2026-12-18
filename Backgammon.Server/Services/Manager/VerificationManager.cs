using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ServiceModel;

using Backgammon.Server.SupportServices;
using Backgammon.Server.SupportServices.Logging;
using Backgammon.Server.Services.Data.Accounts;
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

        private readonly HashService _hashService;

        public VerificationManager()
        {
            _hashService = new HashService();
        }

        public int VerifyRequest(string requestId, string code)
        {
            VerificationRequest request = GetSavedRequest(requestId);
            VerificationAccountState accountState = GetAccountState(request.AccountId);

            lock (accountState.Gate)
            {
                VerificationRequest currentRequest = GetSavedRequest(requestId);
                ValidateCurrentRequest(accountState, currentRequest);
                ValidateCode(currentRequest, code);

                int accountId = currentRequest.AccountId;

                bool requestRemoved = RemoveRequest(requestId);

                if (!requestRemoved)
                {
                    ApplicationLogger.LogWarning(
                        "Verification could not be completed because the request is no longer available.");

                    throw CreateVerificationFault(ErrorCodes.RequestNotFound);
                }

                accountState.CurrentRequestId = null;

                return accountId;
            }
        }

        public VerificationRequest GetRequestForResend(string requestId)
        {
            VerificationRequest request = GetSavedRequest(requestId);
            VerificationAccountState accountState = GetAccountState(request.AccountId);
            VerificationRequest requestCopy;

            lock (accountState.Gate)
            {
                VerificationRequest currentRequest = GetSavedRequest(requestId);
                ValidateCurrentRequest(accountState, currentRequest);
                requestCopy = CopyRequest(currentRequest);
            }

            return requestCopy;
        }

        public VerificationAccountState GetAccountStateForRequest(string requestId)
        {
            VerificationRequest request = GetSavedRequest(requestId);
            VerificationAccountState accountState = GetAccountState(request.AccountId);

            return accountState;
        }

        public VerificationRequest PrepareReplacement(string requestId, string code)
        {
            VerificationRequest currentRequest = GetSavedRequest(requestId);
            VerificationAccountState accountState = GetAccountState(currentRequest.AccountId);
            VerificationRequest replacementRequest;

            lock (accountState.Gate)
            {
                currentRequest = GetSavedRequest(requestId);
                ValidateCurrentRequest(accountState, currentRequest);
                ValidateResendInterval(accountState);

                replacementRequest = BuildRequest(currentRequest.AccountId, code);
                SaveRequest(replacementRequest);
            }

            VerificationRequest requestCopy = CopyRequest(replacementRequest);

            return requestCopy;
        }

        public VerificationRequest ActivateReplacement(string previousRequestId, string replacementRequestId)
        {
            VerificationRequest previousRequest = GetSavedRequest(previousRequestId);
            VerificationAccountState accountState = GetAccountState(previousRequest.AccountId);
            VerificationRequest requestCopy;

            lock (accountState.Gate)
            {
                previousRequest = GetSavedRequest(previousRequestId);
                ValidateCurrentRequest(accountState, previousRequest);
                VerificationRequest replacementRequest = GetSavedRequest(replacementRequestId);

                if (replacementRequest.AccountId != previousRequest.AccountId)
                {
                    throw CreateVerificationFault(ErrorCodes.RequestNotFound);
                }

                RemoveRequest(previousRequestId);
                accountState.CurrentRequestId = replacementRequestId;
                accountState.LastEmailSentUtc = DateTime.UtcNow;
                requestCopy = CopyRequest(replacementRequest);
            }

            return requestCopy;
        }

        public void DiscardRequest(string requestId)
        {
            VerificationRequest request = GetSavedRequest(requestId);
            VerificationAccountState accountState = GetAccountState(request.AccountId);

            lock (accountState.Gate)
            {
                RemoveRequest(requestId);
            }
        }

        public void CancelRequest(string requestId)
        {
            VerificationRequest request = GetSavedRequest(requestId);
            VerificationAccountState accountState = GetAccountState(request.AccountId);

            lock (accountState.Gate)
            {
                request = GetSavedRequest(requestId);
                ValidateCurrentRequest(accountState, request);
                RemoveRequest(requestId);
                accountState.CurrentRequestId = null;
            }
        }

        private void ValidateExpiration(VerificationRequest request)
        {
            if (request.ExpiresAtUtc <= DateTime.UtcNow)
            {
                RemoveRequest(request.RequestId);
                VerificationAccountState accountState = GetAccountState(request.AccountId);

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
                VerificationAccountState accountState = GetAccountState(request.AccountId);

                if (accountState.CurrentRequestId == request.RequestId)
                {
                    accountState.CurrentRequestId = null;
                }

                errorCode = ErrorCodes.AttemptsExhausted;
            }

            ApplicationLogger.LogWarning("The verification code was rejected. Remaining attempts: {0}",
                request.RemainingAttempts);

            throw CreateVerificationFault(errorCode);
        }

        private bool RemoveRequest(string requestId)
        {
            IDictionary<string, VerificationRequest> requests = PendingRequests;

            bool requestRemoved = requests.Remove(requestId);

            return requestRemoved;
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
                accountState.CurrentRequestId = request.RequestId;
                accountState.LastEmailSentUtc = DateTime.UtcNow;
                requestCopy = CopyRequest(request);
            }

            return requestCopy;
        }

        private static VerificationAccountState GetAccountState(int accountId)
        {
            VerificationAccountState accountState = AccountStates.GetOrAdd(
                accountId,
                new VerificationAccountState());

            return accountState;
        }

        private void ValidateCurrentRequest(
            VerificationAccountState accountState,
            VerificationRequest request)
        {
            if (accountState.CurrentRequestId != request.RequestId)
            {
                throw CreateVerificationFault(ErrorCodes.RequestNotFound);
            }

            ValidateExpiration(request);
        }

        private void ValidateResendInterval(VerificationAccountState accountState)
        {
            DateTime currentTimeUtc = DateTime.UtcNow;
            TimeSpan elapsedTime = currentTimeUtc - accountState.LastEmailSentUtc;

            if (elapsedTime < ResendInterval)
            {
                throw CreateVerificationFault(ErrorCodes.ResendTooSoon);
            }
        }

        private VerificationRequest CopyRequest(VerificationRequest request)
        {
            VerificationRequest requestCopy = new VerificationRequest
            {
                RequestId = request.RequestId,
                AccountId = request.AccountId
            };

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
            catch (KeyNotFoundException verificationException)
            {
                ApplicationLogger.LogWarning("The verification request was not found. Reason: {0}",
                    verificationException.Message);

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
    }
}
