using System;
using System.Collections.Generic;

namespace Starfall.CardBattle.Core
{
    public sealed class BattleSimulationMatchResult
    {
        internal BattleSimulationMatchResult(
            bool completed,
            bool safetyLimitReached,
            PlayerId startingPlayer,
            PlayerId? winner,
            int roundsPlayed,
            int actionCount,
            int playerOneRemainingHealth,
            int playerTwoRemainingHealth,
            bool reachedRoundLimit,
            string failureReason,
            IDictionary<string, int> cardDrawCounts,
            IDictionary<string, int> cardUseCounts,
            IDictionary<string, int> skillUseCounts,
            int cardDamageDealt,
            int skillDamageDealt,
            int statusDamageDealt,
            int otherDamageDealt)
        {
            Completed = completed;
            SafetyLimitReached = safetyLimitReached;
            StartingPlayer = startingPlayer;
            Winner = winner;
            RoundsPlayed = roundsPlayed;
            ActionCount = actionCount;
            PlayerOneRemainingHealth = playerOneRemainingHealth;
            PlayerTwoRemainingHealth = playerTwoRemainingHealth;
            ReachedRoundLimit = reachedRoundLimit;
            FailureReason = failureReason ?? string.Empty;
            CardDrawCounts = new Dictionary<string, int>(cardDrawCounts, StringComparer.Ordinal);
            CardUseCounts = new Dictionary<string, int>(cardUseCounts, StringComparer.Ordinal);
            SkillUseCounts = new Dictionary<string, int>(skillUseCounts, StringComparer.Ordinal);
            CardDamageDealt = cardDamageDealt;
            SkillDamageDealt = skillDamageDealt;
            StatusDamageDealt = statusDamageDealt;
            OtherDamageDealt = otherDamageDealt;
        }

        public bool Completed { get; }
        public bool SafetyLimitReached { get; }
        public PlayerId StartingPlayer { get; }
        public PlayerId? Winner { get; }
        public int RoundsPlayed { get; }
        public int ActionCount { get; }
        public int PlayerOneRemainingHealth { get; }
        public int PlayerTwoRemainingHealth { get; }
        public int RemainingHealthDifference => PlayerOneRemainingHealth - PlayerTwoRemainingHealth;
        public bool ReachedRoundLimit { get; }
        public string FailureReason { get; }
        public IReadOnlyDictionary<string, int> CardDrawCounts { get; }
        public IReadOnlyDictionary<string, int> CardUseCounts { get; }
        public IReadOnlyDictionary<string, int> SkillUseCounts { get; }
        public int CardDamageDealt { get; }
        public int SkillDamageDealt { get; }
        public int StatusDamageDealt { get; }
        public int OtherDamageDealt { get; }
        public int TotalDamageDealt => CardDamageDealt + SkillDamageDealt + StatusDamageDealt + OtherDamageDealt;
    }

