using System.Collections.Generic;

namespace AbyssSniff.Reroll;

public class QuestDropTarget
{
	public int quest_id { get; set; }

	public int? quest_type { get; set; }

	public List<DropFilter> desired_drops { get; set; } = new List<DropFilter>();


	public string comment { get; set; }
}
