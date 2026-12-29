using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace AbyssSniff.Reroll;

public static class NetherRoute
{
	private sealed class NetherMapBucket
	{
		public int NetherId;

		public Dictionary<long, int> Grid = new Dictionary<long, int>();

		public Dictionary<long, long> CellScore = new Dictionary<long, long>();

		public (int level, int index)[] RoutePath = Array.Empty<(int, int)>();

		public int NextStepLevel = -1;

		public int NextStepIndex = -1;

		public int NextStepType = -1;

		public int LastBattleLevel = -1;

		public int LastBattleType = -1;

		public int CurrentErosion = -1;

		public long[] ActiveCodeIds = Array.Empty<long>();

		public long[] OwnedCodeIds = Array.Empty<long>();

		public string OverlayText = "";

		public int DifficultyLevel;
	}

	public static bool OverlayEnabled = true;

	public static bool ConsoleEnabled = true;

	private static HashSet<int> _targetTypes = new HashSet<int> { 3 };

	private static HashSet<int> _secondaryTypes = new HashSet<int> { 1 };

	private const long ScoreScale = 100000L;

	private static readonly Dictionary<long, int> _floorType = new Dictionary<long, int>();

	private static readonly Dictionary<long, int> _floorNetherId = new Dictionary<long, int>();

	private static bool _masterLoaded;

	private static RerollConfig _config;

	private static volatile int _activeNetherId;

	private static readonly Dictionary<int, NetherMapBucket> _buckets = new Dictionary<int, NetherMapBucket>
	{
		[1] = new NetherMapBucket { NetherId = 1 },
		[2] = new NetherMapBucket { NetherId = 2 }
	};

	public static volatile int LastNetherId = -1;

	public static int ActiveNetherId => _activeNetherId;

	public static int MasterFloorCount => _floorType.Count;

	public static string OverlayText
	{
		get
		{
			return GetBucketForRead(_activeNetherId)?.OverlayText ?? "";
		}
		set
		{
			NetherMapBucket netherBucket = GetBucketForRead(_activeNetherId);
			if (netherBucket != null)
			{
				netherBucket.OverlayText = value;
			}
		}
	}

	public static int CurrentErosion
	{
		get
		{
			return GetBucketForRead(_activeNetherId)?.CurrentErosion ?? (-1);
		}
		set
		{
			NetherMapBucket netherBucket = GetBucketForRead(_activeNetherId);
			if (netherBucket != null)
			{
				netherBucket.CurrentErosion = value;
			}
		}
	}

	public static int NextStepLevel
	{
		get
		{
			return GetBucketForRead(_activeNetherId)?.NextStepLevel ?? (-1);
		}
		set
		{
			NetherMapBucket netherBucket = GetBucketForRead(_activeNetherId);
			if (netherBucket != null)
			{
				netherBucket.NextStepLevel = value;
			}
		}
	}

	public static int NextStepIndex
	{
		get
		{
			return GetBucketForRead(_activeNetherId)?.NextStepIndex ?? (-1);
		}
		set
		{
			NetherMapBucket netherBucket = GetBucketForRead(_activeNetherId);
			if (netherBucket != null)
			{
				netherBucket.NextStepIndex = value;
			}
		}
	}

	public static int NextStepType
	{
		get
		{
			return GetBucketForRead(_activeNetherId)?.NextStepType ?? (-1);
		}
		set
		{
			NetherMapBucket netherBucket = GetBucketForRead(_activeNetherId);
			if (netherBucket != null)
			{
				netherBucket.NextStepType = value;
			}
		}
	}

	public static int LastBattleLevel
	{
		get
		{
			return GetBucketForRead(_activeNetherId)?.LastBattleLevel ?? (-1);
		}
		set
		{
			NetherMapBucket netherBucket = GetBucketForRead(_activeNetherId);
			if (netherBucket != null)
			{
				netherBucket.LastBattleLevel = value;
			}
		}
	}

	public static int LastBattleType
	{
		get
		{
			return GetBucketForRead(_activeNetherId)?.LastBattleType ?? (-1);
		}
		set
		{
			NetherMapBucket netherBucket = GetBucketForRead(_activeNetherId);
			if (netherBucket != null)
			{
				netherBucket.LastBattleType = value;
			}
		}
	}

