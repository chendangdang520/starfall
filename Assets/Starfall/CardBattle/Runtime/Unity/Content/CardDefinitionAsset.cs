using System.Collections.Generic;
using Starfall.CardBattle.Core;
using UnityEngine;

namespace Starfall.CardBattle.Unity.Content
{
    [CreateAssetMenu(fileName = "Card", menuName = "Starfall Card Battle/Card")]
    public sealed class CardDefinitionAsset : ScriptableObject
    {
        [SerializeField] private string id = string.Empty;
        [SerializeField] private string displayName = string.Empty;
        [SerializeField, TextArea(2, 5)] private string description = string.Empty;
        [SerializeField, Min(0)] private int resourceCost;
        [SerializeField] private bool isFastAction;
        [SerializeField] private List<BattleEffectData> effects = new List<BattleEffectData>();

        public string Id => id;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? id : displayName;
        public string Description => description;

        public CardDefinition ToCore()
        {
            List<EffectDefinition> coreEffects = new List<EffectDefinition>();
            foreach (BattleEffectData effect in effects)
            {
                if (effect != null)
                {
                    coreEffects.Add(effect.ToCore());
                }
            }

            return new CardDefinition(id, resourceCost, isFastAction, coreEffects);
        }

        public void Configure(
            string definitionId,
            string definitionDisplayName,
            string definitionDescription,
            int cost,
            bool fastAction,
            IEnumerable<BattleEffectData> definitionEffects)
        {
            id = definitionId ?? string.Empty;
            displayName = definitionDisplayName ?? string.Empty;
            description = definitionDescription ?? string.Empty;
            resourceCost = cost;
            isFastAction = fastAction;
            effects = new List<BattleEffectData>(definitionEffects ?? new BattleEffectData[0]);
        }
    }
}
