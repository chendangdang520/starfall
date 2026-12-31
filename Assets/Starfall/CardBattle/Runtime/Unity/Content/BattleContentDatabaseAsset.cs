using System;
using System.Collections.Generic;
using Starfall.CardBattle.Core;
using UnityEngine;

namespace Starfall.CardBattle.Unity.Content
{
    [CreateAssetMenu(fileName = "BattleContentDatabase", menuName = "Starfall Card Battle/Content Database")]
    public sealed class BattleContentDatabaseAsset : ScriptableObject
    {
        public const string SampleResourcePath = "StarfallContent/SampleBattleContent";

        [SerializeField] private BattleRulesAsset rules;
        [SerializeField] private List<StatusDefinitionAsset> statuses = new List<StatusDefinitionAsset>();
        [SerializeField] private List<CharacterDefinitionAsset> characters = new List<CharacterDefinitionAsset>();
        [SerializeField] private List<CardDefinitionAsset> cards = new List<CardDefinitionAsset>();
        [SerializeField] private List<CharacterDefinitionAsset> defaultTeam = new List<CharacterDefinitionAsset>();
        [SerializeField] private List<CardDefinitionAsset> defaultDeck = new List<CardDefinitionAsset>();

        public IReadOnlyList<CardDefinitionAsset> Cards => cards;

        public BattleEngine CreateEngine(out BattleCatalog catalog, out BattleRules coreRules)
        {
            ValidateReferences();
            catalog = new BattleCatalog();
            foreach (StatusDefinitionAsset status in statuses)
            {
                catalog.AddStatus(status.ToCore());
            }

            foreach (CharacterDefinitionAsset character in characters)
            {
                catalog.AddCharacter(character.ToCore());
            }

            foreach (CardDefinitionAsset card in cards)
            {
                catalog.AddCard(card.ToCore());
            }

            coreRules = rules.ToCore();
            return new BattleEngine(catalog, coreRules);
        }

        public PlayerLoadout CreateDefaultLoadout()
        {
            ValidateReferences();
            List<string> characterIds = new List<string>();
            foreach (CharacterDefinitionAsset character in defaultTeam)
            {
                characterIds.Add(character.Id);
            }

            List<string> cardIds = new List<string>();
            foreach (CardDefinitionAsset card in defaultDeck)
            {
                cardIds.Add(card.Id);
            }

            return new PlayerLoadout(characterIds, cardIds);
        }

        public BattleSetup CreateSetup(uint randomSeed, PlayerId startingPlayer = PlayerId.One)
        {
            PlayerLoadout playerOne = CreateDefaultLoadout();
            PlayerLoadout playerTwo = CreateDefaultLoadout();
            return new BattleSetup(playerOne, playerTwo, randomSeed, startingPlayer);
        }

        public string GetStatusDisplayName(string definitionId)
        {
            foreach (StatusDefinitionAsset status in statuses)
            {
                if (status != null && status.Id == definitionId)
                {
                    return status.DisplayName;
                }
            }

            return definitionId;
        }

        public string GetCharacterDisplayName(string definitionId)
        {
            foreach (CharacterDefinitionAsset character in characters)
            {
                if (character != null && character.Id == definitionId)
                {
                    return character.DisplayName;
                }
            }

            return definitionId;
        }

        public string GetSkillDisplayName(string skillId)
        {
            foreach (CharacterDefinitionAsset character in characters)
            {
                if (character == null)
                {
                    continue;
                }

                string displayName = character.GetSkillDisplayName(skillId);
                if (displayName != skillId)
                {
                    return displayName;
                }
            }

            return skillId;
        }

        public string GetCardDisplayName(string definitionId)
        {
            CardDefinitionAsset card = FindCard(definitionId);
            return card == null ? definitionId : card.DisplayName;
        }

        public string GetCardDescription(string definitionId)
        {
            CardDefinitionAsset card = FindCard(definitionId);
            return card == null ? string.Empty : card.Description;
        }

        public void Configure(
            BattleRulesAsset configuredRules,
            IEnumerable<StatusDefinitionAsset> configuredStatuses,
            IEnumerable<CharacterDefinitionAsset> configuredCharacters,
            IEnumerable<CardDefinitionAsset> configuredCards,
            IEnumerable<CharacterDefinitionAsset> configuredDefaultTeam,
            IEnumerable<CardDefinitionAsset> configuredDefaultDeck)
        {
            rules = configuredRules;
            statuses = new List<StatusDefinitionAsset>(configuredStatuses ?? new StatusDefinitionAsset[0]);
            characters = new List<CharacterDefinitionAsset>(configuredCharacters ?? new CharacterDefinitionAsset[0]);
            cards = new List<CardDefinitionAsset>(configuredCards ?? new CardDefinitionAsset[0]);
            defaultTeam = new List<CharacterDefinitionAsset>(configuredDefaultTeam ?? new CharacterDefinitionAsset[0]);
            defaultDeck = new List<CardDefinitionAsset>(configuredDefaultDeck ?? new CardDefinitionAsset[0]);
        }

        private CardDefinitionAsset FindCard(string definitionId)
        {
            foreach (CardDefinitionAsset card in cards)
            {
                if (card != null && card.Id == definitionId)
                {
                    return card;
                }
            }

            return null;
        }

        private void ValidateReferences()
        {
            if (rules == null)
            {
                throw new InvalidOperationException($"Content database '{name}' has no battle rules asset.");
            }

            ValidateList(statuses, "statuses");
            ValidateList(characters, "characters");
            ValidateList(cards, "cards");
            ValidateList(defaultTeam, "default team");
            ValidateList(defaultDeck, "default deck");
        }

        private void ValidateList<T>(IReadOnlyList<T> values, string label) where T : UnityEngine.Object
        {
            if (values == null || values.Count == 0)
            {
                throw new InvalidOperationException($"Content database '{name}' has no {label}.");
            }

            for (int i = 0; i < values.Count; i++)
            {
                if (values[i] == null)
                {
                    throw new InvalidOperationException($"Content database '{name}' has a missing item in {label} at index {i}.");
                }
            }
        }
    }
}
