using System;
using System.Collections.Generic;

namespace Starfall.CardBattle.Core
{
    public enum BattleEventType
    {
        CardPlayed,
        SkillUsed,
        CharacterSwitched,
        DamageDealt,
        HealthRestored,
        EnergyGained,
        CardsDrawn,
        StatusApplied,
        StatusExpired,
        CharacterDefeated,
        PlayerEndedRound,
        RoundStarted,
        BattleEnded,
        EnergySpent,
        DeckReshuffled
    }

    public enum BattleEventSourceKind
    {
        None,
        Card,
        Skill,
        Status
    }

    public sealed class BattleEvent
    {
        public BattleEvent(
            BattleEventType type,
            PlayerId? sourcePlayer = null,
            PlayerId? targetPlayer = null,
            string definitionId = "",
            int amount = 0,
            int characterIndex = -1,
            int roundNumber = 0,
            BattleEventSourceKind sourceKind = BattleEventSourceKind.None,
            string sourceDefinitionId = "",
            IReadOnlyList<string> drawnCardDefinitionIds = null)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount));
            }

            Type = type;
            SourcePlayer = sourcePlayer;
            TargetPlayer = targetPlayer;
            DefinitionId = definitionId ?? string.Empty;
            Amount = amount;
            CharacterIndex = characterIndex;
            RoundNumber = roundNumber;
            SourceKind = sourceKind;
            SourceDefinitionId = sourceDefinitionId ?? string.Empty;
            DrawnCardDefinitionIds = new List<string>(drawnCardDefinitionIds ?? Array.Empty<string>());
        }

        public BattleEventType Type { get; }
        public PlayerId? SourcePlayer { get; }
        public PlayerId? TargetPlayer { get; }
        public string DefinitionId { get; }
        public int Amount { get; }
        public int CharacterIndex { get; }
        public int RoundNumber { get; }
        public BattleEventSourceKind SourceKind { get; }
        public string SourceDefinitionId { get; }
        public IReadOnlyList<string> DrawnCardDefinitionIds { get; }
    }
}
