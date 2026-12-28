using System;
using System.Threading.Tasks;
using System.Windows.Controls;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.GuestAccessReference;
using Backgammon.Client.Properties;
using Backgammon.Client.Views.Pages;

namespace Backgammon.Client.Tests.Views.Pages
{
    [STATestClass]
    [DoNotParallelize]
    public sealed class HomeTests
    {
        private Frame _frame;
        private Home _page;
        private (string Title, string Message) _alert;

        [TestInitialize]
        public void PrepareView()
        {
            WpfTestApplication.LoadResources();
            _frame = new Frame();
        }

        [TestMethod]
        public void SignInClick_OpensLoginPage()
        {
            OpenHome();

            WpfViewInput.Click(_page.buttonSignIn);
            DispatcherWait.Until(() => !ReferenceEquals(_frame.Content, _page));

            Assert.IsInstanceOfType(_frame.Content, typeof(Login));
        }

        [TestMethod]
        public void GuestClick_WhenServiceSucceeds_OpensMainMenu()
        {
            OpenHome();

            WpfViewInput.Click(_page.buttonGuest);
            DispatcherWait.Until(() => !ReferenceEquals(_frame.Content, _page));

            Assert.IsInstanceOfType(_frame.Content, typeof(MainMenu));
        }

        [TestMethod]
        [DataRow(ViewServiceFailure.ServiceFault)]
        [DataRow(ViewServiceFailure.ConnectionLost)]
        [DataRow(ViewServiceFailure.Timeout)]
        public void EnterAsGuest_WhenServiceFails_ShowsLocalizedError(ViewServiceFailure failure)
        {
            OpenHome(() => Task.FromException(failure.CreateException<GuestAccessFault>()));

            _page.EnterAsGuestAsync().GetAwaiter().GetResult();

            Assert.AreEqual((Resources.TextBlock_GuestAccessErrorTitle, Resources.TextBlock_GuestAccessErrorMessage), _alert);
        }

        [TestMethod]
        [DataRow(ViewServiceFailure.ServiceFault)]
        [DataRow(ViewServiceFailure.ConnectionLost)]
        [DataRow(ViewServiceFailure.Timeout)]
        public void EnterAsGuest_WhenServiceFails_ReenablesHomeForAnotherAttempt(ViewServiceFailure failure)
        {
            OpenHome(() => Task.FromException(failure.CreateException<GuestAccessFault>()));

            _page.EnterAsGuestAsync().GetAwaiter().GetResult();

            Assert.AreEqual((true, (object)_page), (_page.IsEnabled, _frame.Content));
        }

        [TestMethod]
        public void EnterAsGuest_WhileServiceIsPending_DisablesHome()
        {
            var pending = new TaskCompletionSource<bool>();
            OpenHome(() => pending.Task);

            Task access = DispatcherWait.StartTask(_page.EnterAsGuestAsync);
            bool enabledWhilePending = _page.IsEnabled;
            pending.SetResult(true);
            DispatcherWait.Until(() => access.IsCompleted);
            access.GetAwaiter().GetResult();

            Assert.IsFalse(enabledWhilePending);
        }

        [TestMethod]
        public void EnterAsGuest_OnSuccess_ReenablesHomeBeforeNavigationGuardRuns()
        {
            OpenHome();
            bool? enabledDuringNavigation = null;
            _frame.Navigating += (sender, args) => enabledDuringNavigation = _page.IsEnabled;

            _page.EnterAsGuestAsync().GetAwaiter().GetResult();

            Assert.AreEqual(true, enabledDuringNavigation);
        }

        private void OpenHome(Func<Task> enterAsGuest = null)
        {
            _page = new Home(enterAsGuest ?? CompleteGuestAccess, RecordAlert);
            WpfViewInput.Navigate(_frame, _page);
        }

        private static Task CompleteGuestAccess()
        {
            return Task.CompletedTask;
        }

        private void RecordAlert(string title, string message)
        {
            _alert = (title, message);
        }
    }
}
