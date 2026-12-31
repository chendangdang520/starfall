using System.Collections.Generic;
using Starfall.CardBattle.Core;
using Starfall.CardBattle.Unity.Content;
using UnityEditor;
using UnityEngine;

namespace Starfall.CardBattle.Editor
{
    public static class SampleContentAssetGenerator
    {
        private const string Root = "Assets/Starfall/CardBattle/Resources/StarfallContent";
        private const string StatusFolder = Root + "/Statuses";
        private const string CharacterFolder = Root + "/Characters";
        private const string CardFolder = Root + "/Cards";

        [MenuItem("Tools/Starfall Card Battle/Generate Sample Content")]
        public static void Generate()
        {
            EnsureFolder(StatusFolder);
            EnsureFolder(CharacterFolder);
            EnsureFolder(CardFolder);

            BattleRulesAsset rules = LoadOrCreate<BattleRulesAsset>(Root + "/DefaultBattleRules.asset");
            rules.Configure(3, 30, 5, 2, 8, 1, 20, 10);

            StatusDefinitionAsset burning = CreateStatus(
                StatusFolder + "/Burning.asset",
                "burning",
                "燃烧",
                StatusBehavior.RoundEndDamage,
                1,
                3);
            StatusDefinitionAsset regeneration = CreateStatus(
                StatusFolder + "/Regeneration.asset",
                "regeneration",
                "再生",
                StatusBehavior.RoundEndHealing,
                1,
                3);
            StatusDefinitionAsset focused = CreateStatus(
                StatusFolder + "/Focused.asset",
                "focused",
                "专注",
                StatusBehavior.OutgoingDamageBonus,
                1,
                2);
            StatusDefinitionAsset guarded = CreateStatus(
                StatusFolder + "/Guarded.asset",
                "guarded",
                "守护",
                StatusBehavior.IncomingDamageReduction,
                1,
                2);

            CharacterDefinitionAsset ember = CreateCharacter(
                CharacterFolder + "/EmberKnight.asset",
                SampleBattleContent.EmberHeroId,
                "余烬骑士",
                10,
                3,
                new[]
                {
                    new BattleSkillData(
                        "ember-jab",
                        "炽焰突刺",
                        1,
                        1,
                        new[] { new BattleEffectData(EffectType.Damage, EffectTarget.OpponentActive, 2) }),
                    new BattleSkillData(
                        "ember-strike",
                        "烈焰重击",
                        2,
                        1,
                        new[] { new BattleEffectData(EffectType.Damage, EffectTarget.OpponentActive, 3) }),
                    new BattleSkillData(
                        "ember-burst",
                        "余烬爆发",
                        3,
                        0,
                        new[] { new BattleEffectData(EffectType.Damage, EffectTarget.OpponentActive, 6) },
                        3)
                });
            CharacterDefinitionAsset tide = CreateCharacter(
                CharacterFolder + "/TideGuardian.asset",
                SampleBattleContent.TideHeroId,
                "潮汐守卫",
                12,
                3,
                new[]
                {
                    new BattleSkillData(
                        "tide-splash",
                        "潮汐冲击",
                        1,
                        1,
                        new[] { new BattleEffectData(EffectType.Damage, EffectTarget.OpponentActive, 2) }),
                    new BattleSkillData(
                        "tide-mend",
                        "潮汐愈合",
                        2,
                        1,
                        new[] { new BattleEffectData(EffectType.Heal, EffectTarget.SelfSelected, 3) }),
                    new BattleSkillData(
                        "tide-renewal",
                        "潮生守护",
                        3,
                        0,
                        new[]
                        {
                            new BattleEffectData(EffectType.Heal, EffectTarget.SelfSelected, 5),
                            new BattleEffectData(EffectType.ApplyStatus, EffectTarget.SelfSelected, 1, "guarded", 2)
                        },
                        3)
                });
            CharacterDefinitionAsset gale = CreateCharacter(
                CharacterFolder + "/GaleRanger.asset",
                SampleBattleContent.GaleHeroId,
                "疾风游侠",
                9,
                2,
                new[]
                {
                    new BattleSkillData(
                        "gale-jab",
                        "疾风突刺",
                        1,
                        1,
                        new[] { new BattleEffectData(EffectType.Damage, EffectTarget.OpponentActive, 2) }),
                    new BattleSkillData(
                        "gale-shot",
                        "疾风射击",
                        2,
                        1,
                        new[] { new BattleEffectData(EffectType.Damage, EffectTarget.OpponentActive, 3) }),
                    new BattleSkillData(
                        "gale-tempest",
                        "风暴箭雨",
                        2,
                        0,
                        new[]
                        {
                            new BattleEffectData(EffectType.Damage, EffectTarget.OpponentSelected, 4),
                            new BattleEffectData(EffectType.ApplyStatus, EffectTarget.OpponentSelected, 1, "burning", 2)
                        },
                        2)
                });

            CardDefinitionAsset spark = CreateCard(
                CardFolder + "/Spark.asset",
                "spark-card",
                "火花",
                "对指定敌方角色造成 2 点伤害\n战斗行动",
                1,
                false,
                new BattleEffectData(EffectType.Damage, EffectTarget.OpponentSelected, 2));
            CardDefinitionAsset quickStudy = CreateCard(
                CardFolder + "/QuickStudy.asset",
                "quick-study-card",
                "快速研习",
                "抽取 1 张卡牌\n快速行动",
                0,
                true,
                new BattleEffectData(EffectType.DrawCards, EffectTarget.SelfActive, 1));
            CardDefinitionAsset fieldRation = CreateCard(
                CardFolder + "/FieldRation.asset",
                "field-ration-card",
                "战地口粮",
                "为指定己方角色恢复 2 点生命\n快速行动",
                1,
                true,
                new BattleEffectData(EffectType.Heal, EffectTarget.SelfSelected, 2));
            CardDefinitionAsset burningSigil = CreateCard(
                CardFolder + "/BurningSigil.asset",
                "burning-sigil-card",
                "燃烧印记",
                "对指定敌方角色施加 2 回合燃烧\n快速行动",
                1,
                true,
                new BattleEffectData(EffectType.ApplyStatus, EffectTarget.OpponentSelected, 1, "burning", 2));
            CardDefinitionAsset regrowthCharm = CreateCard(
                CardFolder + "/RegrowthCharm.asset",
                "regrowth-charm-card",
                "再生护符",
                "为指定己方角色施加 2 回合再生\n快速行动",
                1,
                true,
                new BattleEffectData(EffectType.ApplyStatus, EffectTarget.SelfSelected, 1, "regeneration", 2));
            CardDefinitionAsset battleFocus = CreateCard(
                CardFolder + "/BattleFocus.asset",
                "battle-focus-card",
                "战斗专注",
                "使指定己方角色造成的伤害提高 1 点\n快速行动",
                1,
                true,
                new BattleEffectData(EffectType.ApplyStatus, EffectTarget.SelfSelected, 1, "focused", 2));
            CardDefinitionAsset guardStance = CreateCard(
                CardFolder + "/GuardStance.asset",
                "guard-stance-card",
                "防御姿态",
                "使指定己方角色受到的伤害降低 1 点\n快速行动",
                1,
                true,
                new BattleEffectData(EffectType.ApplyStatus, EffectTarget.SelfSelected, 1, "guarded", 2));

            List<StatusDefinitionAsset> statuses = new List<StatusDefinitionAsset>
            {
                burning,
                regeneration,
                focused,
                guarded
            };
            List<CharacterDefinitionAsset> characters = new List<CharacterDefinitionAsset> { ember, tide, gale };
            List<CardDefinitionAsset> cards = new List<CardDefinitionAsset>
            {
                spark,
                quickStudy,
                fieldRation,
                burningSigil,
                regrowthCharm,
                battleFocus,
                guardStance
            };
            List<CardDefinitionAsset> deck = new List<CardDefinitionAsset>();
            AddCopies(deck, spark, 6);
            AddCopies(deck, quickStudy, 5);
            AddCopies(deck, fieldRation, 5);
            AddCopies(deck, burningSigil, 4);
            AddCopies(deck, regrowthCharm, 3);
            AddCopies(deck, battleFocus, 3);
            AddCopies(deck, guardStance, 4);

            BattleContentDatabaseAsset database = LoadOrCreate<BattleContentDatabaseAsset>(
                Root + "/SampleBattleContent.asset");
            database.Configure(rules, statuses, characters, cards, characters, deck);

            MarkDirty(
                rules,
                burning,
                regeneration,
                focused,
                guarded,
                ember,
                tide,
                gale,
                spark,
                quickStudy,
                fieldRation,
                burningSigil,
                regrowthCharm,
                battleFocus,
                guardStance,
                database);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = database;

            BattleContentDatabaseAsset runtimeDatabase = Resources.Load<BattleContentDatabaseAsset>(
                BattleContentDatabaseAsset.SampleResourcePath);
            if (runtimeDatabase == null)
            {
                Debug.LogError(
                    $"Generated content at {Root}, but Resources.Load could not resolve " +
                    $"'{BattleContentDatabaseAsset.SampleResourcePath}'.",
                    database);
            }
            else
            {
                Debug.Log(
                    $"Generated data-driven sample content at {Root}. Runtime resource validation succeeded.",
                    runtimeDatabase);
            }
        }

