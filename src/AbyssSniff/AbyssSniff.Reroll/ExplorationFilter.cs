using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace AbyssSniff.Reroll;

public static class ExplorationFilter
{
	public enum Cat
	{
		Unknown,
		Sword1,
		Sword2,
		Fist,
		Bow,
		Gun,
		Staff,
		Book,
		Pick,
		Armor,
		Accessory
	}

	public static readonly string StatePath = Plugin.DataPath("exploration_filter.txt");

	private const int HuntingRifleFamily = 15010;

	public static readonly Cat[] AllCats = new Cat[10]
	{
		Cat.Sword1,
		Cat.Sword2,
		Cat.Fist,
		Cat.Bow,
		Cat.Gun,
		Cat.Staff,
		Cat.Book,
		Cat.Pick,
		Cat.Armor,
		Cat.Accessory
	};

	public static readonly string LegacyRank5Marker = Plugin.DataPath("EXPLORE_RANK5");

	private static volatile int _minRarity = 4;

	private static volatile int _minRank;

	private static volatile int _mask;

	private static volatile bool _huntingRifleSelected;

	private static volatile bool _panelOpen = true;

	public static int MinRarity => _minRarity;

	public static int MinRank => _minRank;

	public static int Mask => _mask;

	public static bool AnyTypeSelected => _mask != 0;

	public static bool HuntingRifleSelected => _huntingRifleSelected;

	public static bool AnyTargetSelected
	{
		get
		{
			if (_mask == 0)
			{
				return _huntingRifleSelected;
			}
			return true;
		}
	}

	public static bool PanelOpen => _panelOpen;

	public static string Label(Cat c)
	{
		return c switch
		{
			Cat.Sword1 => "单手剑", 
			Cat.Sword2 => "双手剑", 
			Cat.Fist => "拳套", 
			Cat.Bow => "弓", 
			Cat.Gun => "枪", 
			Cat.Staff => "法杖", 
			Cat.Book => "魔导书", 
			Cat.Pick => "镐", 
			Cat.Armor => "防具", 
			Cat.Accessory => "饰品", 
			_ => "其他", 
		};
	}

	private static string Key(Cat c)
	{
		return c switch
		{
			Cat.Sword1 => "sword1", 
			Cat.Sword2 => "sword2", 
			Cat.Fist => "fist", 
			Cat.Bow => "bow", 
			Cat.Gun => "gun", 
			Cat.Staff => "staff", 
			Cat.Book => "book", 
			Cat.Pick => "pick", 
			Cat.Armor => "armor", 
			Cat.Accessory => "accessory", 
			_ => "unknown", 
		};
	}

	public static bool IsOn(Cat c)
	{
		return (_mask & (1 << (int)(c - 1))) != 0;
	}

	public static Cat CategoryOf(int contentId)
	{
		if (contentId < 10000000 || contentId > 99999999)
		{
			return Cat.Unknown;
		}
		int num = contentId / 1000000;
		if (num >= 11 && num <= 18)
		{
			return (Cat)(num - 10);
		}
		if (num >= 21 && num <= 24)
		{
			return Cat.Armor;
		}
		if (num >= 30 && num <= 42)
		{
			return Cat.Accessory;
		}
		return Cat.Unknown;
	}

	public static int RankOf(int contentId)
	{
		if (CategoryOf(contentId) != 0)
		{
			return contentId / 100 % 10;
		}
		return 0;
	}

	public static bool IsHuntingRifle(int contentId)
	{
		return contentId / 1000 == 15010;
	}

	public static bool Matches(DropInfo d)
	{
		return Explain(d) == null;
	}

