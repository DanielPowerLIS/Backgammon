using System;
using System.Threading.Tasks;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Communication;
using Backgammon.Client.Controllers.Data;
using Backgammon.Client.Controllers.Session;

using AuthenticationVerification = Backgammon.Client.AuthenticationReference.Verification;
using RegistrationVerification = Backgammon.Client.RegistrationReference.Verification;

namespace Backgammon.Client.Controllers.Verification
{
    internal class VerificationController
    {
        private readonly IVerificationAuthenticationClient _authenticationClient;

        private readonly IVerificationRegistrationClient _registrationClient;

        private readonly VerificationPurpose _verificationPurpose;

        private static readonly int CodeLength = 6;

        private static readonly string AllowedCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

        public VerificationController(VerificationPurpose verificationPurpose)
            : this(verificationPurpose, new AuthenticationClient(), new RegistrationClient())
        {
        }

        internal VerificationController(VerificationPurpose verificationPurpose,
            IVerificationAuthenticationClient authenticationClient, IVerificationRegistrationClient registrationClient)
        {
            if (verificationPurpose != VerificationPurpose.SignIn &&
                verificationPurpose != VerificationPurpose.PasswordChange &&
                verificationPurpose != VerificationPurpose.Registration)
            {
                throw new ArgumentOutOfRangeException(nameof(verificationPurpose));
            }

            _authenticationClient = authenticationClient;
            _registrationClient = registrationClient;
            _verificationPurpose = verificationPurpose;
        }

        public async Task<InputValidationResult> ConfirmVerificationAsync(string verificationId, string code)
        {
            InputValidationResult validationResult = ValidateCode(code);

            if (!validationResult.IsValid)
            {
                return validationResult;
            }

            if (_verificationPurpose == VerificationPurpose.Registration)
            {
                await _registrationClient.ConfirmRegistrationAsync(verificationId, code);
            }
            else if (_verificationPurpose == VerificationPurpose.PasswordChange)
            {
                PlayerSession currentSession = PlayerSessionContext.GetSession();

                await _authenticationClient.ConfirmPasswordChangeAsync(
                    currentSession.SessionId, verificationId, code);
            }
            else
            {
                PlayerSession playerSession =
                    await _authenticationClient.ConfirmVerificationAsync(verificationId, code);

                PlayerSessionContext.SaveSession(playerSession);
            }

            return validationResult;
        }

        public async Task<string> ResendVerificationAsync(string verificationId)
        {
            string replacementVerificationId;

            if (_verificationPurpose == VerificationPurpose.Registration)
            {
                RegistrationVerification verification =
                    await _registrationClient.ResendRegistrationVerificationAsync(verificationId);

                replacementVerificationId = verification.VerificationId;
            }
            else if (_verificationPurpose == VerificationPurpose.PasswordChange)
            {
                PlayerSession currentSession = PlayerSessionContext.GetSession();

                AuthenticationVerification verification =
                    await _authenticationClient.ResendPasswordChangeVerificationAsync(
                        currentSession.SessionId, verificationId);

                replacementVerificationId = verification.VerificationId;
            }
            else
            {
                AuthenticationVerification verification =
                    await _authenticationClient.ResendVerificationAsync(verificationId);

                replacementVerificationId = verification.VerificationId;
            }

            return replacementVerificationId;
        }

        public async Task CancelVerificationAsync(string verificationId)
        {
            if (_verificationPurpose == VerificationPurpose.Registration)
            {
                await _registrationClient.CancelRegistrationVerificationAsync(verificationId);
            }
            else if (_verificationPurpose == VerificationPurpose.PasswordChange)
            {
                PlayerSession currentSession = PlayerSessionContext.GetSession();

                await _authenticationClient.CancelPasswordChangeVerificationAsync(
                    currentSession.SessionId, verificationId);
            }
            else
            {
                await _authenticationClient.CancelVerificationAsync(verificationId);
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
                validationResult.ErrorCode = ErrorCodes.InvalidCodeFormat;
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
