using System;
using System.Collections.Generic;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

using Backgammon.Client.Controllers;
using Backgammon.Client.Controllers.Game;
using Backgammon.Client.Controllers.Lobby;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.GameReference;
using Backgammon.Client.MatchReference;
using Backgammon.Client.Settings.Logging;
using Backgammon.Client.Views.Dialog;
using Backgammon.Client.Views.Game.Controls;
using Backgammon.Client.Views.Game.Models;
using Backgammon.Client.Views.Models;
using Backgammon.Client.Views.Pages;

using GameMatchFault = Backgammon.Client.GameReference.MatchFault;
using LobbyFault = Backgammon.Client.LobbyReference.LobbyFault;
using LobbyPage = Backgammon.Client.Views.Pages.Lobby;

namespace Backgammon.Client.Views.Game
{
    public partial class GamePage : Page
    {
        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(GamePage));

        private GameController _gameController;
        private bool _isStateLoaded;
        private long _renderedVersion;

        private MatchStartControl _matchStartControl;

        private DiceRollDialog _openingRollDialog;
        private bool _isPlayerReady;

        private static readonly int FirstDieIndex = 1;
        private static readonly int SecondDieIndex = 2;
        private static readonly int NoDieUses = 0;
        private static readonly int NoPointSelected = -1;
        private const long UnrenderedVersion = 0;

        private bool _isPreparationLoaded;
        private long _renderedPreparationVersion;

        private int _selectedSourcePointNumber;
        private bool _isMovingChecker;

        private bool _isResultShown;
        private readonly DispatcherTimer _connectionTimer = new DispatcherTimer();
        private bool _isCheckingConnection;
        private bool _isReconnecting;
        private bool _hasHandledPreparationTimeout;
        private AccountDialog _reconnectingDialog;

        private MatchState _renderedState;

        private readonly LobbyPage _lobbyPage;
        private readonly Func<bool> _isMovementViewLoaded;

        public MatchSession CurrentMatch { get; }

        public GamePage(MatchSession matchSession, LobbyPage lobbyPage = null)
            : this(matchSession, lobbyPage, null)
        {
        }

        internal GamePage(MatchSession matchSession, LobbyPage lobbyPage, Func<bool> isMovementViewLoaded)
        {
            if (matchSession == null)
            {
                throw new ArgumentNullException(nameof(matchSession));
            }

            _isMovementViewLoaded = isMovementViewLoaded ?? (() => IsLoaded);
            InitializeComponent();
            _connectionTimer.Interval = TimeSpan.FromSeconds(5);
            _connectionTimer.Tick += OnConnectionTimerTick;

            _lobbyPage = lobbyPage;

            _selectedSourcePointNumber = NoPointSelected;

            CurrentMatch = matchSession;

            Loaded += OnPageLoaded;
            Unloaded += OnPageUnloaded;

            _isMovingChecker = false;
            _renderedState = null;
            _isPreparationLoaded = false;
            _isResultShown = false;
            _renderedPreparationVersion = UnrenderedVersion;
        }

        private async void OnPageLoaded(object sender, RoutedEventArgs routedEventArgs)
        {
            if (_gameController != null)
            {
                return;
            }

            _isStateLoaded = false;
            _isPlayerReady = false;
            _renderedVersion = 0;
            SetMovingChecker(false);
            turnDiceControlGame.IsEnabled = false;
            turnDiceControlGame.SetRolling(false);
            _isPreparationLoaded = false;
            _renderedPreparationVersion = UnrenderedVersion;

            var gameController = new GameController(CurrentMatch);
            _gameController = gameController;

            gameController.MatchStateUpdated += OnMatchStateUpdated;
            gameController.MatchPreparationUpdated += OnMatchPreparationUpdated;

            try
            {
                await LoadGameAsync(gameController);
            }
            catch (FaultException<GameMatchFault> matchException)
            {
                if (_lobbyPage == null || matchException.Detail?.ErrorCode == ErrorCodes.PreparationTimedOut)
                {
                    StopUnavailableMatch(matchException.Detail.ErrorCode);
                }
                else
                {
                    ShowGameLoadError(gameController);
                }
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogWarning(communicationException, "The match state could not be loaded.");

                await RecoverConnectionAsync(gameController);
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogWarning(
                    timeoutException, "Loading the match state exceeded the time limit.");

                await RecoverConnectionAsync(gameController);
            }
        }

