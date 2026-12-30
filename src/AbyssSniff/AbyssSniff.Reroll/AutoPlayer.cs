using System;
using System.Collections.Generic;
using System.Reflection;
using AbyssSniff.Patches;
using BepInEx.Core.Logging.Interpolation;
using BepInEx.Logging;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.Injection;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Project.BattleResult;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

using Object = UnityEngine.Object;
namespace AbyssSniff.Reroll;

public class AutoPlayer : MonoBehaviour
{
	private static AutoPlayer _instance;

	private static string[] _targets = Array.Empty<string>();

	private static string[] _centerTargets = Array.Empty<string>();

	private static float _preClickDelay = 1.5f;

	private static float _idleCenterClickSec = 2.5f;

	private static float _centerYFrac = 0.42f;

	private static readonly string[] BlockScreenMarkers = new string[4] { "クイック選択", "すべて外す", "快速选择", "全部卸下" };

	private float _lastBlockLog;

	private static volatile bool _disasterSeqActive;

	private static int _disasterStep;

	private static float _disasterStepStart;

	private static float _disasterSeenSince;

	private static bool _disasterSeen;

	private static double _disasterSeqStartedAtMono;

	private const float DisasterStepTimeoutSec = 60f;

	private static readonly (string label, string name)[] DisasterSeqSteps = new(string, string)[6]
	{
		(null, "S_Explore_StopMenu"),
		("撤退|退出", "Button_PullOut"),
		("撤退する|确认撤退", "Button_Confirm"),
		("再挑戦|再次挑战", "Button_Retry"),
		("登録して出撃|保存并出战", "Button_QuestSelect"),
		("決定|确定", "Button_")
	};

	private static float _retrySettleSec = 3f;

	private static readonly string[] RetryKeywords = new string[2] { "再挑戦", "再次挑战" };

	private bool _retrySeen;

	private float _retrySeenSince;

	private static readonly string[] StaminaDialogMarkers = new string[5] { "スタミナの回復", "スタミナを回復", "体力回复", "回复体力", "恢复体力" };

	private static bool _staminaSeen;

	private static double _staminaSeenSinceMono;

	private static bool _staminaCancelClicked;

	private static double _staminaLastCheckMono = -999.0;

	private static float _clearReentrySettleSec = 5f;

	private bool _clearSeen;

	private float _clearSeenSince;

	private static readonly string[] TimeoutRetryKeywords = new string[7] { "リトライ", "再試行", "再接続", "再読み込み", "重试", "重新连接", "重新加载" };

	private bool _timeoutSeen;

	private float _timeoutSeenSince;

	private float _lastTimeoutClick;

	private const float TimeoutSettleSec = 1f;

	private const float TimeoutClickGapSec = 4f;

	private static readonly string[] ResumeKeywords = new string[9] { "復帰", "復歸", "つづきから", "コンティニュー", "再開", "恢复", "继续", "继续战斗", "重新开始" };

	private static readonly string[] TitleStartKeywords = new string[11] { "はじめる", "GAME START", "ゲームスタート", "スタート", "START", "タップ", "TAP", "MovieSkip", "开始游戏", "点击开始", "开始" };

	private static readonly string[] MainScreenKeywords = new string[15] { "研究所", "クエスト", "ガチャ", "ショップ", "開発計画", "娼館", "Button_QuestSelect", "Button_Gacha", "Button_Tavern", "Button_Home", "冒险", "抽卡", "商店", "开发计划", "娼馆" };

	private const float MainScreenNoResumeSettleSec = 1f;

	private static float _mainScreenSeenSince = -1f;

	private static readonly object _monoStateLock = new object();

	private static double _suppressUntilMono;

	private static double _netherStartBattleInFlightUntilMono;

	private static readonly string[] BattleHudButtonMarkers = new string[1] { "BaseButton_S_Explore_" };

	private static readonly string[] ErrorDialogMarkers = new string[9] { "エラーが発生", "通信エラー", "接続に失敗", "通信に失敗", "发生错误", "出现错误", "通信错误", "通讯错误", "连接失败" };

	private static double _netherErrorWatchUntilMono;

	private static double _lastNetherErrorFallbackMono = -999.0;

	private static double _lastErrProbeDumpMono = -999.0;

	private static double _okOverBattleSinceMono = -1.0;

	private static volatile bool _errorSignaled;

	private static float _slowUntil;

	private static float _errorSlowClickSec = 10f;

	private static float _errorSlowWindowSec = 30f;

	private float _scanTimer;

	private float _logTimer;

	private bool _masterOffLogged;

	private float _globalCooldown;

	private const float ScanInterval = 0.3f;

	private const float LogInterval = 3f;

	private const float ClickGap = 0.6f;

	private static volatile string _pendingKey;

	private static float _lastDifficultyGuardLog;

	private static float _lastDifficultyAutoSelectAt;

	private static readonly string[] DifficultySelectTexts = new string[2] { "选择难度", "難易度を選択" };

	private static PropertyInfo _floorSelectNetherTypeProp;

	private static FieldInfo _floorSelectNetherTypeField;

	private static bool _floorSelectNetherTypeResolved;

	private float _pendingSince;

	private float _lastActivity;

	private bool _activityInit;

	private string _lastClickedKey;

	private int _sameClickCount;

	private const int MaxSameClicks = 8;

	private readonly Dictionary<string, float> _lastClick = new Dictionary<string, float>();

	public static bool Enabled { get; set; }

	public static bool BlockScreenGuard { get; set; } = true;


	public static bool WaitingForResume { get; set; }

	public static bool ResumeSeen { get; set; }

	public static bool ResumeRequested { get; set; }

	public static bool MainScreenSeen { get; set; }

	public static bool RetryChallenge { get; set; }

	public static bool StaminaGuard { get; set; } = true;


	public static bool ClearReentryViaRetryCall { get; set; } = true;


	public static void ResetLandingSignals()
	{
		ResumeSeen = false;
		ResumeRequested = false;
		MainScreenSeen = false;
		_mainScreenSeenSince = -1f;
	}

	public static bool ShouldInferManualResumeClicked(bool waitingForResume, bool resumeSeen, bool resumeRequested, bool resumeButtonVisibleNow, bool mainScreenSeen)
	{
		return waitingForResume && resumeSeen && !resumeRequested && !resumeButtonVisibleNow && !mainScreenSeen;
	}

	public static bool ResolveStaminaDialogDismissal(bool staminaSeen, bool pluginClickedCancel, ref bool staminaSeenState, ref bool cancelClickedState)
	{
		if (!staminaSeen)
		{
			return false;
		}
		bool shouldStop = pluginClickedCancel;
		staminaSeenState = false;
		cancelClickedState = false;
		return shouldStop;
	}

	public static bool IsStaminaSeenExpired(double seenSinceMono, double nowMono)
	{
		return nowMono - seenSinceMono >= 60.0;
	}

	public static void ResetTransientOnMasterOff()
	{
		RetryChallenge = false;
		_disasterSeqActive = false;
		_disasterStep = 0;
		_disasterSeen = false;
		_disasterStepStart = -1f;
		_disasterSeqStartedAtMono = 0.0;
		_staminaSeen = false;
		_staminaCancelClicked = false;
		_staminaSeenSinceMono = 0.0;
		_staminaLastCheckMono = -999.0;
		lock (_monoStateLock)
		{
			_suppressUntilMono = 0.0;
			_netherErrorWatchUntilMono = 0.0;
			_netherStartBattleInFlightUntilMono = 0.0;
		}
		_okOverBattleSinceMono = -1.0;
		_pendingKey = null;
		Plugin.LogBoth("[AutoPlay] transient runtime state reset on master OFF.");
	}

	public static void CancelDisasterSequence(string reason)
	{
		if (_disasterSeqActive)
		{
			Plugin.WarnBoth("[AutoPlay] DISASTER sequence cancelled (" + reason + ").");
		}
		_disasterSeqActive = false;
		_disasterStep = 0;
		_disasterSeen = false;
		_disasterStepStart = -1f;
		_disasterSeqStartedAtMono = 0.0;
	}

	public static void StartDisasterReroll()
	{
		_disasterSeqActive = true;
		_disasterStep = 0;
		_disasterStepStart = -1f;
		_disasterSeen = false;
		_disasterSeqStartedAtMono = MainThreadDispatcher.MonotonicSeconds;
		Enabled = true;
		Plugin.WarnBoth("[AutoPlay] DISASTER retreat sequence START: StopMenu → 撤退 → 撤退する → 再挑戦 → 登録して出撃 → 決定");
	}

	public static void ConfigureRetry(float settleSec)
	{
		if (settleSec > 0f)
		{
			_retrySettleSec = settleSec;
		}
	}

