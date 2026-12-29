using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Core.Logging.Interpolation;
using BepInEx.Logging;
using HarmonyLib;

namespace AbyssSniff.Patches;

public static class AccessoryProbePatch
{
	private static Harmony _harmony;

	private static readonly string LogPath = Plugin.DataPath("accessory_probe.log");

	private static readonly string ArmFile = Plugin.DataPath("ACC_PROBE");

	private static readonly object _lock = new object();

	private const int MaxRows = 3000;

	private static readonly HashSet<long> _seen = new HashSet<long>();

	private static int _rows;

	private static bool _headerWritten;

	private static MethodInfo _mMasterId;

	private static MethodInfo _mTableId;

	private static MethodInfo _mName;

	private static MethodInfo _mRank;

	private static MethodInfo _mRarity;

	private static MethodInfo _mParamType;

	private static MethodInfo _mTotalParam;

	private static MethodInfo _mBaseParam;

	private static MethodInfo _mAdditionParam;

	private static MethodInfo _mQualityType;

	private static MethodInfo _mAppraisalCount;

	private static MethodInfo _mNeedAppraisal;

	private static MethodInfo _mItemPower;

	private static MethodInfo _mLotValue;

	private static MethodInfo _mLotMin;

	private static MethodInfo _mLotMax;

	private static MethodInfo _mLotResult;

	private static MethodInfo _eId;

	private static MethodInfo _eMasterId;

	private static MethodInfo _eUpCount;

	private static MethodInfo _eQuality;

	private static MethodInfo _eIsAppraisal;

	private static MethodInfo _eAppraisalCount;

	private static bool _accessorsReady;

