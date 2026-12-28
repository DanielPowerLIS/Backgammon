using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.InvitationReference;
using Backgammon.Client.Views.Dialog;

namespace Backgammon.Client.Tests.Views.Dialog
{
    [STATestClass]
    [DoNotParallelize]
    public sealed class InvitationWindowTests
    {
        private InvitationWindow _window;

        [TestCleanup]
        public void CloseWindow()
        {
            _window?.Close();
        }

        [TestMethod]
        public void OpenWindow_HostsPageForReceivedInvitation()
        {
            WpfTestApplication.LoadResources();
            var invitation = new Invitation { InvitationId = "invite-1", ExpiresAtUtc = DateTime.UtcNow.AddMinutes(1) };

            _window = new InvitationWindow(invitation);
            DispatcherWait.Until(() => _window.invitationHost.Content != null);

            Assert.AreEqual((invitation.InvitationId, (object)_window.InvitationPage),
                (_window.InvitationPage.InvitationId, _window.invitationHost.Content));
        }
    }
}
