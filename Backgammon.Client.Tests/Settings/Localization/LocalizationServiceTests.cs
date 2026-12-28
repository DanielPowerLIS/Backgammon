using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Threading;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Properties;
using Backgammon.Client.Settings.Localization;

namespace Backgammon.Client.Tests.Settings.Localization
{
    [TestClass]
    [DoNotParallelize]
    public sealed class LocalizationServiceTests
    {
        private readonly LocalizationService _localization = LocalizationService.Current;
        private string _originalLanguage;
        private CultureInfo _originalCulture;
        private CultureInfo _originalUiCulture;
        private CultureInfo _originalDefaultCulture;
        private CultureInfo _originalDefaultUiCulture;
        private CultureInfo _originalResourceCulture;

        [TestInitialize]
        public void SaveCultureSettings()
        {
            _originalLanguage = _localization.CultureName;
            _originalCulture = Thread.CurrentThread.CurrentCulture;
            _originalUiCulture = Thread.CurrentThread.CurrentUICulture;
            _originalDefaultCulture = CultureInfo.DefaultThreadCurrentCulture;
            _originalDefaultUiCulture = CultureInfo.DefaultThreadCurrentUICulture;
            _originalResourceCulture = Resources.Culture;
        }

        [TestCleanup]
        public void RestoreCultureSettings()
        {
            _localization.ApplyLanguage(_originalLanguage);
            CultureInfo.DefaultThreadCurrentCulture = _originalDefaultCulture;
            CultureInfo.DefaultThreadCurrentUICulture = _originalDefaultUiCulture;
            Thread.CurrentThread.CurrentCulture = _originalCulture;
            Thread.CurrentThread.CurrentUICulture = _originalUiCulture;
            Resources.Culture = _originalResourceCulture;
        }

        // CP-151.
        [TestMethod]
        public void ApplyLanguage_UppercaseSpanishCode_SelectsSpanishCulture()
        {
            _localization.ApplyLanguage("ES");

            Assert.AreEqual(LanguageOptions.SpanishCultureName, _localization.CultureName);
        }

        // CP-152.
        [TestMethod]
        public void ApplyLanguage_UnsupportedCulture_SelectsEnglishCulture()
        {
            _localization.ApplyLanguage(LanguageOptions.SpanishCultureName);

            _localization.ApplyLanguage("fr-FR");

            Assert.AreEqual(LanguageOptions.EnglishCultureName, _localization.CultureName);
        }

        // CP-153.
        [TestMethod]
        public void ApplyLanguage_LanguageChanges_NotifiesCultureAndTextBindings()
        {
            _localization.ApplyLanguage(LanguageOptions.EnglishCultureName);
            var changes = new List<string>();
            void RecordChange(object sender, PropertyChangedEventArgs args)
            {
                changes.Add(args.PropertyName);
            }

            _localization.PropertyChanged += RecordChange;

            try
            {
                _localization.ApplyLanguage(LanguageOptions.SpanishCultureName);

                CollectionAssert.AreEquivalent(new[] { "Item[]", nameof(LocalizationService.CultureName) }, changes);
            }
            finally
            {
                _localization.PropertyChanged -= RecordChange;
            }
        }

        // CP-154.
        [TestMethod]
        public void GetLocalizedText_UnknownKey_ReturnsRequestedKey()
        {
            const string missingKey = "Missing_Localization_Test_Key";
            _localization.ApplyLanguage(LanguageOptions.EnglishCultureName);

            string text = _localization[missingKey];

            Assert.AreEqual(missingKey, text);
        }

        // CP-155.
        [TestMethod]
        public void GetLocalizedText_ChatLengthWarningInSpanish_MentionsCharacterLimit()
        {
            _localization.ApplyLanguage(LanguageOptions.SpanishCultureName);
            const string expected = "No se puede enviar más de 200 caracteres, intenta con esa cantidad o menos";

            string text = _localization[nameof(Resources.Message_ChatMessageTooLong)];

            Assert.AreEqual(expected, text);
        }

        // CP-156.
        [TestMethod]
        public void GetLocalizedText_ChatLengthWarningInEnglish_MentionsCharacterLimit()
        {
            _localization.ApplyLanguage(LanguageOptions.EnglishCultureName);
            const string expected = "You can send up to 200 characters. Try again with 200 characters or fewer.";

            string text = _localization[nameof(Resources.Message_ChatMessageTooLong)];

            Assert.AreEqual(expected, text);
        }

        // CP-157.
        [TestMethod]
        public void GetLocalizedText_PreparationTimeoutInSpanish_ExplainsLobbyClosure()
        {
            _localization.ApplyLanguage(LanguageOptions.SpanishCultureName);
            const string expected = "Se agotó el tiempo de preparación. La sala se cerró.";

            string text = _localization[nameof(Resources.Message_PreparationTimedOut)];

            Assert.AreEqual(expected, text);
        }

        // CP-158.
        [TestMethod]
        public void GetLocalizedText_PreparationTimeoutInEnglish_ExplainsLobbyClosure()
        {
            _localization.ApplyLanguage(LanguageOptions.EnglishCultureName);
            const string expected = "Preparation time ran out. The lobby was closed.";

            string text = _localization[nameof(Resources.Message_PreparationTimedOut)];

            Assert.AreEqual(expected, text);
        }

        // CP-159.
        [TestMethod]
        public void GetLocalizedText_PendingWinSaveInSpanish_ExplainsConnectionProblem()
        {
            _localization.ApplyLanguage(LanguageOptions.SpanishCultureName);
            const string expected = "Por un problema de conexión puede que se guarde correctamente la victoria.";

            string text = _localization[nameof(Resources.Message_MatchWinSavePending)];

            Assert.AreEqual(expected, text);
        }

        // CP-160.
        [TestMethod]
        public void GetLocalizedText_PointsCreditedInEnglish_ProvidesTemplateForAwardedPoints()
        {
            _localization.ApplyLanguage(LanguageOptions.EnglishCultureName);
            const int awardedPoints = 15;
            string template = _localization[nameof(Resources.Message_MatchPointsCredited)];

            string text = string.Format(CultureInfo.CurrentCulture, template, awardedPoints);

            Assert.AreEqual("You earned 15 points.", text);
        }
    }
}
