using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Project.Api;
using Project.Master;

namespace AbyssSniff.Reroll;

public static class NetherCheckpointPatch
{
	private const string HarmonyId = "com.abysssniff.nethercheckpoint";

	private const int NativeCheckpointFloor = 10;

	private const int MaxSupportedNether1CheckpointFloor = 120;

	private const int MaxSupportedNether2CheckpointFloor = 20;

	private static Harmony _harmony;

	private static int _nether1Floor = 10;

	private static int _nether2Floor = 10;

	private static MethodInfo _startMethod;

	public static void Initialize()
	{
		try
		{
			_startMethod = AccessTools.GetDeclaredMethods(typeof(NetherApiDataStore)).FirstOrDefault((MethodInfo m) => m.Name == "RequestNetherStartAsync") ?? throw new MissingMethodException(typeof(NetherApiDataStore).FullName, "RequestNetherStartAsync");
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Checkpoint] resolve failed: " + ex);
		}
	}

	public static void Configure(int nether1Floor, int nether2Floor)
	{
		_nether1Floor = ((nether1Floor >= 10 && nether1Floor <= 120 && nether1Floor % 10 == 0) ? nether1Floor : 10);
		_nether2Floor = ((nether2Floor >= 10 && nether2Floor <= 20 && nether2Floor % 10 == 0) ? nether2Floor : 10);
		bool flag = _nether1Floor != 10 || _nether2Floor != 10;
		Plugin.LogBoth($"[Checkpoint] config: nether1Floor={_nether1Floor} nether2Floor={_nether2Floor} enabled={flag}");
		if (_harmony != null)
		{
			return;
		}
		try
		{
			_harmony = new Harmony("com.abysssniff.nethercheckpoint");
			if (_startMethod == null)
			{
				throw new MissingMethodException(typeof(NetherApiDataStore).FullName, "RequestNetherStartAsync");
			}
			MethodInfo methodInfo = AccessTools.Method(typeof(NetherCheckpointPatch), "Pre_RequestNetherStart", (Type[])null, (Type[])null) ?? throw new MissingMethodException(typeof(NetherCheckpointPatch).FullName, "Pre_RequestNetherStart");
			_harmony.Patch((MethodBase)_startMethod, new HarmonyMethod(methodInfo), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			Plugin.LogBoth("[Checkpoint] start-floor request hook installed");
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Checkpoint] hook install failed: " + ex);
		}
	}

	private static void Pre_RequestNetherStart(NetherType __0, int __1, int __2, ref int __3, int __4)
	{
		if (__4 > 0)
		{
			NetherRoute.SetActiveDifficulty((int)__0, __4);
		}
		int num = __3;
		int num2 = ((__0 == NetherType.Nether1) ? _nether1Floor : ((__0 == NetherType.Nether2) ? _nether2Floor : 10));
		bool flag = num == 10 && ((__0 == NetherType.Nether1 && _nether1Floor != 10) || (__0 == NetherType.Nether2 && _nether2Floor != 10));
		if (flag)
		{
			__3 = num2;
		}
		Plugin.WarnBoth($"[Checkpoint] START_REQUEST nether={__0} party={__1} useTicket={__2} requestedFloor={num} sentFloor={__3} difficulty={__4} rewritten={flag}");
	}
}
