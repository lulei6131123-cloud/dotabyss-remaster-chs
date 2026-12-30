using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using AbyssSniff.Reroll;
using HarmonyLib;

namespace AbyssSniff.Patches;

public static class ApiSniffPatch
{
	private static Harmony _harmony;

	private static int _dumpCounter;

	private static readonly HashSet<string> _loggedErrors = new HashSet<string>();

	private static readonly string ProbeLogPath = Plugin.DataPath("disaster_probe.log");

	private static readonly object _probeLock = new object();

	private static readonly string DisasterProbeMarker = Plugin.DataPath("DISASTER_PROBE");

	private static readonly string MiasmaGroupMarker = Plugin.DataPath("MIASMA_GROUP");

	private static readonly string FloorTestMarker = Plugin.DataPath("FLOOR_TEST");

	private static readonly string ReplayPayload = Plugin.DataPath("replay_7206.bin");

	private static readonly string ReplayOnMarker = Plugin.DataPath("REPLAY_ON");

	private static readonly string ReplayCaptureMarker = Plugin.DataPath("CAPTURE_REPLAY_INCOMING");

	private static readonly string ReplayIncomingCapture = Plugin.DataPath("replay_incoming_current.bin");

	private static readonly string ReplayLivePartyMarker = Plugin.DataPath("REPLAY_LIVE_PARTY");

	private static readonly string ReplayLiveDefenseMarker = Plugin.DataPath("REPLAY_LIVE_DEFENSE");

	public static volatile bool ReplayEnabled;

	private static readonly string[] _floorKeywords = new string[9] { "floor_parts", "nether_map_floor", "stage_type", "stage_detail", "quest_id", "hidden", "treasure", "floor_index", "floor_level" };

	private static readonly byte[] StageDetailUtf8Bytes = Encoding.UTF8.GetBytes("stage_detail");

	public static void Initialize()
	{
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000f: Expected O, but got Unknown
		_harmony = new Harmony("com.abysssniff.apipatch");
		PatchCryptLayer();
		PatchDisasterProbe();
		ReplayEnabled = File.Exists(ReplayOnMarker) && File.Exists(ReplayPayload);
		Plugin.LogBoth("ApiSniffPatch initialized — 7206 overlay " + (ReplayEnabled ? "ON" : "OFF"));
	}

	private static void PatchCryptLayer()
	{
		Type type = FindType("Absf.Api.ApiCrypt");
		if (type != null)
		{
			TryPatch(type, "DecryptBody", "Pre_DecryptBody", "Post_DecryptBody");
			TryPatch(type, "EncryptBody", "Pre_EncryptBody");
		}
		Type type2 = FindType("Absf.Api.CryptLaravel");
		if (type2 != null)
		{
			TryPatch(type2, "Decrypt", null, "Post_CryptDecrypt");
			TryPatch(type2, "Encrypt", "Pre_CryptEncrypt");
		}
		Type type3 = FindType("UnityEngine.Networking.UnityWebRequest");
		if (type3 != null)
		{
			TryPatch(type3, "get_responseCode", null, "Post_GetResponseCode");
		}
	}