        private async Task LoadGameAsync(GameController gameController)
        {
            await gameController.LoadMatchStateAsync();

            if (!IsLoaded || !ReferenceEquals(_gameController, gameController))
            {
                return;
            }

            _isStateLoaded = true;
            await RefreshBoardAsync();

            if (_isResultShown)
            {
                return;
            }

            await gameController.LoadMatchPreparationAsync();

            if (!IsLoaded || !ReferenceEquals(_gameController, gameController))
            {
                return;
            }

            _isPreparationLoaded = true;
            RefreshPreparation();

            await gameController.RegisterPlayerReadyAsync();

            if (!IsLoaded || !ReferenceEquals(_gameController, gameController))
            {
                return;
            }

            _isPlayerReady = true;
            RefreshPreparation();
            _connectionTimer.Start();
        }

        private async void OnPageUnloaded(object sender, RoutedEventArgs routedEventArgs)
        {
            _connectionTimer.Stop();
            CloseReconnectingDialog();
            _isPlayerReady = false;

            matchClockControlGame.StopDisplay();
            RemoveMatchStartControl();
            RemoveCaptureNotice();
            CloseOpeningRollDialog();

            GameController gameController = _gameController;

            _isPreparationLoaded = false;
            _gameController = null;
            _isStateLoaded = false;
            _renderedState = null;
            _selectedSourcePointNumber = NoPointSelected;

            UpdateCheckerHighlights();
            UpdateTurnButtons();

            if (gameController == null)
            {
                return;
            }

            gameController.MatchStateUpdated -= OnMatchStateUpdated;
            gameController.MatchPreparationUpdated -= OnMatchPreparationUpdated;

            try
            {
                await Task.Run(gameController.CloseConnection);
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogWarning(
                    communicationException, "The game connection could not close normally.");
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogWarning(
                    timeoutException, "Closing the game connection exceeded the time limit.");
            }
        }

        private async void OnMatchPreparationUpdated()
        {
            if (!Dispatcher.CheckAccess())
            {
                var refreshAction = new Action(RefreshPreparation);

                try
                {
                    await Dispatcher.InvokeAsync(refreshAction);
                }
                catch (TaskCanceledException)
                {
                    ApplicationLogger.LogInformation(
                        "The preparation display update was canceled on the client.");
                }

                return;
            }

            RefreshPreparation();
        }

        private void RefreshPreparation()
        {
            if (!IsLoaded || !_isPreparationLoaded || _gameController == null)
            {
                return;
            }

            MatchPreparation preparation = _gameController.CurrentPreparation;

            if (preparation.Version > _renderedPreparationVersion)
            {
                _renderedPreparationVersion = preparation.Version;

                UpdateMatchAnnouncement(preparation);
            }

            UpdateOpeningRollDialog(preparation);
        }

        private async void OnMatchStateUpdated()
        {
            try
            {
                if (Dispatcher.CheckAccess())
                {
                    await RefreshBoardAsync();
                }
                else
                {
                    await Dispatcher.InvokeAsync(RefreshBoardAsync).Task.Unwrap();
                }
            }
            catch (TaskCanceledException)
            {
                ApplicationLogger.LogInformation("The board display update was canceled on the client.");
            }
        }

        private async Task RefreshBoardAsync()
        {
            if (!IsLoaded || !_isStateLoaded || _gameController == null)
            {
                return;
            }

            MatchState matchState = _gameController.CurrentState;

            if (RenderMatchState(matchState))
            {
                await ShowMatchResultAsync(matchState);
            }
        }

        internal bool RenderMatchState(MatchState matchState)
        {
            if (matchState.Version <= _renderedVersion)
            {
                return false;
            }

            BoardState boardState = BoardState.CreateFromMatchBoard(matchState.Board);

            boardControlGame.RenderBoard(boardState);

            UpdateCaptureNotice(matchState);

            _renderedState = matchState;
            _renderedVersion = matchState.Version;
            _isStateLoaded = true;
            _selectedSourcePointNumber = NoPointSelected;

            UpdateTurnDice(matchState);
            UpdateMatchClock(matchState);
            UpdateCheckerHighlights();
            UpdateTurnButtons();

            textBlockSharedPot.Text = matchState.SharedPot.ToString();

            return true;
        }

        internal void UpdateMatchAnnouncement(MatchPreparation preparation)
        {
            if (preparation.Phase == MatchPhase.WaitingForPlayers)
            {
                MatchStartControl startControl = GetMatchStartControl();

                startControl.ShowWaiting(Properties.Resources.Message_MatchWaitingForPlayers);

                return;
            }

            if (preparation.Phase == MatchPhase.StartingCountdown)
            {
                MatchStartControl startControl = GetMatchStartControl();

                TimeSpan duration = preparation.CountdownEndsAtUtc - preparation.ServerTimeUtc;

                startControl.StartCountdown(Properties.Resources.Message_MatchStarting, duration);

                return;
            }

            RemoveMatchStartControl();
        }