	public static (int level, int index)[] RoutePath
	{
		get
		{
			return GetBucketForRead(_activeNetherId)?.RoutePath ?? Array.Empty<(int, int)>();
		}
		set
		{
			NetherMapBucket netherBucket = GetBucketForRead(_activeNetherId);
			if (netherBucket != null)
			{
				netherBucket.RoutePath = value ?? Array.Empty<(int, int)>();
			}
		}
	}

	public static long[] ActiveCodeIds
	{
		get
		{
			return GetBucketForRead(_activeNetherId)?.ActiveCodeIds ?? Array.Empty<long>();
		}
		set
		{
			NetherMapBucket netherBucket = GetBucketForRead(_activeNetherId);
			if (netherBucket != null)
			{
				netherBucket.ActiveCodeIds = value ?? Array.Empty<long>();
			}
		}
	}

	public static long[] OwnedCodeIds
	{
		get
		{
			return GetBucketForRead(_activeNetherId)?.OwnedCodeIds ?? Array.Empty<long>();
		}
		set
		{
			NetherMapBucket netherBucket = GetBucketForRead(_activeNetherId);
			if (netherBucket != null)
			{
				netherBucket.OwnedCodeIds = value ?? Array.Empty<long>();
			}
		}
	}

	private static long GridKey(int level, int index)
	{
		return (long)level * 10000L + index;
	}

	private static NetherMapBucket GetBucketForRead(int netherId)
	{
		if (netherId != 1 && netherId != 2)
		{
			return null;
		}
		return _buckets[netherId];
	}

	private static int ResolveNether(int netherId)
	{
		if (netherId == 1 || netherId == 2)
		{
			return netherId;
		}
		return _activeNetherId;
	}

	public static void SetActiveNether(int netherId)
	{
		if (netherId == 1 || netherId == 2)
		{
			_activeNetherId = netherId;
		}
	}

	public static int ActiveDifficultyLevel => GetActiveDifficulty(_activeNetherId);

	public static void SetActiveDifficulty(int netherId, int difficulty)
	{
		if (difficulty < 0)
		{
			difficulty = 0;
		}
		NetherMapBucket netherBucket = GetBucketForRead(netherId);
		if (netherBucket != null)
		{
			netherBucket.DifficultyLevel = difficulty;
			if (netherId == 2 && !string.IsNullOrEmpty(netherBucket.OverlayText))
			{
				string overlayText = netherBucket.OverlayText;
				if (overlayText.StartsWith("深渊-禁踏领域", StringComparison.Ordinal))
				{
					string title = ((difficulty > 0) ? ("深渊-禁踏领域 (难度" + difficulty + ") · 最多强敌路线") : "深渊-禁踏领域 · 最多强敌路线");
					int firstLineEnd = overlayText.IndexOf('\n');
					netherBucket.OverlayText = ((firstLineEnd >= 0) ? (title + overlayText.Substring(firstLineEnd)) : title);
				}
			}
		}
	}

	public static int GetActiveDifficulty(int netherId = 0)
	{
		NetherMapBucket netherBucket = GetBucketForRead(ResolveNether(netherId));
		return netherBucket?.DifficultyLevel ?? 0;
	}

	public static NetherDomainProfile GetProfile(int netherId = 0)
	{
		int num = ((netherId == 1 || netherId == 2) ? netherId : _activeNetherId);
		if (num != 1 && num != 2)
		{
			return null;
		}
		return _config?.GetNetherProfile(num);
	}

	public static NetherDomainProfile GetActiveProfile()
	{
		return GetProfile(_activeNetherId);
	}

	public static void SetBucketGrid(int netherId, Dictionary<long, int> grid)
	{
		NetherMapBucket netherBucket = GetBucketForRead(netherId);
		if (netherBucket != null)
		{
			netherBucket.Grid = grid ?? new Dictionary<long, int>();
		}
	}

	public static void SetBucketActiveCodeIds(int netherId, long[] ids)
	{
		NetherMapBucket netherBucket = GetBucketForRead(netherId);
		if (netherBucket != null)
		{
			netherBucket.ActiveCodeIds = ids ?? Array.Empty<long>();
		}
	}

