using System;
using System.Data.Common;
using System.Data.Entity.Core;
using System.Data.Entity.Infrastructure;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Data.Match;

namespace Backgammon.Server.Tests.Domain
{
    [TestClass]
    public sealed class MatchResultPersistenceTests
    {
        private const int Host = 800;
        private const int Guest = 801;
        private const int Pot = 70;
        private const int Points = 85;

        public enum StoreFailure { Entity, Update, Database }

        [TestMethod]
        [DataRow(true, MatchEndReason.TimeExpired)]
        [DataRow(false, MatchEndReason.TimeExpired)]
        [DataRow(true, MatchEndReason.AllCheckersBorneOff)]
        [DataRow(false, MatchEndReason.AllCheckersBorneOff)]
        public void Complete_WithRegisteredWinner_SavesMatchAndCreditsThatPlayer(bool hostWon, MatchEndReason reason)
        {
            ActiveMatch match = NewMatch();
            var store = new ResultStore();
            long version = match.State.Version;
            int winner = hostWon ? Host : Guest;
            int loser = hostWon ? Guest : Host;

            bool completed = MatchCompletion.Complete(match, winner, reason, store.Save);

            MatchResult result = match.State.Result;
            Assert.AreEqual((true, winner, loser, reason, version + 1, true, Points, Guid.Parse(match.Session.MatchId), winner,
                    Pot, match.StartedAtUtc, 1),
                (completed, result.WinnerPlayerId, result.LoserPlayerId, result.Reason, match.State.Version,
                    result.PointsCredited, result.PointsAwarded, store.Saved.MatchId, store.Saved.WinnerProfileId,
                    store.Saved.SharedPot, store.Saved.StartedAtUtc, store.Attempts));
        }

        [TestMethod]
        [DataRow(StoreFailure.Entity)]
        [DataRow(StoreFailure.Update)]
        [DataRow(StoreFailure.Database)]
        public void Complete_WhenSavingFails_KeepsFinishedResultPendingWithoutCreditingPoints(StoreFailure failure)
        {
            ActiveMatch match = NewMatch();
            var store = new ResultStore { Error = ErrorFor(failure) };
            long version = match.State.Version;

            MatchCompletion.Complete(match, Host, MatchEndReason.TimeExpired, store.Save);

            MatchResult result = match.State.Result;
            Assert.AreEqual((MatchPhase.Finished, Host, false, 0, true, store.Saved, version),
                (match.State.Phase, result.WinnerPlayerId, result.PointsCredited, result.PointsAwarded,
                    result.IsSavePending, match.PendingCompletedMatch, match.State.Version));
        }

        [TestMethod]
        [DataRow(StoreFailure.Entity)]
        [DataRow(StoreFailure.Update)]
        [DataRow(StoreFailure.Database)]
        public void Retry_WhenStorageRecovers_UsesSameResultAndPublishesCreditedVersion(StoreFailure failure)
        {
            ActiveMatch match = NewMatch();
            var store = new ResultStore { Error = ErrorFor(failure) };
            MatchCompletion.Complete(match, Guest, MatchEndReason.AllCheckersBorneOff, store.Save);
            CompletedMatch pending = match.PendingCompletedMatch;
            long version = match.State.Version;
            store.Error = null;

            MatchCompletion.TrySavePendingResult(match, store.Save);

            Assert.AreEqual((2, pending, (CompletedMatch)null, false, true, Points, version + 1),
                (store.Attempts, store.Saved, match.PendingCompletedMatch, match.State.Result.IsSavePending,
                    match.State.Result.PointsCredited, match.State.Result.PointsAwarded, match.State.Version));
        }

        [TestMethod]
        [DataRow(StoreFailure.Entity)]
        [DataRow(StoreFailure.Update)]
        [DataRow(StoreFailure.Database)]
        public void Retry_WhenStorageStillFails_PreservesOriginalResultAndVersion(StoreFailure failure)
        {
            ActiveMatch match = NewMatch();
            var store = new ResultStore { Error = ErrorFor(failure) };
            MatchCompletion.Complete(match, Host, MatchEndReason.AllCheckersBorneOff, store.Save);
            CompletedMatch pending = match.PendingCompletedMatch;
            long version = match.State.Version;

            MatchCompletion.TrySavePendingResult(match, store.Save);

            Assert.AreEqual((2, pending, pending, true, false, version),
                (store.Attempts, store.Saved, match.PendingCompletedMatch, match.State.Result.IsSavePending,
                    match.State.Result.PointsCredited, match.State.Version));
        }

