using System;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Controllers;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.ProfileReference;
using Backgammon.Client.Properties;
using Backgammon.Client.Views.Pages;

using ProfilePage = Backgammon.Client.Views.Pages.PlayerProfile;
using ProfileData = Backgammon.Client.ProfileReference.PlayerProfile;

namespace Backgammon.Client.Tests.Views.Pages
{
    [STATestClass]
    [DoNotParallelize]
    public sealed class ProfileFlowTests
    {
        private const string SessionId = "profile-session";
        private const string Username = "Rosa";
        private const string FriendUsername = "Alex";
        private const int FriendAccountId = 25;
        private const string SavedDescription = "Ready to play.";
        private const string EditedDescription = "See you at the board.";

        private ProfilePage _page;
        private bool _canShowAlert = true;
        private (string Title, string Message) _alert;

        [TestInitialize]
        public void PrepareView()
        {
            WpfTestApplication.LoadResources();
            PlayerSessionContext.SaveSession(new PlayerSession { SessionId = SessionId, Username = Username });
        }

        [TestCleanup]
        public void ClearSession()
        {
            PlayerSessionContext.ClearSession();
        }

        [TestMethod]
        public void Loaded_OwnProfile_RequestsCurrentSessionAndDisplaysUsername()
        {
            string sent = null;
            Task<ProfileData> Read(string sessionId)
            {
                sent = sessionId;
                return Task.FromResult(CreateProfile());
            }
            OpenProfile(getOwn: Read);

            _page.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));

