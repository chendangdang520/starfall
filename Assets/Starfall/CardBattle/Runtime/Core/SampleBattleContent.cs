using System.Collections.Generic;

namespace Starfall.CardBattle.Core
{
    public static class SampleBattleContent
    {
        public const string EmberHeroId = "ember-hero";
        public const string TideHeroId = "tide-hero";
        public const string GaleHeroId = "gale-hero";

        public static BattleEngine CreateEngine(out BattleCatalog catalog)
        {
            catalog = new BattleCatalog();
            catalog.AddStatus(new StatusDefinition("burning", StatusBehavior.RoundEndDamage, 1, 3));
            catalog.AddStatus(new StatusDefinition("regeneration", StatusBehavior.RoundEndHealing, 1, 3));
            catalog.AddStatus(new StatusDefinition("focused", StatusBehavior.OutgoingDamageBonus, 1, 2));
            catalog.AddStatus(new StatusDefinition("guarded", StatusBehavior.IncomingDamageReduction, 1, 2));

            catalog.AddCharacter(new CharacterDefinition(
                EmberHeroId,
                10,
                3,
                new[]
                {
                    new SkillDefinition(
                        "ember-jab",
                        1,
                        1,
                        new[] { new EffectDefinition(EffectType.Damage, EffectTarget.OpponentActive, 2) }),
                    new SkillDefinition(
                        "ember-strike",
                        2,
                        1,
                        new[] { new EffectDefinition(EffectType.Damage, EffectTarget.OpponentActive, 3) }),
                    new SkillDefinition(
                        "ember-burst",
                        3,
                        0,
                        new[] { new EffectDefinition(EffectType.Damage, EffectTarget.OpponentActive, 6) },
                        3)
                }));

            catalog.AddCharacter(new CharacterDefinition(
                TideHeroId,
                12,
                3,
                new[]
                {
                    new SkillDefinition(
                        "tide-splash",
                        1,
                        1,
                        new[] { new EffectDefinition(EffectType.Damage, EffectTarget.OpponentActive, 2) }),
                    new SkillDefinition(
                        "tide-mend",
                        2,
                        1,
                        new[] { new EffectDefinition(EffectType.Heal, EffectTarget.SelfSelected, 3) }),
                    new SkillDefinition(
                        "tide-renewal",
                        3,
                        0,
                        new[]
                        {
                            new EffectDefinition(EffectType.Heal, EffectTarget.SelfSelected, 5),
                            new EffectDefinition(EffectType.ApplyStatus, EffectTarget.SelfSelected, 1, "guarded", 2)
                        },
                        3)
                }));

            catalog.AddCharacter(new CharacterDefinition(
                GaleHeroId,
                9,
                2,
                new[]
                {
                    new SkillDefinition(
                        "gale-jab",
                        1,
                        1,
                        new[] { new EffectDefinition(EffectType.Damage, EffectTarget.OpponentActive, 2) }),
                    new SkillDefinition(
                        "gale-shot",
                        2,
                        1,
                        new[] { new EffectDefinition(EffectType.Damage, EffectTarget.OpponentActive, 3) }),
                    new SkillDefinition(
                        "gale-tempest",
                        2,
                        0,
                        new[]
                        {
                            new EffectDefinition(EffectType.Damage, EffectTarget.OpponentSelected, 4),
                            new EffectDefinition(EffectType.ApplyStatus, EffectTarget.OpponentSelected, 1, "burning", 2)
                        },
                        2)
                }));

            catalog.AddCard(new CardDefinition(
                "spark-card",
                1,
                false,
                new[] { new EffectDefinition(EffectType.Damage, EffectTarget.OpponentSelected, 2) }));
            catalog.AddCard(new CardDefinition(
                "quick-study-card",
                0,
                true,
                new[] { new EffectDefinition(EffectType.DrawCards, EffectTarget.SelfActive, 1) }));
            catalog.AddCard(new CardDefinition(
                "field-ration-card",
                1,
                true,
                new[] { new EffectDefinition(EffectType.Heal, EffectTarget.SelfSelected, 2) }));
            catalog.AddCard(new CardDefinition(
                "burning-sigil-card",
                1,
                true,
                new[] { new EffectDefinition(EffectType.ApplyStatus, EffectTarget.OpponentSelected, 1, "burning", 2) }));
            catalog.AddCard(new CardDefinition(
                "regrowth-charm-card",
                1,
                true,
                new[] { new EffectDefinition(EffectType.ApplyStatus, EffectTarget.SelfSelected, 1, "regeneration", 2) }));
            catalog.AddCard(new CardDefinition(
                "battle-focus-card",
                1,
                true,
                new[] { new EffectDefinition(EffectType.ApplyStatus, EffectTarget.SelfSelected, 1, "focused", 2) }));
            catalog.AddCard(new CardDefinition(
                "guard-stance-card",
                1,
                true,
                new[] { new EffectDefinition(EffectType.ApplyStatus, EffectTarget.SelfSelected, 1, "guarded", 2) }));

            return new BattleEngine(catalog, CreateRules());
        }

