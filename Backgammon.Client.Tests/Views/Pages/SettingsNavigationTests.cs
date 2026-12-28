using System;
using System.Windows.Controls;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Views.Pages;

using SettingsPage = Backgammon.Client.Views.Pages.Settings;

namespace Backgammon.Client.Tests.Views.Pages
{
    [STATestClass]
    [DoNotParallelize]
    public sealed class SettingsNavigationTests
    {
        private Frame _frame;
        private string _selectedCulture;

        [TestInitialize]
        public void PrepareView()
        {
            WpfTestApplication.LoadResources();
            _frame = new Frame();
        }

        [TestMethod]
        [DataRow("buttonLanguage", typeof(Language))]
        [DataRow("buttonChangePassword", typeof(ChangePassword))]
        [DataRow("buttonBack", typeof(MainMenu))]
        public void SettingsClick_NavigatesToMatchingPage(string buttonName, Type destination)
        {
            var page = new SettingsPage();
            WpfViewInput.Navigate(_frame, page);
            var button = (Button)page.FindName(buttonName);

            WpfViewInput.Click(button);
            DispatcherWait.Until(() => !ReferenceEquals(_frame.Content, page));

            Assert.AreEqual(destination, _frame.Content.GetType());
        }

        [TestMethod]
        [DataRow("buttonSpanish", "es")]
        [DataRow("buttonEnglish", "en-US")]
        public void LanguageClick_RequestsSelectedCulture(string buttonName, string culture)
        {
            var page = new Language(RecordCulture);
            var button = (Button)page.FindName(buttonName);

            WpfViewInput.Click(button);

            Assert.AreEqual(culture, _selectedCulture);
        }

        [TestMethod]
        public void LanguageBackClick_ReturnsToSettings()
        {
            var page = new Language(RecordCulture);
            WpfViewInput.Navigate(_frame, page);

            WpfViewInput.Click(page.buttonBack);
            DispatcherWait.Until(() => !ReferenceEquals(_frame.Content, page));

            Assert.IsInstanceOfType(_frame.Content, typeof(SettingsPage));
        }

        private void RecordCulture(string culture)
        {
            _selectedCulture = culture;
        }
    }
}
