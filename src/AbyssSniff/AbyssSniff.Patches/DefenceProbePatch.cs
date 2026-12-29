using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace AbyssSniff.Patches;

public static class DefenceProbePatch
{
	private static Harmony _harmony;

	private static readonly string LogPath = Plugin.DataPath("defence_probe.log");

	private static readonly object _lock = new object();

	private static readonly Dictionary<int, (int, int)> _last = new Dictionary<int, (int, int)>();

	private static readonly Dictionary<Type, MethodInfo> _isBoss = new Dictionary<Type, MethodInfo>();

	private static readonly Dictionary<Type, MethodInfo> _getName = new Dictionary<Type, MethodInfo>();

	private static readonly Dictionary<Type, MethodInfo> _getBaseParam = new Dictionary<Type, MethodInfo>();

	private static MethodInfo _getDefence;

	private static readonly string DmgLogPath = Plugin.DataPath("damage_probe.log");

	private static int _dmgCount;

	private static int _dmgDiag;

	private const int DmgMax = 8000;

	private const int DiagMax = 40;

	private static Type _damageAttrType;

	private static Type _charStatusType;

	private static MethodInfo _mValue;

	private static MethodInfo _mExec;

	private static MethodInfo _mTarget;

	private static MethodInfo _mIsCrit;

	private static MethodInfo _mSkillType;

	private static MethodInfo _tryCastCS;

	public static int LastCount
	{
		get
		{
			lock (_lock)
			{
				return _last.Count;
			}
		}
	}

	public static void Initialize()
	{
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000f: Expected O, but got Unknown
		_harmony = new Harmony("com.abysssniff.defenceprobe");
		Hook("Project.Ingame.CharacterStatus");
		Hook("Project.Ingame.DisasterBoss.Components.DisasterBossStatus");
		HookDamageTaken();
		ProbeLog("=== DefenceProbe installed — 在 boss 身上疊不同減防 buff，觀察 total 變化 ===");
	}

