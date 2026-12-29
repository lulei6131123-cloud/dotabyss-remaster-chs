using AbyssSniff.Patches.Optional;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using BepInEx.Core.Logging.Interpolation;
using BepInEx.Logging;

namespace AbyssSniff.Reroll;

public class RerollConfig
{
	private static readonly JsonSerializerOptions ReadableJsonOptions = new JsonSerializerOptions
	{
		WriteIndented = true,
		Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
	};

	public bool enabled { get; set; }

	public string mode { get; set; } = "log";


	public bool update_check_enabled { get; set; } = false;

	public bool diagnostic_log_enabled { get; set; } = false;


	public bool console_log_enabled { get; set; } = true;


	public string match_mode { get; set; } = "any";


	public int restart_delay_sec { get; set; } = 30;


	public int weapon_content_type { get; set; } = 31;


	public int min_weapon_rarity { get; set; } = 3;


	public bool require_rare_equip { get; set; }

	public int rare_equip_min_rarity { get; set; } = 4;


	public int exploration_min_rarity { get; set; } = 4;


	public string exploration_reroll_mode { get; set; } = "defeat";


	public float exploration_defeat_delay_sec { get; set; } = 10f;


	public float exploration_defeat_resume_delay_sec { get; set; } = 20f;


	public float exploration_defeat_ready_settle_sec { get; set; } = 4f;


	public float exploration_retry_settle_sec { get; set; } = 3f;


	public bool stamina_guard_enabled { get; set; } = true;


	public bool clear_reentry_via_retry_call { get; set; } = true;


	public float clear_reentry_settle_sec { get; set; } = 5f;


	public bool exploration_forge_full_clear { get; set; } = true;


	public bool auto_play { get; set; } = true;


	public List<string> auto_click_labels { get; set; } = new List<string>();


	public List<string> center_click_labels { get; set; } = new List<string>();


	public float auto_click_delay_sec { get; set; } = 1.5f;


	public float idle_center_click_sec { get; set; } = 2.5f;


	public float center_click_y_frac { get; set; } = 0.42f;


	public bool skip_cached_after_reload { get; set; } = true;


	public float reload_delay_sec { get; set; } = 7f;


	public float nether_return_delay_sec { get; set; } = 2f;


	public float post_reload_grace_sec { get; set; } = 5f;


	public float error_slow_click_sec { get; set; } = 10f;


	public float error_slow_window_sec { get; set; } = 30f;


	public string disaster_reroll_mode { get; set; } = "retreat";


	public float disaster_retreat_delay_sec { get; set; } = 8f;


	public List<DropFilter> disaster_desired_drops { get; set; } = new List<DropFilter>();


	public List<int> chapter_disaster_quest_ids { get; set; } = new List<int> { 7106, 7206 };


	public List<int> chapter_disaster_pass_content_ids { get; set; } = new List<int> { 40010340, 40010440, 40010540 };


	public List<int> event_disaster_quest_ids { get; set; } = new List<int>();


	public List<DropFilter> event_disaster_desired_drops { get; set; } = new List<DropFilter>();


	public bool nether_route_overlay { get; set; } = true;


	public bool nether_route_console { get; set; } = true;


	public List<int> nether_strong_floor_types { get; set; } = new List<int> { 3 };


	public List<int> nether_reroll_only_floor_types { get; set; } = new List<int> { 3, 2 };


	public int nether_gold_min_rarity { get; set; } = 3;


	public int nether_red_min_rarity { get; set; } = 4;


	public int nether_min_reroll_floor { get; set; } = 40;


	public List<NetherRule> nether_rules { get; set; } = new List<NetherRule>();


	public List<int> nether_secondary_floor_types { get; set; } = new List<int> { 1 };


	public bool nether_autopath_enabled { get; set; }

	public float nether_autopath_settle_sec { get; set; } = 2f;


	public string nether_autobuff_mode { get; set; } = "log";


	public int nether_safe_code_cap { get; set; } = 5;


	public bool nether_buff_lease_first { get; set; } = true;


	public bool nether_buff_purple_needs_safe_lead { get; set; } = true;


	public int nether_buff_safe_lead_required { get; set; } = 5;


	public bool nether_buff_build_safe_lead_for_purple { get; set; } = true;


	public int nether_buff_purple_first_until_erosion { get; set; } = 50;


	public bool nether_buff_balance_rush_impact { get; set; } = true;


	public List<int> nether_buff_block_code_ids { get; set; } = new List<int> { 40024 };


	public List<int> nether_buff_colour_priority_anti { get; set; } = new List<int> { 4, 1, 2, 3 };


	public List<int> nether_buff_colour_priority_no_anti { get; set; } = new List<int> { 3, 4, 1, 2 };


	public bool nether_auto_next { get; set; } = true;


	public int nether_checkpoint_override_floor { get; set; } = 10;


	public bool force_chain_auto_enabled { get; set; }

	public float force_chain_min_mana { get; set; } = 4f;


	public bool force_chain_require_full_chain { get; set; } = true;


	public int force_chain_min_chain_num { get; set; }

	public float force_chain_cooldown_sec { get; set; } = 3f;


	public List<string> force_chain_allow_names { get; set; } = new List<string> { "情熱のマナクリスタル", "衝撃のマナクリスタル" };


	public List<DropFilter> desired_drops { get; set; } = new List<DropFilter>();


	public List<QuestDropTarget> quest_drop_targets { get; set; } = new List<QuestDropTarget>();


	public OptionalCombatPatchesConfig optional_combat_patches { get; set; } = new OptionalCombatPatchesConfig();

	public Nether2Config nether2 { get; set; }

	public static RerollConfig Load()
	{
		//IL_00c7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00cd: Expected O, but got Unknown
		string text = Path.Combine(Plugin.PluginDir, "reroll_config.json");
		if (!File.Exists(text))
		{
			RerollConfig obj = new RerollConfig
			{
				enabled = false,
				mode = "log",
				match_mode = "any",
				desired_drops = new List<DropFilter>
				{
					new DropFilter
					{
						content_type = 31,
						comment = "任意武器（content_type=31）"
					},
					new DropFilter
					{
						content_type = 165,
						min_amount = 50,
						comment = "金币 >= 50"
					}
				}
			};
			if (obj.nether2 == null)
			{
				obj.nether2 = Nether2Config.CreateDefault();
			}
			string contents = JsonSerializer.Serialize(obj, ReadableJsonOptions);
			Directory.CreateDirectory(Path.GetDirectoryName(text));
			File.WriteAllText(text, contents);
			ManualLogSource log = Plugin.Log;
			bool flag = default(bool);
			BepInExInfoLogInterpolatedStringHandler val = new BepInExInfoLogInterpolatedStringHandler(36, 1, out flag);
			if (flag)
			{
				((BepInExLogInterpolatedStringHandler)val).AppendLiteral("[Reroll] Default config created at: ");
				((BepInExLogInterpolatedStringHandler)val).AppendFormatted<string>(text);
			}
			log.LogInfo(val);
			return obj;
		}
		RerollConfig rerollConfig = JsonSerializer.Deserialize<RerollConfig>(File.ReadAllText(text));
		if (rerollConfig != null && rerollConfig.nether2 == null)
		{
			rerollConfig.nether2 = Nether2Config.CreateDefault();
		}
		return rerollConfig;
	}

	public NetherDomainProfile GetNetherProfile(int netherId)
	{
		if (netherId == 1)
		{
			return NetherDomainProfile.FromNether1(this);
		}
		if (netherId == 2)
		{
			return NetherDomainProfile.FromNether2(nether2 ?? Nether2Config.CreateDefault());
		}
		return null;
	}
}
