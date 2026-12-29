using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using UnityEngine;

using Object = UnityEngine.Object;
namespace AbyssSniff.Reroll;

public static class UpdateNotifier
{
	private sealed class ReleaseInfo
	{
		public string Tag;

		public string Title;

		public string Summary;

		public string Url;
	}

	private const string LatestReleaseApi = "https://api.github.com/repos/DotGoodGirl114514/dotabyss-remaster/releases/latest";

	private const string ReleasesUrl = "https://github.com/DotGoodGirl114514/dotabyss-remaster/releases";

	private const string VersionOverrideEnvironmentVariable = "ABYSSSNIFF_UPDATE_VERSION_OVERRIDE";

	private static readonly string LastNotifiedPath = Plugin.DataPath("last_notified_release.txt");

	private static volatile ReleaseInfo _pendingRelease;

	private static bool _notificationRecorded;

	private static GUIStyle _titleStyle;

	private static GUIStyle _versionStyle;

	private static GUIStyle _bodyStyle;

	private static GUIStyle _buttonStyle;

	private static Texture2D _white;

	public static void Initialize()
	{
		_ = CheckLatestReleaseAsync();
	}

	private static async Task CheckLatestReleaseAsync()
	{
		_ = 1;
		try
		{
			using HttpClient client = new HttpClient
			{
				Timeout = TimeSpan.FromSeconds(8.0)
			};
			client.DefaultRequestHeaders.UserAgent.ParseAdd("AbyssSniff/" + MyPluginInfo.PLUGIN_VERSION + " update-check");
			client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
			client.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
			using HttpResponseMessage response = await client.GetAsync("https://api.github.com/repos/DotGoodGirl114514/dotabyss-remaster/releases/latest").ConfigureAwait(continueOnCapturedContext: false);
			if (!response.IsSuccessStatusCode)
			{
				Plugin.WarnBoth($"[Update] GitHub check returned {response.StatusCode} {response.ReasonPhrase}.");
				return;
			}
			ReleaseInfo releaseInfo = ParseRelease(await response.Content.ReadAsStringAsync().ConfigureAwait(continueOnCapturedContext: false));
			if (releaseInfo == null)
			{
				Plugin.WarnBoth("[Update] GitHub latest release response was missing a usable version tag.");
				return;
			}
			ApplyVersionOverride(releaseInfo);
			if (!TryParseVersion(MyPluginInfo.PLUGIN_VERSION, out var version) || !TryParseVersion(releaseInfo.Tag, out var version2))
			{
				Plugin.WarnBoth($"[Update] Cannot compare local '{MyPluginInfo.PLUGIN_VERSION}' with remote '{releaseInfo.Tag}'.");
				return;
			}
			if (version2 <= version)
			{
				Plugin.LogBoth($"[Update] Current v{version} is up to date (latest {releaseInfo.Tag}).");
				return;
			}
			if (string.Equals(ReadLastNotifiedTag(), releaseInfo.Tag, StringComparison.OrdinalIgnoreCase))
			{
				Plugin.LogBoth("[Update] " + releaseInfo.Tag + " was already shown; skipping popup.");
				return;
			}
			_pendingRelease = releaseInfo;
			Plugin.WarnBoth($"[Update] New release {releaseInfo.Tag} found (local v{version}); popup queued.");
		}
		catch (TaskCanceledException)
		{
			Plugin.WarnBoth("[Update] GitHub release check timed out; game startup will continue normally.");
		}
		catch (Exception ex2)
		{
			Plugin.WarnBoth("[Update] GitHub release check failed: " + ex2.Message);
		}
	}

	private static ReleaseInfo ParseRelease(string json)
	{
		using JsonDocument jsonDocument = JsonDocument.Parse(json);
		JsonElement rootElement = jsonDocument.RootElement;
		string @string = GetString(rootElement, "tag_name");
		if (string.IsNullOrWhiteSpace(@string) || !TryParseVersion(@string, out var _))
		{
			return null;
		}
		string string2 = GetString(rootElement, "name");
		string string3 = GetString(rootElement, "html_url");
		string string4 = GetString(rootElement, "body");
		return new ReleaseInfo
		{
			Tag = @string.Trim(),
			Title = (string.IsNullOrWhiteSpace(string2) ? @string.Trim() : string2.Trim()),
			Url = (string.IsNullOrWhiteSpace(string3) ? "https://github.com/DotGoodGirl114514/dotabyss-remaster/releases" : string3.Trim()),
			Summary = BuildSummary(string4)
		};
	}

	private static string GetString(JsonElement root, string propertyName)
	{
		if (!root.TryGetProperty(propertyName, out var value) || value.ValueKind != JsonValueKind.String)
		{
			return null;
		}
		return value.GetString();
	}

