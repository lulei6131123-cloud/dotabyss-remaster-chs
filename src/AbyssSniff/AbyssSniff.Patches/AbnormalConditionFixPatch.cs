using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using Project;
using Project.Ingame;
using UnityEngine;

using Object = UnityEngine.Object;
namespace AbyssSniff.Patches;

public static class AbnormalConditionFixPatch
{
	private sealed class AttemptState
	{
		public AbnormalConditionController Controller;

		public AbnormalConditionType Type;

		public bool RollObserved;

		public bool RollSucceeded;

		public bool IsBoss;

		public string BossName;

		public int RawApply = -1;

		public int CalculatedApply = -1;

		public int Resistance = -1;

		public int BaseResistance = -1;

		public int RollPermille = -1;
	}

	private sealed class DecayFrame
	{
		public IntPtr ControllerPointer;

		public float DeltaTime;

		public float Realtime;

		public readonly Dictionary<AbnormalConditionType, int> Before = new Dictionary<AbnormalConditionType, int>();
	}

	private sealed class DecaySample
	{
		public int StartValue;

		public int LastValue;

		public int TotalDrop;

		public float GameSeconds;

		public float RealSeconds;

		public float LastRealtime;

		public bool Reported;
	}

	private const string HarmonyId = "com.abysssniff.abnormalconditionfix";

	private static Harmony _harmony;

	private static readonly AbnormalConditionType[] DecayProbeTypes;

	private static readonly object DecayProbeGate;

	private static readonly Dictionary<(IntPtr, AbnormalConditionType), DecaySample> DecaySamples;

	[ThreadStatic]
	private static AttemptState _active;

