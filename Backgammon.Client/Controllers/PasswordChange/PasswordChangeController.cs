using System;
using System.Linq;
using System.Threading.Tasks;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Communication;
using Backgammon.Client.Controllers.Data;
using Backgammon.Client.Controllers.Session;

using AuthenticationVerification = Backgammon.Client.AuthenticationReference.Verification;

namespace Backgammon.Client.Controllers.PasswordChange
{
    internal class PasswordChangeController
    {
        private static readonly int MinimumPasswordLength = 8;

        private readonly Func<string, string, string, Task<AuthenticationVerification>> _requestPasswordChange;

        public string VerificationId { get; private set; }

        public PasswordChangeController()
            : this(new AuthenticationClient().RequestPasswordChangeAsync)
        {
        }

        internal PasswordChangeController(Func<string, string, string, Task<AuthenticationVerification>> requestPasswordChange)
        {
            _requestPasswordChange = requestPasswordChange;
            VerificationId = string.Empty;
        }

        public async Task<InputValidationResult> RequestPasswordChangeAsync(
            string currentPassword, string newPassword, string passwordConfirmation)
        {
            VerificationId = string.Empty;

            InputValidationResult validationResult = ValidatePasswords(
                currentPassword, newPassword, passwordConfirmation);

            if (!validationResult.IsValid)
            {
                return validationResult;
            }

            PlayerSession playerSession = PlayerSessionContext.GetSession();

            AuthenticationVerification verification = await _requestPasswordChange(
                playerSession.SessionId, currentPassword, newPassword);

            VerificationId = verification.VerificationId;

            return validationResult;
        }

        public InputValidationResult ValidatePasswords(
            string currentPassword, string newPassword, string passwordConfirmation)
        {
            InputValidationResult validationResult = ValidateRequiredFields(
                currentPassword, newPassword, passwordConfirmation);

            if (!validationResult.IsValid)
            {
                return validationResult;
            }

            bool hasMinimumLength = newPassword.Length >= MinimumPasswordLength;
            bool hasSpecialCharacter = newPassword.Any(
                passwordCharacter => char.IsPunctuation(passwordCharacter) || char.IsSymbol(passwordCharacter));

            if (!hasMinimumLength || !hasSpecialCharacter)
            {
                validationResult = CreateValidationError(ErrorCodes.InvalidPassword, nameof(newPassword));
            }
            else if (!string.Equals(newPassword, passwordConfirmation, StringComparison.Ordinal))
            {
                validationResult = CreateValidationError(ErrorCodes.PasswordMismatch, nameof(passwordConfirmation));
            }
            else if (string.Equals(currentPassword, newPassword, StringComparison.Ordinal))
            {
                validationResult = CreateValidationError(ErrorCodes.PasswordUnchanged, nameof(newPassword));
            }

            return validationResult;
        }

        private InputValidationResult ValidateRequiredFields(
            string currentPassword, string newPassword, string passwordConfirmation)
        {
            var validationResult = new InputValidationResult
            {
                IsValid = true
            };

            if (string.IsNullOrWhiteSpace(currentPassword))
            {
                validationResult = CreateValidationError(
                    ErrorCodes.RequiredFields, nameof(currentPassword));
            }
            else if (string.IsNullOrWhiteSpace(newPassword))
            {
                validationResult = CreateValidationError(
                    ErrorCodes.RequiredFields, nameof(newPassword));
            }
            else if (string.IsNullOrWhiteSpace(passwordConfirmation))
            {
                validationResult = CreateValidationError(
                    ErrorCodes.RequiredFields, nameof(passwordConfirmation));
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