        public static BattleRules CreateRules()
        {
            return new BattleRules();
        }

        public static BattleSetup CreateSetup(uint randomSeed = 20261221u)
        {
            List<string> characters = new List<string> { EmberHeroId, TideHeroId, GaleHeroId };
            List<string> deck = new List<string>();
            AddCopies(deck, "spark-card", 6);
            AddCopies(deck, "quick-study-card", 5);
            AddCopies(deck, "field-ration-card", 5);
            AddCopies(deck, "burning-sigil-card", 4);
            AddCopies(deck, "regrowth-charm-card", 3);
            AddCopies(deck, "battle-focus-card", 3);
            AddCopies(deck, "guard-stance-card", 4);

            return new BattleSetup(
                new PlayerLoadout(characters, deck),
                new PlayerLoadout(characters, deck),
                randomSeed,
                PlayerId.One);
        }

        private static void AddCopies(ICollection<string> deck, string cardId, int count)
        {
            for (int i = 0; i < count; i++)
            {
                deck.Add(cardId);
            }
        }

        public static string GetStatusName(string statusId)
        {
            switch (statusId)
            {
                case "burning":
                    return "燃烧";
                case "regeneration":
                    return "再生";
                case "focused":
                    return "专注";
                case "guarded":
                    return "守护";
                default:
                    return statusId;
            }
        }

        public static string GetCharacterName(string definitionId)
        {
            switch (definitionId)
            {
                case EmberHeroId:
                    return "余烬骑士";
                case TideHeroId:
                    return "潮汐守卫";
                case GaleHeroId:
                    return "疾风游侠";
                default:
                    return definitionId;
            }
        }

        public static string GetSkillName(string skillId)
        {
            switch (skillId)
            {
                case "ember-jab":
                    return "炽焰突刺";
                case "ember-strike":
                    return "烈焰重击";
                case "ember-burst":
                    return "余烬爆发";
                case "tide-splash":
                    return "潮汐冲击";
                case "tide-mend":
                    return "潮汐愈合";
                case "tide-renewal":
                    return "潮生守护";
                case "gale-jab":
                    return "疾风突刺";
                case "gale-shot":
                    return "疾风射击";
                case "gale-tempest":
                    return "风暴箭雨";
                default:
                    return skillId;
            }
        }

        public static string GetCardName(string definitionId)
        {
            switch (definitionId)
            {
                case "spark-card":
                    return "火花";
                case "quick-study-card":
                    return "快速研习";
                case "field-ration-card":
                    return "战地口粮";
                case "burning-sigil-card":
                    return "燃烧印记";
                case "regrowth-charm-card":
                    return "再生护符";
                case "battle-focus-card":
                    return "战斗专注";
                case "guard-stance-card":
                    return "防御姿态";
                default:
                    return definitionId;
            }
        }

        public static string GetCardDescription(string definitionId)
        {
            switch (definitionId)
            {
                case "spark-card":
                    return "对指定敌方角色造成 2 点伤害\n战斗行动";
                case "quick-study-card":
                    return "抽取 1 张卡牌\n快速行动";
                case "field-ration-card":
                    return "为指定己方角色恢复 2 点生命\n快速行动";
                case "burning-sigil-card":
                    return "对指定敌方角色施加 2 回合燃烧\n快速行动";
                case "regrowth-charm-card":
                    return "为指定己方角色施加 2 回合再生\n快速行动";
                case "battle-focus-card":
                    return "使指定己方角色造成的伤害提高 1 点\n快速行动";
                case "guard-stance-card":
                    return "使指定己方角色受到的伤害降低 1 点\n快速行动";
                default:
                    return string.Empty;
            }
        }
    }
}
