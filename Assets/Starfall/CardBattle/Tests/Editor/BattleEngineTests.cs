using System.Collections.Generic;
using NUnit.Framework;

namespace Starfall.CardBattle.Core.Tests
{
    public sealed class BattleEngineTests
    {
        [Test]
        public void CreateMatch_WithSameSeed_ProducesSameOpeningState()
        {
            BattleEngine engine = CreateEngine(out BattleCatalog catalog);
            BattleSetup setup = CreateSetup("strike-card", 12345u);

            BattleState first = engine.CreateMatch(setup);
            BattleState second = new BattleEngine(catalog, new BattleRules()).CreateMatch(setup);

            Assert.That(GetCardIds(first.PlayerOne.Hand), Is.EqualTo(GetCardIds(second.PlayerOne.Hand)));
            Assert.That(GetCardIds(first.PlayerOne.DrawPile), Is.EqualTo(GetCardIds(second.PlayerOne.DrawPile)));
            Assert.That(first.RandomState, Is.EqualTo(second.RandomState));
        }

        [Test]
        public void UseSkill_ConsumesResourcesDealsDamageAndPassesTurn()
        {
            BattleEngine engine = CreateEngine(out _);
            BattleState state = engine.CreateMatch(CreateSetup("strike-card", 7u));

            CommandResult result = engine.Execute(state, new UseSkillCommand(PlayerId.One, 0, "basic"));

            Assert.That(result.Succeeded, Is.True);
            Assert.That(state.PlayerOne.Resources, Is.EqualTo(6));
            Assert.That(state.PlayerTwo.ActiveCharacter.Health, Is.EqualTo(7));
            Assert.That(state.ActivePlayer, Is.EqualTo(PlayerId.Two));
            Assert.That(state.Revision, Is.EqualTo(1));
        }

        [Test]
        public void SuccessfulCommand_ReturnsStructuredBattleEvents()
        {
            BattleEngine engine = CreateEngine(out _);
            BattleState state = engine.CreateMatch(CreateSetup("strike-card", 9u));

            CommandResult result = engine.Execute(state, new UseSkillCommand(PlayerId.One, 0, "basic"));

            Assert.That(result.Succeeded, Is.True);
            Assert.That(result.Events.Count, Is.EqualTo(3));
            Assert.That(result.Events[0].Type, Is.EqualTo(BattleEventType.SkillUsed));
            Assert.That(result.Events[0].DefinitionId, Is.EqualTo("basic"));
            Assert.That(result.Events[1].Type, Is.EqualTo(BattleEventType.EnergyGained));
            Assert.That(result.Events[1].Amount, Is.EqualTo(1));
            Assert.That(result.Events[2].Type, Is.EqualTo(BattleEventType.DamageDealt));
            Assert.That(result.Events[2].TargetPlayer, Is.EqualTo(PlayerId.Two));
            Assert.That(result.Events[2].Amount, Is.EqualTo(3));
            Assert.That(result.Events[2].SourceKind, Is.EqualTo(BattleEventSourceKind.Skill));
            Assert.That(result.Events[2].SourceDefinitionId, Is.EqualTo("basic"));
            Assert.That(result.Events[2].DefinitionId, Is.EqualTo("hero-1"));
        }

        [Test]
        public void EnergySkill_InsufficientEnergyIsRejectedWithoutMutation()
        {
            BattleEngine engine = CreateEnergyEngine(out _, out _);
            BattleState state = engine.CreateMatch(CreateSetup("charge-card", 10u));
            int resourcesBefore = state.PlayerOne.Resources;
            int healthBefore = state.PlayerTwo.ActiveCharacter.Health;

            CommandResult result = engine.Execute(
                state,
                new UseSkillCommand(PlayerId.One, state.Revision, "energy-burst"));

            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(BattleErrorCode.InsufficientEnergy));
            Assert.That(state.PlayerOne.Resources, Is.EqualTo(resourcesBefore));
            Assert.That(state.PlayerOne.ActiveCharacter.Energy, Is.Zero);
            Assert.That(state.PlayerTwo.ActiveCharacter.Health, Is.EqualTo(healthBefore));
            Assert.That(state.Revision, Is.Zero);
        }

        [Test]
        public void EnergySkill_SpendsEnergyThenGainsEnergyAndResolvesEffects()
        {
            BattleEngine engine = CreateEnergyEngine(out _, out _);
            BattleState state = engine.CreateMatch(CreateSetup("charge-card", 12u));
            for (int i = 0; i < 2; i++)
            {
                Assert.That(
                    engine.Execute(
                        state,
                        new PlayCardCommand(
                            PlayerId.One,
                            state.Revision,
                            state.PlayerOne.Hand[0].InstanceId,
                            new BattleTarget(PlayerId.One, 0))).Succeeded,
                    Is.True);
            }

            Assert.That(state.PlayerOne.ActiveCharacter.Energy, Is.EqualTo(2));
            CommandResult result = engine.Execute(
                state,
                new UseSkillCommand(PlayerId.One, state.Revision, "energy-burst"));

            Assert.That(result.Succeeded, Is.True);
            Assert.That(state.PlayerOne.Resources, Is.EqualTo(7));
            Assert.That(state.PlayerOne.ActiveCharacter.Energy, Is.EqualTo(1));
            Assert.That(state.PlayerTwo.ActiveCharacter.Health, Is.EqualTo(6));
            Assert.That(state.ActivePlayer, Is.EqualTo(PlayerId.Two));
            Assert.That(result.Events.Count, Is.EqualTo(4));
            Assert.That(result.Events[0].Type, Is.EqualTo(BattleEventType.SkillUsed));
            Assert.That(result.Events[1].Type, Is.EqualTo(BattleEventType.EnergySpent));
            Assert.That(result.Events[1].Amount, Is.EqualTo(2));
            Assert.That(result.Events[2].Type, Is.EqualTo(BattleEventType.EnergyGained));
            Assert.That(result.Events[2].Amount, Is.EqualTo(1));
            Assert.That(result.Events[3].Type, Is.EqualTo(BattleEventType.DamageDealt));
        }

