using System;
using System.Threading.Tasks;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Communication;
using Backgammon.Client.Controllers.Data;

using AuthenticationVerification = Backgammon.Client.AuthenticationReference.Verification;

namespace Backgammon.Client.Controllers.Authentication
{
    internal class AuthenticationController
    {
        private readonly Func<Credentials, Task<AuthenticationVerification>> _signIn;

        public AuthenticationController()
            : this(new AuthenticationClient().SignInAsync)
        {
        }

        internal AuthenticationController(Func<Credentials, Task<AuthenticationVerification>> signIn)
        {
            _signIn = signIn;
        }

        public string VerificationId { get; private set; }

        public async Task<InputValidationResult> SignInAsync(string accountIdentifier, string suppliedPassword)
        {
            InputValidationResult validationResult =
                ValidateRequiredCredentials(accountIdentifier, suppliedPassword);

            if (!validationResult.IsValid)
            {
                return validationResult;
            }

            var playerCredentials = new Credentials
            {
                Identifier = accountIdentifier.Trim(),
                Password = suppliedPassword
            };

            AuthenticationVerification verification = await _signIn(playerCredentials);

            VerificationId = verification.VerificationId;

            return validationResult;
        }

        private InputValidationResult ValidateRequiredCredentials(string accountIdentifier, string suppliedPassword)
        {
            InputValidationResult validationResult;
            if (string.IsNullOrWhiteSpace(accountIdentifier))
            {
                validationResult = CreateRequiredFieldError(nameof(Credentials.Identifier));
                return validationResult;
            }

            if (string.IsNullOrWhiteSpace(suppliedPassword))
            {
                validationResult = CreateRequiredFieldError(nameof(Credentials.Password));
                return validationResult;
            }

            validationResult = new InputValidationResult
            {
                IsValid = true,
                ErrorCode = null,
                FieldName = null
            };

            return validationResult;
        }

        private InputValidationResult CreateRequiredFieldError(string fieldName)
        {
            var validationResult = new InputValidationResult
            {
                IsValid = false,
                ErrorCode = ErrorCodes.RequiredFields,
                FieldName = fieldName
            };

            return validationResult;
        }
    }
}
