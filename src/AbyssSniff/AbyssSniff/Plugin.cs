using System;
using System.IO;
using AbyssSniff.Patches;
using AbyssSniff.Reroll;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;

namespace AbyssSniff;

[BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
public class Plugin : BasePlugin
{
	public static new ManualLogSource Log;

	public static string LogDir;

	public static bool ConsoleLogEnabled = true;

	public static string PluginDir => Path.Combine(Paths.PluginPath, "AbyssSniff");

	public static string DataDir => Path.Combine(PluginDir, "data");

	public static bool FileLogEnabled => false;

	public static string DataPath(string fileName)
	{
		return Path.Combine(DataDir, fileName);
	}

	public override void Load()
	{
		DiagnosticLogger.PreloadStartup();
		Log = ((BasePlugin)this).Log;
		Directory.CreateDirectory(PluginDir);
		Directory.CreateDirectory(DataDir);
		LogDir = Path.Combine(DataDir, "dumps");
		Directory.CreateDirectory(LogDir);
		LogBoth("AbyssSniff v" + MyPluginInfo.PLUGIN_VERSION + " loaded — data: " + DataDir);
		InteropBindingAudit.Initialize();
		ApiSniffPatch.Initialize();
		NetherCheckpointPatch.Initialize();
		DefenceProbePatch.Initialize();
		DpsProbePatch.Initialize();
		AccessoryProbePatch.Initialize();
		AbnormalConditionFixPatch.Initialize();
		WarnBoth("[ContinuousFix] disabled: the official client now applies in-battle continuous-attack-rate buffs.");
		ExplorationMissionBadgeFixPatch.Initialize();
		ManaGemUnequipPatch.Initialize();
		DropAnalyzer.Initialize();
	}

	public static void LogBoth(string msg)
	{
		if (msg != null && !msg.StartsWith("[AutoPlay] Buttons on screen", StringComparison.Ordinal) && !msg.StartsWith("[AutoPath] heartbeat", StringComparison.Ordinal) && !msg.StartsWith("[Reroll]   content_type=", StringComparison.Ordinal) && !msg.StartsWith("[Reroll]   Enemy sid=", StringComparison.Ordinal) && (msg.StartsWith("AbyssSniff v", StringComparison.Ordinal) || msg.StartsWith("[Reroll]", StringComparison.Ordinal) || msg.StartsWith("[AutoPlay] Started", StringComparison.Ordinal) || msg.StartsWith("[AutoPlay] Disabled", StringComparison.Ordinal) || msg.StartsWith("[AutoPlay] Candidate", StringComparison.Ordinal) || msg.StartsWith("[AutoPath] arrived", StringComparison.Ordinal) || msg.StartsWith("[NetherMove]", StringComparison.Ordinal) || msg.StartsWith("[BuffPick]", StringComparison.Ordinal) || msg.StartsWith("[Toggle]", StringComparison.Ordinal)))
		{
			if (DiagnosticLogger.Enabled)
			{
				DiagnosticLogger.RecordLiveInfo(msg);
			}
			else
			{
				DiagnosticLogger.RecordBreadcrumb("Info", msg);
			}
		}
		if (ConsoleLogEnabled)
		{
			Log.LogInfo((object)msg);
		}
	}

	public static void WarnBoth(string msg)
	{
		DiagnosticLogger.RecordBreadcrumb("Warning", msg);
		if (!ConsoleLogEnabled && DiagnosticLogger.Enabled)
		{
			DiagnosticLogger.RecordDirectWarning("AbyssSniff", msg);
		}
		if (ConsoleLogEnabled)
		{
			Log.LogWarning((object)msg);
		}
	}

	public static void ErrorBoth(string msg)
	{
		DiagnosticLogger.RecordBreadcrumb("Error", msg);
		Log.LogError((object)msg);
	}
}
