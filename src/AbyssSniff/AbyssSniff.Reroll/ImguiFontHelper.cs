using System;
using UnityEngine;

using Object = UnityEngine.Object;

namespace AbyssSniff.Reroll;

public static class ImguiFontHelper
{
	private static Font _font;

	private static bool _attempted;

	public static Font GetOrCreateFont()
	{
		if (_attempted)
		{
			return _font;
		}
		_attempted = true;
		try
		{
			_font = Font.CreateDynamicFontFromOSFont(new string[3] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei" }, 14);
			if ((Object)_font != (Object)null)
			{
				((Object)_font).hideFlags = (HideFlags)61;
			}
		}
		catch (Exception)
		{
			_font = null;
		}
		return _font;
	}

	public static void ApplyFont(params GUIStyle[] styles)
	{
		if (styles == null || styles.Length == 0)
		{
			return;
		}
		Font font = GetOrCreateFont();
		if ((Object)font == (Object)null)
		{
			return;
		}
		foreach (GUIStyle style in styles)
		{
			if (style != null)
			{
				style.font = font;
			}
		}
	}
}
