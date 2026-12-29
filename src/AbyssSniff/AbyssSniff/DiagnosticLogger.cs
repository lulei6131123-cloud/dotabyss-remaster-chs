using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using AbyssSniff.Reroll;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;

namespace AbyssSniff;

public static class DiagnosticLogger
{
	private sealed class BepInExLogListener : ILogListener
	{
		public LogLevel LogLevelFilter => LogLevel.Fatal | LogLevel.Error | LogLevel.Warning | LogLevel.Message;

		public void LogEvent(object sender, LogEventArgs eventArgs)
		{
			if (!Enabled || eventArgs == null)
			{
				return;
			}

			LogLevel allowed = LogLevel.Fatal | LogLevel.Error | LogLevel.Warning | LogLevel.Message;
			if ((eventArgs.Level & allowed) == 0)
			{
				return;
			}

			string source = eventArgs.Source?.SourceName ?? "unknown";
			AppendLine("[" + eventArgs.Level + "][" + source + "] " + eventArgs.Data);
		}

		public void Dispose()
		{
		}
	}

	private const string FileName = "MOD故障诊断日志.txt";

	private const string PreviousMarker = "===== [上一局保留记录（防闪退重开覆盖）] =====";

	private const string CurrentMarker = "===== [当前局诊断记录] =====";

	private const int PreviousTailBytes = 131072;

	private const int SessionSoftLimitBytes = 524288;

	private const string CloseLine = "[用户已关闭故障日志，停止记录]";

	private static readonly object Sync = new object();

	private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

	private static readonly Regex UserPathRegex = new Regex("(?i)Users[\\\\/]+[^\\\\/\\r\\n]+[\\\\/]?", RegexOptions.Compiled);

	private static readonly Regex SensitiveRegex = new Regex("(?i)(stage_detail|access[_-]?token|refresh[_-]?token|password|passwd|authorization|cookie|api[_-]?key|secret\\s*[:=])", RegexOptions.Compiled);

	private static string _activePath;

	private static BepInExLogListener _listener;

	private static bool _listenerRegistered;

	private static UnhandledExceptionEventHandler _unhandledHandler;

	private static bool _unhandledRegistered;

	private static EventHandler<UnobservedTaskExceptionEventArgs> _taskHandler;

	private static bool _taskRegistered;

	private static bool _unityRegistered;

	private static object _unityCallback;

	private static MethodInfo _unityRemoveMethod;

	private static string _customOutputPath;

	private static long _sessionBytes;

	private static bool _sessionLimitReached;

	private static volatile bool _enabled;

	public static bool Enabled => _enabled;

	public static bool StartupForcedByConfig { get; private set; }

	public static bool StartupInitialEnabled { get; private set; }

	public static string OutputPath
	{
		get
		{
			lock (Sync)
			{
				return ResolveOutputPath();
			}
		}
	}

	private static string ResolveOutputPath()
	{
		if (!string.IsNullOrWhiteSpace(_customOutputPath))
		{
			return _customOutputPath.Trim();
		}

		try
		{
			string root = Paths.GameRootPath;
			if (!string.IsNullOrWhiteSpace(root))
			{
				return Path.Combine(root, FileName);
			}
		}
		catch
		{
		}

		return string.Empty;
	}

	public static void SetOutputPathForTests(string path)
	{
		lock (Sync)
		{
			_customOutputPath = string.IsNullOrWhiteSpace(path) ? null : path;
		}
	}

	public static void SetEnabled(bool enabled)
	{
		SetEnabledCore(enabled, null);
	}

	public static void SetEnabled(bool enabled, string customOutputPath)
	{
		SetEnabledCore(enabled, customOutputPath);
	}

	private static void SetEnabledCore(bool enabled, string customOutputPath)
	{
		lock (Sync)
		{
			if (!string.IsNullOrWhiteSpace(customOutputPath))
			{
				_customOutputPath = customOutputPath;
			}

			if (enabled == _enabled)
			{
				return;
			}

			if (!enabled)
			{
				DisableLocked();
				return;
			}

			string path = ResolveOutputPath();
			if (string.IsNullOrWhiteSpace(path))
			{
				return;
			}

			EnableLocked(path);
		}
	}