	public static void SetCurrentErosion(int erosion)
	{
		NetherMapBucket netherBucket = GetBucketForRead(_activeNetherId);
		if (netherBucket != null)
		{
			netherBucket.CurrentErosion = erosion;
		}
	}

	public static int GetCellType(int level, int index, int netherId = 0)
	{
		NetherMapBucket netherBucket = GetBucketForRead(ResolveNether(netherId));
		if (netherBucket != null && netherBucket.Grid.TryGetValue(GridKey(level, index), out var value))
		{
			return value;
		}
		return -1;
	}

	public static long CellScore(int level, int index, int netherId = 0)
	{
		NetherMapBucket netherBucket = GetBucketForRead(ResolveNether(netherId));
		if (netherBucket != null && netherBucket.CellScore.TryGetValue(GridKey(level, index), out var value))
		{
			return value;
		}
		return long.MinValue;
	}

	public static bool HasActiveCode(long id, int netherId = 0)
	{
		NetherMapBucket netherBucket = GetBucketForRead(ResolveNether(netherId));
		long[] array = netherBucket?.ActiveCodeIds;
		if (array == null)
		{
			return false;
		}
		foreach (long num in array)
		{
			if (num == id)
			{
				return true;
			}
		}
		return false;
	}

	public static bool HasActiveCodeWithEffectType(int effectType, int netherId = 0)
	{
		NetherMapBucket netherBucket = GetBucketForRead(ResolveNether(netherId));
		long[] array = netherBucket?.ActiveCodeIds;
		if (array == null)
		{
			return false;
		}
		foreach (long num in array)
		{
			if (NetherBuffPicker.TryGetInfoById(num, out var info) && info.EffectType == effectType)
			{
				return true;
			}
		}
		return false;
	}

	public static int CountOwnedByCategory(int category, int netherId = 0)
	{
		NetherMapBucket netherBucket = GetBucketForRead(ResolveNether(netherId));
		long[] array = netherBucket?.OwnedCodeIds;
		if (array == null || array.Length == 0)
		{
			return 0;
		}
		HashSet<long> hashSet = new HashSet<long>();
		int num = 0;
		foreach (long num2 in array)
		{
			if (NetherBuffPicker.CategoryOfId(num2) == category && hashSet.Add(num2))
			{
				num++;
			}
		}
		return num;
	}

	public static void GetLastBattle(int netherId, out int level, out int type)
	{
		NetherMapBucket netherBucket = GetBucketForRead(netherId);
		if (netherBucket != null)
		{
			level = netherBucket.LastBattleLevel;
			type = netherBucket.LastBattleType;
		}
		else
		{
			level = -1;
			type = -1;
		}
	}

	public static void NoteStartBattle(int level, int index, int netherId = 0)
	{
		int num;
		if (netherId == 1 || netherId == 2)
		{
			SetActiveNether(netherId);
			LastNetherId = netherId;
			num = netherId;
		}
		else if (_activeNetherId == 1 || _activeNetherId == 2)
		{
			num = _activeNetherId;
		}
		else if (LastNetherId == 1 || LastNetherId == 2)
		{
			num = LastNetherId;
		}
		else
		{
			num = 1;
		}
		NetherMapBucket netherBucket = GetBucketForRead(num);
		int num2 = -1;
		if (netherBucket != null)
		{
			num2 = (netherBucket.Grid.TryGetValue(GridKey(level, index), out var value) ? value : (-1));
			netherBucket.LastBattleLevel = level;
			netherBucket.LastBattleType = num2;
		}
		Plugin.LogBoth($"[Nether] start-battle nether_id={num} floor L{level} idx{index} → type {num2} ({TypeName(num2)}).");
	}

