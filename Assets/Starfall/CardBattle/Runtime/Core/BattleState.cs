using System;
using System.Collections.Generic;

namespace Starfall.CardBattle.Core
{
    public sealed class CardInstance
    {
        public CardInstance(int instanceId, string definitionId)
        {
            InstanceId = instanceId;
            DefinitionId = definitionId ?? throw new ArgumentNullException(nameof(definitionId));
        }

        public int InstanceId { get; }
        public string DefinitionId { get; }

        internal CardInstance DeepCopy()
        {
            return new CardInstance(InstanceId, DefinitionId);
        }
    }

    public sealed class StatusInstance
    {
        public StatusInstance(string id, int stacks, int remainingRounds)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Stacks = stacks;
            RemainingRounds = remainingRounds;
        }

        public string Id { get; }
        public int Stacks { get; internal set; }
        public int RemainingRounds { get; internal set; }

        internal StatusInstance DeepCopy()
        {
            return new StatusInstance(Id, Stacks, RemainingRounds);
        }
    }

    public sealed class CharacterState
    {
        private readonly List<StatusInstance> _statuses = new List<StatusInstance>();

        internal CharacterState(string definitionId, int health, int energy)
        {
            DefinitionId = definitionId;
            Health = health;
            Energy = energy;
        }

        public string DefinitionId { get; }
        public int Health { get; internal set; }
        public int Energy { get; internal set; }
        public bool IsDefeated => Health <= 0;
        public IReadOnlyList<StatusInstance> Statuses => _statuses;

        internal void AddStatus(string statusId, int stacks, int durationRounds, int maxStacks)
        {
            StatusInstance existing = _statuses.Find(status => status.Id == statusId);
            if (existing == null)
            {
                _statuses.Add(new StatusInstance(statusId, Math.Min(stacks, maxStacks), durationRounds));
                return;
            }

            existing.Stacks = Math.Min(maxStacks, existing.Stacks + stacks);
            existing.RemainingRounds = Math.Max(existing.RemainingRounds, durationRounds);
        }

        internal void TickStatuses()
        {
            for (int i = _statuses.Count - 1; i >= 0; i--)
            {
                _statuses[i].RemainingRounds--;
                if (_statuses[i].RemainingRounds <= 0)
                {
                    _statuses.RemoveAt(i);
                }
            }
        }

        internal CharacterState DeepCopy()
        {
            CharacterState copy = new CharacterState(DefinitionId, Health, Energy);
            foreach (StatusInstance status in _statuses)
            {
                copy._statuses.Add(status.DeepCopy());
            }

            return copy;
        }
    }

    public sealed class PlayerState
    {
        private readonly List<CharacterState> _characters = new List<CharacterState>();
        private readonly List<CardInstance> _drawPile = new List<CardInstance>();
        private readonly List<CardInstance> _hand = new List<CardInstance>();
        private readonly List<CardInstance> _discardPile = new List<CardInstance>();

        internal PlayerState(PlayerId id)
        {
            Id = id;
        }

        public PlayerId Id { get; }
        public IReadOnlyList<CharacterState> Characters => _characters;
        public IReadOnlyList<CardInstance> DrawPile => _drawPile;
        public IReadOnlyList<CardInstance> Hand => _hand;
        public IReadOnlyList<CardInstance> DiscardPile => _discardPile;
        public int ActiveCharacterIndex { get; internal set; }
        public int Resources { get; internal set; }
        public bool HasEndedRound { get; internal set; }
        public CharacterState ActiveCharacter => _characters[ActiveCharacterIndex];
        public bool IsDefeated => _characters.TrueForAll(character => character.IsDefeated);

        internal List<CharacterState> MutableCharacters => _characters;
        internal List<CardInstance> MutableDrawPile => _drawPile;
        internal List<CardInstance> MutableHand => _hand;
        internal List<CardInstance> MutableDiscardPile => _discardPile;

        internal CardInstance FindHandCard(int instanceId)
        {
            return _hand.Find(card => card.InstanceId == instanceId);
        }

        internal IReadOnlyList<CardInstance> DrawCards(int count)
        {
            List<CardInstance> drawnCards = new List<CardInstance>();
            for (int i = 0; i < count && _drawPile.Count > 0; i++)
            {
                int topIndex = _drawPile.Count - 1;
                CardInstance card = _drawPile[topIndex];
                _drawPile.RemoveAt(topIndex);
                _hand.Add(card);
                drawnCards.Add(card);
            }

            return drawnCards;
        }

        internal bool SelectNextLivingCharacter()
        {
            for (int i = 0; i < _characters.Count; i++)
            {
                if (!_characters[i].IsDefeated)
                {
                    ActiveCharacterIndex = i;
                    return true;
                }
            }

            return false;
        }

        internal void TickStatuses()
        {
            foreach (CharacterState character in _characters)
            {
                character.TickStatuses();
            }
        }

        internal PlayerState DeepCopy()
        {
            PlayerState copy = new PlayerState(Id)
            {
                ActiveCharacterIndex = ActiveCharacterIndex,
                Resources = Resources,
                HasEndedRound = HasEndedRound
            };

            foreach (CharacterState character in _characters)
            {
                copy._characters.Add(character.DeepCopy());
            }

            CopyCards(_drawPile, copy._drawPile);
            CopyCards(_hand, copy._hand);
            CopyCards(_discardPile, copy._discardPile);
            return copy;
        }

        private static void CopyCards(IEnumerable<CardInstance> source, ICollection<CardInstance> destination)
        {
            foreach (CardInstance card in source)
            {
                destination.Add(card.DeepCopy());
            }
        }
    }

    public sealed class BattleState
    {
        private readonly List<PlayerId> _forcedSwitchPlayers = new List<PlayerId>();

        internal BattleState(PlayerState playerOne, PlayerState playerTwo, uint randomState, PlayerId activePlayer)
        {
            PlayerOne = playerOne;
            PlayerTwo = playerTwo;
            RandomState = randomState;
            ActivePlayer = activePlayer;
            Phase = BattlePhase.Action;
            RoundNumber = 1;
        }

        public PlayerState PlayerOne { get; private set; }
        public PlayerState PlayerTwo { get; private set; }
        public BattlePhase Phase { get; internal set; }
        public int RoundNumber { get; internal set; }
        public int Revision { get; internal set; }
        public uint RandomState { get; internal set; }
        public PlayerId ActivePlayer { get; internal set; }
        public PlayerId? ForcedSwitchPlayer =>
            _forcedSwitchPlayers.Count > 0 ? _forcedSwitchPlayers[0] : (PlayerId?)null;
        public PlayerId? FirstEndedPlayer { get; internal set; }
        public PlayerId? Winner { get; internal set; }
        internal int NextCardInstanceId { get; set; }

        public PlayerState GetPlayer(PlayerId playerId)
        {
            return playerId == PlayerId.One ? PlayerOne : PlayerTwo;
        }

        internal void EnqueueForcedSwitch(PlayerId playerId)
        {
            if (!_forcedSwitchPlayers.Contains(playerId))
            {
                _forcedSwitchPlayers.Add(playerId);
            }
        }

        internal void ResolveForcedSwitch(PlayerId playerId)
        {
            if (_forcedSwitchPlayers.Count == 0 || _forcedSwitchPlayers[0] != playerId)
            {
                throw new InvalidOperationException("The player is not next in the forced switch queue.");
            }

            _forcedSwitchPlayers.RemoveAt(0);
        }

        internal void ClearForcedSwitches()
        {
            _forcedSwitchPlayers.Clear();
        }

        public BattleState DeepCopy()
        {
            BattleState copy = new BattleState(PlayerOne.DeepCopy(), PlayerTwo.DeepCopy(), RandomState, ActivePlayer)
            {
                Phase = Phase,
                RoundNumber = RoundNumber,
                Revision = Revision,
                FirstEndedPlayer = FirstEndedPlayer,
                Winner = Winner,
                NextCardInstanceId = NextCardInstanceId
            };
            copy._forcedSwitchPlayers.AddRange(_forcedSwitchPlayers);
            return copy;
        }
    }
}