        [Test]
        public void UtilityAi_OnlyEnumeratesEnergySkillWhenEnergyIsAffordable()
        {
            BattleEngine engine = CreateEnergyEngine(out BattleCatalog catalog, out BattleRules rules);
            BattleState state = engine.CreateMatch(CreateSetup("charge-card", 13u));
            UtilityBattleAi ai = new UtilityBattleAi(catalog, rules);

            Assert.That(ContainsSkill(ai.GetLegalActions(state, PlayerId.One), "energy-burst"), Is.False);
            for (int i = 0; i < 2; i++)
            {
                Assert.That(
                    engine.Execute(
                        state,
                        new PlayCardCommand(
                            PlayerId.One,
                            state.Revision,
                            state.PlayerOne.Hand[0].InstanceId,
                            new BattleTarget(PlayerId.One, 0))).Succeeded,
                    Is.True);
            }

            Assert.That(ContainsSkill(ai.GetLegalActions(state, PlayerId.One), "energy-burst"), Is.True);
        }

        [Test]
        public void FastCard_KeepsActionWithCurrentPlayer()
        {
            BattleEngine engine = CreateEngine(out _);
            BattleState state = engine.CreateMatch(CreateSetup("insight-card", 11u));
            int cardInstanceId = state.PlayerOne.Hand[0].InstanceId;

            CommandResult result = engine.Execute(state, new PlayCardCommand(PlayerId.One, 0, cardInstanceId));

            Assert.That(result.Succeeded, Is.True);
            Assert.That(state.ActivePlayer, Is.EqualTo(PlayerId.One));
            Assert.That(state.PlayerOne.DiscardPile.Count, Is.EqualTo(1));
            Assert.That(state.PlayerOne.Hand.Count, Is.EqualTo(5));
            Assert.That(result.Events.Count, Is.EqualTo(2));
            Assert.That(result.Events[1].Type, Is.EqualTo(BattleEventType.CardsDrawn));
            Assert.That(result.Events[1].DrawnCardDefinitionIds.Count, Is.EqualTo(1));
            Assert.That(result.Events[1].DrawnCardDefinitionIds[0], Is.EqualTo("insight-card"));
            Assert.That(result.Events[1].SourceKind, Is.EqualTo(BattleEventSourceKind.Card));
            Assert.That(result.Events[1].SourceDefinitionId, Is.EqualTo("insight-card"));
        }

        [Test]
        public void DrawEffect_WithEmptyDeck_ReshufflesDiscardIncludingPlayedCard()
        {
            BattleEngine engine = CreateDeckCycleEngine(out _, out _);
            BattleState state = engine.CreateMatch(CreateDeckCycleSetup(14u));
            for (int i = 0; i < 2; i++)
            {
                Assert.That(
                    engine.Execute(
                        state,
                        new PlayCardCommand(
                            PlayerId.One,
                            state.Revision,
                            FindHandCardInstanceId(state.PlayerOne, "blank-card"))).Succeeded,
                    Is.True);
            }

            uint randomBefore = state.RandomState;
            CommandResult result = engine.Execute(
                state,
                new PlayCardCommand(
                    PlayerId.One,
                    state.Revision,
                    FindHandCardInstanceId(state.PlayerOne, "cycle-card")));

            Assert.That(result.Succeeded, Is.True);
            Assert.That(state.PlayerOne.DiscardPile.Count, Is.Zero);
            Assert.That(state.PlayerOne.DrawPile.Count, Is.EqualTo(2));
            Assert.That(state.PlayerOne.Hand.Count, Is.EqualTo(2));
            Assert.That(state.RandomState, Is.Not.EqualTo(randomBefore));
            Assert.That(result.Events.Count, Is.EqualTo(3));
            Assert.That(result.Events[1].Type, Is.EqualTo(BattleEventType.DeckReshuffled));
            Assert.That(result.Events[1].Amount, Is.EqualTo(3));
            Assert.That(result.Events[2].Type, Is.EqualTo(BattleEventType.CardsDrawn));
            Assert.That(result.Events[2].DrawnCardDefinitionIds.Count, Is.EqualTo(1));
        }

        [Test]
        public void DeckReshuffle_DeepCopiesProduceSameDrawAndRandomState()
        {
            BattleEngine engine = CreateDeckCycleEngine(out _, out _);
            BattleState original = engine.CreateMatch(CreateDeckCycleSetup(15u));
            for (int i = 0; i < 2; i++)
            {
                Assert.That(
                    engine.Execute(
                        original,
                        new PlayCardCommand(
                            PlayerId.One,
                            original.Revision,
                            FindHandCardInstanceId(original.PlayerOne, "blank-card"))).Succeeded,
                    Is.True);
            }

            BattleState copy = original.DeepCopy();
            int cycleCardId = FindHandCardInstanceId(original.PlayerOne, "cycle-card");
            CommandResult originalResult = engine.Execute(
                original,
                new PlayCardCommand(PlayerId.One, original.Revision, cycleCardId));
            CommandResult copyResult = engine.Execute(
                copy,
                new PlayCardCommand(PlayerId.One, copy.Revision, cycleCardId));

            Assert.That(originalResult.Succeeded, Is.True);
            Assert.That(copyResult.Succeeded, Is.True);
            Assert.That(
                originalResult.Events[2].DrawnCardDefinitionIds,
                Is.EqualTo(copyResult.Events[2].DrawnCardDefinitionIds));
            Assert.That(GetCardIds(original.PlayerOne.DrawPile), Is.EqualTo(GetCardIds(copy.PlayerOne.DrawPile)));
            Assert.That(original.RandomState, Is.EqualTo(copy.RandomState));
        }

