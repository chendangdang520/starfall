using System;
using System.Collections.Generic;

namespace Starfall.CardBattle.Core
{
    public sealed class UtilityWeights
    {
        public UtilityWeights(
            double damage = 24.0,
            double healing = 12.0,
            double healingUrgency = 12.0,
            double enemyDefeat = 180.0,
            double ownDefeat = 240.0,
            double victory = 10000.0,
            double energy = 4.0,
            double cards = 6.0,
            double resourceCost = 1.5,
            double switchSafety = 35.0,
            double fastAction = 1.0,
            double drawAction = 5.0,
            double statusValue = 8.0)
        {
            Damage = damage;
            Healing = healing;
            HealingUrgency = healingUrgency;
            EnemyDefeat = enemyDefeat;
            OwnDefeat = ownDefeat;
            Victory = victory;
            Energy = energy;
            Cards = cards;
            ResourceCost = resourceCost;
            SwitchSafety = switchSafety;
            FastAction = fastAction;
            DrawAction = drawAction;
            StatusValue = statusValue;
        }

        public double Damage { get; }
        public double Healing { get; }
        public double HealingUrgency { get; }
        public double EnemyDefeat { get; }
        public double OwnDefeat { get; }
        public double Victory { get; }
        public double Energy { get; }
        public double Cards { get; }
        public double ResourceCost { get; }
        public double SwitchSafety { get; }
        public double FastAction { get; }
        public double DrawAction { get; }
        public double StatusValue { get; }
    }

    public sealed class AiDecision
    {
        public AiDecision(BattleCommand command, double utility, string reason)
        {
            Command = command ?? throw new ArgumentNullException(nameof(command));
            Utility = utility;
            Reason = reason ?? string.Empty;
        }

        public BattleCommand Command { get; }
        public double Utility { get; }
        public string Reason { get; }
    }

    public sealed class UtilityBattleAi
    {
        private readonly BattleCatalog _catalog;
        private readonly BattleRules _rules;
        private readonly BattleEngine _simulationEngine;
        private readonly UtilityWeights _weights;

        public UtilityBattleAi(BattleCatalog catalog, BattleRules rules, UtilityWeights weights = null)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _simulationEngine = new BattleEngine(_catalog, _rules);
            _weights = weights ?? new UtilityWeights();
        }

        public IReadOnlyList<BattleCommand> GetLegalActions(BattleState state, PlayerId actorId)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            List<BattleCommand> actions = new List<BattleCommand>();
            if (state.Phase != BattlePhase.Action)
            {
                return actions;
            }

            PlayerState actor = state.GetPlayer(actorId);
            if (state.ForcedSwitchPlayer.HasValue)
            {
                if (state.ForcedSwitchPlayer.Value != actorId)
                {
                    return actions;
                }

                AddSwitchActions(actions, state, actorId, actor);
                return actions;
            }

            if (state.ActivePlayer != actorId || actor.HasEndedRound || actor.IsDefeated)
            {
                return actions;
            }

            CharacterDefinition activeDefinition = _catalog.GetCharacter(actor.ActiveCharacter.DefinitionId);
            foreach (KeyValuePair<string, SkillDefinition> pair in activeDefinition.Skills)
            {
                SkillDefinition skill = pair.Value;
                if (actor.Resources >= skill.ResourceCost && actor.ActiveCharacter.Energy >= skill.EnergyCost)
                {
                    BattleTargetRequirement requirement = BattleTargeting.GetRequirement(skill.Effects);
                    if (requirement == BattleTargetRequirement.None)
                    {
                        actions.Add(new UseSkillCommand(actorId, state.Revision, skill.Id));
                    }
                    else
                    {
                        PlayerState targetPlayer = state.GetPlayer(
                            requirement == BattleTargetRequirement.Self ? actorId : actorId.Opponent());
                        for (int targetIndex = 0; targetIndex < targetPlayer.Characters.Count; targetIndex++)
                        {
                            if (!targetPlayer.Characters[targetIndex].IsDefeated)
                            {
                                actions.Add(new UseSkillCommand(
                                    actorId,
                                    state.Revision,
                                    skill.Id,
                                    new BattleTarget(targetPlayer.Id, targetIndex)));
                            }
                        }
                    }
                }
            }

