using System;
using System.Globalization;
using System.IO;
using UnityEngine;

using Object = UnityEngine.Object;
namespace AbyssSniff.Reroll;

public static class RerollPanel
{
	public static bool Visible = true;

	private static readonly RerollToggles.Kind[] Rows = new RerollToggles.Kind[8]
	{
		RerollToggles.Kind.Master,
		RerollToggles.Kind.Nether,
		RerollToggles.Kind.Nether2,
		RerollToggles.Kind.Exploration,
		RerollToggles.Kind.Disaster,
		RerollToggles.Kind.CodePurpleFirst,
		RerollToggles.Kind.ForceChain,
		RerollToggles.Kind.DiagnosticLog
	};

	private const float W = 216f;

	private const float CollapsedW = 44f;

	private const float CollapsedH = 18f;

	private const float TitleH = 18f;

	private const float RowH = 22f;

	private const float Pad = 5f;

	private const float RowGap = 2f;

	private const float SecH = 17f;

	private const float ChipH = 20f;

	private const float ChipGap = 2f;

	private const float NoteH = 15f;

	private const float SecGap = 4f;

	private const float DragThreshold = 4f;

	private const float HeaderDragH = 22f;

	private const float CloseButtonW = 27f;

	private const int ChipCols = 4;

	private static readonly Color ColOn = new Color(0.13f, 0.55f, 0.25f, 0.95f);

	private static readonly Color ColOff = new Color(0.45f, 0.13f, 0.13f, 0.95f);

	private static readonly Color ColOnDim = new Color(0.13f, 0.55f, 0.25f, 0.35f);

	private static readonly Color ColOffDim = new Color(0.45f, 0.13f, 0.13f, 0.35f);

	private static readonly Color ColPanelBg = new Color(0f, 0f, 0f, 0.62f);

	private static readonly Color ColChipOn = new Color(0.16f, 0.42f, 0.68f, 0.95f);

	private static readonly Color ColChipOff = new Color(0.22f, 0.22f, 0.24f, 0.85f);

	private static readonly Color ColSecBg = new Color(0.1f, 0.1f, 0.12f, 0.8f);

	private static Texture2D _tex;

	private static GUIStyle _stTitle;

	private static GUIStyle _stName;

	private static GUIStyle _stState;

	private static GUIStyle _stHit;

	private static GUIStyle _stSec;

	private static GUIStyle _stChip;

	private static GUIStyle _stNote;

	private static bool _stylesReady;

	private static string PositionPath => Plugin.DataPath("panel_pos.txt");

	private static Vector2 _panelOffset = Vector2.zero;

	private static bool _positionLoaded;

	private static bool _dragging;

	private static bool _dragCollapsed;

	private static bool _dragMoved;

	private static Vector2 _dragStartMouse;

	private static Vector2 _dragStartOffset;

	private static float _dragWidth;

	private static float _dragHeight;

	private static float DefaultX(float width)
	{
		return (float)Screen.width - width - 8f;
	}

	private static float DefaultY => Mathf.Max(108f, Mathf.Round((float)Screen.height * 0.11f));

	private static Vector2 DefaultPosition(float width)
	{
		return new Vector2(DefaultX(width), DefaultY);
	}

	private static Vector2 ClampPanelPosition(Vector2 desired, float width, float height)
	{
		float maxX = Mathf.Max(0f, (float)Screen.width - width);
		float maxY = Mathf.Max(0f, (float)Screen.height - height);
		return new Vector2(Mathf.Clamp(desired.x, 0f, maxX), Mathf.Clamp(desired.y, 0f, maxY));
	}

	private static Vector2 PanelPosition(float width, float height)
	{
		return ClampPanelPosition(DefaultPosition(width) + _panelOffset, width, height);
	}

	private static Vector2 ClampOffset(Vector2 offset, float width, float height)
	{
		Vector2 basePos = DefaultPosition(width);
		return ClampPanelPosition(basePos + offset, width, height) - basePos;
	}

	private static float CurrentPanelHeight()
	{
		int num = (ExplorationFilter.AllCats.Length + 2 + 4 - 1) / 4;
		float num2 = 21f + (ExplorationFilter.PanelOpen ? (46f + (float)num * 22f + 15f + 2f) : 0f);
		return 28f + (float)Rows.Length * 24f + num2;
	}

