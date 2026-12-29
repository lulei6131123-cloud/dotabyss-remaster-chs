using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using AbyssSniff.Reroll;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using Project;
using Project.Ingame;
using Project.User;
using UnityEngine;

using Object = UnityEngine.Object;
namespace AbyssSniff.Patches;

public static class BossResistanceOverlay
{
	private sealed class Identity
	{
		public bool IsBoss;

		public string Name;
	}

	private sealed class Row
	{
		public int DynamicRise;

		public int BaseResistance = -1;
	}

	private sealed class Attempt
	{
		public AbnormalConditionType Type;

		public int RawApply;

		public int CalculatedApply;

		public int Resistance;

		public int Effective;

		public bool RollObserved;

		public bool Success;
	}

	private sealed class BossState
	{
		public IntPtr Key;

		public string Name;

		public int RiseStep;

		public int DecreasePerSecond;

		public float LastSeen;

		public float NextBaseProbe;

		public readonly Dictionary<AbnormalConditionType, Row> Rows = new Dictionary<AbnormalConditionType, Row>();

		public Attempt LastAttempt;
	}

	public sealed class RowSnapshot
	{
		public AbnormalConditionType Type;

		public int DynamicRise;

		public int BaseResistance;
	}

	public sealed class Snapshot
	{
		public string Name;

		public int RiseStep;

		public int DecreasePerSecond;

		public float LastSeen;

		public List<RowSnapshot> Rows;

		public AbnormalConditionType AttemptType;

		public int RawApply;

		public int CalculatedApply;

		public int Resistance;

		public int Effective;

		public bool HasAttempt;

		public bool RollObserved;

		public bool Success;
	}

	private const float PanelWidth = 610f;

	private const float PanelTop = 112f;

	private const float RowHeight = 21f;

	private const float Pad = 8f;

	private static readonly AbnormalConditionType[] Types;

	private static readonly object Gate;

	private static readonly Dictionary<IntPtr, Identity> IdentityCache;

	private static readonly Dictionary<IntPtr, BossState> Bosses;

	private static IntPtr _latestBoss;

	private static bool _resolverReady;

	private static Type _characterStatusType;

	private static Type _disasterBossStatusType;

	private static MethodInfo _tryCastCharacter;

	private static MethodInfo _tryCastDisasterBoss;

	private static Texture2D _texture;

	private static GUIStyle _titleStyle;

	private static GUIStyle _rowStyle;

	private static GUIStyle _rightStyle;

	private static GUIStyle _attemptStyle;

	private static bool _stylesReady;

	public static bool TryTrackBoss(AbnormalConditionController controller, out string bossName)
	{
		bossName = null;
		if ((Object)(object)controller == (Object)null)
		{
			return false;
		}
		IntPtr intPtr = NativePointer((Il2CppObjectBase)(object)controller);
		if (intPtr == IntPtr.Zero)
		{
			return false;
		}
		Identity value;
		lock (Gate)
		{
			if (IdentityCache.TryGetValue(intPtr, out value))
			{
				bossName = value.Name;
				return value.IsBoss;
			}
		}
		value = ResolveIdentity(controller);
		if (value == null)
		{
			return false;
		}
		lock (Gate)
		{
			IdentityCache[intPtr] = value;
		}
		bossName = value.Name;
		if (value.IsBoss)
		{
			lock (Gate)
			{
				EnsureBossState(intPtr, value.Name);
				_latestBoss = intPtr;
			}
		}
		return value.IsBoss;
	}

