using System;
using System.Reflection;
using System.Text;
using Il2CppInterop.Runtime.Injection;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppSystem.Collections.Generic;
using Project.Master;
using Project.Nether.FloorSelection;
using UnityEngine;

using Object = UnityEngine.Object;
namespace AbyssSniff.Reroll;

public sealed class NetherAutoPather : MonoBehaviour
{
	private static NetherAutoPather _instance;

	private static float _settleSec = 2f;

	private static float _suppressUntil;

	private const float ScanInterval = 0.5f;

	private const float MoveRetrySec = 6f;

	private const float HeartbeatSec = 3f;

	private float _scanTimer;

	private int _curLevel = -1;

	private int _curIndex = -1;

	private float _arrivedAt = -1f;

	private static int _moveLevel = -1;

	private static int _moveIndex = -1;

	private static int _moveAttempts;

	private static double _moveBackoffUntilMono;

	private float _lastMoveTime = -1f;

	private float _lastLog;

	private static PropertyInfo _modelProp;

	private static FieldInfo _modelField;

	private static bool _resolved;

	private static bool _statusReadLogged;

	private static bool _floorReadLogged;

	private static FieldInfo _difficultyField;

	private static PropertyInfo _difficultyProp;

	private static bool _difficultyResolved;

	private static string LastNeighborDump = "";

	public static bool Enabled { get; set; }

	public NetherAutoPather(IntPtr ptr)
		: base(ptr)
	{
	}

	public static void Init(bool enabled, float settleSec)
	{
		//IL_0019: Unknown result type (might be due to invalid IL or missing references)
		//IL_0024: Expected O, but got Unknown
		//IL_0030: Unknown result type (might be due to invalid IL or missing references)
		//IL_0035: Unknown result type (might be due to invalid IL or missing references)
		//IL_003b: Expected O, but got Unknown
		//IL_003b: Unknown result type (might be due to invalid IL or missing references)
		Enabled = enabled;
		if (settleSec > 0f)
		{
			_settleSec = settleSec;
		}
		if (!((Object)_instance != (Object)null))
		{
			ClassInjector.RegisterTypeInIl2Cpp<NetherAutoPather>();
			GameObject val = new GameObject("AbyssSniff_NetherAutoPather");
			Object.DontDestroyOnLoad((Object)val);
			((Object)val).hideFlags = (HideFlags)61;
			_instance = val.AddComponent<NetherAutoPather>();
			Plugin.LogBoth($"[AutoPath] NetherAutoPather created. enabled={enabled}, settle={_settleSec}s (drives from live CurrentFloorModel).");
		}
	}

	public static void ClearSuppression()
	{
		_suppressUntil = 0f;
		Plugin.LogBoth("[AutoPath] re-entry cooldown cleared.");
	}

	public static void SuppressFor(float seconds)
	{
		float num = Time.time + Math.Max(0f, seconds);
		if (num > _suppressUntil)
		{
			_suppressUntil = num;
		}
		Plugin.LogBoth($"[AutoPath] re-entry cooldown armed for {Math.Max(0f, seconds):0.0}s.");
	}

	public static bool TryConsumeMoveBudget(int targetLv, int targetIx, double nowMono, ref int trackedLv, ref int trackedIx, ref int attempts, ref double backoffUntilMono)
	{
		if (trackedLv != targetLv || trackedIx != targetIx)
		{
			trackedLv = targetLv;
			trackedIx = targetIx;
			attempts = 0;
			backoffUntilMono = 0.0;
		}
		if (nowMono < backoffUntilMono)
		{
			return false;
		}
		if (attempts >= 3)
		{
			backoffUntilMono = nowMono + 30.0;
			attempts = 0;
			Plugin.WarnBoth($"[AutoPath] move budget exhausted for L{targetLv} idx{targetIx} — backing off 30s before probing again.");
			return false;
		}
		attempts++;
		return true;
	}

	public static void ResetMoveState()
	{
		_moveLevel = -1;
		_moveIndex = -1;
		_moveAttempts = 0;
		_moveBackoffUntilMono = 0.0;
	}

	private void Update()
	{
		if (!Enabled || !RerollToggles.Master)
		{
			return;
		}
		_scanTimer += Time.deltaTime;
		if (_scanTimer < 0.5f)
		{
			return;
		}
		_scanTimer = 0f;
		try
		{
			Tick();
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[AutoPath] Tick error: " + ex.Message);
		}
	}

