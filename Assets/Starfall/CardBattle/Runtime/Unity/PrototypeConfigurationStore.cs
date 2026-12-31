using System;
using System.Collections.Generic;
using UnityEngine;

namespace Starfall.CardBattle.Unity
{
    public sealed class PrototypeConfiguration
    {
        internal PrototypeConfiguration(int difficulty, IDictionary<string, int> deckCounts)
        {
            Difficulty = difficulty;
            DeckCounts = new Dictionary<string, int>(deckCounts, StringComparer.Ordinal);
        }

        public int Difficulty { get; }
        public IReadOnlyDictionary<string, int> DeckCounts { get; }
    }

    public sealed class PrototypeConfigurationStore
    {
        public const int CurrentVersion = 1;
        public const string DefaultPlayerPrefsKey = "Starfall.CardBattle.PrototypeConfiguration";

        private readonly string _playerPrefsKey;

        [Serializable]
        private sealed class SaveData
        {
            public int version;
            public int difficulty;
            public List<DeckEntry> deck = new List<DeckEntry>();
        }

        [Serializable]
        private sealed class DeckEntry
        {
            public string cardId;
            public int count;
        }

        public PrototypeConfigurationStore(string playerPrefsKey = DefaultPlayerPrefsKey)
        {
            if (string.IsNullOrWhiteSpace(playerPrefsKey))
            {
                throw new ArgumentException("PlayerPrefs key is required.", nameof(playerPrefsKey));
            }

            _playerPrefsKey = playerPrefsKey;
        }

        public void Save(int difficulty, IReadOnlyDictionary<string, int> deckCounts)
        {
            if (deckCounts == null)
            {
                throw new ArgumentNullException(nameof(deckCounts));
            }

            SaveData data = new SaveData
            {
                version = CurrentVersion,
                difficulty = difficulty
            };
            foreach (KeyValuePair<string, int> pair in deckCounts)
            {
                if (pair.Value <= 0)
                {
                    continue;
                }

                data.deck.Add(new DeckEntry
                {
                    cardId = pair.Key,
                    count = pair.Value
                });
            }

            PlayerPrefs.SetString(_playerPrefsKey, JsonUtility.ToJson(data));
            PlayerPrefs.Save();
        }

        public bool TryLoad(
            IEnumerable<string> availableCardIds,
            int requiredDeckSize,
            int minimumDifficulty,
            int maximumDifficulty,
            out PrototypeConfiguration configuration)
        {
            configuration = null;
            if (availableCardIds == null)
            {
                throw new ArgumentNullException(nameof(availableCardIds));
            }

            if (requiredDeckSize <= 0 || minimumDifficulty > maximumDifficulty)
            {
                throw new ArgumentOutOfRangeException(nameof(requiredDeckSize));
            }

            string json = PlayerPrefs.GetString(_playerPrefsKey, string.Empty);
            if (string.IsNullOrWhiteSpace(json))
            {
                return false;
            }

            SaveData data;
            try
            {
                data = JsonUtility.FromJson<SaveData>(json);
            }
            catch (ArgumentException)
            {
                return false;
            }

            if (data == null || data.version != CurrentVersion ||
                data.difficulty < minimumDifficulty || data.difficulty > maximumDifficulty ||
                data.deck == null)
            {
                return false;
            }

            HashSet<string> availableCards = new HashSet<string>(availableCardIds, StringComparer.Ordinal);
            Dictionary<string, int> deckCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            int totalCards = 0;
            foreach (DeckEntry entry in data.deck)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.cardId) || entry.count <= 0 ||
                    !availableCards.Contains(entry.cardId) || deckCounts.ContainsKey(entry.cardId))
                {
                    return false;
                }

                if (entry.count > requiredDeckSize - totalCards)
                {
                    return false;
                }

                deckCounts.Add(entry.cardId, entry.count);
                totalCards += entry.count;
            }

            if (totalCards != requiredDeckSize)
            {
                return false;
            }

            configuration = new PrototypeConfiguration(data.difficulty, deckCounts);
            return true;
        }

        public void Delete()
        {
            PlayerPrefs.DeleteKey(_playerPrefsKey);
            PlayerPrefs.Save();
        }
    }
}
