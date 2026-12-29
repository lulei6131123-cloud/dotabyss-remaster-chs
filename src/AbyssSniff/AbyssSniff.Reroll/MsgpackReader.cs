using System;
using System.Collections.Generic;
using System.Text;

namespace AbyssSniff.Reroll;

public sealed class MsgpackReader
{
	private readonly byte[] _b;

	private int _i;

	public MsgpackReader(byte[] data)
	{
		_b = data;
		_i = 0;
	}

	public object Read()
	{
		return ReadValue();
	}

	public List<List<object>> ExtractTableRows(string tableName)
	{
		_i = 0;
		byte b = _b[_i++];
		int num;
		if (b >= 128 && b <= 143)
		{
			num = b & 0xF;
		}
		else
		{
			switch (b)
			{
			case 222:
				num = (_b[_i] << 8) | _b[_i + 1];
				_i += 2;
				break;
			case 223:
				num = (int)ReadUInt(4);
				break;
			default:
				return null;
			}
		}
		for (int i = 0; i < num; i++)
		{
			if (ReadValue() as string == tableName)
			{
				if (!(ReadValue() is List<object> list))
				{
					return null;
				}
				List<List<object>> list2 = new List<List<object>>(list.Count);
				{
					foreach (object item2 in list)
					{
						if (item2 is List<object> item)
						{
							list2.Add(item);
						}
					}
					return list2;
				}
			}
			Skip();
		}
		return null;
	}

	private object ReadValue()
	{
		byte b = _b[_i++];
		if (b <= 127)
		{
			return (long)b;
		}
		if (b >= 224)
		{
			return (long)(sbyte)b;
		}
		if (b >= 128 && b <= 143)
		{
			return ReadMap(b & 0xF);
		}
		if (b >= 144 && b <= 159)
		{
			return ReadArray(b & 0xF);
		}
		if (b >= 160 && b <= 191)
		{
			return ReadStr(b & 0x1F);
		}
		switch (b)
		{
		case 192:
			return null;
		case 194:
			return false;
		case 195:
			return true;
		case 204:
			return (long)_b[_i++];
		case 205:
			return (long)ReadUInt(2);
		case 206:
			return (long)ReadUInt(4);
		case 207:
			return (long)ReadUInt(8);
		case 208:
			return (long)(sbyte)_b[_i++];
		case 209:
			return (long)(short)ReadUInt(2);
		case 210:
			return (long)(int)ReadUInt(4);
		case 211:
			return (long)ReadUInt(8);
		case 202:
			return (double)BitConverter.ToSingle(Be(4), 0);
		case 203:
			return BitConverter.ToDouble(Be(8), 0);
		case 217:
			return ReadStr(_b[_i++]);
		case 218:
		{
			int n6 = (int)ReadUInt(2);
			return ReadStr(n6);
		}
		case 219:
		{
			int n5 = (int)ReadUInt(4);
			return ReadStr(n5);
		}
		case 220:
		{
			int n4 = (int)ReadUInt(2);
			return ReadArray(n4);
		}
		case 221:
		{
			int n3 = (int)ReadUInt(4);
			return ReadArray(n3);
		}
		case 222:
		{
			int n2 = (int)ReadUInt(2);
			return ReadMap(n2);
		}
		case 223:
		{
			int n = (int)ReadUInt(4);
			return ReadMap(n);
		}
		case 196:
		{
			int num3 = _b[_i++];
			_i += num3;
			return null;
		}
		case 197:
		{
			int num2 = (int)ReadUInt(2);
			_i += num2;
			return null;
		}
		case 198:
		{
			int num = (int)ReadUInt(4);
			_i += num;
			return null;
		}
		default:
			throw new FormatException($"msgpack byte 0x{b:X2} @ {_i - 1}");
		}
	}

	private void Skip()
	{
		byte b = _b[_i++];
		if (b <= 127 || b >= 224)
		{
			return;
		}
		if (b >= 128 && b <= 143)
		{
			SkipMap(b & 0xF);
			return;
		}
		if (b >= 144 && b <= 159)
		{
			SkipArray(b & 0xF);
			return;
		}
		if (b >= 160 && b <= 191)
		{
			_i += b & 0x1F;
			return;
		}
		switch (b)
		{
		case 192:
		case 194:
		case 195:
			break;
		case 204:
		case 208:
			_i++;
			break;
		case 205:
		case 209:
			_i += 2;
			break;
		case 202:
		case 206:
		case 210:
			_i += 4;
			break;
		case 203:
		case 207:
		case 211:
			_i += 8;
			break;
		case 217:
			_i += _b[_i] + 1;
			break;
		case 218:
		{
			int num4 = (int)ReadUInt(2);
			_i += num4;
			break;
		}
		case 219:
		{
			int num3 = (int)ReadUInt(4);
			_i += num3;
			break;
		}
		case 220:
		{
			int n4 = (int)ReadUInt(2);
			SkipArray(n4);
			break;
		}
		case 221:
		{
			int n3 = (int)ReadUInt(4);
			SkipArray(n3);
			break;
		}
		case 222:
		{
			int n2 = (int)ReadUInt(2);
			SkipMap(n2);
			break;
		}
		case 223:
		{
			int n = (int)ReadUInt(4);
			SkipMap(n);
			break;
		}
		case 196:
			_i += _b[_i] + 1;
			break;
		case 197:
		{
			int num2 = (int)ReadUInt(2);
			_i += num2;
			break;
		}
		case 198:
		{
			int num = (int)ReadUInt(4);
			_i += num;
			break;
		}
		default:
			throw new FormatException($"msgpack skip 0x{b:X2} @ {_i - 1}");
		}
	}

	private void SkipArray(int n)
	{
		for (int i = 0; i < n; i++)
		{
			Skip();
		}
	}

	private void SkipMap(int n)
	{
		for (int i = 0; i < n; i++)
		{
			Skip();
			Skip();
		}
	}

	private Dictionary<string, object> ReadMap(int n)
	{
		Dictionary<string, object> dictionary = new Dictionary<string, object>(n);
		for (int i = 0; i < n; i++)
		{
			object obj = ReadValue();
			object value = ReadValue();
			dictionary[obj?.ToString() ?? ""] = value;
		}
		return dictionary;
	}

	private List<object> ReadArray(int n)
	{
		List<object> list = new List<object>(n);
		for (int i = 0; i < n; i++)
		{
			list.Add(ReadValue());
		}
		return list;
	}

	private string ReadStr(int n)
	{
		string @string = Encoding.UTF8.GetString(_b, _i, n);
		_i += n;
		return @string;
	}

	private ulong ReadUInt(int bytes)
	{
		ulong num = 0uL;
		for (int i = 0; i < bytes; i++)
		{
			num = (num << 8) | _b[_i++];
		}
		return num;
	}

	private byte[] Be(int bytes)
	{
		byte[] array = new byte[bytes];
		Array.Copy(_b, _i, array, 0, bytes);
		_i += bytes;
		if (BitConverter.IsLittleEndian)
		{
			Array.Reverse(array);
		}
		return array;
	}
}