	private static void EnsurePositionLoaded()
	{
		if (_positionLoaded)
		{
			return;
		}
		_positionLoaded = true;
		try
		{
			if (!File.Exists(PositionPath))
			{
				return;
			}
			string[] array = File.ReadAllLines(PositionPath);
			foreach (string text in array)
			{
				string text2 = text.Trim();
				if (text2.Length == 0 || text2.StartsWith("#"))
				{
					continue;
				}
				int num = text2.IndexOf('=');
				if (num <= 0)
				{
					continue;
				}
				string text3 = text2.Substring(0, num).Trim().ToLowerInvariant();
				string text4 = text2.Substring(num + 1).Trim();
				if (!float.TryParse(text4, NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
				{
					continue;
				}
				if (text3 == "offset_x")
				{
					_panelOffset.x = result;
				}
				else if (text3 == "offset_y")
				{
					_panelOffset.y = result;
				}
			}
		}
		catch
		{
		}
	}

	private static void SavePanelPosition()
	{
		try
		{
			string text = "offset_x=" + _panelOffset.x.ToString("0.###", CultureInfo.InvariantCulture) + "\noffset_y=" + _panelOffset.y.ToString("0.###", CultureInfo.InvariantCulture) + "\n";
			string directoryName = Path.GetDirectoryName(PositionPath);
			if (!string.IsNullOrEmpty(directoryName))
			{
				Directory.CreateDirectory(directoryName);
			}
			File.WriteAllText(PositionPath, text);
		}
		catch
		{
		}
	}

	private static void ResetPanelPosition()
	{
		_panelOffset = Vector2.zero;
		SavePanelPosition();
	}

	private static void StartDrag(Event ev, bool collapsed, float width, float height)
	{
		_dragging = true;
		_dragCollapsed = collapsed;
		_dragMoved = false;
		_dragStartMouse = ev.mousePosition;
		_dragStartOffset = PanelPosition(width, height) - DefaultPosition(width);
		_panelOffset = _dragStartOffset;
		_dragWidth = width;
		_dragHeight = height;
		ev.Use();
	}

	private static void UpdateDrag(Event ev)
	{
		Vector2 delta = ev.mousePosition - _dragStartMouse;
		if (!_dragMoved && delta.sqrMagnitude > DragThreshold * DragThreshold)
		{
			_dragMoved = true;
		}
		if (_dragMoved)
		{
			_panelOffset = ClampOffset(_dragStartOffset + delta, _dragWidth, _dragHeight);
		}
		ev.Use();
	}

	private static void EndDrag(Event ev)
	{
		Vector2 delta = ev.mousePosition - _dragStartMouse;
		if (!_dragMoved && delta.sqrMagnitude > DragThreshold * DragThreshold)
		{
			_dragMoved = true;
		}
		if (_dragMoved)
		{
			_panelOffset = ClampOffset(_dragStartOffset + delta, _dragWidth, _dragHeight);
		}
		bool dragMoved = _dragMoved;
		bool dragCollapsed = _dragCollapsed;
		_dragging = false;
		_dragMoved = false;
		ev.Use();
		if (dragMoved)
		{
			SavePanelPosition();
		}
		else if (dragCollapsed && !Visible)
		{
			Toggle();
		}
	}

	public static void Toggle()
	{
		Visible = !Visible;
		try
		{
			Plugin.WarnBoth("[Toggle] reroll 开关面板 " + (Visible ? "显示" : "收起") + "（F6）");
		}
		catch
		{
		}
	}

	public static void OnGUI()
	{
		EnsurePositionLoaded();
		try
		{
			Event current = Event.current;
			if (current != null && _dragging)
			{
				if (current.type == EventType.MouseDrag)
				{
					UpdateDrag(current);
				}
				else if (current.type == EventType.MouseUp && current.button == 0)
				{
					EndDrag(current);
				}
			}
			EnsureStyles();
			if (!Visible)
			{
				float panelWidth = CollapsedW;
				float panelHeight = CollapsedH;
				Vector2 collapsedPos = PanelPosition(panelWidth, panelHeight);
				Rect collapsedRect = new Rect(collapsedPos.x, collapsedPos.y, panelWidth, panelHeight);
				if (current != null && !_dragging && current.type == EventType.MouseDown && collapsedRect.Contains(current.mousePosition))
				{
					if (current.button == 0)
					{
						StartDrag(current, collapsed: true, panelWidth, panelHeight);
						collapsedPos = PanelPosition(panelWidth, panelHeight);
						collapsedRect = new Rect(collapsedPos.x, collapsedPos.y, panelWidth, panelHeight);
					}
					else if (current.button == 1)
					{
						ResetPanelPosition();
						current.Use();
						collapsedPos = PanelPosition(panelWidth, panelHeight);
						collapsedRect = new Rect(collapsedPos.x, collapsedPos.y, panelWidth, panelHeight);
					}
				}
				DrawRect(collapsedRect, ColPanelBg);
				GUI.Label(collapsedRect, "自动", _stState);
				return;
			}
			float height = CurrentPanelHeight();
			Vector2 panelPos = PanelPosition(W, height);
			Rect headerRect = new Rect(panelPos.x, panelPos.y, W, HeaderDragH);
			Rect closeRect = new Rect(panelPos.x + W - CloseButtonW - 4f, panelPos.y + 2f, CloseButtonW, TitleH);
			if (current != null && !_dragging && current.type == EventType.MouseDown && headerRect.Contains(current.mousePosition) && !closeRect.Contains(current.mousePosition))
			{
				if (current.button == 0)
				{
					StartDrag(current, collapsed: false, W, height);
					panelPos = PanelPosition(W, height);
					headerRect = new Rect(panelPos.x, panelPos.y, W, HeaderDragH);
					closeRect = new Rect(panelPos.x + W - CloseButtonW - 4f, panelPos.y + 2f, CloseButtonW, TitleH);
				}
				else if (current.button == 1)
				{
					ResetPanelPosition();
					current.Use();
					panelPos = PanelPosition(W, height);
					headerRect = new Rect(panelPos.x, panelPos.y, W, HeaderDragH);
					closeRect = new Rect(panelPos.x + W - CloseButtonW - 4f, panelPos.y + 2f, CloseButtonW, TitleH);
				}
			}
			DrawExpandedPanel(panelPos, height, closeRect);
		}
		catch
		{
		}
	}

	private static void DrawExpandedPanel(Vector2 panelPos, float height, Rect closeRect)
	{
		float x = panelPos.x;
		float y = panelPos.y;
		DrawRect(new Rect(x, y, W, height), ColPanelBg);
		GUI.Label(new Rect(x + 5f, y + 4f, W - 38f, TitleH), "自动化开关  F6", _stTitle);
		if (DrawCloseButton(closeRect))
		{
			return;
		}
		float num5 = y + 31f;
		float num6 = x + 5f;
		float num7 = W - 10f;
		bool master = RerollToggles.Master;
		RerollToggles.Kind[] rows = Rows;
		Rect val2 = default(Rect);
		foreach (RerollToggles.Kind kind in rows)
		{
			bool flag = RerollToggles.Get(kind);
			bool flag2 = !master && kind != 0 && kind != RerollToggles.Kind.CodePurpleFirst && kind != RerollToggles.Kind.ForceChain && kind != RerollToggles.Kind.DiagnosticLog;
			val2 = new Rect(num6, num5, num7, RowH);
			DrawRect(val2, (!flag) ? (flag2 ? ColOffDim : ColOff) : (flag2 ? ColOnDim : ColOn));
			GUI.Label(new Rect(val2.x + 6f, val2.y, val2.width - 46f, val2.height), RerollToggles.Label(kind), _stName);
			GUI.Label(new Rect(val2.x + val2.width - 42f, val2.y, 36f, val2.height), flag ? "ON" : "OFF", _stState);
			if (GUI.Button(val2, "", _stHit))
			{
				RerollToggles.Toggle(kind);
			}
			num5 += 24f;
		}
		num5 += 4f;
		DrawExplorationFilter(num6, ref num5, num7);
	}

	private static bool DrawCloseButton(Rect r)
	{
		DrawRect(r, ColChipOff);
		GUI.Label(r, "[—]", _stChip);
		if (GUI.Button(r, "", _stHit))
		{
			Toggle();
			return true;
		}
		return false;
	}

	private static void DrawExplorationFilter(float x, ref float ry, float w)
	{
		//IL_0016: Unknown result type (might be due to invalid IL or missing references)
		//IL_0017: Unknown result type (might be due to invalid IL or missing references)
		//IL_0049: Unknown result type (might be due to invalid IL or missing references)
		//IL_0071: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e4: Unknown result type (might be due to invalid IL or missing references)
		//IL_0136: Unknown result type (might be due to invalid IL or missing references)
		//IL_0188: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b9: Unknown result type (might be due to invalid IL or missing references)
		//IL_0207: Unknown result type (might be due to invalid IL or missing references)
		//IL_025e: Unknown result type (might be due to invalid IL or missing references)
		//IL_02d4: Unknown result type (might be due to invalid IL or missing references)
		//IL_0327: Unknown result type (might be due to invalid IL or missing references)
		//IL_0367: Unknown result type (might be due to invalid IL or missing references)
		//IL_03d0: Unknown result type (might be due to invalid IL or missing references)
		bool panelOpen = ExplorationFilter.PanelOpen;
		Rect val = new Rect(x, ry, w, 17f);
		DrawRect(val, ColSecBg);
		GUI.Label(new Rect(val.x + 4f, val.y, val.width - 8f, val.height), (panelOpen ? "▼ " : "▶ ") + "探索掉落筛选", _stSec);
		if (GUI.Button(val, "", _stHit))
		{
			ExplorationFilter.TogglePanel();
		}
		ry += 17f;
		if (!panelOpen)
		{
			return;
		}
		ry += 2f;
		float num = 46f;
		GUI.Label(new Rect(x + 2f, ry, num, 20f), "稀有度", _stSec);
		float num2 = (w - num - 2f) / 2f;
		DrawChip(new Rect(x + num, ry, num2, 20f), "≥3", ExplorationFilter.MinRarity <= 3, delegate
		{
			ExplorationFilter.SetMinRarity(3);
		});
		DrawChip(new Rect(x + num + num2 + 2f, ry, num2 - 2f, 20f), "≥4", ExplorationFilter.MinRarity >= 4, delegate
		{
			ExplorationFilter.SetMinRarity(4);
		});
		ry += 22f;
		GUI.Label(new Rect(x + 2f, ry, num, 20f), "品阶", _stSec);
		float num3 = (w - num - 8f) / 4f;
		DrawChip(new Rect(x + num, ry, num3, 20f), "不限", ExplorationFilter.MinRank <= 0, delegate
		{
			ExplorationFilter.SetMinRank(0);
		});
		DrawChip(new Rect(x + num + num3 + 2f, ry, num3, 20f), "≥4", ExplorationFilter.MinRank == 4, delegate
		{
			ExplorationFilter.SetMinRank(4);
		});
		DrawChip(new Rect(x + num + (num3 + 2f) * 2f, ry, num3, 20f), "≥5", ExplorationFilter.MinRank == 5, delegate
		{
			ExplorationFilter.SetMinRank(5);
		});
		DrawChip(new Rect(x + num + (num3 + 2f) * 3f, ry, num3, 20f), "≥6", ExplorationFilter.MinRank >= 6, delegate
		{
			ExplorationFilter.SetMinRank(6);
		});
		ry += 22f;
		float cw = (w - 6f) / 4f;
		int num4 = 0;
		ExplorationFilter.Cat[] allCats = ExplorationFilter.AllCats;
		foreach (ExplorationFilter.Cat cat2 in allCats)
		{
			Rect r = ChipRect(x, ry, cw, num4);
			ExplorationFilter.Cat cat = cat2;
			DrawChip(r, ExplorationFilter.Label(cat), ExplorationFilter.IsOn(cat), delegate
			{
				ExplorationFilter.ToggleType(cat);
			});
			num4++;
		}
		DrawChip(ChipRect(x, ry, cw, num4), "冲击枪", ExplorationFilter.HuntingRifleSelected, delegate
		{
			ExplorationFilter.ToggleHuntingRifle();
		});
		num4++;
		DrawChip(ChipRect(x, ry, cw, num4), "全部", !ExplorationFilter.AnyTargetSelected, delegate
		{
			ExplorationFilter.ClearTargets();
		});
		num4++;
		int num5 = (num4 + 4 - 1) / 4;
		ry += (float)num5 * 22f;
		GUI.Label(new Rect(x + 2f, ry, w - 4f, 15f), "稀有度≥" + ExplorationFilter.MinRarity + "\u3000" + ExplorationFilter.RankText() + "\u3000" + ExplorationFilter.TargetText(), _stNote);
		ry += 15f;
	}

	private static Rect ChipRect(float x, float ry, float cw, int i)
	{
		//IL_0020: Unknown result type (might be due to invalid IL or missing references)
		return new Rect(x + (float)(i % 4) * (cw + 2f), ry + (float)(i / 4) * 22f, cw, 20f);
	}

	private static void DrawChip(Rect r, string label, bool on, Action onClick)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_000b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0004: Unknown result type (might be due to invalid IL or missing references)
		//IL_0015: Unknown result type (might be due to invalid IL or missing references)
		//IL_0021: Unknown result type (might be due to invalid IL or missing references)
		DrawRect(r, on ? ColChipOn : ColChipOff);
		GUI.Label(r, label, _stChip);
		if (GUI.Button(r, "", _stHit))
		{
			onClick();
		}
	}

	private static void DrawRect(Rect r, Color c)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		//IL_0011: Unknown result type (might be due to invalid IL or missing references)
		GUI.color = c;
		GUI.DrawTexture(r, (Texture)(object)_tex);
		GUI.color = Color.white;
	}