	public static void Initialize()
	{
		//IL_00a0: Unknown result type (might be due to invalid IL or missing references)
		//IL_00aa: Expected O, but got Unknown
		//IL_001f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0025: Expected O, but got Unknown
		//IL_0065: Unknown result type (might be due to invalid IL or missing references)
		//IL_006b: Expected O, but got Unknown
		//IL_0124: Unknown result type (might be due to invalid IL or missing references)
		//IL_0131: Expected O, but got Unknown
		try
		{
			bool flag;
			try
			{
				flag = File.Exists(ArmFile);
			}
			catch
			{
				flag = false;
			}
			bool flag2 = default(bool);
			if (!flag)
			{
				try
				{
					ManualLogSource log = Plugin.Log;
					BepInExWarningLogInterpolatedStringHandler val = new BepInExWarningLogInterpolatedStringHandler(55, 1, out flag2);
					if (flag2)
					{
						((BepInExLogInterpolatedStringHandler)val).AppendLiteral("[AccessoryProbe] 未安裝（控制檔 ");
						((BepInExLogInterpolatedStringHandler)val).AppendFormatted<string>(ArmFile);
						((BepInExLogInterpolatedStringHandler)val).AppendLiteral(" 不存在）。任務已完成，且 07-31 更新後這條路會閃退。");
					}
					log.LogWarning(val);
					return;
				}
				catch
				{
					return;
				}
			}
			try
			{
				ManualLogSource log2 = Plugin.Log;
				BepInExWarningLogInterpolatedStringHandler val = new BepInExWarningLogInterpolatedStringHandler(66, 1, out flag2);
				if (flag2)
				{
					((BepInExLogInterpolatedStringHandler)val).AppendLiteral("[AccessoryProbe] 控制檔 ");
					((BepInExLogInterpolatedStringHandler)val).AppendFormatted<string>(ArmFile);
					((BepInExLogInterpolatedStringHandler)val).AppendLiteral(" 存在 → 安裝 probe。⚠\ufe0f 07-31 更新後此路徑曾 native crash。");
				}
				log2.LogWarning(val);
			}
			catch
			{
			}
			_harmony = new Harmony("com.abysssniff.accessoryprobe");
			Type type = FindType("Project.User.AccessoryData");
			if (type == null)
			{
				ProbeLog("type NOT FOUND: Project.User.AccessoryData");
				return;
			}
			MethodInfo methodInfo = AccessTools.GetDeclaredMethods(type).FirstOrDefault((MethodInfo x) => x.Name == "Apply");
			if (methodInfo == null)
			{
				ProbeLog("AccessoryData.Apply NOT FOUND");
				return;
			}
			_harmony.Patch((MethodBase)methodInfo, (HarmonyMethod)null, new HarmonyMethod(typeof(AccessoryProbePatch), "Post_Apply", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			ProbeLog("=== AccessoryProbe installed — patched AccessoryData.Apply(AccessoryEntity) ===");
		}
		catch (Exception ex)
		{
			ProbeLog("Initialize fail: " + ex.Message);
		}
	}

	public static void Post_Apply(object __instance, object[] __args)
	{
		//IL_03c2: Unknown result type (might be due to invalid IL or missing references)
		//IL_03c9: Expected O, but got Unknown
		try
		{
			if (__instance == null || _rows >= 3000)
			{
				return;
			}
			object obj = ((__args != null && __args.Length != 0) ? __args[0] : null);
			BuildAccessors(__instance.GetType(), obj?.GetType());
			long num = Get(_eId, obj);
			if (num != 0L)
			{
				lock (_lock)
				{
					if (_seen.Contains(num))
					{
						return;
					}
					_seen.Add(num);
				}
			}
			long num2 = Get(_mMasterId, __instance);
			string text = Str(_mName, __instance);
			string line = string.Join("\t", "ent_id=" + num, "table_id=" + Get(_mTableId, __instance), "master=" + num2, "name=" + text, "rank=" + Get(_mRank, __instance), "rarity=" + Get(_mRarity, __instance), "paramType=" + Get(_mParamType, __instance), "total=" + Get(_mTotalParam, __instance), "base=" + Get(_mBaseParam, __instance), "add=" + Get(_mAdditionParam, __instance), "lotResult=" + Get(_mLotResult, __instance), "lotValue=" + Get(_mLotValue, __instance), "lotMin=" + Get(_mLotMin, __instance), "lotMax=" + Get(_mLotMax, __instance), "quality=" + Get(_mQualityType, __instance), "appraisalCnt=" + Get(_mAppraisalCount, __instance), "needAppraisal=" + Get(_mNeedAppraisal, __instance), "itemPower=" + Get(_mItemPower, __instance), "e.up_count=" + Get(_eUpCount, obj), "e.quality_type=" + Get(_eQuality, obj), "e.is_appraisal=" + Get(_eIsAppraisal, obj), "e.appraisal_count=" + Get(_eAppraisalCount, obj), "e.m_accessory_id=" + Get(_eMasterId, obj));
			_rows++;
			ProbeRow(line);
			if (num2 != 38020440 && num2 != 38020340 && num2 != 38020540)
			{
				return;
			}
			try
			{
				ManualLogSource log = Plugin.Log;
				bool flag = default(bool);
				BepInExWarningLogInterpolatedStringHandler val = new BepInExWarningLogInterpolatedStringHandler(52, 5, out flag);
				if (flag)
				{
					((BepInExLogInterpolatedStringHandler)val).AppendLiteral("[AccessoryProbe] ");
					((BepInExLogInterpolatedStringHandler)val).AppendFormatted<string>(text);
					((BepInExLogInterpolatedStringHandler)val).AppendLiteral(" ent_id=");
					((BepInExLogInterpolatedStringHandler)val).AppendFormatted<long>(num);
					((BepInExLogInterpolatedStringHandler)val).AppendLiteral(" total=");
					((BepInExLogInterpolatedStringHandler)val).AppendFormatted<long>(Get(_mTotalParam, __instance));
					((BepInExLogInterpolatedStringHandler)val).AppendLiteral(" lotResult=");
					((BepInExLogInterpolatedStringHandler)val).AppendFormatted<long>(Get(_mLotResult, __instance));
					((BepInExLogInterpolatedStringHandler)val).AppendLiteral(" quality=");
					((BepInExLogInterpolatedStringHandler)val).AppendFormatted<long>(Get(_mQualityType, __instance));
				}
				log.LogWarning(val);
			}
			catch
			{
			}
		}
		catch (Exception ex)
		{
			try
			{
				ProbeLog("Post_Apply err: " + ex.Message);
			}
			catch
			{
			}
		}
	}

	private static void BuildAccessors(Type data, Type ent)
	{
		if (_accessorsReady)
		{
			return;
		}
		_accessorsReady = true;
		try
		{
			_mMasterId = AccessTools.Method(data, "get_MasterId", (Type[])null, (Type[])null);
			_mTableId = AccessTools.Method(data, "get_TableId", (Type[])null, (Type[])null);
			_mName = AccessTools.Method(data, "get_Name", (Type[])null, (Type[])null);
			_mRank = AccessTools.Method(data, "get_Rank", (Type[])null, (Type[])null);
			_mRarity = AccessTools.Method(data, "get_Rarity", (Type[])null, (Type[])null);
			_mParamType = AccessTools.Method(data, "get_ParameterType", (Type[])null, (Type[])null);
			_mTotalParam = AccessTools.Method(data, "get_TotalParam", (Type[])null, (Type[])null);
			_mBaseParam = AccessTools.Method(data, "get_BaseParam", (Type[])null, (Type[])null);
			_mAdditionParam = AccessTools.Method(data, "get_AdditionParam", (Type[])null, (Type[])null);
			_mQualityType = AccessTools.Method(data, "get_QualityType", (Type[])null, (Type[])null);
			_mAppraisalCount = AccessTools.Method(data, "get_AppraisalCount", (Type[])null, (Type[])null);
			_mNeedAppraisal = AccessTools.Method(data, "get_NeedAppraisal", (Type[])null, (Type[])null);
			_mItemPower = AccessTools.Method(data, "get_ItemPower", (Type[])null, (Type[])null);
			_mLotResult = PropGetter(data, "_lotResult");
			_mLotValue = ExplicitGetter(data, "LotteryValue");
			_mLotMin = ExplicitGetter(data, "LotteryMin");
			_mLotMax = ExplicitGetter(data, "LotteryMax");
			if (ent != null)
			{
				_eId = PropGetter(ent, "id");
				_eMasterId = PropGetter(ent, "m_accessory_id");
				_eUpCount = PropGetter(ent, "up_count");
				_eQuality = PropGetter(ent, "quality_type");
				_eIsAppraisal = PropGetter(ent, "is_appraisal");
				_eAppraisalCount = PropGetter(ent, "appraisal_count");
			}
			ProbeLog($"accessors: total={_mTotalParam != null} base={_mBaseParam != null} add={_mAdditionParam != null} lotResult={_mLotResult != null} lotValue={_mLotValue != null} lotMin={_mLotMin != null} lotMax={_mLotMax != null} quality={_mQualityType != null} entId={_eId != null} entQuality={_eQuality != null}");
		}
		catch (Exception ex)
		{
			ProbeLog("BuildAccessors fail: " + ex.Message);
		}
	}

	private static MethodInfo PropGetter(Type t, string name)
	{
		try
		{
			PropertyInfo property = t.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (property != null)
			{
				return property.GetGetMethod(nonPublic: true);
			}
			return AccessTools.Method(t, "get_" + name, (Type[])null, (Type[])null);
		}
		catch
		{
			return null;
		}
	}

	private static MethodInfo ExplicitGetter(Type t, string suffix)
	{
		try
		{
			return t.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).FirstOrDefault((PropertyInfo x) => x.Name == suffix || x.Name.EndsWith("." + suffix, StringComparison.Ordinal))?.GetGetMethod(nonPublic: true);
		}
		catch
		{
			return null;
		}
	}

	private static long Get(MethodInfo m, object target)
	{
		if (m == null || target == null)
		{
			return -1L;
		}
		try
		{
			object obj = m.Invoke(target, null);
			if (obj == null)
			{
				return -1L;
			}
			if (obj is bool flag)
			{
				return flag ? 1 : 0;
			}
			if (obj is float num)
			{
				return (long)Math.Round(num);
			}
			if (obj is double a)
			{
				return (long)Math.Round(a);
			}
			_ = obj is Enum;
			return Convert.ToInt64(obj);
		}
		catch
		{
			return -1L;
		}
	}

	private static string Str(MethodInfo m, object target)
	{
		if (m == null || target == null)
		{
			return "?";
		}
		try
		{
			return m.Invoke(target, null)?.ToString() ?? "?";
		}
		catch
		{
			return "?";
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

	private static void ProbeRow(string line)
	{
		if (!Plugin.FileLogEnabled)
		{
			return;
		}
		try
		{
			lock (_lock)
			{
				if (!_headerWritten)
				{
					_headerWritten = true;
					File.AppendAllText(LogPath, $"=== AccessoryProbe run {DateTime.Now:yyyy-MM-dd HH:mm:ss} ==={Environment.NewLine}");
				}
				File.AppendAllText(LogPath, line + Environment.NewLine);
			}
		}
		catch
		{
		}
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
			Plugin.Log.LogWarning((object)("[AccessoryProbe] " + label));
		}
		catch
		{
		}
	}
}
