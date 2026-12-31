using NUnit.Framework;

namespace Starfall.CardBattle.Core.Tests
{
    public sealed class AntiStallBattleTests
    {
        [Test]
        public void TideGuardian_WhenLightlyInjured_ChoosesAttackInsteadOfHealing()
        {
            BattleEngine engine = SampleBattleContent.CreateEngine(out BattleCatalog catalog);
            BattleState state = engine.CreateMatch(SampleBattleContent.CreateSetup(601u));
            UtilityBattleAi ai = new UtilityBattleAi(catalog, SampleBattleContent.CreateRules());

            Assert.That(
                engine.Execute(
                    state,
                    new UseSkillCommand(PlayerId.One, state.Revision, "ember-strike")).Succeeded,
                Is.True);
            Assert.That(
                engine.Execute(
                    state,
                    new SwitchCharacterCommand(PlayerId.Two, state.Revision, 1)).Succeeded,
                Is.True);
            Assert.That(
                engine.Execute(
                    state,
                    new UseSkillCommand(PlayerId.One, state.Revision, "ember-strike")).Succeeded,
                Is.True);

            AiDecision decision = ai.ChooseAction(state, PlayerId.Two);

            Assert.That(state.PlayerTwo.ActiveCharacter.DefinitionId, Is.EqualTo(SampleBattleContent.TideHeroId));
            Assert.That(state.PlayerTwo.ActiveCharacter.Health, Is.EqualTo(9));
            Assert.That(decision, Is.Not.Null);
            Assert.That(decision.Command, Is.TypeOf<UseSkillCommand>());
            Assert.That(((UseSkillCommand)decision.Command).SkillId, Is.EqualTo("tide-splash"));
        }

        [Test]
        public void RoundLimit_EndsEqualHealthMatchAsDraw()
        {
            SampleBattleContent.CreateEngine(out BattleCatalog catalog);
            BattleRules rules = new BattleRules(maxRounds: 1);
            BattleEngine engine = new BattleEngine(catalog, rules);
            BattleState state = engine.CreateMatch(SampleBattleContent.CreateSetup(602u));

            Assert.That(
                engine.Execute(state, new EndRoundCommand(PlayerId.One, state.Revision)).Succeeded,
                Is.True);
            CommandResult result = engine.Execute(
                state,
                new EndRoundCommand(PlayerId.Two, state.Revision));

            Assert.That(result.Succeeded, Is.True);
            Assert.That(state.Phase, Is.EqualTo(BattlePhase.Ended));
            Assert.That(state.Winner, Is.Null);
            Assert.That(state.RoundNumber, Is.EqualTo(1));
            Assert.That(ContainsBattleEnded(result), Is.True);
        }

        [Test]
        public void UtilityAiVersusUtilityAi_AlwaysTerminatesWithinRoundLimit()
        {
            BattleEngine engine = SampleBattleContent.CreateEngine(out BattleCatalog catalog);
            BattleRules rules = SampleBattleContent.CreateRules();
            BattleState state = engine.CreateMatch(SampleBattleContent.CreateSetup(603u));
            UtilityBattleAi playerOneAi = new UtilityBattleAi(catalog, rules);
            UtilityBattleAi playerTwoAi = new UtilityBattleAi(catalog, rules);

            int commandCount = 0;
            const int commandSafetyLimit = 2000;
            while (state.Phase != BattlePhase.Ended && commandCount < commandSafetyLimit)
            {
                PlayerId actor = state.ForcedSwitchPlayer ?? state.ActivePlayer;
                UtilityBattleAi ai = actor == PlayerId.One ? playerOneAi : playerTwoAi;
                AiDecision decision = ai.ChooseAction(state, actor);
                Assert.That(decision, Is.Not.Null);
                CommandResult result = engine.Execute(state, decision.Command);
                Assert.That(result.Succeeded, Is.True, result.Message);
                commandCount++;
            }

            Assert.That(commandCount, Is.LessThan(commandSafetyLimit));
            Assert.That(state.Phase, Is.EqualTo(BattlePhase.Ended));
            Assert.That(state.RoundNumber, Is.LessThanOrEqualTo(rules.MaxRounds));
        }