	private void Tick()
	{
		//IL_0090: Unknown result type (might be due to invalid IL or missing references)
		//IL_009b: Expected O, but got Unknown
		//IL_0160: Unknown result type (might be due to invalid IL or missing references)
		//IL_0167: Expected I4, but got Unknown
		float time = Time.time;
		double nowMono = MainThreadDispatcher.MonotonicSeconds;
		bool flag = time - _lastLog >= 3f;
		if (time < _suppressUntil)
		{
			if (flag)
			{
				_lastLog = time;
				Plugin.LogBoth($"[AutoPath] re-entry cooldown: {_suppressUntil - time:0.0}s remaining.");
			}
			return;
		}
		if (NetherBuffPicker.IsBusy)
		{
			if (flag)
			{
				_lastLog = time;
				Plugin.LogBoth("[AutoPath] heartbeat: waiting for Buff selection/receive/confirmation flow to finish.");
			}
			return;
		}
		SubViewController val = DropAnalyzer.FindNetherSubViewController();
		if ((Object)val == (Object)null)
		{
			_curLevel = (_curIndex = -1);
			_arrivedAt = -1f;
			if (flag)
			{
				_lastLog = time;
				Plugin.LogBoth("[AutoPath] heartbeat: no live SubViewController (not on floor map / in battle / popup).");
			}
			return;
		}
		NetherModel netherModel = GetNetherModel(val);
			if (netherModel == null)
			{
			if (flag)
			{
				_lastLog = time;
				Plugin.LogBoth("[AutoPath] heartbeat: SubViewController present but _netherModel not readable yet.");
			}
				return;
			}
			try
			{
				int liveNetherId = (int)netherModel._NetherType_k__BackingField;
				if (liveNetherId == 1 || liveNetherId == 2)
				{
					NetherRoute.SetActiveNether(liveNetherId);
				}
				int liveErosion = netherModel._ErosionPoint_k__BackingField;
				if (liveErosion >= 0)
				{
					NetherRoute.SetCurrentErosion(liveErosion);
				}
				int liveDifficulty = TryReadDifficulty(netherModel);
				if (liveDifficulty > 0)
				{
					NetherRoute.SetActiveDifficulty(liveNetherId, liveDifficulty);
				}
			}
			catch (Exception ex)
			{
				if (flag)
				{
					_lastLog = time;
					Plugin.LogBoth("[AutoPath] live nether type/erosion unavailable: " + ex.Message);
				}
			}
			NetherDomainProfile activeProfile = NetherRoute.GetActiveProfile();
			if (activeProfile != null && !activeProfile.AutopathEnabled)
			{
				if (flag)
				{
					_lastLog = time;
					Plugin.LogBoth($"[AutoPath] heartbeat: autopath disabled for nether_id={activeProfile.NetherId}.");
				}
				return;
			}
			int statusInt = GetStatusInt(netherModel);
		NetherFloorModel val2 = null;
		try
		{
			val2 = netherModel._CurrentFloorModel_k__BackingField;
		}
		catch
		{
		}
		if (val2 == null)
		{
			if (flag)
			{
				_lastLog = time;
				Plugin.LogBoth($"[AutoPath] heartbeat: no CurrentFloorModel (status={statusInt}).");
			}
			return;
		}
		if (!DropAnalyzer.IsNetherTransitionPendingActive && !DropAnalyzer.IsReloadInFlightActive && (AutoPlayer.WaitingForResume || !DropAnalyzer.IsEvaluateGateOpen))
		{
			DropAnalyzer.ConfirmActiveGameplayLanding("NetherAutoPather live floor map", isNetherFloorMap: true);
		}
		if (DropAnalyzer.IsSceneTransitionBusy)
		{
			if (flag)
			{
				_lastLog = time;
				Plugin.LogBoth("[AutoPath] heartbeat: scene transition / landing gate busy — holding move.");
			}
			return;
		}
		int floorLevel_k__BackingField = val2._FloorLevel_k__BackingField;
		int floorIndex_k__BackingField = val2._FloorIndex_k__BackingField;
		int num = (int)val2._FloorType_k__BackingField;
		if (!_floorReadLogged)
		{
			_floorReadLogged = true;
			Plugin.LogBoth($"[AutoPath] FLOOR_FIELD_READ L{floorLevel_k__BackingField} idx{floorIndex_k__BackingField} type={num} (metadata backing fields).");
		}
		if (floorLevel_k__BackingField != _curLevel || floorIndex_k__BackingField != _curIndex)
		{
			_curLevel = floorLevel_k__BackingField;
			_curIndex = floorIndex_k__BackingField;
			_arrivedAt = time;
			_moveLevel = (_moveIndex = -1);
			_moveAttempts = 0;
			_moveBackoffUntilMono = 0.0;
			Plugin.LogBoth($"[AutoPath] arrived L{floorLevel_k__BackingField} idx{floorIndex_k__BackingField} ({NetherRoute.TypeName(num)}), status={statusInt}.");
		}
		bool flag2 = statusInt == 2 || statusInt == 3;
		if (!RerollToggles.AutoPath)
		{
			if (flag)
			{
				_lastLog = time;
				Plugin.LogBoth($"[AutoPath] heartbeat: AutoPath OFF — passive only L{floorLevel_k__BackingField} idx{floorIndex_k__BackingField} (F3 route overlay keeps updating), no auto move.");
			}
			return;
		}
		var (num2, num3, flag3) = PickNextNeighbor(val2);
		if (flag)
		{
			_lastLog = time;
			string value = ((!flag3) ? "no next on route (at exit / off-route / route empty)" : ((!flag2) ? $"waiting (status={statusInt}, not Play/Wait)" : ((time - _arrivedAt < _settleSec) ? $"settling ({time - _arrivedAt:0.0}/{_settleSec:0.0}s)" : ((num2 == _moveLevel && num3 == _moveIndex && time - _lastMoveTime < 6f) ? $"move to L{num2}idx{num3} issued, awaiting effect ({time - _lastMoveTime:0.0}/{6f:0.0}s)" : $"READY → move to L{num2}idx{num3}"))));
			Plugin.LogBoth($"[AutoPath] heartbeat: LIVE cur L{floorLevel_k__BackingField}idx{floorIndex_k__BackingField}({NetherRoute.TypeName(num)}) status={statusInt} nextOnRoute={(flag3 ? $"L{num2}idx{num3}" : "-")} — {value}");
		}
		if (flag3 && flag2 && !(time - _arrivedAt < _settleSec) && !(time - _lastMoveTime < 6f))
		{
			if (TryConsumeMoveBudget(num2, num3, nowMono, ref _moveLevel, ref _moveIndex, ref _moveAttempts, ref _moveBackoffUntilMono))
			{
				Plugin.WarnBoth($"[AutoPath] Moving L{floorLevel_k__BackingField}idx{floorIndex_k__BackingField} → L{num2}idx{num3} (route step, attempt {_moveAttempts}/3). candidates: {LastNeighborDump}");
				DropAnalyzer.MoveToNetherFloor(num2, num3);
				_lastMoveTime = time;
			}
		}
	}

