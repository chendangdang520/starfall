using System.Collections.Generic;
using Starfall.CardBattle.Core;
using UnityEngine;

namespace Starfall.CardBattle.Unity.Content
{
    [CreateAssetMenu(fileName = "Character", menuName = "Starfall Card Battle/Character")]
    public sealed class CharacterDefinitionAsset : ScriptableObject
    {
        [SerializeField] private string id = string.Empty;
        [SerializeField] private string displayName = string.Empty;
        [SerializeField, Min(1)] private int maxHealth = 10;
        [SerializeField, Min(0)] private int maxEnergy = 3;
        [SerializeField] private List<BattleSkillData> skills = new List<BattleSkillData>();

        public string Id => id;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? id : displayName;

        public CharacterDefinition ToCore()
        {
            List<SkillDefinition> coreSkills = new List<SkillDefinition>();
            foreach (BattleSkillData skill in skills)
            {
                if (skill != null)
                {
                    coreSkills.Add(skill.ToCore());
                }
            }

            return new CharacterDefinition(id, maxHealth, maxEnergy, coreSkills);
        }

        public string GetSkillDisplayName(string skillId)
        {
            foreach (BattleSkillData skill in skills)
            {
                if (skill != null && skill.Id == skillId)
                {
                    return skill.DisplayName;
                }
            }

            return skillId;
        }

        public void Configure(
            string definitionId,
            string definitionDisplayName,
            int health,
            int energy,
            IEnumerable<BattleSkillData> definitionSkills)
        {
            id = definitionId ?? string.Empty;
            displayName = definitionDisplayName ?? string.Empty;
            maxHealth = health;
            maxEnergy = energy;
            skills = new List<BattleSkillData>(definitionSkills ?? new BattleSkillData[0]);
        }
    }
}