        [Test]
        public void SimulationBatch_WithSameConfiguration_IsDeterministic()
        {
            SampleBattleContent.CreateEngine(out BattleCatalog catalog);
            BattleRules rules = SampleBattleContent.CreateRules();
            BattleSetup setup = SampleBattleContent.CreateSetup(604u);
            BattleSimulationRunner runner = new BattleSimulationRunner(catalog, rules);

            BattleSimulationBatchResult first = runner.RunBatch(
                setup.PlayerOne,
                setup.PlayerTwo,
                4,
                604u);
            BattleSimulationBatchResult second = runner.RunBatch(
                setup.PlayerOne,
                setup.PlayerTwo,
                4,
                604u);

            Assert.That(second.CompletedMatches, Is.EqualTo(first.CompletedMatches));
            Assert.That(second.PlayerOneWins, Is.EqualTo(first.PlayerOneWins));
            Assert.That(second.PlayerTwoWins, Is.EqualTo(first.PlayerTwoWins));
            Assert.That(second.Draws, Is.EqualTo(first.Draws));
            Assert.That(second.RoundLimitDecisions, Is.EqualTo(first.RoundLimitDecisions));
            Assert.That(second.StartingPlayerWins, Is.EqualTo(first.StartingPlayerWins));
            Assert.That(second.NonStartingPlayerWins, Is.EqualTo(first.NonStartingPlayerWins));
            Assert.That(second.PlayerOneStartedWins, Is.EqualTo(first.PlayerOneStartedWins));
            Assert.That(second.PlayerOneWentSecondWins, Is.EqualTo(first.PlayerOneWentSecondWins));
            Assert.That(second.AverageRounds, Is.EqualTo(first.AverageRounds));
            Assert.That(second.AverageActions, Is.EqualTo(first.AverageActions));
            Assert.That(
                second.AverageRemainingHealthDifference,
                Is.EqualTo(first.AverageRemainingHealthDifference));
            Assert.That(second.CardDamageDealt, Is.EqualTo(first.CardDamageDealt));
            Assert.That(second.SkillDamageDealt, Is.EqualTo(first.SkillDamageDealt));
            Assert.That(second.StatusDamageDealt, Is.EqualTo(first.StatusDamageDealt));
            Assert.That(second.OtherDamageDealt, Is.EqualTo(first.OtherDamageDealt));
            AssertCountsEqual(first.CardDrawCounts, second.CardDrawCounts);
            AssertCountsEqual(first.CardUseCounts, second.CardUseCounts);
            AssertRatesEqual(first.CardUseRates, second.CardUseRates);
            AssertCountsEqual(first.SkillUseCounts, second.SkillUseCounts);
        }