        [Test]
        public void NextRoundDraw_WithEmptyDeck_ReshufflesBeforeDrawing()
        {
            BattleEngine engine = CreateDeckCycleEngine(out _, out _);
            BattleState state = engine.CreateMatch(CreateDeckCycleSetup(16u));
            for (int i = 0; i < 2; i++)
            {
                Assert.That(
                    engine.Execute(
                        state,
                        new PlayCardCommand(
                            PlayerId.One,
                            state.Revision,
                            FindHandCardInstanceId(state.PlayerOne, "blank-card"))).Succeeded,
                    Is.True);
            }

            Assert.That(engine.Execute(state, new EndRoundCommand(PlayerId.One, state.Revision)).Succeeded, Is.True);
            CommandResult roundEnd = engine.Execute(
                state,
                new EndRoundCommand(PlayerId.Two, state.Revision));

            Assert.That(roundEnd.Succeeded, Is.True);
            Assert.That(state.RoundNumber, Is.EqualTo(2));
            Assert.That(state.PlayerOne.Hand.Count, Is.EqualTo(4));
            Assert.That(state.PlayerOne.DrawPile.Count, Is.Zero);
            Assert.That(state.PlayerOne.DiscardPile.Count, Is.Zero);
            BattleEvent reshuffle = FindEvent(roundEnd.Events, BattleEventType.DeckReshuffled);
            Assert.That(reshuffle, Is.Not.Null);
            Assert.That(reshuffle.TargetPlayer, Is.EqualTo(PlayerId.One));
            Assert.That(reshuffle.Amount, Is.EqualTo(2));
            Assert.That(reshuffle.RoundNumber, Is.EqualTo(2));
        }

        [Test]
        public void UtilityAi_WhenRecyclingFastCardsHaveNoNetValue_EndsRound()
        {
            BattleEngine engine = CreateDeckCycleEngine(out BattleCatalog catalog, out BattleRules rules);
            BattleState state = engine.CreateMatch(CreateDeckCycleSetup(17u));
            UtilityBattleAi ai = new UtilityBattleAi(catalog, rules);

            AiDecision decision = ai.ChooseAction(state, PlayerId.One);

            Assert.That(decision, Is.Not.Null);
            Assert.That(decision.Command, Is.TypeOf<EndRoundCommand>());
            Assert.That(engine.Execute(state, decision.Command).Succeeded, Is.True);
        }

        [Test]
        public void BattleRules_RejectsInvalidHandLimits()
        {
            Assert.That(
                () => new BattleRules(initialHandSize: 3, maxHandSize: 2),
                Throws.TypeOf<System.ArgumentOutOfRangeException>());
            Assert.That(
                () => new BattleRules(maxHandSize: 0),
                Throws.TypeOf<System.ArgumentOutOfRangeException>());
            Assert.That(new BattleRules().MaxHandSize, Is.EqualTo(10));
        }

        [Test]
        public void CardDraw_StopsAtHandLimitAndLeavesRemainingDeckOrderUnchanged()
        {
            BattleEngine engine = CreateHandLimitEngine(
                out _,
                out _,
                deckSize: 6,
                initialHandSize: 3,
                cardsDrawnPerRound: 2,
                maxHandSize: 4);
            BattleState state = engine.CreateMatch(CreateHandLimitSetup(6, 18u));
            List<int> expectedRemaining = GetCardInstanceIds(state.PlayerOne.DrawPile);
            expectedRemaining.RemoveRange(expectedRemaining.Count - 2, 2);
            uint randomBefore = state.RandomState;

            CommandResult result = engine.Execute(
                state,
                new PlayCardCommand(PlayerId.One, state.Revision, state.PlayerOne.Hand[0].InstanceId));

            Assert.That(result.Succeeded, Is.True);
            Assert.That(state.PlayerOne.Hand.Count, Is.EqualTo(4));
            Assert.That(GetCardInstanceIds(state.PlayerOne.DrawPile), Is.EqualTo(expectedRemaining));
            Assert.That(state.PlayerOne.DiscardPile.Count, Is.EqualTo(1));
            Assert.That(state.RandomState, Is.EqualTo(randomBefore));
            BattleEvent cardsDrawn = FindEvent(result.Events, BattleEventType.CardsDrawn);
            Assert.That(cardsDrawn, Is.Not.Null);
            Assert.That(cardsDrawn.Amount, Is.EqualTo(2));
            Assert.That(cardsDrawn.DrawnCardDefinitionIds.Count, Is.EqualTo(2));
            Assert.That(FindEvent(result.Events, BattleEventType.DeckReshuffled), Is.Null);
        }

        [Test]
        public void NextRoundDraw_WithFullHand_DoesNotMoveCardsReshuffleOrAdvanceRandomState()
        {
            BattleEngine engine = CreateHandLimitEngine(
                out _,
                out _,
                deckSize: 3,
                initialHandSize: 2,
                cardsDrawnPerRound: 2,
                maxHandSize: 2);
            BattleState state = engine.CreateMatch(CreateHandLimitSetup(3, 20u));
            Assert.That(
                engine.Execute(
                    state,
                    new PlayCardCommand(PlayerId.One, state.Revision, state.PlayerOne.Hand[0].InstanceId)).Succeeded,
                Is.True);
            Assert.That(state.PlayerOne.Hand.Count, Is.EqualTo(2));
            Assert.That(state.PlayerOne.DrawPile.Count, Is.Zero);
            Assert.That(state.PlayerOne.DiscardPile.Count, Is.EqualTo(1));
            uint randomBefore = state.RandomState;
            int discardedCardId = state.PlayerOne.DiscardPile[0].InstanceId;

            Assert.That(
                engine.Execute(state, new EndRoundCommand(PlayerId.One, state.Revision)).Succeeded,
                Is.True);
            CommandResult roundEnd = engine.Execute(
                state,
                new EndRoundCommand(PlayerId.Two, state.Revision));

            Assert.That(roundEnd.Succeeded, Is.True);
            Assert.That(state.PlayerOne.Hand.Count, Is.EqualTo(2));
            Assert.That(state.PlayerOne.DrawPile.Count, Is.Zero);
            Assert.That(state.PlayerOne.DiscardPile.Count, Is.EqualTo(1));
            Assert.That(state.PlayerOne.DiscardPile[0].InstanceId, Is.EqualTo(discardedCardId));
            Assert.That(state.PlayerTwo.Hand.Count, Is.EqualTo(2));
            Assert.That(state.PlayerTwo.DrawPile.Count, Is.EqualTo(1));
            Assert.That(state.RandomState, Is.EqualTo(randomBefore));
            Assert.That(FindEvent(roundEnd.Events, BattleEventType.DeckReshuffled), Is.Null);
            Assert.That(FindEvent(roundEnd.Events, BattleEventType.CardsDrawn), Is.Null);
        }

