using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using AbyssSniff.Patches;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Project.Ingame;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AbyssSniff.Reroll;

public static class ForceChainAuto
{
	public static float MinMana = 4f;

	public static bool RequireFullChain = true;

	public static int MinChainNum;

	public static float CooldownSec = 3f;

	public static List<string> AllowNames = new List<string> { "情熱のマナクリスタル", "衝撃のマナクリスタル" };

	private const float SelectSettleSec = 0.35f;

	private const float SelectTimeoutSec = 3f;

	private static float _tickTimer;

	private static float _lastFire;

	private static float _selectedAt;

	private static string _pendingName;

	private static float _lastHeartbeat;

	private static float _lastReadWarn;

	private static float _gateSweepAt;

	private static float _lastGateHint;

	public static void Configure(float minMana, bool requireFullChain, int minChainNum, float cooldownSec, List<string> allowNames)
	{
		MinMana = minMana;
		RequireFullChain = requireFullChain;
		MinChainNum = minChainNum;
		if (cooldownSec > 0f)
		{
			CooldownSec = cooldownSec;
		}
		if (allowNames != null)
		{
			List<string> list = new List<string>();
			foreach (string allowName in allowNames)
			{
				if (!string.IsNullOrWhiteSpace(allowName))
				{
					list.Add(allowName.Trim());
				}
			}
			AllowNames = list;
		}
		Plugin.LogBoth($"[Chain] 自動水晶: マナ>{MinMana:0.##}" + ((MinChainNum > 0) ? $" 且 參與人數>={MinChainNum}" : (RequireFullChain ? " 且 參與人數滿" : " 且 參與人數>=1")) + $"，冷卻 {CooldownSec:0.#}s，只放名字含 [{string.Join(", ", AllowNames)}] 的水晶" + ((AllowNames.Count == 0) ? "(空＝全部)" : "") + "。開關＝右上角面板「水晶」列（現在 " + (RerollToggles.ForceChain ? "ON" : "OFF") + "），不受總開關影響。");
	}

	public static bool NameAllowed(string name)
	{
		if (AllowNames == null || AllowNames.Count == 0)
		{
			return true;
		}
		if (string.IsNullOrEmpty(name))
		{
			return false;
		}
		foreach (string allowName in AllowNames)
		{
			if (name.IndexOf(allowName, StringComparison.Ordinal) >= 0)
			{
				return true;
			}
			if (AbyssModTranslationBridge.ManaGemNameMatches(allowName, name))
			{
				return true;
			}
		}
		return false;
	}

	public static void Tick()
	{
		try
		{
			_tickTimer += Time.deltaTime;
			if (!(_tickTimer < 0.25f))
			{
				_tickTimer = 0f;
				if (!RerollToggles.ForceChain)
				{
					HintWhyIdle();
				}
				else if (_pendingName != null)
				{
					HandleConfirm();
				}
				else if (!(Time.time - _lastFire < CooldownSec))
				{
					TrySelect();
				}
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Chain] Tick error: " + ex.Message);
		}
	}

	private static void HintWhyIdle()
	{
		//IL_0035: Unknown result type (might be due to invalid IL or missing references)
		//IL_0040: Expected O, but got Unknown
		if (!(Time.time - _gateSweepAt < 5f))
		{
			_gateSweepAt = Time.time;
			if (!(Time.time - _lastGateHint < 30f) && !((Object)FindActive<ManaGemView>() == (Object)null))
			{
				_lastGateHint = Time.time;
				Plugin.WarnBoth("[Chain] 現在不會自動放水晶：面板「水晶」列是 OFF（這列**不受總開關影響**，總開關關著也能單獨開）。開法＝右上角面板點「水晶」那一列（config force_chain_auto_enabled 只是初值）。");
			}
		}
	}

	private static void HandleConfirm()
	{
		//IL_0084: Unknown result type (might be due to invalid IL or missing references)
		//IL_008f: Expected O, but got Unknown
		if (Time.time - _selectedAt > 3f)
		{
			Plugin.WarnBoth("[Chain] 選了「" + _pendingName + "」但沒等到確認畫面（" + $"{3f:0.#}s）→ 放棄，下一輪重試。");
			_pendingName = null;
			_lastFire = Time.time;
		}
		else if (!(Time.time - _selectedAt < 0.35f))
		{
			ManaGemExecView val = FindActive<ManaGemExecView>();
			if (!((Object)val == (Object)null) && ClickAppButton(ReadMember(val, "_execArea"), "_execArea"))
			{
				Plugin.WarnBoth("[Chain] 施放「" + _pendingName + "」— 確認鍵已按。");
				_pendingName = null;
				_lastFire = Time.time;
			}
		}
	}

