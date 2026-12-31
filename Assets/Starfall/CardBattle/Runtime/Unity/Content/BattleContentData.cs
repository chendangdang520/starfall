using System;
using System.Collections.Generic;
using Starfall.CardBattle.Core;
using UnityEngine;

namespace Starfall.CardBattle.Unity.Content
{
    [Serializable]
    public sealed class BattleEffectData
    {
        [SerializeField] private EffectType type;
        [SerializeField] private EffectTarget target;
        [SerializeField, Min(0)] private int amount;
        [SerializeField] private string statusId = string.Empty;
        [SerializeField, Min(0)] private int durationRounds;

        public BattleEffectData()
        {
        }

        public BattleEffectData(
            EffectType type,
            EffectTarget target,
            int amount,
            string statusId = "",
            int durationRounds = 0)
        {
            this.type = type;
            this.target = target;
            this.amount = amount;
            this.statusId = statusId ?? string.Empty;
            this.durationRounds = durationRounds;
        }

        public EffectDefinition ToCore()
        {
            return new EffectDefinition(type, target, amount, statusId, durationRounds);
        }
    }

    [Serializable]
    public sealed class BattleSkillData
    {
        [SerializeField] private string id = string.Empty;
        [SerializeField] private string displayName = string.Empty;
        [SerializeField, Min(0)] private int resourceCost;
        [SerializeField, Min(0)] private int energyGain;
        [SerializeField, Min(0)] private int energyCost;
        [SerializeField] private List<BattleEffectData> effects = new List<BattleEffectData>();

        public BattleSkillData()
        {
        }

        public BattleSkillData(
            string id,
            string displayName,
            int resourceCost,
            int energyGain,
            IEnumerable<BattleEffectData> effects,
            int energyCost = 0)
        {
            this.id = id ?? string.Empty;
            this.displayName = displayName ?? string.Empty;
            this.resourceCost = resourceCost;
            this.energyGain = energyGain;
            this.energyCost = energyCost;
            this.effects = new List<BattleEffectData>(effects ?? new BattleEffectData[0]);
        }

        public string Id => id;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? id : displayName;

        public SkillDefinition ToCore()
        {
            List<EffectDefinition> coreEffects = new List<EffectDefinition>();
            foreach (BattleEffectData effect in effects)
            {
                if (effect != null)
                {
                    coreEffects.Add(effect.ToCore());
                }
            }

            return new SkillDefinition(id, resourceCost, energyGain, coreEffects, energyCost);
        }
    }
}