	public static void SyncBoss(AbnormalConditionController controller, bool probeBuiltIn = true)
	{
		//IL_00e0: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b0: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bb: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b4: Unknown result type (might be due to invalid IL or missing references)
		//IL_01cb: Unknown result type (might be due to invalid IL or missing references)
		//IL_0128: Unknown result type (might be due to invalid IL or missing references)
		//IL_012c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0142: Unknown result type (might be due to invalid IL or missing references)
		//IL_0225: Unknown result type (might be due to invalid IL or missing references)
		//IL_023c: Unknown result type (might be due to invalid IL or missing references)
		if (!TryTrackBoss(controller, out var bossName))
		{
			return;
		}
		IntPtr intPtr = NativePointer((Il2CppObjectBase)(object)controller);
		if (intPtr == IntPtr.Zero)
		{
			return;
		}
		float realtimeSinceStartup = Time.realtimeSinceStartup;
		bool flag = false;
		lock (Gate)
		{
			BossState bossState = EnsureBossState(intPtr, bossName);
			if (probeBuiltIn && realtimeSinceStartup >= bossState.NextBaseProbe)
			{
				bossState.NextBaseProbe = realtimeSinceStartup + 1f;
				flag = true;
			}
		}
		int riseStep = SafePermille(controller.ResistanceRiseValue);
		int decreasePerSecond = SafePermille(controller.ResistanceDecreaseValue);
		Dictionary<AbnormalConditionType, int> dictionary = new Dictionary<AbnormalConditionType, int>(Types.Length);
		Il2CppSystem.Collections.Generic.Dictionary<AbnormalConditionType, ValuePermille> resistanceRiseValue = controller._resistanceRiseValue;
		AbnormalConditionType[] types = Types;
		ValuePermille val2 = default(ValuePermille);
		foreach (AbnormalConditionType val in types)
		{
			int value = 0;
			try
			{
				if (resistanceRiseValue != null && resistanceRiseValue.TryGetValue(val, out val2) && val2 != null)
				{
					value = Math.Max(0, val2.Value);
				}
			}
			catch
			{
			}
			dictionary[val] = value;
		}
		Dictionary<AbnormalConditionType, int> dictionary2 = null;
		if (flag)
		{
			try
			{
				IConditionResistanceAccessor conditionResistanceAccessor = controller._conditionResistanceAccessor;
				if (conditionResistanceAccessor != null)
				{
					dictionary2 = new Dictionary<AbnormalConditionType, int>(Types.Length);
					types = Types;
					foreach (AbnormalConditionType val3 in types)
					{
						int num = SafePermille(conditionResistanceAccessor.GetConditionResistance(val3, (ValuePermille)null));
						if (num >= 0)
						{
							dictionary2[val3] = num;
						}
					}
				}
			}
			catch
			{
				dictionary2 = null;
			}
		}
		lock (Gate)
		{
			BossState bossState2 = EnsureBossState(intPtr, bossName);
			bossState2.RiseStep = riseStep;
			bossState2.DecreasePerSecond = decreasePerSecond;
			bossState2.LastSeen = realtimeSinceStartup;
			foreach (KeyValuePair<AbnormalConditionType, int> item in dictionary)
			{
				if (!bossState2.Rows.TryGetValue(item.Key, out var value2))
				{
					value2 = (bossState2.Rows[item.Key] = new Row());
				}
				value2.DynamicRise = item.Value;
			}
			if (dictionary2 != null)
			{
				foreach (KeyValuePair<AbnormalConditionType, int> item2 in dictionary2)
				{
					if (!bossState2.Rows.TryGetValue(item2.Key, out var value3))
					{
						value3 = (bossState2.Rows[item2.Key] = new Row());
					}
					value3.BaseResistance = item2.Value;
				}
			}
			_latestBoss = intPtr;
		}
	}

	public static void RecordAttempt(AbnormalConditionController controller, string bossName, AbnormalConditionType type, int rawApply, int calculatedApply, int resistance, int baseResistance, int effective, bool rollObserved, bool success)
	{
		//IL_0044: Unknown result type (might be due to invalid IL or missing references)
		//IL_0054: Unknown result type (might be due to invalid IL or missing references)
		//IL_0081: Unknown result type (might be due to invalid IL or missing references)
		//IL_0082: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)controller == (Object)null)
		{
			return;
		}
		IntPtr intPtr = NativePointer((Il2CppObjectBase)(object)controller);
		if (intPtr == IntPtr.Zero)
		{
			return;
		}
		SyncBoss(controller, probeBuiltIn: false);
		lock (Gate)
		{
			BossState bossState = EnsureBossState(intPtr, bossName);
			if (!bossState.Rows.TryGetValue(type, out var value))
			{
				value = (bossState.Rows[type] = new Row());
			}
			if (baseResistance >= 0 && value.BaseResistance < 0)
			{
				value.BaseResistance = baseResistance;
			}
			bossState.LastAttempt = new Attempt
			{
				Type = type,
				RawApply = rawApply,
				CalculatedApply = calculatedApply,
				Resistance = resistance,
				Effective = effective,
				RollObserved = rollObserved,
				Success = success
			};
			bossState.LastSeen = Time.realtimeSinceStartup;
			_latestBoss = intPtr;
		}
	}

