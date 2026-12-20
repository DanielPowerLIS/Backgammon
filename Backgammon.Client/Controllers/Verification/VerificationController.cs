using System.Threading.Tasks;
using System;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Communication;
using Backgammon.Client.Controllers.Data;
using Backgammon.Client.Controllers.Session;

using RegistrationVerificationRequest = Backgammon.Client.RegistrationReference.VerificationRequest;

namespace Backgammon.Client.Controllers.Verification
{
    internal class VerificationController
    {
        private readonly AuthenticationClient _authenticationClient;

        private readonly RegistrationClient _registrationClient;

        private readonly VerificationPurpose _verificationPurpose;

        private static readonly int CodeLength = 6;

        private static readonly string AllowedCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

        private static readonly string InvalidCodeFormatErrorCode = "InvalidCodeFormat";

        public VerificationController(VerificationPurpose verificationPurpose)
        {
            if (verificationPurpose != VerificationPurpose.SignIn &&
                verificationPurpose != VerificationPurpose.PasswordChange &&
                verificationPurpose != VerificationPurpose.Registration)
            {
                throw new ArgumentOutOfRangeException(nameof(verificationPurpose));
            }

            _authenticationClient = new AuthenticationClient();
            _registrationClient = new RegistrationClient();
            _verificationPurpose = verificationPurpose;
        }

        public async Task<InputValidationResult> ConfirmVerificationAsync(string requestId, string code)
        {
            InputValidationResult validationResult = ValidateCode(code);

            if (!validationResult.IsValid)
            {
                return validationResult;
            }

            if (_verificationPurpose == VerificationPurpose.Registration)
            {
                await _registrationClient.ConfirmRegistrationAsync(requestId, code);
            }
            else if (_verificationPurpose == VerificationPurpose.PasswordChange)
            {
                PlayerSession currentSession = PlayerSessionContext.GetSession();

                await _authenticationClient.ConfirmPasswordChangeAsync(
                    currentSession.SessionId, requestId, code);
            }
            else
            {
                PlayerSession playerSession =
                    await _authenticationClient.ConfirmVerificationAsync(requestId, code);

                PlayerSessionContext.SaveSession(playerSession);
            }

            return validationResult;
        }

        public async Task<string> ResendVerificationAsync(string requestId)
        {
            string replacementRequestId;

            if (_verificationPurpose == VerificationPurpose.Registration)
            {
                RegistrationVerificationRequest verificationRequest =
                    await _registrationClient.ResendRegistrationVerificationAsync(requestId);

                replacementRequestId = verificationRequest.RequestId;
            }
            else if (_verificationPurpose == VerificationPurpose.PasswordChange)
            {
                PlayerSession currentSession = PlayerSessionContext.GetSession();

                VerificationRequest verificationRequest =
                    await _authenticationClient.ResendPasswordChangeVerificationAsync(
                        currentSession.SessionId, requestId);

                replacementRequestId = verificationRequest.RequestId;
            }
            else
            {
                VerificationRequest verificationRequest =
                    await _authenticationClient.ResendVerificationAsync(requestId);

                replacementRequestId = verificationRequest.RequestId;
            }

            return replacementRequestId;
        }

        public async Task CancelVerificationAsync(string requestId)
        {
            if (_verificationPurpose == VerificationPurpose.Registration)
            {
                await _registrationClient.CancelRegistrationVerificationAsync(requestId);
            }
            else if (_verificationPurpose == VerificationPurpose.PasswordChange)
            {
                PlayerSession currentSession = PlayerSessionContext.GetSession();

                await _authenticationClient.CancelPasswordChangeVerificationAsync(
                    currentSession.SessionId, requestId);
            }
            else
            {
                await _authenticationClient.CancelVerificationAsync(requestId);
            }
        }

        private InputValidationResult ValidateCode(string code)
        {
            bool hasValidLength = code != null && code.Length == CodeLength;
            bool isValid = false;

            if (hasValidLength)
            {
                isValid = HasOnlyAllowedCharacters(code);
            }

            var validationResult = new InputValidationResult
            {
                IsValid = isValid
            };

            if (!isValid)
            {
                validationResult.ErrorCode = InvalidCodeFormatErrorCode;
                validationResult.FieldName = nameof(code);
            }

            return validationResult;
        }

        private bool HasOnlyAllowedCharacters(string code)
        {
            foreach (char character in code)
            {
                string characterText = character.ToString();
                bool isAllowed = AllowedCharacters.Contains(characterText);

                if (!isAllowed)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
