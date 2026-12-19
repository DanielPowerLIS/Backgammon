using System;
using System.Linq;
using System.Threading.Tasks;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Communication;
using Backgammon.Client.Controllers.Data;
using Backgammon.Client.Controllers.Session;

namespace Backgammon.Client.Controllers.PasswordChange
{
    internal class PasswordChangeController
    {
        private static readonly int MinimumPasswordLength = 8;

        private static readonly string RequiredFieldsErrorCode = "RequiredFields";
        private static readonly string InvalidPasswordErrorCode = "InvalidPassword";
        private static readonly string PasswordMismatchErrorCode = "PasswordMismatch";
        private static readonly string PasswordUnchangedErrorCode = "PasswordUnchanged";

        private readonly AuthenticationClient _authenticationClient;

        public string RequestId { get; private set; }

        public PasswordChangeController()
        {
            _authenticationClient = new AuthenticationClient();
            RequestId = string.Empty;
        }

        public async Task<InputValidationResult> RequestPasswordChangeAsync(
            string currentPassword, string newPassword, string confirmPassword)
        {
            RequestId = string.Empty;

            InputValidationResult validationResult = ValidatePasswords(
                currentPassword, newPassword, confirmPassword);

            if (!validationResult.IsValid)
            {
                return validationResult;
            }

            PlayerSession playerSession = PlayerSessionContext.GetSession();

            VerificationRequest verificationRequest = await _authenticationClient.RequestPasswordChangeAsync(
                playerSession.SessionId, currentPassword, newPassword);

            RequestId = verificationRequest.RequestId;

            return validationResult;
        }

        public InputValidationResult ValidatePasswords(
            string currentPassword, string newPassword, string confirmPassword)
        {
            InputValidationResult validationResult = ValidateRequiredFields(
                currentPassword, newPassword, confirmPassword);

            if (!validationResult.IsValid)
            {
                return validationResult;
            }

            bool hasMinimumLength = newPassword.Length >= MinimumPasswordLength;
            bool hasSpecialCharacter = newPassword.Any(
                passwordCharacter => char.IsPunctuation(passwordCharacter) || char.IsSymbol(passwordCharacter));

            if (!hasMinimumLength || !hasSpecialCharacter)
            {
                validationResult = CreateValidationError(
                    InvalidPasswordErrorCode, nameof(newPassword));
            }
            else if (!string.Equals(newPassword, confirmPassword, StringComparison.Ordinal))
            {
                validationResult = CreateValidationError(
                    PasswordMismatchErrorCode, nameof(confirmPassword));
            }
            else if (string.Equals(currentPassword, newPassword, StringComparison.Ordinal))
            {
                validationResult = CreateValidationError(
                    PasswordUnchangedErrorCode, nameof(newPassword));
            }

            return validationResult;
        }

        private InputValidationResult ValidateRequiredFields(
            string currentPassword, string newPassword, string confirmPassword)
        {
            var validationResult = new InputValidationResult
            {
                IsValid = true
            };

            if (string.IsNullOrWhiteSpace(currentPassword))
            {
                validationResult = CreateValidationError(
                    RequiredFieldsErrorCode, nameof(currentPassword));
            }
            else if (string.IsNullOrWhiteSpace(newPassword))
            {
                validationResult = CreateValidationError(
                    RequiredFieldsErrorCode, nameof(newPassword));
            }
            else if (string.IsNullOrWhiteSpace(confirmPassword))
            {
                validationResult = CreateValidationError(
                    RequiredFieldsErrorCode, nameof(confirmPassword));
            }

            return validationResult;
        }

        private InputValidationResult CreateValidationError(
            string errorCode, string fieldName)
        {
            var validationResult = new InputValidationResult
            {
                IsValid = false,
                ErrorCode = errorCode,
                FieldName = fieldName
            };

            return validationResult;
        }
    }
}