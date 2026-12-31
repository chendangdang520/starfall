using System.Collections.Generic;
using NUnit.Framework;

namespace Starfall.CardBattle.Core.Tests
{
    public sealed class StatusEngineTests
    {
        [Test]
        public void ApplyStatus_StacksUpToDefinitionMaximum()
        {
            BattleEngine engine = SampleBattleContent.CreateEngine(out _);
            BattleState state = engine.CreateMatch(CreateSetupWithCard("burning-sigil-card", 501u));

            for (int i = 0; i < 4; i++)
            {
                int cardInstanceId = state.PlayerOne.Hand[0].InstanceId;
                CommandResult result = engine.Execute(
                    state,
                    new PlayCardCommand(
                        PlayerId.One,
                        state.Revision,
                        cardInstanceId,
                        new BattleTarget(PlayerId.Two, 0)));
                Assert.That(result.Succeeded, Is.True);
            }

            StatusInstance burning = FindStatus(state.PlayerTwo.ActiveCharacter, "burning");
            Assert.That(burning, Is.Not.Null);
            Assert.That(burning.Stacks, Is.EqualTo(3));
            Assert.That(burning.RemainingRounds, Is.EqualTo(2));
        }

        [Test]
        public void FocusAndGuard_ModifySkillDamage()
        {
            BattleEngine focusEngine = SampleBattleContent.CreateEngine(out _);
            BattleState focusState = focusEngine.CreateMatch(CreateSetupWithCard("battle-focus-card", 502u));
            int focusCard = focusState.PlayerOne.Hand[0].InstanceId;

            Assert.That(
                focusEngine.Execute(
                    focusState,
                    new PlayCardCommand(
                        PlayerId.One,
                        focusState.Revision,
                        focusCard,
                        new BattleTarget(PlayerId.One, 0))).Succeeded,
                Is.True);
            CommandResult focusedSkill = focusEngine.Execute(
                focusState,
                new UseSkillCommand(PlayerId.One, focusState.Revision, "ember-strike"));

            Assert.That(focusedSkill.Succeeded, Is.True);
            Assert.That(focusState.PlayerTwo.ActiveCharacter.Health, Is.EqualTo(6));

            BattleEngine guardEngine = SampleBattleContent.CreateEngine(out _);
            BattleState guardState = guardEngine.CreateMatch(CreateSetupWithCard("guard-stance-card", 503u));
            int guardCard = guardState.PlayerOne.Hand[0].InstanceId;

            Assert.That(
                guardEngine.Execute(
                    guardState,
                    new PlayCardCommand(
                        PlayerId.One,
                        guardState.Revision,
                        guardCard,
                        new BattleTarget(PlayerId.One, 0))).Succeeded,
                Is.True);
            Assert.That(
                guardEngine.Execute(
                    guardState,
                    new UseSkillCommand(PlayerId.One, guardState.Revision, "ember-strike")).Succeeded,
                Is.True);
            Assert.That(
                guardEngine.Execute(
                    guardState,
                    new UseSkillCommand(PlayerId.Two, guardState.Revision, "ember-strike")).Succeeded,
                Is.True);

            Assert.That(guardState.PlayerOne.ActiveCharacter.Health, Is.EqualTo(8));
        }

        [Test]
        public void Burning_DealsRoundEndDamageThenExpires()
        {
            BattleEngine engine = SampleBattleContent.CreateEngine(out _);
            BattleState state = engine.CreateMatch(CreateSetupWithCard("burning-sigil-card", 504u));
            int burningCard = state.PlayerOne.Hand[0].InstanceId;

            Assert.That(
                engine.Execute(
                    state,
                    new PlayCardCommand(
                        PlayerId.One,
                        state.Revision,
                        burningCard,
                        new BattleTarget(PlayerId.Two, 0))).Succeeded,
                Is.True);
            Assert.That(
                engine.Execute(state, new EndRoundCommand(PlayerId.One, state.Revision)).Succeeded,
                Is.True);
            CommandResult firstRoundEnd = engine.Execute(
                state,
                new EndRoundCommand(PlayerId.Two, state.Revision));

            Assert.That(firstRoundEnd.Succeeded, Is.True);
            Assert.That(state.PlayerTwo.ActiveCharacter.Health, Is.EqualTo(9));
            Assert.That(FindStatus(state.PlayerTwo.ActiveCharacter, "burning").RemainingRounds, Is.EqualTo(1));
            BattleEvent burningDamage = FindEvent(firstRoundEnd.Events, BattleEventType.DamageDealt);
            Assert.That(burningDamage, Is.Not.Null);
            Assert.That(burningDamage.SourceKind, Is.EqualTo(BattleEventSourceKind.Status));
            Assert.That(burningDamage.SourceDefinitionId, Is.EqualTo("burning"));

            Assert.That(
                engine.Execute(state, new EndRoundCommand(PlayerId.One, state.Revision)).Succeeded,
                Is.True);
            CommandResult secondRoundEnd = engine.Execute(
                state,
                new EndRoundCommand(PlayerId.Two, state.Revision));

            Assert.That(secondRoundEnd.Succeeded, Is.True);
            Assert.That(state.PlayerTwo.ActiveCharacter.Health, Is.EqualTo(8));
            Assert.That(FindStatus(state.PlayerTwo.ActiveCharacter, "burning"), Is.Null);
            Assert.That(ContainsEvent(secondRoundEnd.Events, BattleEventType.StatusExpired), Is.True);
        }

        private static BattleSetup CreateSetupWithCard(string cardId, uint seed)
        {
            List<string> characters = new List<string>
            {
                SampleBattleContent.EmberHeroId,
                SampleBattleContent.TideHeroId,
                SampleBattleContent.GaleHeroId
            };
            List<string> deck = new List<string>();
            for (int i = 0; i < 30; i++)
            {
                deck.Add(cardId);
            }

            return new BattleSetup(
                new PlayerLoadout(characters, deck),
                new PlayerLoadout(characters, deck),
                seed,
                PlayerId.One);
        }

        private static StatusInstance FindStatus(CharacterState character, string statusId)
        {
            foreach (StatusInstance status in character.Statuses)
            {
                if (status.Id == statusId)
                {
                    return status;
                }
            }

            return null;
        }

        private static BattleEvent FindEvent(IReadOnlyList<BattleEvent> events, BattleEventType eventType)
        {
            foreach (BattleEvent battleEvent in events)
            {
                if (battleEvent.Type == eventType)
                {
                    return battleEvent;
                }
            }

            return null;
        }

        private static bool ContainsEvent(IReadOnlyList<BattleEvent> events, BattleEventType eventType)
        {
            return FindEvent(events, eventType) != null;
        }
    }
}