        [Test]
        public void SimulationBatch_AggregatesCompletedMatchesAndActionUsage()
        {
            SampleBattleContent.CreateEngine(out BattleCatalog catalog);
            BattleRules rules = SampleBattleContent.CreateRules();
            BattleSetup setup = SampleBattleContent.CreateSetup(605u);
            BattleSimulationRunner runner = new BattleSimulationRunner(catalog, rules);

            BattleSimulationBatchResult result = runner.RunBatch(
                setup.PlayerOne,
                setup.PlayerTwo,
                6,
                605u);

            Assert.That(result.MatchCount, Is.EqualTo(6));
            Assert.That(result.CompletedMatches, Is.EqualTo(6));
            Assert.That(result.IncompleteMatches, Is.Zero);
            Assert.That(result.SafetyLimitHits, Is.Zero);
            Assert.That(result.PlayerOneWins + result.PlayerTwoWins + result.Draws, Is.EqualTo(6));
            Assert.That(result.StartingPlayerWins + result.NonStartingPlayerWins + result.Draws, Is.EqualTo(6));
            Assert.That(result.PlayerOneStartedMatches, Is.EqualTo(3));
            Assert.That(result.PlayerOneWentSecondMatches, Is.EqualTo(3));
            Assert.That(
                result.StartingPlayerWinRate,
                Is.EqualTo((double)result.StartingPlayerWins / result.CompletedMatches));
            Assert.That(
                result.NonStartingPlayerWinRate,
                Is.EqualTo((double)result.NonStartingPlayerWins / result.CompletedMatches));
            Assert.That(
                result.PlayerOneStartingWinRate,
                Is.EqualTo((double)result.PlayerOneStartedWins / result.PlayerOneStartedMatches));
            Assert.That(
                result.PlayerOneSecondWinRate,
                Is.EqualTo((double)result.PlayerOneWentSecondWins / result.PlayerOneWentSecondMatches));

            int totalRemainingHealthDifference = 0;
            for (int matchIndex = 0; matchIndex < result.Matches.Count; matchIndex++)
            {
                BattleSimulationMatchResult match = result.Matches[matchIndex];
                Assert.That(
                    match.StartingPlayer,
                    Is.EqualTo(matchIndex % 2 == 0 ? PlayerId.One : PlayerId.Two));
                Assert.That(match.PlayerOneRemainingHealth, Is.GreaterThanOrEqualTo(0));
                Assert.That(match.PlayerTwoRemainingHealth, Is.GreaterThanOrEqualTo(0));
                totalRemainingHealthDifference += match.RemainingHealthDifference;
            }

            Assert.That(
                result.AverageRemainingHealthDifference,
                Is.EqualTo((double)totalRemainingHealthDifference / result.CompletedMatches));
            Assert.That(result.AverageRounds, Is.GreaterThan(0.0).And.LessThanOrEqualTo(rules.MaxRounds));
            Assert.That(result.AverageActions, Is.GreaterThan(0.0));
            Assert.That(TotalCount(result.CardDrawCounts), Is.GreaterThan(0));
            Assert.That(TotalCount(result.CardUseCounts), Is.GreaterThan(0));
            Assert.That(TotalCount(result.SkillUseCounts), Is.GreaterThan(0));
            foreach (System.Collections.Generic.KeyValuePair<string, int> pair in result.CardDrawCounts)
            {
                result.CardUseCounts.TryGetValue(pair.Key, out int uses);
                Assert.That(uses, Is.LessThanOrEqualTo(pair.Value), pair.Key);
                Assert.That(
                    result.CardUseRates[pair.Key],
                    Is.EqualTo((double)uses / pair.Value),
                    pair.Key);
            }

            Assert.That(result.TotalDamageDealt, Is.GreaterThan(0));
            Assert.That(result.OtherDamageDealt, Is.Zero);
            Assert.That(
                result.CardDamageShare + result.SkillDamageShare +
                result.StatusDamageShare + result.OtherDamageShare,
                Is.EqualTo(1.0).Within(0.0000001));
        }

        [Test]
        public void SimulationSingle_WhenSafetyLimitIsReached_StopsAndReportsIncompleteMatch()
        {
            SampleBattleContent.CreateEngine(out BattleCatalog catalog);
            BattleSetup setup = SampleBattleContent.CreateSetup(606u);
            BattleSimulationRunner runner = new BattleSimulationRunner(
                catalog,
                SampleBattleContent.CreateRules());

            BattleSimulationMatchResult result = runner.RunSingle(
                setup.PlayerOne,
                setup.PlayerTwo,
                606u,
                actionSafetyLimit: 1);

            Assert.That(result.Completed, Is.False);
            Assert.That(result.SafetyLimitReached, Is.True);
            Assert.That(result.ActionCount, Is.EqualTo(1));
            Assert.That(result.FailureReason, Does.Contain("safety limit"));
        }

