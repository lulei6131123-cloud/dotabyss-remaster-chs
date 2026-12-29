using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using BepInEx;

namespace AbyssSniff.Reroll;

public static class AbyssModTranslationBridge
{
	private static Dictionary<string, string> _netherCodeZh = new Dictionary<string, string>();

	private static Dictionary<string, string> _manaGemJaToZh = new Dictionary<string, string>();

	private static Dictionary<string, string> _manaGemZhToJa = new Dictionary<string, string>();

	private static Dictionary<string, string> _manaGemBaseJaToZh = new Dictionary<string, string>();

	private static Dictionary<string, string> _manaGemBaseZhToJa = new Dictionary<string, string>();

	private static Dictionary<string, string> _uiJaToZh = new Dictionary<string, string>();

	private static Dictionary<string, string> _uiZhToJa = new Dictionary<string, string>();

	public static bool Loaded { get; private set; }

	static AbyssModTranslationBridge()
	{
		ResetBuiltIns();
	}

	public static bool LoadDefault()
	{
		try
		{
			return LoadFromTranslationsRoot(Path.Combine(Paths.PluginPath, "AbyssMod", "cache", "translations"));
		}
		catch
		{
			Loaded = false;
			return false;
		}
	}

	public static bool LoadFromTranslationsRoot(string translationsDir)
	{
		try
		{
			ResetBuiltIns();
			Loaded = false;
			if (string.IsNullOrWhiteSpace(translationsDir) || !Directory.Exists(translationsDir))
			{
				RegisterNetherAliases();
				return false;
			}
			MergeNormalized(_netherCodeZh, LoadStringMap(Path.Combine(translationsDir, "m_nether_codes", "zh_Hans.json"), normalizeKeys: true));
			MergeNormalized(_netherCodeZh, LoadStringMap(Path.Combine(translationsDir, "add-on", "abyss_code", "zh_Hans.json"), normalizeKeys: true));
			LoadManaGems(Path.Combine(translationsDir, "m_mana_gems", "zh_Hans.json"));
			Dictionary<string, string> ui = LoadStringMap(Path.Combine(translationsDir, "ui_texts", "zh_Hans.json"), normalizeKeys: false);
			Dictionary<string, string> addonSystem = LoadStringMap(Path.Combine(translationsDir, "add-on", "system", "zh_Hans.json"), normalizeKeys: false);
			Dictionary<string, string> addonUiMisc = LoadStringMap(Path.Combine(translationsDir, "add-on", "ui_misc", "zh_Hans.json"), normalizeKeys: false);
			MergeRaw(_uiJaToZh, ui);
			MergeRaw(_uiJaToZh, addonSystem);
			MergeRaw(_uiJaToZh, addonUiMisc);
			BuildReverseKeywords();
			RegisterNetherAliases();
			Loaded = true;
			return true;
		}
		catch
		{
			ResetBuiltIns();
			RegisterNetherAliases();
			Loaded = false;
			return false;
		}
	}