	private static void TrySelect()
	{
		//IL_004d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0058: Expected O, but got Unknown
		//IL_0065: Unknown result type (might be due to invalid IL or missing references)
		//IL_0070: Expected O, but got Unknown
		Il2CppReferenceArray<Object> val = HookProfiler.Sweep(Il2CppType.Of<ManaGemView>());
		if (val == null)
		{
			return;
		}
		int num = -1;
		int num2 = -1;
		int num3 = int.MaxValue;
		ManaGemView obj = null;
		string text = null;
		List<string> list = new List<string>();
		for (int i = 0; i < ((Il2CppArrayBase<Object>)(object)val).Length; i++)
		{
			ManaGemView val2;
			try
			{
				val2 = ((Il2CppObjectBase)((Il2CppArrayBase<Object>)(object)val)[i]).TryCast<ManaGemView>();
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
				goto IL_008d;
			}
			catch
			{
			}
			continue;
			IL_008d:
			object obj4 = ReadMember(val2, "_manaGemData");
			if (obj4 != null && !IsTrue(ReadMember(obj4, "IsEmpty")))
			{
				string text2 = ReadMember(obj4, "Name") as string;
				int num4 = ToInt(ReadMember(obj4, "Cost"), -1);
				object obj5 = ReadMember(val2, "_viewModel");
				float num5 = ReadMana(obj5);
				int num6 = ToInt(ReactiveValue(ReadMember(obj5, "RuntimeCurrentChainNum")), -1);
				int num7 = ToInt(ReadMember(obj5, "RuntimeMaxChainNum"), -1);
				if (num7 <= 0)
				{
					num7 = ToInt(ReadMember(obj4, "MaxChainNum"), -1);
				}
				bool flag = IsClickable(ReadMember(val2, "_manaGemButton"));
				bool flag2 = NameAllowed(text2);
				int num8 = ((MinChainNum > 0) ? MinChainNum : ((!RequireFullChain) ? 1 : num7));
				list.Add($"'{text2}' cost{num4} 參與{num6}/{num7} マナ{num5:0.##} 可點{flag}" + (flag2 ? "" : " ← 名稱不在白名單，跳過"));
				if (flag2 && !(num5 < 0f) && num6 >= 0 && num8 > 0 && flag && !(num5 <= MinMana) && !(num5 < (float)num4) && num6 >= num8 && (num6 > num2 || (num6 == num2 && num4 < num3)))
				{
					num2 = num6;
					num3 = num4;
					num = i;
					obj = val2;
					text = text2;
				}
			}
		}
		if (num < 0)
		{
			if (list.Count > 0 && Time.time - _lastHeartbeat > 5f)
			{
				_lastHeartbeat = Time.time;
				Plugin.LogBoth($"[Chain] 等待條件（マナ>{MinMana:0.##}" + ((MinChainNum > 0) ? $" 且 參與>={MinChainNum}" : " 且 參與滿") + "）：" + string.Join(" | ", list));
			}
		}
		else if (ClickAppButton(ReadMember(obj, "_manaGemButton"), "_manaGemButton"))
		{
			_pendingName = text ?? "?";
			_selectedAt = Time.time;
			Plugin.WarnBoth("[Chain] 條件成立 → 選取「" + _pendingName + "」（" + string.Join(" | ", list) + "）。");
		}
	}

	private static float ReadMana(object viewModel)
	{
		object obj = ReadMember(viewModel, "_manaGemEnergy");
		object obj2 = null;
		if (obj != null)
		{
			obj2 = ReadMember(obj, "ManaEnergy") ?? Invoke(obj, "get_ManaEnergy");
		}
		float num = ToFloat(ReactiveValue(obj2), -1f);
		if (num >= 0f)
		{
			return num;
		}
		float num2 = ReadManaFromUi();
		if (num2 < 0f && Time.time - _lastReadWarn > 10f)
		{
			_lastReadWarn = Time.time;
			Plugin.WarnBoth("[Chain] 讀不到マナ（ManaEnergy 與 BottomRightView 都失敗）→ 不動手。" + $"（energy={obj?.GetType().FullName ?? "<null>"}, rp={obj2?.GetType().FullName ?? "<null>"}）");
		}
		return num2;
	}

