using System;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Controllers;
using Backgammon.Client.Controllers.Data;
using Backgammon.Client.Controllers.PasswordChange;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.Controllers.Verification;
using Backgammon.Client.Settings.Logging;
using Backgammon.Client.Views.Dialog;

namespace Backgammon.Client.Views.Pages
{

    public partial class ChangePassword : Page
    {
        private readonly PasswordChangeController _passwordChangeController;

        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(ChangePassword));

        public ChangePassword()
        {
            InitializeComponent();

            _passwordChangeController = new PasswordChangeController();
        }

        private void OnCurrentPasswordChanged(object sender, RoutedEventArgs eventArgs)
        {
            UpdatePasswordPlaceholder((PasswordBox)sender, textBlockCurrentPasswordPlaceholder);
        }

        private void OnNewPasswordChanged(object sender, RoutedEventArgs eventArgs)
        {
            UpdatePasswordPlaceholder((PasswordBox)sender, textBlockNewPasswordPlaceholder);
        }

        private void OnConfirmPasswordChanged(object sender, RoutedEventArgs eventArgs)
        {
            UpdatePasswordPlaceholder((PasswordBox)sender, textBlockConfirmPasswordPlaceholder);
        }

        private void UpdatePasswordPlaceholder(PasswordBox passwordBox, TextBlock placeholder)
        {
            bool isPasswordEmpty = string.IsNullOrEmpty(passwordBox.Password);

            if (isPasswordEmpty)
            {
                placeholder.Visibility = Visibility.Visible;
            }
            else
            {
                placeholder.Visibility = Visibility.Collapsed;
            }
        }

        private async void OnChangePasswordClick(object sender, RoutedEventArgs eventArgs)
        {
            IsEnabled = false;

            try
            {
                await RequestPasswordChangeWithFeedbackAsync();
            }
            finally
            {
                IsEnabled = true;
            }
        }

        private void OnBackClick(object sender, RoutedEventArgs eventArgs)
        {
            ClearPasswordInputs();
            NavigationService.Navigate(new Settings());
        }

        private async Task SubmitPasswordChangeAsync()
        {
            InputValidationResult validationResult =
                await _passwordChangeController.RequestPasswordChangeAsync(
                    passwordBoxCurrentPassword.Password,
                    passwordBoxNewPassword.Password,
                    passwordBoxConfirmPassword.Password);

            if (!IsLoaded)
            {
                return;
            }

            if (!validationResult.IsValid)
            {
                ShowPasswordChangeError(validationResult.ErrorCode, validationResult.FieldName);
                return;
            }

            ClearPasswordInputs();

            var verificationPage = new VerificationCode(
                _passwordChangeController.VerificationId, VerificationPurpose.PasswordChange);

            IsEnabled = true;

            NavigationService.Navigate(verificationPage);
        }

        private async Task RequestPasswordChangeWithFeedbackAsync()
        {
            try
            {
                await SubmitPasswordChangeAsync();
            }
            catch (FaultException<AuthenticationFault> authenticationException)
            {
                ShowPasswordChangeError(authenticationException.Detail.ErrorCode, string.Empty);
            }
            catch (NullReferenceException sessionException)
            {
                ApplicationLogger.LogWarning(
                    sessionException,
                    "The client could not access the current session while requesting a password change.");

                HandleUnavailableSession();
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException,
                    "A communication failure prevented the password change request.");

                ShowPasswordChangeError(ErrorCodes.ServiceUnavailable, string.Empty);
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException,
                    "The password change request exceeded the time limit.");

                ShowPasswordChangeError(ErrorCodes.ServiceUnavailable, string.Empty);
            }
        }

        private void ShowPasswordChangeError(string errorCode, string fieldName)
        {
            if (errorCode == ErrorCodes.SessionExpired)
            {
                HandleUnavailableSession();
                return;
            }

            (string title, string message, string targetField) = GetPasswordChangeMessage(errorCode, fieldName);
            ShowPasswordChangeMessage(title, message, targetField);
        }

        internal static (string Title, string Message, string FieldName) GetPasswordChangeMessage(
            string errorCode, string fieldName)
        {
            string title = Properties.Resources.TextBlock_InvalidPasswordTitle;
            string message = Properties.Resources.TextBlock_PasswordChangeUnavailableMessage;

            switch (errorCode)
            {
                case ErrorCodes.RequiredFields:
                    title = Properties.Resources.TextBlock_RequiredFieldsTitle;
                    message = Properties.Resources.TextBlock_RequiredFieldsMessage;
                    break;
                case ErrorCodes.InvalidPassword:
                case ErrorCodes.InvalidInput:
                    message = Properties.Resources.TextBlock_InvalidPasswordMessage;
                    fieldName = "newPassword";
                    break;
                case ErrorCodes.PasswordMismatch:
                    message = Properties.Resources.TextBlock_PasswordMismatchMessage;
                    break;
                case ErrorCodes.PasswordUnchanged:
                    message = Properties.Resources.TextBlock_PasswordUnchangedMessage;
                    break;
                case ErrorCodes.InvalidCredentials:
                    title = Properties.Resources.TextBlock_LoginIncorrectPasswordTitle;
                    message = Properties.Resources.TextBlock_LoginIncorrectPasswordMessage;
                    fieldName = "currentPassword";
                    break;
                case ErrorCodes.AccessDenied:
                    title = Properties.Resources.Title_SessionError;
                    message = Properties.Resources.TextBlock_PasswordChangeAccountRequiredMessage;
                    break;
                default:
                    title = Properties.Resources.Title_ConnectionError;
                    break;
            }

            return (title, message, fieldName);
        }

        private void ShowPasswordChangeMessage(
            string title, string message, string fieldName)
        {
            if (!IsLoaded)
            {
                return;
            }

            IsEnabled = true;

            var dialog = new AccountDialog(title, message);
            Window owner = Window.GetWindow(this);
            dialog.ShowOver(owner);

            switch (fieldName)
            {
                case "currentPassword":
                    passwordBoxCurrentPassword.Focus();
                    break;
                case "newPassword":
                    passwordBoxNewPassword.Focus();
                    break;
                case "confirmPassword":
                    passwordBoxConfirmPassword.Focus();
                    break;
            }
        }

        internal void ClearPasswordInputs()
        {
            passwordBoxCurrentPassword.Clear();
            passwordBoxNewPassword.Clear();
            passwordBoxConfirmPassword.Clear();
        }

        private void HandleUnavailableSession()
        {
            if (!IsLoaded)
            {
                return;
            }

            ClearPasswordInputs();
            PlayerSessionContext.ClearSession();
            IsEnabled = true;

            var dialog = new AccountDialog(
                Properties.Resources.Title_SessionError,
                Properties.Resources.TextBlock_VerificationSessionUnavailableMessage);

            Window owner = Window.GetWindow(this);
            dialog.ShowOver(owner);

            NavigationService.Navigated += OnSessionUnavailableNavigationCompleted;
            NavigationService.Navigate(new Login());
        }

        private void OnSessionUnavailableNavigationCompleted(
            object sender, NavigationEventArgs navigationArguments)
        {
            var navigationFrame = (Frame)sender;
            NavigationService pageNavigation = navigationFrame.NavigationService;

            pageNavigation.Navigated -= OnSessionUnavailableNavigationCompleted;

            while (pageNavigation.CanGoBack)
            {
                pageNavigation.RemoveBackEntry();
            }
        }
    }
}
