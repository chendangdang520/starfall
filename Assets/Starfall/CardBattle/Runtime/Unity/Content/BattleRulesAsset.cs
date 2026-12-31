using Starfall.CardBattle.Core;
using UnityEngine;

namespace Starfall.CardBattle.Unity.Content
{
    [CreateAssetMenu(fileName = "BattleRules", menuName = "Starfall Card Battle/Battle Rules")]
    public sealed class BattleRulesAsset : ScriptableObject
    {
        [SerializeField, Min(1)] private int teamSize = 3;
        [SerializeField, Min(1)] private int deckSize = 30;
        [SerializeField, Min(0)] private int initialHandSize = 5;
        [SerializeField, Min(0)] private int cardsDrawnPerRound = 2;
        [SerializeField, Min(0)] private int resourcesPerRound = 8;
        [SerializeField, Min(0)] private int switchCost = 1;
        [SerializeField, Min(1)] private int maxRounds = 20;
        [SerializeField, Min(1)] private int maxHandSize = 10;

        public BattleRules ToCore()
        {
            return new BattleRules(
                teamSize,
                deckSize,
                initialHandSize,
                cardsDrawnPerRound,
                resourcesPerRound,
                switchCost,
                maxRounds,
                maxHandSize);
        }

        public void Configure(
            int configuredTeamSize,
            int configuredDeckSize,
            int configuredInitialHandSize,
            int configuredCardsDrawnPerRound,
            int configuredResourcesPerRound,
            int configuredSwitchCost,
            int configuredMaxRounds,
            int configuredMaxHandSize = 10)
        {
            teamSize = configuredTeamSize;
            deckSize = configuredDeckSize;
            initialHandSize = configuredInitialHandSize;
            cardsDrawnPerRound = configuredCardsDrawnPerRound;
            resourcesPerRound = configuredResourcesPerRound;
            switchCost = configuredSwitchCost;
            maxRounds = configuredMaxRounds;
            maxHandSize = configuredMaxHandSize;
        }
    }
}
