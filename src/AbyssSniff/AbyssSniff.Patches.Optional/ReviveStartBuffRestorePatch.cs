using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppSystem.Collections.Generic;
using Project.Ingame;
using Project.Ingame.AI.Fsm.AdventurerState;
using Project.Ingame.Abilities;
using Project.Ingame.BattleTrigger;

namespace AbyssSniff.Patches.Optional;

public static class ReviveStartBuffRestorePatch
{
	private sealed class ReplayEntry
	{
		public AbilityBuffApply Ability;

		public IntPtr AbilityPointer;

		public long EffectId;

		public IntPtr OwnerPointer;

		public IComponentRegister<IUnitRegister> Target;

		public IntPtr TargetPointer;
	}

	private const string HarmonyId = "com.abysssniff.revivestartbuffrestore";

	private static readonly object Sync = new object();

	private static readonly System.Collections.Generic.Dictionary<IntPtr, System.Collections.Generic.List<ReplayEntry>> ReplaysByTarget = new System.Collections.Generic.Dictionary<IntPtr, System.Collections.Generic.List<ReplayEntry>>();

	private static MethodInfo _executeBuff;

	private static Harmony _harmony;

	[ThreadStatic]
	private static int _startTriggerDepth;

	[ThreadStatic]
	private static bool _isReplaying;

