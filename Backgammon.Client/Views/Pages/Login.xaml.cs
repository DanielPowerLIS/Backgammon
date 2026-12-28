using System;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Controllers;
using Backgammon.Client.Controllers.Authentication;
using Backgammon.Client.Controllers.Data;
using Backgammon.Client.Controllers.Verification;
using Backgammon.Client.Settings.Logging;
using Backgammon.Client.Views.Dialog;

namespace Backgammon.Client.Views.Pages
{

    public partial class Login : Page
    {
        private readonly AuthenticationController _authenticationController;
        private readonly Action<string, string> _showLoginDialog;

        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(Login));

        public Login()
            : this(null)
        {
        }

        internal Login(Action<string, string> showLoginDialog)
        {
            InitializeComponent();

            _authenticationController = new AuthenticationController();
            _showLoginDialog = showLoginDialog ?? ShowLoginDialog;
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

        private async void OnSignInClick(object sender, RoutedEventArgs eventArgs)
        {
            IsEnabled = false;

            try
            {
                await SignInWithFeedbackAsync();
            }
            finally
            {
                IsEnabled = true;
            }
        }

        private async Task SubmitSignInAsync()
        {
            InputValidationResult validationResult = await _authenticationController.SignInAsync(
                    textBoxUsernameOrEmail.Text,
                    passwordBoxPassword.Password);

            if (!validationResult.IsValid)
            {
                IsEnabled = true;
                _showLoginDialog(
                    Properties.Resources.TextBlock_RequiredFieldsTitle,
                    Properties.Resources.TextBlock_RequiredFieldsMessage);

                if (validationResult.FieldName == nameof(Credentials.Password))
                {
                    passwordBoxPassword.Focus();
                }
                else
                {
                    textBoxUsernameOrEmail.Focus();
                }

                return;
            }

            OpenVerificationPage();
        }

        private async Task SignInWithFeedbackAsync()
        {
            try
            {
                await SubmitSignInAsync();
            }
            catch (FaultException<AuthenticationFault> authenticationException)
            {
                ShowAuthenticationError(authenticationException);
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(
                    communicationException,
                    "A communication failure prevented sign-in from completing.");

                ShowConnectionError();
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(
                    timeoutException,
                    "The sign-in request exceeded the time limit.");

                ShowConnectionError();
            }
        }

        private void ShowAuthenticationError(FaultException<AuthenticationFault> authenticationException)
        {
            (string title, string message) = GetAuthenticationMessage(authenticationException.Detail.ErrorCode);
            _showLoginDialog(title, message);
        }

        internal static (string Title, string Message) GetAuthenticationMessage(string errorCode)
        {
            if (errorCode == ErrorCodes.InvalidInput)
            {
                return (
                    Properties.Resources.TextBlock_RequiredFieldsTitle,
                    Properties.Resources.TextBlock_RequiredFieldsMessage);
            }

            if (errorCode == ErrorCodes.InvalidCredentials)
            {
                return (
                    Properties.Resources.TextBlock_LoginInvalidCredentialsTitle,
                    Properties.Resources.TextBlock_LoginInvalidCredentialsMessage);
            }

            return (Properties.Resources.TextBlock_LoginConnectionErrorTitle,
                Properties.Resources.TextBlock_LoginConnectionErrorMessage);
        }

        private void OpenVerificationPage()
        {
            string verificationId = _authenticationController.VerificationId;

            var verificationPage = new VerificationCode(verificationId, VerificationPurpose.SignIn);

            IsEnabled = true;
            
            NavigationService.Navigate(verificationPage);
        }

        private void ShowConnectionError()
        {
            _showLoginDialog(
                Properties.Resources.TextBlock_LoginConnectionErrorTitle,
                Properties.Resources.TextBlock_LoginConnectionErrorMessage);
        }

        private void ShowLoginDialog(string title, string message)
        {
            AccountDialog dialog = new AccountDialog(title, message);
            dialog.ShowOver(Window.GetWindow(this));
        }

        private void OnBackClick(object sender, RoutedEventArgs eventArgs)
        {
            NavigationService.Navigate(new Home());
        }

        private void OnButtonSignUpClick(object sender, RoutedEventArgs eventArgs)
        {
            NavigationService.Navigate(new AccountRegistration());
        }
    }
}
