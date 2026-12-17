using System.Windows;
using System.Windows.Controls;
using System;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Collections.Generic;

using Backgammon.Client.Controllers.Game;
using Backgammon.Client.Views.Game.Models;
using Backgammon.Client.GameReference;
using Backgammon.Client.MatchReference;
using Backgammon.Client.Views.Dialog;
using Backgammon.Client.Settings.Logging;
using Backgammon.Client.Views.Game.Controls;
using Backgammon.Client.Controllers.Session;

using GameMatchFault = Backgammon.Client.GameReference.MatchFault;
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

        private MatchState _renderedState;

        private readonly LobbyPage _lobbyPage;

        public MatchSession CurrentMatch { get; }

        public GamePage(MatchSession matchSession, LobbyPage lobbyPage)
        {
            if (matchSession == null)
            {
                throw new ArgumentNullException(nameof(matchSession));
            }

            if (lobbyPage == null)
            {
                throw new ArgumentNullException(nameof(lobbyPage));
            }

            InitializeComponent();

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
                ApplicationLogger.LogWarning("Loading the match state was rejected. Code: {0}",
                    matchException.Detail.ErrorCode);

                ShowGameLoadError(gameController);
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException,
                    "The match state could not be loaded.");

                ShowGameLoadError(gameController);
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException,
                    "Loading the match state exceeded the time limit.");

                ShowGameLoadError(gameController);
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
            RefreshBoard();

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
        }

        private async void OnPageUnloaded(object sender, RoutedEventArgs routedEventArgs)
        {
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
                ApplicationLogger.LogError(communicationException,
                    "The game connection could not close normally.");
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException,
                    "Closing the game connection exceeded the time limit.");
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
                catch (TaskCanceledException canceledException)
                {
                    ApplicationLogger.LogDebug("The preparation display update was canceled. Reason: {0}",
                        canceledException.Message);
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
            if (!Dispatcher.CheckAccess())
            {
                var refreshAction = new Action(RefreshBoard);

                try
                {
                    await Dispatcher.InvokeAsync(refreshAction);
                }
                catch (TaskCanceledException canceledException)
                {
                    ApplicationLogger.LogDebug("The board update was canceled. Reason: {0}",
                        canceledException.Message);
                }

                return;
            }

            RefreshBoard();
        }

        private void RefreshBoard()
        {
            if (!IsLoaded || !_isStateLoaded || _gameController == null)
            {
                return;
            }

            MatchState matchState = _gameController.CurrentState;

            if (matchState.Version <= _renderedVersion)
            {
                return;
            }

            BoardState boardState = BoardState.CreateFromMatchBoard(matchState.Board);

            boardControlGame.RenderBoard(boardState);

            UpdateCaptureNotice(matchState);

            _renderedState = matchState;
            _renderedVersion = matchState.Version;
            _selectedSourcePointNumber = NoPointSelected;

            UpdateTurnDice(matchState);
            UpdateMatchClock(matchState);
            UpdateCheckerHighlights();
            UpdateTurnButtons();

            textBlockSharedPot.Text = matchState.SharedPot.ToString();

            ShowMatchResult(matchState);
        }

        private void UpdateMatchAnnouncement(MatchPreparation preparation)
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
            bool isHost = CurrentMatch.PlayerHostId == playerId;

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

            if (gameController == null || diceDialog == null)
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
                ApplicationLogger.LogWarning("The opening roll was rejected. Code: {0}",
                    matchException.Detail.ErrorCode);
                ShowOpeningRollError(diceDialog);
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException, "The opening roll could not be completed.");
                ShowOpeningRollError(diceDialog);
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException, "The opening roll exceeded the time limit.");
                ShowOpeningRollError(diceDialog);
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

            if (matchState.Turn.CurrentPlayerId == CurrentMatch.PlayerHostId)
            {
                playerColor = CheckerColor.Blue;
            }
            else if (matchState.Turn.CurrentPlayerId == CurrentMatch.PlayerGuestId)
            {
                playerColor = CheckerColor.Pink;
            }

            turnDiceControlGame.ApplyMatchState(matchState, isLocalTurn, playerColor);
            turnDiceControlGame.IsEnabled = !_isMovingChecker;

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

            if (!IsLoaded || !_isStateLoaded || gameController == null)
            {
                return;
            }

            turnDiceControlGame.SetRolling(true);

            try
            {
                await gameController.RollDiceAsync();
            }
            catch (FaultException<GameMatchFault> matchException)
            {
                ApplicationLogger.LogWarning("The turn roll was rejected. Code: {0}", matchException.Detail.ErrorCode);

                ShowTurnRollError(gameController);
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException, "The turn roll could not be completed.");

                ShowTurnRollError(gameController);
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException, "The turn roll exceeded the time limit.");

                ShowTurnRollError(gameController);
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

            if (IsLoaded && _isStateLoaded && !_isMovingChecker && _renderedState != null)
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

            if (matchState.Turn.CurrentPlayerId == CurrentMatch.PlayerHostId)
            {
                playerColor = CheckerColor.Blue;
            }

            boardControlGame.HighlightDestinations(destinationPoints, playerColor);
        }

        private CheckerMove GetSelectedMove(int destinationPointNumber)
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

            boardControlGame.IsEnabled = !isMoving;
            turnDiceControlGame.IsEnabled = !isMoving;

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
                ApplicationLogger.LogWarning("The checker movement selection was invalid. Reason: {0}",
                    selectionException.Message);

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
            catch (FaultException<GameMatchFault> matchException)
            {
                ApplicationLogger.LogWarning("The checker movement was rejected. Code: {0}",
                    matchException.Detail.ErrorCode);

                ShowCheckerMoveError(gameController);
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException,
                    "The checker movement could not be completed.");

                ShowCheckerMoveError(gameController);
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException,
                    "The checker movement exceeded the time limit.");

                ShowCheckerMoveError(gameController);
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
            catch (FaultException<GameMatchFault> matchException)
            {
                ApplicationLogger.LogWarning("The checker movement undo was rejected. Code: {0}",
                    matchException.Detail.ErrorCode);

                ShowUndoMoveError(gameController);
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException,
                    "The checker movement undo could not be completed.");

                ShowUndoMoveError(gameController);
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException,
                    "The checker movement undo exceeded the time limit.");

                ShowUndoMoveError(gameController);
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
            catch (FaultException<GameMatchFault> matchException)
            {
                ApplicationLogger.LogWarning("The turn confirmation was rejected. Code: {0}",
                    matchException.Detail.ErrorCode);

                ShowConfirmTurnError(gameController);
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException,
                    "The turn confirmation could not be completed.");

                ShowConfirmTurnError(gameController);
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException,
                    "The turn confirmation exceeded the time limit.");

                ShowConfirmTurnError(gameController);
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

            bool isHost = CurrentMatch.PlayerHostId == playerId;
            bool isLocalTurn = matchState.Turn.CurrentPlayerId == playerId;

            matchClockControlGame.ApplyClock(matchState.Clock, isHost, isLocalTurn);
        }

        private void ShowMatchResult(MatchState matchState)
        {
            if (matchState.Phase != MatchPhase.Finished || _isResultShown)
            {
                return;
            }

            MatchResult result = matchState.Result;

            if (result == null)
            {
                ApplicationLogger.LogWarning("The finished match has no result. Match: {0}", matchState.MatchId);

                return;
            }

            int playerId = PlayerSessionContext.GetSession().PlayerId;
            bool hasWon = result.WinnerPlayerId == playerId;

            if (!hasWon && result.LoserPlayerId != playerId)
            {
                ApplicationLogger.LogWarning("The match result does not include player {0}.", playerId);

                return;
            }

            string heading = Properties.Resources.TextBlock_MatchLostTitle;

            if (hasWon)
            {
                heading = Properties.Resources.TextBlock_MatchWonTitle;
            }

            string message = GetMatchResultMessage(result.Reason, hasWon);

            var dialog = new AccountDialog(heading, message);

            _isResultShown = true;

            CloseOpeningRollDialog();

            dialog.ShowOver(Window.GetWindow(this));

            ReturnToLobby();
        }

        private static string GetMatchResultMessage(MatchEndReason reason, bool hasWon)
        {
            string message;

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
    }
}
