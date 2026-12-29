using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppSystem;
using Il2CppSystem.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;
using Type = Il2CppSystem.Type;

using Array = System.Array;
using DateTime = System.DateTime;
using Environment = System.Environment;
using GC = System.GC;
namespace AbyssSniff.Patches;

public static class HookProfiler
{
	public enum P
	{
		DpsDamage,
		DpsIcon,
		DefTotal,
		DefTaken,
		CritProb,
		CritDmg,
		CritCalc,
		DmgBoost,
		AccApply,
		OverlayGui,
		AutoScan,
		SweepButton,
		SweepTmp,
		SweepText,
		SweepOther,
		COUNT
	}

	private static readonly string[] Names = new string[15]
	{
		"DpsDamage", "DpsIcon", "DefTotal", "DefTaken", "CritProb", "CritDmg", "CritCalc", "DmgBoost", "AccApply", "OverlayGUI",
		"AutoScan", "Sweep:Button", "Sweep:TMP", "Sweep:Text", "Sweep:Other"
	};

	private static readonly string LogPath = Plugin.DataPath("perf_probe.log");

	private static readonly string OffMarker = Plugin.DataPath("PROF_OFF");

	private const double WindowSec = 30.0;

	public static volatile bool Enabled = true;

	private static readonly long[] _calls = new long[15];

	private static readonly long[] _ticks = new long[15];

	private static readonly long[] _elems = new long[15];

	private static readonly long[] _elemMax = new long[15];

	private static int _frames;

	private static double _windowStart = -1.0;

	private static readonly double TickMs = 1000.0 / (double)Stopwatch.Frequency;

	private static int _gc0;

	private static int _gc1;

	private static int _gc2;

	public static long T0()
	{
		if (!Enabled)
		{
			return 0L;
		}
		return Stopwatch.GetTimestamp();
	}

	public static void Add(P slot, long t0)
	{
		if (t0 != 0L)
		{
			_calls[(int)slot]++;
			_ticks[(int)slot] += Stopwatch.GetTimestamp() - t0;
		}
	}

	public static Il2CppReferenceArray<Object> Sweep(Type t)
	{
		if (!Enabled)
		{
			return Resources.FindObjectsOfTypeAll(t);
		}
		long timestamp = Stopwatch.GetTimestamp();
		Il2CppReferenceArray<Object> val = Resources.FindObjectsOfTypeAll(t);
		long num = Stopwatch.GetTimestamp() - timestamp;
		int num2 = 0;
		try
		{
			if (val != null)
			{
				num2 = ((Il2CppArrayBase<Object>)(object)val).Length;
			}
		}
		catch
		{
		}
		int num3 = (int)SlotOf(t);
		_calls[num3]++;
		_ticks[num3] += num;
		_elems[num3] += num2;
		if (num2 > _elemMax[num3])
		{
			_elemMax[num3] = num2;
		}
		return val;
	}

	private static P SlotOf(Type t)
	{
		try
		{
			switch ((t != null) ? ((MemberInfo)t).Name : null)
			{
			case "Button":
				return P.SweepButton;
			case "TMP_Text":
				return P.SweepTmp;
			case "Text":
				return P.SweepText;
			}
		}
		catch
		{
		}
		return P.SweepOther;
	}

	public static void Tick()
	{
		if (!Enabled)
		{
			return;
		}
		_frames++;
		double num = Time.realtimeSinceStartup;
		if (_windowStart < 0.0)
		{
			_windowStart = num;
			Snapshot();
		}
		else if (!(num - _windowStart < 30.0))
		{
			try
			{
				Report(num - _windowStart);
			}
			catch
			{
			}
			_windowStart = num;
		}
	}

	private static void Snapshot()
	{
		_gc0 = GC.CollectionCount(0);
		_gc1 = GC.CollectionCount(1);
		_gc2 = GC.CollectionCount(2);
	}

