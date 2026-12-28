using System.Windows;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Controllers.Session;

using SettingsPage = Backgammon.Client.Views.Pages.Settings;

namespace Backgammon.Client.Tests.Views.Pages
{
    [STATestClass]
    [DoNotParallelize]
    public sealed class SettingsTests
    {
        [TestCleanup]
        public void ClearSession()
        {
            PlayerSessionContext.ClearSession();
        }

        [TestMethod]
        [DataRow(false, true)]
        [DataRow(true, false)]
        public void Loaded_PlayerType_GatesAccountAndPasswordButtons(bool isGuest, bool expectedEnabled)
        {
            WpfTestApplication.LoadResources();
            PlayerSessionContext.SaveSession(new PlayerSession { IsGuest = isGuest });
            var page = new SettingsPage();

            page.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));

            Assert.AreEqual((expectedEnabled, expectedEnabled),
                (page.buttonAccount.IsEnabled, page.buttonChangePassword.IsEnabled));
        }
    }
}