	public static void Initialize()
	{
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000f: Expected O, but got Unknown
		//IL_0162: Unknown result type (might be due to invalid IL or missing references)
		//IL_0177: Unknown result type (might be due to invalid IL or missing references)
		//IL_018d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0198: Expected O, but got Unknown
		//IL_0198: Expected O, but got Unknown
		//IL_0198: Expected O, but got Unknown
		//IL_01b0: Unknown result type (might be due to invalid IL or missing references)
		//IL_01bd: Expected O, but got Unknown
		//IL_01dd: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f2: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ff: Expected O, but got Unknown
		//IL_01ff: Expected O, but got Unknown
		//IL_0220: Unknown result type (might be due to invalid IL or missing references)
		//IL_022d: Expected O, but got Unknown
		//IL_0250: Unknown result type (might be due to invalid IL or missing references)
		//IL_025d: Expected O, but got Unknown
		try
		{
			_harmony = new Harmony("com.abysssniff.abnormalconditionfix");
			MethodInfo methodInfo = AccessTools.GetDeclaredMethods(typeof(AbnormalConditionController)).FirstOrDefault((MethodInfo m) => m.Name == "AddCondition" && m.GetParameters().Length == 5);
			MethodInfo methodInfo2 = AccessTools.GetDeclaredMethods(typeof(BattleRandom)).FirstOrDefault((MethodInfo m) => m.Name == "IsSuccessPerMille" && m.GetParameters().Length == 1);
			MethodInfo methodInfo3 = AccessTools.Method(typeof(AbnormalConditionController), "OnUpdate", (Type[])null, (Type[])null);
			MethodInfo methodInfo4 = AccessTools.GetDeclaredMethods(typeof(CharacterRegisterExtensions)).FirstOrDefault((MethodInfo m) => m.Name == "CalculateBattleParameterAbnormalApplyProbability" && m.GetParameters().Length == 4);
			MethodInfo methodInfo5 = AccessTools.GetDeclaredMethods(typeof(AbnormalResistanceController)).FirstOrDefault((MethodInfo m) => m.Name == "GetConditionResistance" && m.GetParameters().Length == 2);
			if (methodInfo == null || methodInfo2 == null)
			{
				Plugin.ErrorBoth("[BossResist] monitor install failed: AddCondition=" + ((methodInfo != null) ? "OK" : "missing") + ", roll=" + ((methodInfo2 != null) ? "OK" : "missing"));
				return;
			}
			_harmony.Patch((MethodBase)methodInfo, new HarmonyMethod(typeof(AbnormalConditionFixPatch), "Pre_AddCondition", (Type[])null), new HarmonyMethod(typeof(AbnormalConditionFixPatch), "Post_AddCondition", (Type[])null), (HarmonyMethod)null, new HarmonyMethod(typeof(AbnormalConditionFixPatch), "Final_AddCondition", (Type[])null), (HarmonyMethod)null);
			_harmony.Patch((MethodBase)methodInfo2, (HarmonyMethod)null, new HarmonyMethod(typeof(AbnormalConditionFixPatch), "Post_IsSuccessPerMille", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			if (methodInfo3 != null)
			{
				_harmony.Patch((MethodBase)methodInfo3, new HarmonyMethod(typeof(AbnormalConditionFixPatch), "Pre_OnUpdate", (Type[])null), new HarmonyMethod(typeof(AbnormalConditionFixPatch), "Post_OnUpdate", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			}
			if (methodInfo4 != null)
			{
				_harmony.Patch((MethodBase)methodInfo4, (HarmonyMethod)null, new HarmonyMethod(typeof(AbnormalConditionFixPatch), "Post_CalculateApply", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			}
			if (methodInfo5 != null)
			{
				_harmony.Patch((MethodBase)methodInfo5, (HarmonyMethod)null, new HarmonyMethod(typeof(AbnormalConditionFixPatch), "Post_GetConditionResistance", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			}
			Plugin.WarnBoth("[AbnormalFix] disabled: the official client now preserves active same-type conditions when an application is resisted.");
			Plugin.WarnBoth($"[BossResist] monitor installed: update={methodInfo3 != null}, apply={methodInfo4 != null}, resistance={methodInfo5 != null}");
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[BossResist] monitor install failed: " + ex);
		}
	}

	private static void Pre_AddCondition(AbnormalConditionController __instance, AbnormalConditionIdentifier identifier, ValuePermille apply, float duration, ref AttemptState __state)
	{
		//IL_000f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0021: Unknown result type (might be due to invalid IL or missing references)
		//IL_0022: Unknown result type (might be due to invalid IL or missing references)
		_active = null;
		int num = (int)identifier;
		if ((Object)(object)__instance == (Object)null || num <= 0)
		{
			return;
		}
		try
		{
			AttemptState attemptState = new AttemptState
			{
				Controller = __instance,
				Type = (AbnormalConditionType)num,
				RawApply = SafePermille(apply)
			};
			attemptState.IsBoss = BossResistanceOverlay.TryTrackBoss(__instance, out attemptState.BossName);
			if (attemptState.IsBoss)
			{
				__state = attemptState;
				_active = attemptState;
			}
		}
		catch (Exception ex)
		{
			_active = null;
			Plugin.ErrorBoth("[BossResist] AddCondition prefix failed open: " + ex.Message);
		}
	}

	private static void Post_CalculateApply(ValuePermille __result)
	{
		AttemptState active = _active;
		if (active != null && active.CalculatedApply < 0)
		{
			active.CalculatedApply = SafePermille(__result);
		}
	}

	private static void Post_GetConditionResistance(AbnormalConditionType type, ValuePermille riseValue, ValuePermille __result)
	{
		//IL_000a: Unknown result type (might be due to invalid IL or missing references)
		//IL_000f: Unknown result type (might be due to invalid IL or missing references)
		AttemptState active = _active;
		if (active != null && active.Type == type && active.Resistance < 0)
		{
			active.Resistance = SafePermille(__result);
			int num = SafePermille(riseValue);
			if (active.Resistance >= 0 && num >= 0)
			{
				active.BaseResistance = Math.Max(0, active.Resistance - num);
			}
		}
	}

	private static void Post_IsSuccessPerMille(int __0, bool __result)
	{
		AttemptState active = _active;
		if (active != null && !active.RollObserved)
		{
			active.RollObserved = true;
			active.RollSucceeded = __result;
			active.RollPermille = __0;
		}
	}

	private static void Post_AddCondition(ref AttemptState __state)
	{
		//IL_0015: Unknown result type (might be due to invalid IL or missing references)
		AttemptState attemptState = __state;
		if (attemptState == null)
		{
			return;
		}
		try
		{
			BossResistanceOverlay.RecordAttempt(attemptState.Controller, attemptState.BossName, attemptState.Type, attemptState.RawApply, attemptState.CalculatedApply, attemptState.Resistance, attemptState.BaseResistance, attemptState.RollPermille, attemptState.RollObserved, attemptState.RollSucceeded);
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[BossResist] AddCondition postfix failed: " + ex);
		}
		finally
		{
			if (_active == attemptState)
			{
				_active = null;
			}
		}
	}

	private static Exception Final_AddCondition(Exception __exception, AttemptState __state)
	{
		if (__state != null && _active == __state)
		{
			_active = null;
		}
		return __exception;
	}

	private static void Pre_OnUpdate(AbnormalConditionController __instance, float deltaTime, ref DecayFrame __state)
	{
		//IL_0069: Unknown result type (might be due to invalid IL or missing references)
		//IL_006f: Unknown result type (might be due to invalid IL or missing references)
		//IL_008e: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			if (!BossResistanceOverlay.TryTrackBoss(__instance, out var _))
			{
				return;
			}
			IntPtr intPtr = NativePointer((Il2CppObjectBase)(object)__instance);
			if (intPtr == IntPtr.Zero)
			{
				return;
			}
			DecayFrame decayFrame = new DecayFrame
			{
				ControllerPointer = intPtr,
				DeltaTime = Math.Max(0f, deltaTime),
				Realtime = Time.realtimeSinceStartup
			};
			Il2CppSystem.Collections.Generic.Dictionary<AbnormalConditionType, ValuePermille> resistanceRiseValue = __instance._resistanceRiseValue;
			AbnormalConditionType[] decayProbeTypes = DecayProbeTypes;
			ValuePermille val2 = default(ValuePermille);
			foreach (AbnormalConditionType val in decayProbeTypes)
			{
				if (resistanceRiseValue != null && resistanceRiseValue.TryGetValue(val, out val2) && val2 != null && val2.Value > 0)
				{
					decayFrame.Before[val] = val2.Value;
				}
			}
			if (decayFrame.Before.Count > 0)
			{
				__state = decayFrame;
			}
		}
		catch
		{
		}
	}

	private static void Post_OnUpdate(AbnormalConditionController __instance, DecayFrame __state)
	{
		//IL_0037: Unknown result type (might be due to invalid IL or missing references)
		//IL_0074: Unknown result type (might be due to invalid IL or missing references)
		//IL_0249: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			BossResistanceOverlay.SyncBoss(__instance);
			if (__state == null)
			{
				return;
			}
			Il2CppSystem.Collections.Generic.Dictionary<AbnormalConditionType, ValuePermille> resistanceRiseValue = __instance._resistanceRiseValue;
			ValuePermille val = default(ValuePermille);
			foreach (KeyValuePair<AbnormalConditionType, int> item in __state.Before)
			{
				int num = 0;
				if (resistanceRiseValue != null && resistanceRiseValue.TryGetValue(item.Key, out val) && val != null)
				{
					num = Math.Max(0, val.Value);
				}
				lock (DecayProbeGate)
				{
					(IntPtr, AbnormalConditionType) key = (__state.ControllerPointer, item.Key);
					if (!DecaySamples.TryGetValue(key, out var value))
					{
						DecaySamples[key] = new DecaySample
						{
							StartValue = num,
							LastValue = num,
							LastRealtime = __state.Realtime
						};
						continue;
					}
					if (item.Value > value.LastValue)
					{
						value.StartValue = item.Value;
						value.LastValue = num;
						value.TotalDrop = Math.Max(0, item.Value - num);
						value.GameSeconds = __state.DeltaTime;
						value.RealSeconds = 0f;
						value.LastRealtime = __state.Realtime;
						value.Reported = false;
						continue;
					}
					value.TotalDrop += Math.Max(0, item.Value - num);
					value.GameSeconds += __state.DeltaTime;
					value.RealSeconds += Math.Max(0f, __state.Realtime - value.LastRealtime);
					value.LastRealtime = __state.Realtime;
					value.LastValue = num;
					if (!value.Reported && value.GameSeconds >= 5f && value.TotalDrop > 0)
					{
						float num2 = (float)value.TotalDrop / value.GameSeconds;
						float num3 = ((value.RealSeconds > 0f) ? ((float)value.TotalDrop / value.RealSeconds) : (-1f));
						float num4 = (float)(value.StartValue + num) * 0.5f;
						float value2 = ((num4 > 0f) ? (num2 / num4 * 100f) : (-1f));
						Plugin.WarnBoth($"[BossResist] DECAY_MEASURE type={item.Key} start={value.StartValue}permille end={num}permille drop={value.TotalDrop}permille game={value.GameSeconds:0.###}s real={value.RealSeconds:0.###}s rateGame={num2:0.###}permille/s ({num2 / 10f:0.###}%/s) coefficient={value2:0.###}%of-buildup/game-s rateReal={num3:0.###}permille/s ({num3 / 10f:0.###}%/s)");
						value.Reported = true;
					}
				}
			}
		}
		catch
		{
		}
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

	static AbnormalConditionFixPatch()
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
		DecayProbeTypes = (AbnormalConditionType[])(object)array;
		DecayProbeGate = new object();
		DecaySamples = new Dictionary<(IntPtr, AbnormalConditionType), DecaySample>();
	}
}