	private static (int lv, int ix, bool found) PickNextNeighbor(NetherFloorModel cur)
	{
		//IL_00a4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a9: Unknown result type (might be due to invalid IL or missing references)
		//IL_0115: Unknown result type (might be due to invalid IL or missing references)
		//IL_011c: Expected I4, but got Unknown
		//IL_0181: Unknown result type (might be due to invalid IL or missing references)
		//IL_0188: Expected I4, but got Unknown
		try
		{
			List<NetherFloorModel> nextFloorModelList_k__BackingField = cur._NextFloorModelList_k__BackingField;
			if (nextFloorModelList_k__BackingField == null)
			{
				return (lv: -1, ix: -1, found: false);
			}
			Il2CppArrayBase<NetherFloorModel> items = nextFloorModelList_k__BackingField._items;
			int size = nextFloorModelList_k__BackingField._size;
			if (items == null || size <= 0 || size > items.Length)
			{
				return (lv: -1, ix: -1, found: false);
			}
			int num = -1;
			int item = -1;
			long num2 = long.MinValue;
			int num3 = -1;
			int item2 = -1;
			long num4 = long.MinValue;
			StringBuilder stringBuilder = new StringBuilder();
			for (int i = 0; i < size; i++)
			{
				NetherFloorModel val = items[i];
				if (val != null)
				{
					int floorLevel_k__BackingField = val._FloorLevel_k__BackingField;
					int floorIndex_k__BackingField = val._FloorIndex_k__BackingField;
					int floorPosition_k__BackingField = val._FloorPosition_k__BackingField;
					NetherFloorType floorType_k__BackingField = val._FloorType_k__BackingField;
					long num5 = NetherRoute.CellScore(floorLevel_k__BackingField, floorPosition_k__BackingField);
					StringBuilder stringBuilder2 = stringBuilder;
					StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(21, 5, stringBuilder2);
					handler.AppendLiteral("L");
					handler.AppendFormatted(floorLevel_k__BackingField);
					handler.AppendLiteral(" live");
					handler.AppendFormatted(floorIndex_k__BackingField);
					handler.AppendLiteral("/api");
					handler.AppendFormatted(floorPosition_k__BackingField);
					handler.AppendLiteral(" ");
					handler.AppendFormatted(NetherRoute.TypeName((int)floorType_k__BackingField));
					handler.AppendLiteral(" score=");
					handler.AppendFormatted((num5 == long.MinValue) ? "-" : num5.ToString());
					handler.AppendLiteral(" | ");
					stringBuilder2.Append(ref handler);
					if (num5 != long.MinValue && num5 > num2)
					{
						num2 = num5;
						num = floorLevel_k__BackingField;
						item = floorIndex_k__BackingField;
					}
					long num6 = TypePref((int)floorType_k__BackingField);
					if (num6 > num4)
					{
						num4 = num6;
						num3 = floorLevel_k__BackingField;
						item2 = floorIndex_k__BackingField;
					}
				}
			}
			LastNeighborDump = stringBuilder.ToString();
			if (num >= 0)
			{
				return (lv: num, ix: item, found: true);
			}
			if (num3 >= 0)
			{
				return (lv: num3, ix: item2, found: true);
			}
			return (lv: -1, ix: -1, found: false);
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[AutoPath] PickNextNeighbor: " + ex.Message);
			return (lv: -1, ix: -1, found: false);
		}
	}

