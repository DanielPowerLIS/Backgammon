using System;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Navigation;
using System.Windows.Threading;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Controllers;
using Backgammon.Client.Controllers.Data;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.Controllers.Verification;
using Backgammon.Client.Settings.Logging;
using Backgammon.Client.Views.Dialog;

using RegistrationFault = Backgammon.Client.RegistrationReference.RegistrationFault;
using RegistrationVerificationFault = Backgammon.Client.RegistrationReference.VerificationFault;

namespace Backgammon.Client.Views.Pages
{
    public partial class VerificationCode : Page
    {
        private string _verificationId;
        private readonly TextBox[] _codeTextBoxes;
        private readonly VerificationController _verificationController;
        private readonly DispatcherTimer _resendTimer;

        private bool _isSessionUnavailable;

        private readonly VerificationPurpose _verificationPurpose;

        private static readonly int ResendIntervalSeconds = 30;
        private int _resendSecondsRemaining;

        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(VerificationCode));

        public VerificationCode(string verificationId, VerificationPurpose verificationPurpose)
        {
            InitializeComponent();

            _verificationId = verificationId;
            _isSessionUnavailable = false;
            _verificationPurpose = verificationPurpose;
            _verificationController = new VerificationController(verificationPurpose);
            _resendTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1)
            };
            _resendTimer.Tick += OnResendTimerTick;

            _codeTextBoxes = new[]
            {
                textBoxDigit1, textBoxDigit2, textBoxDigit3,
                textBoxDigit4, textBoxDigit5, textBoxDigit6
            };

            ConfigureCodeInputs();
            Loaded += OnPageLoaded;
            Unloaded += OnPageUnloaded;
        }


        private void ConfigureCodeInputs()
        {
            foreach (TextBox codeTextBox in _codeTextBoxes)
            {
                codeTextBox.PreviewTextInput += OnCodeTextInput;
                codeTextBox.PreviewKeyDown += OnCodeKeyDown;
                codeTextBox.GotKeyboardFocus += OnCodeKeyboardFocus;
                DataObject.AddPastingHandler(codeTextBox, OnCodePasting);
            }
        }

        private void OnPageLoaded(object sender, RoutedEventArgs eventArgs)
        {
            FocusCodeInput(0);
            StartResendCooldown();
        }

        private void OnPageUnloaded(object sender, RoutedEventArgs eventArgs)
        {
            _resendTimer.Stop();
        }

        private void StartResendCooldown()
        {
            if (!IsLoaded || _isSessionUnavailable)
            {
                return;
            }

            _resendSecondsRemaining = ResendIntervalSeconds;
            buttonResend.IsEnabled = false;
            UpdateResendButtonText();
            _resendTimer.Start();
        }

        private void OnResendTimerTick(object sender, EventArgs eventArgs)
        {
            _resendSecondsRemaining--;

            if (_resendSecondsRemaining <= 0)
            {
                _resendTimer.Stop();
                buttonResend.IsEnabled = true;
                buttonResend.Content = Properties.Resources.Button_Resend;
                return;
            }

            UpdateResendButtonText();
        }

        private void UpdateResendButtonText()
        {
            buttonResend.Content = string.Format(
                Properties.Resources.Button_ResendCountdown,
                _resendSecondsRemaining);
        }

        private void OnCodeTextInput(object sender, TextCompositionEventArgs eventArgs)
        {
            var codeTextBox = (TextBox)sender;

            WriteCodeText(codeTextBox, eventArgs.Text);
            eventArgs.Handled = true;
        }

        private void WriteCodeText(TextBox codeTextBox, string text)
        {
            int index = Array.IndexOf(_codeTextBoxes, codeTextBox);

            foreach (char character in text)
            {
                if (index >= _codeTextBoxes.Length)
                {
                    break;
                }

                _codeTextBoxes[index].Text = character.ToString();
                index++;
            }

            int targetIndex = Math.Min(index, _codeTextBoxes.Length - 1);
            FocusCodeInput(targetIndex);
        }

        private void OnCodeKeyDown(object sender, KeyEventArgs eventArgs)
        {
            var codeTextBox = (TextBox)sender;

            if (eventArgs.Key == Key.Back)
            {
                DeletePreviousCharacter(codeTextBox);
                eventArgs.Handled = true;
            }
            else if (eventArgs.Key == Key.Delete)
            {
                codeTextBox.Clear();
                eventArgs.Handled = true;
            }
        }

        private void DeletePreviousCharacter(TextBox codeTextBox)
        {
            if (codeTextBox.Text.Length > 0)
            {
                codeTextBox.Clear();
                return;
            }

            int index = Array.IndexOf(_codeTextBoxes, codeTextBox);

            if (index > 0)
            {
                int previousIndex = index - 1;
                _codeTextBoxes[previousIndex].Clear();
                FocusCodeInput(previousIndex);
            }
        }

        private void OnCodeKeyboardFocus(object sender, KeyboardFocusChangedEventArgs eventArgs)
        {
            var codeTextBox = (TextBox)sender;
            codeTextBox.SelectAll();
        }

        private void OnCodePasting(object sender, DataObjectPastingEventArgs eventArgs)
        {
            bool containsText = eventArgs.DataObject.GetDataPresent(DataFormats.UnicodeText);

            if (containsText)
            {
                var codeTextBox = (TextBox)sender;
                string text = (string)eventArgs.DataObject.GetData(DataFormats.UnicodeText);
                WriteCodeText(codeTextBox, text);
            }

            eventArgs.CancelCommand();
        }

        private void FocusCodeInput(int index)
        {
            TextBox codeTextBox = _codeTextBoxes[index];
            codeTextBox.Focus();
            codeTextBox.SelectAll();
        }

        private async void OnVerifyCodeClick(object sender, RoutedEventArgs eventArgs)
        {
            IsEnabled = false;

            try
            {
                await VerifyWithFeedbackAsync();
            }
            finally
            {
                IsEnabled = true;
            }
        }

        private async void OnResendClick(object sender, RoutedEventArgs eventArgs)
        {
            IsEnabled = false;
            buttonResend.IsEnabled = false;

            try
            {
                await ResendWithFeedbackAsync();
            }
            finally
            {
                IsEnabled = true;

                if (IsLoaded && !_isSessionUnavailable)
                {
                    FocusCodeInput(0);
                }
            }
        }

        private async Task ResendWithFeedbackAsync()
        {
            try
            {
                string verificationId =
                    await _verificationController.ResendVerificationAsync(_verificationId);

                ApplyVerificationResend(verificationId);
            }
            catch (FaultException<VerificationFault> verificationException)
            {
                HandleVerificationFault(verificationException.Detail.ErrorCode);
                StartResendCooldown();
            }
            catch (FaultException<RegistrationVerificationFault> verificationException)
            {
                HandleVerificationFault(verificationException.Detail.ErrorCode);
                StartResendCooldown();
            }
            catch (FaultException<AuthenticationFault> authenticationException)
            {
                ShowAuthenticationError(authenticationException.Detail.ErrorCode);
                ResetResendButton();
            }
            catch (FaultException<RegistrationFault> registrationException)
            {
                ShowRegistrationError(registrationException.Detail.ErrorCode);
                ResetResendButton();
            }
            catch (NullReferenceException sessionException)
            {
                ApplicationLogger.LogWarning(
                    sessionException,
                    "The client could not access the current session while resending the verification code.");

                HandleUnavailableSession();
                NavigateBack();
            }
            catch (CommunicationException communicationException)
            {
                HandleResendFailure(communicationException);
            }
            catch (TimeoutException timeoutException)
            {
                HandleResendFailure(timeoutException);
            }
        }

        private void ApplyVerificationResend(string verificationId)
        {
            if (!IsLoaded || _isSessionUnavailable)
            {
                return;
            }

            _verificationId = verificationId;
            ClearCodeInputs();
            StartResendCooldown();
        }

        private void ResetResendButton()
        {
            if (!IsLoaded || _isSessionUnavailable)
            {
                return;
            }

            buttonResend.IsEnabled = true;
            buttonResend.Content = Properties.Resources.Button_Resend;
        }

        private void ClearCodeInputs()
        {
            foreach (TextBox codeTextBox in _codeTextBoxes)
            {
                codeTextBox.Clear();
            }
        }

        private async void OnBackClick(object sender, RoutedEventArgs eventArgs)
        {
            IsEnabled = false;
            _resendTimer.Stop();

            try
            {
                await CancelVerificationWithFeedbackAsync();
            }
            finally
            {
                IsEnabled = true;
                NavigateBack();
            }
        }

        private async Task CancelVerificationWithFeedbackAsync()
        {
            try
            {
                await _verificationController.CancelVerificationAsync(_verificationId);
            }
            catch (FaultException<VerificationFault>)
            {
                // The service records this rejection; local cleanup continues.
            }
            catch (FaultException<RegistrationVerificationFault>)
            {
                // The service records this rejection; local cleanup continues.
            }
            catch (FaultException<AuthenticationFault> authenticationException)
            {
                if (authenticationException.Detail.ErrorCode == ErrorCodes.SessionExpired)
                {
                    HandleUnavailableSession();
                }
            }
            catch (NullReferenceException sessionException)
            {
                ApplicationLogger.LogWarning(
                    sessionException,
                    "The client could not access the current session while canceling verification.");

                HandleUnavailableSession();
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException,
                    "The verification request could not be cancelled before returning.");
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException,
                    "Verification cancellation timed out before returning.");
            }
        }

        private void NavigateBack()
        {
            if (!IsLoaded)
            {
                return;
            }

            IsEnabled = true;

            if (_isSessionUnavailable)
            {
                NavigationService.Navigated += OnSessionUnavailableNavigationCompleted;
                NavigationService.Navigate(new Login());
            }
            else if (_verificationPurpose == VerificationPurpose.Registration)
            {
                NavigationService.Navigate(new AccountRegistration());
            }
            else if (_verificationPurpose == VerificationPurpose.PasswordChange)
            {
                NavigationService.Navigate(new ChangePassword());
            }
            else
            {
                NavigationService.Navigate(new Login());
            }
        }

        internal string GetCode()
        {
            string[] codeParts =
            {
                textBoxDigit1.Text,
                textBoxDigit2.Text,
                textBoxDigit3.Text,
                textBoxDigit4.Text,
                textBoxDigit5.Text,
                textBoxDigit6.Text
            };

            string code = string.Concat(codeParts);

            return code;
        }

        private async Task SubmitVerificationAsync()
        {
            string code = GetCode();

            InputValidationResult validationResult = await _verificationController.ConfirmVerificationAsync(
                    _verificationId, code);

            if (!validationResult.IsValid)
            {
                ShowInvalidFormatMessage();
                FocusCodeInput(0);
            }
            else
            {
                ShowSuccessfulVerification();
            }
        }

        private async Task VerifyWithFeedbackAsync()
        {
            try
            {
                await SubmitVerificationAsync();
            }
            catch (FaultException<VerificationFault> verificationException)
            {
                HandleVerificationFault(verificationException.Detail.ErrorCode);
            }
            catch (FaultException<RegistrationVerificationFault> verificationException)
            {
                HandleVerificationFault(verificationException.Detail.ErrorCode);
            }
            catch (FaultException<AuthenticationFault> authenticationException)
            {
                ShowAuthenticationError(authenticationException.Detail.ErrorCode);
            }
            catch (FaultException<RegistrationFault> registrationException)
            {
                ShowRegistrationError(registrationException.Detail.ErrorCode);
            }
            catch (NullReferenceException sessionException)
            {
                ApplicationLogger.LogWarning(
                    sessionException,
                    "The client could not access the current session while confirming verification.");

                HandleUnavailableSession();
                NavigateBack();
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException,
                    "A communication failure prevented verification from completing.");

                ShowVerificationUnavailableMessage();
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException,
                    "The verification request exceeded the time limit.");

                ShowVerificationUnavailableMessage();
            }
        }

        private void ShowInvalidFormatMessage()
        {
            var dialog = new AccountDialog(
                Properties.Resources.TextBlock_VerificationErrorTitle,
                Properties.Resources.TextBlock_VerificationInvalidFormatMessage);

            Window owner = Window.GetWindow(this);
            dialog.ShowOver(owner);
        }

        private void ShowVerificationUnavailableMessage()
        {
            if (!IsLoaded || _isSessionUnavailable)
            {
                return;
            }

            var dialog = new AccountDialog(
                Properties.Resources.TextBlock_VerificationErrorTitle,
                Properties.Resources.TextBlock_VerificationUnavailableMessage);

            Window owner = Window.GetWindow(this);
            dialog.ShowOver(owner);
        }

        private void ShowSuccessfulVerification()
        {
            if (!IsLoaded || _isSessionUnavailable)
            {
                return;
            }

            string title = GetVerificationMessage(
                Properties.Resources.TextBlock_LoginSuccessTitle,
                Properties.Resources.TextBlock_PasswordChangeSuccessTitle,
                Properties.Resources.TextBlock_RegistrationSuccessTitle);

            string message = GetVerificationMessage(
                Properties.Resources.TextBlock_LoginSuccessMessage,
                Properties.Resources.TextBlock_PasswordChangeSuccessMessage,
                Properties.Resources.TextBlock_RegistrationSuccessMessage);

            _resendTimer.Stop();

            var dialog = new AccountDialog(title, message);
            Window owner = Window.GetWindow(this);
            dialog.ShowOver(owner);

            IsEnabled = true;

            if (_verificationPurpose == VerificationPurpose.Registration)
            {
                NavigationService.Navigate(new Login());
            }
            else if (_verificationPurpose == VerificationPurpose.PasswordChange)
            {
                NavigationService.Navigate(new Settings());
            }
            else
            {
                NavigationService.Navigate(new MainMenu());
            }
        }

        private string GetVerificationMessage(
            string signInMessage, string passwordChangeMessage, string registrationMessage)
        {
            string message = signInMessage;

            if (_verificationPurpose == VerificationPurpose.Registration)
            {
                message = registrationMessage;
            }
            else if (_verificationPurpose == VerificationPurpose.PasswordChange)
            {
                message = passwordChangeMessage;
            }

            return message;
        }

        internal string GetVerificationErrorMessage(string errorCode)
        {
            string message = Properties.Resources.TextBlock_VerificationUnavailableMessage;

            switch (errorCode)
            {
                case ErrorCodes.InvalidCode:
                    message = Properties.Resources.TextBlock_VerificationInvalidCodeMessage;
                    break;
                case ErrorCodes.RequestExpired:
                    message = GetVerificationMessage(
                        Properties.Resources.TextBlock_VerificationExpiredMessage,
                        Properties.Resources.TextBlock_PasswordChangeVerificationExpiredMessage,
                        Properties.Resources.TextBlock_RegistrationVerificationExpiredMessage);
                    break;
                case ErrorCodes.AttemptsExhausted:
                    message = GetVerificationMessage(
                        Properties.Resources.TextBlock_VerificationAttemptsExhaustedMessage,
                        Properties.Resources.TextBlock_PasswordChangeVerificationAttemptsExhaustedMessage,
                        Properties.Resources.TextBlock_RegistrationVerificationAttemptsExhaustedMessage);
                    break;
                case ErrorCodes.RequestNotFound:
                case ErrorCodes.InvalidRequest:
                case ErrorCodes.AccessDenied:
                    message = GetVerificationMessage(
                        Properties.Resources.TextBlock_VerificationRequestNotFoundMessage,
                        Properties.Resources.TextBlock_PasswordChangeVerificationRequestNotFoundMessage,
                        Properties.Resources.TextBlock_RegistrationVerificationRequestNotFoundMessage);
                    break;
                case ErrorCodes.ResendTooSoon:
                    message = Properties.Resources.TextBlock_VerificationResendTooSoonMessage;
                    break;
            }

            return message;
        }

        private void ShowVerificationError(string errorCode)
        {
            if (!IsLoaded || _isSessionUnavailable)
            {
                return;
            }

            string message = GetVerificationErrorMessage(errorCode);

            var dialog = new AccountDialog(
                Properties.Resources.TextBlock_VerificationErrorTitle,
                message);

            Window owner = Window.GetWindow(this);
            dialog.ShowOver(owner);
        }

        private void HandleUnavailableSession()
        {
            if (!IsLoaded || _isSessionUnavailable)
            {
                return;
            }

            _isSessionUnavailable = true;
            _resendTimer.Stop();
            PlayerSessionContext.ClearSession();

            var dialog = new AccountDialog(
                Properties.Resources.Title_SessionError,
                Properties.Resources.TextBlock_VerificationSessionUnavailableMessage);

            Window owner = Window.GetWindow(this);
            dialog.ShowOver(owner);
        }

        private void ShowAuthenticationError(string errorCode)
        {
            if (!IsLoaded)
            {
                return;
            }

            if (errorCode == ErrorCodes.SessionExpired)
            {
                HandleUnavailableSession();
                NavigateBack();
            }
            else
            {
                ShowVerificationError(errorCode);
            }
        }

        private void OnSessionUnavailableNavigationCompleted(object sender, NavigationEventArgs navigationArguments)
        {
            var navigationFrame = (Frame)sender;
            NavigationService pageNavigation = navigationFrame.NavigationService;

            pageNavigation.Navigated -= OnSessionUnavailableNavigationCompleted;

            while (pageNavigation.CanGoBack)
            {
                pageNavigation.RemoveBackEntry();
            }
        }

        private void HandleVerificationFault(string errorCode)
        {
            

            ShowVerificationError(errorCode);
        }

        private void ShowRegistrationError(string errorCode)
        {
            if (!IsLoaded || _isSessionUnavailable)
            {
                return;
            }

            string title = Properties.Resources.TextBlock_VerificationErrorTitle;
            string message = Properties.Resources.TextBlock_VerificationUnavailableMessage;

            switch (errorCode)
            {
                case ErrorCodes.EmailAlreadyRegistered:
                    title = Properties.Resources.TextBlock_EmailAlreadyUsedTitle;
                    message = Properties.Resources.TextBlock_EmailAlreadyUsedMessage;
                    break;
                case ErrorCodes.UsernameAlreadyTaken:
                    title = Properties.Resources.TextBlock_UsernameAlreadyUsedTitle;
                    message = Properties.Resources.TextBlock_UsernameAlreadyUsedMessage;
                    break;
                case ErrorCodes.InvalidInput:
                    title = Properties.Resources.TextBlock_RegistrationInvalidInputTitle;
                    message = Properties.Resources.TextBlock_RegistrationInvalidInputMessage;
                    break;
            }

            var dialog = new AccountDialog(title, message);
            Window owner = Window.GetWindow(this);
            dialog.ShowOver(owner);
        }

        private void HandleResendFailure(Exception resendException)
        {
            ApplicationLogger.LogError(resendException,
                "The verification code resend could not be completed.");

            ShowVerificationUnavailableMessage();
            ResetResendButton();
        }
    }
}