	private static void EnsureStyles()
	{
		//IL_000c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0016: Expected O, but got Unknown
		//IL_001d: Unknown result type (might be due to invalid IL or missing references)
		//IL_003d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0042: Unknown result type (might be due to invalid IL or missing references)
		//IL_004a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0051: Unknown result type (might be due to invalid IL or missing references)
		//IL_005d: Expected O, but got Unknown
		//IL_0076: Unknown result type (might be due to invalid IL or missing references)
		//IL_0080: Unknown result type (might be due to invalid IL or missing references)
		//IL_0085: Unknown result type (might be due to invalid IL or missing references)
		//IL_008d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0094: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a0: Expected O, but got Unknown
		//IL_00aa: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d4: Expected O, but got Unknown
		//IL_00de: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ed: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00fc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0108: Expected O, but got Unknown
		//IL_0121: Unknown result type (might be due to invalid IL or missing references)
		//IL_012b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0130: Unknown result type (might be due to invalid IL or missing references)
		//IL_0138: Unknown result type (might be due to invalid IL or missing references)
		//IL_013f: Unknown result type (might be due to invalid IL or missing references)
		//IL_014b: Expected O, but got Unknown
		//IL_0155: Unknown result type (might be due to invalid IL or missing references)
		//IL_015f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0164: Unknown result type (might be due to invalid IL or missing references)
		//IL_016c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0178: Expected O, but got Unknown
		//IL_0191: Unknown result type (might be due to invalid IL or missing references)
		//IL_019b: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a5: Expected O, but got Unknown
		if (!_stylesReady)
		{
			_tex = new Texture2D(1, 1, (TextureFormat)4, false);
			_tex.SetPixel(0, 0, Color.white);
			_tex.Apply();
			((Object)_tex).hideFlags = (HideFlags)61;
			_stTitle = new GUIStyle
			{
				fontSize = 12,
				fontStyle = (FontStyle)1,
				alignment = (TextAnchor)3
			};
			_stTitle.normal.textColor = new Color(0.95f, 0.95f, 0.95f);
			_stName = new GUIStyle
			{
				fontSize = 13,
				fontStyle = (FontStyle)1,
				alignment = (TextAnchor)3
			};
			_stName.normal.textColor = Color.white;
			_stState = new GUIStyle
			{
				fontSize = 12,
				fontStyle = (FontStyle)1,
				alignment = (TextAnchor)5
			};
			_stState.normal.textColor = Color.white;
			_stSec = new GUIStyle
			{
				fontSize = 11,
				fontStyle = (FontStyle)1,
				alignment = (TextAnchor)3
			};
			_stSec.normal.textColor = new Color(0.8f, 0.86f, 0.95f);
			_stChip = new GUIStyle
			{
				fontSize = 11,
				fontStyle = (FontStyle)1,
				alignment = (TextAnchor)4
			};
			_stChip.normal.textColor = Color.white;
			_stNote = new GUIStyle
			{
				fontSize = 10,
				alignment = (TextAnchor)3
			};
			_stNote.normal.textColor = new Color(0.72f, 0.78f, 0.86f);
			_stHit = new GUIStyle();
			ImguiFontHelper.ApplyFont(_stTitle, _stName, _stState, _stHit, _stSec, _stChip, _stNote);
			_stylesReady = true;
		}
	}
}