	public static void PreloadStartup()
	{
		try
		{
			StartupForcedByConfig = ReadConfigExplicitTrue();
			StartupInitialEnabled = StartupForcedByConfig || ReadToggleDiagnosticEnabled();
			if (StartupInitialEnabled)
			{
				SetEnabled(true);
			}
		}
		catch
		{
			StartupForcedByConfig = false;
			StartupInitialEnabled = false;
		}
	}

	private static bool ReadConfigExplicitTrue()
	{
		try
		{
			string path = Path.Combine(Plugin.PluginDir, "reroll_config.json");
			if (!File.Exists(path))
			{
				return false;
			}

			using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
			if (document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("diagnostic_log_enabled", out JsonElement value) && value.ValueKind == JsonValueKind.True)
			{
				return true;
			}
		}
		catch
		{
		}

		return false;
	}

	private static bool ReadToggleDiagnosticEnabled()
	{
		try
		{
			string path = RerollToggles.StatePath;
			if (!File.Exists(path))
			{
				return false;
			}

			foreach (string rawLine in File.ReadAllLines(path))
			{
				string line = rawLine.Trim();
				int equals = line.IndexOf('=');
				if (equals <= 0)
				{
					continue;
				}

				if (!string.Equals(line.Substring(0, equals).Trim(), "diagnosticlog", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}

				string value = line.Substring(equals + 1).Trim().ToLowerInvariant();
				return value != "0" && value != "false" && value != "off" && value != "no";
			}
		}
		catch
		{
		}

		return false;
	}

	private static void EnableLocked(string path)
	{
		string previous = ReadPreviousTail(path);
		try
		{
			string directory = Path.GetDirectoryName(path);
			if (!string.IsNullOrEmpty(directory))
			{
				Directory.CreateDirectory(directory);
			}

			using FileStream stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
			using StreamWriter writer = new StreamWriter(stream, Utf8NoBom)
			{
				AutoFlush = true
			};
			_sessionBytes = 0L;
			_sessionLimitReached = false;

			if (!string.IsNullOrWhiteSpace(previous))
			{
				writer.WriteLine(PreviousMarker);
				AppendSanitizedLocked(writer, previous, withTimestamp: false);
				_sessionBytes = 0L;
				_sessionLimitReached = false;
			}

			writer.WriteLine(CurrentMarker);
			WriteEnvironmentHeaderLocked(writer);
			writer.Flush();
			_activePath = path;
			_enabled = true;
			RegisterHooksLocked();
		}
		catch
		{
			_enabled = false;
			_activePath = null;
			UnregisterHooksLocked();
		}
	}

	private static string ReadPreviousTail(string path)
	{
		try
		{
			if (!File.Exists(path))
			{
				return string.Empty;
			}

			using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
			long total = stream.Length;
			if (total <= 0L)
			{
				return string.Empty;
			}

			long start = Math.Max(0L, total - PreviousTailBytes);
			stream.Seek(start, SeekOrigin.Begin);
			byte[] buffer = new byte[(int)(total - start)];
			int offset = 0;
			while (offset < buffer.Length)
			{
				int read = stream.Read(buffer, offset, buffer.Length - offset);
				if (read <= 0)
				{
					break;
				}

				offset += read;
			}

			string text = Encoding.UTF8.GetString(buffer, 0, offset).TrimStart('\uFEFF');
			int currentIndex = text.LastIndexOf(CurrentMarker, StringComparison.Ordinal);
			if (currentIndex >= 0)
			{
				text = text.Substring(currentIndex + CurrentMarker.Length);
			}
			else
			{
				int previousIndex = text.LastIndexOf(PreviousMarker, StringComparison.Ordinal);
				if (previousIndex < 0)
				{
					int previousPrefix = text.LastIndexOf("===== [上一局保留记录", StringComparison.Ordinal);
					if (previousPrefix >= 0)
					{
						previousIndex = previousPrefix;
					}
				}

				if (previousIndex >= 0)
				{
					int newline = text.IndexOf('\n', previousIndex);
					if (newline >= 0)
					{
						text = text.Substring(newline + 1);
					}
				}
			}

			return text.TrimStart('\r', '\n');
		}
		catch
		{
			return string.Empty;
		}
	}

	private static void WriteEnvironmentHeaderLocked(StreamWriter writer)
	{
		AppendSanitizedLocked(writer, "[环境] 本地时间: " + DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz"), withTimestamp: false);
		AppendSanitizedLocked(writer, "[环境] 版本: AbyssSniff v" + MyPluginInfo.PLUGIN_VERSION, withTimestamp: false);
		AppendSanitizedLocked(writer, "[环境] OS: " + RuntimeInformation.OSDescription + " | " + RuntimeInformation.FrameworkDescription, withTimestamp: false);
		AppendSanitizedLocked(writer, "[环境] Unity: " + ReadUnityVersion(), withTimestamp: false);
		AppendSanitizedLocked(writer, "[环境] GameAssembly.dll: " + DescribeGameAssembly(), withTimestamp: false);
		AppendSanitizedLocked(writer, "[环境] 开关: " + RerollToggles.DescribeStates(true), withTimestamp: false);
	}

	public static void AppendStateSnapshot(string label)
	{
		lock (Sync)
		{
			if (!_enabled || string.IsNullOrWhiteSpace(_activePath))
			{
				return;
			}

			AppendWithWriterLocked("[环境] " + label + ": " + RerollToggles.DescribeStates(), withTimestamp: true);
		}
	}

	private static string ReadUnityVersion()
	{
		try
		{
			Type appType = null;
			foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
			{
				if (string.Equals(assembly.GetName().Name, "UnityEngine.CoreModule", StringComparison.Ordinal))
				{
					appType = assembly.GetType("UnityEngine.Application", throwOnError: false);
					break;
				}
			}

			if (appType == null)
			{
				string root = TryGetGameRoot();
				if (string.IsNullOrWhiteSpace(root))
				{
					return "不可用（无 Unity 宿主）";
				}

				appType = Type.GetType("UnityEngine.Application, UnityEngine.CoreModule");
			}

			PropertyInfo property = appType?.GetProperty("unityVersion", BindingFlags.Public | BindingFlags.Static);
			object value = property?.GetValue(null);
			return value?.ToString() ?? "未知";
		}
		catch (Exception ex)
		{
			return "不可用（" + ex.GetType().Name + "）";
		}
	}

	private static string DescribeGameAssembly()
	{
		try
		{
			string root = TryGetGameRoot();
			if (string.IsNullOrWhiteSpace(root))
			{
				return "不可用（Paths.GameRootPath 为空）";
			}

			string path = Path.Combine(root, "GameAssembly.dll");
			FileInfo file = new FileInfo(path);
			if (!file.Exists)
			{
				return "未找到: " + path;
			}

			return path + " | 大小=" + file.Length + " bytes | 最后修改(UTC)=" + file.LastWriteTimeUtc.ToString("yyyy-MM-dd HH:mm:ss");
		}
		catch (Exception ex)
		{
			return "不可用（" + ex.GetType().Name + "）";
		}
	}

	private static string TryGetGameRoot()
	{
		try
		{
			return Paths.GameRootPath;
		}
		catch
		{
			return null;
		}
	}

	private static void AppendLine(string message, bool withTimestamp = true)
	{
		if (!_enabled)
		{
			return;
		}

		lock (Sync)
		{
			AppendWithWriterLocked(message, withTimestamp);
		}
	}

	private static void AppendWithWriterLocked(string message, bool withTimestamp)
	{
		if (string.IsNullOrWhiteSpace(_activePath) || string.IsNullOrEmpty(message))
		{
			return;
		}

		try
		{
			using FileStream stream = new FileStream(_activePath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
			using StreamWriter writer = new StreamWriter(stream, Utf8NoBom)
			{
				AutoFlush = true
			};
			AppendSanitizedLocked(writer, message, withTimestamp);
		}
		catch
		{
		}
	}

	private static void AppendSanitizedLocked(StreamWriter writer, string message, bool withTimestamp)
	{
		if (writer == null || string.IsNullOrEmpty(message))
		{
			return;
		}

		string sanitized = Sanitize(message);
		string[] lines = sanitized.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
		foreach (string rawLine in lines)
		{
			if (_sessionLimitReached)
			{
				break;
			}

			if (rawLine.Length == 0 && lines.Length > 1)
			{
				continue;
			}

			string line = withTimestamp ? "[" + DateTime.Now.ToString("HH:mm:ss.fff") + "] " + rawLine : rawLine;
			long bytes = Utf8NoBom.GetByteCount(line) + 2;
			if (_sessionBytes + bytes > SessionSoftLimitBytes)
			{
				_sessionLimitReached = true;
				break;
			}

			writer.WriteLine(line);
			_sessionBytes += bytes;
		}
	}

	public static string Sanitize(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return string.Empty;
		}

		string result = text;
		try
		{
			string userName = Environment.UserName;
			if (!string.IsNullOrWhiteSpace(userName))
			{
				result = Regex.Replace(result, Regex.Escape(userName.Trim()), "<USER>", RegexOptions.IgnoreCase);
			}
		}
		catch
		{
		}

		result = UserPathRegex.Replace(result, ReplaceUserPathMatch);

		List<string> lines = new List<string>();
		foreach (string line in result.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
		{
			lines.Add(SensitiveRegex.IsMatch(line) ? "[已过滤敏感内容]" : line);
		}

		return string.Join("\n", lines);
	}

	private static string ReplaceUserPathMatch(Match match)
	{
		return "<USER>";
	}

	private static void DisableLocked()
	{
		_enabled = false;
		try
		{
			if (!string.IsNullOrWhiteSpace(_activePath) && File.Exists(_activePath))
			{
				using FileStream stream = new FileStream(_activePath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
				using StreamWriter writer = new StreamWriter(stream, Utf8NoBom)
				{
					AutoFlush = true
				};
				writer.WriteLine(CloseLine);
				writer.Flush();
			}
		}
		catch
		{
		}

		UnregisterHooksLocked();
		_activePath = null;
		_sessionLimitReached = false;
	}

	private static void RegisterHooksLocked()
	{
		try
		{
			if (!_listenerRegistered)
			{
				_listener ??= new BepInExLogListener();
				BepInEx.Logging.Logger.Listeners.Add(_listener);
				_listenerRegistered = true;
			}
		}
		catch
		{
		}

		try
		{
			if (!_unhandledRegistered)
			{
				_unhandledHandler ??= OnUnhandledException;
				AppDomain.CurrentDomain.UnhandledException += _unhandledHandler;
				_unhandledRegistered = true;
			}
		}
		catch
		{
		}

		try
		{
			if (!_taskRegistered)
			{
				_taskHandler ??= OnUnobservedTaskException;
				TaskScheduler.UnobservedTaskException += _taskHandler;
				_taskRegistered = true;
			}
		}
		catch
		{
		}

		try
		{
			if (!_unityRegistered)
			{
				HookUnityLogLocked();
			}
		}
		catch
		{
		}
	}

	private static void UnregisterHooksLocked()
	{
		try
		{
			if (_listenerRegistered && _listener != null)
			{
				BepInEx.Logging.Logger.Listeners.Remove(_listener);
			}
		}
		catch
		{
		}

		_listenerRegistered = false;
		try
		{
			if (_unhandledRegistered && _unhandledHandler != null)
			{
				AppDomain.CurrentDomain.UnhandledException -= _unhandledHandler;
			}
		}
		catch
		{
		}

		_unhandledRegistered = false;
		try
		{
			if (_taskRegistered && _taskHandler != null)
			{
				TaskScheduler.UnobservedTaskException -= _taskHandler;
			}
		}
		catch
		{
		}

		_taskRegistered = false;
		try
		{
			if (_unityRegistered && _unityCallback != null && _unityRemoveMethod != null)
			{
				_unityRemoveMethod.Invoke(null, new object[] { _unityCallback });
			}
		}
		catch
		{
		}

		_unityRegistered = false;
		_unityCallback = null;
		_unityRemoveMethod = null;
	}

	private static void HookUnityLogLocked()
	{
		Type appType = null;
		foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
		{
			if (string.Equals(assembly.GetName().Name, "UnityEngine.CoreModule", StringComparison.Ordinal))
			{
				appType = assembly.GetType("UnityEngine.Application", throwOnError: false);
				break;
			}
		}

		if (appType == null)
		{
			string root = TryGetGameRoot();
			if (string.IsNullOrWhiteSpace(root))
			{
				return;
			}

			appType = Type.GetType("UnityEngine.Application, UnityEngine.CoreModule");
		}

		if (appType == null)
		{
			return;
		}

		MethodInfo[] methods = appType.GetMethods(BindingFlags.Public | BindingFlags.Static);
		MethodInfo addMethod = methods.FirstOrDefault(method => method.Name == "add_logMessageReceivedThreaded" && method.GetParameters().Length == 1);
		if (addMethod == null)
		{
			addMethod = methods.FirstOrDefault(method => method.Name == "add_logMessageReceived" && method.GetParameters().Length == 1);
		}

		if (addMethod == null)
		{
			return;
		}

		string removeName = addMethod.Name == "add_logMessageReceivedThreaded" ? "remove_logMessageReceivedThreaded" : "remove_logMessageReceived";
		MethodInfo removeMethod = methods.FirstOrDefault(method => method.Name == removeName && method.GetParameters().Length == 1);
		if (removeMethod == null)
		{
			return;
		}

		Type callbackType = addMethod.GetParameters()[0].ParameterType;
		MethodInfo handlerMethod = typeof(DiagnosticLogger).GetMethod(nameof(OnUnityLog), BindingFlags.NonPublic | BindingFlags.Static);
		if (handlerMethod == null)
		{
			return;
		}

		object callback = null;
		if (typeof(Delegate).IsAssignableFrom(callbackType))
		{
			MethodInfo invokeMethod = callbackType.GetMethod("Invoke", BindingFlags.Public | BindingFlags.Instance);
			ParameterInfo[] invokeParameters = invokeMethod?.GetParameters();
			if (invokeParameters != null && invokeParameters.Length == 3
				&& invokeParameters[0].ParameterType == typeof(string)
				&& invokeParameters[1].ParameterType == typeof(string)
				&& invokeParameters[2].ParameterType == typeof(LogType))
			{
				callback = Delegate.CreateDelegate(callbackType, handlerMethod);
			}
		}
		else
		{
			MethodInfo opImplicit = callbackType.GetMethods(BindingFlags.Public | BindingFlags.Static)
				.FirstOrDefault(m => m.Name == "op_Implicit" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(Action<string, string, LogType>));
			if (opImplicit != null)
			{
				Action<string, string, LogType> managedAction = OnUnityLog;
				callback = opImplicit.Invoke(null, new object[] { managedAction });
			}
		}

		if (callback == null)
		{
			return;
		}

		addMethod.Invoke(null, new object[] { callback });
		_unityCallback = callback;
		_unityRemoveMethod = removeMethod;
		_unityRegistered = true;
	}

	private static void OnUnityLog(string condition, string stackTrace, LogType type)
	{
		if (!_enabled)
		{
			return;
		}

		if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)
		{
			return;
		}

		string text = "[Unity][" + type + "] " + condition;
		if (!string.IsNullOrWhiteSpace(stackTrace))
		{
			text = text + "\n" + stackTrace;
		}

		AppendLine(text);
	}

	private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
	{
		try
		{
			AppendLine("[UnhandledException] terminating=" + e.IsTerminating + "\n" + e.ExceptionObject);
		}
		catch
		{
		}
	}

	private static void OnUnobservedTaskException(object sender, UnobservedTaskExceptionEventArgs e)
	{
		try
		{
			AppendLine("[UnobservedTaskException]\n" + e.Exception);
		}
		catch
		{
		}
	}
}
