using System;
using System.Collections.Generic;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

using Backgammon.Client.Controllers;
using Backgammon.Client.Controllers.Data;
using Backgammon.Client.Controllers.Registration;
using Backgammon.Client.Controllers.Verification;
using Backgammon.Client.RegistrationReference;
using Backgammon.Client.Settings.Logging;
using Backgammon.Client.Views.Dialog;

using RegistrationAccount = Backgammon.Client.RegistrationReference.Account;

namespace Backgammon.Client.Views.Pages
{
    public partial class AccountRegistration : Page
    {
        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(AccountRegistration));

        private readonly RegistrationController _registrationController;

        public AccountRegistration()
        {
            _registrationController = new RegistrationController();

            InitializeComponent();
        }

        internal RegistrationAccount BuildAccountInformation()
        {
            var accountInformation = new RegistrationAccount
            {
                Email = textBoxEmail.Text.Trim(),
                Password = passwordBoxPassword.Password,
                Username = textBoxUsername.Text.Trim(),
                Name = textBoxFirstName.Text.Trim(),
                PaternalSurname = textBoxPaternalLastName.Text.Trim(),
                MaternalSurname = textBoxMaternalLastName.Text.Trim()
            };

            return accountInformation;
        }

        private void FocusRegistrationField(string fieldName)
        {
            switch (fieldName)
            {
                case nameof(RegistrationAccount.Email):
                    textBoxEmail.Focus();
                    break;

                case nameof(RegistrationAccount.Name):
                    textBoxFirstName.Focus();
                    break;

                case nameof(RegistrationAccount.PaternalSurname):
                    textBoxPaternalLastName.Focus();
                    break;

                case nameof(RegistrationAccount.MaternalSurname):
                    textBoxMaternalLastName.Focus();
                    break;

                case nameof(RegistrationAccount.Username):
                    textBoxUsername.Focus();
                    break;

                case nameof(RegistrationAccount.Password):
                    passwordBoxPassword.Focus();
                    break;

                default:
                    return;
            }
        }

        private async void OnCreateAccountClick(object sender, RoutedEventArgs eventArgs)
        {
            IsEnabled = false;

            try
            {
                await RegisterAccountAsync();
            }
            finally
            {
                IsEnabled = true;
            }
        }

        private async Task RegisterAccountAsync()
        {
            try
            {
                await SubmitRegistrationAsync();
            }
            catch (FaultException<RegistrationFault> registrationException)
            {
                IsEnabled = true;
                ShowRegistrationFault(registrationException);
            }
            catch (FaultException<VerificationFault> verificationException)
            {
                ShowRegistrationVerificationError(verificationException.Detail.ErrorCode);
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException,
                    "A communication failure prevented account registration from completing.");

                ShowConnectionError();
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException,
                    "The account registration request exceeded the time limit.");