	public static void ConfigureStaminaGuard(bool enabled)
	{
		StaminaGuard = enabled;
	}

	public static void ConfigureClearReentry(bool enabled, float settleSec)
	{
		ClearReentryViaRetryCall = enabled;
		if (settleSec > 0f)
		{
			_clearReentrySettleSec = settleSec;
		}
	}

	public static void NotifyServerError()
	{
		_errorSignaled = true;
	}

	public static void ConfigureErrorThrottle(float clickSec, float windowSec)
	{
		if (clickSec > 0f)
		{
			_errorSlowClickSec = clickSec;
		}
		if (windowSec > 0f)
		{
			_errorSlowWindowSec = windowSec;
		}
	}

	public static void SuppressClicksFor(float seconds)
	{
		double until = MainThreadDispatcher.MonotonicSeconds + Math.Max(0f, seconds);
		lock (_monoStateLock)
		{
			if (until > _suppressUntilMono)
			{
				_suppressUntilMono = until;
			}
		}
		_pendingKey = null;
		Plugin.LogBoth($"[AutoPlay] Clicks suppressed for {seconds}s (post-reload grace).");
	}

	public static bool ShouldBlockAutoClicks(double nowMono, double suppressUntilMono, bool isNetherTransitionPending, bool isReloadInFlight)
	{
		return nowMono < suppressUntilMono || isNetherTransitionPending || isReloadInFlight;
	}

	public static void ClearPendingCandidate()
	{
		_pendingKey = null;
	}

	public static void NotifyNetherStartBattleSent(double? nowMonoOverride = null)
	{
		double now = nowMonoOverride ?? MainThreadDispatcher.MonotonicSeconds;
		double until = now + 2.5;
		lock (_monoStateLock)
		{
			if (until > _netherStartBattleInFlightUntilMono)
			{
				_netherStartBattleInFlightUntilMono = until;
			}
		}
		_pendingKey = null;
	}

	public static void ClearNetherStartBattleInFlight()
	{
		lock (_monoStateLock)
		{
			_netherStartBattleInFlightUntilMono = 0.0;
		}
	}

