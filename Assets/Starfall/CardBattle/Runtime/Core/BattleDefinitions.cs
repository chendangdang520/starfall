using System;
using System.Collections.Generic;

namespace Starfall.CardBattle.Core
{
    public enum PlayerId
    {
        One = 0,
        Two = 1
    }

    public static class PlayerIdExtensions
    {
        public static PlayerId Opponent(this PlayerId playerId)
        {
            return playerId == PlayerId.One ? PlayerId.Two : PlayerId.One;
        }
    }

    public enum BattlePhase
    {
        NotStarted,
        Action,
        Ended
    }

    public enum EffectType
    {
        Damage,
        Heal,
        GainEnergy,
        ApplyStatus,
        DrawCards
    }

    public enum EffectTarget
    {
        SelfActive = 0,
        OpponentActive = 1,
        SelfSelected = 2,
        OpponentSelected = 3
    }

    public enum BattleTargetRequirement
    {
        None,
        Self,
        Opponent
    }

    public static class BattleTargeting
    {
        public static BattleTargetRequirement GetRequirement(IReadOnlyList<EffectDefinition> effects)
        {
            if (effects == null)
            {
                throw new ArgumentNullException(nameof(effects));
            }

            BattleTargetRequirement requirement = BattleTargetRequirement.None;
            foreach (EffectDefinition effect in effects)
            {
                BattleTargetRequirement effectRequirement;
                switch (effect.Target)
                {
                    case EffectTarget.SelfSelected:
                        effectRequirement = BattleTargetRequirement.Self;
                        break;
                    case EffectTarget.OpponentSelected:
                        effectRequirement = BattleTargetRequirement.Opponent;
                        break;
                    default:
                        continue;
                }

                if (effect.Type == EffectType.DrawCards)
                {
                    throw new ArgumentException("Draw-card effects cannot select a character target.", nameof(effects));
                }

                if (requirement != BattleTargetRequirement.None && requirement != effectRequirement)
                {
                    throw new ArgumentException("An action cannot require both self and opponent targets.", nameof(effects));
                }

                requirement = effectRequirement;
            }

            return requirement;
        }

        public static bool UsesSelectedTarget(EffectTarget target)
        {
            return target == EffectTarget.SelfSelected || target == EffectTarget.OpponentSelected;
        }
    }

    public enum StatusBehavior
    {
        RoundEndDamage,
        RoundEndHealing,
        OutgoingDamageBonus,
        IncomingDamageReduction
    }

    public sealed class StatusDefinition
    {
        public StatusDefinition(string id, StatusBehavior behavior, int powerPerStack, int maxStacks)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("Status id is required.", nameof(id));
            }

