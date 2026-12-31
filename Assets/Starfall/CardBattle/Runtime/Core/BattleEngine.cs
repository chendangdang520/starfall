using System;
using System.Collections.Generic;

namespace Starfall.CardBattle.Core
{
    public sealed class BattleEngine
    {
        private readonly BattleCatalog _catalog;
        private readonly BattleRules _rules;

        public BattleEngine(BattleCatalog catalog, BattleRules rules)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
        }

        public BattleState CreateMatch(BattleSetup setup)
        {
            if (setup == null)
            {
                throw new ArgumentNullException(nameof(setup));
            }

            ValidateLoadout(setup.PlayerOne);
            ValidateLoadout(setup.PlayerTwo);

            int nextCardInstanceId = 1;
            PlayerState playerOne = BuildPlayer(PlayerId.One, setup.PlayerOne, ref nextCardInstanceId);
            PlayerState playerTwo = BuildPlayer(PlayerId.Two, setup.PlayerTwo, ref nextCardInstanceId);
            DeterministicRandom random = new DeterministicRandom(setup.RandomSeed);
            random.Shuffle(playerOne.MutableDrawPile);
            random.Shuffle(playerTwo.MutableDrawPile);

            playerOne.DrawCards(_rules.InitialHandSize);
            playerTwo.DrawCards(_rules.InitialHandSize);
            playerOne.Resources = _rules.ResourcesPerRound;
            playerTwo.Resources = _rules.ResourcesPerRound;

            return new BattleState(playerOne, playerTwo, random.State, setup.StartingPlayer)
            {
                NextCardInstanceId = nextCardInstanceId
            };
        }

        public CommandResult Execute(BattleState state, BattleCommand command)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            if (command == null)
            {
                return CommandResult.Failure(BattleErrorCode.InvalidCommand, "Command is required.");
            }

            CommandResult commonValidation = ValidateCommon(state, command);
            if (!commonValidation.Succeeded)
            {
                return commonValidation;
            }

            List<BattleEvent> events = new List<BattleEvent>();
            CommandResult result;
            if (command is PlayCardCommand playCard)
            {
                result = ExecutePlayCard(state, playCard, events);
            }
            else if (command is UseSkillCommand useSkill)
            {
                result = ExecuteUseSkill(state, useSkill, events);
            }
            else if (command is SwitchCharacterCommand switchCharacter)
            {
                result = ExecuteSwitch(state, switchCharacter, events);
            }
            else if (command is EndRoundCommand endRound)
            {
                result = ExecuteEndRound(state, endRound, events);
            }
            else
            {
                result = CommandResult.Failure(BattleErrorCode.InvalidCommand, "Unsupported command type.");
            }

            if (!result.Succeeded)
            {
                return result;
            }