        private MatchStartControl GetMatchStartControl()
        {
            if (_matchStartControl == null)
            {
                _matchStartControl = new MatchStartControl();

                contentControlMatchStart.Content = _matchStartControl;
            }

            return _matchStartControl;
        }

        private void RemoveMatchStartControl()
        {
            if (_matchStartControl == null)
            {
                return;
            }

            _matchStartControl.StopCountdown();

            contentControlMatchStart.Content = null;
            _matchStartControl = null;
        }

        private void UpdateOpeningRollDialog(MatchPreparation preparation)
        {
            if (_openingRollDialog != null)
            {
                _openingRollDialog.ApplyMatchPreparation(preparation);

                return;
            }

            if (!_isPlayerReady || preparation.Phase != MatchPhase.OpeningRoll)
            {
                return;
            }

            ShowOpeningRollDialog(preparation);
        }

        private void ShowOpeningRollDialog(MatchPreparation preparation)
        {
            int playerId = PlayerSessionContext.GetSession().PlayerId;
            bool isHost = CurrentMatch.HostPlayerId == playerId;

            var diceDialog = new DiceRollDialog(isHost);
            _openingRollDialog = diceDialog;

            diceDialog.Owner = Window.GetWindow(this);
            diceDialog.RollSelected += OnOpeningRollSelected;
            diceDialog.ApplyMatchPreparation(preparation);

            try
            {
                diceDialog.ShowDialog();
            }
            finally
            {
                diceDialog.RollSelected -= OnOpeningRollSelected;

                if (ReferenceEquals(_openingRollDialog, diceDialog))
                {
                    _openingRollDialog = null;
                }
            }
        }

