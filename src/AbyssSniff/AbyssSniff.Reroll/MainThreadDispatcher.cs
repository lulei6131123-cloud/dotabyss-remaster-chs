using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using AbyssSniff.Patches;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

using Object = UnityEngine.Object;
namespace AbyssSniff.Reroll;

public class MainThreadDispatcher : MonoBehaviour
{
	public enum Slot
	{
		SceneTransition,
		Disaster,
		ExplorationDefeat,
		NetherMove
	}

	private sealed class ScheduledEntry
	{
		public Slot Slot;

		public Action Callback;

		public double DueAtMono;

		public long Generation;
	}

	private static MainThreadDispatcher _instance;

	private static readonly object SlotSync = new object();

	private static readonly Dictionary<Slot, ScheduledEntry> _slots = new Dictionary<Slot, ScheduledEntry>();

	private static readonly Slot[] AllSlots = new Slot[4]
	{
		Slot.SceneTransition,
		Slot.Disaster,
		Slot.ExplorationDefeat,
		Slot.NetherMove
	};

	private static long _generation = 1;

	private static Func<double> _clockOverride;

	private static readonly string BailMarker = Plugin.DataPath("BAIL_BATTLE");

	private static readonly string NetherMoveMarker = Plugin.DataPath("NETHER_MOVE");

	private static readonly string DpsResetMarker = Plugin.DataPath("DPS_RESET");

	private static readonly string DpsOffMarker = Plugin.DataPath("DPS_OFF");

	private bool _dpsOffSeen;

	private float _bailPollTimer;

	public static double MonotonicSeconds => (_clockOverride != null) ? _clockOverride() : ((double)Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency);

	public static long CurrentGeneration
	{
		get
		{
			lock (SlotSync)
			{
				return _generation;
			}
		}
	}

	public static void SetClockForTest(Func<double> clockOverride)
	{
		_clockOverride = clockOverride;
	}

	public MainThreadDispatcher(IntPtr ptr)
		: base(ptr)
	{
	}

	public static void Init()
	{
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_0010: Expected O, but got Unknown
		//IL_001c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0021: Expected O, but got Unknown
		//IL_0027: Unknown result type (might be due to invalid IL or missing references)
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
		ScheduleOnMainThread(Slot.SceneTransition, action, delaySec);
	}

	public static void ScheduleOnMainThread(Slot slot, Action action, float delaySec)
	{
		if (action == null)
		{
			return;
		}
		double dueAt = MonotonicSeconds + Math.Max(0.0, delaySec);
		long gen;
		lock (SlotSync)
		{
			gen = _generation;
			_slots[slot] = new ScheduledEntry
			{
				Slot = slot,
				Callback = action,
				DueAtMono = dueAt,
				Generation = gen
			};
		}
		if (!System.Object.ReferenceEquals(_instance, null))
		{
			Plugin.LogBoth($"[Dispatcher] Scheduled action with {delaySec}s delay (slot={slot}, gen={gen}).");
		}
		else
		{
			Plugin.LogBoth($"[Dispatcher] No instance yet — slot {slot} stored for pump (delay={delaySec}s, gen={gen}).");
		}
	}

	public static long InvalidateAllScheduled(string reason)
	{
		long gen;
		int cleared;
		lock (SlotSync)
		{
			_generation++;
			gen = _generation;
			cleared = _slots.Count;
			_slots.Clear();
		}
		Plugin.WarnBoth($"[Dispatcher] InvalidateAllScheduled ({reason}) — generation={gen}, cleared={cleared}; queued actions are now stale.");
		return gen;
	}

	public static void CancelSlot(Slot slot, string reason = null)
	{
		bool removed;
		lock (SlotSync)
		{
			removed = _slots.Remove(slot);
		}
		if (removed)
		{
			if (!string.IsNullOrEmpty(reason))
			{
				Plugin.WarnBoth($"[Dispatcher] CancelSlot({slot}) — {reason}");
			}
			else
			{
				Plugin.LogBoth($"[Dispatcher] CancelSlot({slot}) — cleared.");
			}
		}
	}

	public static int PumpDueActions()
	{
		List<ScheduledEntry> due = new List<ScheduledEntry>();
		lock (SlotSync)
		{
			double now = MonotonicSeconds;
			List<Slot> dueSlots = new List<Slot>();
			foreach (Slot slot in AllSlots)
			{
				if (_slots.TryGetValue(slot, out var entry) && now >= entry.DueAtMono)
				{
					dueSlots.Add(slot);
					due.Add(entry);
				}
			}
			foreach (Slot item in dueSlots)
			{
				_slots.Remove(item);
			}
		}
		int executed = 0;
		foreach (ScheduledEntry item2 in due)
		{
			if (item2.Generation != CurrentGeneration)
			{
				Plugin.LogBoth($"[Dispatcher] Discarding stale action (slot={item2.Slot}, gen={item2.Generation}, current={CurrentGeneration}).");
				continue;
			}
			Plugin.LogBoth($"[Dispatcher] Executing scheduled action on main thread (slot={item2.Slot}).");
			try
			{
				item2.Callback();
				executed++;
			}
			catch (Exception value)
			{
				Plugin.ErrorBoth($"[Dispatcher] Action failed (slot={item2.Slot}): {value}");
			}
		}
		return executed;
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
		PumpDueActions();
	}
}