	public static void Configure(bool overlay, bool console, IEnumerable<int> targetTypes, IEnumerable<int> secondaryTypes = null)
	{
		OverlayEnabled = overlay;
		ConsoleEnabled = console;
		if (targetTypes != null)
		{
			HashSet<int> hashSet = new HashSet<int>(targetTypes);
			if (hashSet.Count > 0)
			{
				_targetTypes = hashSet;
			}
		}
		if (secondaryTypes != null)
		{
			HashSet<int> hashSet2 = new HashSet<int>(secondaryTypes);
			if (hashSet2.Count > 0)
			{
				_secondaryTypes = hashSet2;
			}
		}
		if (OverlayEnabled)
		{
			NetherOverlay.Ensure();
		}
	}

	public static void Configure(bool overlay, bool console, RerollConfig config)
	{
		OverlayEnabled = overlay;
		ConsoleEnabled = console;
		_config = config;
		NetherDomainProfile netherProfile = config?.GetNetherProfile(1);
		if (netherProfile != null)
		{
			if (netherProfile.StrongFloorTypes.Count > 0)
			{
				_targetTypes = new HashSet<int>(netherProfile.StrongFloorTypes);
			}
			if (netherProfile.SecondaryFloorTypes.Count > 0)
			{
				_secondaryTypes = new HashSet<int>(netherProfile.SecondaryFloorTypes);
			}
		}
		if (OverlayEnabled)
		{
			NetherOverlay.Ensure();
		}
	}

	public static void LoadMasterTypes()
	{
		if (_masterLoaded)
		{
			return;
		}
		_masterLoaded = true;
		try
		{
			string text = Path.Combine(Application.persistentDataPath, "DownloadCache");
			if (!Directory.Exists(text))
			{
				Plugin.WarnBoth("[Nether] DownloadCache not found: " + text);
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
				Plugin.WarnBoth("[Nether] No master .dat found in DownloadCache.");
				return;
			}
			int num2 = LoadMasterTypesFromBytes(File.ReadAllBytes(text2));
			if (num2 <= 0)
			{
				Plugin.WarnBoth("[Nether] m_nether_map_floors not in master.");
				return;
			}
			Plugin.LogBoth($"[Nether] Master floor-types loaded: {num2} floors ({_floorNetherId.Count} with nether_id) from {Path.GetFileName(text2)}.");
		}
		catch (Exception ex)
		{
			Plugin.ErrorBoth("[Nether] LoadMasterTypes failed: " + ex.Message);
		}
	}

	public static int LoadMasterTypesFromBytes(byte[] datBytes)
	{
		if (datBytes == null || datBytes.Length == 0)
		{
			return 0;
		}
		List<List<object>> list = new MsgpackReader(datBytes).ExtractTableRows("m_nether_map_floors");
		if (list == null)
		{
			return 0;
		}
		_floorType.Clear();
		_floorNetherId.Clear();
		foreach (List<object> item in list)
		{
			if (item != null && item.Count > 10 && item[0] is long key)
			{
				_floorType[key] = (int)CellLong(item, 10);
				_floorNetherId[key] = (int)CellLong(item, 1);
			}
		}
		return _floorType.Count;
	}

	public static int GetMasterFloorNetherId(long templateId)
	{
		if (_floorNetherId.TryGetValue(templateId, out var value))
		{
			return value;
		}
		return 0;
	}

	public static int GetMasterFloorType(long templateId)
	{
		if (_floorType.TryGetValue(templateId, out var value))
		{
			return value;
		}
		return -1;
	}

	public static bool LooksLikeNetherMap(byte[] data)
	{
		return IndexOf(data, "t_nether_map_floors") >= 0;
	}