	public static void OnGUI()
	{
		if (!RerollToggles.BossResistanceOverlay)
		{
			return;
		}
		Snapshot snapshot = GetSnapshot();
		if (snapshot == null || Time.realtimeSinceStartup - snapshot.LastSeen > 1.5f)
		{
			return;
		}
		EnsureStyles();
		float num = 41f + (float)snapshot.Rows.Count * 21f + (snapshot.HasAttempt ? 30f : 0f);
		float num2 = Mathf.Max(0f, ((float)Screen.width - 610f) * 0.5f);
		float num3 = 112f;
		GUI.color = new Color(0.02f, 0.03f, 0.05f, 0.84f);
		GUI.DrawTexture(new Rect(num2, num3, 610f, num), (Texture)(object)_texture);
		GUI.color = Color.white;
		float num4 = num3 + 8f;
		GUI.Label(new Rect(num2 + 8f, num4, 594f, 24f), $"Boss 异常抗性｜{snapshot.Name}｜衰减系数：蓄积×{Percent(snapshot.DecreasePerSecond)}/游戏秒", _titleStyle);
		num4 += 25f;
		foreach (RowSnapshot row in snapshot.Rows)
		{
			int num5 = ((row.BaseResistance >= 0) ? (row.BaseResistance + row.DynamicRise) : (-1));
			string text = TypeName(row.Type);
			string text2 = ((num5 >= 0) ? $"总 {Percent(num5),6} ＝ 基础 {Percent(row.BaseResistance),6} ＋ 蓄积 {Percent(row.DynamicRise),6}" : $"总     --  ｜ 蓄积 {Percent(row.DynamicRise),6}");
			double permille = (double)(row.DynamicRise * Math.Max(0, snapshot.DecreasePerSecond)) / 1000.0;
			string text3 = $"成功时 +{Percent(snapshot.RiseStep)}\u3000目前 -{Percent(permille)}/游戏秒";
			GUI.Label(new Rect(num2 + 8f, num4, 62f, 21f), text, _rowStyle);
			GUI.Label(new Rect(num2 + 72f, num4, 330f, 21f), text2, _rowStyle);
			GUI.Label(new Rect(num2 + 398f, num4, 204f, 21f), text3, _rightStyle);
			num4 += 21f;
		}
		if (snapshot.HasAttempt)
		{
			GUI.color = new Color(1f, 1f, 1f, 0.1f);
			GUI.DrawTexture(new Rect(num2 + 8f, num4 + 2f, 594f, 25f), (Texture)(object)_texture);
			GUI.color = Color.white;
			string value = ((!snapshot.RollObserved) ? "NO ROLL" : (snapshot.Success ? "SUCCESS" : "RESIST"));
			_attemptStyle.normal.textColor = ((!snapshot.RollObserved) ? new Color(0.85f, 0.85f, 0.85f) : (snapshot.Success ? new Color(0.35f, 1f, 0.45f) : new Color(1f, 0.42f, 0.3f)));
			string value2 = ((snapshot.CalculatedApply >= 0 && snapshot.Resistance >= 0) ? ("计算施加 " + Percent(snapshot.CalculatedApply) + " − 抗性 " + Percent(snapshot.Resistance)) : ("名义施加 " + Percent(snapshot.RawApply)));
			string value3 = ((snapshot.Effective >= 0) ? ("＝ 实抽 " + Percent(snapshot.Effective)) : "");
			GUI.Label(new Rect(num2 + 8f + 5f, num4 + 3f, 584f, 23f), $"最近：{TypeName(snapshot.AttemptType)}\u3000{value2} {value3}\u3000→ {value}", _attemptStyle);
		}
	}

	private static Snapshot GetSnapshot()
	{
		//IL_00a9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c9: Unknown result type (might be due to invalid IL or missing references)
		//IL_0123: Unknown result type (might be due to invalid IL or missing references)
		//IL_0128: Unknown result type (might be due to invalid IL or missing references)
		lock (Gate)
		{
			if (_latestBoss == IntPtr.Zero || !Bosses.TryGetValue(_latestBoss, out var value))
			{
				return null;
			}
			Snapshot snapshot = new Snapshot
			{
				Name = (string.IsNullOrWhiteSpace(value.Name) ? "Boss" : value.Name),
				RiseStep = value.RiseStep,
				DecreasePerSecond = value.DecreasePerSecond,
				LastSeen = value.LastSeen,
				Rows = new List<RowSnapshot>(Types.Length)
			};
			AbnormalConditionType[] types = Types;
			foreach (AbnormalConditionType val in types)
			{
				value.Rows.TryGetValue(val, out var value2);
				snapshot.Rows.Add(new RowSnapshot
				{
					Type = val,
					DynamicRise = (value2?.DynamicRise ?? 0),
					BaseResistance = (value2?.BaseResistance ?? (-1))
				});
			}
			if (value.LastAttempt != null)
			{
				Attempt lastAttempt = value.LastAttempt;
				snapshot.HasAttempt = true;
				snapshot.AttemptType = lastAttempt.Type;
				snapshot.RawApply = lastAttempt.RawApply;
				snapshot.CalculatedApply = lastAttempt.CalculatedApply;
				snapshot.Resistance = lastAttempt.Resistance;
				snapshot.Effective = lastAttempt.Effective;
				snapshot.RollObserved = lastAttempt.RollObserved;
				snapshot.Success = lastAttempt.Success;
			}
			return snapshot;
		}
	}

