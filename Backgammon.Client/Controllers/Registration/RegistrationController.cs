using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using System;
using System.Net.Mail;

using Backgammon.Client.Controllers.Data;
using Backgammon.Client.Communication;
using Backgammon.Client.RegistrationReference;
using Backgammon.Client.Settings.Logging;

namespace Backgammon.Client.Controllers.Registration
{
    internal class RegistrationController
    {
        private readonly RegistrationClient _registrationClient;

        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(RegistrationController));

        private static readonly string RequiredFieldsErrorCode = "RequiredFields";
        private static readonly string InvalidFieldLengthErrorCode = "InvalidFieldLength";
        private static readonly string InvalidUsernameErrorCode = "InvalidUsername";
        private static readonly string InvalidPasswordErrorCode = "InvalidPassword";
        private static readonly string InvalidEmailErrorCode = "InvalidEmail";

        private static readonly int MinimumPasswordLength = 8;

        public string RequestId { get; private set; }

        public RegistrationController()
        {
            _registrationClient = new RegistrationClient();
            RequestId = string.Empty;
        }

        public async Task<InputValidationResult> RegisterAccountAsync(Account accountInformation)
        {
            RequestId = string.Empty;

            InputValidationResult validationResult = ValidateLocalFields(
                accountInformation);

            if (!validationResult.IsValid)
            {
                return validationResult;
            }

            VerificationRequest verificationRequest =
                await _registrationClient.RegisterAccountAsync(accountInformation);

            RequestId = verificationRequest.RequestId;

            return validationResult;
        }

        private InputValidationResult ValidateLocalFields(Account accountInformation)
        {
            InputValidationResult validationResult = ValidateRequiredFields(accountInformation);

            if (!validationResult.IsValid)
            {
                return validationResult;
            }

            validationResult = ValidateFieldLengths(accountInformation);

            if (!validationResult.IsValid)
            {
                return validationResult;
            }
            validationResult = ValidateFieldFormats(accountInformation);

            return validationResult;
        }

        private InputValidationResult ValidateFieldFormats(Account accountInformation)
        {
            InputValidationResult validationResult = ValidateEmailFormat(accountInformation.Email);

            if (!validationResult.IsValid)
            {
                return validationResult;
            }

            validationResult = ValidateUsernameFormat(accountInformation.Username);

            if (!validationResult.IsValid)
            {
                return validationResult;
            }
            validationResult = ValidatePasswordFormat(accountInformation.Password);

            return validationResult;
        }

        private KeyValuePair<string, string>[] GetRequiredFields(Account accountInformation)
        {
            var requiredFields = new KeyValuePair<string, string>[]
            {
                new KeyValuePair<string, string>(nameof(Account.Email), accountInformation.Email),
                new KeyValuePair<string, string>(nameof(Account.Name), accountInformation.Name),
                new KeyValuePair<string, string>(nameof(Account.PaternalSurname), accountInformation.PaternalSurname),
                new KeyValuePair<string, string>(nameof(Account.MaternalSurname), accountInformation.MaternalSurname),
                new KeyValuePair<string, string>(nameof(Account.Username), accountInformation.Username),
                new KeyValuePair<string, string>(nameof(Account.Password), accountInformation.Password)
            };

            return requiredFields;
        }

        private InputValidationResult ValidateRequiredFields(Account accountInformation)
        {
            InputValidationResult validationResult;
            if (accountInformation == null)
            {
                validationResult = CreateValidationError(RequiredFieldsErrorCode, string.Empty);
                return validationResult;
            }

            foreach (KeyValuePair<string, string> requiredField in GetRequiredFields(accountInformation))
            {
                if (string.IsNullOrWhiteSpace(requiredField.Value))
                {
                    validationResult = CreateValidationError(RequiredFieldsErrorCode, requiredField.Key);
                    return validationResult;
                }
            }

            validationResult = new InputValidationResult
            {
                IsValid = true
            };

            return validationResult;
        }

        private InputValidationResult CreateValidationError(string errorCode, string fieldName)
        {
            var validationResult = new InputValidationResult
            {
                IsValid = false,
                ErrorCode = errorCode,
                FieldName = fieldName
            };

            return validationResult;
        }

        private InputValidationResult ValidateFieldLengths(Account accountInformation)
        {
            InputValidationResult validationResult;
            foreach (KeyValuePair<string, string> registrationField in GetRequiredFields(accountInformation))
            {
                if (registrationField.Key != nameof(Account.Password) && registrationField.Value.Trim().Length >
                        RegistrationLimits.TextFieldMaximumLength)
                {
                    validationResult = CreateValidationError(InvalidFieldLengthErrorCode, registrationField.Key);
                    return validationResult;
                }
            }

            validationResult = new InputValidationResult
            {
                IsValid = true 
            };

            return validationResult;
        }

        private InputValidationResult ValidateUsernameFormat(string playerUsername)
        {
            InputValidationResult validationResult;
            if (playerUsername.Contains("@"))
            {
                validationResult = CreateValidationError(InvalidUsernameErrorCode, nameof(Account.Username));
                return validationResult;
            }

            validationResult = new InputValidationResult
            {
                IsValid = true
            };

            return validationResult;
        }

        private InputValidationResult ValidatePasswordFormat(string suppliedPassword)
        {
            InputValidationResult validationResult;
            bool hasMinimumLength = suppliedPassword.Length >= MinimumPasswordLength;
            bool hasSpecialCharacter = false;

            foreach (char passwordCharacter in suppliedPassword)
            {
                if (char.IsPunctuation(passwordCharacter) || char.IsSymbol(passwordCharacter))
                {
                    hasSpecialCharacter = true;
                    break;
                }
            }

            if (!hasMinimumLength || !hasSpecialCharacter)
            {
                validationResult = CreateValidationError(InvalidPasswordErrorCode, nameof(Account.Password));
                return validationResult;
            }

            validationResult = new InputValidationResult
            {
                IsValid = true
            };

            return validationResult;
        }

        private InputValidationResult ValidateEmailFormat(string emailAddress)
        {
            InputValidationResult validationResult;
            if (!HasValidEmailFormat(emailAddress.Trim()))
            {
                validationResult = CreateValidationError(InvalidEmailErrorCode, nameof(Account.Email));
                return validationResult;
            }

            validationResult = new InputValidationResult
            {
                IsValid = true
            };

            return validationResult;
        }

        private bool HasValidEmailFormat(string emailAddress)
        {
            if (string.IsNullOrWhiteSpace(emailAddress) || emailAddress.Any(char.IsWhiteSpace))
            {
                return false;
            }

            try
            {
                var parsedAddress = new MailAddress(emailAddress);
                bool validEmailFormat = string.Equals(parsedAddress.Address, emailAddress, StringComparison.Ordinal) &&
                    HasValidEmailHost(parsedAddress.Host);

                return validEmailFormat;
            }
            catch (FormatException formatException)
            {
                ApplicationLogger.LogWarning("Email address validation failed due to an invalid format. Reason: {0}",
                    formatException.Message);

                return false;
            }
        }

        private bool HasValidEmailHost(string emailHost)
        {
            bool validEmailHost =
                Uri.CheckHostName(emailHost) == UriHostNameType.Dns &&
                !emailHost.Contains("_") &&
                emailHost.Contains(".") &&
                !emailHost.EndsWith(".", StringComparison.Ordinal) &&
                !emailHost.Contains("..");

            return validEmailHost;
        }
    }
}