	public static void OnResponse(byte[] data)
	{
		try
		{
			if (_floorType.Count == 0)
			{
				LoadMasterTypes();
			}
			if (!(Nav(new MsgpackReader(data).Read() as Dictionary<string, object>, "contents") is Dictionary<string, object> dictionary))
			{
				return;
			}
			object value;
			List<object> list = (dictionary.TryGetValue("t_nether_map_floors", out value) ? (value as List<object>) : null);
			if (list == null || list.Count == 0)
			{
				return;
			}
			Dictionary<string, object> dictionary4 = null;
			if (Nav(dictionary, "records", "t_nethers", "up") is List<object> { Count: >0 } list4 && list4[0] is Dictionary<string, object> dictionary5)
			{
				dictionary4 = dictionary5;
			}
			int mapNetherId = 0;
			if (dictionary4 != null)
			{
				long netherId = AsLong(dictionary4, "m_nether_id");
				if (netherId == 1 || netherId == 2)
				{
					mapNetherId = (int)netherId;
				}
			}
			if (mapNetherId == 0 && list[0] is Dictionary<string, object> dictionary6)
			{
				long key = AsLong(dictionary6, "m_nether_map_floor_id");
				if (_floorNetherId.TryGetValue(key, out var value2) && (value2 == 1 || value2 == 2))
				{
					mapNetherId = value2;
				}
			}
			if (mapNetherId != 1 && mapNetherId != 2)
			{
				Plugin.WarnBoth("[Nether] OnResponse: unable to determine map nether_id from record or floor template; ignoring map to avoid cross-nether contamination.");
				return;
			}
			SetActiveNether(mapNetherId);
			LastNetherId = mapNetherId;
			if (dictionary4 != null)
			{
				long numDiff = AsLong(dictionary4, "difficulty_level");
				if (numDiff > 0)
				{
					SetActiveDifficulty(mapNetherId, (int)numDiff);
				}
			}
			NetherDomainProfile netherProfile = _config?.GetNetherProfile(mapNetherId);
			HashSet<int> hashSet = ((netherProfile != null) ? new HashSet<int>(netherProfile.StrongFloorTypes) : new HashSet<int>(_targetTypes));
			HashSet<int> hashSet2 = ((netherProfile != null) ? new HashSet<int>(netherProfile.SecondaryFloorTypes) : new HashSet<int>(_secondaryTypes));
			List<NetherFloor> list2 = new List<NetherFloor>(list.Count);
			foreach (object item3 in list)
			{
				if (!(item3 is Dictionary<string, object> dictionary2))
				{
					continue;
				}
				NetherFloor netherFloor = new NetherFloor
				{
					Id = AsLong(dictionary2, "id"),
					TemplateId = AsLong(dictionary2, "m_nether_map_floor_id"),
					Level = (int)AsLong(dictionary2, "floor_level"),
					Index = (int)AsLong(dictionary2, "floor_index"),
					Hidden = (AsLong(dictionary2, "is_hidden") != 0)
				};
				if (dictionary2.TryGetValue("m_nether_map_floor_prev_ids", out var value3) && value3 is List<object> list3)
				{
					foreach (object item4 in list3)
					{
						if (item4 is long item)
						{
							netherFloor.PrevTemplateIds.Add(item);
						}
					}
				}
				netherFloor.Type = (_floorType.TryGetValue(netherFloor.TemplateId, out var value4) ? value4 : (-1));
				netherFloor.IsTarget = hashSet.Contains(netherFloor.Type);
				netherFloor.IsSecondary = hashSet2.Contains(netherFloor.Type);
				list2.Add(netherFloor);
			}
			NetherMapBucket netherBucket = GetBucketForRead(mapNetherId);
			if (netherBucket == null)
			{
				return;
			}
			Dictionary<long, int> dictionary3 = new Dictionary<long, int>(list2.Count);
			foreach (NetherFloor item5 in list2)
			{
				dictionary3[GridKey(item5.Level, item5.Index)] = item5.Type;
			}
			netherBucket.Grid = dictionary3;
			int curLevel = -1;
			int curIndex = -1;
			int strongSoFar = -1;
			int num = -1;
			int maxLevel = 100;
			if (dictionary4 != null)
			{
				curLevel = (int)AsLong(dictionary4, "floor_level");
				curIndex = (int)AsLong(dictionary4, "floor_index");
				strongSoFar = (int)AsLong(dictionary4, "strong_enemy_count");
				if (dictionary4.TryGetValue("erosion_point", out var value5) && value5 is long num2)
				{
					num = (int)num2;
				}
				long num3 = AsLong(dictionary4, "max_floor_level");
				if (num3 > 0)
				{
					maxLevel = (int)num3;
				}
				if (dictionary4.TryGetValue("m_nether_code_ids", out var value6) && value6 is List<object> list5)
				{
					List<long> list6 = new List<long>(list5.Count);
					foreach (object item6 in list5)
					{
						if (item6 is long item2)
						{
							list6.Add(item2);
						}
					}
					netherBucket.ActiveCodeIds = list6.ToArray();
				}
			}
			netherBucket.CurrentErosion = num;
			if (dictionary.TryGetValue("t_nether_codes", out var value7) && value7 is List<object> list7)
			{
				List<long> list8 = new List<long>();
				HashSet<long> hashSet3 = new HashSet<long>();
				foreach (object item7 in list7)
				{
					if (item7 is Dictionary<string, object> m && AsLong(m, "amount") >= 1)
					{
						long num4 = AsLong(m, "m_nether_code_id");
						if (num4 != 0L && hashSet3.Add(num4))
						{
							list8.Add(num4);
						}
					}
				}
				netherBucket.OwnedCodeIds = list8.ToArray();
			}
			Solve(netherBucket, list2, curLevel, curIndex, strongSoFar, num, maxLevel);
		}
		catch (Exception value8)
		{
			Plugin.ErrorBoth($"[Nether] OnResponse failed: {value8}");
		}
	}