        [Test]
        public void ConfigurationStore_RoundTripsDifficultyAndThirtyCardDeck()
        {
            string key = "Starfall.CardBattle.Tests." + System.Guid.NewGuid().ToString("N");
            Starfall.CardBattle.Unity.PrototypeConfigurationStore store =
                new Starfall.CardBattle.Unity.PrototypeConfigurationStore(key);
            System.Collections.Generic.Dictionary<string, int> deck =
                new System.Collections.Generic.Dictionary<string, int>
                {
                    { "spark-card", 18 },
                    { "field-ration-card", 12 }
                };

            try
            {
                store.Save(2, deck);

                bool loaded = store.TryLoad(
                    new[] { "spark-card", "field-ration-card" },
                    30,
                    0,
                    2,
                    out Starfall.CardBattle.Unity.PrototypeConfiguration configuration);

                Assert.That(loaded, Is.True);
                Assert.That(configuration, Is.Not.Null);
                Assert.That(configuration.Difficulty, Is.EqualTo(2));
                Assert.That(configuration.DeckCounts["spark-card"], Is.EqualTo(18));
                Assert.That(configuration.DeckCounts["field-ration-card"], Is.EqualTo(12));
            }
            finally
            {
                store.Delete();
            }
        }

        [Test]
        public void ConfigurationStore_InvalidJsonVersionCardOrDeckSize_IsRejected()
        {
            string key = "Starfall.CardBattle.Tests." + System.Guid.NewGuid().ToString("N");
            Starfall.CardBattle.Unity.PrototypeConfigurationStore store =
                new Starfall.CardBattle.Unity.PrototypeConfigurationStore(key);
            string[] invalidPayloads =
            {
                "{}",
                "{\"version\":99,\"difficulty\":1,\"deck\":[{\"cardId\":\"spark-card\",\"count\":30}]}",
                "{\"version\":1,\"difficulty\":1,\"deck\":[{\"cardId\":\"unknown-card\",\"count\":30}]}",
                "{\"version\":1,\"difficulty\":1,\"deck\":[{\"cardId\":\"spark-card\",\"count\":29}]}",
                "{\"version\":1,\"difficulty\":9,\"deck\":[{\"cardId\":\"spark-card\",\"count\":30}]}"
            };

            try
            {
                foreach (string payload in invalidPayloads)
                {
                    UnityEngine.PlayerPrefs.SetString(key, payload);
                    Assert.That(
                        store.TryLoad(
                            new[] { "spark-card" },
                            30,
                            0,
                            2,
                            out Starfall.CardBattle.Unity.PrototypeConfiguration configuration),
                        Is.False,
                        payload);
                    Assert.That(configuration, Is.Null, payload);
                }
            }
            finally
            {
                store.Delete();
            }
        }

        private static void AssertCountsEqual(
            System.Collections.Generic.IReadOnlyDictionary<string, int> expected,
            System.Collections.Generic.IReadOnlyDictionary<string, int> actual)
        {
            Assert.That(actual.Count, Is.EqualTo(expected.Count));
            foreach (System.Collections.Generic.KeyValuePair<string, int> pair in expected)
            {
                Assert.That(actual.ContainsKey(pair.Key), Is.True, pair.Key);
                Assert.That(actual[pair.Key], Is.EqualTo(pair.Value), pair.Key);
            }
        }

        private static void AssertRatesEqual(
            System.Collections.Generic.IReadOnlyDictionary<string, double> expected,
            System.Collections.Generic.IReadOnlyDictionary<string, double> actual)
        {
            Assert.That(actual.Count, Is.EqualTo(expected.Count));
            foreach (System.Collections.Generic.KeyValuePair<string, double> pair in expected)
            {
                Assert.That(actual.ContainsKey(pair.Key), Is.True, pair.Key);
                Assert.That(actual[pair.Key], Is.EqualTo(pair.Value), pair.Key);
            }
        }

        private static int TotalCount(System.Collections.Generic.IReadOnlyDictionary<string, int> counts)
        {
            int total = 0;
            foreach (System.Collections.Generic.KeyValuePair<string, int> pair in counts)
            {
                total += pair.Value;
            }

            return total;
        }

        private static bool ContainsBattleEnded(CommandResult result)
        {
            foreach (BattleEvent battleEvent in result.Events)
            {
                if (battleEvent.Type == BattleEventType.BattleEnded)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
