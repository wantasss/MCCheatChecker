using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace MCCheatChecker
{
	public enum LiveWatchCategory
	{
		All,
		Deleted,
		Renamed,
		CheatOrModFiles,
		BurstAlerts
	}

	public class LiveFileEventItem
	{
		public DateTime Timestamp { get; set; }
		public string EventType { get; set; }
		public string FullPath { get; set; }
		public string OldPath { get; set; }
		public string WatchedRoot { get; set; }
		public string Verdict { get; set; }
		public string RuleViolation { get; set; }
		public string Details { get; set; }
		public CheckSeverity Severity { get; set; }
		public bool IsViolation { get; set; }
	}

	public static class LiveFileWatcherEngine
	{
		private const int MaxHistoryItems = 2000;
		private const int BurstThresholdCount = 5;
		private const int BurstWindowSeconds = 15;

		private static readonly object _sync = new object();
		private static readonly List<FileSystemWatcher> _watchers = new List<FileSystemWatcher>();
		private static readonly Dictionary<FileSystemWatcher, string> _watcherRoots = new Dictionary<FileSystemWatcher, string>();
		private static readonly HashSet<string> _customTestDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		private static readonly List<LiveFileEventItem> _events = new List<LiveFileEventItem>();
		private static readonly Queue<DateTime> _recentDeletionTimes = new Queue<DateTime>();
		private static readonly Dictionary<string, DateTime> _recentModifiedThrottle = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

		private static bool _isWatching;
		private static int _deletedCount;
		private static int _violationCount;
		private static bool _hasMassDeletionBurst;
		private static DateTime _lastBurstEmitUtc = DateTime.MinValue;

		private static readonly string[] WatchedExtensions = new string[]
		{
			".jar", ".exe", ".dll", ".pf", ".cfg", ".zip", ".rar", ".bat", ".ps1"
		};

		private static readonly string[] CheatTokens = new string[]
		{
			"systemdlc", "systemclient", "sysdlc", "delroot", "vape", "slinky", "driplite",
			"nursultan", "celestial", "expensive", "akrien", "catlavan", "thunderhack",
			"doomsday", "exloader", "flauncher", "killaura", "autocrystal", "torohealth",
			"damageindicator", "targethud", "selfdestruct"
		};

		public static event Action<LiveFileEventItem, bool> OnFileAlert;

		public static bool IsWatching
		{
			get
			{
				lock (_sync)
				{
					return _isWatching;
				}
			}
		}

		public static int TotalEventsCount
		{
			get
			{
				lock (_sync)
				{
					return _events.Count;
				}
			}
		}

		public static int DeletedCount
		{
			get
			{
				lock (_sync)
				{
					return _deletedCount;
				}
			}
		}

		public static int ViolationCount
		{
			get
			{
				lock (_sync)
				{
					return _violationCount;
				}
			}
		}

		public static bool HasMassDeletionBurst
		{
			get
			{
				lock (_sync)
				{
					return _hasMassDeletionBurst;
				}
			}
		}

		internal static int ActiveWatchersCount
		{
			get
			{
				lock (_sync)
				{
					return _watchers.Count;
				}
			}
		}

		public static void StartWatching()
		{
			List<KeyValuePair<string, bool>> targets = CollectWatchTargets();
			lock (_sync)
			{
				if (_isWatching) return;
				_isWatching = true;
				for (int i = 0; i < targets.Count; i++)
				{
					AttachWatcherLocked(targets[i].Key, targets[i].Value);
				}
			}
		}

		public static void StopWatching()
		{
			List<FileSystemWatcher> toDispose;
			lock (_sync)
			{
				_isWatching = false;
				toDispose = new List<FileSystemWatcher>(_watchers);
				_watchers.Clear();
				_watcherRoots.Clear();
			}

			for (int i = 0; i < toDispose.Count; i++)
			{
				try
				{
					toDispose[i].EnableRaisingEvents = false;
					toDispose[i].Dispose();
				}
				catch { }
			}
		}

		public static void ClearHistory()
		{
			lock (_sync)
			{
				_events.Clear();
				_recentDeletionTimes.Clear();
				_recentModifiedThrottle.Clear();
				_deletedCount = 0;
				_violationCount = 0;
				_hasMassDeletionBurst = false;
				_lastBurstEmitUtc = DateTime.MinValue;
			}
		}

		public static List<LiveFileEventItem> GetSnapshot()
		{
			lock (_sync)
			{
				return new List<LiveFileEventItem>(_events);
			}
		}

		internal static void RegisterCustomWatchDirForTest(string dir)
		{
			if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
			string norm = NormalizeDir(dir);
			lock (_sync)
			{
				_customTestDirs.Add(norm);
				if (_isWatching)
				{
					AttachWatcherLocked(norm, true);
				}
			}
		}

		internal static void UnregisterCustomWatchDirsForTest()
		{
			List<FileSystemWatcher> toDispose = new List<FileSystemWatcher>();
			lock (_sync)
			{
				foreach (string custom in _customTestDirs)
				{
					for (int i = _watchers.Count - 1; i >= 0; i--)
					{
						FileSystemWatcher w = _watchers[i];
						string root;
						if (_watcherRoots.TryGetValue(w, out root) &&
							string.Equals(root, custom, StringComparison.OrdinalIgnoreCase))
						{
							toDispose.Add(w);
							_watchers.RemoveAt(i);
							_watcherRoots.Remove(w);
						}
					}
				}
				_customTestDirs.Clear();
			}

			for (int i = 0; i < toDispose.Count; i++)
			{
				try
				{
					toDispose[i].EnableRaisingEvents = false;
					toDispose[i].Dispose();
				}
				catch { }
			}
		}

		internal static void SimulateEventForTest(string eventType, string fullPath, string oldPath, string watchedRoot)
		{
			ProcessFsEvent(eventType, fullPath, oldPath, watchedRoot ?? "");
		}

		public static List<CheckResult> RunDetectorChecks()
		{
			List<CheckResult> results = new List<CheckResult>();
			List<LiveFileEventItem> snapshot;
			bool watching;
			int totalCount;
			int deletedCount;
			int violationCount;
			bool burst;

			lock (_sync)
			{
				watching = _isWatching;
				totalCount = _events.Count;
				deletedCount = _deletedCount;
				violationCount = _violationCount;
				burst = _hasMassDeletionBurst;
				snapshot = new List<LiveFileEventItem>(_events);
			}

			bool detected = burst || violationCount > 0;
			List<string> evLines = new List<string>();
			if (detected)
			{
				for (int i = snapshot.Count - 1; i >= 0 && evLines.Count < 35; i--)
				{
					LiveFileEventItem it = snapshot[i];
					if (!it.IsViolation && it.EventType != "Deleted") continue;
					string ts = it.Timestamp.ToString("HH:mm:ss.fff");
					if (!string.IsNullOrEmpty(it.OldPath))
					{
						evLines.Add(string.Format("[{0}] [{1}] {2}: {3} -> {4} | {5}", ts, it.RuleViolation, it.EventType, it.OldPath, it.FullPath, it.Verdict));
					}
					else
					{
						evLines.Add(string.Format("[{0}] [{1}] {2}: {3} | {4}", ts, it.RuleViolation, it.EventType, it.FullPath, it.Verdict));
					}
				}
			}

			string detail;
			if (detected)
			{
				detail = string.Format(
					"⛔ [5.08] Зафиксировано подозрительное удаление/подмена во время проверки (нарушений: {0}, удалений: {1}{2})!",
					violationCount,
					deletedCount,
					burst ? ", MASS DELETION BURST" : "");
			}
			else if (watching)
			{
				detail = string.Format(
					"Живой монитор ФС активен: зафиксировано {0} событий (удалений: {1}) — массового стирания и удаления читов не обнаружено.",
					totalCount,
					deletedCount);
			}
			else
			{
				detail = string.Format(
					"Живой монитор ФС: проверено буферных событий {0} (удалений: {1}) — нарушений 5.08 не зафиксировано.",
					totalCount,
					deletedCount);
			}

			results.Add(new CheckResult
			{
				Category = "Анти-вайп / Монитор ФС",
				Name = "Живой монитор файловой системы (анти-вайп и самоудаление 5.08)",
				Detected = detected,
				Severity = detected ? CheckSeverity.Critical : CheckSeverity.Info,
				Detail = detail,
				Evidence = detected
					? string.Join("\r\n", evLines.ToArray())
					: "Файлы .jar/.exe/.dll/.pf/.cfg и массовых удалений (>=5 за 15с) во время проверки не зафиксировано."
			});

			return results;
		}

		private static List<KeyValuePair<string, bool>> CollectWatchTargets()
		{
			List<KeyValuePair<string, bool>> list = new List<KeyValuePair<string, bool>>();
			HashSet<string> recursiveRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			HashSet<string> added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

			string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
			string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

			List<string> mcInstances = HighLevelLuytenHxdEngine.DiscoverLauncherInstanceDirectories();
			for (int i = 0; i < mcInstances.Count; i++)
			{
				TryAddTarget(mcInstances[i], true, list, recursiveRoots, added);
			}

			try
			{
				List<string> dynMods;
				HighLevelLuytenHxdEngine.ExtractRunningJvmPaths(out dynMods);
				if (dynMods != null)
				{
					for (int i = 0; i < dynMods.Count; i++)
					{
						string p = dynMods[i];
						if (string.IsNullOrEmpty(p)) continue;
						string dir = Directory.Exists(p) ? p : Path.GetDirectoryName(p);
						if (!string.IsNullOrEmpty(dir))
						{
							TryAddTarget(dir, true, list, recursiveRoots, added);
						}
					}
				}
			}
			catch { }

			TryAddTarget(Path.Combine(userProfile, "Downloads"), true, list, recursiveRoots, added);
			TryAddTarget(Path.Combine(userProfile, "Desktop"), true, list, recursiveRoots, added);

			lock (_sync)
			{
				foreach (string custom in _customTestDirs)
				{
					TryAddTarget(custom, true, list, recursiveRoots, added);
				}
			}

			TryAddTarget(Path.GetTempPath(), false, list, recursiveRoots, added);
			TryAddTarget(Path.Combine(winDir, "Prefetch"), false, list, recursiveRoots, added);
			TryAddTarget(Path.Combine(appData, @"Microsoft\Windows\Recent"), false, list, recursiveRoots, added);

			return list;
		}

		private static void TryAddTarget(
			string dir,
			bool includeSubdirs,
			List<KeyValuePair<string, bool>> list,
			HashSet<string> recursiveRoots,
			HashSet<string> added)
		{
			if (string.IsNullOrEmpty(dir)) return;
			try
			{
				if (!Directory.Exists(dir)) return;
				string norm = NormalizeDir(dir);
				if (string.IsNullOrEmpty(norm) || !added.Add(norm)) return;

				foreach (string r in recursiveRoots)
				{
					if (norm.StartsWith(r + "\\", StringComparison.OrdinalIgnoreCase))
					{
						return;
					}
				}

				if (includeSubdirs)
				{
					recursiveRoots.Add(norm);
				}
				list.Add(new KeyValuePair<string, bool>(norm, includeSubdirs));
			}
			catch { }
		}

		private static string NormalizeDir(string path)
		{
			try
			{
				return Path.GetFullPath(path).TrimEnd('\\', '/');
			}
			catch
			{
				return (path ?? "").TrimEnd('\\', '/');
			}
		}

		private static void AttachWatcherLocked(string dir, bool includeSubdirs)
		{
			foreach (string existing in _watcherRoots.Values)
			{
				if (string.Equals(existing, dir, StringComparison.OrdinalIgnoreCase))
				{
					return;
				}
			}

			try
			{
				FileSystemWatcher watcher = new FileSystemWatcher(dir);
				watcher.Filter = "*.*";
				watcher.IncludeSubdirectories = includeSubdirs;
				watcher.InternalBufferSize = 65536;
				watcher.NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite;
				watcher.Deleted += OnWatcherDeleted;
				watcher.Renamed += OnWatcherRenamed;
				watcher.Created += OnWatcherCreated;
				watcher.Changed += OnWatcherChanged;
				watcher.Error += OnWatcherError;
				watcher.EnableRaisingEvents = true;

				_watchers.Add(watcher);
				_watcherRoots[watcher] = dir;
			}
			catch { }
		}

		private static string GetWatcherRoot(object sender)
		{
			FileSystemWatcher w = sender as FileSystemWatcher;
			if (w == null) return "";
			lock (_sync)
			{
				string root;
				if (_watcherRoots.TryGetValue(w, out root)) return root;
			}
			return "";
		}

		private static void OnWatcherDeleted(object sender, FileSystemEventArgs e)
		{
			ProcessFsEvent("Deleted", e.FullPath, null, GetWatcherRoot(sender));
		}

		private static void OnWatcherRenamed(object sender, RenamedEventArgs e)
		{
			ProcessFsEvent("Renamed", e.FullPath, e.OldFullPath, GetWatcherRoot(sender));
		}

		private static void OnWatcherCreated(object sender, FileSystemEventArgs e)
		{
			ProcessFsEvent("Created", e.FullPath, null, GetWatcherRoot(sender));
		}

		private static void OnWatcherChanged(object sender, FileSystemEventArgs e)
		{
			ProcessFsEvent("Modified", e.FullPath, null, GetWatcherRoot(sender));
		}

		private static void OnWatcherError(object sender, ErrorEventArgs e)
		{
			// Buffer overflow or directory removal during watch; avoid crashing background thread
		}

		private static void ProcessFsEvent(string eventType, string fullPath, string oldPath, string watchedRoot)
		{
			try
			{
				if (string.IsNullOrEmpty(fullPath)) return;
				string fullLow = fullPath.Replace('/', '\\').ToLowerInvariant();
				string oldLow = (oldPath ?? "").Replace('/', '\\').ToLowerInvariant();

				if (IsBenignNoise(eventType, fullLow, oldLow)) return;

				bool isCheat = ContainsCheatIndicator(fullLow) || (!string.IsNullOrEmpty(oldLow) && ContainsCheatIndicator(oldLow));
				bool isTargetExt = HasWatchedExtension(fullLow) || (!string.IsNullOrEmpty(oldLow) && HasWatchedExtension(oldLow));
				bool isSysCfg = IsSuspiciousConfigPath(fullLow) || (!string.IsNullOrEmpty(oldLow) && IsSuspiciousConfigPath(oldLow));

				if (eventType == "Created" || eventType == "Modified")
				{
					if (!isCheat && !isTargetExt && !isSysCfg)
					{
						return;
					}
					if (eventType == "Modified")
					{
						DateTime nowUtc = DateTime.UtcNow;
						lock (_sync)
						{
							DateTime prev;
							if (_recentModifiedThrottle.TryGetValue(fullLow, out prev) && (nowUtc - prev).TotalSeconds < 2.0)
							{
								return;
							}
							_recentModifiedThrottle[fullLow] = nowUtc;
							if (_recentModifiedThrottle.Count > 512)
							{
								_recentModifiedThrottle.Clear();
							}
						}
					}
				}

				DateTime now = DateTime.Now;
				DateTime nowUtcBurst = DateTime.UtcNow;
				LiveFileEventItem item = BuildEventItem(now, eventType, fullPath, oldPath, watchedRoot, isCheat, isTargetExt, isSysCfg);
				LiveFileEventItem burstItem = null;
				bool fireCritical = item.IsViolation && item.Severity == CheckSeverity.Critical;

				lock (_sync)
				{
					AddEventLocked(item);

					if (eventType == "Deleted")
					{
						_deletedCount++;
						_recentDeletionTimes.Enqueue(nowUtcBurst);
						while (_recentDeletionTimes.Count > 0 && (nowUtcBurst - _recentDeletionTimes.Peek()).TotalSeconds > BurstWindowSeconds)
						{
							_recentDeletionTimes.Dequeue();
						}

						if (_recentDeletionTimes.Count >= BurstThresholdCount)
						{
							_hasMassDeletionBurst = true;
							fireCritical = true;
							if ((nowUtcBurst - _lastBurstEmitUtc).TotalSeconds >= 5.0)
							{
								_lastBurstEmitUtc = nowUtcBurst;
								burstItem = new LiveFileEventItem
								{
									Timestamp = now,
									EventType = "MassDeletionBurst",
									FullPath = fullPath,
									OldPath = "",
									WatchedRoot = watchedRoot,
									Verdict = string.Format("МАССОВОЕ УДАЛЕНИЕ ФАЙЛОВ ({0} удалений за {1}с)!", _recentDeletionTimes.Count, BurstWindowSeconds),
									RuleViolation = "5.08",
									Details = string.Format("Последний удалённый объект: {0} (корень: {1})", fullPath, watchedRoot),
									Severity = CheckSeverity.Critical,
									IsViolation = true
								};
								AddEventLocked(burstItem);
								_violationCount++;
							}
						}
					}

					if (item.IsViolation)
					{
						_violationCount++;
					}
				}

				Action<LiveFileEventItem, bool> handler = OnFileAlert;
				if (handler != null)
				{
					try { handler(item, item.IsViolation && item.Severity == CheckSeverity.Critical); }
					catch { }

					if (burstItem != null)
					{
						try { handler(burstItem, true); }
						catch { }
					}
				}
			}
			catch { }
		}

		private static void AddEventLocked(LiveFileEventItem item)
		{
			if (_events.Count >= MaxHistoryItems)
			{
				_events.RemoveAt(0);
			}
			_events.Add(item);
		}

		private static LiveFileEventItem BuildEventItem(
			DateTime now,
			string eventType,
			string fullPath,
			string oldPath,
			string watchedRoot,
			bool isCheat,
			bool isTargetExt,
			bool isSysCfg)
		{
			bool isViolation = false;
			CheckSeverity severity = CheckSeverity.Info;
			string rule = "ИНФО";
			string verdict = "Обычная файловая операция";
			string ext = Path.GetExtension(fullPath ?? "").ToLowerInvariant();
			string oldExt = Path.GetExtension(oldPath ?? "").ToLowerInvariant();

			if (eventType == "Deleted")
			{
				if (isCheat)
				{
					isViolation = true;
					severity = CheckSeverity.Critical;
					rule = "5.08";
					verdict = "Удаление чит-файла / артефакта SystemDLC во время проверки!";
				}
				else if (isTargetExt || isSysCfg)
				{
					isViolation = true;
					severity = CheckSeverity.Critical;
					rule = "5.08";
					verdict = "Удаление критичного файла (" + (string.IsNullOrEmpty(ext) ? "cfg" : ext) + ") во время проверки!";
				}
				else
				{
					verdict = "Удаление файла/папки";
				}
			}
			else if (eventType == "Renamed")
			{
				bool disguisedExt = HasWatchedExtension(oldExt) && !HasWatchedExtension(ext);
				if (isCheat)
				{
					isViolation = true;
					severity = CheckSeverity.Critical;
					rule = "5.08";
					verdict = "Переименование чит-файла / мода во время проверки!";
				}
				else if (disguisedExt)
				{
					isViolation = true;
					severity = CheckSeverity.Critical;
					rule = "5.08";
					verdict = string.Format("Подмена расширения при проверке ({0} -> {1})!", oldExt, string.IsNullOrEmpty(ext) ? "(без расш.)" : ext);
				}
				else if (isTargetExt || isSysCfg)
				{
					isViolation = true;
					severity = CheckSeverity.Critical;
					rule = "5.08";
					verdict = "Переименование .jar/.exe/.dll/.pf/.cfg во время проверки!";
				}
				else
				{
					verdict = "Переименование объекта";
				}
			}
			else if (eventType == "Created")
			{
				if (isCheat)
				{
					isViolation = true;
					severity = CheckSeverity.Critical;
					rule = "5.01";
					verdict = "Создание/распаковка файла с сигнатурой чита!";
				}
				else
				{
					verdict = "Создан контролируемый файл (" + ext + ")";
				}
			}
			else
			{
				if (isCheat)
				{
					isViolation = true;
					severity = CheckSeverity.Warning;
					rule = "5.01";
					verdict = "Изменение файла с чит-сигнатурой";
				}
				else
				{
					verdict = "Изменён контролируемый файл (" + ext + ")";
				}
			}

			StringBuilder sb = new StringBuilder();
			sb.Append(eventType);
			sb.Append(": ");
			if (!string.IsNullOrEmpty(oldPath))
			{
				sb.Append(oldPath).Append(" -> ");
			}
			sb.Append(fullPath);
			if (!string.IsNullOrEmpty(watchedRoot))
			{
				sb.Append(" [корень: ").Append(watchedRoot).Append("]");
			}

			return new LiveFileEventItem
			{
				Timestamp = now,
				EventType = eventType,
				FullPath = fullPath,
				OldPath = oldPath ?? "",
				WatchedRoot = watchedRoot ?? "",
				Verdict = verdict,
				RuleViolation = rule,
				Details = sb.ToString(),
				Severity = severity,
				IsViolation = isViolation
			};
		}

		private static bool IsBenignNoise(string eventType, string fullLow, string oldLow)
		{
			if (fullLow.Contains("mccheatchecker") || fullLow.Contains("verify_phase") ||
				fullLow.Contains(@"\antigravity\") || fullLow.Contains(@"\.gemini\antigravity"))
			{
				return true;
			}
			if (oldLow.Contains("mccheatchecker") || oldLow.Contains("verify_phase") ||
				oldLow.Contains(@"\antigravity\") || oldLow.Contains(@"\.gemini\antigravity"))
			{
				return true;
			}

			string fn = Path.GetFileName(fullLow);
			if (fn == "desktop.ini" || fn == "thumbs.db" || fn == "session.lock" || fn == "level.dat_old" ||
				fn == "latest.log" || fn == "debug.log" || fn.StartsWith("~$"))
			{
				return true;
			}

			if (fullLow.Contains(@"\temp\lwjgl") || fullLow.Contains(@"\temp\jna-") ||
				fullLow.Contains(@"\crash-reports\") || fullLow.Contains(@"\screenshots\"))
			{
				return true;
			}

			if (fullLow.EndsWith(".crdownload") || fullLow.EndsWith(".opdownload") || fullLow.EndsWith(".part"))
			{
				if (!ContainsCheatIndicator(fullLow)) return true;
			}

			if (fullLow.EndsWith(".tmp"))
			{
				if (!ContainsCheatIndicator(fullLow)) return true;
			}

			if (fullLow.EndsWith(".ps1") && (fn.StartsWith("__psscriptpolicytest") || fullLow.Contains(@"\temp\")))
			{
				if (!ContainsCheatIndicator(fullLow)) return true;
			}

			if (eventType != "Deleted" && (fullLow.Contains(@"\saves\") || fullLow.Contains(@"\assets\") || fullLow.Contains(@"\logs\")))
			{
				if (!ContainsCheatIndicator(fullLow) && !HasWatchedExtension(fullLow))
				{
					return true;
				}
			}

			return false;
		}

		private static bool HasWatchedExtension(string pathOrExtLower)
		{
			if (string.IsNullOrEmpty(pathOrExtLower)) return false;
			string ext = pathOrExtLower.StartsWith(".") ? pathOrExtLower : Path.GetExtension(pathOrExtLower);
			for (int i = 0; i < WatchedExtensions.Length; i++)
			{
				if (ext == WatchedExtensions[i]) return true;
			}
			return false;
		}

		private static bool IsSuspiciousConfigPath(string low)
		{
			if (string.IsNullOrEmpty(low)) return false;
			string fn = Path.GetFileName(low);
			if (fn == "history.db" || fn == "wpndatabase.db" || fn == "system.cfg" ||
				fn == "safemod.cfg" || fn == "safemod.json" || fn == "license.json" || fn == "license.key")
			{
				return true;
			}
			if (low.Contains(@"\systemdlc\") || low.Contains(@"\systemclient\"))
			{
				return true;
			}
			return low.Contains(@"\system\") && (low.Contains("minecraft") || low.EndsWith(".cfg") || low.EndsWith(".json"));
		}

		private static bool ContainsCheatIndicator(string low)
		{
			if (string.IsNullOrEmpty(low)) return false;
			for (int i = 0; i < CheatTokens.Length; i++)
			{
				if (low.Contains(CheatTokens[i])) return true;
			}
			if (HighLevelLuytenHxdEngine.ContainsWordToken(low, "safemod") &&
				!low.Contains("safemode") && !low.Contains("safeboot"))
			{
				return true;
			}
			return false;
		}
	}
}