	private static void Solve(NetherMapBucket bucket, List<NetherFloor> floors, int curLevel, int curIndex, int strongSoFar, int erosion, int maxLevel)
	{
		floors.Sort((NetherFloor a, NetherFloor b) => (a.Level == b.Level) ? (a.Index - b.Index) : (a.Level - b.Level));
		Dictionary<int, List<NetherFloor>> dictionary = new Dictionary<int, List<NetherFloor>>();
		foreach (NetherFloor floor in floors)
		{
			if (!dictionary.TryGetValue(floor.Level, out var value))
			{
				value = (dictionary[floor.Level] = new List<NetherFloor>());
			}
			value.Add(floor);
		}
		foreach (NetherFloor floor2 in floors)
		{
			foreach (long prevTemplateId in floor2.PrevTemplateIds)
			{
				NetherFloor netherFloor = null;
				foreach (NetherFloor floor3 in floors)
				{
					if (floor3.TemplateId == prevTemplateId && floor3.Level < floor2.Level && (netherFloor == null || floor3.Level > netherFloor.Level))
					{
						netherFloor = floor3;
					}
				}
				if (netherFloor != null)
				{
					floor2.Prev.Add(netherFloor);
				}
			}
		}
		NetherFloor netherFloor2 = null;
		if (curLevel >= 0 && dictionary.TryGetValue(curLevel, out var value2))
		{
			foreach (NetherFloor item in value2)
			{
				if (item.Index == curIndex)
				{
					netherFloor2 = item;
					break;
				}
			}
		}
		if (netherFloor2 == null)
		{
			foreach (NetherFloor floor4 in floors)
			{
				if (floor4.Prev.Count == 0)
				{
					netherFloor2 = floor4;
					break;
				}
			}
		}
		if (netherFloor2 == null)
		{
			bucket.OverlayText = "[Nether] route: no start node.";
			return;
		}
		netherFloor2.Best = 0L;
		foreach (NetherFloor floor5 in floors)
		{
			if (floor5.Level <= netherFloor2.Level)
			{
				continue;
			}
			long num = long.MinValue;
			NetherFloor netherFloor3 = null;
			foreach (NetherFloor item2 in floor5.Prev)
			{
				if (item2.Best != long.MinValue && item2.Best > num)
				{
					num = item2.Best;
					netherFloor3 = item2;
				}
			}
			if (netherFloor3 != null)
			{
				floor5.Best = num + (floor5.IsTarget ? 100000 : 0) + (floor5.IsSecondary ? 1 : 0);
				floor5.From = netherFloor3;
			}
		}
		NetherFloor netherFloor4 = null;
		foreach (NetherFloor floor6 in floors)
		{
			if (floor6.Best != long.MinValue && floor6.From != null && (netherFloor4 == null || floor6.Level > netherFloor4.Level || (floor6.Level == netherFloor4.Level && floor6.Best > netherFloor4.Best)))
			{
				netherFloor4 = floor6;
			}
		}
		List<NetherFloor> list2 = new List<NetherFloor>();
		NetherFloor netherFloor5 = netherFloor4;
		while (netherFloor5 != null && netherFloor5 != netherFloor2)
		{
			list2.Add(netherFloor5);
			netherFloor5 = netherFloor5.From;
		}
		list2.Reverse();
		if (list2.Count > 0)
		{
			bucket.NextStepLevel = list2[0].Level;
			bucket.NextStepIndex = list2[0].Index;
			bucket.NextStepType = list2[0].Type;
		}
		else
		{
			bucket.NextStepLevel = -1;
			bucket.NextStepIndex = -1;
			bucket.NextStepType = -1;
		}
		(int, int)[] array = new(int, int)[list2.Count];
		for (int i = 0; i < list2.Count; i++)
		{
			array[i] = (list2[i].Level, list2[i].Index);
		}
		bucket.RoutePath = array;
		Dictionary<NetherFloor, List<NetherFloor>> dictionary2 = new Dictionary<NetherFloor, List<NetherFloor>>();
		foreach (NetherFloor floor7 in floors)
		{
			foreach (NetherFloor item3 in floor7.Prev)
			{
				if (!dictionary2.TryGetValue(item3, out var value3))
				{
					value3 = (dictionary2[item3] = new List<NetherFloor>());
				}
				value3.Add(floor7);
			}
		}
		Dictionary<NetherFloor, long> dictionary3 = new Dictionary<NetherFloor, long>(floors.Count);
		Dictionary<long, long> dictionary4 = new Dictionary<long, long>(floors.Count);
		for (int num2 = floors.Count - 1; num2 >= 0; num2--)
		{
			NetherFloor netherFloor6 = floors[num2];
			long num3 = 0L;
			if (dictionary2.TryGetValue(netherFloor6, out var value4))
			{
				foreach (NetherFloor item4 in value4)
				{
					if (dictionary3.TryGetValue(item4, out var value5) && value5 > num3)
					{
						num3 = value5;
					}
				}
			}
			long value6 = (dictionary3[netherFloor6] = num3 + (netherFloor6.IsTarget ? 100000 : 0) + (netherFloor6.IsSecondary ? 1 : 0));
			dictionary4[GridKey(netherFloor6.Level, netherFloor6.Index)] = value6;
		}
		bucket.CellScore = dictionary4;
		BuildText(bucket, netherFloor2, list2, strongSoFar, erosion, maxLevel);
	}