            Assert.AreEqual((SessionId, Username, SavedDescription),
                (sent, _page.textBlockUsername.Text, _page.textBlockDescription.Text));
        }

        [TestMethod]
        public void LoadProfile_FriendProfile_UsesFriendAccountAndKeepsEditorDisabled()
        {
            (string Session, int Account) sent = default;
            Task<ProfileData> Read(string sessionId, int accountId)
            {
                sent = (sessionId, accountId);
                return Task.FromResult(CreateProfile());
            }
            OpenProfile(own: false, getFriend: Read);

            DispatcherWait.Complete(_page.LoadProfileAsync);

            Assert.AreEqual(((SessionId, FriendAccountId), FriendUsername, false),
                (sent, _page.textBlockUsername.Text, _page.buttonEditDescription.IsEnabled));
        }

        [TestMethod]
        [DataRow(true, ErrorCodes.SessionExpired, nameof(Resources.Message_ProfileLoadSessionExpired))]
        [DataRow(false, ErrorCodes.AccessDenied, nameof(Resources.Message_ProfileAccessDenied))]
        [DataRow(true, ErrorCodes.ProfileNotFound, nameof(Resources.Message_OwnProfileNotFound))]
        [DataRow(false, ErrorCodes.ProfileNotFound, nameof(Resources.Message_ProfileNotFound))]
        [DataRow(true, ErrorCodes.ServiceUnavailable, nameof(Resources.Message_ProfileServiceUnavailable))]
        [DataRow(false, "UnexpectedError", nameof(Resources.Message_ProfileLoadError))]
        public void LoadProfile_WhenServiceRejectsRequest_ShowsCorrespondingError(bool own, string errorCode, string messageKey)
        {
            var fault = new FaultException<PlayerProfileFault>(new PlayerProfileFault { ErrorCode = errorCode });
            OpenFailedProfile(own, fault);

            DispatcherWait.Complete(_page.LoadProfileAsync);

            string expectedMessage = Resources.ResourceManager.GetString(messageKey, Resources.Culture);
            Assert.AreEqual((Resources.TextBlock_Button_Profile, expectedMessage), _alert);
        }

        [TestMethod]
        [DataRow(true, ViewServiceFailure.ConnectionLost)]
        [DataRow(false, ViewServiceFailure.ConnectionLost)]
        [DataRow(true, ViewServiceFailure.Timeout)]
        [DataRow(false, ViewServiceFailure.Timeout)]
        public void LoadProfile_WhenTransportFails_ShowsProfileLoadError(bool own, ViewServiceFailure failure)
        {
            OpenFailedProfile(own, failure.CreateException<PlayerProfileFault>());

            DispatcherWait.Complete(_page.LoadProfileAsync);

            Assert.AreEqual(Resources.Message_ProfileLoadError, _alert.Message);
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void LoadProfile_WhenServiceReturnsNull_ShowsUnavailableProfileMessage(bool own)
        {
            var response = Task.FromResult<ProfileData>(null);
            OpenProfile(own, id => response, (id, friend) => response);

            DispatcherWait.Complete(_page.LoadProfileAsync);

            Assert.AreEqual(Resources.Message_ProfileLoadError, _alert.Message);
        }

        [TestMethod]
        public void LoadProfile_WhenSessionIsMissing_ShowsSessionExpiredError()
        {
            PlayerSessionContext.ClearSession();
            OpenProfile();

            DispatcherWait.Complete(_page.LoadProfileAsync);

            Assert.AreEqual(Resources.Message_ProfileLoadSessionExpired, _alert.Message);
        }

        [TestMethod]
        public void LoadProfile_ErrorArrivingAfterViewCloses_DoesNotOpenAlert()
        {
            var pending = new TaskCompletionSource<ProfileData>();
            OpenProfile(getOwn: id => pending.Task);
            Task load = DispatcherWait.StartTask(_page.LoadProfileAsync);

            _canShowAlert = false;
            pending.SetException(new TimeoutException("The profile request timed out."));
            DispatcherWait.Until(() => load.IsCompleted);
            load.GetAwaiter().GetResult();

            Assert.IsNull(_alert.Message);
        }

        [TestMethod]
        [DataRow("  See you at the board.  ", EditedDescription)]
        [DataRow("   ", "")]
        public void SaveClick_OnSuccess_TrimsDraftAndShowsSavedDescription(string draft, string expected)
        {
            (string Session, string Description) sent = default;
            Task<bool> Update(string sessionId, string description)
            {
                sent = (sessionId, description);
                return Task.FromResult(true);
            }
            OpenEditor(Update, draft);

            WpfViewInput.Click(_page.buttonSaveDescription);

            string expectedText = expected.Length == 0 ? Resources.TextBlock_NoDescription : expected;
            Assert.AreEqual(((SessionId, expected), expectedText, Visibility.Collapsed),
                (sent, _page.textBlockDescription.Text, _page.textBoxDescription.Visibility));
        }

        [TestMethod]
        public void SaveDescription_WhenUpdateIsNotConfirmed_KeepsDraftAndPriorDescription()
        {
            OpenEditor((id, description) => Task.FromResult(false));

            DispatcherWait.Complete(_page.SaveDescriptionAsync);

            Assert.AreEqual((SavedDescription, EditedDescription, Visibility.Visible),
                (_page.textBlockDescription.Text, _page.textBoxDescription.Text, _page.textBoxDescription.Visibility));
        }

        [TestMethod]
        public void SaveDescription_WhileUpdateIsPending_DisablesSaveButton()
        {
            var pending = new TaskCompletionSource<bool>();
            OpenEditor((id, description) => pending.Task);
            Task save = DispatcherWait.StartTask(_page.SaveDescriptionAsync);

            bool enabledWhileWaiting = _page.buttonSaveDescription.IsEnabled;
            pending.SetResult(false);
            DispatcherWait.Until(() => save.IsCompleted);
            save.GetAwaiter().GetResult();

            Assert.AreEqual((false, true), (enabledWhileWaiting, _page.buttonSaveDescription.IsEnabled));
        }

        [TestMethod]
        [DataRow(ViewServiceFailure.ServiceFault)]
        [DataRow(ViewServiceFailure.ConnectionLost)]
        [DataRow(ViewServiceFailure.Timeout)]
        public void SaveDescription_WhenServiceFails_PreservesEditorForRetry(ViewServiceFailure failure)
        {
            Exception error = failure.CreateException<PlayerProfileFault>();
            OpenEditor((id, description) => Task.FromException<bool>(error));

            DispatcherWait.Complete(_page.SaveDescriptionAsync);

            Assert.AreEqual((Resources.Message_ProfileUpdateError, Visibility.Visible, EditedDescription, true),
                (_alert.Message, _page.textBoxDescription.Visibility, _page.textBoxDescription.Text,
                    _page.buttonSaveDescription.IsEnabled));
        }

        [TestMethod]
        public void SaveDescription_WhenSessionIsMissing_ShowsUpdateError()
        {
            OpenEditor(UnexpectedUpdate);
            PlayerSessionContext.ClearSession();

            DispatcherWait.Complete(_page.SaveDescriptionAsync);

            Assert.AreEqual((Resources.Message_ProfileUpdateError, true), (_alert.Message, _page.buttonSaveDescription.IsEnabled));
        }

        [TestMethod]
        public void AvatarClick_OnOwnProfile_OpensAvatarSelection()
        {
            OpenProfile();
            var frame = new Frame();
            WpfViewInput.Navigate(frame, _page);

            WpfViewInput.ReleaseLeftButton(_page.ellipseAvatar);
            DispatcherWait.Until(() => !ReferenceEquals(frame.Content, _page));

            Assert.IsInstanceOfType(frame.Content, typeof(Avatars));
        }

        private void OpenFailedProfile(bool own, Exception error)
        {
            Task<ProfileData> response = Task.FromException<ProfileData>(error);
            OpenProfile(own, id => response, (id, friend) => response);
        }

        private void OpenProfile(bool own = true, Func<string, Task<ProfileData>> getOwn = null,
            Func<string, int, Task<ProfileData>> getFriend = null, Func<string, string, Task<bool>> update = null)
        {
            _page = new ProfilePage(own, FriendAccountId, FriendUsername, getOwn, getFriend, update,
                RecordAlert, () => _canShowAlert);
        }

        private void OpenEditor(Func<string, string, Task<bool>> update, string draft = EditedDescription)
        {
            OpenProfile(update: update);
            _page.PopulateProfile(CreateProfile());
            WpfViewInput.Click(_page.buttonEditDescription);
            _page.textBoxDescription.Text = draft;
        }

        private void RecordAlert(string title, string message)
        {
            _alert = (title, message);
        }

        private static ProfileData CreateProfile()
        {
            return new ProfileData { Description = SavedDescription, AccountCode = "ACC123", Wins = 3 };
        }

        private static Task<bool> UnexpectedUpdate(string id, string description)
        {
            throw new InvalidOperationException("Saving requires an active session.");
        }
    }
}
