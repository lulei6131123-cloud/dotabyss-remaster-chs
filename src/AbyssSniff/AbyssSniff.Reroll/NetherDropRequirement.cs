using System.Collections.Generic;

namespace AbyssSniff.Reroll;

public class NetherDropRequirement
{
	public List<int> content_ids { get; set; } = new List<int>();


	public List<int> require_any_of { get; set; } = new List<int>();


	public List<int> require_all_content_ids { get; set; } = new List<int>();


	public int min_total { get; set; } = 1;


	public bool count_amount { get; set; } = true;


	public string comment { get; set; }
}