	private static void ApplyVersionOverride(ReleaseInfo release)
	{
		string environmentVariable = Environment.GetEnvironmentVariable("ABYSSSNIFF_UPDATE_VERSION_OVERRIDE");
		if (!string.IsNullOrWhiteSpace(environmentVariable))
		{
			string text = environmentVariable.Trim();
			if (!TryParseVersion(text, out var _))
			{
				Plugin.WarnBoth($"[Update] Ignoring invalid {"ABYSSSNIFF_UPDATE_VERSION_OVERRIDE"}='{text}'.");
			}
			else
			{
				string tag = release.Tag;
				release.Tag = (text.StartsWith("v", StringComparison.OrdinalIgnoreCase) ? text : ("v" + text));
				Plugin.WarnBoth($"[Update] TEST override active: fetched {tag}, comparing/notifying as {release.Tag}; " + "GitHub title, notes and URL are unchanged.");
			}
		}
	}

	private static bool TryParseVersion(string value, out Version version)
	{
		version = null;
		if (string.IsNullOrWhiteSpace(value))
		{
			return false;
		}
		string text = value.Trim();
		if (text.StartsWith("v", StringComparison.OrdinalIgnoreCase))
		{
			text = text.Substring(1);
		}
		int num = text.IndexOfAny(new char[2] { '-', '+' });
		if (num >= 0)
		{
			text = text.Substring(0, num);
		}
		return Version.TryParse(text, out version);
	}

	private static string BuildSummary(string markdown)
	{
		if (string.IsNullOrWhiteSpace(markdown))
		{
			return "此版本未提供功能说明，请打开 Release 页面查看详细内容。";
		}
		string[] array = markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
		StringBuilder stringBuilder = new StringBuilder();
		int num = 0;
		string[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			string value = CleanMarkdownLine(array2[i]);
			if (!string.IsNullOrWhiteSpace(value))
			{
				if (stringBuilder.Length > 0)
				{
					stringBuilder.Append('\n');
				}
				stringBuilder.Append(value);
				num++;
				if (num >= 9 || stringBuilder.Length >= 700)
				{
					break;
				}
			}
		}
		if (stringBuilder.Length == 0)
		{
			return "此版本未提供功能说明，请打开 Release 页面查看详细内容。";
		}
		if (stringBuilder.Length > 700)
		{
			stringBuilder.Length = 697;
			stringBuilder.Append("...");
		}
		return stringBuilder.ToString();
	}

	private static string CleanMarkdownLine(string value)
	{
		string text = value.Trim();
		while (text.StartsWith("#", StringComparison.Ordinal))
		{
			text = text.Substring(1).TrimStart();
		}
		if (text.StartsWith("- ", StringComparison.Ordinal) || text.StartsWith("* ", StringComparison.Ordinal))
		{
			text = "• " + text.Substring(2).TrimStart();
		}
		return text.Replace("**", "").Replace("__", "").Replace("`", "");
	}

	private static string ReadLastNotifiedTag()
	{
		try
		{
			return File.Exists(LastNotifiedPath) ? File.ReadAllText(LastNotifiedPath).Trim() : "";
		}
		catch (Exception ex)
		{
			Plugin.WarnBoth("[Update] Could not read notification state: " + ex.Message);
			return "";
		}
	}

	private static void RecordNotification(string tag)
	{
		if (_notificationRecorded)
		{
			return;
		}
		_notificationRecorded = true;
		try
		{
			File.WriteAllText(LastNotifiedPath, tag + Environment.NewLine, Encoding.UTF8);
			Plugin.LogBoth($"[Update] Recorded {tag} in {LastNotifiedPath}.");
		}
		catch (Exception ex)
		{
			Plugin.WarnBoth("[Update] Could not save notification state: " + ex.Message);
		}
	}

