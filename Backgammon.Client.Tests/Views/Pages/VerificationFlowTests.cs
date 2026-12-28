using System;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Controllers;
using Backgammon.Client.Controllers.Data;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.Controllers.Verification;
using Backgammon.Client.Properties;
using Backgammon.Client.Views.Pages;

using RegistrationFault = Backgammon.Client.RegistrationReference.RegistrationFault;
using RegistrationVerificationFault = Backgammon.Client.RegistrationReference.VerificationFault;
using SettingsPage = Backgammon.Client.Views.Pages.Settings;

namespace Backgammon.Client.Tests.Views.Pages
{
    [STATestClass]
    [DoNotParallelize]
    public sealed class VerificationFlowTests
    {
        private const string RequestId = "verification-1";
        private const string ReplacementRequestId = "verification-2";
        private const string EnteredCode = "ABC123";

        private Frame _frame;
        private VerificationCode _page;
        private bool _loaded = true;
        private (string Title, string Message) _alert;

        public enum VerificationIssue
        {
            AccountVerificationFault,
            RegistrationVerificationFault,
            AuthenticationDenied,
            ConnectionLost,
            Timeout,
            SessionExpired,
            MissingSession
        }

        [TestInitialize]
        public void PrepareView()
        {
            WpfTestApplication.LoadResources();
            _frame = new Frame { JournalOwnership = JournalOwnership.OwnsJournal };
        }

        [TestCleanup]
        public void CloseView()
        {
            _page?.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
            PlayerSessionContext.ClearSession();
        }

        [TestMethod]
        [DataRow(VerificationPurpose.SignIn, typeof(MainMenu), nameof(Resources.TextBlock_LoginSuccessTitle),
            nameof(Resources.TextBlock_LoginSuccessMessage))]
        [DataRow(VerificationPurpose.PasswordChange, typeof(SettingsPage),
            nameof(Resources.TextBlock_PasswordChangeSuccessTitle), nameof(Resources.TextBlock_PasswordChangeSuccessMessage))]
        [DataRow(VerificationPurpose.Registration, typeof(Login), nameof(Resources.TextBlock_RegistrationSuccessTitle),
            nameof(Resources.TextBlock_RegistrationSuccessMessage))]
        public void VerifyClick_WithValidCode_ShowsSuccessAndOpensPurposeDestination(
            VerificationPurpose purpose, Type destination, string titleKey, string messageKey)
        {
            (string Id, string Code) sent = default;
            Task<InputValidationResult> Confirm(string id, string code)
            {
                sent = (id, code);
                return ValidCode(id, code);
            }
            OpenPage(purpose, confirm: Confirm);
            SetCode();

            WpfViewInput.Click(_page.buttonVerifyCode);
            WaitForNavigation();

            Assert.AreEqual(((RequestId, EnteredCode), (Resource(titleKey), Resource(messageKey)), destination),
                (sent, _alert, _frame.Content.GetType()));
        }

        [TestMethod]
        public void Verify_WhileServiceIsPending_DisablesPageUntilItCompletes()
        {
            var pending = new TaskCompletionSource<InputValidationResult>();
            OpenPage(confirm: (id, code) => pending.Task);

            Task verification = DispatcherWait.StartTask(_page.VerifyCodeAsync);
            bool enabledWhileWaiting = _page.IsEnabled;
            pending.SetResult(new InputValidationResult { IsValid = false });
            DispatcherWait.Until(() => verification.IsCompleted);
            verification.GetAwaiter().GetResult();

            Assert.AreEqual((false, true), (enabledWhileWaiting, _page.IsEnabled));
        }

        [TestMethod]
        public void Verify_WhenCodeFormatIsRejected_ShowsFormatErrorAndStaysOnPage()
        {
            var rejected = new InputValidationResult { IsValid = false };
            OpenPage(confirm: (id, code) => Task.FromResult(rejected));

            _page.VerifyCodeAsync().GetAwaiter().GetResult();

            Assert.AreEqual((Resources.TextBlock_VerificationInvalidFormatMessage, (object)_page, true),
                (_alert.Message, _frame.Content, _page.IsEnabled));
        }

        [TestMethod]
        [DataRow(VerificationIssue.AccountVerificationFault)]
        [DataRow(VerificationIssue.RegistrationVerificationFault)]
        public void Verify_WhenServiceRejectsCode_ShowsInvalidCodeError(VerificationIssue issue)
        {
            Exception fault = Failure(issue);
            OpenPage(confirm: (id, code) => Task.FromException<InputValidationResult>(fault));

            _page.VerifyCodeAsync().GetAwaiter().GetResult();

            Assert.AreEqual((Resources.TextBlock_VerificationErrorTitle, Resources.TextBlock_VerificationInvalidCodeMessage),
                _alert);
        }