        private static StatusDefinitionAsset CreateStatus(
            string path,
            string id,
            string displayName,
            StatusBehavior behavior,
            int powerPerStack,
            int maxStacks)
        {
            StatusDefinitionAsset asset = LoadOrCreate<StatusDefinitionAsset>(path);
            asset.Configure(id, displayName, behavior, powerPerStack, maxStacks);
            return asset;
        }

        private static CharacterDefinitionAsset CreateCharacter(
            string path,
            string id,
            string displayName,
            int maxHealth,
            int maxEnergy,
            IEnumerable<BattleSkillData> skills)
        {
            CharacterDefinitionAsset asset = LoadOrCreate<CharacterDefinitionAsset>(path);
            asset.Configure(id, displayName, maxHealth, maxEnergy, skills);
            return asset;
        }

        private static CardDefinitionAsset CreateCard(
            string path,
            string id,
            string displayName,
            string description,
            int cost,
            bool isFastAction,
            BattleEffectData effect)
        {
            CardDefinitionAsset asset = LoadOrCreate<CardDefinitionAsset>(path);
            asset.Configure(id, displayName, description, cost, isFastAction, new[] { effect });
            return asset;
        }

        private static void AddCopies(ICollection<CardDefinitionAsset> deck, CardDefinitionAsset card, int count)
        {
            for (int i = 0; i < count; i++)
            {
                deck.Add(card);
            }
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
            {
                return asset;
            }

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            int separator = path.LastIndexOf('/');
            string parent = path.Substring(0, separator);
            string name = path.Substring(separator + 1);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        private static void MarkDirty(params Object[] assets)
        {
            foreach (Object asset in assets)
            {
                EditorUtility.SetDirty(asset);
            }
        }
    }
}