            foreach (CardInstance card in actor.Hand)
            {
                CardDefinition definition = _catalog.GetCard(card.DefinitionId);
                if (actor.Resources >= definition.ResourceCost)
                {
                    BattleTargetRequirement requirement = BattleTargeting.GetRequirement(definition.Effects);
                    if (requirement == BattleTargetRequirement.None)
                    {
                        actions.Add(new PlayCardCommand(actorId, state.Revision, card.InstanceId));
                    }
                    else
                    {
                        PlayerState targetPlayer = state.GetPlayer(
                            requirement == BattleTargetRequirement.Self ? actorId : actorId.Opponent());
                        for (int targetIndex = 0; targetIndex < targetPlayer.Characters.Count; targetIndex++)
                        {
                            if (!targetPlayer.Characters[targetIndex].IsDefeated)
                            {
                                actions.Add(new PlayCardCommand(
                                    actorId,
                                    state.Revision,
                                    card.InstanceId,
                                    new BattleTarget(targetPlayer.Id, targetIndex)));
                            }
                        }
                    }
                }
            }

            if (actor.Resources >= _rules.SwitchCost)
            {
                AddSwitchActions(actions, state, actorId, actor);
            }

            actions.Add(new EndRoundCommand(actorId, state.Revision));
            return actions;
        }

        private static void AddSwitchActions(
            ICollection<BattleCommand> actions,
            BattleState state,
            PlayerId actorId,
            PlayerState actor)
        {
            for (int i = 0; i < actor.Characters.Count; i++)
            {
                if (i != actor.ActiveCharacterIndex && !actor.Characters[i].IsDefeated)
                {
                    actions.Add(new SwitchCharacterCommand(actorId, state.Revision, i));
                }
            }
        }

        public AiDecision ChooseAction(BattleState state, PlayerId actorId)
        {
            IReadOnlyList<BattleCommand> actions = GetLegalActions(state, actorId);
            AiDecision bestDecision = null;

            foreach (BattleCommand action in actions)
            {
                AiDecision decision = Evaluate(state, actorId, action);
                if (bestDecision == null ||
                    decision.Utility > bestDecision.Utility ||
                    (decision.Utility == bestDecision.Utility && action is EndRoundCommand))
                {
                    bestDecision = decision;
                }
            }

            return bestDecision;
        }

        private AiDecision Evaluate(BattleState state, PlayerId actorId, BattleCommand command)
        {
            if (command is EndRoundCommand)
            {
                return new AiDecision(command, 0.0, "没有更高价值的行动");
            }

            PlayerState beforeActor = state.GetPlayer(actorId);
            PlayerState beforeOpponent = state.GetPlayer(actorId.Opponent());
            int beforeActorHealth = TotalHealth(beforeActor);
            int beforeOpponentHealth = TotalHealth(beforeOpponent);
            int beforeActorEnergy = TotalEnergy(beforeActor);
            int beforeActorDefeated = DefeatedCount(beforeActor);
            int beforeOpponentDefeated = DefeatedCount(beforeOpponent);
            int beforeHandCount = beforeActor.Hand.Count;
            int beforeResources = beforeActor.Resources;
            int beforeActorStatusValue = StatusUtility(beforeActor);
            int beforeOpponentStatusValue = StatusUtility(beforeOpponent);
            int beforeActiveIndex = beforeActor.ActiveCharacterIndex;
            double beforeActiveHealthRatio = HealthRatio(beforeActor.ActiveCharacter);

            BattleState simulated = state.DeepCopy();
            CommandResult result = _simulationEngine.Execute(simulated, command);
            if (!result.Succeeded)
            {
                return new AiDecision(command, double.NegativeInfinity, result.Message);
            }

            PlayerState afterActor = simulated.GetPlayer(actorId);
            PlayerState afterOpponent = simulated.GetPlayer(actorId.Opponent());
            int damage = Math.Max(0, beforeOpponentHealth - TotalHealth(afterOpponent));
            int healing = Math.Max(0, TotalHealth(afterActor) - beforeActorHealth);
            int energyChange = TotalEnergy(afterActor) - beforeActorEnergy;
            int enemyDefeats = Math.Max(0, DefeatedCount(afterOpponent) - beforeOpponentDefeated);
            int ownDefeats = Math.Max(0, DefeatedCount(afterActor) - beforeActorDefeated);
            int cardDelta = afterActor.Hand.Count - beforeHandCount;
            int resourcesSpent = Math.Max(0, beforeResources - afterActor.Resources);
            int statusAdvantage =
                StatusUtility(afterActor) - beforeActorStatusValue -
                (StatusUtility(afterOpponent) - beforeOpponentStatusValue);

            double healingWeight = _weights.Healing +
                                   (1.0 - beforeActiveHealthRatio) * _weights.HealingUrgency;
            double utility = damage * _weights.Damage +
                             healing * healingWeight +
                             enemyDefeats * _weights.EnemyDefeat -
                             ownDefeats * _weights.OwnDefeat +
                             energyChange * _weights.Energy +
                             cardDelta * _weights.Cards +
                             statusAdvantage * _weights.StatusValue -
                             resourcesSpent * _weights.ResourceCost;

            List<string> reasons = new List<string>();
            AddReason(reasons, damage, "点伤害");
            AddReason(reasons, healing, "点治疗");
            AddReason(reasons, enemyDefeats, "名敌方角色被击倒");
            if (energyChange > 0)
            {
                AddReason(reasons, energyChange, "点能量");
            }
            else if (energyChange < 0)
            {
                reasons.Add($"消耗 {-energyChange} 点能量");
            }

            if (statusAdvantage > 0)
            {
                reasons.Add($"{statusAdvantage} 点状态优势");
            }

            if (simulated.Phase == BattlePhase.Ended)
            {
                if (simulated.Winner == actorId)
                {
                    utility += _weights.Victory;
                    reasons.Add("可达成胜利");
                }
                else if (simulated.Winner == actorId.Opponent())
                {
                    utility -= _weights.Victory;
                    reasons.Add("将导致失败");
                }
            }

            if (command is SwitchCharacterCommand && beforeActiveIndex != afterActor.ActiveCharacterIndex)
            {
                double safetyGain = HealthRatio(afterActor.ActiveCharacter) - beforeActiveHealthRatio;
                utility += safetyGain * _weights.SwitchSafety;
                if (safetyGain > 0.0)
                {
                    reasons.Add("切换后更加安全");
                }
            }

            if (command is PlayCardCommand playCard)
            {
                CardInstance card = beforeActor.FindHandCard(playCard.CardInstanceId);
                if (card != null)
                {
                    CardDefinition definition = _catalog.GetCard(card.DefinitionId);
                    if (definition.IsFastAction && utility > 0.0)
                    {
                        utility += _weights.FastAction;
                    }

                    if (ContainsEffect(definition.Effects, EffectType.DrawCards) && cardDelta > 0)
                    {
                        utility += _weights.DrawAction;
                        reasons.Add("补充手牌");
                    }
                }
            }

            if (reasons.Count == 0)
            {
                reasons.Add("局面价值");
            }

            return new AiDecision(command, utility, string.Join("，", reasons));
        }

        private double HealthRatio(CharacterState character)
        {
            CharacterDefinition definition = _catalog.GetCharacter(character.DefinitionId);
            return definition.MaxHealth <= 0 ? 0.0 : (double)character.Health / definition.MaxHealth;
        }

        private int StatusUtility(PlayerState player)
        {
            int total = 0;
            foreach (CharacterState character in player.Characters)
            {
                if (character.IsDefeated)
                {
                    continue;
                }

                foreach (StatusInstance status in character.Statuses)
                {
                    StatusDefinition definition = _catalog.GetStatus(status.Id);
                    int value = definition.PowerPerStack * status.Stacks * status.RemainingRounds;
                    total += definition.Behavior == StatusBehavior.RoundEndDamage ? -value : value;
                }
            }

            return total;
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

        private static int TotalEnergy(PlayerState player)
        {
            int total = 0;
            foreach (CharacterState character in player.Characters)
            {
                total += character.Energy;
            }

            return total;
        }

        private static int DefeatedCount(PlayerState player)
        {
            int count = 0;
            foreach (CharacterState character in player.Characters)
            {
                if (character.IsDefeated)
                {
                    count++;
                }
            }

            return count;
        }

        private static bool ContainsEffect(IReadOnlyList<EffectDefinition> effects, EffectType effectType)
        {
            foreach (EffectDefinition effect in effects)
            {
                if (effect.Type == effectType)
                {
                    return true;
                }
            }

            return false;
        }

        private static void AddReason(ICollection<string> reasons, int amount, string label)
        {
            if (amount > 0)
            {
                reasons.Add($"{amount} {label}");
            }
        }
    }
}