	private static void Hook(string typeName)
	{
		//IL_0065: Unknown result type (might be due to invalid IL or missing references)
		//IL_0072: Expected O, but got Unknown
		try
		{
			Type type = FindType(typeName);
			if (type == null)
			{
				ProbeLog("type NOT FOUND: " + typeName);
				return;
			}
			MethodInfo methodInfo = AccessTools.Method(type, "TotalDefence", (Type[])null, (Type[])null);
			if (methodInfo == null)
			{
				ProbeLog("TotalDefence NOT FOUND on " + typeName);
				return;
			}
			_harmony.Patch((MethodBase)methodInfo, (HarmonyMethod)null, new HarmonyMethod(typeof(DefenceProbePatch), "Post_TotalDefence", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			ProbeLog("patched " + typeName + ".TotalDefence()");
		}
		catch (Exception ex)
		{
			ProbeLog("hook fail " + typeName + ": " + ex.Message);
		}
	}

	public static void Post_TotalDefence(object __instance, int __result)
	{
		long t = HookProfiler.T0();
		try
		{
			if (__instance == null)
			{
				return;
			}
			Type type = __instance.GetType();
			int num = -1;
			MethodInfo cached = GetCached(_getBaseParam, type, "get_CharacterBaseParameter");
			if (cached != null)
			{
				try
				{
					object obj = cached.Invoke(__instance, null);
					if (obj != null)
					{
						if (_getDefence == null)
						{
							_getDefence = AccessTools.Method(obj.GetType(), "get_Defence", (Type[])null, (Type[])null);
						}
						if (_getDefence != null)
						{
							num = (int)_getDefence.Invoke(obj, null);
						}
					}
				}
				catch
				{
				}
			}
			bool flag = type.Name == "DisasterBossStatus";
			if (!flag)
			{
				MethodInfo cached2 = GetCached(_isBoss, type, "get_IsBoss");
				if (cached2 != null)
				{
					try
					{
						flag = (bool)cached2.Invoke(__instance, null);
					}
					catch
					{
					}
				}
			}
			bool flag2 = num > 0 && __result != num;
			if (!flag && !flag2)
			{
				return;
			}
			int hashCode = RuntimeHelpers.GetHashCode(__instance);
			lock (_lock)
			{
				if (_last.TryGetValue(hashCode, out var value) && value.Item1 == num && value.Item2 == __result)
				{
					return;
				}
				_last[hashCode] = (num, __result);
			}
			string value2 = "?";
			MethodInfo cached3 = GetCached(_getName, type, "get_Name");
			if (cached3 != null)
			{
				try
				{
					value2 = cached3.Invoke(__instance, null)?.ToString() ?? "?";
				}
				catch
				{
				}
			}
			double num2 = ((num > 0) ? ((double)__result / (double)num) : 0.0);
			double value3 = ((num > 0) ? ((1.0 - num2) * 100.0) : 0.0);
			ProbeLog($"[DEF] {value2} base={num} total={__result}  減={value3:0.0}% (total/base=x{num2:0.000}) boss={flag}");
		}
		catch (Exception ex)
		{
			try
			{
				ProbeLog("Post_TotalDefence err: " + ex.Message);
			}
			catch
			{
			}
		}
		finally
		{
			HookProfiler.Add(HookProfiler.P.DefTotal, t);
		}
	}

	private static void HookDamageTaken()
	{
		//IL_0116: Unknown result type (might be due to invalid IL or missing references)
		//IL_0123: Expected O, but got Unknown
		try
		{
			Type type = FindType("Project.Ingame.CharacterBattleStatsRecord");
			if (type == null)
			{
				ProbeLog("CharacterBattleStatsRecord NOT FOUND");
				return;
			}
			MethodInfo methodInfo = AccessTools.GetDeclaredMethods(type).FirstOrDefault((MethodInfo x) => x.Name == "CountTakenDamage");
			if (methodInfo == null)
			{
				ProbeLog("CountTakenDamage NOT FOUND");
				return;
			}
			_damageAttrType = FindType("Project.Ingame.DamageAttribute");
			_charStatusType = FindType("Project.Ingame.CharacterStatus");
			if (_damageAttrType != null)
			{
				_mValue = AccessTools.Method(_damageAttrType, "get_Value", (Type[])null, (Type[])null);
				_mExec = AccessTools.Method(_damageAttrType, "get_Exec", (Type[])null, (Type[])null);
				_mTarget = AccessTools.Method(_damageAttrType, "get_Target", (Type[])null, (Type[])null);
				_mIsCrit = AccessTools.Method(_damageAttrType, "get_IsCritical", (Type[])null, (Type[])null);
				_mSkillType = AccessTools.Method(_damageAttrType, "get_SkillType", (Type[])null, (Type[])null);
			}
			_harmony.Patch((MethodBase)methodInfo, (HarmonyMethod)null, new HarmonyMethod(typeof(DefenceProbePatch), "Post_CountTakenDamage", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			DmgLog("=== DamageTaken probe installed — 讓怪打玩家幾下，記 (atk,def,傷害) ===");
			ProbeLog("patched CharacterBattleStatsRecord.CountTakenDamage()");
		}
		catch (Exception ex)
		{
			ProbeLog("HookDamageTaken fail: " + ex.Message);
		}
	}

	public static void Post_CountTakenDamage(object[] __args)
	{
		if (_dmgCount >= 8000)
		{
			return;
		}
		long t = HookProfiler.T0();
		try
		{
			if (__args == null || __args.Length == 0 || __args[0] == null || _mValue == null)
			{
				return;
			}
			object obj = __args[0];
			int num = SafeInt(_mValue, obj);
			bool flag = false;
			try
			{
				flag = (bool)_mIsCrit.Invoke(obj, null);
			}
			catch
			{
			}
			object register = ((_mTarget != null) ? _mTarget.Invoke(obj, null) : null);
			object register2 = ((_mExec != null) ? _mExec.Invoke(obj, null) : null);
			object stat = RegisterGetStatus(register);
			object stat2 = RegisterGetStatus(register2);
			if (_dmgDiag < 8)
			{
				DmgLog("[DIAG] Target " + DiagRegister(register));
			}
			string value = StatName(stat);
			string value2 = StatName(stat2);
			int num2 = StatCall(stat, "TotalDefence");
			int value3 = StatCall(stat2, "TotalAttack");
			bool flag2 = _dmgDiag < 40;
			if (flag2 || num2 >= 500)
			{
				if (flag2)
				{
					_dmgDiag++;
				}
				_dmgCount++;
				double value4 = ((num2 >= 0) ? ((double)num * Math.Sqrt(1 + num2)) : 0.0);
				DmgLog($"[DMG] 受={value}(def={num2}) 攻={value2}(atk={value3}) 傷害={num}{(flag ? " CRIT" : "")}" + ((num2 >= 0) ? $"  傷害×√(1+def)={value4:0}" : "  <受方status解析失敗>"));
				if (_dmgCount == 8000)
				{
					DmgLog($"=== 已達 {8000} 筆上限，停止記錄 ===");
				}
			}
		}
		catch (Exception ex)
		{
			try
			{
				DmgLog("err: " + ex.Message);
			}
			catch
			{
			}
		}
		finally
		{
			HookProfiler.Add(HookProfiler.P.DefTaken, t);
		}
	}

	private static object TryCastStatus(object c)
	{
		try
		{
			if (c == null || _charStatusType == null)
			{
				return null;
			}
			if (_tryCastCS == null)
			{
				MethodInfo methodInfo = c.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public).FirstOrDefault((MethodInfo m) => m.Name == "TryCast" && m.IsGenericMethodDefinition && m.GetParameters().Length == 0);
				if (methodInfo == null)
				{
					return null;
				}
				_tryCastCS = methodInfo.MakeGenericMethod(_charStatusType);
			}
			return _tryCastCS.Invoke(c, null);
		}
		catch
		{
			return null;
		}
	}

	private static object RegisterGetStatus(object register)
	{
		try
		{
			if (register == null || _charStatusType == null)
			{
				return null;
			}
			MethodInfo methodInfo = AccessTools.Method(register.GetType(), "get_Components", (Type[])null, (Type[])null);
			if (methodInfo == null)
			{
				return null;
			}
			object obj = methodInfo.Invoke(register, null);
			if (obj == null)
			{
				return null;
			}
			Type type = obj.GetType();
			MethodInfo methodInfo2 = AccessTools.Method(type, "get_Count", (Type[])null, (Type[])null);
			MethodInfo methodInfo3 = AccessTools.Method(type, "get_Item", (Type[])null, (Type[])null);
			if (methodInfo2 == null || methodInfo3 == null)
			{
				return null;
			}
			int num = (int)methodInfo2.Invoke(obj, null);
			for (int i = 0; i < num; i++)
			{
				object obj2 = TryCastStatus(methodInfo3.Invoke(obj, new object[1] { i }));
				if (obj2 != null)
				{
					return obj2;
				}
			}
			return null;
		}
		catch
		{
			return null;
		}
	}

	private static string DiagRegister(object register)
	{
		try
		{
			if (register == null)
			{
				return "register=null";
			}
			Type type = register.GetType();
			MethodInfo methodInfo = AccessTools.Method(type, "get_Components", (Type[])null, (Type[])null);
			if (methodInfo == null)
			{
				return "reg=" + type.Name + " (無 get_Components)";
			}
			object obj = methodInfo.Invoke(register, null);
			if (obj == null)
			{
				return "reg=" + type.Name + " components=null";
			}
			Type type2 = obj.GetType();
			int num = (int)AccessTools.Method(type2, "get_Count", (Type[])null, (Type[])null).Invoke(obj, null);
			MethodInfo methodInfo2 = AccessTools.Method(type2, "get_Item", (Type[])null, (Type[])null);
			for (int i = 0; i < num; i++)
			{
				object obj2 = TryCastStatus(methodInfo2.Invoke(obj, new object[1] { i }));
				if (obj2 != null)
				{
					return $"reg=comps[{num}] → CharacterStatus 命中@{i} name={StatName(obj2)} def={StatCall(obj2, "TotalDefence")}";
				}
			}
			return $"reg=comps[{num}] → 無 CharacterStatus（TryCast 全失敗）";
		}
		catch (Exception ex)
		{
			return "diag err: " + ex.Message;
		}
	}

	private static string StatName(object stat)
	{
		if (stat == null)
		{
			return "?";
		}
		try
		{
			return GetCached(_getName, stat.GetType(), "get_Name")?.Invoke(stat, null)?.ToString() ?? "?";
		}
		catch
		{
			return "?";
		}
	}

	private static int StatCall(object stat, string method)
	{
		if (stat == null)
		{
			return -1;
		}
		try
		{
			MethodInfo methodInfo = AccessTools.Method(stat.GetType(), method, (Type[])null, (Type[])null);
			return (methodInfo != null) ? ((int)methodInfo.Invoke(stat, null)) : (-1);
		}
		catch
		{
			return -1;
		}
	}

	private static int SafeInt(MethodInfo m, object obj)
	{
		try
		{
			return (int)m.Invoke(obj, null);
		}
		catch
		{
			return -1;
		}
	}

	private static MethodInfo GetCached(Dictionary<Type, MethodInfo> cache, Type t, string name)
	{
		if (cache.TryGetValue(t, out var value))
		{
			return value;
		}
		return cache[t] = AccessTools.Method(t, name, (Type[])null, (Type[])null);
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

	private static void ProbeLog(string label)
	{
		if (Plugin.FileLogEnabled)
		{
			try
			{
				lock (_lock)
				{
					File.AppendAllText(LogPath, $"[{DateTime.Now:HH:mm:ss.fff}] {label}{Environment.NewLine}");
				}
			}
			catch
			{
			}
		}
		try
		{
			Plugin.Log.LogWarning((object)("[DefenceProbe] " + label));
		}
		catch
		{
		}
	}

	private static void DmgLog(string line)
	{
		if (!Plugin.FileLogEnabled)
		{
			return;
		}
		try
		{
			lock (_lock)
			{
				File.AppendAllText(DmgLogPath, $"[{DateTime.Now:HH:mm:ss.fff}] {line}{Environment.NewLine}");
			}
		}
		catch
		{
		}
	}
}
