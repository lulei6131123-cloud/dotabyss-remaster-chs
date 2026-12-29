using System.Collections.Generic;

namespace AbyssSniff.Reroll;

public sealed class Nether2Config
{
	public bool enabled_default { get; set; } = true;

	public int preferred_difficulty { get; set; } = 0;

	public int min_reroll_floor { get; set; } = 0;

	public List<int> reroll_only_floor_types { get; set; } = new List<int> { 3, 2 };

	public int gold_min_rarity { get; set; } = 3;

	public int red_min_rarity { get; set; } = 4;

	public bool autopath_enabled { get; set; } = true;

	public List<int> strong_floor_types { get; set; } = new List<int> { 3 };

	public List<int> secondary_floor_types { get; set; } = new List<int> { 1, 4 };

	public string autobuff_mode { get; set; } = "on";

	public int safe_code_cap { get; set; } = 5;

	public int buff_purple_first_until_erosion { get; set; } = 50;

	public bool buff_allow_code_140024 { get; set; } = false;

	public List<int> buff_block_code_ids { get; set; } = new List<int>();

	public int checkpoint_override_floor { get; set; } = 10;

	public List<NetherRule> rules { get; set; } = new List<NetherRule>();

	public static Nether2Config CreateDefault()
	{
		Nether2Config nether2Config = new Nether2Config();
		List<int> rank6BagIds = new List<int>();
		for (int id = 210421; id <= 210428; id++)
		{
			rank6BagIds.Add(id);
		}
		for (int id2 = 210431; id2 <= 210438; id2++)
		{
			rank6BagIds.Add(id2);
		}
		nether2Config.rules = new List<NetherRule>
		{
			new NetherRule
			{
				floor_min = 1,
				floor_max = 30,
				floor_types = new List<int> { 3, 2 },
				pass_gold_count = 0,
				pass_red_count = 0,
				reroll_attempt_cap = 0,
				equip_content_type = 31,
				comment = "新深渊默认：强敌/首领掉 Rank6 金袋/红袋",
				pass_requirements = new List<NetherDropRequirement>
				{
					new NetherDropRequirement
					{
						content_ids = rank6BagIds,
						min_total = 1,
						count_amount = true,
						comment = "Rank6 金/红袋"
					}
				}
			}
		};
		return nether2Config;
	}
}

public sealed class NetherDomainProfile
{
	public int NetherId { get; }

	public bool EnabledDefault { get; }

	public int MinRerollFloor { get; }

	public IReadOnlyList<int> RerollOnlyFloorTypes { get; }

	public int GoldMinRarity { get; }

	public int RedMinRarity { get; }

	public bool AutopathEnabled { get; }

	public IReadOnlyList<int> StrongFloorTypes { get; }

	public IReadOnlyList<int> SecondaryFloorTypes { get; }

	public string AutobuffMode { get; }

	public int SafeCodeCap { get; }

	public int PurpleFirstErosionLimit { get; }

	public bool BuffAllowCode140024 { get; }

	public IReadOnlyList<int> BlockedCodeIds { get; }

	public int CheckpointOverrideFloor { get; }

	public IReadOnlyList<NetherRule> Rules { get; }

	public int PreferredDifficulty { get; }

	private NetherDomainProfile(int netherId, bool enabledDefault, int minRerollFloor, IReadOnlyList<int> rerollOnlyFloorTypes, int goldMinRarity, int redMinRarity, bool autopathEnabled, IReadOnlyList<int> strongFloorTypes, IReadOnlyList<int> secondaryFloorTypes, string autobuffMode, int safeCodeCap, int purpleFirstErosionLimit, bool buffAllowCode140024, IReadOnlyList<int> blockedCodeIds, int checkpointOverrideFloor, IReadOnlyList<NetherRule> rules, int preferredDifficulty)
	{
		NetherId = netherId;
		EnabledDefault = enabledDefault;
		MinRerollFloor = minRerollFloor;
		RerollOnlyFloorTypes = rerollOnlyFloorTypes ?? System.Array.Empty<int>();
		GoldMinRarity = goldMinRarity;
		RedMinRarity = redMinRarity;
		AutopathEnabled = autopathEnabled;
		StrongFloorTypes = strongFloorTypes ?? System.Array.Empty<int>();
		SecondaryFloorTypes = secondaryFloorTypes ?? System.Array.Empty<int>();
		AutobuffMode = autobuffMode ?? "off";
		SafeCodeCap = safeCodeCap;
		PurpleFirstErosionLimit = purpleFirstErosionLimit;
		BuffAllowCode140024 = buffAllowCode140024;
		BlockedCodeIds = blockedCodeIds ?? System.Array.Empty<int>();
		CheckpointOverrideFloor = checkpointOverrideFloor;
		Rules = rules ?? System.Array.Empty<NetherRule>();
		PreferredDifficulty = preferredDifficulty;
	}

	internal static NetherDomainProfile FromNether1(RerollConfig config)
	{
		return new NetherDomainProfile(1, true, config.nether_min_reroll_floor, config.nether_reroll_only_floor_types, config.nether_gold_min_rarity, config.nether_red_min_rarity, config.nether_autopath_enabled, config.nether_strong_floor_types, config.nether_secondary_floor_types, config.nether_autobuff_mode, config.nether_safe_code_cap, config.nether_buff_purple_first_until_erosion, false, config.nether_buff_block_code_ids, config.nether_checkpoint_override_floor, config.nether_rules, 0);
	}

	internal static NetherDomainProfile FromNether2(Nether2Config config)
	{
		return new NetherDomainProfile(2, config.enabled_default, config.min_reroll_floor, config.reroll_only_floor_types, config.gold_min_rarity, config.red_min_rarity, config.autopath_enabled, config.strong_floor_types, config.secondary_floor_types, config.autobuff_mode, config.safe_code_cap, config.buff_purple_first_until_erosion, config.buff_allow_code_140024, config.buff_block_code_ids, config.checkpoint_override_floor, config.rules, config.preferred_difficulty);
	}
}