	private static float ReadManaFromUi()
	{
		//IL_0007: Unknown result type (might be due to invalid IL or missing references)
		//IL_0012: Expected O, but got Unknown
		//IL_0042: Unknown result type (might be due to invalid IL or missing references)
		//IL_0048: Expected O, but got Unknown
		//IL_0049: Unknown result type (might be due to invalid IL or missing references)
		//IL_0054: Expected O, but got Unknown
		try
		{
			BottomRightView val = FindActive<BottomRightView>();
			if ((Object)val == (Object)null)
			{
				return -1f;
			}
			object obj = ReadMember(ReadMember(val, "_manaGemEnergyView"), "_text");
			TMP_Text val2 = (TMP_Text)((obj is TMP_Text) ? obj : null);
			if ((Object)val2 == (Object)null)
			{
				return -1f;
			}
			string text = val2.text;
			if (string.IsNullOrEmpty(text))
			{
				return -1f;
			}
			StringBuilder stringBuilder = new StringBuilder();
			string text2 = text;
			foreach (char c in text2)
			{
				if (c < '0' || c > '9')
				{
					switch (c)
					{
					case '.':
						break;
					case '０':
					case '１':
					case '２':
					case '３':
					case '４':
					case '５':
					case '６':
					case '７':
					case '８':
					case '９':
						stringBuilder.Append((char)(c - 65296 + 48));
						continue;
					default:
						continue;
					}
				}
				stringBuilder.Append(c);
			}
			if (stringBuilder.Length == 0)
			{
				return -1f;
			}
			if (float.TryParse(stringBuilder.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
			{
				return result;
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Chain] ReadManaFromUi: " + ex.Message);
		}
		return -1f;
	}

	private static object ReactiveValue(object reactive)
	{
		if (reactive == null)
		{
			return null;
		}
		try
		{
			Type type = reactive.GetType();
			PropertyInfo property = type.GetProperty("Value", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (property != null)
			{
				return property.GetValue(reactive);
			}
			MethodInfo method = type.GetMethod("get_Value", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (method != null)
			{
				return method.Invoke(reactive, null);
			}
			Type[] interfaces = type.GetInterfaces();
			for (int i = 0; i < interfaces.Length; i++)
			{
				PropertyInfo property2 = interfaces[i].GetProperty("Value", BindingFlags.Instance | BindingFlags.Public);
				if (property2 != null)
				{
					return property2.GetValue(reactive);
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static bool IsClickable(object appButton)
	{
		//IL_0008: Unknown result type (might be due to invalid IL or missing references)
		//IL_0013: Expected O, but got Unknown
		//IL_0020: Unknown result type (might be due to invalid IL or missing references)
		//IL_002b: Expected O, but got Unknown
		Button val = ButtonOf(appButton);
		if ((Object)val == (Object)null)
		{
			return false;
		}
		try
		{
			GameObject gameObject = ((Component)val).gameObject;
			return (Object)gameObject != (Object)null && gameObject.activeInHierarchy && ((Behaviour)val).isActiveAndEnabled && ((Selectable)val).interactable;
		}
		catch
		{
			return false;
		}
	}

	private static bool ClickAppButton(object appButton, string what)
	{
		//IL_0008: Unknown result type (might be due to invalid IL or missing references)
		//IL_0013: Expected O, but got Unknown
		Button val = ButtonOf(appButton);
		if ((Object)val == (Object)null)
		{
			Plugin.ErrorBoth("[Chain] " + what + " 不是 Button（拿不到 onClick）。");
			return false;
		}
		if (!IsClickable(appButton))
		{
			return false;
		}
		try
		{
			((UnityEvent)val.onClick).Invoke();
			return true;
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Chain] 點 " + what + " 失敗：" + ex.Message);
			return false;
		}
	}

	private static Button ButtonOf(object appButton)
	{
		//IL_0024: Unknown result type (might be due to invalid IL or missing references)
		//IL_002f: Expected O, but got Unknown
		//IL_0041: Unknown result type (might be due to invalid IL or missing references)
		//IL_004c: Expected O, but got Unknown
		if (appButton == null)
		{
			return null;
		}
		Button val = (Button)((appButton is Button) ? appButton : null);
		if (val != null)
		{
			return val;
		}
		try
		{
			Il2CppObjectBase val2 = (Il2CppObjectBase)((appButton is Il2CppObjectBase) ? appButton : null);
			if (val2 != null)
			{
				Button val3 = val2.TryCast<Button>();
				if ((Object)val3 != (Object)null)
				{
					return val3;
				}
			}
			MonoBehaviour val4 = (MonoBehaviour)((appButton is MonoBehaviour) ? appButton : null);
			if (val4 != null && (Object)val4 != (Object)null)
			{
				GameObject gameObject = ((Component)val4).gameObject;
				return gameObject.GetComponent<Button>() ?? gameObject.GetComponentInChildren<Button>(true);
			}
		}
		catch
		{
		}
		return null;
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

	private static object Invoke(object obj, string method)
	{
		if (obj == null)
		{
			return null;
		}
		try
		{
			return obj.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null)?.Invoke(obj, null);
		}
		catch
		{
			return null;
		}
	}

	private static bool IsTrue(object v)
	{
		bool flag = default(bool);
		int num;
		if (v is bool)
		{
			flag = (bool)v;
			num = 1;
		}
		else
		{
			num = 0;
		}
		return (byte)((uint)num & (flag ? 1u : 0u)) != 0;
	}

	private static int ToInt(object v, int fallback)
	{
		if (!(v is int result))
		{
			if (!(v is long num))
			{
				if (!(v is float num2))
				{
					if (v is double num3)
					{
						return (int)num3;
					}
					return fallback;
				}
				return (int)num2;
			}
			return (int)num;
		}
		return result;
	}

	private static float ToFloat(object v, float fallback)
	{
		if (!(v is float result))
		{
			if (!(v is double num))
			{
				if (!(v is int num2))
				{
					if (v is long num3)
					{
						return num3;
					}
					return fallback;
				}
				return num2;
			}
			return (float)num;
		}
		return result;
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