	public static string Explain(DropInfo d)
	{
		if (d.rarity_level < _minRarity)
		{
			return $"稀有度 {d.rarity_level} < {_minRarity}";
		}
		if (_minRank > 0)
		{
			int num = RankOf(d.content_id);
			if (num < _minRank)
			{
				return $"品阶 {num} < {_minRank}";
			}
		}
		if (!AnyTargetSelected)
		{
			return null;
		}
		if (_huntingRifleSelected && IsHuntingRifle(d.content_id))
		{
			return null;
		}
		Cat cat = CategoryOf(d.content_id);
		if (cat == Cat.Unknown)
		{
			return "非装备／认不出种类";
		}
		if (IsOn(cat))
		{
			return null;
		}
		return $"目标 {Label(cat)} 不在 [{TargetsText()}]";
	}

	public static string TypesText()
	{
		if (_mask == 0)
		{
			return "不限种类";
		}
		StringBuilder stringBuilder = new StringBuilder();
		Cat[] allCats = AllCats;
		foreach (Cat c in allCats)
		{
			if (IsOn(c))
			{
				if (stringBuilder.Length > 0)
				{
					stringBuilder.Append('/');
				}
				stringBuilder.Append(Label(c));
			}
		}
		return stringBuilder.ToString();
	}

	public static string RankText()
	{
		if (_minRank <= 0)
		{
			return "品阶不限";
		}
		return $"品阶>={_minRank}";
	}

	public static string TargetsText()
	{
		if (!AnyTargetSelected)
		{
			return "不限种类";
		}
		StringBuilder stringBuilder = new StringBuilder();
		Cat[] allCats = AllCats;
		foreach (Cat c in allCats)
		{
			if (IsOn(c))
			{
				if (stringBuilder.Length > 0)
				{
					stringBuilder.Append('/');
				}
				stringBuilder.Append(Label(c));
			}
		}
		if (_huntingRifleSelected)
		{
			if (stringBuilder.Length > 0)
			{
				stringBuilder.Append('/');
			}
			stringBuilder.Append("冲击枪");
		}
		return stringBuilder.ToString();
	}

	public static string TargetText()
	{
		return "目标[" + TargetsText() + "]";
	}

	public static string Describe()
	{
		return $"稀有度>={_minRarity}，{RankText()}，{TargetText()}（三者 AND；目标按钮之间是 OR）";
	}

	public static void Initialize(int configMinRarity)
	{
		_minRarity = ((configMinRarity > 0) ? configMinRarity : 4);
		try
		{
			if (File.Exists(LegacyRank5Marker))
			{
				_minRank = 5;
			}
		}
		catch
		{
		}
		Load();
		Plugin.LogBoth("[Filter] 探索掉落筛选 — " + Describe() + "（右上角面板即时调整、F7 循环切 品阶(不限/≥5/≥6)；状态存 " + StatePath + "）");
	}

	public static void SetMinRarity(int r)
	{
		if (r != _minRarity)
		{
			_minRarity = r;
			Plugin.WarnBoth("[Filter] 探索筛选 → " + Describe());
			Save();
		}
	}

	public static void SetMinRank(int r)
	{
		if (r != _minRank)
		{
			_minRank = r;
			Plugin.WarnBoth("[Filter] 探索筛选 → " + Describe());
			Save();
		}
	}

	public static void ToggleRank5()
	{
		int next = ((_minRank == 5) ? 6 : ((_minRank >= 6) ? 0 : 5));
		SetMinRank(next);
		try
		{
			ToastOverlay.Show($"探索筛选：{RankText()}");
		}
		catch
		{
		}
	}

	public static void ToggleType(Cat c)
	{
		_mask ^= 1 << (int)(c - 1);
		Plugin.WarnBoth("[Filter] 探索筛选 → " + Describe());
		Save();
	}

	public static void ToggleHuntingRifle()
	{
		_huntingRifleSelected = !_huntingRifleSelected;
		Plugin.WarnBoth("[Filter] 探索筛选 → " + Describe());
		Save();
	}

	public static void ClearTypes()
	{
		if (_mask != 0)
		{
			_mask = 0;
			Plugin.WarnBoth("[Filter] 探索筛选 → " + Describe());
			Save();
		}
	}

