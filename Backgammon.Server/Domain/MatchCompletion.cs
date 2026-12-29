using System;
using System.Data.Common;
using System.Data.Entity.Core;
using System.Data.Entity.Infrastructure;

using Backgammon.Server.Persistence.Repositories;
using Backgammon.Server.Services.Data.Match;
using Backgammon.Server.SupportServices.Logging;

namespace Backgammon.Server.Domain
{
    internal static class MatchCompletion
    {
        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(MatchCompletion));
        public static bool Complete(ActiveMatch activeMatch, int winnerPlayerId, MatchEndReason reason)
        {
            return Complete(activeMatch, winnerPlayerId, reason, SaveWinner);
        }

        internal static bool Complete(ActiveMatch activeMatch, int winnerPlayerId, MatchEndReason reason,
            Func<CompletedMatch, int> saveWinner)
        {
            if (activeMatch == null)
            {
                throw new ArgumentNullException(nameof(activeMatch));
            }

            bool completed = false;
            MatchState matchState = activeMatch.State;

            if (matchState.Phase == MatchPhase.Finished)
            {
                return completed;
            }

            if (matchState.Phase != MatchPhase.WaitingForRoll &&
                matchState.Phase != MatchPhase.MovingCheckers)
            {
                throw new ArgumentException("The match has no active turn to complete.");
            }

            MatchResult result = CreateResult(activeMatch.Session, winnerPlayerId, reason);

            activeMatch.Clock.Stop();
            activeMatch.StopTurnTimer();

            matchState.Result = result;
            matchState.Phase = MatchPhase.Finished;
            matchState.Turn.CanUndo = false;
            matchState.Turn.CanConfirm = false;
            matchState.Turn.AvailableMoves = Array.Empty<CheckerMove>();

            activeMatch.TurnHistory.Clear();

            if (winnerPlayerId > 0)
            {
                activeMatch.PendingCompletedMatch = CreateCompletedMatch(activeMatch, result);
                TrySavePendingResult(activeMatch, saveWinner);
            }

            completed = true;

            return completed;
        }

        private static MatchResult CreateResult(MatchSession matchSession, int winnerPlayerId, MatchEndReason reason)
        {
            if (reason != MatchEndReason.TimeExpired && reason != MatchEndReason.AllCheckersBorneOff)
            {
                throw new ArgumentOutOfRangeException(nameof(reason));
            }

            int loserPlayerId;

            if (winnerPlayerId == matchSession.HostPlayerId)
            {
                loserPlayerId = matchSession.GuestPlayerId;
            }
            else if (winnerPlayerId == matchSession.GuestPlayerId)
            {
                loserPlayerId = matchSession.HostPlayerId;
            }
            else
            {
                throw new ArgumentException("The winner does not belong to the match.", nameof(winnerPlayerId));
            }

            var result = new MatchResult
            {
                WinnerPlayerId = winnerPlayerId,
                LoserPlayerId = loserPlayerId,
                Reason = reason
            };

            return result;
        }

        private static CompletedMatch CreateCompletedMatch(ActiveMatch activeMatch, MatchResult result)
        {
            CompletedMatch completedMatch = new CompletedMatch
            {
                MatchId = Guid.Parse(activeMatch.Session.MatchId),
                WinnerProfileId = result.WinnerPlayerId,
                SharedPot = activeMatch.State.SharedPot,
                StartedAtUtc = activeMatch.StartedAtUtc,
                EndedAtUtc = DateTime.UtcNow
            };

            return completedMatch;
        }

        internal static void TrySavePendingResult(ActiveMatch activeMatch)
        {
            TrySavePendingResult(activeMatch, SaveWinner);
        }

        internal static void TrySavePendingResult(ActiveMatch activeMatch, Func<CompletedMatch, int> saveWinner)
        {
            CompletedMatch pendingResult = activeMatch.PendingCompletedMatch;

            if (pendingResult == null)
            {
                return;
            }

            try
            {
                int awardedPoints = saveWinner(pendingResult);

                activeMatch.State.Result.PointsAwarded = awardedPoints;
                activeMatch.State.Result.PointsCredited = true;
                activeMatch.PendingCompletedMatch = null;
                activeMatch.State.Version++;
            }
            catch (DbUpdateException databaseException)
            {
                ApplicationLogger.LogError(
                    databaseException, "The completed match result could not be saved. Match ID: {0}",
                    pendingResult.MatchId);
            }
            catch (EntityException databaseException)
            {
                ApplicationLogger.LogError(
                    databaseException, "The completed match result could not be saved. Match ID: {0}",
                    pendingResult.MatchId);
            }
            catch (DbException databaseException)
            {
                ApplicationLogger.LogError(
                    databaseException, "The completed match result could not be saved. Match ID: {0}",
                    pendingResult.MatchId);
            }

            activeMatch.State.Result.IsSavePending = activeMatch.PendingCompletedMatch != null;
        }

        private static int SaveWinner(CompletedMatch pendingResult)
        {
            return new MatchRepository().SaveWinner(pendingResult);
        }
    }
}