    public sealed class BattleSimulationBatchResult
    {
        internal BattleSimulationBatchResult(IList<BattleSimulationMatchResult> matches)
        {
            Matches = new List<BattleSimulationMatchResult>(matches);
            Dictionary<string, int> cardDrawCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            Dictionary<string, int> cardUseCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            Dictionary<string, int> skillUseCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            int totalRounds = 0;
            int totalActions = 0;
            int totalRemainingHealthDifference = 0;

            foreach (BattleSimulationMatchResult match in Matches)
            {
                totalRounds += match.RoundsPlayed;
                totalActions += match.ActionCount;
                MergeCounts(cardDrawCounts, match.CardDrawCounts);
                MergeCounts(cardUseCounts, match.CardUseCounts);
                MergeCounts(skillUseCounts, match.SkillUseCounts);
                CardDamageDealt += match.CardDamageDealt;
                SkillDamageDealt += match.SkillDamageDealt;
                StatusDamageDealt += match.StatusDamageDealt;
                OtherDamageDealt += match.OtherDamageDealt;

                if (!match.Completed)
                {
                    IncompleteMatches++;
                    if (match.SafetyLimitReached)
                    {
                        SafetyLimitHits++;
                    }

                    continue;
                }

                CompletedMatches++;
                totalRemainingHealthDifference += match.RemainingHealthDifference;
                if (match.StartingPlayer == PlayerId.One)
                {
                    PlayerOneStartedMatches++;
                }
                else
                {
                    PlayerOneWentSecondMatches++;
                }

                if (match.Winner == PlayerId.One)
                {
                    PlayerOneWins++;
                    if (match.StartingPlayer == PlayerId.One)
                    {
                        PlayerOneStartedWins++;
                    }
                    else
                    {
                        PlayerOneWentSecondWins++;
                    }
                }
                else if (match.Winner == PlayerId.Two)
                {
                    PlayerTwoWins++;
                }
                else
                {
                    Draws++;
                }

                if (match.Winner.HasValue)
                {
                    if (match.Winner.Value == match.StartingPlayer)
                    {
                        StartingPlayerWins++;
                    }
                    else
                    {
                        NonStartingPlayerWins++;
                    }
                }

                if (match.ReachedRoundLimit)
                {
                    RoundLimitDecisions++;
                }
            }

            AverageRounds = Matches.Count == 0 ? 0.0 : (double)totalRounds / Matches.Count;
            AverageActions = Matches.Count == 0 ? 0.0 : (double)totalActions / Matches.Count;
            AverageRemainingHealthDifference = CompletedMatches == 0
                ? 0.0
                : (double)totalRemainingHealthDifference / CompletedMatches;
            StartingPlayerWinRate = CalculateRate(StartingPlayerWins, CompletedMatches);
            NonStartingPlayerWinRate = CalculateRate(NonStartingPlayerWins, CompletedMatches);
            PlayerOneStartingWinRate = CalculateRate(PlayerOneStartedWins, PlayerOneStartedMatches);
            PlayerOneSecondWinRate = CalculateRate(PlayerOneWentSecondWins, PlayerOneWentSecondMatches);
            CardDrawCounts = cardDrawCounts;
            CardUseCounts = cardUseCounts;
            CardUseRates = CalculateUseRates(cardDrawCounts, cardUseCounts);
            SkillUseCounts = skillUseCounts;
            CardDamageShare = CalculateRate(CardDamageDealt, TotalDamageDealt);
            SkillDamageShare = CalculateRate(SkillDamageDealt, TotalDamageDealt);
            StatusDamageShare = CalculateRate(StatusDamageDealt, TotalDamageDealt);
            OtherDamageShare = CalculateRate(OtherDamageDealt, TotalDamageDealt);
        }

        public IReadOnlyList<BattleSimulationMatchResult> Matches { get; }
        public int MatchCount => Matches.Count;
        public int CompletedMatches { get; private set; }
        public int IncompleteMatches { get; private set; }
        public int PlayerOneWins { get; private set; }
        public int PlayerTwoWins { get; private set; }
        public int Draws { get; private set; }
        public int StartingPlayerWins { get; private set; }
        public int NonStartingPlayerWins { get; private set; }
        public int PlayerOneStartedMatches { get; private set; }
        public int PlayerOneStartedWins { get; private set; }
        public int PlayerOneWentSecondMatches { get; private set; }
        public int PlayerOneWentSecondWins { get; private set; }
        public int RoundLimitDecisions { get; private set; }
        public int SafetyLimitHits { get; private set; }
        public double AverageRounds { get; }
        public double AverageActions { get; }
        public double AverageRemainingHealthDifference { get; }
        public double StartingPlayerWinRate { get; }
        public double NonStartingPlayerWinRate { get; }
        public double PlayerOneStartingWinRate { get; }
        public double PlayerOneSecondWinRate { get; }
        public IReadOnlyDictionary<string, int> CardDrawCounts { get; }
        public IReadOnlyDictionary<string, int> CardUseCounts { get; }
        public IReadOnlyDictionary<string, double> CardUseRates { get; }
        public IReadOnlyDictionary<string, int> SkillUseCounts { get; }
        public int CardDamageDealt { get; private set; }
        public int SkillDamageDealt { get; private set; }
        public int StatusDamageDealt { get; private set; }
        public int OtherDamageDealt { get; private set; }
        public int TotalDamageDealt => CardDamageDealt + SkillDamageDealt + StatusDamageDealt + OtherDamageDealt;
        public double CardDamageShare { get; }
        public double SkillDamageShare { get; }
        public double StatusDamageShare { get; }
        public double OtherDamageShare { get; }