        [TestMethod]
        [DataRow(StoreFailure.Entity)]
        [DataRow(StoreFailure.Update)]
        [DataRow(StoreFailure.Database)]
        public void Complete_AlreadyFinishedWithPendingResult_DoesNotReplaceWinnerOrSaveAgain(StoreFailure failure)
        {
            ActiveMatch match = NewMatch();
            var store = new ResultStore { Error = ErrorFor(failure) };
            MatchCompletion.Complete(match, Host, MatchEndReason.TimeExpired, store.Save);
            CompletedMatch original = match.PendingCompletedMatch;

            bool completed = MatchCompletion.Complete(match, Guest, MatchEndReason.AllCheckersBorneOff, store.Save);

            Assert.AreEqual((false, 1, Host, MatchEndReason.TimeExpired, original),
                (completed, store.Attempts, match.State.Result.WinnerPlayerId, match.State.Result.Reason, match.PendingCompletedMatch));
        }

        [TestMethod]
        public void Retry_MatchHasNoResultToSave_DoesNotAccessRepository()
        {
            ActiveMatch match = NewMatch();
            var store = new ResultStore();

            MatchCompletion.TrySavePendingResult(match, store.Save);

            Assert.AreEqual((0, MatchPhase.MovingCheckers), (store.Attempts, match.State.Phase));
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void Complete_WithGuestWinner_DoesNotPersistStatisticsForRegisteredOpponent(bool guestIsHost)
        {
            const int visitor = -5;
            ActiveMatch match = guestIsHost ? NewMatch(visitor, Guest) : NewMatch(Host, visitor);
            var store = new ResultStore();

            MatchCompletion.Complete(match, visitor, MatchEndReason.AllCheckersBorneOff, store.Save);

            Assert.AreEqual((0, visitor, false, false, (CompletedMatch)null),
                (store.Attempts, match.State.Result.WinnerPlayerId, match.State.Result.PointsCredited,
                    match.State.Result.IsSavePending, match.PendingCompletedMatch));
        }

        [TestMethod]
        public void Retry_AfterSuccessfulSave_DoesNotCreditPointsTwice()
        {
            ActiveMatch match = NewMatch();
            var store = new ResultStore();
            MatchCompletion.Complete(match, Host, MatchEndReason.TimeExpired, store.Save);
            long version = match.State.Version;

            MatchCompletion.TrySavePendingResult(match, store.Save);

            Assert.AreEqual((1, Points, version), (store.Attempts, match.State.Result.PointsAwarded, match.State.Version));
        }

        private static ActiveMatch NewMatch(int host = Host, int guest = Guest)
        {
            var session = new MatchSession
            {
                MatchId = Guid.NewGuid().ToString(), RoomId = "ABC123", HostPlayerId = host, GuestPlayerId = guest
            };
            var match = new ActiveMatch(session);
            match.State.Phase = MatchPhase.MovingCheckers;
            match.State.SharedPot = Pot;
            return match;
        }

        private static Exception ErrorFor(StoreFailure failure)
        {
            switch (failure)
            {
                case StoreFailure.Entity: return new EntityException();
                case StoreFailure.Update: return new DbUpdateException();
                case StoreFailure.Database: return new UnavailableStoreException();
                default: throw new ArgumentOutOfRangeException(nameof(failure));
            }
        }

        private sealed class ResultStore
        {
            public Exception Error { get; set; }
            public CompletedMatch Saved { get; private set; }
            public int Attempts { get; private set; }

            public int Save(CompletedMatch result)
            {
                Attempts++;
                Saved = result;
                if (Error != null)
                {
                    throw Error;
                }
                return Points;
            }
        }

        private sealed class UnavailableStoreException : DbException { }
    }
}