        private async void OnOpeningRollSelected(int roundNumber)
        {
            GameController gameController = _gameController;
            DiceRollDialog diceDialog = _openingRollDialog;

            if (gameController == null || diceDialog == null || _isReconnecting)
            {
                return;
            }

            try
            {
                await gameController.RollOpeningDieAsync(roundNumber);

                if (ReferenceEquals(_openingRollDialog, diceDialog))
                {
                    diceDialog.CompleteRoll();
                }
            }
            catch (FaultException<GameMatchFault> matchException)
            {
                if (matchException.Detail?.ErrorCode == ErrorCodes.PreparationTimedOut)
                {
                    StopUnavailableMatch(ErrorCodes.PreparationTimedOut);
                }
                else
                {
                    ShowOpeningRollError(diceDialog);
                }
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException, "The opening roll could not be completed.");
                CloseOpeningRollDialog();
                await RecoverConnectionAsync(gameController);
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException, "The opening roll exceeded the time limit.");
                CloseOpeningRollDialog();
                await RecoverConnectionAsync(gameController);
            }
        }

        private void ShowOpeningRollError(DiceRollDialog diceDialog)
        {
            if (IsLoaded && ReferenceEquals(_openingRollDialog, diceDialog))
            {
                diceDialog.ShowRollError();
            }
        }

        private void CloseOpeningRollDialog()
        {
            DiceRollDialog diceDialog = _openingRollDialog;

            if (diceDialog == null)
            {
                return;
            }

            _openingRollDialog = null;

            diceDialog.RollSelected -= OnOpeningRollSelected;
            diceDialog.CloseForNavigation();
        }

        private void UpdateTurnDice(MatchState matchState)
        {
            int playerId = PlayerSessionContext.GetSession().PlayerId;

            bool isLocalTurn = matchState.Turn.CurrentPlayerId == playerId;

            CheckerColor playerColor = CheckerColor.None;

            if (matchState.Turn.CurrentPlayerId == CurrentMatch.HostPlayerId)
            {
                playerColor = CheckerColor.Blue;
            }
            else if (matchState.Turn.CurrentPlayerId == CurrentMatch.GuestPlayerId)
            {
                playerColor = CheckerColor.Pink;
            }

            turnDiceControlGame.ApplyMatchState(matchState, isLocalTurn, playerColor);
            turnDiceControlGame.IsEnabled = !_isMovingChecker && !_isReconnecting;

            textBlockTurnStatus.Visibility = Visibility.Collapsed;

            if (matchState.Phase == MatchPhase.WaitingForRoll || matchState.Phase == MatchPhase.MovingCheckers)
            {
                string turnMessage = Properties.Resources.Message_OpponentTurn;

                if (isLocalTurn)
                {
                    turnMessage = Properties.Resources.Message_YourTurn;
                }

                textBlockTurnStatus.Text = turnMessage;
                textBlockTurnStatus.Visibility = Visibility.Visible;
            }
        }

        private async void OnTurnRollSelected(object sender, EventArgs eventArgs)
        {
            GameController gameController = _gameController;

            if (!IsLoaded || !_isStateLoaded || gameController == null || _isReconnecting)
            {
                return;
            }

            turnDiceControlGame.SetRolling(true);

            try
            {
                await gameController.RollDiceAsync();
            }
            catch (FaultException<GameMatchFault>)
            {
                ShowTurnRollError(gameController);
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException, "The turn roll could not be completed.");

                await RecoverConnectionAsync(gameController);
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException, "The turn roll exceeded the time limit.");

                await RecoverConnectionAsync(gameController);
            }
            finally
            {
                if (IsLoaded && ReferenceEquals(_gameController, gameController))
                {
                    turnDiceControlGame.SetRolling(false);
                }
            }
        }

        private void ShowTurnRollError(GameController gameController)
        {
            if (!IsLoaded || !ReferenceEquals(_gameController, gameController))
            {
                return;
            }

            var dialog = new AccountDialog( Properties.Resources.Button_RollDice,
                Properties.Resources.Message_TurnRollError);

            dialog.ShowOver(Window.GetWindow(this));
        }

        private void ShowGameLoadError(GameController gameController)
        {
            if (!IsLoaded || !ReferenceEquals(_gameController, gameController))
            {
                return;
            }

            var dialog = new AccountDialog(
                Properties.Resources.Title_ConnectionError,
                Properties.Resources.Message_GameLoadError);

            dialog.ShowOver(Window.GetWindow(this));
        }

        private void OnSelectedDieChanged(object sender, EventArgs eventArgs)
        {
            _selectedSourcePointNumber = NoPointSelected;

            UpdateCheckerHighlights();
        }

        private void UpdateCheckerHighlights()
        {
            boardControlGame.HighlightCheckers(Array.Empty<int>());
            boardControlGame.HighlightDestinations(Array.Empty<int>());

            if (!CanSelectMovement())
            {
                return;
            }

            MatchState matchState = _renderedState;

            int selectedDieIndex = turnDiceControlGame.SelectedDieIndex;

            var sourcePoints = new HashSet<int>();

            foreach (CheckerMove move in matchState.Turn.AvailableMoves)
            {
                if (UsesSelectedDie(move, selectedDieIndex))
                {
                    sourcePoints.Add(move.SourcePointNumber);
                }
            }

            boardControlGame.HighlightCheckers(sourcePoints);
        }

        private static bool UsesSelectedDie(CheckerMove move, int selectedDieIndex)
        {
            bool usesSelectedDie = false;

            if (selectedDieIndex == FirstDieIndex)
            {
                usesSelectedDie = move.FirstDieUses > NoDieUses;
            }
            else if (selectedDieIndex == SecondDieIndex)
            {
                usesSelectedDie = move.SecondDieUses > NoDieUses;
            }

            return usesSelectedDie;
        }

        private bool CanSelectMovement()
        {
            bool canSelectMovement = false;

            if (_isMovementViewLoaded() && _isStateLoaded && !_isMovingChecker && !_isReconnecting &&
                _renderedState != null)
            {
                int playerId = PlayerSessionContext.GetSession().PlayerId;

                canSelectMovement = _renderedState.Phase == MatchPhase.MovingCheckers &&
                    _renderedState.Turn.CurrentPlayerId == playerId &&
                    _renderedState.Turn.AvailableMoves != null;
            }

            return canSelectMovement;
        }

        private void OnCheckerSelected(object sender, BoardPointSelection selection)
        {
            _selectedSourcePointNumber = selection.PointNumber;

            UpdateDestinationHighlights();
        }

        private void UpdateDestinationHighlights()
        {
            boardControlGame.HighlightDestinations(Array.Empty<int>());

            if (!CanSelectMovement())
            {
                return;
            }

            MatchState matchState = _renderedState;

            int selectedDieIndex = turnDiceControlGame.SelectedDieIndex;

            var destinationPoints = new HashSet<int>();

            foreach (CheckerMove move in matchState.Turn.AvailableMoves)
            {
                if (move.SourcePointNumber == _selectedSourcePointNumber && UsesSelectedDie(move, selectedDieIndex))
                {
                    destinationPoints.Add(move.DestinationPointNumber);
                }
            }

            CheckerColor playerColor = CheckerColor.Pink;

            if (matchState.Turn.CurrentPlayerId == CurrentMatch.HostPlayerId)
            {
                playerColor = CheckerColor.Blue;
            }

            boardControlGame.HighlightDestinations(destinationPoints, playerColor);
        }

        internal CheckerMove GetSelectedMove(int destinationPointNumber)
        {
            MatchState matchState = _renderedState;

            int selectedDieIndex = turnDiceControlGame.SelectedDieIndex;

            foreach (CheckerMove move in matchState.Turn.AvailableMoves)
            {
                bool sameSource = move.SourcePointNumber == _selectedSourcePointNumber;

                bool sameDestination = move.DestinationPointNumber == destinationPointNumber;

                if (sameSource && sameDestination && UsesSelectedDie(move, selectedDieIndex))
                {
                    return move;
                }
            }

            throw new ArgumentException("The selected destination has no available move.",
                nameof(destinationPointNumber));
        }

        private void ShowCheckerMoveError(GameController gameController)
        {
            if (!IsLoaded || !ReferenceEquals(_gameController, gameController))
            {
                return;
            }

            var dialog = new AccountDialog(
                Properties.Resources.TextBlock_CheckerMoveErrorTitle,
                Properties.Resources.TextBlock_CheckerMoveErrorMessage);

            dialog.ShowOver(Window.GetWindow(this));
        }

        private void SetMovingChecker(bool isMoving)
        {
            _isMovingChecker = isMoving;

            boardControlGame.IsEnabled = !isMoving && !_isReconnecting;
            turnDiceControlGame.IsEnabled = !isMoving && !_isReconnecting;

            _selectedSourcePointNumber = NoPointSelected;

            if (!isMoving && _isStateLoaded && _renderedState != null)
            {
                UpdateTurnDice(_renderedState);
            }

            UpdateCheckerHighlights();
            UpdateTurnButtons();
        }

        private async void OnDestinationSelected(object sender, BoardPointSelection selection)
        {
            GameController gameController = _gameController;

            if (gameController == null || !CanSelectMovement())
            {
                return;
            }

            try
            {
                CheckerMove selectedMove = GetSelectedMove(selection.PointNumber);
                long expectedVersion = _renderedVersion;

                SetMovingChecker(true);

                await SendCheckerMoveAsync(gameController, selectedMove, expectedVersion);
            }
            catch (ArgumentException selectionException)
            {
                ApplicationLogger.LogWarning(
                    selectionException, "The client rejected the selected checker movement.");

                ShowCheckerMoveError(gameController);
            }
            finally
            {
                if (IsLoaded && ReferenceEquals(_gameController, gameController))
                {
                    SetMovingChecker(false);
                }
            }
        }

        private async Task SendCheckerMoveAsync(GameController gameController, CheckerMove selectedMove,
            long expectedVersion)
        {
            try
            {
                await gameController.MoveCheckerAsync(selectedMove, expectedVersion);
            }
            catch (FaultException<GameMatchFault>)
            {
                ShowCheckerMoveError(gameController);
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException,
                    "The checker movement could not be completed.");

                await RecoverConnectionAsync(gameController);
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException,
                    "The checker movement exceeded the time limit.");

                await RecoverConnectionAsync(gameController);
            }
        }

        private void UpdateCaptureNotice(MatchState matchState)
        {
            if (_renderedState == null ||
                matchState.CaptureNumber <= _renderedState.CaptureNumber)
            {
                return;
            }

            ShowCaptureNotice();
        }

        private void ShowCaptureNotice()
        {
            RemoveCaptureNotice();

            var captureNotice = new CaptureNoticeControl();

            captureNotice.DisplayFinished += OnCaptureNoticeDisplayFinished;
            contentControlCaptureNotice.Content = captureNotice;

            captureNotice.ShowMessage(Properties.Resources.TextBlock_CheckerCapturedMessage);
        }

        private void RemoveCaptureNotice()
        {
            if (contentControlCaptureNotice.Content is CaptureNoticeControl captureNotice)
            {
                captureNotice.DisplayFinished -= OnCaptureNoticeDisplayFinished;
                captureNotice.StopNotice();
            }

            contentControlCaptureNotice.Content = null;
        }

        private void OnCaptureNoticeDisplayFinished(object sender, EventArgs eventArgs)
        {
            if (ReferenceEquals(contentControlCaptureNotice.Content, sender))
            {
                RemoveCaptureNotice();
            }
        }

        private void UpdateTurnButtons()
        {
            bool canInteract = CanSelectMovement();

            buttonUndoMove.IsEnabled = canInteract && _renderedState.Turn.CanUndo;

            buttonConfirmTurn.IsEnabled = canInteract && _renderedState.Turn.CanConfirm;
        }

        private async void OnUndoMoveClick(object sender, RoutedEventArgs routedEventArgs)
        {
            GameController gameController = _gameController;

            if (gameController == null || !CanSelectMovement() || !_renderedState.Turn.CanUndo)
            {
                return;
            }

            long expectedVersion = _renderedVersion;

            try
            {
                SetMovingChecker(true);

                await SendUndoMoveAsync(gameController, expectedVersion);
            }
            finally
            {
                if (IsLoaded && ReferenceEquals(_gameController, gameController))
                {
                    SetMovingChecker(false);
                }
            }
        }

        private async Task SendUndoMoveAsync(GameController gameController, long expectedVersion)
        {
            try
            {
                await gameController.UndoCheckerMoveAsync(expectedVersion);
            }
            catch (FaultException<GameMatchFault>)
            {
                ShowUndoMoveError(gameController);
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException,
                    "The checker movement undo could not be completed.");

                await RecoverConnectionAsync(gameController);
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException,
                    "The checker movement undo exceeded the time limit.");

                await RecoverConnectionAsync(gameController);
            }
        }

        private async void OnConfirmTurnClick(object sender, RoutedEventArgs routedEventArgs)
        {
            GameController gameController = _gameController;

            if (gameController == null || !CanSelectMovement() || !_renderedState.Turn.CanConfirm)
            {
                return;
            }

            long expectedVersion = _renderedVersion;

            try
            {
                SetMovingChecker(true);

                await SendConfirmTurnAsync(gameController, expectedVersion);
            }
            finally
            {
                if (IsLoaded && ReferenceEquals(_gameController, gameController))
                {
                    SetMovingChecker(false);
                }
            }
        }

        private async Task SendConfirmTurnAsync(GameController gameController, long expectedVersion)
        {
            try
            {
                await gameController.ConfirmTurnAsync(expectedVersion);
            }
            catch (FaultException<GameMatchFault>)
            {
                ShowConfirmTurnError(gameController);
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException,
                    "The turn confirmation could not be completed.");

                await RecoverConnectionAsync(gameController);
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException,
                    "The turn confirmation exceeded the time limit.");

                await RecoverConnectionAsync(gameController);
            }
        }

        private void ShowUndoMoveError(GameController gameController)
        {
            if (!IsLoaded || !ReferenceEquals(_gameController, gameController))
            {
                return;
            }

            var dialog = new AccountDialog(
                Properties.Resources.Button_UndoMove,
                Properties.Resources.Message_UndoMoveError);

            dialog.ShowOver(Window.GetWindow(this));
        }

        private void ShowConfirmTurnError(GameController gameController)
        {
            if (!IsLoaded || !ReferenceEquals(_gameController, gameController))
            {
                return;
            }

            var dialog = new AccountDialog(
                Properties.Resources.Button_Confirm,
                Properties.Resources.Message_ConfirmTurnError);

            dialog.ShowOver(Window.GetWindow(this));
        }

        private void UpdateMatchClock(MatchState matchState)
        {
            int playerId = PlayerSessionContext.GetSession().PlayerId;

            bool isHost = CurrentMatch.HostPlayerId == playerId;
            bool isLocalTurn = matchState.Turn.CurrentPlayerId == playerId;

            matchClockControlGame.ApplyClock(matchState.Clock, isHost, isLocalTurn);
        }

        private async Task ShowMatchResultAsync(MatchState matchState)
        {
            if (matchState.Phase != MatchPhase.Finished || _isResultShown)
            {
                return;
            }

            MatchResult result = matchState.Result;

            if (result == null)
            {
                ApplicationLogger.LogWarning(
                    "The client could not display the finished match because its result is missing. Match: {0}",
                    matchState.MatchId);

                return;
            }

            int playerId = PlayerSessionContext.GetSession().PlayerId;
            bool hasWon = result.WinnerPlayerId == playerId;

            if (!hasWon && result.LoserPlayerId != playerId)
            {
                ApplicationLogger.LogWarning(
                    "The client could not display the match result because it does not include the current player.");

                return;
            }

            ShowMatchResultDialog(result, hasWon);

            if (_lobbyPage != null)
            {
                ReturnToLobby();
                return;
            }

            await LeaveRecoveredLobbyWithFeedbackAsync();

            if (IsLoaded && NavigationService != null)
            {
                NavigationService.Navigate(new MainMenu());
            }
        }

        private void ShowMatchResultDialog(MatchResult result, bool hasWon)
        {
            string heading = Properties.Resources.TextBlock_MatchLostTitle;

            if (hasWon)
            {
                heading = Properties.Resources.TextBlock_MatchWonTitle;
            }

            string message = GetMatchResultMessage(result, hasWon);
            bool isRegisteredWinner = hasWon &&
                !PlayerSessionContext.GetSession().IsGuest;

            if (isRegisteredWinner && result.PointsCredited)
            {
                string pointsMessage = string.Format(
                    Properties.Resources.Message_MatchPointsCredited,
                    result.PointsAwarded);

                message = message + "\n" + pointsMessage;
            }

            var dialog = new AccountDialog(heading, message);

            _isResultShown = true;
            _connectionTimer.Stop();

            CloseOpeningRollDialog();

            dialog.ShowOver(Window.GetWindow(this));
        }

        private async Task LeaveRecoveredLobbyWithFeedbackAsync()
        {
            try
            {
                var lobbyController = new LobbyController();
                await lobbyController.LeaveRecoveredLobbyAsync(CurrentMatch.RoomId);
            }
            catch (FaultException<LobbyFault>)
            {
                // The lobby service records this rejection; navigation continues.
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException,
                    "The recovered lobby could not be closed after the match ended.");
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException,
                    "Closing the recovered lobby exceeded the time limit.");
            }
        }

        internal static string GetMatchResultMessage(MatchResult result, bool hasWon)
        {
            string message;
            MatchEndReason reason = result.Reason;

            if (reason == MatchEndReason.TimeExpired)
            {
                message = Properties.Resources.Message_MatchLostByTimeout;

                if (hasWon)
                {
                    message = Properties.Resources.Message_MatchWonByTimeout;
                }
            }
            else if (reason == MatchEndReason.AllCheckersBorneOff)
            {
                message = Properties.Resources.Message_MatchLostByCheckers;

                if (hasWon)
                {
                    message = Properties.Resources.Message_MatchWonByCheckers;
                }
            }
            else
            {
                throw new ArgumentOutOfRangeException(nameof(reason));
            }

            if (hasWon && result.IsSavePending)
            {
                message += Environment.NewLine + Properties.Resources.Message_MatchWinSavePending;
            }

            return message;
        }

        private void ReturnToLobby()
        {
            if (!IsLoaded)
            {
                return;
            }

            if (NavigationService == null)
            {
                ApplicationLogger.LogWarning("The game page has no navigation service. Match: {0}",
                    CurrentMatch.MatchId);

                return;
            }

            NavigationService.Navigate(_lobbyPage);
        }

        private async void OnConnectionTimerTick(object sender, EventArgs eventArgs)
        {
            GameController controller = _gameController;
            if (!IsLoaded || _isCheckingConnection || _isReconnecting || controller == null)
            {
                return;
            }

            _isCheckingConnection = true;
            try
            {
                await controller.CheckConnectionAsync();
            }
            catch (FaultException<GameMatchFault> exception)
            {
                StopUnavailableMatch(exception.Detail.ErrorCode);
            }
            catch (CommunicationException exception)
            {
                ApplicationLogger.LogWarning(
                    exception, "The client match connection check failed because of a communication error.");
                await RecoverConnectionAsync(controller);
            }
            catch (TimeoutException exception)
            {
                ApplicationLogger.LogWarning(
                    exception, "The client match connection check exceeded the time limit.");
                await RecoverConnectionAsync(controller);
            }
            finally
            {
                _isCheckingConnection = false;
            }
        }

        private Task RecoverConnectionAsync(GameController controller)
        {
            return RecoverConnectionAsync(
                () => IsLoaded && ReferenceEquals(_gameController, controller),
                controller.ReconnectAsync, () => RestoreReconnectedGameAsync(controller),
                ShowReconnectionProgress, AskToRetryConnection, DelayReconnectAttempt);
        }

        internal async Task RecoverConnectionAsync(Func<bool> isCurrentGame, Func<Task> reconnect,
            Func<Task> restoreGame, Action<bool> showProgress, Func<bool> askToRetry, Func<int, Task> delayAttempt)
        {
            if (_isReconnecting || !isCurrentGame())
            {
                return;
            }

            _isReconnecting = true;
            _connectionTimer.Stop();
            boardControlGame.IsEnabled = false;
            turnDiceControlGame.IsEnabled = false;
            buttonUndoMove.IsEnabled = false;
            buttonConfirmTurn.IsEnabled = false;
            CloseOpeningRollDialog();
            showProgress(true);

            while (isCurrentGame())
            {
                for (int attempt = 1; attempt <= 3; attempt++)
                {
                    try
                    {
                        await reconnect();
                        if (!isCurrentGame())
                        {
                            showProgress(false);
                            return;
                        }

                        _isReconnecting = false;
                        showProgress(false);
                        await restoreGame();
                        return;
                    }
                    catch (FaultException<GameMatchFault> exception)
                    {
                        showProgress(false);
                        StopUnavailableMatch(exception.Detail.ErrorCode);
                        return;
                    }
                    catch (CommunicationException exception)
                    {
                        ApplicationLogger.LogWarning(
                            exception,
                            "Client reconnection attempt {0} failed because of a communication error.",
                            attempt);
                    }
                    catch (TimeoutException exception)
                    {
                        ApplicationLogger.LogWarning(
                            exception, "Client reconnection attempt {0} exceeded the time limit.", attempt);
                    }

                    if (!isCurrentGame())
                    {
                        showProgress(false);
                        return;
                    }

                    if (attempt < 3)
                    {
                        await delayAttempt(attempt);
                    }
                }

                showProgress(false);
                bool retry = askToRetry();
                if (!isCurrentGame())
                {
                    return;
                }

                if (!retry)
                {
                    NavigationService?.Navigate(new MainMenu());
                    return;
                }

                showProgress(true);
            }

            showProgress(false);
        }

        private async Task RestoreReconnectedGameAsync(GameController controller)
        {
            _isStateLoaded = true;
            bool matchIsActive = controller.CurrentState.Phase != MatchPhase.Finished;
            if (matchIsActive)
            {
                _isPreparationLoaded = true;
                _isPlayerReady = true;
            }

            boardControlGame.IsEnabled = true;
            await RefreshBoardAsync();
            if (!IsLoaded || !ReferenceEquals(_gameController, controller))
            {
                return;
            }

            if (matchIsActive)
            {
                RefreshPreparation();
            }

            if (_renderedState != null)
            {
                UpdateTurnDice(_renderedState);
                UpdateTurnButtons();
            }

            if (matchIsActive)
            {
                _connectionTimer.Start();
            }
        }

        private bool AskToRetryConnection()
        {
            var retryDialog = new ConfirmationDialog(
                Properties.Resources.Title_ConnectionError, Properties.Resources.Message_ReconnectRetry);
            return retryDialog.ShowOver(Window.GetWindow(this));
        }

        private static Task DelayReconnectAttempt(int attempt)
        {
            return Task.Delay(TimeSpan.FromSeconds(attempt * 2));
        }

        private void ShowReconnectionProgress(bool visible)
        {
            if (visible)
            {
                ShowReconnectingDialog();
            }
            else
            {
                CloseReconnectingDialog();
            }
        }

        private void ShowReconnectingDialog()
        {
            if (_reconnectingDialog != null)
            {
                return;
            }

            var dialog = new AccountDialog(
                Properties.Resources.Title_ConnectionError,
                Properties.Resources.Message_Reconnecting);

            dialog.Owner = Window.GetWindow(this);
            dialog.Closed += OnReconnectingDialogClosed;
            _reconnectingDialog = dialog;
            dialog.Show();
        }

        private void OnReconnectingDialogClosed(object sender, EventArgs eventArgs)
        {
            if (ReferenceEquals(_reconnectingDialog, sender))
            {
                _reconnectingDialog = null;
            }
        }

        private void CloseReconnectingDialog()
        {
            AccountDialog dialog = _reconnectingDialog;
            _reconnectingDialog = null;
            if (dialog != null)
            {
                dialog.Closed -= OnReconnectingDialogClosed;
                dialog.Close();
            }
        }

        private void StopUnavailableMatch(string errorCode)
        {
            if (_hasHandledPreparationTimeout)
            {
                return;
            }

            _connectionTimer.Stop();
            _isReconnecting = true;
            boardControlGame.IsEnabled = false;
            turnDiceControlGame.IsEnabled = false;
            buttonUndoMove.IsEnabled = false;
            buttonConfirmTurn.IsEnabled = false;

            if (IsLoaded)
            {
                bool preparationTimedOut = errorCode == ErrorCodes.PreparationTimedOut;
                _hasHandledPreparationTimeout = preparationTimedOut;
                string title = Properties.Resources.Title_ConnectionError;
                string message = Properties.Resources.Message_MatchUnavailableAfterDisconnect;
                AlertType alertType = AlertType.Error;
                if (preparationTimedOut)
                {
                    CloseOpeningRollDialog();
                    LobbyContext.ClearLobby();
                    title = Properties.Resources.Title_PreparationTimedOut;
                    message = Properties.Resources.Message_PreparationTimedOut;
                    alertType = AlertType.Normal;
                }

                var dialog = new AlertDialog(title, message, alertType);
                dialog.Owner = Window.GetWindow(this);
                dialog.ShowDialog();

                if (errorCode == ErrorCodes.SessionExpired)
                {
                    PlayerSessionContext.ClearSession();
                    NavigationService.Navigate(new Home());
                }
                else
                {
                    NavigationService.Navigate(new MainMenu());
                }
            }
        }
    }
}