	private static BossState EnsureBossState(IntPtr key, string name)
	{
		//IL_0039: Unknown result type (might be due to invalid IL or missing references)
		//IL_0040: Unknown result type (might be due to invalid IL or missing references)
		if (!Bosses.TryGetValue(key, out var value))
		{
			value = new BossState
			{
				Key = key,
				Name = (name ?? "Boss")
			};
			AbnormalConditionType[] types = Types;
			foreach (AbnormalConditionType key2 in types)
			{
				value.Rows[key2] = new Row();
			}
			Bosses[key] = value;
		}
		else if (!string.IsNullOrWhiteSpace(name))
		{
			value.Name = name;
		}
		return value;
	}

	private static Identity ResolveIdentity(AbnormalConditionController controller)
	{
		try
		{
			EnsureResolver();
			object register = controller._register;
			if (register == null)
			{
				return null;
			}
			object obj = AccessTools.Method(register.GetType(), "get_Components", (Type[])null, (Type[])null)?.Invoke(register, null);
			if (obj == null)
			{
				return null;
			}
			MethodInfo methodInfo = AccessTools.Method(obj.GetType(), "get_Count", (Type[])null, (Type[])null);
			MethodInfo methodInfo2 = AccessTools.Method(obj.GetType(), "get_Item", (Type[])null, (Type[])null);
			if (methodInfo == null || methodInfo2 == null)
			{
				return null;
			}
			int num = (int)methodInfo.Invoke(obj, null);
			object obj2 = null;
			object obj3 = null;
			for (int i = 0; i < num; i++)
			{
				object obj4 = methodInfo2.Invoke(obj, new object[1] { i });
				if (obj4 != null)
				{
					if (obj2 == null)
					{
						obj2 = SafeTryCast(_tryCastCharacter, obj4);
					}
					if (obj3 == null)
					{
						obj3 = SafeTryCast(_tryCastDisasterBoss, obj4);
					}
				}
			}
			if (obj3 != null)
			{
				return new Identity
				{
					IsBoss = true,
					Name = SafeName(obj3)
				};
			}
			if (obj2 != null)
			{
				bool isBoss = SafeBool(obj2, "get_IsBoss");
				return new Identity
				{
					IsBoss = isBoss,
					Name = SafeName(obj2)
				};
			}
			return new Identity
			{
				IsBoss = false,
				Name = null
			};
		}
		catch
		{
			return null;
		}
	}

	private static void EnsureResolver()
	{
		if (!_resolverReady)
		{
			_resolverReady = true;
			_characterStatusType = FindType("Project.Ingame.CharacterStatus");
			_disasterBossStatusType = FindType("Project.Ingame.DisasterBoss.Components.DisasterBossStatus");
			MethodInfo methodInfo = typeof(Il2CppObjectBase).GetMethods(BindingFlags.Instance | BindingFlags.Public).FirstOrDefault((MethodInfo m) => m.Name == "TryCast" && m.IsGenericMethodDefinition && m.GetParameters().Length == 0);
			if (methodInfo != null && _characterStatusType != null)
			{
				_tryCastCharacter = methodInfo.MakeGenericMethod(_characterStatusType);
			}
			if (methodInfo != null && _disasterBossStatusType != null)
			{
				_tryCastDisasterBoss = methodInfo.MakeGenericMethod(_disasterBossStatusType);
			}
		}
	}

	private static object SafeTryCast(MethodInfo method, object value)
	{
		if (method == null || value == null)
		{
			return null;
		}
		try
		{
			return method.Invoke(value, null);
		}
		catch
		{
			return null;
		}
	}

	private static string SafeName(object status)
	{
		if (status == null)
		{
			return "Boss";
		}
		try
		{
			return AccessTools.Method(status.GetType(), "get_Name", (Type[])null, (Type[])null)?.Invoke(status, null)?.ToString() ?? "Boss";
		}
		catch
		{
			return "Boss";
		}
	}