	public static void OnGUI()
	{
		//IL_0030: Unknown result type (might be due to invalid IL or missing references)
		//IL_0050: Unknown result type (might be due to invalid IL or missing references)
		//IL_005f: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bb: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e7: Unknown result type (might be due to invalid IL or missing references)
		//IL_0100: Unknown result type (might be due to invalid IL or missing references)
		//IL_0125: Unknown result type (might be due to invalid IL or missing references)
		//IL_0154: Unknown result type (might be due to invalid IL or missing references)
		//IL_018e: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c7: Unknown result type (might be due to invalid IL or missing references)
		//IL_01dd: Unknown result type (might be due to invalid IL or missing references)
		//IL_021b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0278: Unknown result type (might be due to invalid IL or missing references)
		//IL_027d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0293: Unknown result type (might be due to invalid IL or missing references)
		//IL_029d: Unknown result type (might be due to invalid IL or missing references)
		//IL_02b2: Unknown result type (might be due to invalid IL or missing references)
		//IL_02bc: Unknown result type (might be due to invalid IL or missing references)
		ReleaseInfo pendingRelease = _pendingRelease;
		if (pendingRelease != null)
		{
			EnsureStyles();
			RecordNotification(pendingRelease.Tag);
			GUI.color = new Color(0f, 0f, 0f, 0.48f);
			GUI.DrawTexture(new Rect(0f, 0f, (float)Screen.width, (float)Screen.height), (Texture)(object)_white);
			GUI.color = Color.white;
			float num = Mathf.Min(720f, (float)Screen.width - 36f);
			float num2 = Mathf.Min(500f, (float)Screen.height - 36f);
			float num3 = ((float)Screen.width - num) * 0.5f;
			float num4 = ((float)Screen.height - num2) * 0.5f;
			DrawRect(new Rect(num3, num4, num, num2), new Color(0.055f, 0.06f, 0.075f, 0.98f));
			DrawRect(new Rect(num3, num4, num, 7f), new Color(0.18f, 0.55f, 0.92f, 1f));
			GUI.Label(new Rect(num3 + 24f, num4 + 24f, num - 48f, 34f), "AbyssSniff 有新版本", _titleStyle);
			GUI.Label(new Rect(num3 + 24f, num4 + 66f, num - 48f, 30f), "当前 v" + MyPluginInfo.PLUGIN_VERSION + "  →  最新 " + pendingRelease.Tag, _versionStyle);
			GUI.Label(new Rect(num3 + 28f, num4 + 106f, num - 56f, 28f), pendingRelease.Title, _versionStyle);
			Rect rect = new Rect(num3 + 24f, num4 + 144f, num - 48f, num2 - 224f);
			DrawRect(rect, new Color(0.1f, 0.11f, 0.14f, 1f));
			GUI.Label(new Rect(rect.x + 14f, rect.y + 12f, rect.width - 28f, rect.height - 24f), pendingRelease.Summary, _bodyStyle);
			float num5 = num4 + num2 - 60f;
			float num6 = (num - 60f) * 0.5f;
			Rect val = new Rect(num3 + 24f, num5, num6, 38f);
			Rect val2 = new Rect(val.xMax + 12f, num5, num6, 38f);
			DrawRect(val, new Color(0.24f, 0.25f, 0.29f, 1f));
			DrawRect(val2, new Color(0.12f, 0.42f, 0.72f, 1f));
			if (GUI.Button(val, "知道了", _buttonStyle))
			{
				_pendingRelease = null;
			}
			if (GUI.Button(val2, "打开 Release 页面", _buttonStyle))
			{
				OpenReleasePage(pendingRelease.Url);
				_pendingRelease = null;
			}
		}
	}

	private static void OpenReleasePage(string url)
	{
		try
		{
			Process.Start(new ProcessStartInfo
			{
				FileName = url,
				UseShellExecute = true
			});
		}
		catch (Exception ex)
		{
			Plugin.WarnBoth("[Update] Could not open release page: " + ex.Message);
		}
	}

	private static void EnsureStyles()
	{
		//IL_0012: Unknown result type (might be due to invalid IL or missing references)
		//IL_001c: Expected O, but got Unknown
		//IL_0023: Unknown result type (might be due to invalid IL or missing references)
		if (!((Object)(object)_white != (Object)null))
		{
			_white = new Texture2D(1, 1, (TextureFormat)4, false);
			_white.SetPixel(0, 0, Color.white);
			_white.Apply();
			((Object)_white).hideFlags = (HideFlags)61;
			_titleStyle = NewStyle(25, (FontStyle)1, (TextAnchor)4, wordWrap: false);
			_versionStyle = NewStyle(17, (FontStyle)1, (TextAnchor)4, wordWrap: true);
			_bodyStyle = NewStyle(16, (FontStyle)0, (TextAnchor)0, wordWrap: true);
			_buttonStyle = NewStyle(17, (FontStyle)1, (TextAnchor)4, wordWrap: false);
			ImguiFontHelper.ApplyFont(_titleStyle, _versionStyle, _bodyStyle, _buttonStyle);
		}
	}

	private static GUIStyle NewStyle(int fontSize, FontStyle fontStyle, TextAnchor alignment, bool wordWrap)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000c: Unknown result type (might be due to invalid IL or missing references)
		//IL_000d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0013: Unknown result type (might be due to invalid IL or missing references)
		//IL_0014: Unknown result type (might be due to invalid IL or missing references)
		//IL_001a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0021: Unknown result type (might be due to invalid IL or missing references)
		//IL_0027: Unknown result type (might be due to invalid IL or missing references)
		//IL_0031: Unknown result type (might be due to invalid IL or missing references)
		//IL_0037: Unknown result type (might be due to invalid IL or missing references)
		//IL_0041: Unknown result type (might be due to invalid IL or missing references)
		//IL_0047: Unknown result type (might be due to invalid IL or missing references)
		//IL_0052: Expected O, but got Unknown
		GUIStyle val = new GUIStyle
		{
			fontSize = fontSize,
			fontStyle = fontStyle,
			alignment = alignment,
			wordWrap = wordWrap
		};
		val.normal.textColor = Color.white;
		val.hover.textColor = Color.white;
		val.active.textColor = Color.white;
		return val;
	}

	private static void DrawRect(Rect rect, Color color)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		//IL_0011: Unknown result type (might be due to invalid IL or missing references)
		GUI.color = color;
		GUI.DrawTexture(rect, (Texture)(object)_white);
		GUI.color = Color.white;
	}
}
