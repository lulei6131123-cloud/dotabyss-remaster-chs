namespace AbyssSniff.Patches.Optional;

public sealed class OptionalCombatPatchesConfig
{
	public bool buff_bug_fix { get; set; } = false;

	public bool revive_start_buff_restore { get; set; } = false;
}

public static class OptionalCombatPatchesPort
{
	public static void Initialize(OptionalCombatPatchesConfig config)
	{
		config ??= new OptionalCombatPatchesConfig();
		Plugin.LogBoth($"[OptionalCombatPort] buff_bug_fix={(config.buff_bug_fix ? "ON" : "OFF")}, revive_start_buff_restore={(config.revive_start_buff_restore ? "ON" : "OFF")}");
		if (config.buff_bug_fix)
		{
			BuffBugFixPatch.Initialize();
		}
		if (config.revive_start_buff_restore)
		{
			ReviveStartBuffRestorePatch.Initialize();
		}
	}
}
