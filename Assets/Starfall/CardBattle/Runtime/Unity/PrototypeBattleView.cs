using System.Collections.Generic;
using Starfall.CardBattle.Core;
using Starfall.CardBattle.Unity.Content;
using UnityEngine;

namespace Starfall.CardBattle.Unity
{
    [DefaultExecutionOrder(-1000)]
    public sealed class PrototypeBattleView : MonoBehaviour
    {
        private enum PrototypeScreen
        {
            MainMenu,
            DeckBuilder,
            SimulationLab,
            Battle,
            Result
        }

        private enum PrototypeAiDifficulty
        {
            Easy,
            Normal,
            Hard
        }

        private enum PendingTargetAction
        {
            None,
            Card,
            Skill
        }

        private const float ReferenceWidth = 1440f;
        private const float ReferenceHeight = 900f;
        private const float AiActionDelay = 0.7f;

        private readonly List<string> _battleLog = new List<string>();
        private readonly List<string> _availableCardIds = new List<string>();
        private readonly Dictionary<string, int> _deckCounts = new Dictionary<string, int>();
        private readonly PrototypeConfigurationStore _configurationStore = new PrototypeConfigurationStore();
        private BattleCatalog _catalog;
        private BattleRules _rules;
        private BattleEngine _engine;
        private BattleState _state;
        private BattleContentDatabaseAsset _contentDatabase;
        private UtilityBattleAi _ai;
        private BattleSimulationBatchResult _simulationResult;
        private PrototypeScreen _screen;
        private PrototypeAiDifficulty _difficulty = PrototypeAiDifficulty.Normal;
        private PendingTargetAction _pendingTargetAction;
        private BattleTargetRequirement _pendingTargetRequirement;
        private PlayerId _pendingActor;
        private int _pendingRevision;
        private int _pendingCardInstanceId;
        private string _pendingSkillId = string.Empty;
        private string _pendingActionLabel = string.Empty;
        private bool _aiEnabled = true;
        private float _aiActionTimer;
        private Vector2 _handScroll;
        private Vector2 _logScroll;
        private Vector2 _deckScroll;
        private Vector2 _simulationScroll;
        private GUIStyle _titleStyle;
        private GUIStyle _headingStyle;
        private GUIStyle _centerStyle;
        private GUIStyle _cardStyle;
        private GUIStyle _smallStyle;

        private void Awake()
        {
            ResetBattle();
            InitializeDeckConfiguration();
            _screen = PrototypeScreen.MainMenu;
        }

        private void OnEnable()
        {
            if (_state != null)
            {
                return;
            }

            ResetBattle();
            InitializeDeckConfiguration();
            _screen = PrototypeScreen.MainMenu;
        }

        private static BattleContentDatabaseAsset LoadContentDatabase()
        {
            BattleContentDatabaseAsset database = Resources.Load<BattleContentDatabaseAsset>(
                BattleContentDatabaseAsset.SampleResourcePath);
            if (database != null)
            {
                return database;
            }

            BattleContentDatabaseAsset[] candidates = Resources.LoadAll<BattleContentDatabaseAsset>(string.Empty);
            foreach (BattleContentDatabaseAsset candidate in candidates)
            {
                if (candidate != null && candidate.name == "SampleBattleContent")
                {
                    return candidate;
                }
            }

            return candidates.Length > 0 ? candidates[0] : null;
        }

        private void ResetBattle()
        {
            ClearPendingTarget();
            _contentDatabase = LoadContentDatabase();

            BattleSetup defaultSetup;
            if (_contentDatabase != null)
            {
                _engine = _contentDatabase.CreateEngine(out _catalog, out _rules);
                defaultSetup = _contentDatabase.CreateSetup(20261221u);
            }
            else
            {
                _engine = SampleBattleContent.CreateEngine(out _catalog);
                _rules = SampleBattleContent.CreateRules();
                defaultSetup = SampleBattleContent.CreateSetup();
            }

            PlayerLoadout playerLoadout = defaultSetup.PlayerOne;
            if (DeckCardCount() == _rules.DeckSize)
            {
                playerLoadout = new PlayerLoadout(defaultSetup.PlayerOne.CharacterIds, ExpandPlayerDeck());
            }

            BattleSetup setup = new BattleSetup(
                playerLoadout,
                defaultSetup.PlayerTwo,
                defaultSetup.RandomSeed,
                defaultSetup.StartingPlayer);
            _state = _engine.CreateMatch(setup);
            _ai = new UtilityBattleAi(_catalog, _rules, CreateDifficultyWeights());
            _battleLog.Clear();
            _battleLog.Add(_contentDatabase == null
                ? "未找到内容数据库，已使用内置备用数据。"
                : "已从资源目录加载数据驱动内容。");
            _battleLog.Add(_aiEnabled
                ? "战斗开始，玩家一将迎战效用型 AI。"
                : "战斗开始，当前为双人轮流操作模式。");
            _handScroll = Vector2.zero;
            _logScroll = Vector2.zero;
            _aiActionTimer = AiActionDelay;
        }

        private void Update()
        {
            if (_screen != PrototypeScreen.Battle || !_aiEnabled || _state == null ||
                _state.Phase != BattlePhase.Action ||
                (_state.ForcedSwitchPlayer ?? _state.ActivePlayer) != PlayerId.Two)
            {
                _aiActionTimer = AiActionDelay;
                return;
            }

            _aiActionTimer -= Time.unscaledDeltaTime;
            if (_aiActionTimer <= 0f)
            {
                PerformAiAction();
                _aiActionTimer = AiActionDelay;
            }
        }

        private void OnGUI()
        {
            EnsureStyles();

            float scale = Mathf.Max(0.6f, Mathf.Min(Screen.width / ReferenceWidth, Screen.height / ReferenceHeight));
            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            float width = Screen.width / scale;
            float height = Screen.height / scale;
            DrawBackground(new Rect(0f, 0f, width, height), new Color(0.035f, 0.055f, 0.09f));
            switch (_screen)
            {
                case PrototypeScreen.MainMenu:
                    DrawMainMenu(width, height);
                    break;
                case PrototypeScreen.DeckBuilder:
                    DrawDeckBuilder(width, height);
                    break;
                case PrototypeScreen.SimulationLab:
                    DrawSimulationLab(width, height);
                    break;
                case PrototypeScreen.Result:
                    DrawResultScreen(width, height);
                    break;
                default:
                    DrawBattleScreen(width, height);
                    break;
            }

            GUI.matrix = previousMatrix;
        }

