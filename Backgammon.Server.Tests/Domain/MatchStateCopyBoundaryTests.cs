using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Data.Match;

namespace Backgammon.Server.Tests.Domain
{
    [TestClass]
    public class MatchStateCopyBoundaryTests
    {
        [TestMethod]
        [DataRow(1)]
        [DataRow(2)]
        [DataRow(3)]
        [DataRow(4)]
        [DataRow(5)]
        [DataRow(6)]
        [DataRow(7)]
        [DataRow(8)]
        [DataRow(9)]
        [DataRow(10)]
        [DataRow(11)]
        [DataRow(12)]
        [DataRow(13)]
        [DataRow(14)]
        [DataRow(15)]
        [DataRow(16)]
        [DataRow(17)]
        [DataRow(18)]
        [DataRow(19)]
        [DataRow(20)]
        [DataRow(21)]
        [DataRow(22)]
        [DataRow(23)]
        [DataRow(24)]
        public void Copy_PointChanged_DoesNotChangeOriginal(int pointNumber)
        {
            var state = new MatchState();
            state.Board.Points[pointNumber - 1].Count = 1;

            MatchState copy = MatchStateFactory.Copy(state);
            copy.Board.Points[pointNumber - 1].Count = 2;

            Assert.AreEqual(1, state.Board.Points[pointNumber - 1].Count);
        }

        [TestMethod]
        [DataRow(0)]
        [DataRow(1)]
        [DataRow(2)]
        [DataRow(3)]
        [DataRow(4)]
        public void Copy_MoveChanged_DoesNotChangeOriginal(int moveIndex)
        {
            var state = new MatchState();
            state.Turn.AvailableMoves = new CheckerMove[5];
            for (int index = 0; index < state.Turn.AvailableMoves.Length; index++)
            {
                state.Turn.AvailableMoves[index] = new CheckerMove { SourcePointNumber = index + 1 };
            }

            MatchState copy = MatchStateFactory.Copy(state);
            copy.Turn.AvailableMoves[moveIndex].SourcePointNumber = 24;

            Assert.AreEqual(moveIndex + 1, state.Turn.AvailableMoves[moveIndex].SourcePointNumber);
        }

        [TestMethod]
        public void Copy_CreditedFlagChanged_DoesNotChangeOriginal()
        {
            var state = new MatchState();
            state.Result.PointsCredited = true;

            MatchState copy = MatchStateFactory.Copy(state);
            copy.Result.PointsCredited = false;

            Assert.IsTrue(state.Result.PointsCredited);
        }

        [TestMethod]
        public void Copy_AwardedPointsChanged_DoesNotChangeOriginal()
        {
            var state = new MatchState();
            state.Result.PointsAwarded = 140;

            MatchState copy = MatchStateFactory.Copy(state);
            copy.Result.PointsAwarded = 0;

            Assert.AreEqual(140, state.Result.PointsAwarded);
        }

        [TestMethod]
        public void Copy_SavePendingChanged_DoesNotChangeOriginal()
        {
            var state = new MatchState();
            state.Result.IsSavePending = true;

            MatchState copy = MatchStateFactory.Copy(state);
            copy.Result.IsSavePending = false;

            Assert.IsTrue(state.Result.IsSavePending);
        }

        [TestMethod]
        public void Copy_GuestClockChanged_DoesNotChangeOriginal()
        {
            var state = new MatchState();
            state.Clock.GuestRemainingTime = TimeSpan.FromSeconds(35);

            MatchState copy = MatchStateFactory.Copy(state);
            copy.Clock.GuestRemainingTime = TimeSpan.Zero;

            Assert.AreEqual(TimeSpan.FromSeconds(35), state.Clock.GuestRemainingTime);
        }

        [TestMethod]
        public void Copy_GraceClockChanged_DoesNotChangeOriginal()
        {
            var state = new MatchState();
            state.Clock.GraceRemainingTime = TimeSpan.FromSeconds(7);

            MatchState copy = MatchStateFactory.Copy(state);
            copy.Clock.GraceRemainingTime = TimeSpan.Zero;

            Assert.AreEqual(TimeSpan.FromSeconds(7), state.Clock.GraceRemainingTime);
        }

        [TestMethod]
        public void Copy_ResultReasonChanged_DoesNotChangeOriginal()
        {
            var state = new MatchState();
            state.Result.Reason = MatchEndReason.None;

            MatchState copy = MatchStateFactory.Copy(state);
            copy.Result.Reason = (MatchEndReason)1;

            Assert.AreEqual(MatchEndReason.None, state.Result.Reason);
        }
    }
}