            state.Revision++;
            return CommandResult.Success(events);
        }

        private CommandResult ExecutePlayCard(
            BattleState state,
            PlayCardCommand command,
            ICollection<BattleEvent> events)
        {
            PlayerState actor = state.GetPlayer(command.Actor);
            CardInstance card = actor.FindHandCard(command.CardInstanceId);
            if (card == null)
            {
                return CommandResult.Failure(BattleErrorCode.CardNotInHand, "Card is not in the player's hand.");
            }

            CardDefinition definition;
            try
            {
                definition = _catalog.GetCard(card.DefinitionId);
            }
            catch (KeyNotFoundException)
            {
                return CommandResult.Failure(BattleErrorCode.UnknownDefinition, "Card definition was not found.");
            }

            CommandResult targetValidation = ValidateActionTarget(
                state,
                command.Actor,
                definition.Effects,
                command.Target);
            if (!targetValidation.Succeeded)
            {
                return targetValidation;
            }

            if (actor.Resources < definition.ResourceCost)
            {
                return CommandResult.Failure(BattleErrorCode.InsufficientResources, "Not enough resources to play this card.");
            }

            actor.Resources -= definition.ResourceCost;
            actor.MutableHand.Remove(card);
            actor.MutableDiscardPile.Add(card);
            events.Add(new BattleEvent(
                BattleEventType.CardPlayed,
                command.Actor,
                command.Actor,
                definition.Id,
                characterIndex: actor.ActiveCharacterIndex,
                roundNumber: state.RoundNumber));
            ApplyEffects(
                state,
                command.Actor,
                definition.Effects,
                events,
                BattleEventSourceKind.Card,
                definition.Id,
                command.Target);

            if (state.Phase != BattlePhase.Ended && !definition.IsFastAction)
            {
                AdvanceTurn(state, command.Actor);
            }

            return CommandResult.Success();
        }

        private CommandResult ExecuteUseSkill(
            BattleState state,
            UseSkillCommand command,
            ICollection<BattleEvent> events)
        {
            PlayerState actor = state.GetPlayer(command.Actor);
            CharacterState activeCharacter = actor.ActiveCharacter;
            if (activeCharacter.IsDefeated)
            {
                return CommandResult.Failure(BattleErrorCode.CharacterDefeated, "The active character is defeated.");
            }

            CharacterDefinition characterDefinition;
            try
            {
                characterDefinition = _catalog.GetCharacter(activeCharacter.DefinitionId);
            }
            catch (KeyNotFoundException)
            {
                return CommandResult.Failure(BattleErrorCode.UnknownDefinition, "Character definition was not found.");
            }

            SkillDefinition skill;
            try
            {
                skill = characterDefinition.GetSkill(command.SkillId);
            }
            catch (KeyNotFoundException)
            {
                return CommandResult.Failure(BattleErrorCode.UnknownDefinition, "Skill definition was not found.");
            }

            CommandResult targetValidation = ValidateActionTarget(
                state,
                command.Actor,
                skill.Effects,
                command.Target);
            if (!targetValidation.Succeeded)
            {
                return targetValidation;
            }

            if (actor.Resources < skill.ResourceCost)
            {
                return CommandResult.Failure(BattleErrorCode.InsufficientResources, "Not enough resources to use this skill.");
            }

            if (activeCharacter.Energy < skill.EnergyCost)
            {
                return CommandResult.Failure(BattleErrorCode.InsufficientEnergy, "Not enough energy to use this skill.");
            }

            actor.Resources -= skill.ResourceCost;
            activeCharacter.Energy -= skill.EnergyCost;
            events.Add(new BattleEvent(
                BattleEventType.SkillUsed,
                command.Actor,
                command.Actor,
                skill.Id,
                characterIndex: actor.ActiveCharacterIndex,
                roundNumber: state.RoundNumber));
            if (skill.EnergyCost > 0)
            {
                events.Add(new BattleEvent(
                    BattleEventType.EnergySpent,
                    command.Actor,
                    command.Actor,
                    activeCharacter.DefinitionId,
                    skill.EnergyCost,
                    actor.ActiveCharacterIndex,
                    state.RoundNumber));
            }

            int energyBefore = activeCharacter.Energy;
            activeCharacter.Energy = Math.Min(
                characterDefinition.MaxEnergy,
                activeCharacter.Energy + skill.EnergyGain);
            int energyGained = activeCharacter.Energy - energyBefore;
            if (energyGained > 0)
            {
                events.Add(new BattleEvent(
                    BattleEventType.EnergyGained,
                    command.Actor,
                    command.Actor,
                    activeCharacter.DefinitionId,
                    energyGained,
                    actor.ActiveCharacterIndex,
                    state.RoundNumber));
            }

            ApplyEffects(
                state,
                command.Actor,
                skill.Effects,
                events,
                BattleEventSourceKind.Skill,
                skill.Id,
                command.Target);

            if (state.Phase != BattlePhase.Ended)
            {
                AdvanceTurn(state, command.Actor);
            }

            return CommandResult.Success();
        }

        private CommandResult ExecuteSwitch(
            BattleState state,
            SwitchCharacterCommand command,
            ICollection<BattleEvent> events)
        {
            PlayerState actor = state.GetPlayer(command.Actor);
            bool isForcedSwitch = state.ForcedSwitchPlayer == command.Actor;
            if (command.CharacterIndex < 0 || command.CharacterIndex >= actor.Characters.Count ||
                command.CharacterIndex == actor.ActiveCharacterIndex)
            {
                return CommandResult.Failure(BattleErrorCode.InvalidTarget, "Invalid switch target.");
            }

            if (actor.Characters[command.CharacterIndex].IsDefeated)
            {
                return CommandResult.Failure(BattleErrorCode.CharacterDefeated, "Cannot switch to a defeated character.");
            }

            if (!isForcedSwitch && actor.Resources < _rules.SwitchCost)
            {
                return CommandResult.Failure(BattleErrorCode.InsufficientResources, "Not enough resources to switch character.");
            }

            if (!isForcedSwitch)
            {
                actor.Resources -= _rules.SwitchCost;
            }

            actor.ActiveCharacterIndex = command.CharacterIndex;
            events.Add(new BattleEvent(
                BattleEventType.CharacterSwitched,
                command.Actor,
                command.Actor,
                actor.ActiveCharacter.DefinitionId,
                characterIndex: command.CharacterIndex,
                roundNumber: state.RoundNumber));
            if (isForcedSwitch)
            {
                state.ResolveForcedSwitch(command.Actor);
                if (!state.ForcedSwitchPlayer.HasValue &&
                    state.PlayerOne.HasEndedRound &&
                    state.PlayerTwo.HasEndedRound)
                {
                    StartNextRound(state, events);
                }
            }
            else
            {
                AdvanceTurn(state, command.Actor);
            }

            return CommandResult.Success();
        }

        private CommandResult ExecuteEndRound(
            BattleState state,
            EndRoundCommand command,
            ICollection<BattleEvent> events)
        {
            PlayerState actor = state.GetPlayer(command.Actor);
            actor.HasEndedRound = true;
            events.Add(new BattleEvent(
                BattleEventType.PlayerEndedRound,
                command.Actor,
                command.Actor,
                roundNumber: state.RoundNumber));
            if (!state.FirstEndedPlayer.HasValue)
            {
                state.FirstEndedPlayer = command.Actor;
            }

            PlayerState opponent = state.GetPlayer(command.Actor.Opponent());
            if (opponent.HasEndedRound)
            {
                CompleteRound(state, events);
            }
            else
            {
                state.ActivePlayer = command.Actor.Opponent();
            }

            return CommandResult.Success();
        }

        private CommandResult ValidateCommon(BattleState state, BattleCommand command)
        {
            if (state.Phase == BattlePhase.Ended)
            {
                return CommandResult.Failure(BattleErrorCode.MatchEnded, "The match has already ended.");
            }

            if (state.Phase != BattlePhase.Action)
            {
                return CommandResult.Failure(BattleErrorCode.WrongPhase, "Commands are only accepted during the action phase.");
            }

            if (command.ExpectedRevision != state.Revision)
            {
                return CommandResult.Failure(BattleErrorCode.StaleRevision, "The command was created from an outdated state.");
            }

            if (state.ForcedSwitchPlayer.HasValue)
            {
                if (command.Actor != state.ForcedSwitchPlayer.Value)
                {
                    return CommandResult.Failure(BattleErrorCode.WrongTurn, "Another player must complete a forced switch first.");
                }

                return command is SwitchCharacterCommand
                    ? CommandResult.Success()
                    : CommandResult.Failure(BattleErrorCode.InvalidCommand, "Only a forced character switch is allowed.");
            }

            if (command.Actor != state.ActivePlayer || state.GetPlayer(command.Actor).HasEndedRound)
            {
                return CommandResult.Failure(BattleErrorCode.WrongTurn, "It is not this player's turn.");
            }

            return CommandResult.Success();
        }

        private static CommandResult ValidateActionTarget(
            BattleState state,
            PlayerId actorId,
            IReadOnlyList<EffectDefinition> effects,
            BattleTarget? target)
        {
            BattleTargetRequirement requirement = BattleTargeting.GetRequirement(effects);
            if (requirement == BattleTargetRequirement.None)
            {
                return target.HasValue
                    ? CommandResult.Failure(BattleErrorCode.InvalidTarget, "This action does not accept a target.")
                    : CommandResult.Success();
            }

            if (!target.HasValue)
            {
                return CommandResult.Failure(BattleErrorCode.InvalidTarget, "This action requires a target.");
            }

            BattleTarget selected = target.Value;
            if (selected.Player != PlayerId.One && selected.Player != PlayerId.Two)
            {
                return CommandResult.Failure(BattleErrorCode.InvalidTarget, "The target player is invalid.");
            }

            PlayerId expectedPlayer = requirement == BattleTargetRequirement.Self
                ? actorId
                : actorId.Opponent();
            if (selected.Player != expectedPlayer)
            {
                return CommandResult.Failure(BattleErrorCode.InvalidTarget, "The target is on the wrong side.");
            }

            PlayerState targetPlayer = state.GetPlayer(selected.Player);
            if (selected.CharacterIndex < 0 || selected.CharacterIndex >= targetPlayer.Characters.Count)
            {
                return CommandResult.Failure(BattleErrorCode.InvalidTarget, "The target character is invalid.");
            }

            if (targetPlayer.Characters[selected.CharacterIndex].IsDefeated)
            {
                return CommandResult.Failure(BattleErrorCode.CharacterDefeated, "The target character is defeated.");
            }

            return CommandResult.Success();
        }

        private void ApplyEffects(
            BattleState state,
            PlayerId actorId,
            IReadOnlyList<EffectDefinition> effects,
            ICollection<BattleEvent> events,
            BattleEventSourceKind sourceKind,
            string sourceDefinitionId,
            BattleTarget? selectedTarget)
        {
            foreach (EffectDefinition effect in effects)
            {
                bool usesSelectedTarget = BattleTargeting.UsesSelectedTarget(effect.Target);
                PlayerId targetPlayerId;
                int targetCharacterIndex;
                if (usesSelectedTarget)
                {
                    BattleTarget target = selectedTarget.Value;
                    targetPlayerId = target.Player;
                    targetCharacterIndex = target.CharacterIndex;
                }
                else
                {
                    targetPlayerId = effect.Target == EffectTarget.SelfActive
                        ? actorId
                        : actorId.Opponent();
                    targetCharacterIndex = state.GetPlayer(targetPlayerId).ActiveCharacterIndex;
                }

                PlayerState targetPlayer = state.GetPlayer(targetPlayerId);
                CharacterState targetCharacter = targetPlayer.Characters[targetCharacterIndex];
                if (usesSelectedTarget && targetCharacter.IsDefeated)
                {
                    continue;
                }

                switch (effect.Type)
                {
                    case EffectType.Damage:
                        int healthBeforeDamage = targetCharacter.Health;
                        int modifiedDamage = CalculateDamage(state, actorId, targetCharacter, effect.Amount);
                        targetCharacter.Health = Math.Max(0, targetCharacter.Health - modifiedDamage);
                        int damageDealt = healthBeforeDamage - targetCharacter.Health;
                        if (damageDealt > 0)
                        {
                            events.Add(new BattleEvent(
                                BattleEventType.DamageDealt,
                                actorId,
                                targetPlayerId,
                                targetCharacter.DefinitionId,
                                damageDealt,
                                targetCharacterIndex,
                                state.RoundNumber,
                                sourceKind,
                                sourceDefinitionId));
                        }

                        if (healthBeforeDamage > 0 && targetCharacter.IsDefeated)
                        {
                            events.Add(new BattleEvent(
                                BattleEventType.CharacterDefeated,
                                actorId,
                                targetPlayerId,
                                targetCharacter.DefinitionId,
                                characterIndex: targetCharacterIndex,
                                roundNumber: state.RoundNumber));
                            if (targetPlayer.ActiveCharacterIndex == targetCharacterIndex && !targetPlayer.IsDefeated)
                            {
                                state.EnqueueForcedSwitch(targetPlayerId);
                            }
                        }
                        break;
                    case EffectType.Heal:
                        CharacterDefinition targetDefinition = _catalog.GetCharacter(targetCharacter.DefinitionId);
                        int healthBeforeHealing = targetCharacter.Health;
                        targetCharacter.Health = Math.Min(targetDefinition.MaxHealth, targetCharacter.Health + effect.Amount);
                        int healthRestored = targetCharacter.Health - healthBeforeHealing;
                        if (healthRestored > 0)
                        {
                            events.Add(new BattleEvent(
                                BattleEventType.HealthRestored,
                                actorId,
                                targetPlayerId,
                                targetCharacter.DefinitionId,
                                healthRestored,
                                targetCharacterIndex,
                                state.RoundNumber));
                        }
                        break;
                    case EffectType.GainEnergy:
                        CharacterDefinition energyDefinition = _catalog.GetCharacter(targetCharacter.DefinitionId);
                        int energyBefore = targetCharacter.Energy;
                        targetCharacter.Energy = Math.Min(energyDefinition.MaxEnergy, targetCharacter.Energy + effect.Amount);
                        int energyGained = targetCharacter.Energy - energyBefore;
                        if (energyGained > 0)
                        {
                            events.Add(new BattleEvent(
                                BattleEventType.EnergyGained,
                                actorId,
                                targetPlayerId,
                                targetCharacter.DefinitionId,
                                energyGained,
                                targetCharacterIndex,
                                state.RoundNumber));
                        }
                        break;
                    case EffectType.ApplyStatus:
                        if (!string.IsNullOrWhiteSpace(effect.StatusId) && effect.DurationRounds > 0 && effect.Amount > 0)
                        {
                            StatusDefinition statusDefinition = _catalog.GetStatus(effect.StatusId);
                            int stacksBefore = GetStatusStacks(targetCharacter, effect.StatusId);
                            targetCharacter.AddStatus(
                                effect.StatusId,
                                effect.Amount,
                                effect.DurationRounds,
                                statusDefinition.MaxStacks);
                            int stacksAdded = GetStatusStacks(targetCharacter, effect.StatusId) - stacksBefore;
                            if (stacksAdded > 0)
                            {
                                events.Add(new BattleEvent(
                                    BattleEventType.StatusApplied,
                                    actorId,
                                    targetPlayerId,
                                    effect.StatusId,
                                    stacksAdded,
                                    targetCharacterIndex,
                                    state.RoundNumber));
                            }
                        }
                        break;
                    case EffectType.DrawCards:
                        IReadOnlyList<CardInstance> drawnCards = DrawCards(
                            state,
                            targetPlayer,
                            effect.Amount,
                            events,
                            state.RoundNumber);
                        if (drawnCards.Count > 0)
                        {
                            events.Add(new BattleEvent(
                                BattleEventType.CardsDrawn,
                                actorId,
                                targetPlayerId,
                                amount: drawnCards.Count,
                                characterIndex: targetCharacterIndex,
                                roundNumber: state.RoundNumber,
                                sourceKind: sourceKind,
                                sourceDefinitionId: sourceDefinitionId,
                                drawnCardDefinitionIds: CardDefinitionIds(drawnCards)));
                        }
                        break;
                    default:
                        throw new ArgumentOutOfRangeException();
                }

                ResolveVictory(state, events);
                if (state.Phase == BattlePhase.Ended)
                {
                    return;
                }
            }
        }

        private void ResolveVictory(BattleState state, ICollection<BattleEvent> events)
        {
            if (state.Phase == BattlePhase.Ended)
            {
                return;
            }

            bool playerOneDefeated = state.PlayerOne.IsDefeated;
            bool playerTwoDefeated = state.PlayerTwo.IsDefeated;
            if (!playerOneDefeated && !playerTwoDefeated)
            {
                return;
            }

            state.Phase = BattlePhase.Ended;
            state.ClearForcedSwitches();
            if (playerOneDefeated && playerTwoDefeated)
            {
                state.Winner = null;
            }
            else
            {
                state.Winner = playerOneDefeated ? PlayerId.Two : PlayerId.One;
            }

            events.Add(new BattleEvent(
                BattleEventType.BattleEnded,
                state.Winner,
                roundNumber: state.RoundNumber));
        }

        private void AdvanceTurn(BattleState state, PlayerId actorId)
        {
            PlayerId opponentId = actorId.Opponent();
            state.ActivePlayer = state.GetPlayer(opponentId).HasEndedRound ? actorId : opponentId;
        }

        private int CalculateDamage(
            BattleState state,
            PlayerId actorId,
            CharacterState defender,
            int baseDamage)
        {
            CharacterState attacker = state.GetPlayer(actorId).ActiveCharacter;
            int outgoingBonus = GetStatusPower(attacker, StatusBehavior.OutgoingDamageBonus);
            int incomingReduction = GetStatusPower(defender, StatusBehavior.IncomingDamageReduction);
            return Math.Max(0, baseDamage + outgoingBonus - incomingReduction);
        }

        private int GetStatusPower(CharacterState character, StatusBehavior behavior)
        {
            int total = 0;
            foreach (StatusInstance status in character.Statuses)
            {
                StatusDefinition definition = _catalog.GetStatus(status.Id);
                if (definition.Behavior == behavior)
                {
                    total += definition.PowerPerStack * status.Stacks;
                }
            }

            return total;
        }

        private static int GetStatusStacks(CharacterState character, string statusId)
        {
            foreach (StatusInstance status in character.Statuses)
            {
                if (status.Id == statusId)
                {
                    return status.Stacks;
                }
            }

            return 0;
        }

        private void ResolveRoundEndStatuses(BattleState state, ICollection<BattleEvent> events)
        {
            ResolveRoundEndStatusesForPlayer(state, state.PlayerOne, events);
            ResolveRoundEndStatusesForPlayer(state, state.PlayerTwo, events);
        }

        private void ResolveRoundEndStatusesForPlayer(
            BattleState state,
            PlayerState player,
            ICollection<BattleEvent> events)
        {
            for (int characterIndex = 0; characterIndex < player.Characters.Count; characterIndex++)
            {
                CharacterState character = player.Characters[characterIndex];
                if (character.IsDefeated)
                {
                    continue;
                }

                foreach (StatusInstance status in character.Statuses)
                {
                    StatusDefinition definition = _catalog.GetStatus(status.Id);
                    int amount = definition.PowerPerStack * status.Stacks;
                    if (definition.Behavior == StatusBehavior.RoundEndDamage)
                    {
                        int healthBefore = character.Health;
                        character.Health = Math.Max(0, character.Health - amount);
                        int damage = healthBefore - character.Health;
                        if (damage > 0)
                        {
                            events.Add(new BattleEvent(
                                BattleEventType.DamageDealt,
                                targetPlayer: player.Id,
                                definitionId: character.DefinitionId,
                                amount: damage,
                                characterIndex: characterIndex,
                                roundNumber: state.RoundNumber,
                                sourceKind: BattleEventSourceKind.Status,
                                sourceDefinitionId: status.Id));
                        }

                        if (healthBefore > 0 && character.IsDefeated)
                        {
                            events.Add(new BattleEvent(
                                BattleEventType.CharacterDefeated,
                                targetPlayer: player.Id,
                                definitionId: character.DefinitionId,
                                characterIndex: characterIndex,
                                roundNumber: state.RoundNumber));
                        }
                    }
                    else if (definition.Behavior == StatusBehavior.RoundEndHealing)
                    {
                        CharacterDefinition characterDefinition = _catalog.GetCharacter(character.DefinitionId);
                        int healthBefore = character.Health;
                        character.Health = Math.Min(characterDefinition.MaxHealth, character.Health + amount);
                        int healing = character.Health - healthBefore;
                        if (healing > 0)
                        {
                            events.Add(new BattleEvent(
                                BattleEventType.HealthRestored,
                                targetPlayer: player.Id,
                                definitionId: character.DefinitionId,
                                amount: healing,
                                characterIndex: characterIndex,
                                roundNumber: state.RoundNumber));
                        }
                    }
                }
            }

            if (player.ActiveCharacter.IsDefeated && !player.IsDefeated)
            {
                state.EnqueueForcedSwitch(player.Id);
            }
        }

        private void ExpireStatuses(BattleState state, ICollection<BattleEvent> events)
        {
            AddExpiringStatusEvents(state, state.PlayerOne, events);
            AddExpiringStatusEvents(state, state.PlayerTwo, events);
            state.PlayerOne.TickStatuses();
            state.PlayerTwo.TickStatuses();
        }

        private static void AddExpiringStatusEvents(
            BattleState state,
            PlayerState player,
            ICollection<BattleEvent> events)
        {
            for (int characterIndex = 0; characterIndex < player.Characters.Count; characterIndex++)
            {
                foreach (StatusInstance status in player.Characters[characterIndex].Statuses)
                {
                    if (status.RemainingRounds == 1)
                    {
                        events.Add(new BattleEvent(
                            BattleEventType.StatusExpired,
                            targetPlayer: player.Id,
                            definitionId: status.Id,
                            characterIndex: characterIndex,
                            roundNumber: state.RoundNumber));
                    }
                }
            }
        }

        private static void ResolveTimeLimit(BattleState state, ICollection<BattleEvent> events)
        {
            int playerOneHealth = TotalHealth(state.PlayerOne);
            int playerTwoHealth = TotalHealth(state.PlayerTwo);
            state.Phase = BattlePhase.Ended;
            state.ClearForcedSwitches();
            state.Winner = playerOneHealth == playerTwoHealth
                ? (PlayerId?)null
                : (playerOneHealth > playerTwoHealth ? PlayerId.One : PlayerId.Two);
            events.Add(new BattleEvent(
                BattleEventType.BattleEnded,
                state.Winner,
                definitionId: "round-limit",
                roundNumber: state.RoundNumber));
        }

        private static int TotalHealth(PlayerState player)
        {
            int total = 0;
            foreach (CharacterState character in player.Characters)
            {
                total += character.Health;
            }

            return total;
        }

        private IReadOnlyList<CardInstance> DrawCards(
            BattleState state,
            PlayerState player,
            int count,
            ICollection<BattleEvent> events,
            int eventRoundNumber)
        {
            List<CardInstance> drawnCards = new List<CardInstance>();
            for (int i = 0; i < count && player.MutableHand.Count < _rules.MaxHandSize; i++)
            {
                if (player.MutableDrawPile.Count == 0)
                {
                    if (player.MutableDiscardPile.Count == 0)
                    {
                        break;
                    }

                    int recycledCount = player.MutableDiscardPile.Count;
                    player.MutableDrawPile.AddRange(player.MutableDiscardPile);
                    player.MutableDiscardPile.Clear();
                    DeterministicRandom random = new DeterministicRandom(state.RandomState);
                    random.Shuffle(player.MutableDrawPile);
                    state.RandomState = random.State;
                    events.Add(new BattleEvent(
                        BattleEventType.DeckReshuffled,
                        targetPlayer: player.Id,
                        amount: recycledCount,
                        roundNumber: eventRoundNumber));
                }

                int topIndex = player.MutableDrawPile.Count - 1;
                CardInstance card = player.MutableDrawPile[topIndex];
                player.MutableDrawPile.RemoveAt(topIndex);
                player.MutableHand.Add(card);
                drawnCards.Add(card);
            }

            return drawnCards;
        }

        private static IReadOnlyList<string> CardDefinitionIds(IReadOnlyList<CardInstance> cards)
        {
            List<string> definitionIds = new List<string>(cards.Count);
            foreach (CardInstance card in cards)
            {
                definitionIds.Add(card.DefinitionId);
            }

            return definitionIds;
        }

        private void CompleteRound(BattleState state, ICollection<BattleEvent> events)
        {
            ResolveRoundEndStatuses(state, events);
            ResolveVictory(state, events);
            if (state.Phase == BattlePhase.Ended)
            {
                return;
            }

            if (state.RoundNumber >= _rules.MaxRounds)
            {
                ResolveTimeLimit(state, events);
                return;
            }

            if (!state.ForcedSwitchPlayer.HasValue)
            {
                StartNextRound(state, events);
            }
        }

        private void StartNextRound(BattleState state, ICollection<BattleEvent> events)
        {
            PlayerId nextStartingPlayer = state.FirstEndedPlayer ?? PlayerId.One;
            ExpireStatuses(state, events);
            state.PlayerOne.HasEndedRound = false;
            state.PlayerTwo.HasEndedRound = false;
            state.PlayerOne.Resources = _rules.ResourcesPerRound;
            state.PlayerTwo.Resources = _rules.ResourcesPerRound;

            IReadOnlyList<CardInstance> playerOneDrawn = DrawCards(
                state,
                state.PlayerOne,
                _rules.CardsDrawnPerRound,
                events,
                state.RoundNumber + 1);
            IReadOnlyList<CardInstance> playerTwoDrawn = DrawCards(
                state,
                state.PlayerTwo,
                _rules.CardsDrawnPerRound,
                events,
                state.RoundNumber + 1);
            if (playerOneDrawn.Count > 0)
            {
                events.Add(new BattleEvent(
                    BattleEventType.CardsDrawn,
                    targetPlayer: PlayerId.One,
                    amount: playerOneDrawn.Count,
                    roundNumber: state.RoundNumber + 1,
                    drawnCardDefinitionIds: CardDefinitionIds(playerOneDrawn)));
            }

            if (playerTwoDrawn.Count > 0)
            {
                events.Add(new BattleEvent(
                    BattleEventType.CardsDrawn,
                    targetPlayer: PlayerId.Two,
                    amount: playerTwoDrawn.Count,
                    roundNumber: state.RoundNumber + 1,
                    drawnCardDefinitionIds: CardDefinitionIds(playerTwoDrawn)));
            }

            state.RoundNumber++;
            state.FirstEndedPlayer = null;
            state.ActivePlayer = nextStartingPlayer;
            events.Add(new BattleEvent(
                BattleEventType.RoundStarted,
                nextStartingPlayer,
                roundNumber: state.RoundNumber));
        }

        private PlayerState BuildPlayer(PlayerId playerId, PlayerLoadout loadout, ref int nextCardInstanceId)
        {
            PlayerState player = new PlayerState(playerId);
            foreach (string characterId in loadout.CharacterIds)
            {
                CharacterDefinition definition = _catalog.GetCharacter(characterId);
                player.MutableCharacters.Add(new CharacterState(definition.Id, definition.MaxHealth, 0));
            }

            foreach (string cardId in loadout.DeckCardIds)
            {
                _catalog.GetCard(cardId);
                player.MutableDrawPile.Add(new CardInstance(nextCardInstanceId++, cardId));
            }

            return player;
        }

        private void ValidateLoadout(PlayerLoadout loadout)
        {
            if (loadout.CharacterIds.Count != _rules.TeamSize)
            {
                throw new ArgumentException($"A team must contain exactly {_rules.TeamSize} characters.");
            }

            if (loadout.DeckCardIds.Count != _rules.DeckSize)
            {
                throw new ArgumentException($"A deck must contain exactly {_rules.DeckSize} cards.");
            }
        }
    }
}