        private void DrawBattleScreen(float width, float height)
        {
            DrawHeader(width);
            float boardTop = 82f;
            float handHeight = 245f;
            float boardHeight = Mathf.Max(410f, height - boardTop - handHeight - 16f);
            float sideWidth = 350f;
            float gap = 16f;

            DrawPlayerPanel(
                new Rect(gap, boardTop, sideWidth, boardHeight),
                _state.PlayerOne,
                "玩家一",
                new Color(0.12f, 0.32f, 0.48f));
            DrawCenterPanel(
                new Rect(sideWidth + gap * 2f, boardTop, width - sideWidth * 2f - gap * 4f, boardHeight));
            DrawPlayerPanel(
                new Rect(width - sideWidth - gap, boardTop, sideWidth, boardHeight),
                _state.PlayerTwo,
                "玩家二",
                new Color(0.45f, 0.18f, 0.24f));
            DrawHandPanel(new Rect(gap, boardTop + boardHeight + gap, width - gap * 2f, handHeight - gap * 2f));
        }

        private void EnsureStyles()
        {
            if (_titleStyle != null)
            {
                return;
            }

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 28,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = new Color(0.95f, 0.88f, 0.62f) }
            };
            _headingStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };
            _centerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                normal = { textColor = new Color(0.9f, 0.93f, 1f) }
            };
            _cardStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 14,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                padding = new RectOffset(10, 10, 8, 8)
            };
            _smallStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                wordWrap = true,
                normal = { textColor = new Color(0.78f, 0.83f, 0.92f) }
            };
        }

        private void DrawMainMenu(float width, float height)
        {
            GUIStyle menuTitle = new GUIStyle(_titleStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 42
            };
            GUI.Label(new Rect(0f, 70f, width, 70f), "星陨卡牌对战", menuTitle);
            GUI.Label(
                new Rect(0f, 138f, width, 44f),
                "数据驱动的回合制策略卡牌游戏原型",
                _centerStyle);

            float panelWidth = 580f;
            float panelHeight = 590f;
            GUILayout.BeginArea(
                new Rect((width - panelWidth) * 0.5f, (height - panelHeight) * 0.5f + 55f, panelWidth, panelHeight),
                GUI.skin.box);
            GUILayout.Space(22f);
            GUILayout.Label("PVE 挑战", _headingStyle, GUILayout.Height(42f));
            GUILayout.Label("选择电脑难度", _centerStyle, GUILayout.Height(32f));
            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            DrawDifficultyButton(PrototypeAiDifficulty.Easy);
            DrawDifficultyButton(PrototypeAiDifficulty.Normal);
            DrawDifficultyButton(PrototypeAiDifficulty.Hard);
            GUILayout.EndHorizontal();
            GUILayout.Space(18f);

            int deckCount = DeckCardCount();
            GUILayout.Label($"当前牌组：{deckCount}/{_rules.DeckSize} 张", _centerStyle, GUILayout.Height(34f));
            GUI.enabled = deckCount == _rules.DeckSize;
            if (GUILayout.Button("开始 PVE 对战", _cardStyle, GUILayout.Height(68f)))
            {
                StartPveBattle();
            }

            GUI.enabled = true;
            GUILayout.Space(12f);
            if (GUILayout.Button("牌组编辑", _cardStyle, GUILayout.Height(58f)))
            {
                _screen = PrototypeScreen.DeckBuilder;
            }

            GUILayout.Space(10f);
            GUI.enabled = deckCount == _rules.DeckSize;
            if (GUILayout.Button("模拟实验室", _cardStyle, GUILayout.Height(52f)))
            {
                _screen = PrototypeScreen.SimulationLab;
            }

            GUI.enabled = true;
            GUILayout.Space(14f);
            GUILayout.Label(
                "编辑合法牌组、挑战效用型 AI，或运行可复现的 AI 对战平衡实验。",
                _smallStyle,
                GUILayout.Height(60f));
            GUILayout.EndArea();
        }

        private void DrawDifficultyButton(PrototypeAiDifficulty difficulty)
        {
            Color previous = GUI.backgroundColor;
            GUI.backgroundColor = _difficulty == difficulty
                ? new Color(0.92f, 0.69f, 0.25f)
                : new Color(0.32f, 0.42f, 0.58f);
            if (GUILayout.Button(DifficultyLabel(difficulty), GUILayout.Height(46f)))
            {
                _difficulty = difficulty;
                SaveConfigurationIfValid();
            }

            GUI.backgroundColor = previous;
        }

        private void DrawDeckBuilder(float width, float height)
        {
            GUIStyle deckTitle = new GUIStyle(_titleStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 36
            };
            GUI.Label(new Rect(0f, 28f, width, 62f), "牌组编辑", deckTitle);

            float panelWidth = Mathf.Min(920f, width - 80f);
            GUILayout.BeginArea(
                new Rect((width - panelWidth) * 0.5f, 100f, panelWidth, height - 130f),
                GUI.skin.box);
            GUILayout.Label($"请选择恰好 {_rules.DeckSize} 张卡牌", _centerStyle, GUILayout.Height(32f));
            _deckScroll = GUILayout.BeginScrollView(_deckScroll, GUI.skin.box);
            foreach (string cardId in _availableCardIds)
            {
                int count = _deckCounts.TryGetValue(cardId, out int value) ? value : 0;
                GUILayout.BeginHorizontal(GUI.skin.box, GUILayout.Height(76f));
                GUILayout.BeginVertical(GUILayout.Width(panelWidth - 260f));
                GUILayout.Label(CardName(cardId), _headingStyle, GUILayout.Height(28f));
                GUILayout.Label(CardDescription(cardId).Replace("\n", " · "), _smallStyle, GUILayout.Height(34f));
                GUILayout.EndVertical();

                GUI.enabled = count > 0;
                if (GUILayout.Button("-", GUILayout.Width(54f), GUILayout.Height(48f)))
                {
                    _deckCounts[cardId] = count - 1;
                    SaveConfigurationIfValid();
                }

                GUI.enabled = true;
                GUILayout.Label(count.ToString(), _headingStyle, GUILayout.Width(48f), GUILayout.Height(48f));
                GUI.enabled = DeckCardCount() < _rules.DeckSize;
                if (GUILayout.Button("+", GUILayout.Width(54f), GUILayout.Height(48f)))
                {
                    _deckCounts[cardId] = count + 1;
                    SaveConfigurationIfValid();
                }

                GUI.enabled = true;
                GUILayout.EndHorizontal();
                GUILayout.Space(5f);
            }

            GUILayout.EndScrollView();
            int deckCount = DeckCardCount();
            GUILayout.Label(
                deckCount == _rules.DeckSize
                    ? $"牌组合法：{_rules.DeckSize}/{_rules.DeckSize}"
                    : $"牌组未完成：{deckCount}/{_rules.DeckSize}",
                _headingStyle,
                GUILayout.Height(38f));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("恢复默认", GUILayout.Height(48f)))
            {
                ResetDeckToDefault();
                SaveConfigurationIfValid();
            }

            if (GUILayout.Button("返回主菜单", GUILayout.Height(48f)))
            {
                SaveConfigurationIfValid();
                _screen = PrototypeScreen.MainMenu;
            }

            GUI.enabled = deckCount == _rules.DeckSize;
            if (GUILayout.Button("开始对战", GUILayout.Height(48f)))
            {
                StartPveBattle();
            }

            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawSimulationLab(float width, float height)
        {
            GUIStyle labTitle = new GUIStyle(_titleStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 36
            };
            GUI.Label(new Rect(0f, 28f, width, 62f), "模拟实验室", labTitle);

            float panelWidth = Mathf.Min(1000f, width - 80f);
            GUILayout.BeginArea(
                new Rect((width - panelWidth) * 0.5f, 100f, panelWidth, height - 130f),
                GUI.skin.box);
            GUILayout.Label(
                $"当前牌组 AI 对战{DifficultyLabel(_difficulty)}难度默认牌组 AI · 固定种子 · 交替先手",
                _centerStyle,
                GUILayout.Height(36f));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("运行 10 场", _cardStyle, GUILayout.Height(54f)))
            {
                RunSimulationBatch(10);
            }

            if (GUILayout.Button("运行 100 场", _cardStyle, GUILayout.Height(54f)))
            {
                RunSimulationBatch(100);
            }

            if (GUILayout.Button("返回主菜单", _cardStyle, GUILayout.Height(54f)))
            {
                _screen = PrototypeScreen.MainMenu;
            }

            GUILayout.EndHorizontal();
            GUILayout.Space(12f);
            _simulationScroll = GUILayout.BeginScrollView(_simulationScroll, GUI.skin.box);
            if (_simulationResult == null)
            {
                GUILayout.Space(80f);
                GUILayout.Label(
                    "无需加载战斗场景即可批量测量平衡性与行动使用情况。",
                    _centerStyle,
                    GUILayout.Height(80f));
            }
            else
            {
                GUILayout.Label(
                    $"已完成：{_simulationResult.CompletedMatches}/{_simulationResult.MatchCount}    " +
                    $"未完成：{_simulationResult.IncompleteMatches}",
                    _headingStyle,
                    GUILayout.Height(36f));
                GUILayout.Label(
                    $"当前牌组胜场：{_simulationResult.PlayerOneWins}    " +
                    $"默认牌组胜场：{_simulationResult.PlayerTwoWins}    平局：{_simulationResult.Draws}",
                    _centerStyle,
                    GUILayout.Height(34f));
                GUILayout.Label(
                    $"先手胜率：{_simulationResult.StartingPlayerWinRate:P1} " +
                    $"({_simulationResult.StartingPlayerWins}/{_simulationResult.CompletedMatches})    " +
                    $"后手胜率：{_simulationResult.NonStartingPlayerWinRate:P1} " +
                    $"({_simulationResult.NonStartingPlayerWins}/{_simulationResult.CompletedMatches})",
                    _centerStyle,
                    GUILayout.Height(34f));
                GUILayout.Label(
                    $"当前牌组先手胜率：{_simulationResult.PlayerOneStartingWinRate:P1} " +
                    $"({_simulationResult.PlayerOneStartedWins}/{_simulationResult.PlayerOneStartedMatches})    " +
                    $"后手胜率：{_simulationResult.PlayerOneSecondWinRate:P1} " +
                    $"({_simulationResult.PlayerOneWentSecondWins}/{_simulationResult.PlayerOneWentSecondMatches})",
                    _centerStyle,
                    GUILayout.Height(34f));
                GUILayout.Label(
                    $"平均回合：{_simulationResult.AverageRounds:0.00}    " +
                    $"平均行动：{_simulationResult.AverageActions:0.00}    " +
                    $"平均剩余生命差（当前－默认）：{_simulationResult.AverageRemainingHealthDifference:+0.00;-0.00;0.00}",
                    _centerStyle,
                    GUILayout.Height(34f));
                GUILayout.Label(
                    $"伤害来源（双方汇总）：卡牌 {_simulationResult.CardDamageDealt} " +
                    $"({_simulationResult.CardDamageShare:P1})    技能 {_simulationResult.SkillDamageDealt} " +
                    $"({_simulationResult.SkillDamageShare:P1})    状态 {_simulationResult.StatusDamageDealt} " +
                    $"({_simulationResult.StatusDamageShare:P1})    其他 {_simulationResult.OtherDamageDealt} " +
                    $"({_simulationResult.OtherDamageShare:P1})",
                    _centerStyle,
                    GUILayout.Height(44f));
                GUILayout.Label(
                    $"回合上限裁定：{_simulationResult.RoundLimitDecisions}    " +
                    $"安全上限触发：{_simulationResult.SafetyLimitHits}",
                    _centerStyle,
                    GUILayout.Height(34f));
                GUILayout.Space(10f);
                GUILayout.BeginHorizontal();
                GUILayout.BeginVertical(GUI.skin.box, GUILayout.Width((panelWidth - 42f) * 0.5f));
                GUILayout.Label("卡牌抽取与使用（双方汇总）", _headingStyle, GUILayout.Height(34f));
                GUILayout.Label(
                    BuildCardEfficiencySummary(
                        _simulationResult.CardDrawCounts,
                        _simulationResult.CardUseCounts,
                        _simulationResult.CardUseRates),
                    _smallStyle);
                GUILayout.EndVertical();
                GUILayout.BeginVertical(GUI.skin.box, GUILayout.Width((panelWidth - 42f) * 0.5f));
                GUILayout.Label("技能使用次数", _headingStyle, GUILayout.Height(34f));
                GUILayout.Label(BuildUsageSummary(_simulationResult.SkillUseCounts, false), _smallStyle);
                GUILayout.EndVertical();
                GUILayout.EndHorizontal();
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawResultScreen(float width, float height)
        {
            bool playerWon = _state.Winner == PlayerId.One;
            string result = !_state.Winner.HasValue ? "平局" : (playerWon ? "胜利" : "失败");
            Color resultColor = playerWon
                ? new Color(0.95f, 0.8f, 0.32f)
                : new Color(0.9f, 0.34f, 0.34f);
            GUIStyle resultStyle = new GUIStyle(_titleStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 50,
                normal = { textColor = resultColor }
            };
            GUI.Label(new Rect(0f, 80f, width, 80f), result, resultStyle);

            float panelWidth = 680f;
            float panelHeight = 520f;
            GUILayout.BeginArea(
                new Rect((width - panelWidth) * 0.5f, (height - panelHeight) * 0.5f + 45f, panelWidth, panelHeight),
                GUI.skin.box);
            GUILayout.Space(18f);
            GUILayout.Label(
                $"难度：{DifficultyLabel(_difficulty)}    回合：{_state.RoundNumber}    行动：{_state.Revision}",
                _centerStyle,
                GUILayout.Height(38f));
            GUILayout.Label("最终战斗日志", _headingStyle, GUILayout.Height(34f));
            _logScroll = GUILayout.BeginScrollView(_logScroll, GUI.skin.box, GUILayout.Height(280f));
            for (int i = _battleLog.Count - 1; i >= 0; i--)
            {
                GUILayout.Label(_battleLog[i], _smallStyle);
            }

            GUILayout.EndScrollView();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("再次对战", GUILayout.Height(55f)))
            {
                StartPveBattle();
            }

            if (GUILayout.Button("编辑牌组", GUILayout.Height(55f)))
            {
                _screen = PrototypeScreen.DeckBuilder;
            }

            if (GUILayout.Button("主菜单", GUILayout.Height(55f)))
            {
                _screen = PrototypeScreen.MainMenu;
            }

            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void InitializeDeckConfiguration()
        {
            _availableCardIds.Clear();
            if (_contentDatabase != null)
            {
                foreach (CardDefinitionAsset card in _contentDatabase.Cards)
                {
                    if (card != null)
                    {
                        _availableCardIds.Add(card.Id);
                    }
                }
            }
            else
            {
                BattleSetup sampleSetup = SampleBattleContent.CreateSetup();
                foreach (string cardId in sampleSetup.PlayerOne.DeckCardIds)
                {
                    if (!_availableCardIds.Contains(cardId))
                    {
                        _availableCardIds.Add(cardId);
                    }
                }
            }

            ResetDeckToDefault();
            if (_configurationStore.TryLoad(
                    _availableCardIds,
                    _rules.DeckSize,
                    (int)PrototypeAiDifficulty.Easy,
                    (int)PrototypeAiDifficulty.Hard,
                    out PrototypeConfiguration configuration))
            {
                _difficulty = (PrototypeAiDifficulty)configuration.Difficulty;
                foreach (string cardId in _availableCardIds)
                {
                    _deckCounts[cardId] = configuration.DeckCounts.TryGetValue(cardId, out int count)
                        ? count
                        : 0;
                }
            }
        }

        private void ResetDeckToDefault()
        {
            _deckCounts.Clear();
            foreach (string cardId in _availableCardIds)
            {
                _deckCounts[cardId] = 0;
            }

            PlayerLoadout defaultLoadout = _contentDatabase == null
                ? SampleBattleContent.CreateSetup().PlayerOne
                : _contentDatabase.CreateDefaultLoadout();
            foreach (string cardId in defaultLoadout.DeckCardIds)
            {
                if (!_deckCounts.ContainsKey(cardId))
                {
                    _deckCounts[cardId] = 0;
                    _availableCardIds.Add(cardId);
                }

                _deckCounts[cardId]++;
            }
        }

        private int DeckCardCount()
        {
            int total = 0;
            foreach (int count in _deckCounts.Values)
            {
                total += count;
            }

            return total;
        }

        private void SaveConfigurationIfValid()
        {
            if (_rules != null && DeckCardCount() == _rules.DeckSize)
            {
                _configurationStore.Save((int)_difficulty, _deckCounts);
            }
        }

        private List<string> ExpandPlayerDeck()
        {
            List<string> cards = new List<string>();
            foreach (string cardId in _availableCardIds)
            {
                int count = _deckCounts.TryGetValue(cardId, out int value) ? value : 0;
                for (int i = 0; i < count; i++)
                {
                    cards.Add(cardId);
                }
            }

            return cards;
        }

        private void StartPveBattle()
        {
            if (_rules == null || DeckCardCount() != _rules.DeckSize)
            {
                return;
            }

            SaveConfigurationIfValid();
            _aiEnabled = true;
            ResetBattle();
            _screen = PrototypeScreen.Battle;
        }

        private void RunSimulationBatch(int matchCount)
        {
            if (_rules == null || DeckCardCount() != _rules.DeckSize)
            {
                return;
            }

            BattleSetup defaultSetup = _contentDatabase == null
                ? SampleBattleContent.CreateSetup(20261222u)
                : _contentDatabase.CreateSetup(20261222u);
            PlayerLoadout currentDeck = new PlayerLoadout(
                defaultSetup.PlayerOne.CharacterIds,
                ExpandPlayerDeck());
            BattleSimulationRunner runner = new BattleSimulationRunner(_catalog, _rules);
            _simulationResult = runner.RunBatch(
                currentDeck,
                defaultSetup.PlayerTwo,
                matchCount,
                20261222u,
                playerOneWeights: new UtilityWeights(),
                playerTwoWeights: CreateDifficultyWeights());
            _simulationScroll = Vector2.zero;
        }

        private string BuildCardEfficiencySummary(
            IReadOnlyDictionary<string, int> drawCounts,
            IReadOnlyDictionary<string, int> useCounts,
            IReadOnlyDictionary<string, double> useRates)
        {
            if (drawCounts.Count == 0 && useCounts.Count == 0)
            {
                return "暂无抽取或使用记录。";
            }

            List<string> definitionIds = new List<string>(drawCounts.Keys);
            foreach (string definitionId in useCounts.Keys)
            {
                if (!definitionIds.Contains(definitionId))
                {
                    definitionIds.Add(definitionId);
                }
            }

            definitionIds.Sort(System.StringComparer.Ordinal);
            List<string> lines = new List<string>(definitionIds.Count);
            foreach (string definitionId in definitionIds)
            {
                drawCounts.TryGetValue(definitionId, out int draws);
                useCounts.TryGetValue(definitionId, out int uses);
                useRates.TryGetValue(definitionId, out double rate);
                lines.Add($"{CardName(definitionId)}：抽取 {draws} · 使用 {uses} · {rate:P1}");
            }

            return string.Join("\n", lines);
        }

        private string BuildUsageSummary(IReadOnlyDictionary<string, int> counts, bool cards)
        {
            if (counts.Count == 0)
            {
                return "暂无使用记录。";
            }

            List<string> definitionIds = new List<string>(counts.Keys);
            definitionIds.Sort(System.StringComparer.Ordinal);
            List<string> lines = new List<string>(definitionIds.Count);
            foreach (string definitionId in definitionIds)
            {
                string displayName = cards ? CardName(definitionId) : SkillName(definitionId);
                lines.Add($"{displayName}：{counts[definitionId]}");
            }

            return string.Join("\n", lines);
        }

        private static string DifficultyLabel(PrototypeAiDifficulty difficulty)
        {
            switch (difficulty)
            {
                case PrototypeAiDifficulty.Easy:
                    return "简单";
                case PrototypeAiDifficulty.Hard:
                    return "困难";
                default:
                    return "普通";
            }
        }

        private static string BattleErrorLabel(BattleErrorCode errorCode)
        {
            switch (errorCode)
            {
                case BattleErrorCode.MatchEnded:
                    return "战斗已经结束。";
                case BattleErrorCode.WrongPhase:
                    return "当前阶段不能执行该行动。";
                case BattleErrorCode.WrongTurn:
                    return "当前不是该玩家的行动。";
                case BattleErrorCode.StaleRevision:
                    return "战斗状态已更新，请重新操作。";
                case BattleErrorCode.InvalidCommand:
                    return "无效行动。";
                case BattleErrorCode.InvalidTarget:
                    return "无效目标。";
                case BattleErrorCode.InsufficientResources:
                    return "资源不足。";
                case BattleErrorCode.InsufficientEnergy:
                    return "当前角色能量不足。";
                case BattleErrorCode.CardNotInHand:
                    return "该卡牌不在手牌中。";
                case BattleErrorCode.UnknownDefinition:
                    return "未找到对应的内容定义。";
                case BattleErrorCode.CharacterDefeated:
                    return "目标角色已经倒下。";
                default:
                    return "未知错误。";
            }
        }

        private UtilityWeights CreateDifficultyWeights()
        {
            switch (_difficulty)
            {
                case PrototypeAiDifficulty.Easy:
                    return new UtilityWeights(
                        damage: 12.0,
                        healing: 10.0,
                        enemyDefeat: 90.0,
                        victory: 5000.0,
                        energy: 2.0,
                        statusValue: 4.0);
                case PrototypeAiDifficulty.Hard:
                    return new UtilityWeights(
                        damage: 30.0,
                        healing: 22.0,
                        enemyDefeat: 260.0,
                        ownDefeat: 320.0,
                        energy: 6.0,
                        resourceCost: 1.0,
                        switchSafety: 48.0,
                        statusValue: 12.0);
                default:
                    return new UtilityWeights();
            }
        }

        private void DrawHeader(float width)
        {
            DrawBackground(new Rect(0f, 0f, width, 66f), new Color(0.07f, 0.1f, 0.16f));
            GUI.Label(new Rect(24f, 7f, 480f, 52f), "星陨卡牌对战", _titleStyle);

            string phaseText = _state.Phase == BattlePhase.Ended
                ? (_state.Winner.HasValue ? $"胜者：{PlayerLabel(_state.Winner.Value)}" : "平局")
                : (_state.ForcedSwitchPlayer.HasValue
                    ? $"第 {_state.RoundNumber} 回合  |  强制切换（免费）：{PlayerLabel(_state.ForcedSwitchPlayer.Value)}  |  状态版本 {_state.Revision}"
                    : $"第 {_state.RoundNumber} 回合  |  当前行动：{PlayerLabel(_state.ActivePlayer)}  |  状态版本 {_state.Revision}");
            GUI.Label(new Rect(width - 720f, 7f, 380f, 52f), phaseText, _centerStyle);

            if (GUI.Button(new Rect(width - 484f, 14f, 140f, 38f), "主菜单"))
            {
                ClearPendingTarget();
                _screen = PrototypeScreen.MainMenu;
            }

            string aiButtonText = _aiEnabled ? "AI：开启" : "AI：关闭";
            if (GUI.Button(new Rect(width - 324f, 14f, 140f, 38f), aiButtonText))
            {
                _aiEnabled = !_aiEnabled;
                _aiActionTimer = AiActionDelay;
                _battleLog.Add(_aiEnabled
                    ? "已为玩家二启用效用型 AI。"
                    : "已关闭效用型 AI，玩家二改为人工操作。");
            }

            if (GUI.Button(new Rect(width - 164f, 14f, 140f, 38f), "新对战"))
            {
                ResetBattle();
            }
        }

        private void DrawPlayerPanel(Rect rect, PlayerState player, string label, Color accent)
        {
            DrawPanel(rect, new Color(accent.r * 0.42f, accent.g * 0.42f, accent.b * 0.42f));
            GUILayout.BeginArea(new Rect(rect.x + 12f, rect.y + 10f, rect.width - 24f, rect.height - 20f));

            GUILayout.Label(label, _headingStyle, GUILayout.Height(32f));
            bool mustSwitch = _state.ForcedSwitchPlayer == player.Id;
            string turnState = mustSwitch
                ? "必须选择存活角色"
                : (_state.ActivePlayer == player.Id && _state.Phase != BattlePhase.Ended
                    ? "正在行动"
                    : (player.HasEndedRound ? "本回合已结束" : "等待中"));
            GUILayout.Label(
                $"资源：{player.Resources}    手牌：{player.Hand.Count}/{_rules.MaxHandSize}    牌库：{player.DrawPile.Count}    弃牌：{player.DiscardPile.Count}    {turnState}",
                _centerStyle,
                GUILayout.Height(32f));
            GUILayout.Space(8f);

            for (int i = 0; i < player.Characters.Count; i++)
            {
                CharacterState character = player.Characters[i];
                CharacterDefinition definition = _catalog.GetCharacter(character.DefinitionId);
                bool isActive = i == player.ActiveCharacterIndex;
                bool canSelectTarget = CanSelectPendingTarget(player.Id, i);

                Color oldColor = GUI.backgroundColor;
                GUI.backgroundColor = character.IsDefeated
                    ? new Color(0.32f, 0.32f, 0.32f)
                    : (canSelectTarget
                        ? new Color(0.24f, 0.68f, 0.42f)
                        : (isActive ? new Color(0.92f, 0.69f, 0.25f) : new Color(0.36f, 0.5f, 0.65f)));

                GUILayout.BeginVertical(GUI.skin.box, GUILayout.Height(132f));
                GUILayout.Label(
                    $"{(isActive ? "> " : string.Empty)}{CharacterName(character.DefinitionId)}",
                    _headingStyle,
                    GUILayout.Height(27f));
                GUILayout.Label(
                    $"生命 {character.Health}/{definition.MaxHealth}    能量 {character.Energy}/{definition.MaxEnergy}" +
                    (character.IsDefeated ? "    已倒下" : string.Empty),
                    _centerStyle,
                    GUILayout.Height(24f));
                GUILayout.Label(BuildStatusText(character), _smallStyle, GUILayout.Height(39f));

                bool selectingTarget = _pendingTargetAction != PendingTargetAction.None;
                bool canSwitch = !selectingTarget && CanHumanControl(player) && !isActive && !character.IsDefeated;
                GUI.enabled = selectingTarget ? canSelectTarget : canSwitch;
                string buttonText = selectingTarget
                    ? (canSelectTarget ? "选择为目标" : "不可选择")
                    : (canSwitch
                        ? (mustSwitch
                            ? "强制切换至该角色（免费）"
                            : $"切换至该角色（消耗 {_rules.SwitchCost}）")
                        : "角色位置");
                if (GUILayout.Button(buttonText, GUILayout.Height(25f)))
                {
                    if (selectingTarget)
                    {
                        ExecutePendingTarget(player.Id, i);
                    }
                    else
                    {
                        Execute(
                            new SwitchCharacterCommand(player.Id, _state.Revision, i),
                            mustSwitch
                                ? $"{PlayerLabel(player.Id)}免费强制切换至{CharacterName(character.DefinitionId)}。"
                                : $"{PlayerLabel(player.Id)}切换至{CharacterName(character.DefinitionId)}。");
                    }
                }

                GUI.enabled = true;
                GUILayout.EndVertical();
                GUI.backgroundColor = oldColor;
                GUILayout.Space(7f);
            }

            GUILayout.EndArea();
        }

        private void DrawCenterPanel(Rect rect)
        {
            DrawPanel(rect, new Color(0.08f, 0.12f, 0.19f));
            GUILayout.BeginArea(new Rect(rect.x + 14f, rect.y + 12f, rect.width - 28f, rect.height - 24f));

            if (_state.Phase == BattlePhase.Ended)
            {
                string result = _state.Winner.HasValue ? $"{PlayerLabel(_state.Winner.Value)}获胜" : "平局";
                GUILayout.Label(result, _titleStyle, GUILayout.Height(56f));
                GUILayout.Label("开始一场新对战即可再次游玩。", _centerStyle, GUILayout.Height(42f));
            }
            else
            {
                PlayerState actor = _state.GetPlayer(_state.ForcedSwitchPlayer ?? _state.ActivePlayer);
                bool canHumanControl = CanHumanControl(actor);
                if (_state.ForcedSwitchPlayer.HasValue)
                {
                    GUILayout.Label(
                        _aiEnabled && actor.Id == PlayerId.Two ? "AI 正在选择替补" : "强制切换（免费）",
                        _headingStyle,
                        GUILayout.Height(32f));
                    GUILayout.Label(
                        $"{PlayerLabel(actor.Id)}的{CharacterName(actor.ActiveCharacter.DefinitionId)}已倒下，请选择一名存活角色继续战斗。",
                        _centerStyle,
                        GUILayout.Height(72f));
                }
                else if (_pendingTargetAction != PendingTargetAction.None)
                {
                    GUILayout.Label("请选择目标", _headingStyle, GUILayout.Height(32f));
                    string sideLabel = _pendingTargetRequirement == BattleTargetRequirement.Self
                        ? "己方"
                        : "敌方";
                    GUILayout.Label(
                        $"正在为“{_pendingActionLabel}”选择{sideLabel}存活角色",
                        _centerStyle,
                        GUILayout.Height(52f));
                    if (GUILayout.Button("取消选择", GUILayout.Height(40f)))
                    {
                        ClearPendingTarget();
                    }
                }
                else
                {
                    CharacterDefinition activeDefinition = _catalog.GetCharacter(actor.ActiveCharacter.DefinitionId);
                    GUILayout.Label(
                        _aiEnabled && actor.Id == PlayerId.Two ? "AI 正在思考" : "当前行动",
                        _headingStyle,
                        GUILayout.Height(32f));
                    GUILayout.Label(
                        $"{PlayerLabel(actor.Id)}正在操作{CharacterName(actor.ActiveCharacter.DefinitionId)}",
                        _centerStyle,
                        GUILayout.Height(40f));

                    foreach (KeyValuePair<string, SkillDefinition> pair in activeDefinition.Skills)
                    {
                        SkillDefinition skill = pair.Value;
                        string energyText = skill.EnergyCost > 0
                            ? $"消耗 {skill.EnergyCost} 点能量"
                            : $"获得 {skill.EnergyGain} 点能量";
                        if (skill.EnergyCost > 0 && skill.EnergyGain > 0)
                        {
                            energyText += $"  |  获得 {skill.EnergyGain} 点能量";
                        }

                        string text = $"使用 {SkillName(skill.Id)}\n消耗 {skill.ResourceCost} 点资源  |  {energyText}";
                        GUI.enabled = canHumanControl &&
                                      actor.Resources >= skill.ResourceCost &&
                                      actor.ActiveCharacter.Energy >= skill.EnergyCost;
                        if (GUILayout.Button(text, _cardStyle, GUILayout.Height(62f)))
                        {
                            BeginSkillAction(actor, skill);
                        }

                        GUI.enabled = true;
                    }

                    GUILayout.Space(8f);
                    GUI.enabled = canHumanControl;
                    if (GUILayout.Button("结束回合", GUILayout.Height(40f)))
                    {
                        Execute(
                            new EndRoundCommand(actor.Id, _state.Revision),
                            $"{PlayerLabel(actor.Id)}结束了本回合。");
                    }

                    GUI.enabled = true;
                }
            }

            GUILayout.Space(12f);
            GUILayout.Label("战斗日志", _headingStyle, GUILayout.Height(30f));
            _logScroll = GUILayout.BeginScrollView(_logScroll, GUI.skin.box);
            for (int i = _battleLog.Count - 1; i >= 0; i--)
            {
                GUILayout.Label(_battleLog[i], _smallStyle);
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawHandPanel(Rect rect)
        {
            DrawPanel(rect, new Color(0.07f, 0.105f, 0.16f));
            GUILayout.BeginArea(new Rect(rect.x + 14f, rect.y + 10f, rect.width - 28f, rect.height - 20f));

            PlayerState actor = _state.GetPlayer(_state.ForcedSwitchPlayer ?? _state.ActivePlayer);
            GUILayout.Label($"{PlayerLabel(actor.Id)}的手牌", _headingStyle, GUILayout.Height(30f));
            _handScroll = GUILayout.BeginScrollView(_handScroll, false, true);
            GUILayout.BeginHorizontal();

            if (_state.Phase == BattlePhase.Ended)
            {
                GUILayout.Label("战斗已结束。", _centerStyle, GUILayout.Width(240f), GUILayout.Height(110f));
            }
            else
            {
                List<CardInstance> visibleCards = new List<CardInstance>(actor.Hand);
                foreach (CardInstance card in visibleCards)
                {
                    CardDefinition definition = _catalog.GetCard(card.DefinitionId);
                    string actionType = definition.IsFastAction ? "快速行动" : "战斗行动";
                    string text = $"{CardName(card.DefinitionId)}\n\n" +
                                  $"{CardDescription(card.DefinitionId)}\n\n消耗 {definition.ResourceCost}  |  {actionType}";
                    GUI.enabled = !_state.ForcedSwitchPlayer.HasValue &&
                                  _pendingTargetAction == PendingTargetAction.None &&
                                  CanHumanControl(actor) && actor.Resources >= definition.ResourceCost;
                    if (GUILayout.Button(text, _cardStyle, GUILayout.Width(170f), GUILayout.Height(125f)))
                    {
                        BeginCardAction(actor, card, definition);
                    }

                    GUI.enabled = true;
                    GUILayout.Space(8f);
                }
            }

            GUILayout.EndHorizontal();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void BeginSkillAction(PlayerState actor, SkillDefinition skill)
        {
            BattleTargetRequirement requirement = BattleTargeting.GetRequirement(skill.Effects);
            if (requirement == BattleTargetRequirement.None)
            {
                Execute(
                    new UseSkillCommand(actor.Id, _state.Revision, skill.Id),
                    $"{PlayerLabel(actor.Id)}使用了{SkillName(skill.Id)}。");
                return;
            }

            _pendingTargetAction = PendingTargetAction.Skill;
            _pendingTargetRequirement = requirement;
            _pendingActor = actor.Id;
            _pendingRevision = _state.Revision;
            _pendingSkillId = skill.Id;
            _pendingActionLabel = SkillName(skill.Id);
        }

        private void BeginCardAction(PlayerState actor, CardInstance card, CardDefinition definition)
        {
            BattleTargetRequirement requirement = BattleTargeting.GetRequirement(definition.Effects);
            if (requirement == BattleTargetRequirement.None)
            {
                Execute(
                    new PlayCardCommand(actor.Id, _state.Revision, card.InstanceId),
                    $"{PlayerLabel(actor.Id)}打出了{CardName(card.DefinitionId)}。");
                return;
            }

            _pendingTargetAction = PendingTargetAction.Card;
            _pendingTargetRequirement = requirement;
            _pendingActor = actor.Id;
            _pendingRevision = _state.Revision;
            _pendingCardInstanceId = card.InstanceId;
            _pendingActionLabel = CardName(card.DefinitionId);
        }

        private bool CanSelectPendingTarget(PlayerId playerId, int characterIndex)
        {
            if (_pendingTargetAction == PendingTargetAction.None || _state.Revision != _pendingRevision)
            {
                return false;
            }

            PlayerId expectedPlayer = _pendingTargetRequirement == BattleTargetRequirement.Self
                ? _pendingActor
                : _pendingActor.Opponent();
            return playerId == expectedPlayer &&
                   characterIndex >= 0 &&
                   characterIndex < _state.GetPlayer(playerId).Characters.Count &&
                   !_state.GetPlayer(playerId).Characters[characterIndex].IsDefeated;
        }

        private void ExecutePendingTarget(PlayerId playerId, int characterIndex)
        {
            if (!CanSelectPendingTarget(playerId, characterIndex))
            {
                return;
            }

            CharacterState targetCharacter = _state.GetPlayer(playerId).Characters[characterIndex];
            BattleTarget target = new BattleTarget(playerId, characterIndex);
            string successMessage =
                $"{PlayerLabel(_pendingActor)}使用了{_pendingActionLabel}，目标为" +
                $"{PlayerLabel(playerId)}的{CharacterName(targetCharacter.DefinitionId)}。";
            BattleCommand command = _pendingTargetAction == PendingTargetAction.Card
                ? (BattleCommand)new PlayCardCommand(
                    _pendingActor,
                    _pendingRevision,
                    _pendingCardInstanceId,
                    target)
                : new UseSkillCommand(
                    _pendingActor,
                    _pendingRevision,
                    _pendingSkillId,
                    target);
            Execute(command, successMessage);
        }

        private void ClearPendingTarget()
        {
            _pendingTargetAction = PendingTargetAction.None;
            _pendingTargetRequirement = BattleTargetRequirement.None;
            _pendingRevision = 0;
            _pendingCardInstanceId = 0;
            _pendingSkillId = string.Empty;
            _pendingActionLabel = string.Empty;
        }

        private void Execute(BattleCommand command, string successMessage)
        {
            CommandResult result = _engine.Execute(_state, command);
            ClearPendingTarget();
            if (result.Succeeded)
            {
                _battleLog.Add(successMessage);
                AppendBattleEvents(result.Events);
                if (_state.Phase == BattlePhase.Ended)
                {
                    _battleLog.Add(_state.Winner.HasValue
                        ? $"{PlayerLabel(_state.Winner.Value)}赢得了战斗。"
                        : "战斗以平局结束。");
                    _screen = PrototypeScreen.Result;
                }
            }
            else
            {
                _battleLog.Add($"行动被拒绝：{BattleErrorLabel(result.ErrorCode)}");
            }

            _logScroll.y = 0f;
        }

        private void PerformAiAction()
        {
            AiDecision decision = _ai.ChooseAction(_state, PlayerId.Two);
            if (decision == null)
            {
                return;
            }

            string actionDescription = DescribeAiCommand(decision.Command);
            Execute(
                decision.Command,
                $"AI 选择了{actionDescription}（效用值 {decision.Utility:0.0}：{decision.Reason}）。");
        }

        private string DescribeAiCommand(BattleCommand command)
        {
            if (command is UseSkillCommand useSkill)
            {
                return SkillName(useSkill.SkillId) + TargetDescription(useSkill.Target);
            }

            if (command is PlayCardCommand playCard)
            {
                PlayerState actor = _state.GetPlayer(command.Actor);
                foreach (CardInstance card in actor.Hand)
                {
                    if (card.InstanceId == playCard.CardInstanceId)
                    {
                        return CardName(card.DefinitionId) + TargetDescription(playCard.Target);
                    }
                }

                return "一张卡牌";
            }

            if (command is SwitchCharacterCommand switchCharacter)
            {
                CharacterState target = _state.GetPlayer(command.Actor).Characters[switchCharacter.CharacterIndex];
                return $"切换至{CharacterName(target.DefinitionId)}";
            }

            return command is EndRoundCommand ? "结束回合" : "一个行动";
        }

        private string TargetDescription(BattleTarget? target)
        {
            if (!target.HasValue)
            {
                return string.Empty;
            }

            BattleTarget selected = target.Value;
            PlayerState player = _state.GetPlayer(selected.Player);
            if (selected.CharacterIndex < 0 || selected.CharacterIndex >= player.Characters.Count)
            {
                return string.Empty;
            }

            return $"，目标为{PlayerLabel(selected.Player)}的" +
                   CharacterName(player.Characters[selected.CharacterIndex].DefinitionId);
        }

        private string EventCharacterName(BattleEvent battleEvent)
        {
            if (!battleEvent.TargetPlayer.HasValue)
            {
                return string.Empty;
            }

            PlayerState player = _state.GetPlayer(battleEvent.TargetPlayer.Value);
            if (battleEvent.CharacterIndex < 0 || battleEvent.CharacterIndex >= player.Characters.Count)
            {
                return string.Empty;
            }

            return CharacterName(player.Characters[battleEvent.CharacterIndex].DefinitionId);
        }

        private void AppendBattleEvents(IReadOnlyList<BattleEvent> events)
        {
            foreach (BattleEvent battleEvent in events)
            {
                string target = battleEvent.TargetPlayer.HasValue
                    ? PlayerLabel(battleEvent.TargetPlayer.Value)
                    : "战斗";
                switch (battleEvent.Type)
                {
                    case BattleEventType.DamageDealt:
                        _battleLog.Add($"{target}的{CharacterName(battleEvent.DefinitionId)}受到 {battleEvent.Amount} 点伤害。");
                        break;
                    case BattleEventType.HealthRestored:
                        _battleLog.Add($"{target}的{CharacterName(battleEvent.DefinitionId)}恢复 {battleEvent.Amount} 点生命。");
                        break;
                    case BattleEventType.EnergyGained:
                        _battleLog.Add($"{target}的{CharacterName(battleEvent.DefinitionId)}获得 {battleEvent.Amount} 点能量。");
                        break;
                    case BattleEventType.EnergySpent:
                        _battleLog.Add($"{target}的{CharacterName(battleEvent.DefinitionId)}消耗 {battleEvent.Amount} 点能量。");
                        break;
                    case BattleEventType.CardsDrawn:
                        _battleLog.Add($"{target}抽取了 {battleEvent.Amount} 张卡牌。");
                        break;
                    case BattleEventType.DeckReshuffled:
                        _battleLog.Add($"{target}将 {battleEvent.Amount} 张弃牌洗回牌库。");
                        break;
                    case BattleEventType.StatusApplied:
                        _battleLog.Add(
                            $"{target}的{EventCharacterName(battleEvent)}获得" +
                            $"{StatusName(battleEvent.DefinitionId)} x{battleEvent.Amount}。");
                        break;
                    case BattleEventType.StatusExpired:
                        _battleLog.Add(
                            $"{target}的{EventCharacterName(battleEvent)}身上的" +
                            $"{StatusName(battleEvent.DefinitionId)}已结束。");
                        break;
                    case BattleEventType.CharacterDefeated:
                        _battleLog.Add($"{target}的{CharacterName(battleEvent.DefinitionId)}已倒下。");
                        break;
                    case BattleEventType.RoundStarted:
                        _battleLog.Add($"第 {battleEvent.RoundNumber} 回合开始，{PlayerLabel(battleEvent.SourcePlayer.Value)}先行动。");
                        break;
                    case BattleEventType.BattleEnded:
                        if (battleEvent.DefinitionId == "round-limit")
                        {
                            _battleLog.Add("已达到回合上限，将根据双方剩余总生命裁定结果。");
                        }
                        break;
                }
            }
        }

        private string BuildStatusText(CharacterState character)
        {
            if (character.Statuses.Count == 0)
            {
                return "状态：无";
            }

            List<string> labels = new List<string>();
            foreach (StatusInstance status in character.Statuses)
            {
                labels.Add($"{StatusName(status.Id)}×{status.Stacks}（{status.RemainingRounds}回合）");
            }

            return "状态：" + string.Join("｜", labels);
        }

        private string StatusName(string definitionId)
        {
            return _contentDatabase == null
                ? SampleBattleContent.GetStatusName(definitionId)
                : _contentDatabase.GetStatusDisplayName(definitionId);
        }

        private string CharacterName(string definitionId)
        {
            return _contentDatabase == null
                ? SampleBattleContent.GetCharacterName(definitionId)
                : _contentDatabase.GetCharacterDisplayName(definitionId);
        }

        private string SkillName(string skillId)
        {
            return _contentDatabase == null
                ? SampleBattleContent.GetSkillName(skillId)
                : _contentDatabase.GetSkillDisplayName(skillId);
        }

        private string CardName(string definitionId)
        {
            return _contentDatabase == null
                ? SampleBattleContent.GetCardName(definitionId)
                : _contentDatabase.GetCardDisplayName(definitionId);
        }

        private string CardDescription(string definitionId)
        {
            return _contentDatabase == null
                ? SampleBattleContent.GetCardDescription(definitionId)
                : _contentDatabase.GetCardDescription(definitionId);
        }

        private bool CanHumanControl(PlayerState player)
        {
            PlayerId commandActor = _state.ForcedSwitchPlayer ?? _state.ActivePlayer;
            return _state.Phase == BattlePhase.Action &&
                   commandActor == player.Id &&
                   (_state.ForcedSwitchPlayer.HasValue || !player.HasEndedRound) &&
                   (!_aiEnabled || player.Id != PlayerId.Two);
        }

        private static string PlayerLabel(PlayerId playerId)
        {
            return playerId == PlayerId.One ? "玩家一" : "玩家二";
        }

        private static void DrawPanel(Rect rect, Color color)
        {
            DrawBackground(rect, color);
            GUI.Box(rect, GUIContent.none);
        }

        private static void DrawBackground(Rect rect, Color color)
        {
            Color previousColor = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previousColor;
        }
    }
}