	public static void ClearTargets()
	{
		if (_mask != 0 || _huntingRifleSelected)
		{
			_mask = 0;
			_huntingRifleSelected = false;
			Plugin.WarnBoth("[Filter] 探索筛选 → " + Describe());
			Save();
		}
	}

	public static void TogglePanel()
	{
		_panelOpen = !_panelOpen;
		Save();
	}

	private static void Load()
	{
		try
		{
			if (!File.Exists(StatePath))
			{
				return;
			}
			Dictionary<string, Cat> dictionary = new Dictionary<string, Cat>();
			Cat[] allCats = AllCats;
			foreach (Cat cat in allCats)
			{
				dictionary[Key(cat)] = cat;
			}
			int num = 0;
			bool huntingRifleSelected = false;
			string[] array = File.ReadAllLines(StatePath);
			for (int i = 0; i < array.Length; i++)
			{
				string text = array[i].Trim();
				if (text.Length == 0 || text.StartsWith("#"))
				{
					continue;
				}
				int num2 = text.IndexOf('=');
				if (num2 <= 0)
				{
					continue;
				}
				string text2 = text.Substring(0, num2).Trim().ToLowerInvariant();
				string text3 = text.Substring(num2 + 1).Trim().ToLowerInvariant();
				int num3;
				switch (text3)
				{
				default:
					num3 = ((!(text3 == "no")) ? 1 : 0);
					break;
				case "0":
				case "false":
				case "off":
					num3 = 0;
					break;
				}
				bool flag = (byte)num3 != 0;
				switch (text2)
				{
				case "min_rarity":
				{
					if (int.TryParse(text3, out var result) && result >= 0 && result <= 9)
					{
						_minRarity = result;
					}
					break;
				}
				case "min_rank":
				{
					if (int.TryParse(text3, out var result2) && result2 >= 0 && result2 <= 9)
					{
						_minRank = result2;
					}
					break;
				}
				case "panel_open":
					_panelOpen = flag;
					break;
				case "hunting_rifle":
					huntingRifleSelected = flag;
					break;
				default:
				{
					if (dictionary.TryGetValue(text2, out var value) && flag)
					{
						num |= 1 << (int)(value - 1);
					}
					break;
				}
				}
			}
			_huntingRifleSelected = huntingRifleSelected;
			_mask = num;
			Plugin.LogBoth("[Filter] 读取 " + StatePath + " — 沿用上次的探索筛选设置。");
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Filter] 读取 " + StatePath + " 失败：" + ex.Message);
		}
	}

	private static void Save()
	{
		try
		{
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.Append("# AbyssSniff 探索掉落筛选（右上角面板写入；1=要 0=不要）\r\n");
			stringBuilder.Append("# min_rarity = 掉落的 rarity_level 下限；min_rank = 出现品阶 下限（0=不限）\r\n");
			stringBuilder.Append("# 一般种类与 hunting_rifle 之间是 OR；全部为 0 ＝ 不限种类。\r\n");
			stringBuilder.Append("min_rarity=").Append(_minRarity).Append("\r\n");
			stringBuilder.Append("min_rank=").Append(_minRank).Append("\r\n");
			Cat[] allCats = AllCats;
			foreach (Cat c in allCats)
			{
				stringBuilder.Append(Key(c)).Append('=').Append(IsOn(c) ? 1 : 0)
					.Append("\r\n");
			}
			stringBuilder.Append("hunting_rifle=").Append(_huntingRifleSelected ? 1 : 0).Append("\r\n");
			stringBuilder.Append("panel_open=").Append(_panelOpen ? 1 : 0).Append("\r\n");
			File.WriteAllText(StatePath, stringBuilder.ToString());
			if (_minRank >= 5)
			{
				File.WriteAllText(LegacyRank5Marker, "on");
			}
			else if (File.Exists(LegacyRank5Marker))
			{
				File.Delete(LegacyRank5Marker);
			}
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Filter] 写入 " + StatePath + " 失败：" + ex.Message);
		}
	}
}
