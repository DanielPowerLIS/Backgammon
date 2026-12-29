using System;
using System.Threading;

using Backgammon.Server.Services.Contracts;
using Backgammon.Server.Services.Data.Match;
using Backgammon.Server.SupportServices;

namespace Backgammon.Server.Domain
{
    internal class ActiveMatch
    {
        public MatchSession Session { get; }

        public MatchState State { get; }

        public DateTime StartedAtUtc { get; set; }

        public CompletedMatch PendingCompletedMatch { get; set; }

        public MatchPreparation Preparation { get; }

        public Entrance Queue { get; }

        public bool HostReady { get; set; }

        public bool GuestReady { get; set; }

        public IGameCallback HostCallback { get; set; }

        public IGameCallback GuestCallback { get; set; }

        public Timer CountdownTimer { get; set; }

        public DateTime PreparationDeadlineUtc { get; set; }

        public Timer PreparationTimer { get; set; }

        public Timer TurnTimer { get; set; }

        public MatchTurnHistory TurnHistory { get; }

        public MatchClock Clock { get; }

        public ActiveMatch(MatchSession matchSession)
            : this(matchSession, state => new MatchClock(state))
        {
        }

        internal ActiveMatch(MatchSession matchSession, Func<MatchClockState, MatchClock> createClock)
        {
            if (matchSession == null)
            {
                throw new ArgumentNullException(nameof(matchSession));
            }

            Session = matchSession;
            State = MatchStateFactory.CreateInitial(matchSession);
            Preparation = MatchPreparationFactory.CreateInitial(matchSession);
            TurnHistory = new MatchTurnHistory();
            StartedAtUtc = DateTime.UtcNow;
            Clock = createClock(State.Clock);
            Queue = new Entrance();
        }

        public void StopCountdown()
        {
            Timer countdownTimer;

            lock (Queue)
            {
                countdownTimer = CountdownTimer;
                CountdownTimer = null;
            }

            if (countdownTimer != null)
            {
                countdownTimer.Dispose();
            }
        }

        public void StopPreparationTimer()
        {
            Timer preparationTimer;

            lock (Queue)
            {
                preparationTimer = PreparationTimer;
                PreparationTimer = null;
            }

            if (preparationTimer != null)
            {
                preparationTimer.Dispose();
            }
        }

        public void StopTurnTimer()
        {
            Timer turnTimer;

            lock (Queue)
            {
                turnTimer = TurnTimer;
                TurnTimer = null;
            }

            if (turnTimer != null)
            {
                turnTimer.Dispose();
            }
        }
    }
}