        [TestMethod]
        [DataRow(ErrorCodes.EmailAlreadyRegistered, nameof(Resources.TextBlock_EmailAlreadyUsedTitle),
            nameof(Resources.TextBlock_EmailAlreadyUsedMessage))]
        [DataRow(ErrorCodes.UsernameAlreadyTaken, nameof(Resources.TextBlock_UsernameAlreadyUsedTitle),
            nameof(Resources.TextBlock_UsernameAlreadyUsedMessage))]
        [DataRow(ErrorCodes.InvalidInput, nameof(Resources.TextBlock_RegistrationInvalidInputTitle),
            nameof(Resources.TextBlock_RegistrationInvalidInputMessage))]
        [DataRow(ErrorCodes.ServiceUnavailable, nameof(Resources.TextBlock_VerificationErrorTitle),
            nameof(Resources.TextBlock_VerificationUnavailableMessage))]
        public void Verify_WhenRegistrationFails_ShowsCorrespondingAccountError(string code, string titleKey, string messageKey)
        {
            var fault = new FaultException<RegistrationFault>(new RegistrationFault { ErrorCode = code });
            OpenPage(VerificationPurpose.Registration, confirm: (id, input) => Task.FromException<InputValidationResult>(fault));

            _page.VerifyCodeAsync().GetAwaiter().GetResult();

            Assert.AreEqual((Resource(titleKey), Resource(messageKey)), _alert);
        }

        [TestMethod]
        public void Verify_WhenAuthenticationDeniesRequest_ShowsMissingRequestMessage()
        {
            Exception fault = Failure(VerificationIssue.AuthenticationDenied);
            OpenPage(confirm: (id, code) => Task.FromException<InputValidationResult>(fault));

            _page.VerifyCodeAsync().GetAwaiter().GetResult();

            Assert.AreEqual((Resources.TextBlock_VerificationRequestNotFoundMessage, (object)_page),
                (_alert.Message, _frame.Content));
        }

        [TestMethod]
        [DataRow(VerificationIssue.SessionExpired)]
        [DataRow(VerificationIssue.MissingSession)]
        public void Verify_WhenSessionIsLost_ClearsSessionAndReturnsToLogin(VerificationIssue issue)
        {
            SaveSessionAndHistory();
            Exception fault = Failure(issue);
            OpenPage(VerificationPurpose.PasswordChange, confirm: (id, code) => Task.FromException<InputValidationResult>(fault));

            _page.VerifyCodeAsync().GetAwaiter().GetResult();
            WaitForNavigation();

            Assert.AreEqual((false, false, typeof(Login), Resources.TextBlock_VerificationSessionUnavailableMessage),
                (PlayerSessionContext.TryGetSession(out _), _frame.CanGoBack, _frame.Content.GetType(), _alert.Message));
        }

        [TestMethod]
        [DataRow(VerificationIssue.ConnectionLost, true)]
        [DataRow(VerificationIssue.Timeout, true)]
        [DataRow(VerificationIssue.ConnectionLost, false)]
        [DataRow(VerificationIssue.Timeout, false)]
        public void Verify_WhenTransportFails_ShowsErrorOnlyWhilePageIsLoaded(VerificationIssue issue, bool loaded)
        {
            Exception fault = Failure(issue);
            OpenPage(confirm: (id, code) => Task.FromException<InputValidationResult>(fault));
            _loaded = loaded;

            _page.VerifyCodeAsync().GetAwaiter().GetResult();

            string expectedMessage = loaded ? Resources.TextBlock_VerificationUnavailableMessage : null;
            Assert.AreEqual((expectedMessage, true), (_alert.Message, _page.IsEnabled));
        }

        [TestMethod]
        public void Resend_WhenServiceIssuesNewCode_ClearsOldInputAndUsesReplacementRequest()
        {
            string resentId = null;
            string confirmedId = null;
            Task<string> Resend(string id)
            {
                resentId = id;
                return Task.FromResult(ReplacementRequestId);
            }
            Task<InputValidationResult> Confirm(string id, string code)
            {
                confirmedId = id;
                return ValidCode(id, code);
            }
            OpenPage(confirm: Confirm, resend: Resend);
            SetCode();

            WpfViewInput.Click(_page.buttonResend);
            string codeAfterResend = _page.GetCode();
            bool canResend = _page.buttonResend.IsEnabled;
            _page.VerifyCodeAsync().GetAwaiter().GetResult();

            Assert.AreEqual((RequestId, ReplacementRequestId, string.Empty, false),
                (resentId, confirmedId, codeAfterResend, canResend));
        }

