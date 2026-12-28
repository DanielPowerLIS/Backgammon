using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.InvitationReference;
using Backgammon.Client.Properties;
using Backgammon.Client.Views.Pages;

namespace Backgammon.Client.Tests.Views.Pages
{
    [STATestClass]
    public sealed class InvitationPageTests
    {
        private const string InvitationId = "invite-1";
        private const string HostUsername = "Rosa";

        private InvitationPage _page;
        private Invitation _invitation;

        [TestInitialize]
        public void CreatePage()
        {
            _invitation = new Invitation { InvitationId = InvitationId, HostUsername = HostUsername };
            _page = new InvitationPage(_invitation);
        }

        [TestCleanup]
        public void StopExpirationTimer()
        {
            _page?.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
        }

        [TestMethod]
        public void Constructor_MissingInvitation_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new InvitationPage(null));
        }

        [TestMethod]
        public void Loaded_ActiveInvitation_ShowsHostAndRemainingSeconds()
        {
            const int secondsRemaining = 12;
            _invitation.ExpiresAtUtc = DateTime.UtcNow.AddSeconds(secondsRemaining);

            LoadPage();

            Assert.AreEqual(
                (string.Format(Resources.Message_LobbyInvitationHost, HostUsername),
                    string.Format(Resources.Message_LobbyInvitationTime, secondsRemaining)),
                (_page.textBlockHost.Text, _page.textBlockTime.Text));
        }

        [TestMethod]
        public void AcceptButton_Click_RaisesAcceptedWithInvitationId()
        {
            var responses = new List<(string Action, string InvitationId)>();
            _page.Accepted += id => responses.Add(("accept", id));
            _page.Rejected += id => responses.Add(("reject", id));
            Button button = FindDecisionButton(Resources.Button_Accept);

            WpfViewInput.Click(button);

            CollectionAssert.AreEqual(new[] { ("accept", InvitationId) }, responses);
        }

        [TestMethod]
        public void RejectButton_Click_RaisesRejectedWithInvitationId()
        {
            var rejected = new List<string>();
            _page.Rejected += rejected.Add;
            Button button = FindDecisionButton(Resources.Button_Reject);

            WpfViewInput.Click(button);

            CollectionAssert.AreEqual(new[] { InvitationId }, rejected);
        }

        [TestMethod]
        public void Loaded_AlreadyExpiredInvitation_RaisesExpiredImmediately()
        {
            _invitation.ExpiresAtUtc = DateTime.UtcNow.AddSeconds(-1);
            var expired = new List<string>();
            _page.Expired += expired.Add;

            LoadPage();

            CollectionAssert.AreEqual(new[] { InvitationId }, expired);
        }

        [TestMethod]
        public void ExpirationTimer_InvitationExpiresWhileOpen_RaisesExpired()
        {
            _invitation.ExpiresAtUtc = DateTime.UtcNow.AddSeconds(20);
            var expired = new List<string>();
            _page.Expired += expired.Add;
            LoadPage();

            _invitation.ExpiresAtUtc = DateTime.UtcNow.AddSeconds(-1);

            DispatcherWait.Until(() => expired.Count > 0);
            CollectionAssert.AreEqual(new[] { InvitationId }, expired);
        }

        private Button FindDecisionButton(string label)
        {
            var container = (StackPanel)((Border)_page.Content).Child;
            StackPanel decisions = container.Children.OfType<StackPanel>().Single();
            return decisions.Children.OfType<Button>().Single(button => Equals(button.Content, label));
        }

        private void LoadPage()
        {
            _page.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        }
    }
}