	public static void Initialize()
	{
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000f: Expected O, but got Unknown
		//IL_0220: Unknown result type (might be due to invalid IL or missing references)
		//IL_0227: Expected O, but got Unknown
		//IL_0237: Unknown result type (might be due to invalid IL or missing references)
		//IL_023e: Expected O, but got Unknown
		//IL_027f: Unknown result type (might be due to invalid IL or missing references)
		//IL_028c: Expected O, but got Unknown
		//IL_02a4: Unknown result type (might be due to invalid IL or missing references)
		//IL_02b1: Expected O, but got Unknown
		//IL_02c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_02d6: Expected O, but got Unknown
		try
		{
			_harmony = new Harmony("com.abysssniff.revivestartbuffrestore");
			_executeBuff = AccessTools.GetDeclaredMethods(typeof(AbilityBuffApply)).FirstOrDefault((MethodInfo method) => method.Name == "ExecuteInternal" && method.GetParameters().Length == 1);
			MethodInfo methodInfo = AccessTools.GetDeclaredMethods(typeof(UnitEventDispatcher)).FirstOrDefault((MethodInfo method) => method.Name == "Revive" && method.GetParameters().Length == 1 && method.GetParameters()[0].ParameterType == typeof(ReviveParameter));
			MethodInfo methodInfo2 = AccessTools.GetDeclaredMethods(typeof(UnitEventDispatcher)).FirstOrDefault((MethodInfo method) => method.Name == "Terminate" && method.GetParameters().Length == 0);
			MethodInfo methodInfo3 = AccessTools.GetDeclaredMethods(typeof(BattleTriggerStartBattle)).FirstOrDefault((MethodInfo method) => method.Name.Contains("Initialize_b__1_0", StringComparison.Ordinal) && method.GetParameters().Length == 1);
			MethodInfo methodInfo4 = AccessTools.GetDeclaredMethods(typeof(BattleTriggerGameStart)).FirstOrDefault((MethodInfo method) => method.Name == "Complete" && method.GetParameters().Length == 0);
			if (_executeBuff == null || methodInfo == null || methodInfo2 == null || methodInfo3 == null || methodInfo4 == null)
			{
				Plugin.ErrorBoth($"[ReviveBuffRestore] install failed: executeBuff={_executeBuff != null}, revive={methodInfo != null}, terminate={methodInfo2 != null}, startBattle={methodInfo3 != null}, gameStart={methodInfo4 != null}");
			}
			else
			{
				HarmonyMethod val = new HarmonyMethod(typeof(ReviveStartBuffRestorePatch), "Pre_StartTrigger", (Type[])null);
				HarmonyMethod val2 = new HarmonyMethod(typeof(ReviveStartBuffRestorePatch), "Final_StartTrigger", (Type[])null);
				_harmony.Patch((MethodBase)methodInfo3, val, (HarmonyMethod)null, (HarmonyMethod)null, val2, (HarmonyMethod)null);
				_harmony.Patch((MethodBase)methodInfo4, val, (HarmonyMethod)null, (HarmonyMethod)null, val2, (HarmonyMethod)null);
				_harmony.Patch((MethodBase)_executeBuff, (HarmonyMethod)null, new HarmonyMethod(typeof(ReviveStartBuffRestorePatch), "Post_ExecuteBuff", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
				_harmony.Patch((MethodBase)methodInfo, (HarmonyMethod)null, new HarmonyMethod(typeof(ReviveStartBuffRestorePatch), "Post_Revive", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
				_harmony.Patch((MethodBase)methodInfo2, new HarmonyMethod(typeof(ReviveStartBuffRestorePatch), "Pre_Terminate", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
				Plugin.WarnBoth("[ReviveBuffRestore] installed: replay GameStart/StartBattle AbilityBuffApply effects after revive; cleanup=UnitEventDispatcher.Terminate (no shared TerminateComponent hook).");
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[ReviveBuffRestore] install failed: " + ex);
		}
	}

	private static void Pre_StartTrigger(ref int __state)
	{
		__state = _startTriggerDepth;
		_startTriggerDepth++;
	}

	private static Exception Final_StartTrigger(Exception __exception, int __state)
	{
		_startTriggerDepth = __state;
		return __exception;
	}

	private static void Post_ExecuteBuff(AbilityBuffApply __instance, IComponentRegister<IUnitRegister> target)
	{
		if (_isReplaying || __instance == null || target == null)
		{
			return;
		}
		try
		{
			string text = ((_startTriggerDepth > 0) ? "event" : DescribeDirectStartTrigger(__instance));
			if (text == null)
			{
				return;
			}
			IntPtr intPtr = NativePointer((Il2CppObjectBase)(object)target);
			IntPtr abilityPointer = NativePointer((Il2CppObjectBase)(object)__instance);
			if (intPtr == IntPtr.Zero || abilityPointer == IntPtr.Zero)
			{
				return;
			}
			ReplayEntry replayEntry = new ReplayEntry
			{
				Ability = __instance,
				AbilityPointer = abilityPointer,
				EffectId = ((AbilityBase)__instance).AbilityEffectId,
				OwnerPointer = NativePointer((Il2CppObjectBase)(object)((AbilityBase)__instance)._register),
				Target = target,
				TargetPointer = intPtr
			};
			int count;
			lock (Sync)
			{
				if (!ReplaysByTarget.TryGetValue(intPtr, out var value))
				{
					value = new System.Collections.Generic.List<ReplayEntry>();
					ReplaysByTarget[intPtr] = value;
				}
				int num = value.FindIndex((ReplayEntry candidate) => candidate.AbilityPointer == abilityPointer);
				if (num >= 0)
				{
					value[num] = replayEntry;
				}
				else
				{
					value.Add(replayEntry);
				}
				count = value.Count;
			}
			Plugin.LogBoth($"[ReviveBuffRestore] CAPTURE target={DescribeTarget(target)} effect={replayEntry.EffectId} trigger={text} captured={count}");
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[ReviveBuffRestore] capture failed open: " + ex.Message);
		}
	}

	private static void Post_Revive(UnitEventDispatcher __instance)
	{
		if (__instance == null || _isReplaying)
		{
			return;
		}
		IComponentRegister<IUnitRegister> register;
		try
		{
			register = __instance._register;
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[ReviveBuffRestore] revive target unavailable: " + ex.Message);
			return;
		}
		IntPtr intPtr = NativePointer((Il2CppObjectBase)(object)register);
		if (intPtr == IntPtr.Zero)
		{
			return;
		}
		System.Collections.Generic.List<ReplayEntry> list;
		lock (Sync)
		{
			if (!ReplaysByTarget.TryGetValue(intPtr, out var value) || value.Count == 0)
			{
				Plugin.LogBoth("[ReviveBuffRestore] RESTORE_NONE target=" + DescribeTarget(register) + " reason=no-start-buffs-captured");
				return;
			}
			list = value.ToList();
		}
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		Plugin.WarnBoth($"[ReviveBuffRestore] RESTORE_BEGIN target={DescribeTarget(register)} captured={list.Count}");
		_isReplaying = true;
		try
		{
			foreach (ReplayEntry item in list)
			{
				if (!IsCurrent(item, intPtr))
				{
					num2++;
					RemoveEntry(intPtr, item.AbilityPointer);
					continue;
				}
				try
				{
					_executeBuff.Invoke(item.Ability, new object[1] { register });
					num++;
					Plugin.WarnBoth($"[ReviveBuffRestore] RESTORED target={DescribeTarget(register)} effect={item.EffectId}");
				}
				catch (Exception ex2)
				{
					num3++;
					Plugin.ErrorBoth($"[ReviveBuffRestore] restore failed open target={DescribeTarget(register)} effect={item.EffectId}: {Unwrap(ex2).Message}");
				}
			}
		}
		finally
		{
			_isReplaying = false;
		}
		Plugin.WarnBoth($"[ReviveBuffRestore] RESTORE_DONE target={DescribeTarget(register)} restored={num} stale={num2} failed={num3}");
	}

	private static void Pre_Terminate(UnitEventDispatcher __instance)
	{
		if (__instance == null)
		{
			return;
		}
		IntPtr registerPointer;
		try
		{
			registerPointer = NativePointer((Il2CppObjectBase)(object)__instance._register);
		}
		catch
		{
			return;
		}
		if (registerPointer == IntPtr.Zero)
		{
			return;
		}
		lock (Sync)
		{
			ReplaysByTarget.Remove(registerPointer);
			IntPtr[] array = ReplaysByTarget.Keys.ToArray();
			foreach (IntPtr key in array)
			{
				System.Collections.Generic.List<ReplayEntry> list = ReplaysByTarget[key];
				list.RemoveAll((ReplayEntry entry) => entry.OwnerPointer == registerPointer);
				if (list.Count == 0)
				{
					ReplaysByTarget.Remove(key);
				}
			}
		}
	}

	private static string DescribeDirectStartTrigger(AbilityBuffApply ability)
	{
		Il2CppSystem.Collections.Generic.List<BattleTriggerBase> val = ((ability != null) ? ((AbilityBase)ability).ActivateTriggers : null);
		if (val == null)
		{
			return null;
		}
		for (int i = 0; i < val.Count; i++)
		{
			BattleTriggerBase value = val[i];
			if (TryCast<BattleTriggerStartBattle>((Il2CppObjectBase)(object)value) != null)
			{
				return "StartBattle";
			}
			if (TryCast<BattleTriggerGameStart>((Il2CppObjectBase)(object)value) != null)
			{
				return "GameStart";
			}
		}
		return null;
	}

	private static bool IsCurrent(ReplayEntry entry, IntPtr targetPointer)
	{
		if (entry == null || entry.TargetPointer != targetPointer || entry.Ability == null)
		{
			return false;
		}
		if (NativePointer((Il2CppObjectBase)(object)entry.Target) != targetPointer)
		{
			return false;
		}
		if (NativePointer((Il2CppObjectBase)(object)entry.Ability) != entry.AbilityPointer)
		{
			return false;
		}
		if (((AbilityBase)entry.Ability).AbilityEffectId != entry.EffectId)
		{
			return false;
		}
		if (NativePointer((Il2CppObjectBase)(object)((AbilityBase)entry.Ability)._register) != entry.OwnerPointer)
		{
			return false;
		}
		try
		{
			return ((AbilityBase)entry.Ability)._isActivated;
		}
		catch
		{
			return false;
		}
	}

	private static void RemoveEntry(IntPtr targetPointer, IntPtr abilityPointer)
	{
		lock (Sync)
		{
			if (ReplaysByTarget.TryGetValue(targetPointer, out var value))
			{
				value.RemoveAll((ReplayEntry entry) => entry.AbilityPointer == abilityPointer);
				if (value.Count == 0)
				{
					ReplaysByTarget.Remove(targetPointer);
				}
			}
		}
	}

	private static T FindComponent<T>(IComponentRegister<IUnitRegister> register) where T : Il2CppObjectBase
	{
		if (register?.Components == null)
		{
			return default(T);
		}
		for (int i = 0; i < register.Components.Count; i++)
		{
			T val = TryCast<T>((Il2CppObjectBase)(object)register.Components[i]);
			if (val != null)
			{
				return val;
			}
		}
		return default(T);
	}

	private static T TryCast<T>(Il2CppObjectBase value) where T : Il2CppObjectBase
	{
		try
		{
			return (value != null) ? value.TryCast<T>() : default(T);
		}
		catch
		{
			return default(T);
		}
	}

	private static string DescribeTarget(IComponentRegister<IUnitRegister> target)
	{
		//IL_0066: Unknown result type (might be due to invalid IL or missing references)
		CharacterStatus val = FindComponent<CharacterStatus>(target);
		if (val == null)
		{
			return $"ptr=0x{NativePointer((Il2CppObjectBase)(object)target).ToInt64():X}";
		}
		try
		{
			return $"{val.Name}({val.ElementType})";
		}
		catch
		{
			return $"ptr=0x{NativePointer((Il2CppObjectBase)(object)target).ToInt64():X}";
		}
	}

	private static Exception Unwrap(Exception ex)
	{
		if (!(ex is TargetInvocationException) || ex.InnerException == null)
		{
			return ex;
		}
		return ex.InnerException;
	}

	private static IntPtr NativePointer(Il2CppObjectBase value)
	{
		if (value == null || value.WasCollected)
		{
			return IntPtr.Zero;
		}
		return value.Pointer;
	}
}
