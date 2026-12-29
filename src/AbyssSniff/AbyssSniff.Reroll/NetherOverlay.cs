using System;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

using Object = UnityEngine.Object;
namespace AbyssSniff.Reroll;

public sealed class NetherOverlay : MonoBehaviour
{
	private static NetherOverlay _instance;

	private static GUIStyle _style;

	public NetherOverlay(IntPtr ptr)
		: base(ptr)
	{
	}

	public static void Ensure()
	{
		//IL_0018: Unknown result type (might be due to invalid IL or missing references)
		//IL_001d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0023: Expected O, but got Unknown
		//IL_0023: Unknown result type (might be due to invalid IL or missing references)
		if (!((Object)(object)_instance != (Object)null))
		{
			ClassInjector.RegisterTypeInIl2Cpp<NetherOverlay>();
			GameObject val = new GameObject("AbyssSniff_NetherOverlay");
			Object.DontDestroyOnLoad((Object)val);
			((Object)val).hideFlags = (HideFlags)61;
			_instance = val.AddComponent<NetherOverlay>();
			Plugin.LogBoth("[Nether] Overlay created.");
		}
	}

	public void OnGUI()
	{
		if (!RerollToggles.RouteOverlay)
		{
			return;
		}
		string overlayText = NetherRoute.OverlayText;
		if (NetherRoute.OverlayEnabled && !string.IsNullOrEmpty(overlayText))
		{
			if (_style == null)
			{
				_style = new GUIStyle
				{
					fontSize = 16,
					richText = true,
					wordWrap = false,
					alignment = (TextAnchor)0
				};
				_style.normal.textColor = Color.white;
				ImguiFontHelper.ApplyFont(_style);
			}
			float num = _style.CalcSize(new GUIContent(overlayText)).y + 16f;
			GUI.color = new Color(0f, 0f, 0f, 0.6f);
			GUI.DrawTexture(new Rect(12f, 12f, 460f, num), (Texture)(object)Texture2D.whiteTexture);
			GUI.color = Color.white;
			GUI.Label(new Rect(20f, 20f, 444f, num), overlayText, _style);
		}
	}
}
