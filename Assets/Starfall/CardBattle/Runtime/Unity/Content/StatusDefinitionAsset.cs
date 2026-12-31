using Starfall.CardBattle.Core;
using UnityEngine;

namespace Starfall.CardBattle.Unity.Content
{
    [CreateAssetMenu(fileName = "Status", menuName = "Starfall Card Battle/Status")]
    public sealed class StatusDefinitionAsset : ScriptableObject
    {
        [SerializeField] private string id = string.Empty;
        [SerializeField] private string displayName = string.Empty;
        [SerializeField] private StatusBehavior behavior;
        [SerializeField, Min(1)] private int powerPerStack = 1;
        [SerializeField, Min(1)] private int maxStacks = 1;

        public string Id => id;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? id : displayName;

        public StatusDefinition ToCore()
        {
            return new StatusDefinition(id, behavior, powerPerStack, maxStacks);
        }

        public void Configure(
            string definitionId,
            string definitionDisplayName,
            StatusBehavior definitionBehavior,
            int definitionPowerPerStack,
            int definitionMaxStacks)
        {
            id = definitionId ?? string.Empty;
            displayName = definitionDisplayName ?? string.Empty;
            behavior = definitionBehavior;
            powerPerStack = definitionPowerPerStack;
            maxStacks = definitionMaxStacks;
        }
    }
}
