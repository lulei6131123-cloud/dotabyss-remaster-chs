using System;
using System.IO;
using AbyssSniff.Patches;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

using Object = UnityEngine.Object;
namespace AbyssSniff.Reroll;

public class MainThreadDispatcher : MonoBehaviour
{
	private static MainThreadDispatcher _instance;

	private static Action _pendingAction;

	private float _pendingDelay;

	private float _timer;

	private bool _waiting;

	private static readonly string BailMarker = Plugin.DataPath("BAIL_BATTLE");

	private static readonly string NetherMoveMarker = Plugin.DataPath("NETHER_MOVE");

	private static readonly string DpsResetMarker = Plugin.DataPath("DPS_RESET");

	private static readonly string DpsOffMarker = Plugin.DataPath("DPS_OFF");

	private bool _dpsOffSeen;

	private float _bailPollTimer;

	public MainThreadDispatcher(IntPtr ptr)
		: base(ptr)
	{
	}

	public static void Init()
	{
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_0010: Expected O, but got Unknown
		//IL_001c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0021: Unknown result type (might be due to invalid IL or missing references)
		//IL_0027: Expected O, but got Unknown
		//IL_0027: Unknown result type (might be due to invalid IL or missing references)
		if (!((Object)_instance != (Object)null))
		{
			ClassInjector.RegisterTypeInIl2Cpp<MainThreadDispatcher>();
			GameObject val = new GameObject("AbyssSniff_Dispatcher");
			Object.DontDestroyOnLoad((Object)val);
			((Object)val).hideFlags = (HideFlags)61;
			_instance = val.AddComponent<MainThreadDispatcher>();
			Plugin.LogBoth("[Dispatcher] MainThreadDispatcher registered and created.");
		}
	}

	public static void ScheduleOnMainThread(Action action, float delaySec)
	{
		//IL_000b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0016: Expected O, but got Unknown
		_pendingAction = action;
		if ((Object)_instance != (Object)null)
		{
			_instance._pendingDelay = delaySec;
			_instance._timer = 0f;
			_instance._waiting = true;
			Plugin.LogBoth($"[Dispatcher] Scheduled action with {delaySec}s delay.");
		}
		else
		{
			Plugin.ErrorBoth("[Dispatcher] No instance! Cannot schedule.");
		}
	}

	private void OnGUI()
	{
		try
		{
			BossResistanceOverlay.OnGUI();
		}
		catch
		{
		}
		try
		{
			DpsOverlay.OnGUI();
		}
		catch
		{
		}
		try
		{
			RerollPanel.OnGUI();
		}
		catch
		{
		}
		try
		{
			ToastOverlay.OnGUI();
		}
		catch
		{
		}
		try
		{
			UpdateNotifier.OnGUI();
		}
		catch
		{
		}
	}

	private void Update()
	{
		try
		{
			if (Input.GetKeyDown((KeyCode)288))
			{
				DropAnalyzer.ToggleRank5();
			}
			if (Input.GetKeyDown((KeyCode)286))
			{
				Plugin.WarnBoth("[DpsProbe] F5 — reset DPS stats.");
				DpsProbePatch.Reset();
			}
			if (Input.GetKeyDown((KeyCode)293))
			{
				if (Input.GetKey((KeyCode)304) || Input.GetKey((KeyCode)303))
				{
					DpsOverlay.Toggle();
				}
				else
				{
					DpsProbePatch.ToggleEnabled();
				}
			}
			if (Input.GetKeyDown((KeyCode)282))
			{
				DpsOverlay.SetSort(DpsOverlay.SortKey.Total);
			}
			if (Input.GetKeyDown((KeyCode)283))
			{
				DpsOverlay.SetSort(DpsOverlay.SortKey.Boss);
			}
			if (Input.GetKeyDown((KeyCode)284))
			{
				RerollToggles.ToggleRouteOverlay();
			}
			if (Input.GetKeyDown((KeyCode)285))
			{
				RerollToggles.ToggleBossResistanceOverlay();
			}
			if (Input.GetKeyDown((KeyCode)287))
			{
				RerollPanel.Toggle();
			}
		}
		catch
		{
		}
		HookProfiler.Tick();
		ForceChainAuto.Tick();
		ManaGemUnequipPatch.Tick();
		_bailPollTimer += Time.deltaTime;
		if (_bailPollTimer >= 0.5f)
		{
			_bailPollTimer = 0f;
			try
			{
				HookProfiler.PollMarker();
				if (File.Exists(BailMarker))
				{
					try
					{
						File.Delete(BailMarker);
					}
					catch
					{
					}
					Plugin.WarnBoth("[Bail] " + BailMarker + " seen — exiting battle via ResultDefeat().");
					DropAnalyzer.BailViaExplorationDefeat();
				}
				if (File.Exists(NetherMoveMarker))
				{
					string text = null;
					try
					{
						text = File.ReadAllText(NetherMoveMarker).Trim();
					}
					catch
					{
					}
					try
					{
						File.Delete(NetherMoveMarker);
					}
					catch
					{
					}
					string[] array = (text ?? "").Split(',');
					if (array.Length == 2 && int.TryParse(array[0].Trim(), out var result) && int.TryParse(array[1].Trim(), out var result2))
					{
						Plugin.WarnBoth($"[NetherMove] {NetherMoveMarker} seen — invoking OnFloorClickedEventAsync(L{result}, idx{result2}).");
						DropAnalyzer.MoveToNetherFloor(result, result2);
					}
					else
					{
						Plugin.ErrorBoth("[NetherMove] Bad marker content '" + text + "' — expected \"level,index\" e.g. \"82,1\".");
					}
				}
				if (File.Exists(DpsResetMarker))
				{
					try
					{
						File.Delete(DpsResetMarker);
					}
					catch
					{
					}
					Plugin.WarnBoth("[DpsProbe] " + DpsResetMarker + " seen — resetting DPS stats.");
					DpsProbePatch.Reset();
				}
				bool flag = File.Exists(DpsOffMarker);
				if (flag != _dpsOffSeen)
				{
					_dpsOffSeen = flag;
					DpsProbePatch.SetEnabled(!flag, flag ? (DpsOffMarker + " 出現") : (DpsOffMarker + " 移除"));
				}
			}
			catch (Exception ex)
			{
				Plugin.ErrorBoth("[Bail] marker poll failed: " + ex.Message);
			}
		}
		if (!_waiting)
		{
			return;
		}
		_timer += Time.deltaTime;
		if (_timer < _pendingDelay)
		{
			return;
		}
		_waiting = false;
		Action pendingAction = _pendingAction;
		_pendingAction = null;
		if (pendingAction == null)
		{
			return;
		}
		Plugin.LogBoth("[Dispatcher] Executing scheduled action on main thread.");
		try
		{
			pendingAction();
		}
		catch (Exception value)
		{
			Plugin.ErrorBoth($"[Dispatcher] Action failed: {value}");
		}
	}
}
