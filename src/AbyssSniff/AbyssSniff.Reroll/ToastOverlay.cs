using UnityEngine;

namespace AbyssSniff.Reroll;

public static class ToastOverlay
{
	private const float Lifetime = 2.5f;

	private static string _message;

	private static float _hideAt;

	private static GUIStyle _style;

	private static Texture2D _background;

	public static void Show(string message)
	{
		_message = message;
		_hideAt = Time.unscaledTime + 2.5f;
	}

	public static void OnGUI()
	{
		//IL_00d5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ee: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f8: Unknown result type (might be due to invalid IL or missing references)
		//IL_0103: Unknown result type (might be due to invalid IL or missing references)
		//IL_0020: Unknown result type (might be due to invalid IL or missing references)
		//IL_0025: Unknown result type (might be due to invalid IL or missing references)
		//IL_002c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0034: Unknown result type (might be due to invalid IL or missing references)
		//IL_003b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0047: Expected O, but got Unknown
		//IL_0051: Unknown result type (might be due to invalid IL or missing references)
		//IL_005f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0069: Expected O, but got Unknown
		//IL_0070: Unknown result type (might be due to invalid IL or missing references)
		if (!string.IsNullOrEmpty(_message) && !(Time.unscaledTime >= _hideAt))
		{
			if (_style == null)
			{
				_style = new GUIStyle
				{
					alignment = (TextAnchor)4,
					fontSize = 22,
					fontStyle = (FontStyle)1,
					wordWrap = false
				};
				_style.normal.textColor = Color.white;
				ImguiFontHelper.ApplyFont(_style);
				_background = new Texture2D(1, 1, (TextureFormat)4, false);
				_background.SetPixel(0, 0, Color.white);
				_background.Apply();
				((Object)_background).hideFlags = (HideFlags)61;
			}
			float num = Mathf.Min(460f, (float)Screen.width - 32f);
			float num2 = ((float)Screen.width - num) * 0.5f;
			float num3 = Mathf.Max(28f, (float)Screen.height * 0.12f);
			Rect val = new Rect(num2, num3, num, 56f);
			GUI.color = new Color(0.04f, 0.04f, 0.04f, 0.88f);
			GUI.DrawTexture(val, (Texture)(object)_background);
			GUI.color = Color.white;
			GUI.Label(val, _message, _style);
		}
	}
}
