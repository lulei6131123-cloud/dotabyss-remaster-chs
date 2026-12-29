using System.Collections.Generic;

namespace AbyssSniff.Reroll;

public sealed class NetherFloor
{
	public long Id;

	public long TemplateId;

	public int Level;

	public int Index;

	public bool Hidden;

	public List<long> PrevTemplateIds = new List<long>();

	public int Type = -1;

	public bool IsTarget;

	public bool IsSecondary;

	public readonly List<NetherFloor> Prev = new List<NetherFloor>();

	public long Best = long.MinValue;

	public NetherFloor From;
}
