using System;
using System.IO;
using static AbyssSniff.Reroll.MainThreadDispatcher;

namespace AbyssSniff.Reroll;

public static class RerollToggles
{
	public enum Kind
	{
		Master,
		Nether,
		Nether2,
		Exploration,
		Disaster,
		CodePurpleFirst,
		AutoPath,
		ForceChain,
		DiagnosticLog
	}

	public static readonly string StatePath = Plugin.DataPath("reroll_toggles.txt");

	private static volatile bool _master = true;

	private static volatile bool _nether = true;

	private static volatile bool _nether2 = true;

	private static volatile bool _exploration = true;

	private static volatile bool _disaster = true;

	private static volatile bool _autoPath = true;

	private static volatile bool _forceChain;

	private static volatile bool _diagnosticLog;

	private static volatile bool _routeOverlay = true;

	private static volatile bool _bossResistanceOverlay = true;

	public static bool Master => _master;

	public static bool Nether => _nether;

	public static bool Nether2 => _nether2;

	public static bool Exploration => _exploration;

	public static bool Disaster => _disaster;

	public static bool CodePurpleFirst => false;

	public static bool AutoPath => _autoPath;

	public static bool ForceChain => _forceChain;

	public static bool DiagnosticLog => _diagnosticLog;

	public static bool RouteOverlay => _routeOverlay;

	public static bool BossResistanceOverlay => _bossResistanceOverlay;

	public static string DescribeStates()
	{
		return DescribeStates(_diagnosticLog);
	}

	public static string DescribeStates(bool diagnosticLogEnabled)
	{
		return $"总开关:{S(_master)} 深渊:{S(_nether)} 深渊-禁踏领域:{S(_nether2)} 探索:{S(_exploration)} 灾厄:{S(_disaster)} 自动寻路:{S(_autoPath)} 水晶:{S(_forceChain)} 故障日志:{S(diagnosticLogEnabled)} 路线浮窗(F3):{S(_routeOverlay)} Boss抗性(F4):{S(_bossResistanceOverlay)}";
	}

	public static void Initialize(bool configEnabled, bool forceChainDefault = false, bool nether2Default = true, bool diagnosticLogDefault = false, bool forceDiagnosticLogOn = false)
	{
		_master = configEnabled;
		_forceChain = forceChainDefault;
		_nether2 = nether2Default;
		_diagnosticLog = diagnosticLogDefault;
		_routeOverlay = true;
		_bossResistanceOverlay = true;
		Load(forceDiagnosticLogOn);
		if (forceDiagnosticLogOn)
		{
			_diagnosticLog = true;
		}
		DiagnosticLogger.SetEnabled(_diagnosticLog);
		if (DiagnosticLogger.Enabled)
		{
			DiagnosticLogger.AppendStateSnapshot("开关初始化");
		}
		Plugin.LogBoth("[Toggle] 开关 — " + DescribeStates() + "（右上角面板点击切换，F6 收起；状态保存到 " + StatePath + "）");
	}

	public static bool Get(Kind k)
	{
		return k switch
		{
			Kind.Nether => _nether, 
			Kind.Nether2 => _nether2, 
			Kind.Exploration => _exploration, 
			Kind.Disaster => _disaster, 
			Kind.CodePurpleFirst => false, 
			Kind.AutoPath => _autoPath, 
			Kind.ForceChain => _forceChain, 
			Kind.DiagnosticLog => _diagnosticLog, 
			_ => _master, 
		};
	}

	public static string Label(Kind k)
	{
		return k switch
		{
			Kind.Nether => "深渊", 
			Kind.Nether2 => "深渊-禁踏领域", 
			Kind.Exploration => "探索", 
			Kind.Disaster => "灾厄", 
			Kind.CodePurpleFirst => "代码紫优先（已废弃）", 
			Kind.AutoPath => "自动寻路", 
			Kind.ForceChain => "水晶", 
			Kind.DiagnosticLog => "故障日志", 
			_ => "总开关", 
		};
	}

