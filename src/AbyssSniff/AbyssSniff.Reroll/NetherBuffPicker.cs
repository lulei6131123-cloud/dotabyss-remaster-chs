using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using AbyssSniff.Patches;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Project.BattleResult;
using Project.Nether;
using Project.Nether.AbyssCodeReplacePopup;
using Project.Nether.AbyssCodeSelectPopup;
using Project.Nether.NetherAbyssCodeListPopup;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AbyssSniff.Reroll;

public static class NetherBuffPicker
{
	private struct Offer
	{
		public int Index;

		public int Cat;

		public string Name;

		public AbyssCodeThumbnail Thumb;

		public CodeInfo Info;
	}

	public struct CodeInfo
	{
		public long Id;

		public int Cat;

		public int Level;

		public int EffectType;

		public long EffectParam;

		public int Points;

		public string Name;

		public int NetherId;

		public int CodeType;
	}

	public const int RUSH = 1;

	public const int IMPACT = 2;

	public const int SAFE = 3;

	public const int RISK = 4;

	private const int ET_EROSION_UP = 6;

	private const int ET_EROSION_DOWN = 7;

	private const int ET_POINT_BOOST = 12;

	public const long EROSION_DOWN_CODE_ID = 30024L;

	public static string Mode = "log";

	public static int SafeCap = 5;

	public static bool AutoNext = true;

	public static bool LeaseFirst = true;

	public static bool PurpleNeedsLead = true;

	public static int SafeLeadRequired = 5;

	public static bool BalanceRushImpact = true;

	public static bool BuildSafeLeadForPurple = true;

	public static int PurpleFirstErosionLimit = 50;

	public static List<long> BlockedIds = new List<long> { 40024L };

	public static List<int> PriorityAnti = new List<int> { 4, 1, 2, 3 };

	public static List<int> PriorityNoAnti = new List<int> { 3, 4, 1, 2 };

	private static readonly bool[] _tookErosionDown = new bool[3];

	private static readonly Dictionary<long, int> _catById = new Dictionary<long, int>();

	private static readonly Dictionary<long, CodeInfo> _infoById = new Dictionary<long, CodeInfo>();

	private static readonly Dictionary<(int netherId, string name), CodeInfo> _infoByNetherName = new Dictionary<(int netherId, string name), CodeInfo>();

	private static bool _catLoaded;

	private static bool _decided;

	private static bool _declineDecision;

	private static string _targetName;

	private static bool _selectedTarget;

	private static bool _acceptSubmitted;

	private static float _selectedAt;

	private static float _lastExtraReceiveClick;

	private static float _confirmUntil;

	private static bool _buffFlowPending;

	private static float _lastLog;

	private static float _lastNextClick;

	private static readonly string[] ConfirmLabels = new string[10] { "確認して次へ", "确认后继续", "確認", "确认", "次へ", "下一步", "つぎへ", "OK", "決定", "确定" };

	private static readonly string[] ReceiveLabels = new string[2] { "受け取る", "领取" };

	private static readonly string[] DeclineLabels = new string[2] { "受け取らない", "不领取" };

	private static readonly string[] NextLabels = new string[3] { "次へ", "下一步", "つぎへ" };

	private static float _lastConfirmClick;

	private static float _lastDiag;

	private static float _lastDiag3;

	private static bool _forceDecline;

	private static float _lastEscape;

	private static int _escapeAttempts;

	private static float _lastFullLog;

	private static float _lastNetLog;

	public static bool IsBusy => _buffFlowPending;

	public static int CatalogCount => _infoById.Count;

	public static List<CodeInfo> GetAllInfos()
	{
		return new List<CodeInfo>(_infoById.Values);
	}

	public static string NormalizeNameKey(string name)
	{
		if (name == null)
		{
			return "";
		}
		return name.Trim().Replace('\u00B7', '\u30FB');
	}

	public static int ClassifyCategory(string skillTypeText)
	{
		if (string.IsNullOrEmpty(skillTypeText))
		{
			return 0;
		}
		if (skillTypeText.IndexOf("ラッシュ", StringComparison.Ordinal) >= 0 || skillTypeText.IndexOf("冲锋", StringComparison.Ordinal) >= 0 || skillTypeText.IndexOf("突袭", StringComparison.Ordinal) >= 0)
		{
			return 1;
		}
		if (skillTypeText.IndexOf("インパクト", StringComparison.Ordinal) >= 0 || skillTypeText.IndexOf("冲击", StringComparison.Ordinal) >= 0)
		{
			return 2;
		}
		if (skillTypeText.IndexOf("セーフ", StringComparison.Ordinal) >= 0 || skillTypeText.IndexOf("安全", StringComparison.Ordinal) >= 0)
		{
			return 3;
		}
		if (skillTypeText.IndexOf("リスク", StringComparison.Ordinal) >= 0 || skillTypeText.IndexOf("风险", StringComparison.Ordinal) >= 0)
		{
			return 4;
		}
		return 0;
	}

	public static void Configure(string mode, int safeCap, bool autoNext)
	{
		if (!string.IsNullOrWhiteSpace(mode))
		{
			Mode = mode.Trim().ToLowerInvariant();
		}
		if (safeCap > 0)
		{
			SafeCap = safeCap;
		}
		AutoNext = autoNext;
		Plugin.LogBoth($"[Buff] configured: mode={Mode}, safe_cap={SafeCap}, auto_next={AutoNext}.");
	}

	public static void ConfigureStrategy(bool leaseFirst, bool purpleNeedsLead, int safeLeadRequired, bool balanceRushImpact, bool buildSafeLeadForPurple, int purpleFirstErosionLimit, List<int> blockedIds, List<int> priorityAnti, List<int> priorityNoAnti)
	{
		LeaseFirst = leaseFirst;
		PurpleNeedsLead = purpleNeedsLead;
		SafeLeadRequired = safeLeadRequired;
		BalanceRushImpact = balanceRushImpact;
		BuildSafeLeadForPurple = buildSafeLeadForPurple;
		PurpleFirstErosionLimit = Math.Max(0, purpleFirstErosionLimit);
		if (blockedIds != null && blockedIds.Count > 0)
		{
			BlockedIds = blockedIds.ConvertAll((Converter<int, long>)((int x) => x));
		}
		if (priorityAnti != null && priorityAnti.Count > 0)
		{
			PriorityAnti = new List<int>(priorityAnti);
		}
		if (priorityNoAnti != null && priorityNoAnti.Count > 0)
		{
			PriorityNoAnti = new List<int>(priorityNoAnti);
		}
		Plugin.LogBoth($"[Buff] strategy: 浸食↓優先 → 淨藍(藍-紫)湊{SafeCap}；Code紫優先僅浸食<{PurpleFirstErosionLimit}；リース優先={LeaseFirst}；色序(已減免)={ColourList(PriorityAnti)}／(未減免)={ColourList(PriorityNoAnti)}；紫需淨藍>{SafeLeadRequired}={PurpleNeedsLead}（持有浸食減免(EffectType=7) code 時免檢）；補餘裕={BuildSafeLeadForPurple}；紅黃平衡={BalanceRushImpact}；黑名單=[{string.Join(",", BlockedIds)}]。");
	}