	public static bool IsNetherStartBattleConfirmBlocked(double nowMono, double inFlightUntilMono, string label, string buttonName)
	{
		if (nowMono >= inFlightUntilMono)
		{
			return false;
		}
		string lbl = (label ?? "").Trim();
		string nm = buttonName ?? "";
		// 绝不拦截断线重连恢复按钮
		foreach (string rk in ResumeKeywords)
		{
			if (lbl.IndexOf(rk, StringComparison.OrdinalIgnoreCase) >= 0)
			{
				return false;
			}
		}
		if (nm.IndexOf("ConfirmParty", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			return true;
		}
		if (nm.IndexOf("Confirm", StringComparison.OrdinalIgnoreCase) >= 0 || nm.IndexOf("QuestStart", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			if (lbl.Length == 0 || lbl.Contains("确定") || lbl.Contains("決定") || lbl.Contains("确认") || lbl.Contains("確認") || lbl.Contains("出击") || lbl.Contains("出撃"))
			{
				return true;
			}
		}
		return lbl == "确定" || lbl == "決定" || lbl == "出击" || lbl == "出撃";
	}

	public AutoPlayer(IntPtr ptr)
		: base(ptr)
	{
	}

	public static void Init(IEnumerable<string> targets, IEnumerable<string> centerTargets, float preClickDelay, float idleCenterClickSec, float centerYFrac)
	{
		//IL_01d4: Unknown result type (might be due to invalid IL or missing references)
		//IL_01df: Expected O, but got Unknown
		//IL_01f2: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f7: Unknown result type (might be due to invalid IL or missing references)
		//IL_01fd: Expected O, but got Unknown
		//IL_01fd: Unknown result type (might be due to invalid IL or missing references)
		_idleCenterClickSec = idleCenterClickSec;
		if (centerYFrac > 0.05f && centerYFrac < 0.95f)
		{
			_centerYFrac = centerYFrac;
		}
		List<string> list = new List<string>();
		if (targets != null)
		{
			foreach (string target in targets)
			{
				if (!string.IsNullOrWhiteSpace(target))
				{
					list.Add(target.Trim());
				}
			}
		}
		if (list.Count == 0)
		{
			list.AddRange(new string[20]
			{
				"OK", "はい", "閉じる", "とじる", "確認", "了解", "リトライ", "再試行", "再接続", "MovieSkip",
				"はじめる", "ゲームスタート", "スタート", "START", "タップ", "復帰", "復歸", "再開", "つづきから", "コンティニュー"
			});
			list.AddRange(new string[18]
			{
				"确认", "关闭", "了解", "重试", "重新连接", "重新加载", "开始", "开始游戏", "点击开始",
				"恢复", "继续", "继续战斗", "重新开始", "再次挑战", "下一步", "确定", "领取", "不领取"
			});
		}
		_targets = AbyssModTranslationBridge.ExpandKeywords(list).ToArray();
		List<string> list2 = new List<string>();
		if (centerTargets != null)
		{
			foreach (string centerTarget in centerTargets)
			{
				if (!string.IsNullOrWhiteSpace(centerTarget))
				{
					list2.Add(centerTarget.Trim());
				}
			}
		}
		if (list2.Count == 0)
		{
			list2.AddRange(new string[6] { "GAME START", "ゲームスタート", "スタート", "START", "タップ", "TAP" });
			list2.AddRange(new string[3] { "开始游戏", "点击开始", "开始" });
		}
		_centerTargets = AbyssModTranslationBridge.ExpandKeywords(list2).ToArray();
		if (preClickDelay > 0f)
		{
			_preClickDelay = preClickDelay;
		}
		if ((Object)_instance != (Object)null)
		{
			Enabled = true;
			return;
		}
		ClassInjector.RegisterTypeInIl2Cpp<AutoPlayer>();
		GameObject val = new GameObject("AbyssSniff_AutoPlayer");
		Object.DontDestroyOnLoad((Object)val);
		((Object)val).hideFlags = (HideFlags)61;
		_instance = val.AddComponent<AutoPlayer>();
		Enabled = true;
		Plugin.LogBoth($"[AutoPlay] Started. preClickDelay={_preClickDelay}s. Targets ({_targets.Length}): {string.Join(" | ", _targets)}");
		Plugin.LogBoth("[AutoPlay] Center-click targets: " + string.Join(" | ", _centerTargets));
	}

	public static void Stop(string reason)
	{
		if (Enabled)
		{
			Enabled = false;
			Plugin.LogBoth("[AutoPlay] Disabled — " + reason);
		}
	}

	private void Update()
	{
		//IL_0025: Unknown result type (might be due to invalid IL or missing references)
		//IL_002b: Expected O, but got Unknown
		try
		{
			if (Input.GetKeyDown((KeyCode)287) && (Input.GetKey((KeyCode)304) || Input.GetKey((KeyCode)303)))
			{
				BlockScreenGuard = !BlockScreenGuard;
				ManualLogSource log = Plugin.Log;
				bool flag = false;
				BepInExWarningLogInterpolatedStringHandler val = new BepInExWarningLogInterpolatedStringHandler(33, 1, out flag);
				if (flag)
				{
					((BepInExLogInterpolatedStringHandler)val).AppendLiteral("[AutoPlay] Shift+F6 → BlockScreenGuard ");
					((BepInExLogInterpolatedStringHandler)val).AppendFormatted<string>(BlockScreenGuard ? "ON (装备/角色选择界面自动点击抑制)" : "OFF (旧行为: 全界面点击)");
				}
				log.LogWarning(val);
			}
		}
		catch
		{
		}
		if (!_activityInit)
		{
			_lastActivity = Time.time;
			_activityInit = true;
		}
		if (_errorSignaled)
		{
			_errorSignaled = false;
			_slowUntil = Time.time + _errorSlowWindowSec;
			Plugin.WarnBoth($"[AutoPlay] Server error (403/CF) — throttling to 1 click / {_errorSlowClickSec}s for {_errorSlowWindowSec}s.");
		}
		if (_globalCooldown > 0f)
		{
			_globalCooldown -= Time.deltaTime;
		}
		_scanTimer += Time.deltaTime;
		if (_scanTimer < 0.3f)
		{
			return;
		}
		_scanTimer = 0f;
		_logTimer += 0.3f;
		if (!RerollToggles.Master)
		{
			if (!_masterOffLogged)
			{
				_masterOffLogged = true;
				Plugin.WarnBoth("[AutoPlay] 總開關 OFF — 全部自動化暫停（不自動點擊／不選 アビスコード／不自動尋路）。アビスコード popup 仍會決策+印 log（observe-only），可用來驗證規則。");
			}
			try
			{
				NetherBuffPicker.Tick();
				return;
			}
			catch (Exception ex)
			{
				Plugin.ErrorBoth("[AutoPlay] observe tick error: " + ex.Message);
				return;
			}
		}
		if (_masterOffLogged)
		{
			_masterOffLogged = false;
			Plugin.WarnBoth("[AutoPlay] 總開關 ON — 自動化恢復。");
		}
		if (!Enabled)
		{
			return;
		}
		long t = HookProfiler.T0();
		try
		{
			Scan();
		}
		catch (Exception ex2)
		{
			Plugin.ErrorBoth("[AutoPlay] Scan error: " + ex2.Message);
		}
		finally
		{
			HookProfiler.Add(HookProfiler.P.AutoScan, t);
		}
	}

	private void Scan()
	{
		//IL_00ce: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d9: Expected O, but got Unknown
		//IL_045f: Unknown result type (might be due to invalid IL or missing references)
		//IL_046a: Expected O, but got Unknown
		//IL_00f2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00fd: Expected O, but got Unknown
		//IL_0328: Unknown result type (might be due to invalid IL or missing references)
		//IL_0333: Expected O, but got Unknown
		bool battleHudLive = IsBattleUiLive();
		DropAnalyzer.NotifyBattleHudSample(battleHudLive);
		if (WaitingForResume || !DropAnalyzer.IsEvaluateGateOpen)
		{
			if (battleHudLive)
			{
				DropAnalyzer.ConfirmActiveGameplayLanding("live battle HUD", isNetherFloorMap: false);
			}
			else if ((Object)DropAnalyzer.FindNetherSubViewController() != (Object)null)
			{
				DropAnalyzer.ConfirmActiveGameplayLanding("live Nether floor map", isNetherFloorMap: true);
			}
		}
		double nowMono = MainThreadDispatcher.MonotonicSeconds;
		double suppressUntilMono;
		double netherStartBattleInFlightUntilMono;
		lock (_monoStateLock)
		{
			suppressUntilMono = _suppressUntilMono;
			netherStartBattleInFlightUntilMono = _netherStartBattleInFlightUntilMono;
		}
		if (ShouldBlockAutoClicks(nowMono, suppressUntilMono, DropAnalyzer.IsNetherTransitionPendingActive, DropAnalyzer.IsReloadInFlightActive))
		{
			_pendingKey = null;
			return;
		}
		if (HandleNetherErrorDialog(battleHudLive) || HandleStaminaExhausted(battleHudLive) || HandleTimeoutRetry() || NetherBuffPicker.Tick())
		{
			return;
		}
		if (IsDifficultySelectWaitingForPlayer(out string difficultyGuardNote, battleHudLive))
		{
			_pendingKey = null;
			if (Time.time - _lastDifficultyGuardLog >= 5f)
			{
				_lastDifficultyGuardLog = Time.time;
				Plugin.WarnBoth("[AutoPlay] 选择难度界面 detected — " + difficultyGuardNote);
			}
			return;
		}
		if (_disasterSeqActive)
		{
			HandleDisasterSequence();
		}
		else
		{
			if ((RetryChallenge && HandleRetry()) || (RetryChallenge && HandleClearReentry()))
			{
				return;
			}
			Il2CppReferenceArray<Object> val = HookProfiler.Sweep(Il2CppType.Of<Button>());
			if (val == null)
			{
				return;
			}
			bool flag = _logTimer >= 3f;
			if (flag)
			{
				_logTimer = 0f;
			}
			List<string> list = (flag ? new List<string>() : null);
			Button val2 = null;
			string text = null;
			string text2 = null;
			string text3 = null;
			int num = 0;
			bool flag2 = false;
			int length = ((Il2CppArrayBase<Object>)(object)val).Length;
			bool sawResumeThisScan = false;
			for (int i = 0; i < length; i++)
			{
				Button val3;
				try
				{
					val3 = ((Il2CppObjectBase)((Il2CppArrayBase<Object>)(object)val)[i]).TryCast<Button>();
				}
				catch
				{
					continue;
				}
				if ((Object)val3 == (Object)null)
				{
					continue;
				}
				GameObject gameObject;
				try
				{
					gameObject = ((Component)val3).gameObject;
				}
				catch
				{
					continue;
				}
				if ((Object)gameObject == (Object)null || !gameObject.activeInHierarchy || !((Behaviour)val3).isActiveAndEnabled || !((Selectable)val3).interactable)
				{
					continue;
				}
				num++;
				string label = GetLabel(gameObject);
				string text4 = ((Object)gameObject).name ?? "";
				string text5 = label + "\u0001" + text4;
				if (flag)
				{
					list.Add((string.IsNullOrEmpty(label) ? "" : label) + "#" + text4);
				}
				string[] blockScreenMarkers;
				if (BlockScreenGuard && !flag2)
				{
					blockScreenMarkers = BlockScreenMarkers;
					foreach (string value in blockScreenMarkers)
					{
						if (text5.IndexOf(value, StringComparison.Ordinal) >= 0)
						{
							flag2 = true;
							break;
						}
					}
				}
				if (text4.IndexOf("Cancel", StringComparison.OrdinalIgnoreCase) < 0)
				{
					blockScreenMarkers = ResumeKeywords;
					foreach (string value2 in blockScreenMarkers)
					{
						if (text5.IndexOf(value2, StringComparison.OrdinalIgnoreCase) >= 0)
						{
							sawResumeThisScan = true;
							if (!ResumeSeen)
							{
								ResumeSeen = true;
								Plugin.WarnBoth($"[AutoPlay] 復歸 flow detected (saw '{value2}' on '{label}#{text4}') — resume landing; will evaluate the post-復歸 roll.");
							}
							break;
						}
					}
				}
				if (!MainScreenSeen)
				{
					blockScreenMarkers = MainScreenKeywords;
					foreach (string value3 in blockScreenMarkers)
					{
						if (text5.IndexOf(value3, StringComparison.OrdinalIgnoreCase) >= 0)
						{
							MainScreenSeen = true;
							_mainScreenSeenSince = Time.time;
							Plugin.WarnBoth($"[AutoPlay] Main screen detected (saw '{value3}' on '{label}#{text4}') — landing gate may open for a deliberate stage entry.");
							break;
						}
					}
				}
				if ((Object)val2 != (Object)null || text4.IndexOf("Cancel", StringComparison.OrdinalIgnoreCase) >= 0)
				{
					continue;
				}
				blockScreenMarkers = _targets;
				foreach (string text6 in blockScreenMarkers)
				{
					if (MatchesAutoTarget(text6, label, text4))
					{
						if (IsNetherStartBattleConfirmBlocked(nowMono, netherStartBattleInFlightUntilMono, label, text4))
						{
							string blockedKey = text6 + "|" + text4;
							string currentPending = _pendingKey;
							if (currentPending == blockedKey || (currentPending != null && currentPending.EndsWith("|" + text4, StringComparison.Ordinal)))
							{
								_pendingKey = null;
							}
							break;
						}
						val2 = val3;
						text = text6;
						text2 = label;
						text3 = text4;
						break;
					}
				}
			}
			if (sawResumeThisScan && MainScreenSeen)
			{
				_mainScreenSeenSince = Time.time;
			}
			if (WaitingForResume && MainScreenSeen && _mainScreenSeenSince >= 0f && Time.time - _mainScreenSeenSince >= 1f)
			{
				if (!ResumeSeen)
				{
					DropAnalyzer.ConfirmMainScreenWithoutResume();
				}
				else if (!ResumeRequested && !sawResumeThisScan)
				{
					DropAnalyzer.ConfirmMainScreenAfterResumeDismissed(sawResumeThisScan);
				}
			}
			if (ShouldInferManualResumeClicked(WaitingForResume, ResumeSeen, ResumeRequested, sawResumeThisScan, MainScreenSeen))
			{
				ResumeRequested = true;
				WaitingForResume = false;
				Plugin.WarnBoth("[AutoPlay] 復帰 button disappeared without our click — assuming the player resumed manually; ResumeRequested=true, WaitingForResume=false.");
			}
			if (flag && list != null && list.Count > 0)
			{
				Plugin.LogBoth($"[AutoPlay] Buttons on screen ({list.Count}): {string.Join(" | ", list)}");
			}
			if (flag2)
			{
				_pendingKey = null;
				if (Time.time - _lastBlockLog > 5f)
				{
					_lastBlockLog = Time.time;
					Plugin.WarnBoth("[AutoPlay] Party-edit screen (キャラ/装備選択) detected — auto-click suppressed (F6 to disable this guard).");
				}
			}
			else if ((Object)val2 == (Object)null)
			{
				_pendingKey = null;
				if (WaitingForResume && _idleCenterClickSec > 0f && num > 0 && _globalCooldown <= 0f && Time.time - _lastActivity >= _idleCenterClickSec && !battleHudLive && (Object)DropAnalyzer.FindNetherSubViewController() == (Object)null)
				{
					Plugin.WarnBoth($"[AutoPlay] (WaitingForResume) no 復歸 yet but {num} button(s) on screen — center-click to advance.");
					ClickScreenCenter();
					_globalCooldown = ((Time.time < _slowUntil) ? _errorSlowClickSec : 0.6f);
					_lastActivity = Time.time;
				}
			}
			else
			{
				if (_globalCooldown > 0f)
				{
					return;
				}
				string text7 = text + "|" + text3;
				if (text7 != _pendingKey)
				{
					_pendingKey = text7;
					_pendingSince = Time.time;
					_lastActivity = Time.time;
					Plugin.LogBoth($"[AutoPlay] Candidate '{text2}'#{text3} (target '{text}') — waiting {_preClickDelay}s before click.");
				}
				else
				{
					if (Time.time - _pendingSince < _preClickDelay)
					{
						return;
					}
					float time = Time.time;
					if (_lastClick.TryGetValue(text, out var value4) && time - value4 < 2f)
					{
						_pendingKey = null;
						return;
					}
					_lastClick[text] = time;
					_pendingKey = null;
					_lastActivity = time;
					if (text7 == _lastClickedKey)
					{
						_sameClickCount++;
					}
					else
					{
						_sameClickCount = 1;
						_lastClickedKey = text7;
					}
					if (_sameClickCount > 8)
					{
						Plugin.ErrorBoth($"[AutoPlay] Clicked '{text7}' {_sameClickCount}x with no progress — backing off this button for 15s (keeping auto-play alive).");
						_lastClick[text] = time + 15f;
						_sameClickCount = 0;
						_pendingKey = null;
						return;
					}
					bool flag3 = IsCenterClickTarget(text);
					if (IsTitleStartTarget(text, text2, text3))
					{
						DropAnalyzer.ArmLandingGate("AutoPlayer title/start detected: '" + text2 + "'#" + text3 + " (target '" + text + "')");
					}
					if (flag3)
					{
						Plugin.WarnBoth($"[AutoPlay] CENTER-CLICK for '{text2}'#{text3} (target '{text}')");
						ClickScreenCenter();
					}
					else
					{
						Plugin.WarnBoth($"[AutoPlay] CLICK label='{text2}' name='{text3}' (matched '{text}')");
						try
						{
							((UnityEvent)val2.onClick).Invoke();
						}
						catch (Exception ex)
						{
							Plugin.ErrorBoth("[AutoPlay] onClick failed: " + ex.Message);
						}
						if (!ResumeRequested)
						{
							string text8 = text2 + text3;
							string[] blockScreenMarkers = ResumeKeywords;
							foreach (string text9 in blockScreenMarkers)
							{
								if (text8.IndexOf(text9, StringComparison.OrdinalIgnoreCase) >= 0)
								{
									ResumeRequested = true;
									WaitingForResume = false;
									Plugin.WarnBoth("[AutoPlay] 復歸 CLICKED ('" + text9 + "') — landing gate will open; the next start-battle is the real roll.");
									break;
								}
							}
						}
					}
					_globalCooldown = ((Time.time < _slowUntil) ? _errorSlowClickSec : 0.6f);
				}
			}
		}
	}

	private static bool IsDifficultySelectWaitingForPlayer(out string guardNote, bool battleHudLive)
	{
		guardNote = "waiting for player manual difficulty selection (preferred_difficulty<=0), auto-click suppressed.";
		try
		{
			if (battleHudLive || (Object)DropAnalyzer.FindNetherSubViewController() != (Object)null)
			{
				return false;
			}
			NetherDomainProfile nether2Profile = NetherRoute.GetProfile(2);
			int preferredDiff = nether2Profile?.PreferredDifficulty ?? 0;
			bool probeFailed;
			Project.Nether.Party.FloorLevelSelect.SubViewController activeSub = FindActiveNether2FloorLevelSelect(out probeFailed);
			if ((Object)activeSub == (Object)null)
			{
				if (probeFailed && NetherRoute.ActiveNetherId != 1 && ScreenHasText(DifficultySelectTexts))
				{
					return preferredDiff <= 0;
				}
				return false;
			}
			if (preferredDiff <= 0)
			{
				return true;
			}
			if (TryEnsurePreferredDifficultySelected(activeSub, preferredDiff, out guardNote))
			{
				return false;
			}
			return true;
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[AutoPlay] difficulty-select guard failed: " + ex.Message);
		}
		return false;
	}

	private static Project.Nether.Party.FloorLevelSelect.SubViewController FindActiveNether2FloorLevelSelect(out bool probeFailed)
	{
		probeFailed = false;
		try
		{
			Il2CppReferenceArray<Object> val = HookProfiler.Sweep(Il2CppType.Of<Project.Nether.Party.FloorLevelSelect.SubViewController>());
			if (val == null)
			{
				return null;
			}
			int length = ((Il2CppArrayBase<Object>)(object)val).Length;
			for (int i = 0; i < length; i++)
			{
				Project.Nether.Party.FloorLevelSelect.SubViewController val2;
				try
				{
					val2 = ((Il2CppObjectBase)((Il2CppArrayBase<Object>)(object)val)[i]).TryCast<Project.Nether.Party.FloorLevelSelect.SubViewController>();
				}
				catch
				{
					continue;
				}
				if ((Object)val2 == (Object)null)
				{
					continue;
				}
				try
				{
					GameObject gameObject = ((Component)val2).gameObject;
					if ((Object)gameObject != (Object)null && gameObject.activeInHierarchy)
					{
						if (IsNether1FloorSelect(val2))
						{
							continue;
						}
						Project.AppButton confirmBtn = val2._confirmButton;
						if ((Object)confirmBtn != (Object)null && ((Object)((Component)confirmBtn).gameObject == (Object)null || !((Component)confirmBtn).gameObject.activeInHierarchy))
						{
							continue;
						}
						return val2;
					}
				}
				catch
				{
				}
			}
		}
		catch (Exception ex)
		{
			probeFailed = true;
			Plugin.ErrorBoth("[AutoPlay] FloorLevelSelect probe failed: " + ex.Message);
		}
		return null;
	}

	private static bool TryEnsurePreferredDifficultySelected(Project.Nether.Party.FloorLevelSelect.SubViewController sub, int targetDifficulty, out string note)
	{
		note = $"preferred_difficulty={targetDifficulty} not selectable yet — auto-click suppressed.";
		try
		{
			Il2CppReferenceArray<Project.Nether.Party.FloorLevelSelect.NetherDifficultyPanelViewModel> models = sub._difficultyPanelModels;
			if (models == null || ((Il2CppArrayBase<Project.Nether.Party.FloorLevelSelect.NetherDifficultyPanelViewModel>)(object)models).Length == 0)
			{
				note = $"preferred_difficulty={targetDifficulty} waiting for _difficultyPanelModels initialization.";
				return false;
			}
			int targetIndex = -1;
			int count = ((Il2CppArrayBase<Project.Nether.Party.FloorLevelSelect.NetherDifficultyPanelViewModel>)(object)models).Length;
			for (int i = 0; i < count; i++)
			{
				Project.Nether.Party.FloorLevelSelect.NetherDifficultyPanelViewModel m = ((Il2CppArrayBase<Project.Nether.Party.FloorLevelSelect.NetherDifficultyPanelViewModel>)(object)models)[i];
				if (m != null && m.DifficultyLevel == targetDifficulty)
				{
					if (!m.IsSelectable)
					{
						note = $"preferred_difficulty={targetDifficulty} is locked/unselectable — suppressing confirm so player can choose manually.";
						return false;
					}
					targetIndex = i;
					break;
				}
			}
			if (targetIndex < 0)
			{
				note = $"preferred_difficulty={targetDifficulty} not found in panel models — suppressing confirm so player can choose manually.";
				return false;
			}
			if (sub._selectedDifficultyIndex == targetIndex)
			{
				return true;
			}
			if (Time.time - _lastDifficultyAutoSelectAt >= 0.8f)
			{
				_lastDifficultyAutoSelectAt = Time.time;
				int perPage = 2;
				try
				{
					if (sub._difficultyViews != null && ((Il2CppArrayBase<Project.Nether.Party.FloorLevelSelect.NetherDifficultyPanelView>)(object)sub._difficultyViews).Length > 0)
					{
						perPage = ((Il2CppArrayBase<Project.Nether.Party.FloorLevelSelect.NetherDifficultyPanelView>)(object)sub._difficultyViews).Length;
					}
				}
				catch
				{
				}
				int targetPage = targetIndex / perPage;
				int panelIndex = targetIndex % perPage;
				if (sub._difficultyPageIndex != targetPage)
				{
					sub.OnDifficultyPageChanged(targetPage);
				}
				sub.OnDifficultyPanelSelected(panelIndex);
				Plugin.WarnBoth($"[AutoPlay] auto-selecting preferred_difficulty={targetDifficulty} (idx={targetIndex}, page={targetPage}, panel={panelIndex}) — verifying before confirm.");
			}
			note = $"switching to preferred_difficulty={targetDifficulty}...";
			return false;
		}
		catch (Exception ex)
		{
			note = $"preferred_difficulty={targetDifficulty} auto-select error ({ex.Message}) — suppressing confirm.";
			return false;
		}
	}

	private static bool IsNether1FloorSelect(Project.Nether.Party.FloorLevelSelect.SubViewController sub)
	{
		try
		{
			if (!_floorSelectNetherTypeResolved)
			{
				_floorSelectNetherTypeResolved = true;
				Type type = typeof(Project.Nether.Party.FloorLevelSelect.SubViewController);
				_floorSelectNetherTypeProp = type.GetProperty("_netherType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				if (_floorSelectNetherTypeProp == null)
				{
					_floorSelectNetherTypeField = type.GetField("_netherType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				}
			}
			object obj = ((_floorSelectNetherTypeProp != null) ? _floorSelectNetherTypeProp.GetValue(sub) : _floorSelectNetherTypeField?.GetValue(sub));
			return obj != null && Convert.ToInt32(obj) == 1;
		}
		catch
		{
			return false;
		}
	}

	private static bool IsCenterClickTarget(string target)
	{
		string[] centerTargets = _centerTargets;
		foreach (string b in centerTargets)
		{
			if (string.Equals(target, b, StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
		}
		return false;
	}

	private static bool MatchesAutoTarget(string target, string label, string name)
	{
		if (IsCenterClickTarget(target))
		{
			if (string.Equals(target, "MovieSkip", StringComparison.OrdinalIgnoreCase) && string.Equals((name ?? "").Trim(), "MovieSkip", StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
			if (!string.IsNullOrWhiteSpace(label))
			{
				return label.IndexOf(target, StringComparison.OrdinalIgnoreCase) >= 0;
			}
			return false;
		}
		return (label + "\u0001" + name).IndexOf(target, StringComparison.OrdinalIgnoreCase) >= 0;
	}

	private static bool IsTitleStartTarget(string target, string label, string name)
	{
		if (string.Equals((name ?? "").Trim(), "MovieSkip", StringComparison.OrdinalIgnoreCase) || string.Equals((target ?? "").Trim(), "MovieSkip", StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}
		string text = (label ?? "").Trim();
		if (text.Length == 0)
		{
			return false;
		}
		string[] titleStartKeywords = TitleStartKeywords;
		foreach (string text2 in titleStartKeywords)
		{
			if (!text2.Equals("MovieSkip", StringComparison.OrdinalIgnoreCase) && text.Equals(text2, StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
		}
		return false;
	}

	private void HandleDisasterSequence()
	{
		//IL_0131: Unknown result type (might be due to invalid IL or missing references)
		//IL_013c: Expected O, but got Unknown
		//IL_008e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0099: Expected O, but got Unknown
		//IL_00af: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ba: Expected O, but got Unknown
		double nowMono = MainThreadDispatcher.MonotonicSeconds;
		if (!RerollToggles.Master || !RerollToggles.Disaster || nowMono - _disasterSeqStartedAtMono > 180.0)
		{
			Plugin.WarnBoth($"[AutoPlay] DISASTER sequence ABORT (master={RerollToggles.Master}, disaster={RerollToggles.Disaster}, elapsed={nowMono - _disasterSeqStartedAtMono:0.0}s, limit=180s).");
			_disasterSeqActive = false;
			return;
		}
		if (_disasterStepStart < 0f)
		{
			_disasterStepStart = Time.time;
		}
		if (_globalCooldown > 0f)
		{
			return;
		}
		(string label, string name) tuple = DisasterSeqSteps[_disasterStep];
		string item = tuple.label;
		string item2 = tuple.name;
		Button val = null;
		string value = null;
		string value2 = null;
		Il2CppReferenceArray<Object> val2 = HookProfiler.Sweep(Il2CppType.Of<Button>());
		if (val2 == null)
		{
			return;
		}
		int length = ((Il2CppArrayBase<Object>)(object)val2).Length;
		for (int i = 0; i < length; i++)
		{
			Button val3;
			try
			{
				val3 = ((Il2CppObjectBase)((Il2CppArrayBase<Object>)(object)val2)[i]).TryCast<Button>();
			}
			catch
			{
				continue;
			}
			if ((Object)val3 == (Object)null)
			{
				continue;
			}
			GameObject gameObject;
			try
			{
				gameObject = ((Component)val3).gameObject;
			}
			catch
			{
				continue;
			}
			if ((Object)gameObject == (Object)null || !gameObject.activeInHierarchy || !((Behaviour)val3).isActiveAndEnabled || !((Selectable)val3).interactable)
			{
				continue;
			}
			string text = ((Object)gameObject).name ?? "";
			if (text.IndexOf(item2, StringComparison.OrdinalIgnoreCase) >= 0)
			{
				string text2 = GetLabel(gameObject) ?? "";
				if (item == null || LabelMatchesSpec(text2, item))
				{
					val = val3;
					value = text2;
					value2 = text;
					break;
				}
			}
		}
		if ((Object)val == (Object)null)
		{
			_disasterSeen = false;
			if (Time.time - _disasterStepStart > 60f)
			{
				Plugin.ErrorBoth($"[AutoPlay] DISASTER sequence ABORT: step {_disasterStep + 1}/{DisasterSeqSteps.Length} ('{item ?? "-"}'#{item2}) not found within {60f}s. Finish/reroll manually.");
				_disasterSeqActive = false;
			}
			return;
		}
		float num = ((item != null && item.IndexOf("再挑戦", StringComparison.Ordinal) >= 0) ? Math.Max(_preClickDelay, _retrySettleSec) : _preClickDelay);
		if (!_disasterSeen)
		{
			_disasterSeen = true;
			_disasterSeenSince = Time.time;
			Plugin.LogBoth($"[AutoPlay] DISASTER step {_disasterStep + 1}/{DisasterSeqSteps.Length}: '{value}'#{value2} seen — settling {num}s.");
		}
		else if (!(Time.time - _disasterSeenSince < num))
		{
			Plugin.WarnBoth($"[AutoPlay] DISASTER step {_disasterStep + 1}/{DisasterSeqSteps.Length}: CLICK '{value}'#{value2}");
			try
			{
				((UnityEvent)val.onClick).Invoke();
			}
			catch (Exception ex)
			{
				Plugin.ErrorBoth("[AutoPlay] DISASTER click failed: " + ex.Message);
			}
			_globalCooldown = 0.6f;
			_disasterSeen = false;
			_disasterStep++;
			_disasterStepStart = Time.time;
			if (_disasterStep >= DisasterSeqSteps.Length)
			{
				_disasterSeqActive = false;
				Plugin.WarnBoth("[AutoPlay] DISASTER retreat sequence COMPLETE — battle re-entered, awaiting the next start-battle roll.");
			}
		}
	}

	private static bool LabelMatchesSpec(string label, string spec)
	{
		string text = (label ?? "").Trim();
		if (text.Length == 0 || string.IsNullOrEmpty(spec))
		{
			return false;
		}
		string[] array = spec.Split('|');
		for (int i = 0; i < array.Length; i++)
		{
			if (text.Equals(array[i].Trim(), StringComparison.Ordinal))
			{
				return true;
			}
		}
		return false;
	}

	public static void ArmNetherErrorWatch(float seconds)
	{
		double until = MainThreadDispatcher.MonotonicSeconds + Math.Max(0f, seconds);
		lock (_monoStateLock)
		{
			_netherErrorWatchUntilMono = until;
		}
	}

	public static string DescribeSceneState()
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_006f: Unknown result type (might be due to invalid IL or missing references)
		//IL_007a: Expected O, but got Unknown
		//IL_008d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0098: Expected O, but got Unknown
		string value;
		try
		{
			Scene activeScene = SceneManager.GetActiveScene();
			value = activeScene.name ?? "?";
		}
		catch
		{
			value = "?";
		}
		int num = 0;
		int num2 = 0;
		bool flag = false;
		try
		{
			Il2CppReferenceArray<Object> val = HookProfiler.Sweep(Il2CppType.Of<Button>());
			if (val != null)
			{
				int length = ((Il2CppArrayBase<Object>)(object)val).Length;
				for (int i = 0; i < length; i++)
				{
					Button val2;
					try
					{
						val2 = ((Il2CppObjectBase)((Il2CppArrayBase<Object>)(object)val)[i]).TryCast<Button>();
					}
					catch
					{
						continue;
					}
					if ((Object)val2 == (Object)null)
					{
						continue;
					}
					GameObject gameObject;
					try
					{
						gameObject = ((Component)val2).gameObject;
					}
					catch
					{
						continue;
					}
					if (!((Object)gameObject == (Object)null) && gameObject.activeInHierarchy)
					{
						num++;
						string text = ((Object)gameObject).name ?? "";
						if (text.IndexOf("BaseButton_S_Explore_", StringComparison.Ordinal) >= 0)
						{
							num2++;
						}
						if (!flag && text.IndexOf("Button_ConfirmParty", StringComparison.Ordinal) >= 0)
						{
							flag = true;
						}
					}
				}
			}
		}
		catch
		{
		}
		return $"scene={value} buttons={num} battleHud={num2} floorMap={flag}";
	}

	public static bool IsBattleUiLive()
	{
		//IL_003f: Unknown result type (might be due to invalid IL or missing references)
		//IL_004a: Expected O, but got Unknown
		//IL_005c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0067: Expected O, but got Unknown
		Il2CppReferenceArray<Object> val = HookProfiler.Sweep(Il2CppType.Of<Button>());
		if (val == null)
		{
			return false;
		}
		int length = ((Il2CppArrayBase<Object>)(object)val).Length;
		for (int i = 0; i < length; i++)
		{
			Button val2;
			try
			{
				val2 = ((Il2CppObjectBase)((Il2CppArrayBase<Object>)(object)val)[i]).TryCast<Button>();
			}
			catch
			{
				continue;
			}
			if ((Object)val2 == (Object)null)
			{
				continue;
			}
			GameObject gameObject;
			try
			{
				gameObject = ((Component)val2).gameObject;
			}
			catch
			{
				continue;
			}
			if ((Object)gameObject == (Object)null || !gameObject.activeInHierarchy || !((Behaviour)val2).isActiveAndEnabled || !((Selectable)val2).interactable)
			{
				continue;
			}
			string text = ((Object)gameObject).name ?? "";
			string[] battleHudButtonMarkers = BattleHudButtonMarkers;
			foreach (string value in battleHudButtonMarkers)
			{
				if (text.IndexOf(value, StringComparison.Ordinal) >= 0)
				{
					return true;
				}
			}
		}
		return false;
	}

	private bool HandleNetherErrorDialog(bool battleHudLive)
	{
		//IL_0043: Unknown result type (might be due to invalid IL or missing references)
		//IL_004e: Expected O, but got Unknown
		double nowMono = MainThreadDispatcher.MonotonicSeconds;
		double watchUntilMono;
		lock (_monoStateLock)
		{
			watchUntilMono = _netherErrorWatchUntilMono;
		}
		if (nowMono > watchUntilMono)
		{
			return false;
		}
		if (nowMono - _lastNetherErrorFallbackMono < 60.0)
		{
			return false;
		}
		bool flag = ScreenHasText(ErrorDialogMarkers);
		bool flag2 = false;
		if (!flag)
		{
			try
			{
				flag2 = battleHudLive && (Object)FindButtonByLabelExact("OK") != (Object)null;
			}
			catch
			{
				flag2 = false;
			}
		}
		if (!flag && !flag2)
		{
			_okOverBattleSinceMono = -1.0;
			if (nowMono - _lastErrProbeDumpMono >= 5.0)
			{
				_lastErrProbeDumpMono = nowMono;
				DumpShortScreenTexts();
			}
			return false;
		}
		if (!flag)
		{
			if (_okOverBattleSinceMono < 0.0)
			{
				_okOverBattleSinceMono = nowMono;
				Plugin.WarnBoth("[AutoPlay] OK dialog over a live battle HUD — error signature, confirming for 1.5s. " + DescribeSceneState());
				DumpShortScreenTexts();
				return true;
			}
			if (nowMono - _okOverBattleSinceMono < 1.5)
			{
				return true;
			}
		}
		_okOverBattleSinceMono = -1.0;
		_lastNetherErrorFallbackMono = nowMono;
		lock (_monoStateLock)
		{
			_netherErrorWatchUntilMono = 0.0;
		}
		Plugin.ErrorBoth("[AutoPlay] エラーが発生しました dialog detected inside Nether reroll window — falling back to title reload instead of clicking OK forever.");
		DropAnalyzer.NetherFallbackTitleReload("エラー dialog detected");
		return true;
	}

	private bool HandleStaminaExhausted(bool battleHudLive)
	{
		//IL_009e: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a9: Expected O, but got Unknown
		if (!StaminaGuard)
		{
			return false;
		}
		double nowMono = MainThreadDispatcher.MonotonicSeconds;
		if (_staminaSeen && IsStaminaSeenExpired(_staminaSeenSinceMono, nowMono))
		{
			Plugin.WarnBoth("[AutoPlay] スタミナダイアログ 60s timeout — resetting stamina detection state.");
			_staminaSeen = false;
			_staminaCancelClicked = false;
		}
		if (battleHudLive && !_staminaSeen)
		{
			if (nowMono - _staminaLastCheckMono < 2.0)
			{
				return false;
			}
			_staminaLastCheckMono = nowMono;
		}
		if (!ScreenHasText(StaminaDialogMarkers))
		{
			if (_staminaSeen)
			{
				bool shouldStop = ResolveStaminaDialogDismissal(_staminaSeen, _staminaCancelClicked, ref _staminaSeen, ref _staminaCancelClicked);
				if (shouldStop)
				{
					Plugin.WarnBoth("[AutoPlay] スタミナ回復ダイアログを閉じました。スタミナ切れのため自動リロールを停止します。スタミナ回復後に手動で再開してください。");
					Stop("スタミナ切れ (stamina exhausted)");
				}
				else
				{
					Plugin.WarnBoth("[AutoPlay] スタミナ回復ダイアログが手動で閉じられました（プラグインのキャンセルクリックなし）— 自動停止しません。");
				}
			}
			return false;
		}
		_disasterSeqActive = false;
		RetryChallenge = false;
		if (!_staminaSeen)
		{
			_staminaSeen = true;
			_staminaSeenSinceMono = nowMono;
			_staminaCancelClicked = false;
			Plugin.WarnBoth("[AutoPlay] スタミナ切れ検出（スタミナの回復ダイアログ）。再挑戦を停止し、キャンセルで閉じます（使用するは押しません）。");
			return true;
		}
		if (nowMono - _staminaSeenSinceMono < _preClickDelay)
		{
			return true;
		}
		if (_globalCooldown > 0f)
		{
			return true;
		}
		Button val = FindButtonByLabelExact("キャンセル") ?? FindButtonByLabelExact("取消");
		if ((Object)val != (Object)null)
		{
			Plugin.WarnBoth("[AutoPlay] CLICK キャンセル (スタミナ回復ダイアログを閉じる)");
			try
			{
				((UnityEvent)val.onClick).Invoke();
				_staminaCancelClicked = true;
			}
			catch (Exception ex)
			{
				Plugin.ErrorBoth("[AutoPlay] キャンセル click failed: " + ex.Message);
			}
			_globalCooldown = 0.6f;
		}
		else
		{
			Plugin.WarnBoth("[AutoPlay] キャンセル ボタンが見つかりません。使用するは押さず、そのまま自動リロールを停止します。");
			_staminaSeen = false;
			_staminaCancelClicked = false;
			Stop("スタミナ切れ (stamina exhausted, no キャンセル)");
		}
		return true;
	}

	private static void DumpShortScreenTexts()
	{
		//IL_0048: Unknown result type (might be due to invalid IL or missing references)
		//IL_0053: Expected O, but got Unknown
		//IL_006c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0077: Expected O, but got Unknown
		try
		{
			List<string> list = new List<string>();
			Il2CppReferenceArray<Object> val = HookProfiler.Sweep(Il2CppType.Of<TMP_Text>());
			if (val != null)
			{
				int length = ((Il2CppArrayBase<Object>)(object)val).Length;
				for (int i = 0; i < length; i++)
				{
					TMP_Text val2;
					try
					{
						val2 = ((Il2CppObjectBase)((Il2CppArrayBase<Object>)(object)val)[i]).TryCast<TMP_Text>();
					}
					catch
					{
						continue;
					}
					if ((Object)val2 == (Object)null)
					{
						continue;
					}
					GameObject gameObject;
					try
					{
						gameObject = ((Component)val2).gameObject;
					}
					catch
					{
						continue;
					}
					if ((Object)gameObject == (Object)null || !gameObject.activeInHierarchy)
					{
						continue;
					}
					string text;
					try
					{
						text = val2.text;
					}
					catch
					{
						continue;
					}
					if (string.IsNullOrEmpty(text))
					{
						continue;
					}
					text = text.Replace("\r", " ").Replace("\n", " ").Trim();
					if (text.Length >= 4 && text.Length <= 48 && !list.Contains(text))
					{
						list.Add(text);
						if (list.Count >= 24)
						{
							break;
						}
					}
				}
			}
			if (list.Count > 0)
			{
				Plugin.LogBoth("[ErrProbe] visible texts (" + list.Count + "): " + string.Join(" | ", list));
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[ErrProbe] dump failed: " + ex.Message);
		}
	}

	private static bool ScreenHasText(string[] markers)
	{
		//IL_003d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0048: Expected O, but got Unknown
		//IL_0110: Unknown result type (might be due to invalid IL or missing references)
		//IL_011b: Expected O, but got Unknown
		//IL_005a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0065: Expected O, but got Unknown
		//IL_012e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0139: Expected O, but got Unknown
		try
		{
			Il2CppReferenceArray<Object> val = HookProfiler.Sweep(Il2CppType.Of<TMP_Text>());
			if (val != null)
			{
				int length = ((Il2CppArrayBase<Object>)(object)val).Length;
				for (int i = 0; i < length; i++)
				{
					TMP_Text val2;
					try
					{
						val2 = ((Il2CppObjectBase)((Il2CppArrayBase<Object>)(object)val)[i]).TryCast<TMP_Text>();
					}
					catch
					{
						continue;
					}
					if ((Object)val2 == (Object)null)
					{
						continue;
					}
					GameObject gameObject;
					try
					{
						gameObject = ((Component)val2).gameObject;
					}
					catch
					{
						continue;
					}
					if ((Object)gameObject == (Object)null || !gameObject.activeInHierarchy)
					{
						continue;
					}
					string text;
					try
					{
						text = val2.text;
					}
					catch
					{
						continue;
					}
					if (string.IsNullOrEmpty(text))
					{
						continue;
					}
					string[] array = markers;
					foreach (string value in array)
					{
						if (text.IndexOf(value, StringComparison.Ordinal) >= 0)
						{
							return true;
						}
					}
				}
			}
		}
		catch
		{
		}
		try
		{
			Il2CppReferenceArray<Object> val3 = HookProfiler.Sweep(Il2CppType.Of<Text>());
			if (val3 != null)
			{
				int length2 = ((Il2CppArrayBase<Object>)(object)val3).Length;
				for (int k = 0; k < length2; k++)
				{
					Text val4;
					try
					{
						val4 = ((Il2CppObjectBase)((Il2CppArrayBase<Object>)(object)val3)[k]).TryCast<Text>();
					}
					catch
					{
						continue;
					}
					if ((Object)val4 == (Object)null)
					{
						continue;
					}
					GameObject gameObject2;
					try
					{
						gameObject2 = ((Component)val4).gameObject;
					}
					catch
					{
						continue;
					}
					if ((Object)gameObject2 == (Object)null || !gameObject2.activeInHierarchy)
					{
						continue;
					}
					string text2;
					try
					{
						text2 = val4.text;
					}
					catch
					{
						continue;
					}
					if (string.IsNullOrEmpty(text2))
					{
						continue;
					}
					string[] array = markers;
					foreach (string value2 in array)
					{
						if (text2.IndexOf(value2, StringComparison.Ordinal) >= 0)
						{
							return true;
						}
					}
				}
			}
		}
		catch
		{
		}
		return false;
	}

	private static Button FindButtonByLabelExact(string labelExact)
	{
		//IL_0043: Unknown result type (might be due to invalid IL or missing references)
		//IL_004e: Expected O, but got Unknown
		//IL_0061: Unknown result type (might be due to invalid IL or missing references)
		//IL_006c: Expected O, but got Unknown
		try
		{
			Il2CppReferenceArray<Object> val = HookProfiler.Sweep(Il2CppType.Of<Button>());
			if (val == null)
			{
				return null;
			}
			int length = ((Il2CppArrayBase<Object>)(object)val).Length;
			for (int i = 0; i < length; i++)
			{
				Button val2;
				try
				{
					val2 = ((Il2CppObjectBase)((Il2CppArrayBase<Object>)(object)val)[i]).TryCast<Button>();
				}
				catch
				{
					continue;
				}
				if ((Object)val2 == (Object)null)
				{
					continue;
				}
				GameObject gameObject;
				try
				{
					gameObject = ((Component)val2).gameObject;
				}
				catch
				{
					continue;
				}
				if (!((Object)gameObject == (Object)null) && gameObject.activeInHierarchy && ((Behaviour)val2).isActiveAndEnabled && ((Selectable)val2).interactable)
				{
					string label = GetLabel(gameObject);
					if (label != null && label.Equals(labelExact, StringComparison.Ordinal))
					{
						return val2;
					}
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private bool HandleTimeoutRetry()
	{
		//IL_011d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0128: Expected O, but got Unknown
		//IL_0051: Unknown result type (might be due to invalid IL or missing references)
		//IL_005c: Expected O, but got Unknown
		//IL_0075: Unknown result type (might be due to invalid IL or missing references)
		//IL_0080: Expected O, but got Unknown
		//IL_0100: Unknown result type (might be due to invalid IL or missing references)
		//IL_010b: Expected O, but got Unknown
		Il2CppReferenceArray<Object> val = HookProfiler.Sweep(Il2CppType.Of<Button>());
		if (val == null)
		{
			_timeoutSeen = false;
			return false;
		}
		Button val2 = null;
		string value = null;
		string value2 = null;
		int length = ((Il2CppArrayBase<Object>)(object)val).Length;
		for (int i = 0; i < length; i++)
		{
			Button val3;
			try
			{
				val3 = ((Il2CppObjectBase)((Il2CppArrayBase<Object>)(object)val)[i]).TryCast<Button>();
			}
			catch
			{
				continue;
			}
			if ((Object)val3 == (Object)null)
			{
				continue;
			}
			GameObject gameObject;
			try
			{
				gameObject = ((Component)val3).gameObject;
			}
			catch
			{
				continue;
			}
			if ((Object)gameObject == (Object)null || !gameObject.activeInHierarchy || !((Behaviour)val3).isActiveAndEnabled || !((Selectable)val3).interactable)
			{
				continue;
			}
			string label = GetLabel(gameObject);
			string text = ((Object)gameObject).name ?? "";
			string text2 = label + text;
			string[] timeoutRetryKeywords = TimeoutRetryKeywords;
			foreach (string value3 in timeoutRetryKeywords)
			{
				if (text2.IndexOf(value3, StringComparison.OrdinalIgnoreCase) >= 0)
				{
					val2 = val3;
					value = text;
					value2 = label;
					break;
				}
			}
			if ((Object)val2 != (Object)null)
			{
				break;
			}
		}
		if ((Object)val2 == (Object)null)
		{
			_timeoutSeen = false;
			return false;
		}
		if (!_timeoutSeen)
		{
			_timeoutSeen = true;
			_timeoutSeenSince = Time.time;
			Plugin.WarnBoth($"[AutoPlay] TIMEOUT popup seen ('{value2}#{value}') — network retry; settling {1f}s.");
			return true;
		}
		if (Time.time - _timeoutSeenSince < 1f)
		{
			return true;
		}
		if (Time.time - _lastTimeoutClick < 4f)
		{
			return true;
		}
		_lastTimeoutClick = Time.time;
		Plugin.WarnBoth($"[AutoPlay] CLICK リトライ (timeout retry) label='{value2}' name='{value}'");
		try
		{
			((UnityEvent)val2.onClick).Invoke();
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[AutoPlay] リトライ click failed: " + ex.Message);
		}
		_globalCooldown = 0.6f;
		return true;
	}

	private bool HandleRetry()
	{
		//IL_012a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0135: Expected O, but got Unknown
		//IL_005e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0069: Expected O, but got Unknown
		//IL_0082: Unknown result type (might be due to invalid IL or missing references)
		//IL_008d: Expected O, but got Unknown
		//IL_010d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0118: Expected O, but got Unknown
		if (_globalCooldown > 0f)
		{
			return _retrySeen;
		}
		Il2CppReferenceArray<Object> val = HookProfiler.Sweep(Il2CppType.Of<Button>());
		if (val == null)
		{
			return false;
		}
		Button val2 = null;
		string value = null;
		string value2 = null;
		int length = ((Il2CppArrayBase<Object>)(object)val).Length;
		for (int i = 0; i < length; i++)
		{
			Button val3;
			try
			{
				val3 = ((Il2CppObjectBase)((Il2CppArrayBase<Object>)(object)val)[i]).TryCast<Button>();
			}
			catch
			{
				continue;
			}
			if ((Object)val3 == (Object)null)
			{
				continue;
			}
			GameObject gameObject;
			try
			{
				gameObject = ((Component)val3).gameObject;
			}
			catch
			{
				continue;
			}
			if ((Object)gameObject == (Object)null || !gameObject.activeInHierarchy || !((Behaviour)val3).isActiveAndEnabled || !((Selectable)val3).interactable)
			{
				continue;
			}
			string label = GetLabel(gameObject);
			string text = ((Object)gameObject).name ?? "";
			string text2 = label + text;
			string[] retryKeywords = RetryKeywords;
			foreach (string value3 in retryKeywords)
			{
				if (text2.IndexOf(value3, StringComparison.OrdinalIgnoreCase) >= 0)
				{
					val2 = val3;
					value = text;
					value2 = label;
					break;
				}
			}
			if ((Object)val2 != (Object)null)
			{
				break;
			}
		}
		if ((Object)val2 == (Object)null)
		{
			_retrySeen = false;
			return false;
		}
		if (!_retrySeen)
		{
			_retrySeen = true;
			_retrySeenSince = Time.time;
			Plugin.LogBoth($"[AutoPlay] 再挑戦 seen ('{value2}#{value}') — waiting {_retrySettleSec}s before click.");
			return true;
		}
		if (Time.time - _retrySeenSince < _retrySettleSec)
		{
			return true;
		}
		Plugin.WarnBoth($"[AutoPlay] CLICK 再挑戦 (re-challenge) label='{value2}' name='{value}'");
		try
		{
			((UnityEvent)val2.onClick).Invoke();
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[AutoPlay] 再挑戦 click failed: " + ex.Message);
		}
		_retrySeen = false;
		_globalCooldown = ((Time.time < _slowUntil) ? _errorSlowClickSec : 0.6f);
		return true;
	}

	private bool HandleClearReentry()
	{
		//IL_002b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0036: Expected O, but got Unknown
		if (!ClearReentryViaRetryCall)
		{
			_clearSeen = false;
			return false;
		}
		if (_globalCooldown > 0f)
		{
			return _clearSeen;
		}
		OthersBattleResultViewController val = FindOthersBattleResultController();
		if ((Object)val == (Object)null)
		{
			_clearSeen = false;
			return false;
		}
		if (!_clearSeen)
		{
			_clearSeen = true;
			_clearSeenSince = Time.time;
			Plugin.WarnBoth($"[AutoPlay] CLEAR result screen with NO 再挑戦 button (hidden-retry stage) — settling {_clearReentrySettleSec}s before calling OnRetryButtonClicked().");
			return true;
		}
		if (Time.time - _clearSeenSince < _clearReentrySettleSec)
		{
			return true;
		}
		Plugin.WarnBoth("[AutoPlay] Invoking OthersBattleResultViewController.OnRetryButtonClicked() (hidden 再挑戦) to re-enter the stage.");
		if (!InvokeNoArg(val, "OnRetryButtonClicked"))
		{
			Plugin.ErrorBoth("[AutoPlay] OnRetryButtonClicked invoke FAILED — stage NOT re-entered. Re-enter manually; verify the method name/signature.");
		}
		_clearSeen = false;
		_globalCooldown = ((Time.time < _slowUntil) ? _errorSlowClickSec : Math.Max(0.6f, 4f));
		return true;
	}

	private static OthersBattleResultViewController FindOthersBattleResultController()
	{
		//IL_0040: Unknown result type (might be due to invalid IL or missing references)
		//IL_004b: Expected O, but got Unknown
		//IL_0055: Unknown result type (might be due to invalid IL or missing references)
		//IL_0060: Expected O, but got Unknown
		try
		{
			Il2CppReferenceArray<Object> val = HookProfiler.Sweep(Il2CppType.Of<OthersBattleResultViewController>());
			if (val == null)
			{
				return null;
			}
			int length = ((Il2CppArrayBase<Object>)(object)val).Length;
			for (int i = 0; i < length; i++)
			{
				OthersBattleResultViewController val2;
				try
				{
					val2 = ((Il2CppObjectBase)((Il2CppArrayBase<Object>)(object)val)[i]).TryCast<OthersBattleResultViewController>();
				}
				catch
				{
					continue;
				}
				if ((Object)val2 == (Object)null)
				{
					continue;
				}
				try
				{
					if ((Object)((Component)val2).gameObject != (Object)null && ((Component)val2).gameObject.activeInHierarchy)
					{
						return val2;
					}
				}
				catch
				{
				}
			}
			return null;
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[AutoPlay] FindOthersBattleResultController: " + ex.Message);
			return null;
		}
	}

	private static bool InvokeNoArg(object instance, string methodName)
	{
		try
		{
			Type type = instance.GetType();
			MethodInfo method = type.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
			if (method == null)
			{
				Plugin.ErrorBoth($"[AutoPlay] Method '{methodName}' (no-arg) not found on {type.FullName}.");
				return false;
			}
			method.Invoke(instance, null);
			return true;
		}
		catch (Exception value)
		{
			Plugin.ErrorBoth($"[AutoPlay] InvokeNoArg {methodName} failed: {value}");
			return false;
		}
	}

	private static void ClickScreenCenter()
	{
		if (IsBattleUiLive() || (Object)DropAnalyzer.FindNetherSubViewController() != (Object)null)
		{
			return;
		}
		//IL_0007: Unknown result type (might be due to invalid IL or missing references)
		//IL_0012: Expected O, but got Unknown
		//IL_0043: Unknown result type (might be due to invalid IL or missing references)
		//IL_0048: Unknown result type (might be due to invalid IL or missing references)
		//IL_0049: Unknown result type (might be due to invalid IL or missing references)
		//IL_004f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0056: Unknown result type (might be due to invalid IL or missing references)
		//IL_0057: Unknown result type (might be due to invalid IL or missing references)
		//IL_005e: Expected O, but got Unknown
		//IL_00e3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f2: Expected O, but got Unknown
		//IL_00f6: Unknown result type (might be due to invalid IL or missing references)
		//IL_0105: Expected O, but got Unknown
		//IL_0109: Unknown result type (might be due to invalid IL or missing references)
		//IL_0118: Expected O, but got Unknown
		//IL_008c: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			EventSystem current = EventSystem.current;
			if ((Object)current == (Object)null)
			{
				Plugin.WarnBoth("[AutoPlay] No EventSystem.current — cannot center-click.");
				return;
			}
			Vector2 val = new Vector2((float)Screen.width / 2f, (float)Screen.height * _centerYFrac);
			PointerEventData val2 = new PointerEventData(current)
			{
				position = val,
				button = (PointerEventData.InputButton)0,
				pressPosition = val
			};
			Il2CppSystem.Collections.Generic.List<RaycastResult> val3 = new Il2CppSystem.Collections.Generic.List<RaycastResult>();
			current.RaycastAll(val2, val3);
			if (val3.Count == 0)
			{
				Plugin.WarnBoth($"[AutoPlay] Center raycast at {val} hit nothing.");
			}
			else
			{
				GameObject val4 = (val2.pointerPress = val3[0].gameObject);
				GameObject val5 = val4;
				Plugin.WarnBoth("[AutoPlay] Center raycast → '" + ((Object)val5).name + "', dispatching pointer down/up/click.");
				ExecuteEvents.Execute<IPointerDownHandler>(val5, (BaseEventData)val2, ExecuteEvents.pointerDownHandler);
				ExecuteEvents.Execute<IPointerUpHandler>(val5, (BaseEventData)val2, ExecuteEvents.pointerUpHandler);
				ExecuteEvents.Execute<IPointerClickHandler>(val5, (BaseEventData)val2, ExecuteEvents.pointerClickHandler);
			}
		}
		catch (Exception value)
		{
			Plugin.ErrorBoth($"[AutoPlay] ClickScreenCenter failed: {value}");
		}
	}

	private static string GetLabel(GameObject go)
	{
		//IL_0009: Unknown result type (might be due to invalid IL or missing references)
		//IL_0014: Expected O, but got Unknown
		//IL_0040: Unknown result type (might be due to invalid IL or missing references)
		//IL_004b: Expected O, but got Unknown
		try
		{
			TMP_Text componentInChildren = go.GetComponentInChildren<TMP_Text>(true);
			if ((Object)componentInChildren != (Object)null && !string.IsNullOrEmpty(componentInChildren.text))
			{
				return componentInChildren.text.Trim();
			}
		}
		catch
		{
		}
		try
		{
			Text componentInChildren2 = go.GetComponentInChildren<Text>(true);
			if ((Object)componentInChildren2 != (Object)null && !string.IsNullOrEmpty(componentInChildren2.text))
			{
				return componentInChildren2.text.Trim();
			}
		}
		catch
		{
		}
		return null;
	}
}