            if (powerPerStack <= 0 || maxStacks <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(powerPerStack));
            }

            Id = id;
            Behavior = behavior;
            PowerPerStack = powerPerStack;
            MaxStacks = maxStacks;
        }

        public string Id { get; }
        public StatusBehavior Behavior { get; }
        public int PowerPerStack { get; }
        public int MaxStacks { get; }
    }

    public sealed class EffectDefinition
    {
        public EffectDefinition(
            EffectType type,
            EffectTarget target,
            int amount,
            string statusId = "",
            int durationRounds = 0)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount));
            }

            Type = type;
            Target = target;
            Amount = amount;
            StatusId = statusId ?? string.Empty;
            DurationRounds = durationRounds;
        }

        public EffectType Type { get; }
        public EffectTarget Target { get; }
        public int Amount { get; }
        public string StatusId { get; }
        public int DurationRounds { get; }
    }

    public sealed class SkillDefinition
    {
        public SkillDefinition(
            string id,
            int resourceCost,
            int energyGain,
            IEnumerable<EffectDefinition> effects,
            int energyCost = 0)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("Skill id is required.", nameof(id));
            }

            if (resourceCost < 0 || energyGain < 0 || energyCost < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(resourceCost));
            }

            Id = id;
            ResourceCost = resourceCost;
            EnergyGain = energyGain;
            EnergyCost = energyCost;
            List<EffectDefinition> effectList =
                new List<EffectDefinition>(effects ?? throw new ArgumentNullException(nameof(effects)));
            BattleTargeting.GetRequirement(effectList);
            Effects = effectList;
        }

        public string Id { get; }
        public int ResourceCost { get; }
        public int EnergyGain { get; }
        public int EnergyCost { get; }
        public IReadOnlyList<EffectDefinition> Effects { get; }
    }

    public sealed class CharacterDefinition
    {
        private readonly Dictionary<string, SkillDefinition> _skills;

        public CharacterDefinition(
            string id,
            int maxHealth,
            int maxEnergy,
            IEnumerable<SkillDefinition> skills)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("Character id is required.", nameof(id));
            }

            if (maxHealth <= 0 || maxEnergy < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxHealth));
            }

            Id = id;
            MaxHealth = maxHealth;
            MaxEnergy = maxEnergy;
            _skills = new Dictionary<string, SkillDefinition>(StringComparer.Ordinal);

            foreach (SkillDefinition skill in skills ?? throw new ArgumentNullException(nameof(skills)))
            {
                _skills.Add(skill.Id, skill);
            }
        }

        public string Id { get; }
        public int MaxHealth { get; }
        public int MaxEnergy { get; }
        public IReadOnlyDictionary<string, SkillDefinition> Skills => _skills;

        public SkillDefinition GetSkill(string skillId)
        {
            if (!_skills.TryGetValue(skillId, out SkillDefinition skill))
            {
                throw new KeyNotFoundException($"Unknown skill '{skillId}' for character '{Id}'.");
            }

            return skill;
        }
    }

    public sealed class CardDefinition
    {
        public CardDefinition(
            string id,
            int resourceCost,
            bool isFastAction,
            IEnumerable<EffectDefinition> effects)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("Card id is required.", nameof(id));
            }

            if (resourceCost < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(resourceCost));
            }

            Id = id;
            ResourceCost = resourceCost;
            IsFastAction = isFastAction;
            List<EffectDefinition> effectList =
                new List<EffectDefinition>(effects ?? throw new ArgumentNullException(nameof(effects)));
            BattleTargeting.GetRequirement(effectList);
            Effects = effectList;
        }

        public string Id { get; }
        public int ResourceCost { get; }
        public bool IsFastAction { get; }
        public IReadOnlyList<EffectDefinition> Effects { get; }
    }

    public sealed class BattleCatalog
    {
        private readonly Dictionary<string, CharacterDefinition> _characters =
            new Dictionary<string, CharacterDefinition>(StringComparer.Ordinal);

        private readonly Dictionary<string, CardDefinition> _cards =
            new Dictionary<string, CardDefinition>(StringComparer.Ordinal);

        private readonly Dictionary<string, StatusDefinition> _statuses =
            new Dictionary<string, StatusDefinition>(StringComparer.Ordinal);

        public void AddCharacter(CharacterDefinition definition)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            _characters.Add(definition.Id, definition);
        }

        public void AddCard(CardDefinition definition)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            _cards.Add(definition.Id, definition);
        }

        public void AddStatus(StatusDefinition definition)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            _statuses.Add(definition.Id, definition);
        }

        public CharacterDefinition GetCharacter(string id)
        {
            if (!_characters.TryGetValue(id, out CharacterDefinition definition))
            {
                throw new KeyNotFoundException($"Unknown character '{id}'.");
            }

            return definition;
        }

        public StatusDefinition GetStatus(string id)
        {
            if (!_statuses.TryGetValue(id, out StatusDefinition definition))
            {
                throw new KeyNotFoundException($"Unknown status '{id}'.");
            }

            return definition;
        }

        public CardDefinition GetCard(string id)
        {
            if (!_cards.TryGetValue(id, out CardDefinition definition))
            {
                throw new KeyNotFoundException($"Unknown card '{id}'.");
            }

            return definition;
        }
    }

    public sealed class BattleRules
    {
        public BattleRules(
            int teamSize = 3,
            int deckSize = 30,
            int initialHandSize = 5,
            int cardsDrawnPerRound = 2,
            int resourcesPerRound = 8,
            int switchCost = 1,
            int maxRounds = 20,
            int maxHandSize = 10)
        {
            if (teamSize <= 0 || deckSize <= 0 || initialHandSize < 0 || cardsDrawnPerRound < 0 ||
                resourcesPerRound < 0 || switchCost < 0 || maxRounds <= 0 || maxHandSize <= 0 ||
                initialHandSize > maxHandSize)
            {
                throw new ArgumentOutOfRangeException(nameof(teamSize));
            }

            TeamSize = teamSize;
            DeckSize = deckSize;
            InitialHandSize = initialHandSize;
            CardsDrawnPerRound = cardsDrawnPerRound;
            ResourcesPerRound = resourcesPerRound;
            SwitchCost = switchCost;
            MaxRounds = maxRounds;
            MaxHandSize = maxHandSize;
        }

        public int TeamSize { get; }
        public int DeckSize { get; }
        public int InitialHandSize { get; }
        public int CardsDrawnPerRound { get; }
        public int ResourcesPerRound { get; }
        public int SwitchCost { get; }
        public int MaxRounds { get; }
        public int MaxHandSize { get; }
    }

    public sealed class PlayerLoadout
    {
        public PlayerLoadout(IEnumerable<string> characterIds, IEnumerable<string> deckCardIds)
        {
            CharacterIds = new List<string>(characterIds ?? throw new ArgumentNullException(nameof(characterIds)));
            DeckCardIds = new List<string>(deckCardIds ?? throw new ArgumentNullException(nameof(deckCardIds)));
        }

        public IReadOnlyList<string> CharacterIds { get; }
        public IReadOnlyList<string> DeckCardIds { get; }
    }

    public sealed class BattleSetup
    {
        public BattleSetup(PlayerLoadout playerOne, PlayerLoadout playerTwo, uint randomSeed, PlayerId startingPlayer)
        {
            PlayerOne = playerOne ?? throw new ArgumentNullException(nameof(playerOne));
            PlayerTwo = playerTwo ?? throw new ArgumentNullException(nameof(playerTwo));
            RandomSeed = randomSeed == 0 ? 0xA341316Cu : randomSeed;
            StartingPlayer = startingPlayer;
        }

        public PlayerLoadout PlayerOne { get; }
        public PlayerLoadout PlayerTwo { get; }
        public uint RandomSeed { get; }
        public PlayerId StartingPlayer { get; }
    }
}