                ShowConnectionError();
            }
        }

        private void ShowRegistrationVerificationError(string errorCode)
        {
            if (!IsLoaded)
            {
                return;
            }

            string message = Properties.Resources.TextBlock_VerificationUnavailableMessage;

            if (errorCode == ErrorCodes.ResendTooSoon)
            {
                message = Properties.Resources.TextBlock_VerificationResendTooSoonMessage;
            }

            IsEnabled = true;

            ShowRegistrationError(
                Properties.Resources.TextBlock_VerificationErrorTitle, message);
        }

        private async Task SubmitRegistrationAsync()
        {
            RegistrationAccount accountInformation = BuildAccountInformation();

            InputValidationResult validationResult =
                await _registrationController.RegisterAccountAsync(accountInformation);

            if (!IsLoaded)
            {
                return;
            }

            if (!validationResult.IsValid)
            {
                ShowLocalValidationError(validationResult);
                return;
            }

            passwordBoxPassword.Clear();

            var verificationPage = new VerificationCode(
                _registrationController.VerificationId, VerificationPurpose.Registration);

            IsEnabled = true;

            NavigationService.Navigate(verificationPage);
        }

        private void ShowLocalValidationError(InputValidationResult validationResult)
        {
            IsEnabled = true;
            (string title, string message) = GetLocalValidationMessage(validationResult.ErrorCode);
            ShowRegistrationError(title, message);
            FocusRegistrationField(validationResult.FieldName);
        }

        internal static (string Title, string Message) GetLocalValidationMessage(string errorCode)
        {
            if (errorCode == ErrorCodes.RequiredFields)
            {
                return (
                    Properties.Resources.TextBlock_RequiredFieldsTitle,
                    Properties.Resources.TextBlock_RequiredFieldsMessage);
            }

            if (errorCode == ErrorCodes.InvalidFieldLength)
            {
                string errorTitle = Properties.Resources.TextBlock_InvalidFieldLengthTitle;
                string messageTemplate = Properties.Resources.TextBlock_InvalidFieldLengthMessage;
                string errorMessage = string.Format(messageTemplate, RegistrationLimits.TextFieldMaximumLength);

                return (errorTitle, errorMessage);
            }

            switch (errorCode)
            {
                case ErrorCodes.InvalidEmail:
                    return (Properties.Resources.TextBlock_InvalidEmailTitle,
                        Properties.Resources.TextBlock_InvalidEmailMessage);
                case ErrorCodes.InvalidUsername:
                    return (Properties.Resources.TextBlock_InvalidUsernameTitle,
                        Properties.Resources.TextBlock_InvalidUsernameMessage);
                case ErrorCodes.InvalidPassword:
                    return (Properties.Resources.TextBlock_InvalidPasswordTitle,
                        Properties.Resources.TextBlock_InvalidPasswordMessage);
                default:
                    return (Properties.Resources.TextBlock_RegistrationInvalidInputTitle,
                        Properties.Resources.TextBlock_RegistrationInvalidInputMessage);
            }
        }

        private void ShowRegistrationError(string title, string message)
        {
            AccountDialog accountDialog = new AccountDialog(title, message);
            accountDialog.ShowOver(Window.GetWindow(this));
        }

        private void ShowConnectionError()
        {
            ShowRegistrationError(
                Properties.Resources.TextBlock_RegistrationConnectionErrorTitle,
                Properties.Resources.TextBlock_RegistrationConnectionErrorMessage);
        }

        private void ShowRegistrationFault(FaultException<RegistrationFault> registrationException)
        {
            (string title, string message, string fieldName) =
                GetRegistrationFaultFeedback(registrationException.Detail.ErrorCode);
            ShowRegistrationError(title, message);
            FocusRegistrationField(fieldName);
        }

        internal static (string Title, string Message, string FieldName) GetRegistrationFaultFeedback(string errorCode)
        {
            switch (errorCode)
            {
                case ErrorCodes.EmailAlreadyRegistered:
                    return (Properties.Resources.TextBlock_EmailAlreadyUsedTitle,
                        Properties.Resources.TextBlock_EmailAlreadyUsedMessage, nameof(RegistrationAccount.Email));
                case ErrorCodes.UsernameAlreadyTaken:
                    return (Properties.Resources.TextBlock_UsernameAlreadyUsedTitle,
                        Properties.Resources.TextBlock_UsernameAlreadyUsedMessage, nameof(RegistrationAccount.Username));
                case ErrorCodes.InvalidInput:
                    return (Properties.Resources.TextBlock_RegistrationInvalidInputTitle,
                        Properties.Resources.TextBlock_RegistrationInvalidInputMessage, string.Empty);
                default:
                    return (Properties.Resources.TextBlock_VerificationErrorTitle,
                        Properties.Resources.TextBlock_VerificationUnavailableMessage, string.Empty);
            }
        }

        private void OnPasswordChanged(object sender, RoutedEventArgs eventArgs)
        {
            PasswordBox passwordBox = (PasswordBox)sender;
            bool isPasswordEmpty = string.IsNullOrEmpty(passwordBox.Password);

            if (isPasswordEmpty)
            {
                textBlockPasswordPlaceholder.Visibility = Visibility.Visible;
            }
            else
            {
                textBlockPasswordPlaceholder.Visibility = Visibility.Collapsed;
            }
        }

        private void OnButtonSignInClick(object sender, RoutedEventArgs eventArgs)
        {
            NavigationService.Navigate(new Login());
        }
    }
}