        private static double CalculateRate(int wins, int matches)
        {
            return matches == 0 ? 0.0 : (double)wins / matches;
        }

        private static IReadOnlyDictionary<string, double> CalculateUseRates(
            IReadOnlyDictionary<string, int> drawCounts,
            IReadOnlyDictionary<string, int> useCounts)
        {
            Dictionary<string, double> rates = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, int> pair in drawCounts)
            {
                useCounts.TryGetValue(pair.Key, out int uses);
                rates[pair.Key] = CalculateRate(uses, pair.Value);
            }

            foreach (string cardId in useCounts.Keys)
            {
                if (!rates.ContainsKey(cardId))
                {
                    rates[cardId] = 0.0;
                }
            }

            return rates;
        }

        private static void MergeCounts(
            IDictionary<string, int> destination,
            IReadOnlyDictionary<string, int> source)
        {
            foreach (KeyValuePair<string, int> pair in source)
            {
                destination.TryGetValue(pair.Key, out int existing);
                destination[pair.Key] = existing + pair.Value;
            }
        }
    }

    public sealed class BattleSimulationRunner
    {
        public const int DefaultActionSafetyLimit = 2000;
        private const uint SeedStep = 0x9E3779B9u;
        private const uint NonZeroSeedFallback = 0xA341316Cu;

        private readonly BattleCatalog _catalog;
        private readonly BattleRules _rules;

        public BattleSimulationRunner(BattleCatalog catalog, BattleRules rules)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
        }

        public BattleSimulationMatchResult RunSingle(
            PlayerLoadout playerOne,
            PlayerLoadout playerTwo,
            uint randomSeed,
            PlayerId startingPlayer = PlayerId.One,
            int actionSafetyLimit = DefaultActionSafetyLimit,
            UtilityWeights playerOneWeights = null,
            UtilityWeights playerTwoWeights = null)
        {
            if (playerOne == null)
            {
                throw new ArgumentNullException(nameof(playerOne));
            }

            if (playerTwo == null)
            {
                throw new ArgumentNullException(nameof(playerTwo));
            }

            if (actionSafetyLimit <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(actionSafetyLimit));
            }

            BattleEngine engine = new BattleEngine(_catalog, _rules);
            BattleState state = engine.CreateMatch(
                new BattleSetup(playerOne, playerTwo, randomSeed, startingPlayer));
            UtilityBattleAi playerOneAi = new UtilityBattleAi(_catalog, _rules, playerOneWeights);
            UtilityBattleAi playerTwoAi = new UtilityBattleAi(_catalog, _rules, playerTwoWeights);
            Dictionary<string, int> cardDrawCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            Dictionary<string, int> cardUseCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            Dictionary<string, int> skillUseCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            CountCards(state.PlayerOne.Hand, cardDrawCounts);
            CountCards(state.PlayerTwo.Hand, cardDrawCounts);
            bool reachedRoundLimit = false;
            string failureReason = string.Empty;
            int actionCount = 0;
            int cardDamageDealt = 0;
            int skillDamageDealt = 0;
            int statusDamageDealt = 0;
            int otherDamageDealt = 0;

            while (state.Phase != BattlePhase.Ended && actionCount < actionSafetyLimit)
            {
                PlayerId actor = state.ForcedSwitchPlayer ?? state.ActivePlayer;
                UtilityBattleAi ai = actor == PlayerId.One ? playerOneAi : playerTwoAi;
                AiDecision decision = ai.ChooseAction(state, actor);
                if (decision == null)
                {
                    failureReason = $"No legal action was available for player {actor}.";
                    break;
                }

                CommandResult result = engine.Execute(state, decision.Command);
                if (!result.Succeeded)
                {
                    failureReason = result.Message;
                    break;
                }

                actionCount++;
                CountEvents(
                    result.Events,
                    cardDrawCounts,
                    cardUseCounts,
                    skillUseCounts,
                    ref cardDamageDealt,
                    ref skillDamageDealt,
                    ref statusDamageDealt,
                    ref otherDamageDealt,
                    ref reachedRoundLimit);
            }

            bool completed = state.Phase == BattlePhase.Ended;
            bool safetyLimitReached = !completed && actionCount >= actionSafetyLimit;
            if (safetyLimitReached)
            {
                failureReason = $"Action safety limit of {actionSafetyLimit} was reached.";
            }

            return new BattleSimulationMatchResult(
                completed,
                safetyLimitReached,
                startingPlayer,
                state.Winner,
                state.RoundNumber,
                actionCount,
                TotalRemainingHealth(state.PlayerOne),
                TotalRemainingHealth(state.PlayerTwo),
                reachedRoundLimit,
                failureReason,
                cardDrawCounts,
                cardUseCounts,
                skillUseCounts,
                cardDamageDealt,
                skillDamageDealt,
                statusDamageDealt,
                otherDamageDealt);
        }

        public BattleSimulationBatchResult RunBatch(
            PlayerLoadout playerOne,
            PlayerLoadout playerTwo,
            int matchCount,
            uint firstSeed,
            int actionSafetyLimit = DefaultActionSafetyLimit,
            UtilityWeights playerOneWeights = null,
            UtilityWeights playerTwoWeights = null,
            bool alternateStartingPlayer = true)
        {
            if (matchCount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(matchCount));
            }

            List<BattleSimulationMatchResult> matches = new List<BattleSimulationMatchResult>(matchCount);
            for (int matchIndex = 0; matchIndex < matchCount; matchIndex++)
            {
                uint seed = unchecked(firstSeed + (uint)matchIndex * SeedStep);
                if (seed == 0)
                {
                    seed = NonZeroSeedFallback;
                }

                PlayerId startingPlayer = alternateStartingPlayer && matchIndex % 2 == 1
                    ? PlayerId.Two
                    : PlayerId.One;
                matches.Add(RunSingle(
                    playerOne,
                    playerTwo,
                    seed,
                    startingPlayer,
                    actionSafetyLimit,
                    playerOneWeights,
                    playerTwoWeights));
            }

            return new BattleSimulationBatchResult(matches);
        }

        private static void CountEvents(
            IReadOnlyList<BattleEvent> events,
            IDictionary<string, int> cardDrawCounts,
            IDictionary<string, int> cardUseCounts,
            IDictionary<string, int> skillUseCounts,
            ref int cardDamageDealt,
            ref int skillDamageDealt,
            ref int statusDamageDealt,
            ref int otherDamageDealt,
            ref bool reachedRoundLimit)
        {
            foreach (BattleEvent battleEvent in events)
            {
                if (battleEvent.Type == BattleEventType.CardPlayed)
                {
                    Increment(cardUseCounts, battleEvent.DefinitionId);
                }
                else if (battleEvent.Type == BattleEventType.SkillUsed)
                {
                    Increment(skillUseCounts, battleEvent.DefinitionId);
                }
                else if (battleEvent.Type == BattleEventType.CardsDrawn)
                {
                    foreach (string cardId in battleEvent.DrawnCardDefinitionIds)
                    {
                        Increment(cardDrawCounts, cardId);
                    }
                }
                else if (battleEvent.Type == BattleEventType.DamageDealt)
                {
                    switch (battleEvent.SourceKind)
                    {
                        case BattleEventSourceKind.Card:
                            cardDamageDealt += battleEvent.Amount;
                            break;
                        case BattleEventSourceKind.Skill:
                            skillDamageDealt += battleEvent.Amount;
                            break;
                        case BattleEventSourceKind.Status:
                            statusDamageDealt += battleEvent.Amount;
                            break;
                        default:
                            otherDamageDealt += battleEvent.Amount;
                            break;
                    }
                }
                else if (battleEvent.Type == BattleEventType.BattleEnded &&
                         battleEvent.DefinitionId == "round-limit")
                {
                    reachedRoundLimit = true;
                }
            }
        }

        private static void CountCards(
            IReadOnlyList<CardInstance> cards,
            IDictionary<string, int> cardDrawCounts)
        {
            foreach (CardInstance card in cards)
            {
                Increment(cardDrawCounts, card.DefinitionId);
            }
        }

        private static int TotalRemainingHealth(PlayerState player)
        {
            int total = 0;
            foreach (CharacterState character in player.Characters)
            {
                total += character.Health;
            }

            return total;
        }

        private static void Increment(IDictionary<string, int> counts, string definitionId)
        {
            counts.TryGetValue(definitionId, out int existing);
            counts[definitionId] = existing + 1;
        }
    }
}