	private static void Report(double w)
	{
		StringBuilder stringBuilder = new StringBuilder(512);
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(22, 3, stringBuilder2);
		handler.AppendLiteral("[Prof] ");
		handler.AppendFormatted(w, "0.0");
		handler.AppendLiteral("s frames=");
		handler.AppendFormatted(_frames);
		handler.AppendLiteral(" (");
		handler.AppendFormatted((double)_frames / w, "0.0");
		handler.AppendLiteral("fps)");
		stringBuilder3.Append(ref handler);
		bool flag = false;
		for (int i = 0; i < 15; i++)
		{
			if (_calls[i] != 0L)
			{
				flag = true;
				double num = (double)_ticks[i] * TickMs;
				double value = num / w;
				double value2 = num * 1000.0 / (double)_calls[i];
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder4 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(16, 4, stringBuilder2);
				handler.AppendLiteral(" | ");
				handler.AppendFormatted(Names[i]);
				handler.AppendLiteral(" ");
				handler.AppendFormatted((double)_calls[i] / w, "0.#");
				handler.AppendLiteral("/s ");
				handler.AppendFormatted(value, "0.0");
				handler.AppendLiteral("ms/s (");
				handler.AppendFormatted(value2, "0.#");
				handler.AppendLiteral("µs)");
				stringBuilder4.Append(ref handler);
				if (_elems[i] > 0)
				{
					stringBuilder2 = stringBuilder;
					StringBuilder stringBuilder5 = stringBuilder2;
					handler = new StringBuilder.AppendInterpolatedStringHandler(9, 2, stringBuilder2);
					handler.AppendLiteral(" len~");
					handler.AppendFormatted(_elems[i] / _calls[i]);
					handler.AppendLiteral("/max");
					handler.AppendFormatted(_elemMax[i]);
					stringBuilder5.Append(ref handler);
				}
			}
		}
		long value3 = GC.GetTotalMemory(forceFullCollection: false) / 1048576;
		int num2 = GC.CollectionCount(0);
		int num3 = GC.CollectionCount(1);
		int num4 = GC.CollectionCount(2);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder6 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(20, 4, stringBuilder2);
		handler.AppendLiteral(" | GC ");
		handler.AppendFormatted(value3);
		handler.AppendLiteral("MB g0+");
		handler.AppendFormatted(num2 - _gc0);
		handler.AppendLiteral(" g1+");
		handler.AppendFormatted(num3 - _gc1);
		handler.AppendLiteral(" g2+");
		handler.AppendFormatted(num4 - _gc2);
		stringBuilder6.Append(ref handler);
		_gc0 = num2;
		_gc1 = num3;
		_gc2 = num4;
		try
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder7 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(33, 3, stringBuilder2);
			handler.AppendLiteral(" | state buckets=");
			handler.AppendFormatted(DpsProbePatch.BucketCount);
			handler.AppendLiteral(" icons=");
			handler.AppendFormatted(DpsProbePatch.IconCount);
			handler.AppendLiteral(" defLast=");
			handler.AppendFormatted(DefenceProbePatch.LastCount);
			stringBuilder7.Append(ref handler);
		}
		catch
		{
		}
		Array.Clear(_calls, 0, _calls.Length);
		Array.Clear(_ticks, 0, _ticks.Length);
		Array.Clear(_elems, 0, _elems.Length);
		Array.Clear(_elemMax, 0, _elemMax.Length);
		_frames = 0;
		if (!flag)
		{
			return;
		}
		string text = stringBuilder.ToString();
		try
		{
			Plugin.Log.LogWarning((object)text);
		}
		catch
		{
		}
		if (!Plugin.FileLogEnabled)
		{
			return;
		}
		try
		{
			File.AppendAllText(LogPath, $"[{DateTime.Now:HH:mm:ss}] {text}{Environment.NewLine}");
		}
		catch
		{
		}
	}

	public static void PollMarker()
	{
		bool flag = File.Exists(OffMarker);
		if (flag == !Enabled)
		{
			return;
		}
		Enabled = !flag;
		try
		{
			Plugin.WarnBoth($"[Prof] 效能量測 {(Enabled ? "ON" : "OFF")}（{OffMarker} {(flag ? "出現" : "移除")}）");
		}
		catch
		{
		}
	}
}