	public static void Toggle(Kind k)
	{
		if (k == Kind.CodePurpleFirst)
		{
			return;
		}
		bool flag = !Get(k);
		switch (k)
		{
		case Kind.Nether:
			_nether = flag;
			break;
		case Kind.Nether2:
			_nether2 = flag;
			break;
		case Kind.Exploration:
			_exploration = flag;
			break;
		case Kind.Disaster:
			_disaster = flag;
			break;
		case Kind.AutoPath:
			_autoPath = flag;
			break;
		case Kind.ForceChain:
			_forceChain = flag;
			break;
		case Kind.DiagnosticLog:
			_diagnosticLog = flag;
			DiagnosticLogger.SetEnabled(flag);
			break;
		default:
			_master = flag;
			break;
		}
		string value = k switch
		{
			Kind.AutoPath => flag ? "（自动按路线评分推进深渊楼层）" : "（仅被动刷新 F3 路线浮窗与实时状态，不自动移动）", 
			Kind.ForceChain => flag ? "（战斗中魔力/人数达标就自动放水晶；不受总开关影响）" : "（不再自动放水晶）", 
			Kind.DiagnosticLog => flag ? "（开始记录关键警告/错误到游戏根目录 MOD故障诊断日志.txt）" : "（停止记录故障日志，已写入关闭标记）", 
			_ => flag ? "" : ((k == Kind.Master) ? "（不 reroll、不自动点击、不选深渊代码、不自动寻路；**「水晶」列不受影响**）" : "（该类型只判定并记录日志，不会撤退/全灭/回广场；自动点击/选卡/寻路仍照常运行）"), 
		};
		Plugin.WarnBoth($"[Toggle] {Label(k)} → {S(flag)}{value}");
		if (k == Kind.Master && !flag)
		{
			DropAnalyzer.OnMasterOff("F6 总开关 OFF");
		}
		if (k == Kind.Disaster && !flag)
		{
			MainThreadDispatcher.CancelSlot(Slot.Disaster, "灾厄开关 OFF");
			AutoPlayer.CancelDisasterSequence("灾厄开关 OFF");
		}
		if (k == Kind.Exploration && !flag)
		{
			MainThreadDispatcher.CancelSlot(Slot.ExplorationDefeat, "探索开关 OFF");
			DropAnalyzer.ClearExplorationTransient("探索开关 OFF");
			AutoPlayer.RetryChallenge = false;
		}
		if (k == Kind.AutoPath && !flag)
		{
			MainThreadDispatcher.CancelSlot(Slot.NetherMove, "自动寻路开关 OFF");
			NetherAutoPather.ResetMoveState();
		}
		if (k == Kind.DiagnosticLog)
		{
			try
			{
				ToastOverlay.Show(flag ? "故障日志：已开启（游戏根目录 MOD故障诊断日志.txt）" : "故障日志：已关闭");
			}
			catch
			{
			}
		}
		if (k == Kind.AutoPath)
		{
			try
			{
				ToastOverlay.Show(flag ? "自动寻路：已开启" : "自动寻路：已关闭");
			}
			catch
			{
			}
		}
		Save();
	}

	public static void ToggleRouteOverlay()
	{
		_routeOverlay = !_routeOverlay;
		bool flag = _routeOverlay;
		Plugin.WarnBoth("[Toggle] 左上角深渊路线浮窗 (F3) → " + S(flag) + "（已记忆状态；隐藏不影响自动寻路）");
		try
		{
			ToastOverlay.Show("深渊路线浮窗：" + (flag ? "已显示" : "已隐藏") + " (F3)");
		}
		catch
		{
		}
		Save();
	}

	public static void ToggleBossResistanceOverlay()
	{
		_bossResistanceOverlay = !_bossResistanceOverlay;
		bool flag = _bossResistanceOverlay;
		Plugin.WarnBoth("[Toggle] 中间 Boss 异常抗性面板 (F4) → " + S(flag) + "（已记忆状态；隐藏不影响后台统计）");
		try
		{
			ToastOverlay.Show("Boss 异常抗性面板：" + (flag ? "已显示" : "已隐藏") + " (F4)");
		}
		catch
		{
		}
		Save();
	}

	private static string S(bool b)
	{
		if (!b)
		{
			return "OFF";
		}
		return "ON";
	}

	private static void Load(bool forceDiagnosticLogOn = false)
	{
		try
		{
			if (!File.Exists(StatePath))
			{
				return;
			}
			string[] array = File.ReadAllLines(StatePath);
			for (int i = 0; i < array.Length; i++)
			{
				string text = array[i].Trim();
				if (text.Length == 0 || text.StartsWith("#"))
				{
					continue;
				}
				int num = text.IndexOf('=');
				if (num > 0)
				{
					string text2 = text.Substring(0, num).Trim().ToLowerInvariant();
					string text3 = text.Substring(num + 1).Trim().ToLowerInvariant();
					int num2;
					switch (text3)
					{
					default:
						num2 = ((!(text3 == "no")) ? 1 : 0);
						break;
					case "0":
					case "false":
					case "off":
						num2 = 0;
						break;
					}
					bool flag = (byte)num2 != 0;
					switch (text2)
					{
					case "master":
						_master = flag;
						break;
					case "nether":
						_nether = flag;
						break;
					case "nether2":
						_nether2 = flag;
						break;
					case "exploration":
						_exploration = flag;
						break;
					case "disaster":
						_disaster = flag;
						break;
					case "codepurplefirst":
						break;
					case "autopath":
						_autoPath = flag;
						break;
					case "forcechain":
						_forceChain = flag;
						break;
					case "diagnosticlog":
						if (!forceDiagnosticLogOn)
						{
							_diagnosticLog = flag;
						}
						break;
					case "routeoverlay":
						_routeOverlay = flag;
						break;
					case "bossresistanceoverlay":
						_bossResistanceOverlay = flag;
						break;
					}
				}
			}
			Plugin.LogBoth("[Toggle] 读取 " + StatePath + " — 沿用上次的开关状态（覆盖 config.enabled）。");
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Toggle] 读取 " + StatePath + " 失败：" + ex.Message);
		}
	}

	private static void Save()
	{
		try
		{
			File.WriteAllText(StatePath, "# AbyssSniff reroll 开关（右上角面板及 F3/F4 写入；1=ON 0=OFF）\r\n" + $"master={_master}\r\n" + $"nether={_nether}\r\n" + $"nether2={_nether2}\r\n" + $"exploration={_exploration}\r\n" + $"disaster={_disaster}\r\n" + $"autopath={_autoPath}\r\n" + $"forcechain={_forceChain}\r\n" + $"diagnosticlog={_diagnosticLog}\r\n" + $"routeoverlay={_routeOverlay}\r\n" + $"bossresistanceoverlay={_bossResistanceOverlay}\r\n");
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Toggle] 写入 " + StatePath + " 失败：" + ex.Message);
		}
	}
}