	private static void ResetBuiltIns()
	{
		_netherCodeZh = new Dictionary<string, string>(StringComparer.Ordinal)
		{
			[NormalizeNameKey("アンタッチャブル・真")] = "不可侵犯・真",
			[NormalizeNameKey("セーフリース")] = "安全释放",
			[NormalizeNameKey("セーフリース・改")] = "安全释放・改",
			[NormalizeNameKey("セーフリース・真")] = "安全释放・真",
			[NormalizeNameKey("アクセルコロン・真")] = "极速裂隙・真",
			[NormalizeNameKey("アビス・アブソーブ・真")] = "深渊汲取・真"
		};
		_manaGemJaToZh = new Dictionary<string, string>(StringComparer.Ordinal);
		_manaGemZhToJa = new Dictionary<string, string>(StringComparer.Ordinal);
		_manaGemBaseJaToZh = new Dictionary<string, string>(StringComparer.Ordinal)
		{
			[CanonicalManaName("情熱のマナクリスタル")] = "热情能量水晶",
			[CanonicalManaName("衝撃のマナクリスタル")] = "冲击能量水晶",
			[CanonicalManaName("マナクリスタル")] = "能量水晶"
		};
		_manaGemBaseZhToJa = new Dictionary<string, string>(StringComparer.Ordinal)
		{
			["热情能量水晶"] = "情熱のマナクリスタル",
			["冲击能量水晶"] = "衝撃のマナクリスタル",
			["能量水晶"] = "マナクリスタル"
		};
		_uiJaToZh = new Dictionary<string, string>(StringComparer.Ordinal)
		{
			["確認"] = "确认",
			["閉じる"] = "关闭",
			["とじる"] = "关闭",
			["再挑戦"] = "再次挑战",
			["はじめる"] = "开始",
			["ゲームスタート"] = "开始游戏",
			["開始"] = "开始",
			["スタート"] = "开始",
			["タップ"] = "点击开始",
			["リトライ"] = "重试",
			["再接続"] = "重新连接",
			["再読み込み"] = "重新加载",
			["復帰"] = "恢复",
			["つづきから"] = "继续",
			["コンティニュー"] = "继续",
			["再開"] = "继续"
		};
		_uiZhToJa = new Dictionary<string, string>(StringComparer.Ordinal);
		BuildReverseKeywords();
	}