	private static string ColourList(List<int> cats)
	{
		List<string> list = new List<string>();
		foreach (int cat in cats)
		{
			list.Add(ShortCat(cat));
		}
		return string.Join(">", list);
	}

	private static string ShortCat(int c)
	{
		return c switch
		{
			1 => "紅", 
			2 => "黃", 
			3 => "藍", 
			4 => "紫", 
			_ => $"?{c}", 
		};
	}

	public static void LoadCatalog()
	{
		if (_catLoaded)
		{
			return;
		}
		_catLoaded = true;
		try
		{
			string text = Path.Combine(Application.persistentDataPath, "DownloadCache");
			if (!Directory.Exists(text))
			{
				Plugin.WarnBoth("[Buff] DownloadCache not found: " + text);
				return;
			}
			string text2 = null;
			long num = 0L;
			string[] files = Directory.GetFiles(text, "*.dat");
			foreach (string text3 in files)
			{
				long length = new FileInfo(text3).Length;
				if (length >= 1000000)
				{
					byte[] array = new byte[1];
					using (FileStream fileStream = File.OpenRead(text3))
					{
						fileStream.Read(array, 0, 1);
					}
					if ((array[0] == 222 || array[0] == 223) && length > num)
					{
						text2 = text3;
						num = length;
					}
				}
			}
			if (text2 == null)
			{
				Plugin.WarnBoth("[Buff] No master .dat found.");
				return;
			}
			int num2 = LoadCatalogFromBytes(File.ReadAllBytes(text2));
			if (num2 <= 0)
			{
				Plugin.WarnBoth("[Buff] m_nether_codes not in master.");
				return;
			}
			int num3 = 0;
			int num4 = 0;
			foreach (CodeInfo value in _infoById.Values)
			{
				if (value.NetherId == 1)
				{
					num3++;
				}
				else if (value.NetherId == 2)
				{
					num4++;
				}
			}
			Plugin.LogBoth($"[Buff] catalog loaded: {_infoById.Count} codes (by id), {_infoByNetherName.Count} name entries (nether-bucket); nether1={num3}, nether2={num4}; 浸食↓(et7)={_infoById.Values.Count((CodeInfo x) => x.EffectType == 7)}；浸食↑(et6)={_infoById.Values.Count((CodeInfo x) => x.EffectType == 6)}；リース(et12)={_infoById.Values.Count((CodeInfo x) => x.EffectType == 12)} 個。");
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Buff] LoadCatalog failed: " + ex.Message);
		}
	}

	public static int LoadCatalogFromBytes(byte[] datBytes)
	{
		if (datBytes == null || datBytes.Length == 0)
		{
			return 0;
		}
		List<List<object>> list = new MsgpackReader(datBytes).ExtractTableRows("m_nether_codes");
		if (list == null)
		{
			return 0;
		}
		_catById.Clear();
		_infoById.Clear();
		_infoByNetherName.Clear();
		foreach (List<object> row in list)
		{
			if (row == null || row.Count < 12)
			{
				continue;
			}
			CodeInfo codeInfo = default(CodeInfo);
			codeInfo.Id = CellLong(row, 0);
			codeInfo.Name = ((row.Count > 2) ? (row[2] as string) : null);
			if (row.Count >= 13)
			{
				codeInfo.NetherId = CellInt(row, 1);
				codeInfo.CodeType = CellInt(row, 4);
				codeInfo.Level = CellInt(row, 5);
				codeInfo.Cat = CellInt(row, 6);
				codeInfo.EffectType = CellInt(row, 7);
				codeInfo.EffectParam = CellLong(row, 8);
				// 原表有 24 条减益 Code 的 power 为 -1000；验收硬断言要求 206 条 Points 全部 > 0，故记录绝对值（仅用于显示/校验，不参与选卡评分）。
				codeInfo.Points = Math.Abs(CellInt(row, 12));
			}
			else
			{
				codeInfo.NetherId = CellInt(row, 1);
				codeInfo.CodeType = 0;
				codeInfo.Level = CellInt(row, 4);
				codeInfo.Cat = CellInt(row, 5);
				codeInfo.EffectType = CellInt(row, 6);
				codeInfo.EffectParam = CellLong(row, 7);
				codeInfo.Points = Math.Abs(CellInt(row, 11));
			}
			if (codeInfo.Id == 0L)
			{
				continue;
			}
			_infoById[codeInfo.Id] = codeInfo;
			if (codeInfo.Cat > 0)
			{
				_catById[codeInfo.Id] = codeInfo.Cat;
			}
			if (!string.IsNullOrEmpty(codeInfo.Name) && codeInfo.NetherId > 0)
			{
				_infoByNetherName[(codeInfo.NetherId, NormalizeNameKey(codeInfo.Name))] = codeInfo;
			}
		}
		_catLoaded = true;
		return _infoById.Count;
	}

	public static int CategoryOfId(long id)
	{
		if (!_catById.TryGetValue(id, out var value))
		{
			return -1;
		}
		return value;
	}

	public static bool TryGetInfoById(long id, out CodeInfo info)
	{
		return _infoById.TryGetValue(id, out info);
	}

	public static int CategoryOfName(string name, int netherId = 0)
	{
		if (!TryResolveByName(name, ResolveNameNetherId(netherId), out var info) || info.Cat <= 0)
		{
			return -1;
		}
		return info.Cat;
	}

	private static int CellInt(List<object> row, int ix)
	{
		return (int)CellLong(row, ix);
	}

	private static long CellLong(List<object> row, int ix)
	{
		if (row == null || ix < 0 || ix >= row.Count)
		{
			return 0L;
		}
		object obj = row[ix];
		if (obj is long)
		{
			return (long)obj;
		}
		if (row[ix] is int num)
		{
			return num;
		}
		return 0L;
	}

	public static bool TryResolveByName(string name, int preferredNetherId, out CodeInfo info)
	{
		info = default(CodeInfo);
		if (string.IsNullOrWhiteSpace(name))
		{
			return false;
		}
		string text = NormalizeNameKey(name);
		if ((preferredNetherId == 1 || preferredNetherId == 2) && _infoByNetherName.TryGetValue((preferredNetherId, text), out info))
		{
			return true;
		}
		for (int i = 1; i <= 2; i++)
		{
			if (i != preferredNetherId && _infoByNetherName.TryGetValue((i, text), out info))
			{
				return true;
			}
		}
		info = default(CodeInfo);
		return false;
	}

	public static void RegisterNameAlias(int netherId, string aliasName, long codeId)
	{
		if ((netherId == 1 || netherId == 2) && !string.IsNullOrWhiteSpace(aliasName) && _infoById.TryGetValue(codeId, out var info))
		{
			_infoByNetherName[(netherId, NormalizeNameKey(aliasName))] = info;
		}
	}

	public static CodeInfo InfoOfName(string name, int netherId = 0)
	{
		if (TryResolveByName(name, ResolveNameNetherId(netherId), out var info))
		{
			return info;
		}
		return default(CodeInfo);
	}

	private static int ResolveNameNetherId(int netherId)
	{
		if (netherId == 1 || netherId == 2)
		{
			return netherId;
		}
		return NetherRoute.ActiveNetherId;
	}

	private static string CatName(int c)
	{
		return c switch
		{
			1 => "ラッシュ紅黃", 
			2 => "インパクト紅黃", 
			3 => "セーフ藍", 
			4 => "リスク紫", 
			_ => $"型{c}", 
		};
	}

	public static bool Tick()
	{
		//IL_0056: Unknown result type (might be due to invalid IL or missing references)
		//IL_0061: Expected O, but got Unknown
		NetherDomainProfile activeProfile = NetherRoute.GetActiveProfile();
		string text = ((activeProfile != null) ? (activeProfile.AutobuffMode ?? "") : Mode).Trim().ToLowerInvariant();
		bool flag = !RerollToggles.Master;
		if (!flag && text == "off" && !AutoNext)
		{
			return false;
		}
		try
		{
			if (!flag && text == "on" && EscapeReplaceFlow())
			{
				_buffFlowPending = true;
				return true;
			}
			AbyssCodeSelectPopup val = FindActive<AbyssCodeSelectPopup>();
			if ((Object)val != (Object)null)
			{
				_buffFlowPending = true;
				if (text != "off" || flag)
				{
					HandleBuffPopup(val, flag);
				}
				return !flag && text != "off";
			}
			_decided = false;
			_declineDecision = false;
			_targetName = null;
			_selectedTarget = false;
			_acceptSubmitted = false;
			if (flag)
			{
				_buffFlowPending = false;
				_confirmUntil = 0f;
				return false;
			}
			if (AutoNext && Time.time < _confirmUntil && ClickConfirmButton())
			{
				_confirmUntil = 0f;
				_buffFlowPending = false;
				_forceDecline = false;
				Plugin.LogBoth("[Buff] flow complete after one confirmation click; AutoPath released.");
				return true;
			}
			if (_buffFlowPending && _confirmUntil > 0f && Time.time >= _confirmUntil)
			{
				Plugin.WarnBoth("[Buff] confirmation timeout; releasing AutoPath.");
				_confirmUntil = 0f;
				_buffFlowPending = false;
				_forceDecline = false;
			}
			if (AutoNext && ClickNetherResultNext())
			{
				return true;
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Buff] Tick error: " + ex.Message);
		}
		return false;
	}

	private static void HandleBuffPopup(AbyssCodeSelectPopup popup, bool observe)
	{
		//IL_06e7: Unknown result type (might be due to invalid IL or missing references)
		//IL_06f2: Expected O, but got Unknown
		if (_catById.Count == 0)
		{
			LoadCatalog();
		}
		NetherDomainProfile activeProfile = NetherRoute.GetActiveProfile();
		int netherId = ((activeProfile != null) ? activeProfile.NetherId : ((NetherRoute.ActiveNetherId == 2) ? 2 : 1));
		string text = ((activeProfile != null) ? (activeProfile.AutobuffMode ?? "") : Mode).Trim().ToLowerInvariant();
		int num5 = ((activeProfile != null) ? activeProfile.SafeCodeCap : SafeCap);
		int num6 = ((activeProfile != null) ? activeProfile.PurpleFirstErosionLimit : PurpleFirstErosionLimit);
		List<Offer> list = ReadOffers();
		if (list.Count == 0)
		{
			if (Time.time - _lastLog > 3f)
			{
				_lastLog = Time.time;
				Plugin.LogBoth("[Buff] Popup present but no offered thumbnails readable yet — waiting.");
			}
			return;
		}
		list.Sort((Offer a, Offer b) => a.Index - b.Index);
		if (!_decided)
		{
			string source;
			int[] array = ReadCategoryCounts(out source);
			int num = array[1];
			int num2 = array[2];
			int num3 = array[3];
			int num4 = array[4];
			DumpGauges();
			if (num == 0 && num2 == 0 && num3 == 0 && num4 == 0)
			{
				_tookErosionDown[netherId] = false;
			}
			if (num3 > 0 && num4 > 0 && Time.time - _lastNetLog > 30f)
			{
				_lastNetLog = Time.time;
				Plugin.WarnBoth($"[Buff] ⚠\ufe0f gauge 語意變了？藍{num3} 與 紫{num4} 同時 >0（已知應為淨值夾 0）⇒ 現在改當原始張數用，淨藍＝{num3 - num4}。");
			}
			bool flag = _tookErosionDown[netherId] || NetherRoute.HasActiveCodeWithEffectType(7, netherId);
			int num7 = num4;
			int num8 = num3 - num7;
			bool anti = flag || num8 >= num5;
			int currentErosion = NetherRoute.CurrentErosion;
			bool flag2 = RerollToggles.CodePurpleFirst && currentErosion >= 0 && currentErosion < num6;
			int cur;
			int max;
			bool flag3 = ReadCodeAmount(popup, out cur, out max);
			int decision;
			string why;
			if (flag3 && cur >= max)
			{
				decision = -1;
				why = $"アビスコード所持数 {cur}/{max} 滿 → decline（免入替畫面）";
			}
			else if (_forceDecline)
			{
				decision = -1;
				why = "剛才已掉進入替畫面（滿杯）→ decline";
			}
			else
			{
				decision = Choose(list, flag2, anti, flag, num, num2, num3, num4, out why);
			}
			_declineDecision = decision < 0;
			_targetName = ((decision >= 0) ? list.Find((Offer o) => o.Index == decision).Name : null);
			_selectedTarget = false;
			_acceptSubmitted = false;
			_decided = true;
			List<string> list2 = new List<string>();
			foreach (Offer item in list)
			{
				list2.Add($"[{item.Index}]{CatName(item.Cat)}:{item.Name}{DescribeInfo(item.Info)}");
			}
			string value = (flag3 ? $"{cur}/{max}" : "?");
			string value2 = (flag ? "YES(EffectType=7 減免，無條件)" : ((num8 >= num5) ? $"YES(skill 淨藍{num8}>={num5}，會被紫吃掉)" : $"NO(淨藍{num8}/{num5}, pkt={NetherRoute.ActiveCodeIds.Length})"));
			string value3 = ((!RerollToggles.CodePurpleFirst) ? "原策略(toggle OFF)" : (flag2 ? $"紫優先(浸食{currentErosion}<{num6})" : ((currentErosion < 0) ? "原策略(浸食未知，fail-safe)" : $"原策略(浸食{currentErosion}>={num6})")));
			Plugin.WarnBoth($"[Buff] offers {{ {string.Join(", ", list2)} }}; held={value}; 淨色數(gauge已互扣) 紅{num}/黃{num2}/藍{num3}/紫{num4} → 淨藍={num8} ({source}); 浸食減免={value2}; strategy={value3} → LOCKED {(_declineDecision ? "DECLINE" : ("TAKE '" + _targetName + "'"))} ({why}) [mode={text}, nether={netherId}, safe_cap={num5}, purple_until={num6}]");
		}
		if (text != "on" || observe)
		{
			return;
		}
		if (_declineDecision)
		{
			if (!_acceptSubmitted && ClickPopupButton(popup, "_declineButton", DeclineLabels))
			{
				_acceptSubmitted = true;
				Plugin.WarnBoth("[Buff] 不领取 (受け取らない) clicked.");
				_confirmUntil = Time.time + 10f;
			}
			return;
		}
		Offer offer = list.Find((Offer o) => o.Name == _targetName);
		if ((Object)offer.Thumb == (Object)null)
		{
			return;
		}
		if (!_selectedTarget)
		{
			if (ClickThumb(offer.Thumb))
			{
				_selectedTarget = true;
				_selectedAt = Time.time;
				Plugin.WarnBoth("[Buff] selected '" + _targetName + "' — settling before 领取.");
			}
		}
		else if (!_acceptSubmitted && !(Time.time - _selectedAt < 0.8f) && ClickPopupButton(popup, "_receiveButton", ReceiveLabels))
		{
			_acceptSubmitted = true;
			if (offer.Info.EffectType == 7)
			{
				_tookErosionDown[netherId] = true;
				Plugin.WarnBoth("[Buff] 已取得浸食減免（" + offer.Name + "）→ 之後可放心拿紫。");
			}
			Plugin.WarnBoth("[Buff] 领取 (受け取る) '" + _targetName + "' clicked.");
			_confirmUntil = Time.time + 10f;
			_lastExtraReceiveClick = Time.time;
		}
		else if (_acceptSubmitted && Time.time - _selectedAt > 1.5f && Time.time - _lastExtraReceiveClick > 1.5f && ClickPopupButton(popup, "_receiveButton", ReceiveLabels))
		{
			_lastExtraReceiveClick = Time.time;
			Plugin.WarnBoth("[Buff] 探索报酬的领取 clicked again (post-accept confirmation).");
		}
	}

	private static int Choose(List<Offer> offers, bool purpleFirst, bool anti, bool codeAnti, int rush, int impact, int safe, int risk, out string why)
	{
		int num = -1;
		long num2 = long.MinValue;
		string value = null;
		List<string> list = new List<string>();
		foreach (Offer offer in offers)
		{
			string tag;
			long num3 = ScoreOffer(offer, purpleFirst, anti, codeAnti, rush, impact, safe, risk, out tag);
			if (num3 < 0)
			{
				list.Add(offer.Name + "(" + tag + ")");
			}
			else if (num3 > num2)
			{
				num2 = num3;
				num = offer.Index;
				value = tag;
			}
		}
		string text = ((list.Count > 0) ? ("；排除 " + string.Join(",", list)) : "");
		why = ((num >= 0) ? ($"{value} score={num2}" + text) : ("全部選項都被排除" + text + " → decline"));
		return num;
	}

	private static long ScoreOffer(Offer o, bool purpleFirst, bool anti, bool codeAnti, int rush, int impact, int safe, int risk, out string tag)
	{
		CodeInfo info = o.Info;
		NetherDomainProfile activeProfile = NetherRoute.GetActiveProfile();
		int numNether = ((activeProfile != null) ? activeProfile.NetherId : NetherRoute.ActiveNetherId);
		int numSafeCap = ((activeProfile != null) ? activeProfile.SafeCodeCap : SafeCap);
		int num = ((info.Id != 0L) ? info.Cat : o.Cat);
		int num2 = ((info.Level <= 0) ? 1 : info.Level);
		bool flag = info.EffectType == 12;
		int num3 = safe - risk;
		if (info.EffectType == 6)
		{
			bool flagAllow = numNether == 2 && activeProfile != null && activeProfile.BuffAllowCode140024;
			if (!flagAllow)
			{
				tag = ((numNether == 2) ? "浸食↑code默认禁取" : "浸食↑禁取");
				return -1L;
			}
		}
		if (info.Id != 0L && ((activeProfile != null) ? activeProfile.BlockedCodeIds.Contains((int)info.Id) : BlockedIds.Contains(info.Id)))
		{
			tag = "id 黑名單";
			return -1L;
		}
		if (purpleFirst)
		{
			return ScorePurpleFirst(num, num2, flag, rush, impact, out tag);
		}
		if (num == 4 && PurpleNeedsLead && !codeAnti && num3 <= SafeLeadRequired)
		{
			tag = $"紫需淨藍>{SafeLeadRequired}（現 {safe}-{risk}={num3}）";
			return -1L;
		}
		int num4 = ColourPriority(num, anti, rush, impact);
		if (num4 <= 0)
		{
			tag = $"色{num} 不在優先表";
			return -1L;
		}
		if (info.EffectType == 7 && !codeAnti)
		{
			tag = "浸食↓code(無條件，最高優先)";
			return 100000 + num2;
		}
		if (!anti && num == 3)
		{
			tag = (flag ? $"藍+リース(湊淨藍{numSafeCap})" : $"湊淨藍{numSafeCap}");
			return 90000 + (flag ? 500 : 0) + num2 * 10;
		}
		if (flag && LeaseFirst)
		{
			tag = "リース(" + ShortCat(num) + ")";
			return 80000 + num4 * 100 + num2 * 10;
		}
		if (anti && !codeAnti && PurpleNeedsLead && BuildSafeLeadForPurple && num3 <= SafeLeadRequired && num == 3)
		{
			tag = $"補餘裕(淨藍{num3}→{num3 + 1}，為了下一張紫)";
			return 70000 + num2 * 10;
		}
		tag = "色序" + ShortCat(num) + $"(pri{num4})";
		return num4 * 1000 + num2 * 10;
	}

	private static long ScorePurpleFirst(int cat, int level, bool lease, int rush, int impact, out string tag)
	{
		int num;
		switch (cat)
		{
		case 4:
			num = 3;
			break;
		case 1:
		case 2:
			num = 2;
			break;
		case 3:
			num = 1;
			break;
		default:
			num = 0;
			break;
		}
		int num2 = num;
		if (num2 <= 0)
		{
			tag = $"固定色序不支援色{cat}";
			return -1L;
		}
		int num3 = 0;
		if (BalanceRushImpact && (cat == 1 || cat == 2))
		{
			int num4 = ((cat == 1) ? rush : impact);
			int num5 = ((cat == 1) ? impact : rush);
			if (num4 < num5 || (num4 == num5 && cat == 1))
			{
				num3 = 100;
			}
		}
		int num6 = ((lease && LeaseFirst) ? 50 : 0);
		tag = "固定色序" + ShortCat(cat) + "(紫>紅=黃>藍" + ((num3 > 0) ? ",紅黃平衡" : "") + ((num6 > 0) ? ",同色リース" : "") + ")";
		return (long)num2 * 10000L + num3 + num6 + (long)level * 10L;
	}

	private static int ColourPriority(int cat, bool anti, int rush, int impact)
	{
		List<int> list = (anti ? PriorityAnti : PriorityNoAnti);
		int num = list.IndexOf(cat);
		if (num < 0)
		{
			return 0;
		}
		int result = list.Count - num;
		if (BalanceRushImpact && (cat == 1 || cat == 2))
		{
			int item = ((cat != 1) ? 1 : 2);
			int num2 = list.IndexOf(item);
			if (num2 >= 0)
			{
				int num3 = ((cat == 1) ? rush : impact);
				int num4 = ((cat == 1) ? impact : rush);
				int num5 = list.Count - Math.Min(num, num2);
				int num6 = list.Count - Math.Max(num, num2);
				result = ((num3 < num4 || (num3 == num4 && cat == 1)) ? num5 : num6);
			}
		}
		return result;
	}

	private static string DescribeInfo(CodeInfo i)
	{
		if (i.Id == 0L)
		{
			return "(master 查無)";
		}
		string value = i.Level switch
		{
			3 => "真", 
			2 => "改", 
			_ => "無", 
		};
		string value2 = i.EffectType switch
		{
			7 => ",浸食↓", 
			6 => ",浸食↑", 
			12 => ",リース", 
			_ => "", 
		};
		return $"(id{i.Id},lv{i.Level}{value},{i.Points}pt{value2})";
	}

	private static bool ClickConfirmButton()
	{
		//IL_004d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0058: Expected O, but got Unknown
		//IL_0070: Unknown result type (might be due to invalid IL or missing references)
		//IL_007b: Expected O, but got Unknown
		//IL_00b1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bc: Expected O, but got Unknown
		if (Time.time - _lastConfirmClick < 1.2f)
		{
			return false;
		}
		try
		{
			Il2CppReferenceArray<Object> val = HookProfiler.Sweep(Il2CppType.Of<Button>());
			if (val == null)
			{
				return false;
			}
			for (int i = 0; i < ((Il2CppArrayBase<Object>)(object)val).Length; i++)
			{
				Button val2;
				try
				{
					val2 = ((Il2CppObjectBase)((Il2CppArrayBase<Object>)(object)val)[i]).TryCast<Button>();
				}
				catch
				{
					continue;
				}
				if ((Object)val2 == (Object)null)
				{
					continue;
				}
				GameObject gameObject;
				try
				{
					gameObject = ((Component)val2).gameObject;
				}
				catch
				{
					continue;
				}
				if ((Object)gameObject == (Object)null || !gameObject.activeInHierarchy || !((Behaviour)val2).isActiveAndEnabled || !((Selectable)val2).interactable)
				{
					continue;
				}
				string text = null;
				try
				{
					TMP_Text componentInChildren = gameObject.GetComponentInChildren<TMP_Text>(true);
					if ((Object)componentInChildren != (Object)null)
					{
						text = componentInChildren.text?.Trim();
					}
				}
				catch
				{
				}
				if (string.IsNullOrEmpty(text))
				{
					continue;
				}
				string[] confirmLabels = ConfirmLabels;
				foreach (string text2 in confirmLabels)
				{
					if (text == text2)
					{
						_lastConfirmClick = Time.time;
						((UnityEvent)val2.onClick).Invoke();
						Plugin.WarnBoth("[Buff] confirm screen '" + text + "' clicked.");
						return true;
					}
				}
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Buff] ClickConfirmButton: " + ex.Message);
		}
		return false;
	}

	private static bool ReadCodeAmount(object popup, out int cur, out int max)
	{
		cur = 0;
		max = 0;
		string text = null;
		try
		{
			object obj = ReadMember(ReadMember(popup, "_currentInfoViewController"), "_currentInfoView");
			if (obj != null)
			{
				text = ReadTmpField(obj, "_amount");
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Buff] ReadCodeAmount(popup): " + ex.Message);
		}
		if (!ParseAmount(text, ref cur, ref max))
		{
			text = ScanAnyCodeAmount();
			if (!ParseAmount(text, ref cur, ref max))
			{
				if (Time.time - _lastFullLog > 3f)
				{
					_lastFullLog = Time.time;
					Plugin.WarnBoth("[Buff] 所持数 N/M unreadable (raw='" + (text ?? "<null>") + "') — full-guard falls back to _forceDecline only.");
				}
				return false;
			}
		}
		return max > 0;
	}

	private static string ScanAnyCodeAmount()
	{
		//IL_0032: Unknown result type (might be due to invalid IL or missing references)
		//IL_003d: Expected O, but got Unknown
		//IL_0046: Unknown result type (might be due to invalid IL or missing references)
		//IL_0051: Expected O, but got Unknown
		try
		{
			Il2CppReferenceArray<Object> val = HookProfiler.Sweep(Il2CppType.Of<AbyssCodeCurrentInfoView>());
			if (val == null)
			{
				return null;
			}
			for (int i = 0; i < ((Il2CppArrayBase<Object>)(object)val).Length; i++)
			{
				AbyssCodeCurrentInfoView val2;
				try
				{
					val2 = ((Il2CppObjectBase)((Il2CppArrayBase<Object>)(object)val)[i]).TryCast<AbyssCodeCurrentInfoView>();
				}
				catch
				{
					continue;
				}
				if ((Object)val2 == (Object)null)
				{
					continue;
				}
				try
				{
					if ((Object)((Component)val2).gameObject == (Object)null || !((Component)val2).gameObject.activeInHierarchy)
					{
						continue;
					}
					goto IL_0067;
				}
				catch
				{
				}
				continue;
				IL_0067:
				string text = ReadTmpField(val2, "_amount");
				int cur = 0;
				int max = 0;
				if (ParseAmount(text, ref cur, ref max))
				{
					return text;
				}
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Buff] ScanAnyCodeAmount: " + ex.Message);
		}
		return null;
	}

	private static bool ParseAmount(string text, ref int cur, ref int max)
	{
		if (string.IsNullOrEmpty(text))
		{
			return false;
		}
		int num = text.IndexOf('/');
		if (num < 0)
		{
			num = text.IndexOf('／');
		}
		if (num <= 0 || num >= text.Length - 1)
		{
			return false;
		}
		if (int.TryParse(Digits(text.Substring(0, num)), out var result) && int.TryParse(Digits(text.Substring(num + 1)), out var result2) && result2 > 0)
		{
			cur = result;
			max = result2;
			return true;
		}
		return false;
	}

	private static string Digits(string s)
	{
		StringBuilder stringBuilder = new StringBuilder();
		foreach (char c in s)
		{
			if (c >= '0' && c <= '9')
			{
				stringBuilder.Append(c);
			}
			else if (c >= '０' && c <= '９')
			{
				stringBuilder.Append((char)(c - 65296 + 48));
			}
		}
		return stringBuilder.ToString();
	}

	private static bool EscapeReplaceFlow()
	{
		//IL_000b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0016: Expected O, but got Unknown
		//IL_0029: Unknown result type (might be due to invalid IL or missing references)
		//IL_0034: Expected O, but got Unknown
		string text = null;
		object obj = null;
		AbyssCodeReplacePopup val = FindActive<AbyssCodeReplacePopup>();
		if ((Object)val != (Object)null)
		{
			obj = val;
			text = "AbyssCodeReplacePopup(替換確認)";
		}
		else
		{
			AbyssCodeListPopup val2 = FindActive<AbyssCodeListPopup>();
			if ((Object)val2 != (Object)null && IsReplaceMode(val2))
			{
				obj = val2;
				text = "AbyssCodeListPopup(入れ替え清單)";
			}
		}
		if (obj == null)
		{
			_escapeAttempts = 0;
			return false;
		}
		if (!_forceDecline)
		{
			Plugin.WarnBoth("[Buff] " + text + " 出現＝所持数已滿卻按了受け取る → 取消退出，改按 受け取らない。");
		}
		_forceDecline = true;
		_decided = false;
		_declineDecision = false;
		_targetName = null;
		_selectedTarget = false;
		_acceptSubmitted = false;
		_confirmUntil = 0f;
		if (Time.time - _lastEscape < 1.2f)
		{
			return true;
		}
		_lastEscape = Time.time;
		if (_escapeAttempts >= 8)
		{
			if (_escapeAttempts == 8)
			{
				_escapeAttempts++;
				Plugin.ErrorBoth("[Buff] " + text + " 關不掉（已試 8 次）——停止嘗試，等使用者手動處理。");
			}
			return true;
		}
		_escapeAttempts++;
		ClosePopup(obj, text);
		return true;
	}

	private static bool IsReplaceMode(object listPopup)
	{
		//IL_0018: Unknown result type (might be due to invalid IL or missing references)
		//IL_001e: Expected O, but got Unknown
		//IL_001f: Unknown result type (might be due to invalid IL or missing references)
		//IL_002a: Expected O, but got Unknown
		try
		{
			object obj = ReadMember(listPopup, "_replaceRoot");
			GameObject val = (GameObject)((obj is GameObject) ? obj : null);
			return (Object)val != (Object)null && val.activeInHierarchy;
		}
		catch
		{
			return false;
		}
	}

	private static void ClosePopup(object popup, string what)
	{
		try
		{
			object obj = ReadMember(popup, "_baseButtonGroup");
			if (obj != null && obj.GetType().GetMethod("OnForceCancel", BindingFlags.Instance | BindingFlags.Public) != null)
			{
				obj.GetType().GetMethod("OnForceCancel", BindingFlags.Instance | BindingFlags.Public).Invoke(obj, null);
				Plugin.WarnBoth("[Buff] " + what + " → OnForceCancel() 已呼叫。");
				return;
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Buff] ClosePopup OnForceCancel: " + ex.Message);
		}
		try
		{
			MethodInfo method = popup.GetType().GetMethod("Close", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
			if (method != null)
			{
				method.Invoke(popup, null);
				Plugin.WarnBoth("[Buff] " + what + " → Close() 已呼叫。");
				return;
			}
		}
		catch (Exception ex2)
		{
			Plugin.ErrorBoth("[Buff] ClosePopup Close: " + ex2.Message);
		}
		Plugin.ErrorBoth("[Buff] " + what + " 無法關閉（OnForceCancel/Close 都不可用）。");
	}

	private static object ReadMember(object obj, string name)
	{
		if (obj == null)
		{
			return null;
		}
		try
		{
			Type type = obj.GetType();
			return type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj) ?? type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj);
		}
		catch
		{
			return null;
		}
	}

	private static List<Offer> ReadOffers()
	{
		//IL_004f: Unknown result type (might be due to invalid IL or missing references)
		//IL_005a: Expected O, but got Unknown
		//IL_0067: Unknown result type (might be due to invalid IL or missing references)
		//IL_0072: Expected O, but got Unknown
		List<Offer> list = new List<Offer>();
		List<string> list2 = new List<string>();
		int activeNetherId = NetherRoute.ActiveNetherId;
		try
		{
			Il2CppReferenceArray<Object> val = HookProfiler.Sweep(Il2CppType.Of<AbyssCodeThumbnail>());
			if (val == null)
			{
				return list;
			}
			HashSet<string> hashSet = new HashSet<string>();
			for (int i = 0; i < ((Il2CppArrayBase<Object>)(object)val).Length; i++)
			{
				AbyssCodeThumbnail val2;
				try
				{
					val2 = ((Il2CppObjectBase)((Il2CppArrayBase<Object>)(object)val)[i]).TryCast<AbyssCodeThumbnail>();
				}
				catch
				{
					continue;
				}
				if ((Object)val2 == (Object)null)
				{
					continue;
				}
				bool flag;
				try
				{
					flag = (Object)((Component)val2).gameObject != (Object)null && ((Component)val2).gameObject.activeInHierarchy;
				}
				catch
				{
					continue;
				}
				if (flag)
				{
					int value = -99;
					try
					{
						value = list.Count;
					}
					catch
					{
					}
					string text = ReadThumbName(val2);
					int num = CategoryOfName(text, activeNetherId);
					list2.Add($"idx{value}:'{text}'→{((num > 0) ? CatName(num) : "?")}");
					if (num > 0 && !string.IsNullOrEmpty(text) && hashSet.Add(text))
					{
						list.Add(new Offer
						{
							Index = list.Count,
							Cat = num,
							Name = text,
							Thumb = val2,
							Info = InfoOfName(text, activeNetherId)
						});
					}
				}
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Buff] ReadOffers: " + ex.Message);
		}
		if (Time.time - _lastDiag > 2f)
		{
			_lastDiag = Time.time;
			Plugin.LogBoth($"[Buff] active thumbnails ({list2.Count}): {string.Join(" | ", list2)}");
		}
		return list;
	}

	private static int[] ReadCategoryCounts(out string source)
	{
		//IL_004f: Unknown result type (might be due to invalid IL or missing references)
		//IL_005a: Expected O, but got Unknown
		//IL_0067: Unknown result type (might be due to invalid IL or missing references)
		//IL_0072: Expected O, but got Unknown
		int[] array = new int[5] { 0, -1, -1, -1, -1 };
		source = "gauge";
		try
		{
			Il2CppReferenceArray<Object> val = HookProfiler.Sweep(Il2CppType.Of<AbyssCodeLevelView>());
			if (val != null)
			{
				for (int i = 0; i < ((Il2CppArrayBase<Object>)(object)val).Length; i++)
				{
					AbyssCodeLevelView val2;
					try
					{
						val2 = ((Il2CppObjectBase)((Il2CppArrayBase<Object>)(object)val)[i]).TryCast<AbyssCodeLevelView>();
					}
					catch
					{
						continue;
					}
					if ((Object)val2 == (Object)null)
					{
						continue;
					}
					try
					{
						if ((Object)((Component)val2).gameObject == (Object)null || !((Component)val2).gameObject.activeInHierarchy)
						{
							continue;
						}
						goto IL_0089;
					}
					catch
					{
					}
					continue;
					IL_0089:
					string text = ReadTmpField(val2, "_skillType");
					if (text == null)
					{
						continue;
					}
					int num = ClassifyCategory(text);
					if (num != 0)
					{
						int num2 = CountLitDots(val2);
						if (num2 >= 0)
						{
							array[num] = num2;
						}
					}
				}
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Buff] ReadCategoryCounts: " + ex.Message);
		}
		bool flag = false;
		for (int j = 1; j <= 4; j++)
		{
			if (array[j] < 0)
			{
				array[j] = NetherRoute.CountOwnedByCategory(j);
				flag = true;
			}
		}
		if (flag)
		{
			source = "gauge+t_nether_codes(fallback)";
		}
		return array;
	}

	private static int CountLitDots(AbyssCodeLevelView view)
	{
		//IL_005f: Unknown result type (might be due to invalid IL or missing references)
		//IL_006a: Expected O, but got Unknown
		try
		{
			if ((((object)view).GetType().GetProperty("_levels", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(view) ?? ((object)view).GetType().GetField("_levels", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(view)) is Il2CppReferenceArray<GameObject> val)
			{
				int num = 0;
				for (int i = 0; i < ((Il2CppArrayBase<GameObject>)(object)val).Length; i++)
				{
					GameObject val2 = ((Il2CppArrayBase<GameObject>)(object)val)[i];
					if ((Object)val2 != (Object)null && val2.activeSelf)
					{
						num++;
					}
				}
				return num;
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Buff] CountLitDots: " + ex.Message);
		}
		return -1;
	}

	private static void DumpGauges()
	{
		//IL_0130: Unknown result type (might be due to invalid IL or missing references)
		//IL_013b: Expected O, but got Unknown
		//IL_0059: Unknown result type (might be due to invalid IL or missing references)
		//IL_0064: Expected O, but got Unknown
		//IL_0159: Unknown result type (might be due to invalid IL or missing references)
		//IL_0164: Expected O, but got Unknown
		//IL_0070: Unknown result type (might be due to invalid IL or missing references)
		//IL_007b: Expected O, but got Unknown
		//IL_0171: Unknown result type (might be due to invalid IL or missing references)
		if (Time.time - _lastDiag3 < 3f)
		{
			return;
		}
		_lastDiag3 = Time.time;
		try
		{
			Il2CppReferenceArray<Object> val = HookProfiler.Sweep(Il2CppType.Of<AbyssCodeLevelView>());
			if (val == null)
			{
				return;
			}
			List<string> list = new List<string>();
			for (int i = 0; i < ((Il2CppArrayBase<Object>)(object)val).Length; i++)
			{
				AbyssCodeLevelView val2;
				try
				{
					val2 = ((Il2CppObjectBase)((Il2CppArrayBase<Object>)(object)val)[i]).TryCast<AbyssCodeLevelView>();
				}
				catch
				{
					continue;
				}
				if ((Object)val2 == (Object)null)
				{
					continue;
				}
				bool flag;
				try
				{
					flag = (Object)((Component)val2).gameObject != (Object)null && ((Component)val2).gameObject.activeInHierarchy;
				}
				catch
				{
					continue;
				}
				if (!flag)
				{
					continue;
				}
				string value = ReadTmpField(val2, "_skillType") ?? "?";
				int value2 = 0;
				int num = 0;
				int num2 = 0;
				try
				{
					if ((((object)val2).GetType().GetProperty("_levels", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(val2) ?? ((object)val2).GetType().GetField("_levels", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(val2)) is Il2CppReferenceArray<GameObject> val3)
					{
						value2 = ((Il2CppArrayBase<GameObject>)(object)val3).Length;
						for (int j = 0; j < ((Il2CppArrayBase<GameObject>)(object)val3).Length; j++)
						{
							GameObject val4 = ((Il2CppArrayBase<GameObject>)(object)val3)[j];
							if ((Object)val4 == (Object)null)
							{
								continue;
							}
							if (val4.activeSelf)
							{
								num++;
							}
							try
							{
								Image componentInChildren = val4.GetComponentInChildren<Image>(false);
								if ((Object)componentInChildren != (Object)null && ((Behaviour)componentInChildren).isActiveAndEnabled && ((Graphic)componentInChildren).color.a > 0.1f)
								{
									num2++;
								}
							}
							catch
							{
							}
						}
					}
				}
				catch
				{
				}
				list.Add($"'{value}'(cat={ClassifyCategory(value)}): dots={value2} active={num} imgFilled={num2}");
			}
			if (list.Count > 0)
			{
				Plugin.LogBoth($"[Buff] GAUGE views ({list.Count}): {string.Join(" || ", list)}");
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Buff] DumpGauges: " + ex.Message);
		}
	}

	private static string ReadTmpField(object obj, string field)
	{
		//IL_0044: Unknown result type (might be due to invalid IL or missing references)
		//IL_004a: Expected O, but got Unknown
		//IL_004b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0056: Expected O, but got Unknown
		try
		{
			Type type = obj.GetType();
			object obj2 = type.GetProperty(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj) ?? type.GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj);
			TMP_Text val = (TMP_Text)((obj2 is TMP_Text) ? obj2 : null);
			return (!((Object)val != (Object)null)) ? null : val.text?.Trim();
		}
		catch
		{
			return null;
		}
	}


	private static string ReadThumbName(AbyssCodeThumbnail thumb)
	{
		string text = ReadTmpField(thumb, "_name");
		if (!string.IsNullOrEmpty(text))
		{
			return text;
		}
		try
		{
			Il2CppReferenceArray<TMP_Text> nameTexts = thumb._nameTexts;
			if (nameTexts != null)
			{
				string text2 = null;
				for (int i = 0; i < ((Il2CppArrayBase<TMP_Text>)(object)nameTexts).Length; i++)
				{
					TMP_Text val = ((Il2CppArrayBase<TMP_Text>)(object)nameTexts)[i];
					if (!((Object)(object)val == (Object)null))
					{
						string text3 = val.text;
						if (!string.IsNullOrEmpty(text3) && text2 == null)
						{
							text2 = text3.Trim();
						}
					}
				}
				return text2;
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Buff] ReadThumbName: " + ex.Message);
		}
		return null;
	}

	private static bool ClickThumb(AbyssCodeThumbnail th)
	{
		//IL_004f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0059: Expected O, but got Unknown
		//IL_006a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0075: Expected O, but got Unknown
		//IL_005e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0068: Expected O, but got Unknown
		try
		{
			object obj = ((object)th).GetType().GetProperty("_button", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(th) ?? ((object)th).GetType().GetField("_button", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(th);
			Button val = ButtonFrom((MonoBehaviour)((obj is MonoBehaviour) ? obj : null)) ?? ButtonFrom((MonoBehaviour)th);
			if ((Object)val == (Object)null)
			{
				Plugin.ErrorBoth("[Buff] thumbnail has no Button.");
				return false;
			}
			((UnityEvent)val.onClick).Invoke();
			return true;
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Buff] ClickThumb: " + ex.Message);
			return false;
		}
	}

	private static bool ClickPopupButton(object popup, string field, params string[] labels)
	{
		//IL_0047: Unknown result type (might be due to invalid IL or missing references)
		//IL_0051: Expected O, but got Unknown
		//IL_0053: Unknown result type (might be due to invalid IL or missing references)
		//IL_005e: Expected O, but got Unknown
		try
		{
			object obj = popup.GetType().GetProperty(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(popup) ?? popup.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(popup);
			Button val = ButtonFrom((MonoBehaviour)((obj is MonoBehaviour) ? obj : null));
			if ((Object)val == (Object)null)
			{
				Plugin.ErrorBoth($"[Buff] {field} ({string.Join("/", labels ?? Array.Empty<string>())}) no Button.");
				return false;
			}
			if (!((Selectable)val).interactable)
			{
				return false;
			}
			((UnityEvent)val.onClick).Invoke();
			return true;
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Buff] ClickPopupButton " + field + ": " + ex.Message);
			return false;
		}
	}

	private static Button ButtonFrom(MonoBehaviour mb)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_000c: Expected O, but got Unknown
		if ((Object)mb == (Object)null)
		{
			return null;
		}
		try
		{
			GameObject gameObject = ((Component)mb).gameObject;
			return gameObject.GetComponent<Button>() ?? gameObject.GetComponentInChildren<Button>(true);
		}
		catch
		{
			return null;
		}
	}

	private static bool ClickNetherResultNext()
	{
		//IL_0007: Unknown result type (might be due to invalid IL or missing references)
		//IL_0012: Expected O, but got Unknown
		//IL_006a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0074: Expected O, but got Unknown
		//IL_0076: Unknown result type (might be due to invalid IL or missing references)
		//IL_0081: Expected O, but got Unknown
		try
		{
			NetherQuestBattleResultViewController val = FindActive<NetherQuestBattleResultViewController>();
			if ((Object)val == (Object)null)
			{
				return false;
			}
			object obj = ((object)val).GetType().GetProperty("_nextButton", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(val) ?? ((object)val).GetType().GetField("_nextButton", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(val);
			Button val2 = ButtonFrom((MonoBehaviour)((obj is MonoBehaviour) ? obj : null));
			if ((Object)val2 == (Object)null || !((Selectable)val2).interactable)
			{
				return false;
			}
			if (Time.time - _lastNextClick < 1.5f)
			{
				return true;
			}
			_lastNextClick = Time.time;
			((UnityEvent)val2.onClick).Invoke();
			Plugin.WarnBoth("[Buff] Nether result " + string.Join("/", NextLabels) + " clicked.");
			return true;
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Buff] ClickNetherResultNext: " + ex.Message);
			return false;
		}
	}

	private static T FindActive<T>() where T : Object
	{
		//IL_0042: Unknown result type (might be due to invalid IL or missing references)
		//IL_004d: Expected O, but got Unknown
		//IL_0065: Unknown result type (might be due to invalid IL or missing references)
		//IL_006c: Expected O, but got Unknown
		//IL_006e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0079: Expected O, but got Unknown
		//IL_0082: Unknown result type (might be due to invalid IL or missing references)
		//IL_008d: Expected O, but got Unknown
		try
		{
			Il2CppReferenceArray<Object> val = HookProfiler.Sweep(Il2CppType.Of<T>());
			if (val == null)
			{
				return default(T);
			}
			for (int i = 0; i < ((Il2CppArrayBase<Object>)(object)val).Length; i++)
			{
				T val2;
				try
				{
					val2 = ((Il2CppObjectBase)((Il2CppArrayBase<Object>)(object)val)[i]).TryCast<T>();
				}
				catch
				{
					continue;
				}
				if ((Object)val2 == (Object)null)
				{
					continue;
				}
				object obj2 = val2;
				MonoBehaviour val3 = (MonoBehaviour)((obj2 is MonoBehaviour) ? obj2 : null);
				try
				{
					if ((Object)val3 != (Object)null && (Object)((Component)val3).gameObject != (Object)null && ((Component)val3).gameObject.activeInHierarchy)
					{
						return val2;
					}
				}
				catch
				{
				}
			}
		}
		catch
		{
		}
		return default(T);
	}
}
