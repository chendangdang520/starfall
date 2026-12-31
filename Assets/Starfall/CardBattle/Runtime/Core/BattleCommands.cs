using System.Collections.Generic;

namespace Starfall.CardBattle.Core
{
    public enum BattleErrorCode
    {
        None,
        MatchEnded,
        WrongPhase,
        WrongTurn,
        StaleRevision,
        InvalidCommand,
        InvalidTarget,
        InsufficientResources,
        CardNotInHand,
        UnknownDefinition,
        CharacterDefeated,
        InsufficientEnergy
    }

    public readonly struct BattleTarget
    {
        public BattleTarget(PlayerId player, int characterIndex)
        {
            Player = player;
            CharacterIndex = characterIndex;
        }

        public PlayerId Player { get; }
        public int CharacterIndex { get; }
    }

    public abstract class BattleCommand
    {
        protected BattleCommand(PlayerId actor, int expectedRevision)
        {
            Actor = actor;
            ExpectedRevision = expectedRevision;
        }

        public PlayerId Actor { get; }
        public int ExpectedRevision { get; }
    }

    public sealed class PlayCardCommand : BattleCommand
    {
        public PlayCardCommand(PlayerId actor, int expectedRevision, int cardInstanceId)
            : this(actor, expectedRevision, cardInstanceId, null)
        {
        }

        public PlayCardCommand(
            PlayerId actor,
            int expectedRevision,
            int cardInstanceId,
            BattleTarget? target)
            : base(actor, expectedRevision)
        {
            CardInstanceId = cardInstanceId;
            Target = target;
        }

        public int CardInstanceId { get; }
        public BattleTarget? Target { get; }
    }

    public sealed class UseSkillCommand : BattleCommand
    {
        public UseSkillCommand(PlayerId actor, int expectedRevision, string skillId)
            : this(actor, expectedRevision, skillId, null)
        {
        }

        public UseSkillCommand(
            PlayerId actor,
            int expectedRevision,
            string skillId,
            BattleTarget? target)
            : base(actor, expectedRevision)
        {
            SkillId = skillId;
            Target = target;
        }

        public string SkillId { get; }
        public BattleTarget? Target { get; }
    }

    public sealed class SwitchCharacterCommand : BattleCommand
    {
        public SwitchCharacterCommand(PlayerId actor, int expectedRevision, int characterIndex)
            : base(actor, expectedRevision)
        {
            CharacterIndex = characterIndex;
        }

        public int CharacterIndex { get; }
    }

    public sealed class EndRoundCommand : BattleCommand
    {
        public EndRoundCommand(PlayerId actor, int expectedRevision)
            : base(actor, expectedRevision)
        {
        }
    }

    public sealed class CommandResult
    {
        private CommandResult(
            bool succeeded,
            BattleErrorCode errorCode,
            string message,
            IEnumerable<BattleEvent> events)
        {
            Succeeded = succeeded;
            ErrorCode = errorCode;
            Message = message;
            Events = new List<BattleEvent>(events ?? new BattleEvent[0]);
        }

        public bool Succeeded { get; }
        public BattleErrorCode ErrorCode { get; }
        public string Message { get; }
        public IReadOnlyList<BattleEvent> Events { get; }

        public static CommandResult Success(IEnumerable<BattleEvent> events = null)
        {
            return new CommandResult(true, BattleErrorCode.None, string.Empty, events);
        }

        public static CommandResult Failure(BattleErrorCode errorCode, string message)
        {
            return new CommandResult(false, errorCode, message, null);
        }
    }
}