	private static Dictionary<string, string> LoadStringMap(string path, bool normalizeKeys)
	{
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.Ordinal);
		try
		{
			if (!File.Exists(path))
			{
				return dictionary;
			}
			using JsonDocument jsonDocument = JsonDocument.Parse(File.ReadAllText(path));
			if (jsonDocument.RootElement.ValueKind != JsonValueKind.Object)
			{
				return dictionary;
			}
			foreach (JsonProperty item in jsonDocument.RootElement.EnumerateObject())
			{
				if (item.Value.ValueKind == JsonValueKind.String)
				{
					string text = item.Value.GetString();
					if (!string.IsNullOrEmpty(text))
					{
						string key = normalizeKeys ? NormalizeNameKey(item.Name) : item.Name.Trim();
						if (key.Length > 0)
						{
							dictionary[key] = normalizeKeys ? NormalizeNameKey(text) : text.Trim();
						}
					}
				}
			}
		}
		catch
		{
		}
		return dictionary;
	}

	private static void MergeNormalized(Dictionary<string, string> target, Dictionary<string, string> source)
	{
		foreach (KeyValuePair<string, string> item in source)
		{
			target[NormalizeNameKey(item.Key)] = NormalizeNameKey(item.Value);
		}
	}

	private static void MergeRaw(Dictionary<string, string> target, Dictionary<string, string> source)
	{
		foreach (KeyValuePair<string, string> item in source)
		{
			target[item.Key.Trim()] = item.Value.Trim();
		}
	}

	private static void BuildReverseKeywords()
	{
		_uiZhToJa = new Dictionary<string, string>(StringComparer.Ordinal);
		foreach (KeyValuePair<string, string> item in _uiJaToZh)
		{
			if (!string.IsNullOrEmpty(item.Value) && !_uiZhToJa.ContainsKey(item.Value))
			{
				_uiZhToJa[item.Value] = item.Key;
			}
		}
	}

	private static void LoadManaGems(string path)
	{
		Dictionary<string, string> dictionary = LoadStringMap(path, normalizeKeys: false);
		foreach (KeyValuePair<string, string> item in dictionary)
		{
			string text = CanonicalManaName(item.Key);
			string text2 = CanonicalManaName(item.Value);
			if (text.Length == 0 || text2.Length == 0)
			{
				continue;
			}
			_manaGemJaToZh[text] = text2;
			if (!_manaGemZhToJa.ContainsKey(text2))
			{
				_manaGemZhToJa[text2] = text;
			}
			string text3 = BaseName(text);
			string text4 = BaseName(text2);
			if (text3.Length > 0 && text4.Length > 0)
			{
				_manaGemBaseJaToZh[text3] = text4;
				if (!_manaGemBaseZhToJa.ContainsKey(text4))
				{
					_manaGemBaseZhToJa[text4] = text3;
				}
			}
		}
	}

	private static void RegisterNetherAliases()
	{
		try
		{
			foreach (NetherBuffPicker.CodeInfo allInfo in NetherBuffPicker.GetAllInfos())
			{
				if (allInfo.Id == 0L || (allInfo.NetherId != 1 && allInfo.NetherId != 2) || string.IsNullOrWhiteSpace(allInfo.Name))
				{
					continue;
				}
				if (_netherCodeZh.TryGetValue(NormalizeNameKey(allInfo.Name), out string value) && !string.IsNullOrWhiteSpace(value))
				{
					NetherBuffPicker.RegisterNameAlias(allInfo.NetherId, value, allInfo.Id);
				}
			}
		}
		catch
		{
		}
	}

	public static string NormalizeNameKey(string name)
	{
		if (name == null)
		{
			return "";
		}
		return name.Trim().Replace('\u00B7', '\u30FB');
	}

	public static string TranslateKeywordToChinese(string japanese)
	{
		if (string.IsNullOrWhiteSpace(japanese))
		{
			return null;
		}
		if (_uiJaToZh.TryGetValue(japanese.Trim(), out string value))
		{
			return value;
		}
		return null;
	}

	public static List<string> ExpandKeywords(IEnumerable<string> jaAndStaticZh)
	{
		List<string> list = new List<string>();
		if (jaAndStaticZh == null)
		{
			return list;
		}
		HashSet<string> hashSet = new HashSet<string>(StringComparer.Ordinal);
		foreach (string item in jaAndStaticZh)
		{
			if (string.IsNullOrWhiteSpace(item))
			{
				continue;
			}
			string text = item.Trim();
			if (hashSet.Add(text))
			{
				list.Add(text);
			}
			if (_uiJaToZh.TryGetValue(text, out string value) && !string.IsNullOrWhiteSpace(value) && hashSet.Add(value.Trim()))
			{
				list.Add(value.Trim());
			}
			if (_uiZhToJa.TryGetValue(text, out string value2) && !string.IsNullOrWhiteSpace(value2) && hashSet.Add(value2.Trim()))
			{
				list.Add(value2.Trim());
			}
		}
		return list;
	}

	private static string CanonicalManaName(string name)
	{
		string text = NormalizeNameKey(name);
		return text.Replace("热情魔力水晶", "热情能量水晶").Replace("冲击魔力水晶", "冲击能量水晶");
	}

	private static string BaseName(string name)
	{
		string text = (name ?? "").Trim();
		int num = text.IndexOf('【');
		if (num < 0)
		{
			num = text.IndexOf('[');
		}
		if (num > 0)
		{
			return text.Substring(0, num).Trim();
		}
		return text;
	}

	private static string ToChineseManaName(string name)
	{
		if (string.IsNullOrWhiteSpace(name))
		{
			return "";
		}
		string text = CanonicalManaName(name);
		if (_manaGemJaToZh.TryGetValue(text, out string value))
		{
			return CanonicalManaName(value);
		}
		string text2 = BaseName(text);
		if (_manaGemBaseJaToZh.TryGetValue(text2, out string value2))
		{
			return CanonicalManaName(value2 + text.Substring(text2.Length));
		}
		return text;
	}

	public static bool ManaGemNameMatches(string configuredName, string uiName)
	{
		if (string.IsNullOrWhiteSpace(configuredName) || string.IsNullOrWhiteSpace(uiName))
		{
			return false;
		}
		string text = ToChineseManaName(configuredName);
		string text2 = ToChineseManaName(uiName);
		if (text.Length == 0 || text2.Length == 0)
		{
			return false;
		}
		if (string.Equals(text, text2, StringComparison.Ordinal))
		{
			return true;
		}
		return text2.IndexOf(text, StringComparison.Ordinal) >= 0;
	}
}