	private static long TypePref(int floorType)
	{
		return floorType switch
		{
			3 => 30, 
			2 => 20, 
			1 => 10, 
			_ => 1, 
		};
	}

	private static NetherModel GetNetherModel(SubViewController svc)
	{
		//IL_00bf: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c5: Expected O, but got Unknown
		try
		{
			Type type = ((object)svc).GetType();
			if (!_resolved)
			{
				_resolved = true;
				_modelProp = type.GetProperty("_netherModel", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				if (_modelProp == null)
				{
					_modelField = type.GetField("_netherModel", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				}
				Plugin.LogBoth("[AutoPath] _netherModel accessor: " + ((_modelProp != null) ? "property" : ((_modelField != null) ? "field" : "NOT FOUND")) + ".");
			}
			object obj = ((_modelProp != null) ? _modelProp.GetValue(svc) : _modelField?.GetValue(svc));
			return (NetherModel)((obj is NetherModel) ? obj : null);
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[AutoPath] GetNetherModel: " + ex.Message);
			return null;
		}
	}

	private static int TryReadDifficulty(NetherModel model)
	{
		try
		{
			if (!_difficultyResolved)
			{
				_difficultyResolved = true;
				Type type = ((object)model).GetType();
				_difficultyProp = typeof(NetherModel).GetProperty("_DifficultyLevel_k__BackingField", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) ?? type.GetProperty("_DifficultyLevel_k__BackingField", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) ?? typeof(NetherModel).GetProperty("DifficultyLevel", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) ?? type.GetProperty("DifficultyLevel", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				if (_difficultyProp == null)
				{
					_difficultyField = typeof(NetherModel).GetField("_DifficultyLevel_k__BackingField", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) ?? type.GetField("_DifficultyLevel_k__BackingField", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				}
				Plugin.LogBoth("[AutoPath] _DifficultyLevel accessor: " + ((_difficultyProp != null) ? ("property " + _difficultyProp.Name) : ((_difficultyField != null) ? ("field " + _difficultyField.Name) : "NOT FOUND (difficulty falls back to NetherRoute)")));
			}
			object obj = ((_difficultyProp != null) ? _difficultyProp.GetValue(model) : _difficultyField?.GetValue(model));
			return (obj is int num) ? num : 0;
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[AutoPath] TryReadDifficulty: " + ex.Message);
			return 0;
		}
	}

	private static int GetStatusInt(NetherModel model)
	{
		//IL_0008: Unknown result type (might be due to invalid IL or missing references)
		//IL_000e: Expected I4, but got Unknown
		try
		{
			if (model == null)
			{
				return -1;
			}
			int num = (int)model._StatusType_k__BackingField;
			if (!_statusReadLogged)
			{
				_statusReadLogged = true;
				Plugin.LogBoth($"[AutoPath] STATUS_FIELD_READ status={num} (metadata backing field; native getter bypassed).");
			}
			return num;
		}
		catch
		{
			return -1;
		}
	}
}