	public static void Post_GetResponseCode(object __instance, long __result)
	{
		try
		{
			if (__result >= 400 && __instance != null)
			{
				AutoPlayer.NotifyServerError();
				Type type = __instance.GetType();
				string text = type.GetProperty("url")?.GetValue(__instance)?.ToString() ?? "?";
				string item = __result + "|" + text;
				if (_loggedErrors.Add(item))
				{
					string value = type.GetProperty("error")?.GetValue(__instance)?.ToString() ?? "";
					Plugin.WarnBoth($"!!! HTTP {__result} on {text}  error=\"{value}\"");
				}
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("Post_GetResponseCode: " + ex.Message);
		}
	}

	public static void Pre_DecryptBody(MethodBase __originalMethod, object[] __args)
	{
		try
		{
			if (__args != null && __args.Length != 0 && __args[0] != null)
			{
				byte[] array = ExtractBytes(__args[0]);
				if (array != null)
				{
					Plugin.LogBoth($">>> DecryptBody IN: {array.Length} bytes");
					DumpBytes("DecryptBody_IN", array);
				}
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("Pre_DecryptBody: " + ex.Message);
		}
	}

	public static void Post_DecryptBody(MethodBase __originalMethod, ref object __result)
	{
		try
		{
			if (__result == null)
			{
				return;
			}
			byte[] array = ExtractBytes(__result);
			if (array == null)
			{
				return;
			}
			Plugin.LogBoth($"<<< DecryptBody OUT (PLAINTEXT): {array.Length} bytes");
			byte[] array2 = MaybeReplayBattle(array);
			if (array2 != null)
			{
				object obj = CreateArrayLike(__result, array2);
				if (obj != null)
				{
					__result = obj;
					DumpBytes("SWAP_INCOMING", array);
					DumpBytes("REPLAYED_RESPONSE", array2);
					Plugin.WarnBoth($"*** BATTLE REPLAY: response replaced with saved dump ({array2.Length} bytes) — client will build the summoned battle. Reroll analysis SKIPPED for this one.");
					return;
				}
				Plugin.WarnBoth("BATTLE REPLAY: failed to build replacement array — response NOT modified.");
			}
			string filename = DumpBytes("PLAINTEXT_RESPONSE", array);
			ScanFloorStructure(array, filename);
			DropAnalyzer.CheckResponse(array);
			if (NetherRoute.LooksLikeNetherMap(array))
			{
				NetherRoute.OnResponse(array);
				if (array.AsSpan().IndexOf(StageDetailUtf8Bytes) < 0)
				{
					AutoPlayer.ClearNetherStartBattleInFlight();
				}
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("Post_DecryptBody: " + ex.Message);
		}
	}

	public static void Pre_EncryptBody(MethodBase __originalMethod, object[] __args)
	{
		try
		{
			if (__args == null || __args.Length == 0 || __args[0] == null)
			{
				return;
			}
			byte[] array = ExtractBytes(__args[0]);
			if (array == null)
			{
				return;
			}
			Plugin.LogBoth($">>> EncryptBody IN (PLAINTEXT REQUEST): {array.Length} bytes");
			string value = DumpBytes("PLAINTEXT_REQUEST", array);
			string text = TagRequest(array);
			if (text != null)
			{
				Plugin.WarnBoth($"### REQUEST [{text}] → {value}.bin");
			}
			if (text == "clear-battle")
			{
				ExplorationMissionBadgeFixPatch.NotifyBattleClearRequest();
			}
			ManaGemUnequipPatch.ObserveOutgoingRequest(array);
			NoteNetherStartBattle(array);
			byte[] array2 = MaybeRewriteFloor(array);
			if (array2 != null)
			{
				object obj = CreateArrayLike(__args[0], array2);
				if (obj != null)
				{
					__args[0] = obj;
					DumpBytes("PLAINTEXT_REQUEST_REWRITTEN", array2);
				}
				else
				{
					Plugin.WarnBoth("FLOOR TEST: failed to build replacement array — request NOT modified");
				}
			}
			byte[] array3 = MaybeForgeExplorationClear(array);
			if (array3 != null)
			{
				object obj2 = CreateArrayLike(__args[0], array3);
				if (obj2 != null)
				{
					__args[0] = obj2;
					DumpBytes("CLEAR_FORGED", array3);
				}
				else
				{
					Plugin.WarnBoth("CLEAR FORGE: failed to build replacement array — request NOT modified");
				}
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("Pre_EncryptBody: " + ex.Message);
		}
	}

	public static void Post_CryptDecrypt(MethodBase __originalMethod, object __result)
	{
		try
		{
			if (__result != null)
			{
				string s = __result.ToString();
				Plugin.LogBoth("<<< CryptLaravel.Decrypt => \"" + Truncate(s, 80) + "\"");
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("Post_CryptDecrypt: " + ex.Message);
		}
	}

	public static void Pre_CryptEncrypt(MethodBase __originalMethod, object[] __args)
	{
		try
		{
			if (__args != null && __args.Length != 0 && __args[0] != null)
			{
				string s = __args[0].ToString();
				Plugin.LogBoth(">>> CryptLaravel.Encrypt(\"" + Truncate(s, 80) + "\")");
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("Pre_CryptEncrypt: " + ex.Message);
		}
	}

	private static byte[] ExtractBytes(object obj)
	{
		if (obj == null)
		{
			return null;
		}
		if (obj is byte[] result)
		{
			return result;
		}
		Type type = obj.GetType();
		if (!type.Name.Contains("Il2CppStructArray"))
		{
			return null;
		}
		try
		{
			PropertyInfo property = type.GetProperty("Length");
			if (property == null)
			{
				return null;
			}
			int num = (int)property.GetValue(obj);
			if (num <= 0 || num > 10000000)
			{
				return null;
			}
			byte[] array = new byte[num];
			MethodInfo method = type.GetMethod("get_Item");
			if (method == null)
			{
				return null;
			}
			for (int i = 0; i < num; i++)
			{
				array[i] = (byte)method.Invoke(obj, new object[1] { i });
			}
			return array;
		}
		catch
		{
			return null;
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
		Plugin.WarnBoth("Type not found: " + fullName);
		return null;
	}

	private static void TryPatch(Type type, string method, string pre = null, string post = null)
	{
		//IL_007a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0093: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			List<MethodInfo> list = (from m in AccessTools.GetDeclaredMethods(type)
				where m.Name == method
				select m).ToList();
			if (list.Count == 0)
			{
				Plugin.WarnBoth("Method not found: " + type.Name + "." + method);
				return;
			}
			foreach (MethodInfo item in list)
			{
				HarmonyMethod val = ((pre != null) ? new HarmonyMethod(typeof(ApiSniffPatch), pre, (Type[])null) : ((HarmonyMethod)null));
				HarmonyMethod val2 = ((post != null) ? new HarmonyMethod(typeof(ApiSniffPatch), post, (Type[])null) : ((HarmonyMethod)null));
				_harmony.Patch((MethodBase)item, val, val2, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
				Plugin.LogBoth("Patched: " + type.Name + "." + method);
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth($"Patch failed {type.Name}.{method}: {ex.Message}");
		}
	}

	private static void ProbeLog(string label)
	{
		if (Plugin.FileLogEnabled)
		{
			try
			{
				lock (_probeLock)
				{
					File.AppendAllText(ProbeLogPath, $"[{DateTime.Now:HH:mm:ss.fff}] {label}{Environment.NewLine}");
				}
			}
			catch
			{
			}
		}
		try
		{
			Plugin.Log.LogWarning((object)("[DisasterProbe] " + label));
		}
		catch
		{
		}
	}

	private static void PatchDisasterProbe()
	{
		bool num = File.Exists(DisasterProbeMarker);
		if (!num)
		{
			ProbeLog("DisasterService/SequenceManager/DebugStageCheck 探針未安裝（控制檔 " + DisasterProbeMarker + " 不存在） — 2026-08-05 更新後閃退堆疊指名 StartBattleAsync detour，預設關閉；瘴気 group hook 不受影響。");
		}
		if (num)
		{
			Type type = FindType("Project.Ingame.Disaster.DisasterService");
			if (type != null)
			{
				TryPatch(type, "CreateParam", null, "Probe_CreateParam");
				TryPatch(type, "SetParam", null, "Probe_SetParam");
				TryPatch(type, "StartBattleAsync", null, "Probe_StartBattle");
				TryPatch(type, "StartDebugBattleAsync", null, "Probe_StartDebugBattle");
				TryPatch(type, "NotifyBattleFinish", null, "Probe_BattleFinish");
			}
			Type type2 = FindType("Project.Ingame.Disaster.DisasterService+Factory");
			if (type2 != null)
			{
				TryPatch(type2, "CreateFromBattleSessionStatus", null, "Probe_FactoryFromSession");
			}
			Type type3 = FindType("Project.Ingame.Disaster.DisasterSequenceManager");
			if (type3 != null)
			{
				TryPatch(type3, "ChangeSequenceTo", null, "Probe_ChangeSequence");
				TryPatch(type3, "Retire", null, "Probe_SeqRetire");
			}
			Type type4 = FindType("Project.Ingame.Disaster.DebugStageCheckService");
			if (type4 != null)
			{
				TryPatch(type4, "Awake", null, "Probe_DebugAwake");
				TryPatch(type4, "StartQuestAsync", null, "Probe_DebugStartQuest");
			}
		}
		Type type5 = FindType("Project.Master.MasterDataStoreStageEffectExtensions");
		ProbeLog("FindType(MasterDataStoreStageEffectExtensions) => " + ((type5 == null) ? "NULL" : type5.FullName));
		if (type5 != null)
		{
			int value = AccessTools.GetDeclaredMethods(type5).Count((MethodInfo m) => m.Name == "CreateStageEffectModels");
			ProbeLog($"  CreateStageEffectModels declared-method count = {value}");
			TryPatch(type5, "CreateStageEffectModels", null, "Post_CreateStageEffectModels");
		}
		ProbeLog("=== PatchDisasterProbe installed (play one normal 災厄 battle to capture the pipeline) ===");
	}

	public static void Post_CreateStageEffectModels(MethodBase __originalMethod, object[] __args, ref object __result)
	{
		try
		{
			if (__args == null)
			{
				return;
			}
			int num = -1;
			for (int i = 0; i < __args.Length; i++)
			{
				if (__args[i] is long)
				{
					num = i;
					break;
				}
			}
			if (num < 0)
			{
				return;
			}
			long num2 = (long)__args[num];
			ProbeLog($"CreateStageEffectModels(post) groupNo={num2} (replay={ReplayEnabled}, result={((__result == null) ? "null" : "ok")})");
			if (!ReplayEnabled || !File.Exists(MiasmaGroupMarker))
			{
				return;
			}
			long num3;
			try
			{
				num3 = long.Parse(File.ReadAllText(MiasmaGroupMarker).Trim());
			}
			catch (Exception ex)
			{
				ProbeLog("MIASMA_GROUP unreadable (" + ex.Message + ") — no override");
				return;
			}
			if (num3 > 0 && num3 != num2)
			{
				object[] array = (object[])__args.Clone();
				array[num] = num3;
				object obj = __originalMethod.Invoke(null, array);
				if (obj != null)
				{
					__result = obj;
					ProbeLog($"*** MIASMA OVERRIDE: rebuilt stage-effect models, group {num2} -> {num3} (瘴気 forced via genuine code path).");
				}
				else
				{
					ProbeLog($"MIASMA OVERRIDE: rebuild for group {num3} returned null — left original ({num2}).");
				}
			}
		}
		catch (Exception ex2)
		{
			Plugin.ErrorBoth("Post_CreateStageEffectModels: " + ex2.Message);
		}
	}

	public static void Probe_CreateParam()
	{
		ProbeLog("DisasterService.CreateParam(IDisasterQuestModel) — param built from a quest MODEL");
	}

	public static void Probe_SetParam()
	{
		ProbeLog("DisasterService.SetParam(TopParam)");
	}

	public static void Probe_StartBattle()
	{
		ProbeLog("DisasterService.StartBattleAsync(IDisasterQuestAPIService) — NORMAL online entry");
	}

	public static void Probe_StartDebugBattle()
	{
		ProbeLog("DisasterService.StartDebugBattleAsync(DebugStageCheckService) — DEBUG/offline entry");
	}

	public static void Probe_BattleFinish()
	{
		ProbeLog("DisasterService.NotifyBattleFinish()");
	}

	public static void Probe_FactoryFromSession()
	{
		ProbeLog("DisasterService+Factory.CreateFromBattleSessionStatus(BattleSessionStatusResponseEntity) — param built from a RESPONSE entity");
	}

	public static void Probe_ChangeSequence()
	{
		ProbeLog("DisasterSequenceManager.ChangeSequenceTo(...) — FSM advanced (Initialize/Intro/Battle/Result)");
	}

	public static void Probe_SeqRetire()
	{
		ProbeLog("DisasterSequenceManager.Retire()");
	}

	public static void Probe_DebugAwake()
	{
		ProbeLog("DebugStageCheckService.Awake() — the offline debug launcher EXISTS in this build");
	}

	public static void Probe_DebugStartQuest()
	{
		ProbeLog("DebugStageCheckService.StartQuestAsync() — debug stage-check produced a BattleSessionStatus");
	}

	public static void ToggleReplay()
	{
		try
		{
			ReplayEnabled = !ReplayEnabled;
			if (ReplayEnabled)
			{
				File.WriteAllText(ReplayOnMarker, "on");
			}
			else if (File.Exists(ReplayOnMarker))
			{
				File.Delete(ReplayOnMarker);
			}
			Plugin.WarnBoth("BATTLE REPLAY: 7206 overlay " + (ReplayEnabled ? "ON — next 迎撃戦/災厄 becomes 7206" : "OFF — normal battles") + " (F9).");
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("ToggleReplay: " + ex.Message);
		}
	}

	private static byte[] MaybeReplayBattle(byte[] incoming)
	{
		if (incoming == null)
		{
			return null;
		}
		string @string;
		try
		{
			@string = Encoding.Latin1.GetString(incoming);
		}
		catch
		{
			return null;
		}
		if (!@string.Contains("stage_detail") || !@string.Contains("defensive_object") || @string.Contains("floor_parts"))
		{
			return null;
		}
		CaptureCurrentDisasterResponse(incoming);
		if (!ReplayEnabled)
		{
			return null;
		}
		if (!File.Exists(ReplayPayload))
		{
			Plugin.WarnBoth("BATTLE REPLAY: payload not found: " + ReplayPayload + " — skipping.");
			return null;
		}
		byte[] array;
		try
		{
			array = File.ReadAllBytes(ReplayPayload);
		}
		catch (Exception ex)
		{
			Plugin.WarnBoth("BATTLE REPLAY: payload unreadable (" + ex.Message + ") — skipping.");
			return null;
		}
		if (File.Exists(ReplayLiveDefenseMarker))
		{
			byte[] array2 = MergeDefensiveUnits(array, incoming);
			if (array2 != null)
			{
				array = array2;
				Plugin.WarnBoth("BATTLE REPLAY: defensive_units replaced with the incoming 迎撃戦's config (deploy-your-own).");
			}
			else
			{
				Plugin.WarnBoth("BATTLE REPLAY: defensive splice failed — keeping 7206's frozen units.");
			}
		}
		if (File.Exists(ReplayLivePartyMarker))
		{
			byte[] array3 = MergePartyDetail(array, incoming);
			if (array3 != null)
			{
				array = array3;
				Plugin.WarnBoth("BATTLE REPLAY: LIVE party spliced (REPLAY_LIVE_PARTY on; 出擊角色 = current 編成).");
			}
			else
			{
				Plugin.WarnBoth("BATTLE REPLAY: LIVE-party splice failed — falling back to the payload's frozen party.");
			}
		}
		else
		{
			Plugin.WarnBoth("BATTLE REPLAY: using the payload's FROZEN party (create " + ReplayLivePartyMarker + " to splice your live 編成).");
		}
		Plugin.WarnBoth($"BATTLE REPLAY: 迎撃戦/災厄 start-battle → summoning 7206 (incoming {incoming.Length}B → {array.Length}B).");
		return array;
	}

	private static void CaptureCurrentDisasterResponse(byte[] incoming)
	{
		if (!Plugin.FileLogEnabled || !File.Exists(ReplayCaptureMarker))
		{
			return;
		}
		try
		{
			if (File.Exists(ReplayIncomingCapture))
			{
				Plugin.WarnBoth("BATTLE REPLAY CAPTURE: output already exists: " + ReplayIncomingCapture + " — marker retained, nothing overwritten.");
				return;
			}
			File.WriteAllBytes(ReplayIncomingCapture, incoming);
			File.Delete(ReplayCaptureMarker);
			Plugin.WarnBoth($"*** BATTLE REPLAY CAPTURED: current disaster response ({incoming.Length} bytes) -> {ReplayIncomingCapture}; marker consumed.");
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("BATTLE REPLAY CAPTURE failed (" + ex.Message + ") — marker retained for retry.");
		}
	}

	private static int FindMsgKey(byte[] data, string key)
	{
		byte[] bytes = Encoding.ASCII.GetBytes(key);
		byte b = (byte)(0xA0u | (uint)bytes.Length);
		for (int i = 0; i + 1 + bytes.Length <= data.Length; i++)
		{
			if (data[i] != b)
			{
				continue;
			}
			bool flag = true;
			for (int j = 0; j < bytes.Length; j++)
			{
				if (data[i + 1 + j] != bytes[j])
				{
					flag = false;
					break;
				}
			}
			if (flag)
			{
				return i + 1 + bytes.Length;
			}
		}
		return -1;
	}

	private static bool ReadMsgStr(byte[] data, int pos, out int dataStart, out int len, out int valEnd)
	{
		dataStart = (len = (valEnd = -1));
		if (pos < 0 || pos >= data.Length)
		{
			return false;
		}
		byte b = data[pos];
		int num = pos + 1;
		if (b >= 160 && b <= 191)
		{
			len = b & 0x1F;
		}
		else
		{
			switch (b)
			{
			case 217:
				if (num >= data.Length)
				{
					return false;
				}
				len = data[num];
				num++;
				break;
			case 218:
				if (num + 1 >= data.Length)
				{
					return false;
				}
				len = (data[num] << 8) | data[num + 1];
				num += 2;
				break;
			case 219:
				if (num + 3 >= data.Length)
				{
					return false;
				}
				len = (data[num] << 24) | (data[num + 1] << 16) | (data[num + 2] << 8) | data[num + 3];
				num += 4;
				break;
			default:
				return false;
			}
		}
		dataStart = num;
		valEnd = num + len;
		if (len < 0 || valEnd > data.Length)
		{
			return false;
		}
		return true;
	}

	private static byte[] BuildMsgStrHeader(int len)
	{
		if (len > 31)
		{
			if (len > 255)
			{
				if (len > 65535)
				{
					return new byte[5]
					{
						219,
						(byte)(len >> 24),
						(byte)(len >> 16),
						(byte)(len >> 8),
						(byte)len
					};
				}
				return new byte[3]
				{
					218,
					(byte)(len >> 8),
					(byte)len
				};
			}
			return new byte[2]
			{
				217,
				(byte)len
			};
		}
		return new byte[1] { (byte)(0xA0u | (uint)len) };
	}

	private static byte[] MergePartyDetail(byte[] payload, byte[] incoming)
	{
		try
		{
			int num = FindMsgKey(incoming, "party_detail");
			if (num < 0)
			{
				return null;
			}
			if (!ReadMsgStr(incoming, num, out var dataStart, out var len, out var valEnd))
			{
				return null;
			}
			int num2 = FindMsgKey(payload, "party_detail");
			if (num2 < 0)
			{
				return null;
			}
			if (!ReadMsgStr(payload, num2, out valEnd, out var _, out var valEnd2))
			{
				return null;
			}
			byte[] array = BuildMsgStrHeader(len);
			int num3 = num2 + array.Length + len + (payload.Length - valEnd2);
			int num4 = (16 - num3 % 16) % 16;
			byte[] array2 = new byte[num3 + num4];
			int num5 = 0;
			Array.Copy(payload, 0, array2, num5, num2);
			num5 += num2;
			Array.Copy(array, 0, array2, num5, array.Length);
			num5 += array.Length;
			Array.Copy(incoming, dataStart, array2, num5, len);
			num5 += len;
			Array.Copy(payload, valEnd2, array2, num5, payload.Length - valEnd2);
			return array2;
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("MergePartyDetail: " + ex.Message);
			return null;
		}
	}

	private static byte[] MergeDefensiveUnits(byte[] payload, byte[] incoming)
	{
		try
		{
			int num = FindMsgKey(incoming, "stage_detail");
			if (num < 0)
			{
				return null;
			}
			if (!ReadMsgStr(incoming, num, out var dataStart, out var len, out var _))
			{
				return null;
			}
			string @string = Encoding.UTF8.GetString(incoming, dataStart, len);
			if (!FindJsonArray(@string, "defensive_units", out var start, out var end))
			{
				return null;
			}
			string text = @string.Substring(start, end - start);
			int num2 = FindMsgKey(payload, "stage_detail");
			if (num2 < 0)
			{
				return null;
			}
			if (!ReadMsgStr(payload, num2, out var dataStart2, out var len2, out var valEnd2))
			{
				return null;
			}
			string string2 = Encoding.UTF8.GetString(payload, dataStart2, len2);
			if (!FindJsonArray(string2, "defensive_units", out var start2, out var end2))
			{
				return null;
			}
			string s = string2.Substring(0, start2) + text + string2.Substring(end2);
			byte[] bytes = Encoding.UTF8.GetBytes(s);
			byte[] array = BuildMsgStrHeader(bytes.Length);
			int num3 = num2 + array.Length + bytes.Length + (payload.Length - valEnd2);
			int num4 = (16 - num3 % 16) % 16;
			byte[] array2 = new byte[num3 + num4];
			int num5 = 0;
			Array.Copy(payload, 0, array2, num5, num2);
			num5 += num2;
			Array.Copy(array, 0, array2, num5, array.Length);
			num5 += array.Length;
			Array.Copy(bytes, 0, array2, num5, bytes.Length);
			num5 += bytes.Length;
			Array.Copy(payload, valEnd2, array2, num5, payload.Length - valEnd2);
			return array2;
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("MergeDefensiveUnits: " + ex.Message);
			return null;
		}
	}

	private static bool FindJsonArray(string json, string key, out int start, out int end)
	{
		start = (end = -1);
		string text = "\"" + key + "\"";
		int num = json.IndexOf(text, StringComparison.Ordinal);
		if (num < 0)
		{
			return false;
		}
		int i;
		for (i = num + text.Length; i < json.Length && (json[i] == ' ' || json[i] == '\t' || json[i] == '\r' || json[i] == '\n' || json[i] == ':'); i++)
		{
		}
		if (i >= json.Length || json[i] != '[')
		{
			return false;
		}
		start = i;
		int num2 = 0;
		bool flag = false;
		bool flag2 = false;
		for (; i < json.Length; i++)
		{
			char c = json[i];
			if (flag)
			{
				if (flag2)
				{
					flag2 = false;
					continue;
				}
				switch (c)
				{
				case '\\':
					flag2 = true;
					break;
				case '"':
					flag = false;
					break;
				}
				continue;
			}
			switch (c)
			{
			case '"':
				flag = true;
				break;
			case '[':
				num2++;
				break;
			case ']':
				num2--;
				if (num2 == 0)
				{
					end = i + 1;
					return true;
				}
				break;
			}
		}
		start = -1;
		return false;
	}

	private static byte[] MaybeRewriteFloor(byte[] bytes)
	{
		string @string;
		try
		{
			@string = Encoding.UTF8.GetString(bytes);
		}
		catch
		{
			return null;
		}
		if (!@string.Contains("\"floor_level\"") || !@string.Contains("\"floor_index\"") || @string.Contains("\"character_hps\"") || @string.Contains("\"m_nether_code_id\""))
		{
			return null;
		}
		if (!File.Exists(FloorTestMarker))
		{
			return null;
		}
		int value;
		try
		{
			value = int.Parse(File.ReadAllText(FloorTestMarker).Trim());
		}
		catch (Exception ex)
		{
			Plugin.WarnBoth("FLOOR TEST: marker unreadable (" + ex.Message + ") — skipping");
			return null;
		}
		string text = Regex.Replace(@string, "\"floor_level\"\\s*:\\s*-?\\d+", "\"floor_level\":" + value);
		Plugin.WarnBoth($"*** FLOOR OVERRIDE: floor_level -> {value}\n    OLD: {@string}\n    NEW: {text}");
		return Encoding.UTF8.GetBytes(text);
	}

	private static byte[] MaybeForgeExplorationClear(byte[] bytes)
	{
		if (!DropAnalyzer.ForgePendingClear)
		{
			return null;
		}
		string @string;
		try
		{
			@string = Encoding.UTF8.GetString(bytes);
		}
		catch
		{
			return null;
		}
		if (!@string.Contains("\"stage_results\"") || !@string.Contains("\"drop_items\""))
		{
			return null;
		}
		if (@string.Contains("\"m_nether_id\""))
		{
			return null;
		}
		if (!DropAnalyzer.TryConsumeValidForge(out var text, out var text2))
		{
			return null;
		}
		string input = Regex.Replace(@string, "\"drop_items\"\\s*:\\s*\\[[^\\]]*\\]", "\"drop_items\":[" + text + "]");
		input = Regex.Replace(input, "\"destroyed_enemies\"\\s*:\\s*\\[[^\\]]*\\]", "\"destroyed_enemies\":[" + text2 + "]");
		Plugin.WarnBoth("*** CLEAR FORGE: full-win result substituted into exploration clear.\n    OLD: " + Truncate(@string, 240) + "\n    NEW: " + Truncate(input, 240));
		return Encoding.UTF8.GetBytes(input);
	}

	private static object CreateArrayLike(object original, byte[] data)
	{
		try
		{
			Type type = original.GetType();
			ConstructorInfo constructor = type.GetConstructor(new Type[1] { typeof(byte[]) });
			if (constructor != null)
			{
				return constructor.Invoke(new object[1] { data });
			}
			ConstructorInfo constructor2 = type.GetConstructor(new Type[1] { typeof(long) });
			object obj = ((constructor2 != null) ? constructor2.Invoke(new object[1] { (long)data.Length }) : Activator.CreateInstance(type, (long)data.Length));
			MethodInfo method = type.GetMethod("set_Item");
			if (method == null)
			{
				return null;
			}
			for (int i = 0; i < data.Length; i++)
			{
				method.Invoke(obj, new object[2]
				{
					i,
					data[i]
				});
			}
			return obj;
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("CreateArrayLike: " + ex.Message);
			return null;
		}
	}

	private static string Truncate(string s, int max)
	{
		string text;
		if (s == null || s.Length <= max)
		{
			text = s;
			if (text == null)
			{
				return "";
			}
		}
		else
		{
			text = s.Substring(0, max) + "...";
		}
		return text;
	}

	private static string DumpBytes(string label, byte[] data)
	{
		if (!Plugin.FileLogEnabled)
		{
			return null;
		}
		try
		{
			int value = _dumpCounter++;
			string value2 = DateTime.Now.ToString("HHmmss_fff");
			string text = $"{value2}_{value:D4}_{label}";
			File.WriteAllBytes(Path.Combine(Plugin.LogDir, text + ".bin"), data);
			if (data.Length <= 65536)
			{
				StringBuilder stringBuilder = new StringBuilder();
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder3 = stringBuilder2;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(14, 3, stringBuilder2);
				handler.AppendLiteral("# ");
				handler.AppendFormatted(label);
				handler.AppendLiteral(" | ");
				handler.AppendFormatted(data.Length);
				handler.AppendLiteral(" bytes | ");
				handler.AppendFormatted(DateTime.Now, "yyyy-MM-dd HH:mm:ss.fff");
				stringBuilder3.AppendLine(ref handler);
				stringBuilder.AppendLine();
				for (int i = 0; i < data.Length; i += 16)
				{
					stringBuilder2 = stringBuilder;
					StringBuilder stringBuilder4 = stringBuilder2;
					handler = new StringBuilder.AppendInterpolatedStringHandler(2, 1, stringBuilder2);
					handler.AppendFormatted(i, "X8");
					handler.AppendLiteral("  ");
					stringBuilder4.Append(ref handler);
					StringBuilder stringBuilder5 = new StringBuilder();
					for (int j = 0; j < 16; j++)
					{
						if (i + j < data.Length)
						{
							stringBuilder2 = stringBuilder;
							StringBuilder stringBuilder6 = stringBuilder2;
							handler = new StringBuilder.AppendInterpolatedStringHandler(1, 1, stringBuilder2);
							handler.AppendFormatted(data[i + j], "X2");
							handler.AppendLiteral(" ");
							stringBuilder6.Append(ref handler);
							char c = (char)data[i + j];
							stringBuilder5.Append((c >= ' ' && c < '\u007f') ? c : '.');
						}
						else
						{
							stringBuilder.Append("   ");
						}
					}
					stringBuilder2 = stringBuilder;
					StringBuilder stringBuilder7 = stringBuilder2;
					handler = new StringBuilder.AppendInterpolatedStringHandler(1, 1, stringBuilder2);
					handler.AppendLiteral(" ");
					handler.AppendFormatted(stringBuilder5);
					stringBuilder7.AppendLine(ref handler);
				}
				File.WriteAllText(Path.Combine(Plugin.LogDir, text + ".hex"), stringBuilder.ToString());
			}
			Plugin.LogBoth($"Dumped {label}: {data.Length} bytes → {text}");
			return text;
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("DumpBytes: " + ex.Message);
			return null;
		}
	}

	private static void ScanFloorStructure(byte[] data, string filename)
	{
		try
		{
			if (data != null && data.Length != 0 && data.Length <= 500000)
			{
				string s = Encoding.Latin1.GetString(data);
				List<string> list = _floorKeywords.Where((string k) => s.Contains(k)).ToList();
				if (list.Count != 0)
				{
					Plugin.WarnBoth($"### FLOOR-STRUCTURE response ({data.Length}B) → {filename}.bin  | keys: {string.Join(",", list)}");
				}
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("ScanFloorStructure: " + ex.Message);
		}
	}

	private static void NoteNetherStartBattle(byte[] data)
	{
		try
		{
			string @string = Encoding.UTF8.GetString(data);
			if (@string.Contains("\"floor_level\"") && @string.Contains("\"floor_index\"") && !@string.Contains("\"character_hps\"") && !@string.Contains("\"stage_results\""))
			{
				Match match = Regex.Match(@string, "\"floor_level\"\\s*:\\s*(-?\\d+)");
				Match match2 = Regex.Match(@string, "\"floor_index\"\\s*:\\s*(-?\\d+)");
				Match match3 = Regex.Match(@string, "\"m_nether_id\"\\s*:\\s*\"?(-?\\d+)");
				if (match.Success && match2.Success)
				{
					int netherId = 0;
					if (match3.Success && int.TryParse(match3.Groups[1].Value, out var parsedNetherId) && parsedNetherId > 0)
					{
						netherId = parsedNetherId;
					}
					NetherRoute.NoteStartBattle(int.Parse(match.Groups[1].Value), int.Parse(match2.Groups[1].Value), netherId);
					AutoPlayer.NotifyNetherStartBattleSent();
				}
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("NoteNetherStartBattle: " + ex.Message);
		}
	}

	private static string TagRequest(byte[] data)
	{
		try
		{
			string @string = Encoding.UTF8.GetString(data);
			if (!@string.TrimStart().StartsWith("{"))
			{
				return null;
			}
			if (@string.Contains("\"stage_results\""))
			{
				return "clear-battle";
			}
			if (@string.Contains("\"m_nether_code_id\""))
			{
				return "fix-code";
			}
			if (@string.Contains("\"floor_level\"") && @string.Contains("\"floor_index\""))
			{
				return "start-battle";
			}
			if (@string.Contains("\"floor_level\""))
			{
				return "nether-update?";
			}
			return null;
		}
		catch
		{
			return null;
		}
	}
}