        [Test]
        public void UtilityAi_WhenFullHandDrawCannotIncreaseHand_EndsRound()
        {
            BattleEngine engine = CreateHandLimitEngine(
                out BattleCatalog catalog,
                out BattleRules rules,
                deckSize: 6,
                initialHandSize: 3,
                cardsDrawnPerRound: 2,
                maxHandSize: 3);
            BattleState state = engine.CreateMatch(CreateHandLimitSetup(6, 21u));
            UtilityBattleAi ai = new UtilityBattleAi(catalog, rules);

            AiDecision decision = ai.ChooseAction(state, PlayerId.One);

            Assert.That(decision, Is.Not.Null);
            Assert.That(decision.Command, Is.TypeOf<EndRoundCommand>());
        }

        [Test]
        public void EndRound_FirstPlayerToEndStartsNextRound()
        {
            BattleEngine engine = CreateEngine(out _);
            BattleState state = engine.CreateMatch(CreateSetup("strike-card", 19u));

            Assert.That(engine.Execute(state, new EndRoundCommand(PlayerId.One, 0)).Succeeded, Is.True);
            Assert.That(engine.Execute(state, new EndRoundCommand(PlayerId.Two, 1)).Succeeded, Is.True);

            Assert.That(state.RoundNumber, Is.EqualTo(2));
            Assert.That(state.ActivePlayer, Is.EqualTo(PlayerId.One));
            Assert.That(state.PlayerOne.Resources, Is.EqualTo(8));
            Assert.That(state.PlayerOne.Hand.Count, Is.EqualTo(7));
            Assert.That(state.PlayerTwo.Hand.Count, Is.EqualTo(7));
        }

