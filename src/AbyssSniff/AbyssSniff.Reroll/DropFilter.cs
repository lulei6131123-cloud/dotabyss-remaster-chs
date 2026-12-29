namespace AbyssSniff.Reroll;

public class DropFilter
{
	public int? content_type { get; set; }

	public int? content_id { get; set; }

	public int? min_amount { get; set; }

	public int? is_rare_drop { get; set; }

	public int? min_rarity_level { get; set; }

	public int? min_count { get; set; }

	public string comment { get; set; }
}