	private static bool SafeBool(object value, string getter)
	{
		if (value == null)
		{
			return false;
		}
		try
		{
			return (bool)(AccessTools.Method(value.GetType(), getter, (Type[])null, (Type[])null)?.Invoke(value, null) ?? ((object)false));
		}
		catch
		{
			return false;
		}
	}

	private static Type FindType(string fullName)
	{
		Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
		for (int i = 0; i < assemblies.Length; i++)
		{
			Type type = assemblies[i].GetType(fullName);
			if (type != null)
			{
				return type;
			}
		}
		return null;
	}

	private static IntPtr NativePointer(Il2CppObjectBase value)
	{
		if (value == null || value.WasCollected)
		{
			return IntPtr.Zero;
		}
		return value.Pointer;
	}

	private static int SafePermille(ValuePermille value)
	{
		try
		{
			return (value != null) ? value.Value : (-1);
		}
		catch
		{
			return -1;
		}
	}

	private static string Percent(int permille)
	{
		if (permille >= 0)
		{
			return $"{(double)permille / 10.0:0.#}%";
		}
		return "--";
	}

	private static string Percent(double permille)
	{
		if (!(permille < 0.0))
		{
			return $"{permille / 10.0:0.###}%";
		}
		return "--";
	}

	private static string TypeName(AbnormalConditionType type)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0002: Unknown result type (might be due to invalid IL or missing references)
		//IL_0020: Expected I4, but got Unknown
		return ((int)type - 1) switch
		{
			0 => "灼烧", 
			1 => "冻结", 
			2 => "石化", 
			3 => "麻痹", 
			4 => "魅惑", 
			5 => "丧失", 
			100 => "地狱业火", 
			_ => ((object)type).ToString(), 
		};
	}

	private static void EnsureStyles()
	{
		//IL_000c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0016: Expected O, but got Unknown
		//IL_001d: Unknown result type (might be due to invalid IL or missing references)
		//IL_003d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0042: Unknown result type (might be due to invalid IL or missing references)
		//IL_004a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0051: Unknown result type (might be due to invalid IL or missing references)
		//IL_005d: Expected O, but got Unknown
		//IL_0076: Unknown result type (might be due to invalid IL or missing references)
		//IL_0080: Unknown result type (might be due to invalid IL or missing references)
		//IL_0085: Unknown result type (might be due to invalid IL or missing references)
		//IL_008d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0094: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a0: Expected O, but got Unknown
		//IL_00b9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d0: Unknown result type (might be due to invalid IL or missing references)
		//IL_00dc: Expected O, but got Unknown
		//IL_00f5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ff: Unknown result type (might be due to invalid IL or missing references)
		//IL_0104: Unknown result type (might be due to invalid IL or missing references)
		//IL_010c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0113: Unknown result type (might be due to invalid IL or missing references)
		//IL_011f: Expected O, but got Unknown
		if (!_stylesReady)
		{
			_texture = new Texture2D(1, 1, (TextureFormat)4, false);
			_texture.SetPixel(0, 0, Color.white);
			_texture.Apply();
			((Object)_texture).hideFlags = (HideFlags)61;
			_titleStyle = new GUIStyle
			{
				fontSize = 15,
				fontStyle = (FontStyle)1,
				alignment = (TextAnchor)4
			};
			_titleStyle.normal.textColor = new Color(1f, 0.83f, 0.32f);
			_rowStyle = new GUIStyle
			{
				fontSize = 12,
				fontStyle = (FontStyle)1,
				alignment = (TextAnchor)3
			};
			_rowStyle.normal.textColor = new Color(0.94f, 0.96f, 1f);
			_rightStyle = new GUIStyle
			{
				fontSize = 11,
				alignment = (TextAnchor)5
			};
			_rightStyle.normal.textColor = new Color(0.65f, 0.82f, 1f);
			_attemptStyle = new GUIStyle
			{
				fontSize = 12,
				fontStyle = (FontStyle)1,
				alignment = (TextAnchor)4
			};
			ImguiFontHelper.ApplyFont(_titleStyle, _rowStyle, _rightStyle, _attemptStyle);
			_stylesReady = true;
		}
	}

	static BossResistanceOverlay()
	{
		AbnormalConditionType[] array = new AbnormalConditionType[6]
		{
			(AbnormalConditionType)1,
			(AbnormalConditionType)2,
			(AbnormalConditionType)3,
			(AbnormalConditionType)4,
			(AbnormalConditionType)5,
			(AbnormalConditionType)6
		};
		Types = (AbnormalConditionType[])(object)array;
		Gate = new object();
		IdentityCache = new Dictionary<IntPtr, Identity>();
		Bosses = new Dictionary<IntPtr, BossState>();
	}
}