        [Test]
        public void Execute_WithStaleRevision_RejectsCommandWithoutMutation()
        {
            BattleEngine engine = CreateEngine(out _);
            BattleState state = engine.CreateMatch(CreateSetup("strike-card", 23u));

            CommandResult result = engine.Execute(state, new EndRoundCommand(PlayerId.One, 99));

            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(BattleErrorCode.StaleRevision));
            Assert.That(state.Revision, Is.EqualTo(0));
            Assert.That(state.PlayerOne.HasEndedRound, Is.False);
        }

        [Test]
        public void DeepCopy_CanBeMutatedWithoutChangingOriginalState()
        {
            BattleEngine engine = CreateEngine(out _);
            BattleState original = engine.CreateMatch(CreateSetup("strike-card", 31u));
            BattleState copy = original.DeepCopy();

            Assert.That(engine.Execute(copy, new UseSkillCommand(PlayerId.One, 0, "basic")).Succeeded, Is.True);

            Assert.That(original.PlayerTwo.ActiveCharacter.Health, Is.EqualTo(10));
            Assert.That(copy.PlayerTwo.ActiveCharacter.Health, Is.EqualTo(7));
            Assert.That(original.Revision, Is.EqualTo(0));
            Assert.That(copy.Revision, Is.EqualTo(1));
        }

        [Test]
        public void SampleBattleContent_CreatesPlayableThirtyCardMatch()
        {
            BattleEngine engine = SampleBattleContent.CreateEngine(out _);
            BattleState state = engine.CreateMatch(SampleBattleContent.CreateSetup(101u));

            Assert.That(state.PlayerOne.Characters.Count, Is.EqualTo(3));
            Assert.That(state.PlayerTwo.Characters.Count, Is.EqualTo(3));
            Assert.That(state.PlayerOne.Hand.Count + state.PlayerOne.DrawPile.Count, Is.EqualTo(30));
            Assert.That(state.PlayerTwo.Hand.Count + state.PlayerTwo.DrawPile.Count, Is.EqualTo(30));

            CommandResult result = engine.Execute(
                state,
                new UseSkillCommand(PlayerId.One, state.Revision, "ember-strike"));

            Assert.That(result.Succeeded, Is.True);
            Assert.That(state.PlayerTwo.ActiveCharacter.Health, Is.EqualTo(7));
            Assert.That(state.ActivePlayer, Is.EqualTo(PlayerId.Two));
        }

        [Test]
        public void UtilityAi_GeneratesLegalActionsOnlyForActivePlayer()
        {
            BattleEngine engine = SampleBattleContent.CreateEngine(out BattleCatalog catalog);
            BattleState state = engine.CreateMatch(SampleBattleContent.CreateSetup(202u));
            UtilityBattleAi ai = new UtilityBattleAi(catalog, SampleBattleContent.CreateRules());

            IReadOnlyList<BattleCommand> playerOneActions = ai.GetLegalActions(state, PlayerId.One);
            IReadOnlyList<BattleCommand> playerTwoActions = ai.GetLegalActions(state, PlayerId.Two);

            Assert.That(playerOneActions.Count, Is.GreaterThan(10));
            Assert.That(playerTwoActions.Count, Is.EqualTo(0));
            foreach (BattleCommand action in playerOneActions)
            {
                Assert.That(action.Actor, Is.EqualTo(PlayerId.One));
                Assert.That(action.ExpectedRevision, Is.EqualTo(state.Revision));
                Assert.That(engine.Execute(state.DeepCopy(), action).Succeeded, Is.True);
            }
        }

        [Test]
        public void UtilityAi_ChoosesHighestValueDamageSkill()
        {
            BattleEngine engine = SampleBattleContent.CreateEngine(out BattleCatalog catalog);
            BattleState state = engine.CreateMatch(SampleBattleContent.CreateSetup(303u));
            UtilityBattleAi ai = new UtilityBattleAi(catalog, SampleBattleContent.CreateRules());

            AiDecision decision = ai.ChooseAction(state, PlayerId.One);

            Assert.That(decision, Is.Not.Null);
            Assert.That(decision.Command, Is.TypeOf<UseSkillCommand>());
            Assert.That(((UseSkillCommand)decision.Command).SkillId, Is.EqualTo("ember-strike"));
            Assert.That(decision.Utility, Is.GreaterThan(0.0));
            Assert.That(engine.Execute(state, decision.Command).Succeeded, Is.True);
            Assert.That(state.PlayerTwo.ActiveCharacter.Health, Is.EqualTo(7));
        }

        [Test]
        public void UtilityAi_EndsRoundWhenNothingElseIsAffordable()
        {
            CreateEngine(out BattleCatalog catalog);
            BattleRules zeroResourceRules = new BattleRules(resourcesPerRound: 0, switchCost: 1);
            BattleEngine engine = new BattleEngine(catalog, zeroResourceRules);
            BattleState state = engine.CreateMatch(CreateSetup("strike-card", 404u));
            UtilityBattleAi ai = new UtilityBattleAi(catalog, zeroResourceRules);

            AiDecision decision = ai.ChooseAction(state, PlayerId.One);

            Assert.That(decision, Is.Not.Null);
            Assert.That(decision.Command, Is.TypeOf<EndRoundCommand>());
            Assert.That(ai.GetLegalActions(state, PlayerId.One).Count, Is.EqualTo(1));
        }

        [Test]
        public void TargetedSkill_DamagesSelectedNonActiveOpponent()
        {
            BattleEngine engine = CreateTargetingEngine(out _);
            BattleState state = engine.CreateMatch(CreateSetup("targeted-card", 405u));

            CommandResult result = engine.Execute(
                state,
                new UseSkillCommand(
                    PlayerId.One,
                    state.Revision,
                    "targeted-strike",
                    new BattleTarget(PlayerId.Two, 1)));

            Assert.That(result.Succeeded, Is.True);
            Assert.That(state.PlayerTwo.Characters[0].Health, Is.EqualTo(10));
            Assert.That(state.PlayerTwo.Characters[1].Health, Is.EqualTo(7));
            Assert.That(state.PlayerTwo.ActiveCharacterIndex, Is.Zero);
            Assert.That(result.Events[2].Type, Is.EqualTo(BattleEventType.DamageDealt));
            Assert.That(result.Events[2].CharacterIndex, Is.EqualTo(1));
        }

        [Test]
        public void TargetedCard_WithoutTarget_IsRejectedWithoutMutation()
        {
            BattleEngine engine = CreateTargetingEngine(out _);
            BattleState state = engine.CreateMatch(CreateSetup("targeted-card", 406u));
            int resources = state.PlayerOne.Resources;
            int handCount = state.PlayerOne.Hand.Count;
            int cardInstanceId = state.PlayerOne.Hand[0].InstanceId;

            CommandResult result = engine.Execute(
                state,
                new PlayCardCommand(PlayerId.One, state.Revision, cardInstanceId));

            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(BattleErrorCode.InvalidTarget));
            Assert.That(state.PlayerOne.Resources, Is.EqualTo(resources));
            Assert.That(state.PlayerOne.Hand.Count, Is.EqualTo(handCount));
            Assert.That(state.PlayerOne.DiscardPile.Count, Is.Zero);
            Assert.That(state.Revision, Is.Zero);
        }

        [Test]
        public void SelfTargetedCard_HealsSelectedFriendlyCharacter()
        {
            BattleEngine engine = CreateTargetingEngine(out _);
            BattleState state = engine.CreateMatch(
                CreateSetup("targeted-heal-card", 407u, PlayerId.Two));
            Assert.That(
                engine.Execute(
                    state,
                    new UseSkillCommand(
                        PlayerId.Two,
                        state.Revision,
                        "targeted-strike",
                        new BattleTarget(PlayerId.One, 2))).Succeeded,
                Is.True);
            Assert.That(state.PlayerOne.Characters[2].Health, Is.EqualTo(7));
            int cardInstanceId = state.PlayerOne.Hand[0].InstanceId;

            CommandResult result = engine.Execute(
                state,
                new PlayCardCommand(
                    PlayerId.One,
                    state.Revision,
                    cardInstanceId,
                    new BattleTarget(PlayerId.One, 2)));

            Assert.That(result.Succeeded, Is.True);
            Assert.That(state.PlayerOne.Characters[2].Health, Is.EqualTo(10));
            Assert.That(state.PlayerOne.ActiveCharacterIndex, Is.Zero);
        }

        [Test]
        public void UtilityAi_EnumeratesEveryLivingSelectedTargetDeterministically()
        {
            BattleEngine engine = CreateTargetingEngine(out BattleCatalog catalog);
            BattleState state = engine.CreateMatch(CreateSetup("targeted-card", 408u));
            UtilityBattleAi ai = new UtilityBattleAi(catalog, new BattleRules());
            uint randomState = state.RandomState;

            IReadOnlyList<BattleCommand> actions = ai.GetLegalActions(state, PlayerId.One);

            Assert.That(actions.Count, Is.EqualTo(21));
            int targetedSkills = 0;
            foreach (BattleCommand action in actions)
            {
                if (action is UseSkillCommand skill)
                {
                    Assert.That(skill.Target.HasValue, Is.True);
                    Assert.That(skill.Target.Value.Player, Is.EqualTo(PlayerId.Two));
                    Assert.That(skill.Target.Value.CharacterIndex, Is.EqualTo(targetedSkills));
                    targetedSkills++;
                }
            }

            Assert.That(targetedSkills, Is.EqualTo(3));
            Assert.That(state.RandomState, Is.EqualTo(randomState));
        }

        [Test]
        public void DefeatedActiveCharacter_RequiresFreeExplicitSwitchBeforeActionsResume()
        {
            BattleEngine engine = CreateForcedSwitchEngine(out BattleCatalog catalog, out BattleRules rules);
            BattleState state = engine.CreateMatch(CreateSetup("doom-card", 409u));
            UtilityBattleAi ai = new UtilityBattleAi(catalog, rules);

            CommandResult normalSwitch = engine.Execute(
                state,
                new SwitchCharacterCommand(PlayerId.One, state.Revision, 1));
            Assert.That(normalSwitch.Succeeded, Is.False);
            Assert.That(normalSwitch.ErrorCode, Is.EqualTo(BattleErrorCode.InsufficientResources));

            CommandResult knockout = engine.Execute(
                state,
                new UseSkillCommand(PlayerId.One, state.Revision, "lethal"));

            Assert.That(knockout.Succeeded, Is.True);
            Assert.That(state.PlayerTwo.ActiveCharacterIndex, Is.Zero);
            Assert.That(state.PlayerTwo.ActiveCharacter.IsDefeated, Is.True);
            Assert.That(state.ForcedSwitchPlayer, Is.EqualTo(PlayerId.Two));
            Assert.That(state.ActivePlayer, Is.EqualTo(PlayerId.Two));
            Assert.That(
                engine.Execute(state, new EndRoundCommand(PlayerId.Two, state.Revision)).ErrorCode,
                Is.EqualTo(BattleErrorCode.InvalidCommand));
            Assert.That(
                engine.Execute(state, new SwitchCharacterCommand(PlayerId.One, state.Revision, 1)).ErrorCode,
                Is.EqualTo(BattleErrorCode.WrongTurn));

            BattleState copy = state.DeepCopy();
            Assert.That(
                engine.Execute(copy, new SwitchCharacterCommand(PlayerId.Two, copy.Revision, 2)).Succeeded,
                Is.True);
            Assert.That(copy.ForcedSwitchPlayer, Is.Null);
            Assert.That(state.ForcedSwitchPlayer, Is.EqualTo(PlayerId.Two));
            Assert.That(state.PlayerTwo.ActiveCharacterIndex, Is.Zero);

            IReadOnlyList<BattleCommand> forcedActions = ai.GetLegalActions(state, PlayerId.Two);
            Assert.That(forcedActions.Count, Is.EqualTo(2));
            Assert.That(ai.GetLegalActions(state, PlayerId.One).Count, Is.Zero);
            foreach (BattleCommand action in forcedActions)
            {
                Assert.That(action, Is.TypeOf<SwitchCharacterCommand>());
            }

            int resourcesBefore = state.PlayerTwo.Resources;
            AiDecision decision = ai.ChooseAction(state, PlayerId.Two);
            Assert.That(decision, Is.Not.Null);
            Assert.That(engine.Execute(state, decision.Command).Succeeded, Is.True);
            Assert.That(state.PlayerTwo.Resources, Is.EqualTo(resourcesBefore));
            Assert.That(state.PlayerTwo.ActiveCharacterIndex, Is.EqualTo(1));
            Assert.That(state.ForcedSwitchPlayer, Is.Null);
            Assert.That(state.ActivePlayer, Is.EqualTo(PlayerId.Two));
            Assert.That(
                engine.Execute(
                    state,
                    new UseSkillCommand(PlayerId.Two, state.Revision, "lethal")).Succeeded,
                Is.True);
        }

        [Test]
        public void FastActionKnockout_ForcedSwitchRestoresOriginalActor()
        {
            BattleEngine engine = CreateForcedSwitchEngine(out _, out _);
            BattleState state = engine.CreateMatch(CreateSetup("lethal-fast-card", 410u));
            int cardInstanceId = state.PlayerOne.Hand[0].InstanceId;

            Assert.That(
                engine.Execute(
                    state,
                    new PlayCardCommand(PlayerId.One, state.Revision, cardInstanceId)).Succeeded,
                Is.True);
            Assert.That(state.ForcedSwitchPlayer, Is.EqualTo(PlayerId.Two));
            Assert.That(state.ActivePlayer, Is.EqualTo(PlayerId.One));

            Assert.That(
                engine.Execute(
                    state,
                    new SwitchCharacterCommand(PlayerId.Two, state.Revision, 1)).Succeeded,
                Is.True);
            Assert.That(state.ForcedSwitchPlayer, Is.Null);
            Assert.That(state.ActivePlayer, Is.EqualTo(PlayerId.One));
        }

        [Test]
        public void RoundEndKnockouts_WaitForBothForcedSwitchesBeforeStartingNextRound()
        {
            BattleEngine engine = CreateForcedSwitchEngine(out _, out _);
            BattleState state = engine.CreateMatch(CreateSetup("doom-card", 411u));

            Assert.That(
                engine.Execute(
                    state,
                    new PlayCardCommand(
                        PlayerId.One,
                        state.Revision,
                        state.PlayerOne.Hand[0].InstanceId,
                        new BattleTarget(PlayerId.Two, 0))).Succeeded,
                Is.True);
            Assert.That(
                engine.Execute(state, new EndRoundCommand(PlayerId.One, state.Revision)).Succeeded,
                Is.True);
            Assert.That(
                engine.Execute(
                    state,
                    new PlayCardCommand(
                        PlayerId.Two,
                        state.Revision,
                        state.PlayerTwo.Hand[0].InstanceId,
                        new BattleTarget(PlayerId.One, 0))).Succeeded,
                Is.True);
            CommandResult roundEnd = engine.Execute(
                state,
                new EndRoundCommand(PlayerId.Two, state.Revision));

            Assert.That(roundEnd.Succeeded, Is.True);
            Assert.That(state.PlayerOne.ActiveCharacter.IsDefeated, Is.True);
            Assert.That(state.PlayerTwo.ActiveCharacter.IsDefeated, Is.True);
            Assert.That(state.ForcedSwitchPlayer, Is.EqualTo(PlayerId.One));
            Assert.That(state.RoundNumber, Is.EqualTo(1));
            Assert.That(state.PlayerOne.HasEndedRound, Is.True);
            Assert.That(state.PlayerTwo.HasEndedRound, Is.True);
            Assert.That(state.PlayerOne.Hand.Count, Is.EqualTo(4));
            Assert.That(state.PlayerTwo.Hand.Count, Is.EqualTo(4));

            Assert.That(
                engine.Execute(
                    state,
                    new SwitchCharacterCommand(PlayerId.One, state.Revision, 1)).Succeeded,
                Is.True);
            Assert.That(state.ForcedSwitchPlayer, Is.EqualTo(PlayerId.Two));
            Assert.That(state.RoundNumber, Is.EqualTo(1));

            CommandResult finalSwitch = engine.Execute(
                state,
                new SwitchCharacterCommand(PlayerId.Two, state.Revision, 2));

            Assert.That(finalSwitch.Succeeded, Is.True);
            Assert.That(state.ForcedSwitchPlayer, Is.Null);
            Assert.That(state.RoundNumber, Is.EqualTo(2));
            Assert.That(state.ActivePlayer, Is.EqualTo(PlayerId.One));
            Assert.That(state.PlayerOne.HasEndedRound, Is.False);
            Assert.That(state.PlayerTwo.HasEndedRound, Is.False);
            Assert.That(state.PlayerOne.Hand.Count, Is.EqualTo(6));
            Assert.That(state.PlayerTwo.Hand.Count, Is.EqualTo(6));
            Assert.That(finalSwitch.Events[finalSwitch.Events.Count - 1].Type, Is.EqualTo(BattleEventType.RoundStarted));
        }

        [Test]
        public void Definition_WithMixedSelectedSides_IsRejected()
        {
            Assert.That(
                () => new CardDefinition(
                    "mixed-target-card",
                    1,
                    false,
                    new[]
                    {
                        new EffectDefinition(EffectType.Heal, EffectTarget.SelfSelected, 1),
                        new EffectDefinition(EffectType.Damage, EffectTarget.OpponentSelected, 1)
                    }),
                Throws.ArgumentException);
        }

        private static BattleEngine CreateHandLimitEngine(
            out BattleCatalog catalog,
            out BattleRules rules,
            int deckSize,
            int initialHandSize,
            int cardsDrawnPerRound,
            int maxHandSize)
        {
            catalog = new BattleCatalog();
            SkillDefinition[] noSkills = new SkillDefinition[0];
            for (int i = 1; i <= 3; i++)
            {
                catalog.AddCharacter(new CharacterDefinition($"hero-{i}", 10, 3, noSkills));
            }

            catalog.AddCard(new CardDefinition(
                "limit-draw-card",
                0,
                true,
                new[] { new EffectDefinition(EffectType.DrawCards, EffectTarget.SelfActive, 3) }));
            rules = new BattleRules(
                deckSize: deckSize,
                initialHandSize: initialHandSize,
                cardsDrawnPerRound: cardsDrawnPerRound,
                resourcesPerRound: 0,
                switchCost: 0,
                maxHandSize: maxHandSize);
            return new BattleEngine(catalog, rules);
        }

        private static BattleSetup CreateHandLimitSetup(int deckSize, uint seed)
        {
            List<string> characters = new List<string> { "hero-1", "hero-2", "hero-3" };
            List<string> deck = new List<string>();
            for (int i = 0; i < deckSize; i++)
            {
                deck.Add("limit-draw-card");
            }

            return new BattleSetup(
                new PlayerLoadout(characters, deck),
                new PlayerLoadout(characters, deck),
                seed,
                PlayerId.One);
        }

        private static BattleEngine CreateDeckCycleEngine(
            out BattleCatalog catalog,
            out BattleRules rules)
        {
            catalog = new BattleCatalog();
            SkillDefinition[] noSkills = new SkillDefinition[0];
            for (int i = 1; i <= 3; i++)
            {
                catalog.AddCharacter(new CharacterDefinition($"hero-{i}", 10, 3, noSkills));
            }

            catalog.AddCard(new CardDefinition(
                "blank-card",
                0,
                true,
                new EffectDefinition[0]));
            catalog.AddCard(new CardDefinition(
                "cycle-card",
                0,
                true,
                new[] { new EffectDefinition(EffectType.DrawCards, EffectTarget.SelfActive, 1) }));
            rules = new BattleRules(
                deckSize: 4,
                initialHandSize: 4,
                cardsDrawnPerRound: 2,
                resourcesPerRound: 0,
                switchCost: 0);
            return new BattleEngine(catalog, rules);
        }

        private static BattleSetup CreateDeckCycleSetup(uint seed)
        {
            List<string> characters = new List<string> { "hero-1", "hero-2", "hero-3" };
            List<string> deck = new List<string>
            {
                "blank-card",
                "blank-card",
                "cycle-card",
                "cycle-card"
            };
            return new BattleSetup(
                new PlayerLoadout(characters, deck),
                new PlayerLoadout(characters, deck),
                seed,
                PlayerId.One);
        }

        private static int FindHandCardInstanceId(PlayerState player, string definitionId)
        {
            foreach (CardInstance card in player.Hand)
            {
                if (card.DefinitionId == definitionId)
                {
                    return card.InstanceId;
                }
            }

            Assert.Fail($"Card '{definitionId}' was not found in hand.");
            return -1;
        }

        private static BattleEvent FindEvent(IReadOnlyList<BattleEvent> events, BattleEventType type)
        {
            foreach (BattleEvent battleEvent in events)
            {
                if (battleEvent.Type == type)
                {
                    return battleEvent;
                }
            }

            return null;
        }

        private static BattleEngine CreateEnergyEngine(
            out BattleCatalog catalog,
            out BattleRules rules)
        {
            catalog = new BattleCatalog();
            SkillDefinition energyBurst = new SkillDefinition(
                "energy-burst",
                1,
                1,
                new[] { new EffectDefinition(EffectType.Damage, EffectTarget.OpponentActive, 4) },
                2);
            for (int i = 1; i <= 3; i++)
            {
                catalog.AddCharacter(new CharacterDefinition($"hero-{i}", 10, 3, new[] { energyBurst }));
            }

            catalog.AddCard(new CardDefinition(
                "charge-card",
                0,
                true,
                new[] { new EffectDefinition(EffectType.GainEnergy, EffectTarget.SelfSelected, 1) }));
            rules = new BattleRules();
            return new BattleEngine(catalog, rules);
        }

        private static bool ContainsSkill(IReadOnlyList<BattleCommand> actions, string skillId)
        {
            foreach (BattleCommand action in actions)
            {
                if (action is UseSkillCommand skill && skill.SkillId == skillId)
                {
                    return true;
                }
            }

            return false;
        }

        private static BattleEngine CreateForcedSwitchEngine(
            out BattleCatalog catalog,
            out BattleRules rules)
        {
            catalog = new BattleCatalog();
            catalog.AddStatus(new StatusDefinition("doom", StatusBehavior.RoundEndDamage, 10, 1));
            SkillDefinition lethalSkill = new SkillDefinition(
                "lethal",
                0,
                0,
                new[] { new EffectDefinition(EffectType.Damage, EffectTarget.OpponentActive, 10) });
            for (int i = 1; i <= 3; i++)
            {
                catalog.AddCharacter(new CharacterDefinition($"hero-{i}", 10, 3, new[] { lethalSkill }));
            }

            catalog.AddCard(new CardDefinition(
                "lethal-fast-card",
                0,
                true,
                new[] { new EffectDefinition(EffectType.Damage, EffectTarget.OpponentActive, 10) }));
            catalog.AddCard(new CardDefinition(
                "doom-card",
                0,
                true,
                new[]
                {
                    new EffectDefinition(
                        EffectType.ApplyStatus,
                        EffectTarget.OpponentSelected,
                        1,
                        "doom",
                        2)
                }));
            rules = new BattleRules(resourcesPerRound: 0, switchCost: 3);
            return new BattleEngine(catalog, rules);
        }

        private static BattleEngine CreateTargetingEngine(out BattleCatalog catalog)
        {
            catalog = new BattleCatalog();
            catalog.AddStatus(new StatusDefinition("guarded", StatusBehavior.IncomingDamageReduction, 1, 1));
            SkillDefinition targetedSkill = new SkillDefinition(
                "targeted-strike",
                1,
                1,
                new[] { new EffectDefinition(EffectType.Damage, EffectTarget.OpponentSelected, 3) });
            for (int i = 1; i <= 3; i++)
            {
                catalog.AddCharacter(new CharacterDefinition($"hero-{i}", 10, 3, new[] { targetedSkill }));
            }

            catalog.AddCard(new CardDefinition(
                "targeted-card",
                1,
                false,
                new[] { new EffectDefinition(EffectType.Damage, EffectTarget.OpponentSelected, 2) }));
            catalog.AddCard(new CardDefinition(
                "targeted-heal-card",
                1,
                false,
                new[] { new EffectDefinition(EffectType.Heal, EffectTarget.SelfSelected, 3) }));
            return new BattleEngine(catalog, new BattleRules());
        }

        private static BattleEngine CreateEngine(out BattleCatalog catalog)
        {
            catalog = new BattleCatalog();
            SkillDefinition basicSkill = new SkillDefinition(
                "basic",
                2,
                1,
                new[] { new EffectDefinition(EffectType.Damage, EffectTarget.OpponentActive, 3) });

            for (int i = 1; i <= 3; i++)
            {
                catalog.AddCharacter(new CharacterDefinition($"hero-{i}", 10, 3, new[] { basicSkill }));
            }

            catalog.AddCard(new CardDefinition(
                "strike-card",
                1,
                false,
                new[] { new EffectDefinition(EffectType.Damage, EffectTarget.OpponentActive, 2) }));
            catalog.AddCard(new CardDefinition(
                "insight-card",
                0,
                true,
                new[] { new EffectDefinition(EffectType.DrawCards, EffectTarget.SelfActive, 1) }));

            return new BattleEngine(catalog, new BattleRules());
        }

        private static BattleSetup CreateSetup(
            string cardId,
            uint seed,
            PlayerId startingPlayer = PlayerId.One)
        {
            List<string> characters = new List<string> { "hero-1", "hero-2", "hero-3" };
            List<string> deck = new List<string>();
            for (int i = 0; i < 30; i++)
            {
                deck.Add(cardId);
            }

            return new BattleSetup(
                new PlayerLoadout(characters, deck),
                new PlayerLoadout(characters, deck),
                seed,
                startingPlayer);
        }

        private static List<int> GetCardInstanceIds(IReadOnlyList<CardInstance> cards)
        {
            List<int> ids = new List<int>();
            foreach (CardInstance card in cards)
            {
                ids.Add(card.InstanceId);
            }

            return ids;
        }

        private static List<string> GetCardIds(IReadOnlyList<CardInstance> cards)
        {
            List<string> ids = new List<string>();
            foreach (CardInstance card in cards)
            {
                ids.Add(card.DefinitionId);
            }

            return ids;
        }
    }
}