        [TestMethod]
        [DataRow(0, 30, false)]
        [DataRow(29, 1, false)]
        [DataRow(30, 0, true)]
        public void Loaded_CooldownProgress_UpdatesButtonUntilResendIsAllowed(
            int ticks, int secondsRemaining, bool expectedEnabled)
        {
            OpenPage();
            _page.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));

            for (int tick = 0; tick < ticks; tick++)
            {
                _page.AdvanceResendCooldown();
            }

            string expectedText = expectedEnabled ? Resources.Button_Resend :
                string.Format(Resources.Button_ResendCountdown, secondsRemaining);
            Assert.AreEqual((expectedEnabled, (object)expectedText), (_page.buttonResend.IsEnabled, _page.buttonResend.Content));
        }

        [TestMethod]
        public void Resend_ResponseAfterLeavingPage_DoesNotChangeEnteredCode()
        {
            var pending = new TaskCompletionSource<string>();
            OpenPage(resend: id => pending.Task);
            SetCode();
            Task resend = DispatcherWait.StartTask(_page.ResendCodeAsync);

            _loaded = false;
            pending.SetResult(ReplacementRequestId);
            DispatcherWait.Until(() => resend.IsCompleted);
            resend.GetAwaiter().GetResult();

            Assert.AreEqual(EnteredCode, _page.GetCode());
        }

        [TestMethod]
        [DataRow(VerificationIssue.AccountVerificationFault)]
        [DataRow(VerificationIssue.RegistrationVerificationFault)]
        public void Resend_WhenVerificationRequestIsRejected_RestartsCooldown(VerificationIssue issue)
        {
            Exception fault = Failure(issue);
            OpenPage(resend: id => Task.FromException<string>(fault));

            _page.ResendCodeAsync().GetAwaiter().GetResult();

            Assert.AreEqual((Resources.TextBlock_VerificationInvalidCodeMessage, false,
                    (object)string.Format(Resources.Button_ResendCountdown, 30)),
                (_alert.Message, _page.buttonResend.IsEnabled, _page.buttonResend.Content));
        }

        [TestMethod]
        [DataRow(true, nameof(Resources.TextBlock_UsernameAlreadyUsedMessage))]
        [DataRow(false, nameof(Resources.TextBlock_VerificationRequestNotFoundMessage))]
        public void Resend_WhenAccountServiceRejectsOperation_EnablesRetry(bool registration, string expectedMessage)
        {
            Exception fault = registration
                ? (Exception)new FaultException<RegistrationFault>(
                    new RegistrationFault { ErrorCode = ErrorCodes.UsernameAlreadyTaken })
                : Failure(VerificationIssue.AuthenticationDenied);
            VerificationPurpose purpose = registration ? VerificationPurpose.Registration : VerificationPurpose.SignIn;
            OpenPage(purpose, resend: id => Task.FromException<string>(fault));

            _page.ResendCodeAsync().GetAwaiter().GetResult();

            Assert.AreEqual((Resource(expectedMessage), true, (object)Resources.Button_Resend),
                (_alert.Message, _page.buttonResend.IsEnabled, _page.buttonResend.Content));
        }

        [TestMethod]
        [DataRow(VerificationIssue.ConnectionLost)]
        [DataRow(VerificationIssue.Timeout)]
        public void Resend_WhenTransportFails_ReportsFailureAndMakesRetryAvailable(VerificationIssue issue)
        {
            Exception fault = Failure(issue);
            OpenPage(resend: id => Task.FromException<string>(fault));
            SetCode();

            _page.ResendCodeAsync().GetAwaiter().GetResult();

            Assert.AreEqual((Resources.TextBlock_VerificationUnavailableMessage, true, EnteredCode),
                (_alert.Message, _page.buttonResend.IsEnabled, _page.GetCode()));
        }

        [TestMethod]
        public void Resend_WhenSessionIsMissing_ReturnsToLogin()
        {
            SaveSessionAndHistory();
            Exception fault = Failure(VerificationIssue.MissingSession);
            OpenPage(VerificationPurpose.PasswordChange, resend: id => Task.FromException<string>(fault));

            _page.ResendCodeAsync().GetAwaiter().GetResult();
            WaitForNavigation();

            Assert.AreEqual((typeof(Login), Resources.TextBlock_VerificationSessionUnavailableMessage),
                (_frame.Content.GetType(), _alert.Message));
        }

        [TestMethod]
        [DataRow(VerificationPurpose.Registration, typeof(AccountRegistration))]
        [DataRow(VerificationPurpose.PasswordChange, typeof(ChangePassword))]
        [DataRow(VerificationPurpose.SignIn, typeof(Login))]
        public void BackClick_CancelsVerificationAndReturnsToOrigin(VerificationPurpose purpose, Type destination)
        {
            string canceledRequest = null;
            Task Cancel(string id)
            {
                canceledRequest = id;
                return Task.CompletedTask;
            }
            OpenPage(purpose, cancel: Cancel);

            WpfViewInput.Click(_page.buttonBack);
            WaitForNavigation();

            Assert.AreEqual((RequestId, destination), (canceledRequest, _frame.Content.GetType()));
        }

        [TestMethod]
        [DataRow(VerificationIssue.AccountVerificationFault)]
        [DataRow(VerificationIssue.RegistrationVerificationFault)]
        [DataRow(VerificationIssue.AuthenticationDenied)]
        [DataRow(VerificationIssue.ConnectionLost)]
        [DataRow(VerificationIssue.Timeout)]
        public void Cancel_WhenRemoteCancellationFails_StillReturnsToOrigin(VerificationIssue issue)
        {
            Exception fault = Failure(issue);
            OpenPage(VerificationPurpose.Registration, cancel: id => Task.FromException(fault));

            _page.CancelCodeAsync().GetAwaiter().GetResult();
            WaitForNavigation();

            Assert.AreEqual((typeof(AccountRegistration), (string)null), (_frame.Content.GetType(), _alert.Message));
        }

        [TestMethod]
        [DataRow(VerificationIssue.SessionExpired)]
        [DataRow(VerificationIssue.MissingSession)]
        public void Cancel_WhenSessionIsUnavailable_ClearsHistoryAndReturnsToLogin(VerificationIssue issue)
        {
            SaveSessionAndHistory();
            Exception fault = Failure(issue);
            OpenPage(VerificationPurpose.PasswordChange, cancel: id => Task.FromException(fault));

            _page.CancelCodeAsync().GetAwaiter().GetResult();
            WaitForNavigation();

            Assert.AreEqual((typeof(Login), false, Resources.TextBlock_VerificationSessionUnavailableMessage),
                (_frame.Content.GetType(), _frame.CanGoBack, _alert.Message));
        }

        private void OpenPage(VerificationPurpose purpose = VerificationPurpose.SignIn,
            Func<string, string, Task<InputValidationResult>> confirm = null,
            Func<string, Task<string>> resend = null, Func<string, Task> cancel = null)
        {
            _page = new VerificationCode(RequestId, purpose, confirm ?? ValidCode, resend, cancel,
                RecordAlert, () => _loaded);
            WpfViewInput.Navigate(_frame, _page);
        }

        private void WaitForNavigation()
        {
            DispatcherWait.Until(() => !ReferenceEquals(_frame.Content, _page));
        }

        private void SaveSessionAndHistory()
        {
            PlayerSessionContext.SaveSession(new PlayerSession { SessionId = "session-verification" });
            WpfViewInput.Navigate(_frame, new Page());
        }

        private void SetCode()
        {
            WpfViewInput.Paste(_page.textBoxDigit1, new DataObject(DataFormats.UnicodeText, EnteredCode),
                DataFormats.UnicodeText);
        }

        private void RecordAlert(string title, string message)
        {
            _alert = (title, message);
        }

        private static Task<InputValidationResult> ValidCode(string id, string code)
        {
            return Task.FromResult(new InputValidationResult { IsValid = true });
        }

        private static string Resource(string key)
        {
            return Resources.ResourceManager.GetString(key, Resources.Culture);
        }

        private static Exception Failure(VerificationIssue issue)
        {
            switch (issue)
            {
                case VerificationIssue.AccountVerificationFault:
                    return new FaultException<VerificationFault>(new VerificationFault { ErrorCode = ErrorCodes.InvalidCode });
                case VerificationIssue.RegistrationVerificationFault:
                    return new FaultException<RegistrationVerificationFault>(
                        new RegistrationVerificationFault { ErrorCode = ErrorCodes.InvalidCode });
                case VerificationIssue.AuthenticationDenied:
                    return new FaultException<AuthenticationFault>(new AuthenticationFault { ErrorCode = ErrorCodes.AccessDenied });
                case VerificationIssue.SessionExpired:
                    return new FaultException<AuthenticationFault>(new AuthenticationFault { ErrorCode = ErrorCodes.SessionExpired });
                case VerificationIssue.ConnectionLost:
                    return new CommunicationException("Connection closed.");
                case VerificationIssue.Timeout:
                    return new TimeoutException("Request timed out.");
                case VerificationIssue.MissingSession:
                    return new NullReferenceException("Session was cleared.");
                default:
                    throw new ArgumentOutOfRangeException(nameof(issue));
            }
        }
    }
}