	private static void BuildText(NetherMapBucket bucket, NetherFloor start, List<NetherFloor> path, int strongSoFar, int erosion, int maxLevel)
	{
		int num = 0;
		int num2 = 0;
		foreach (NetherFloor item in path)
		{
			if (item.IsTarget)
			{
				num++;
			}
			if (item.IsSecondary)
			{
				num2++;
			}
		}
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append((bucket.NetherId == 2) ? ((bucket.DifficultyLevel > 0) ? ("深渊-禁踏领域 (难度" + bucket.DifficultyLevel + ") · 最多强敌路线\n") : "深渊-禁踏领域 · 最多强敌路线\n") : "深渊 · 最多强敌路线\n");
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(4, 1, stringBuilder2);
		handler.AppendLiteral("当前 L");
		handler.AppendFormatted(start.Level);
		stringBuilder3.Append(ref handler);
		if (strongSoFar >= 0)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder4 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(6, 1, stringBuilder2);
			handler.AppendLiteral("\u3000已破强敌 ");
			handler.AppendFormatted(strongSoFar);
			stringBuilder4.Append(ref handler);
		}
		if (erosion >= 0)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder5 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(4, 1, stringBuilder2);
			handler.AppendLiteral("\u3000侵蚀 ");
			handler.AppendFormatted(erosion);
			stringBuilder5.Append(ref handler);
		}
		stringBuilder.Append('\n');
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder6 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(17, 3, stringBuilder2);
		handler.AppendLiteral("剩余可打强敌：");
		handler.AppendFormatted(num);
		handler.AppendLiteral("\u3000战斗：");
		handler.AppendFormatted(num2);
		handler.AppendLiteral("（到 L");
		handler.AppendFormatted(maxLevel);
		handler.AppendLiteral("）\n");
		stringBuilder6.Append(ref handler);
		if (path.Count > 0)
		{
			NetherFloor netherFloor = path[0];
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder7 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(14, 3, stringBuilder2);
			handler.AppendLiteral("下一步 → L");
			handler.AppendFormatted(netherFloor.Level);
			handler.AppendLiteral(" 第");
			handler.AppendFormatted(netherFloor.Index);
			handler.AppendLiteral("格 [");
			handler.AppendFormatted(TypeName(netherFloor.Type));
			handler.AppendLiteral("]\n");
			stringBuilder7.Append(ref handler);
		}
		stringBuilder.Append("路线 ");
		int num3 = 0;
		foreach (NetherFloor item2 in path)
		{
			if (num3++ >= 14)
			{
				stringBuilder.Append("…");
				break;
			}
			stringBuilder.Append(item2.IsTarget ? $"★{item2.Level}:{item2.Index} " : $"{item2.Level}:{item2.Index} ");
		}
		bucket.OverlayText = stringBuilder.ToString();
		if (!ConsoleEnabled)
		{
			return;
		}
		StringBuilder stringBuilder8 = new StringBuilder("[Nether] optimal route (max 强敌):\n");
		stringBuilder2 = stringBuilder8;
		StringBuilder stringBuilder9 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(42, 4, stringBuilder2);
		handler.AppendLiteral("  current L");
		handler.AppendFormatted(start.Level);
		handler.AppendLiteral(" idx");
		handler.AppendFormatted(start.Index);
		handler.AppendLiteral(", strong_so_far=");
		handler.AppendFormatted(strongSoFar);
		handler.AppendLiteral(", erosion=");
		handler.AppendFormatted(erosion);
		handler.AppendLiteral("\n");
		stringBuilder9.Append(ref handler);
		stringBuilder2 = stringBuilder8;
		StringBuilder stringBuilder10 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(29, 1, stringBuilder2);
		handler.AppendLiteral("  remaining target floors=");
		handler.AppendFormatted(num);
		handler.AppendLiteral("\n  ");
		stringBuilder10.Append(ref handler);
		foreach (NetherFloor item3 in path)
		{
			stringBuilder2 = stringBuilder8;
			StringBuilder stringBuilder11 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(5, 3, stringBuilder2);
			handler.AppendLiteral("L");
			handler.AppendFormatted(item3.Level);
			handler.AppendLiteral(":");
			handler.AppendFormatted(item3.Index);
			handler.AppendFormatted(item3.IsTarget ? ("[" + TypeName(item3.Type) + "]") : "");
			handler.AppendLiteral(" > ");
			stringBuilder11.Append(ref handler);
		}
		Plugin.LogBoth(stringBuilder8.ToString());
	}

	public static string TypeName(int t)
	{
		return t switch
		{
			1 => "战斗", 
			2 => "首领", 
			3 => "强敌", 
			4 => "事件", 
			5 => "回复", 
			6 => "商店", 
			7 => "宝箱", 
			8 => "起点", 
			9 => "轮盘", 
			10 => "贪婪祭坛", 
			_ => $"类型{t}", 
		};
	}

	private static object Nav(object o, params string[] keys)
	{
		foreach (string key in keys)
		{
			if (o is Dictionary<string, object> dictionary && dictionary.TryGetValue(key, out var value))
			{
				o = value;
				continue;
			}
			return null;
		}
		return o;
	}

	private static long AsLong(Dictionary<string, object> m, string k)
	{
		if (m != null && m.TryGetValue(k, out var value) && value is long)
		{
			return (long)value;
		}
		return 0L;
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
		if (obj is int num)
		{
			return num;
		}
		return 0L;
	}

	private static int IndexOf(byte[] hay, string needleStr)
	{
		byte[] bytes = Encoding.ASCII.GetBytes(needleStr);
		for (int i = 0; i <= hay.Length - bytes.Length; i++)
		{
			bool flag = true;
			for (int j = 0; j < bytes.Length; j++)
			{
				if (hay[i + j] != bytes[j])
				{
					flag = false;
					break;
				}
			}
			if (flag)
			{
				return i;
			}
		}
		return -1;
	}
}
