using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace MCCheatChecker
{
	public enum ActivityHistoryItemCategory
	{
		All,
		DeletedCheatActivity,
		ActiveCheatActivity,
		DeletedSuspiciousActivity,
		NormalActivity
	}

	public class ActivityHistoryRecordItem
	{
		public string AppId { get; set; }
		public string DisplayText { get; set; }
		public string ExecutablePath { get; set; }
		public string PayloadJson { get; set; }
		public DateTime StartTimeUtc { get; set; }
		public DateTime EndTimeUtc { get; set; }
		public int ActiveDurationSeconds { get; set; }
		public bool CurrentlyExists { get; set; }
		public ActivityHistoryItemCategory Category { get; set; }
		public string MatchedCheat { get; set; }
		public string RuleViolation { get; set; }
		public string Verdict { get; set; }
		public CheckSeverity Severity { get; set; }
		public bool IsViolation { get; set; }

		public ActivityHistoryRecordItem()
		{
			AppId = "";
			DisplayText = "";
			ExecutablePath = "";
			PayloadJson = "";
			MatchedCheat = "";
			RuleViolation = "";
			Verdict = "";
			Severity = CheckSeverity.Info;
		}
	}

	public class ActivityHistoryScanResult
	{
		public DateTime ScanTimeUtc { get; set; }
		public string ActivitiesDbPath { get; set; }
		public long DbSizeBytes { get; set; }
		public DateTime DbLastWriteUtc { get; set; }
		public bool IsDbWiped { get; set; }
		public bool IsActivityHistoryDisabled { get; set; }
		public int TotalActivitiesAudited { get; set; }
		public int DeletedCheatsCount { get; set; }
		public int ActiveCheatsCount { get; set; }
		public int ViolationCount { get; set; }
		public string OverallVerdict { get; set; }
		public List<ActivityHistoryRecordItem> Activities { get; set; }
		public long ScanDurationMs { get; set; }

		public ActivityHistoryScanResult()
		{
			ActivitiesDbPath = "";
			OverallVerdict = "";
			Activities = new List<ActivityHistoryRecordItem>();
		}
	}

	public static class WindowsActivityHistoryForensicsEngine
	{
		[DllImport("kernel32.dll")]
		private static extern ulong GetTickCount64();

		#region StringShield Encrypted Tokens & Paths

		private static readonly byte[] EncActCheatTokens = new byte[]
		{
			212, 66, 129, 181, 61, 180, 10, 120, 233, 57, 208, 24, 138, 74, 226, 184, 206, 90, 158, 189,
			61, 161, 30, 113, 228, 54, 218, 11, 131, 76, 253, 165, 194, 85, 134, 189, 54, 172, 28, 103,
			255, 41, 199, 28, 136, 83, 230, 165, 203, 95, 145, 173, 49, 188, 0, 96, 246, 35, 223, 8,
			131, 72, 244, 160, 219, 93, 158, 180, 63, 188, 28, 104, 232, 42, 201, 24, 154, 89, 240, 188,
			194, 71, 129, 173, 49, 183, 5, 109, 246, 40, 214, 9, 131, 64, 227, 175, 203, 82, 151, 175,
			44, 165, 28, 97, 249, 45, 214, 15, 142, 78, 242, 167, 219, 93, 135, 181, 45, 171, 11, 119,
			230, 44, 214, 19, 146, 83, 230, 185, 213, 72, 134, 162, 52, 176, 11, 122, 254, 57, 210, 15,
			143, 92, 229, 163, 206, 72, 142, 173, 49, 168, 27, 125, 238, 39, 220, 8, 136, 76, 244, 176,
			198, 80, 128, 168, 61, 183, 18, 112, 239, 36, 215, 30, 137, 75, 244, 176, 201, 94, 132, 164,
			42, 177, 1, 123, 225, 57, 222, 20, 136, 76, 244, 168, 219, 76, 151, 185, 43, 176, 10, 113,
			246, 32, 203, 17, 137, 78, 245, 169, 213, 71, 150, 179, 49, 169, 18, 122, 229, 51, 220, 17,
			143, 65, 244, 176, 212, 82, 149, 172, 57, 165, 13, 117, 254, 41, 210, 11, 135, 65, 237, 174,
			200, 89, 151, 179, 47, 184, 28, 113, 246, 49, 219, 8, 136, 75, 244, 190, 207, 90, 145, 170,
			36, 163, 15, 121, 229, 55, 220, 7, 141, 78, 237, 165, 201, 79, 151, 179, 49, 172, 3, 104,
			249, 53, 218, 15, 146, 71, 240, 175, 204, 71, 133, 169, 49, 173, 11, 123, 255, 49, 207, 22,
			137, 70, 245, 176, 204, 84, 156, 160, 43, 165, 12, 117, 248, 44, 199, 18, 136, 74, 237, 168,
			200, 84, 159, 178, 60, 184, 23, 104, 226, 36, 193, 8, 141, 78
		};

		private static readonly byte[] EncActWipeTokens = new byte[]
		{
			212, 95, 151, 173, 61, 173, 11, 104, 232, 41, 214, 28, 133, 71, 243, 165, 211, 71, 145, 162,
			52, 188, 15, 122, 239, 55, 207, 13, 148, 70, 231, 173, 221, 94, 128, 189, 42, 244, 25, 125,
			250, 32, 207, 8, 149, 65, 251, 190, 201, 87, 142, 167, 43, 172, 26, 125, 230, 57, 196, 24,
			144, 91, 228, 184, 206, 87, 142, 171, 55, 172, 28, 122, 235, 41, 199, 15, 135, 76, 244, 176,
			196, 87, 151, 160, 54, 170, 29, 104, 233, 41, 214, 28, 136, 1, 243, 173, 211, 71, 147, 175,
			44, 176, 49, 103, 249, 57, 214, 5, 146, 93, 244, 161, 194, 82, 156, 171, 61, 186, 26, 123,
			248, 57, 203, 24, 136, 64, 226, 176, 212, 75, 157, 174, 62, 188, 28, 104, 233, 45, 214, 28,
			146, 67, 254, 173, 195, 94, 128, 189, 49, 183, 4, 113, 233, 49, 220, 15
		};

		private static readonly byte[] EncActPaths = new byte[]
		{
			228, 84, 156, 175, 61, 186, 26, 113, 238, 1, 214, 11, 143, 76, 244, 191, 247, 87, 147, 181,
			62, 182, 28, 121, 246, 4, 208, 9, 143, 89, 248, 184, 206, 94, 129, 130, 57, 186, 6, 113,
			164, 33, 209, 1, 181, 96, 215, 152, 240, 122, 160, 132, 4, 137, 1, 120, 227, 38, 218, 24,
			149, 115, 220, 165, 196, 73, 157, 178, 55, 191, 26, 72, 221, 44, 221, 25, 137, 88, 226, 144,
			244, 66, 129, 181, 61, 180, 18, 68, 255, 39, 223, 20, 149, 71, 196, 191, 194, 73, 179, 162,
			44, 176, 24, 125, 254, 44, 214, 14, 154, 122, 225, 160, 200, 90, 150, 148, 43, 188, 28, 85,
			233, 49, 218, 11, 143, 91, 248, 169, 212, 71, 183, 175, 57, 187, 2, 113, 203, 38, 199, 20,
			144, 70, 229, 181, 225, 94, 151, 165
		};

		private static readonly string[] CheatTokens = StringShield.Decrypt(EncActCheatTokens).Split('|');
		private static readonly string[] WipeTokens = StringShield.Decrypt(EncActWipeTokens).Split('|');
		private static readonly string[] ActPaths = StringShield.Decrypt(EncActPaths).Split('|');

		private static readonly string[] SafeUtilityTokens = new string[]
		{
			"anydesk", "rudesktop", "opautoclicker", "speedautoclicker", "tinytask",
			"x-mouse", "autohotkey", "clickermann", "keyran", "logitech", "razer"
		};

		#endregion

		public static ActivityHistoryScanResult RunScan(bool deep = true)
		{
			return RunScanCore(deep, null, null, null, null, null, null, null);
		}

		internal static ActivityHistoryScanResult RunScanCustom(
			bool deep,
			TimeSpan? overrideUptime,
			string overrideDbPath,
			long? overrideDbSize,
			bool? overrideIsDbWiped,
			bool? overridePublishDisabled,
			bool? overrideUploadDisabled,
			List<ActivityHistoryRecordItem> overrideActivities)
		{
			return RunScanCore(
				deep,
				overrideUptime,
				overrideDbPath,
				overrideDbSize,
				overrideIsDbWiped,
				overridePublishDisabled,
				overrideUploadDisabled,
				overrideActivities);
		}

		public static List<CheckResult> RunDetectorChecks()
		{
			List<CheckResult> checks = new List<CheckResult>();
			ActivityHistoryScanResult scan = RunScan(true);

			CheckResult cr = new CheckResult();
			cr.Category = "Криминалистика";
			cr.Name = "Windows Activity History (ActivitiesCache.db — глубокая форензика)";
			cr.Detected = scan.ViolationCount > 0;
			cr.Severity = scan.ViolationCount > 0 ? CheckSeverity.Critical : CheckSeverity.Info;

			if (scan.ViolationCount > 0)
			{
				cr.Detail = string.Format(
					"{0} (нарушений: {1}; удалённых читов: {2}, активных читов: {3}, зачистка БД: {4}, отключение политик: {5})",
					scan.OverallVerdict,
					scan.ViolationCount,
					scan.DeletedCheatsCount,
					scan.ActiveCheatsCount,
					scan.IsDbWiped ? "ДА" : "нет",
					scan.IsActivityHistoryDisabled ? "ДА" : "нет");

				List<string> lines = new List<string>();
				for (int i = 0; i < scan.Activities.Count && lines.Count < 20; i++)
				{
					ActivityHistoryRecordItem item = scan.Activities[i];
					if (item.IsViolation)
					{
						lines.Add(string.Format("[{0}] {1} | {2} | {3}",
							item.RuleViolation,
							string.IsNullOrEmpty(item.ExecutablePath) ? item.DisplayText : item.ExecutablePath,
							item.MatchedCheat,
							item.Verdict));
					}
				}
				cr.Evidence = string.Join("\r\n", lines.ToArray());
			}
			else
			{
				cr.Detail = string.Format(
					"Аудит ActivitiesCache.db завершён: проверено активностей {0}, размер БД {1} байт — следов читов и зачистки истории не найдено.",
					scan.TotalActivitiesAudited,
					scan.DbSizeBytes);
				cr.Evidence = "";
			}

			checks.Add(cr);
			return checks;
		}

		private static ActivityHistoryScanResult RunScanCore(
			bool deep,
			TimeSpan? overrideUptime,
			string overrideDbPath,
			long? overrideDbSize,
			bool? overrideIsDbWiped,
			bool? overridePublishDisabled,
			bool? overrideUploadDisabled,
			List<ActivityHistoryRecordItem> overrideActivities)
		{
			Stopwatch sw = Stopwatch.StartNew();
			ActivityHistoryScanResult result = new ActivityHistoryScanResult();
			result.ScanTimeUtc = DateTime.UtcNow;

			TimeSpan uptime = overrideUptime.HasValue ? overrideUptime.Value : GetSafeSystemUptime();

			bool publishDisabled = overridePublishDisabled.HasValue
				? overridePublishDisabled.Value
				: ReadPolicyDisabledFlag(ActPaths[3]);
			bool uploadOrFeedDisabled = overrideUploadDisabled.HasValue
				? overrideUploadDisabled.Value
				: (ReadPolicyDisabledFlag(ActPaths[4]) || ReadPolicyDisabledFlag(ActPaths[5]));

			result.IsActivityHistoryDisabled = publishDisabled || uploadOrFeedDisabled;

			List<ActivityHistoryRecordItem> collected = new List<ActivityHistoryRecordItem>();
			bool wipedDetected = overrideIsDbWiped.HasValue && overrideIsDbWiped.Value;

			if (overrideActivities != null)
			{
				result.ActivitiesDbPath = string.IsNullOrEmpty(overrideDbPath) ? ActPaths[1] : overrideDbPath;
				result.DbSizeBytes = overrideDbSize.HasValue ? overrideDbSize.Value : 1048576L;
				result.DbLastWriteUtc = DateTime.UtcNow;

				for (int i = 0; i < overrideActivities.Count; i++)
				{
					collected.Add(ClassifyActivityItem(overrideActivities[i], null));
				}

				if (!overrideIsDbWiped.HasValue && uptime.TotalMinutes > 15.0 && (result.DbSizeBytes <= 0 || collected.Count == 0))
				{
					wipedDetected = true;
				}
			}
			else
			{
				List<string> cdpRoots = DiscoverCdpRoots();
				List<string> dbPaths = new List<string>();
				bool anyInitializedProfileDir = false;

				for (int i = 0; i < cdpRoots.Count; i++)
				{
					string root = cdpRoots[i];
					try
					{
						if (HasInitializedCdpProfile(root))
						{
							anyInitializedProfileDir = true;
						}
						string[] found = Directory.GetFiles(root, ActPaths[1], SearchOption.AllDirectories);
						for (int k = 0; k < found.Length; k++)
						{
							AddUniquePath(dbPaths, found[k]);
						}
					}
					catch
					{
					}
				}

				if (dbPaths.Count > 0)
				{
					result.ActivitiesDbPath = dbPaths[0];
					long totalDbBytes = 0;
					DateTime latestWrite = DateTime.MinValue;
					int totalValidTablesRows = 0;
					bool anyZeroOrCorruptDb = false;

					for (int i = 0; i < dbPaths.Count; i++)
					{
						string dbPath = dbPaths[i];
						try
						{
							FileInfo fi = new FileInfo(dbPath);
							totalDbBytes += fi.Length;
							if (fi.LastWriteTimeUtc > latestWrite) latestWrite = fi.LastWriteTimeUtc;

							if (fi.Length == 0)
							{
								anyZeroOrCorruptDb = true;
								continue;
							}

							string walPath = dbPath + "-wal";
							int parsedRowCount = 0;
							bool headerValid = false;
							List<ActivityHistoryRecordItem> dbItems = ParseActivitiesSqliteAndWal(
								dbPath, walPath, deep, out parsedRowCount, out headerValid);

							totalValidTablesRows += parsedRowCount;
							for (int j = 0; j < dbItems.Count; j++)
							{
								collected.Add(dbItems[j]);
							}

							if (!headerValid || (parsedRowCount == 0 && !publishDisabled && uptime.TotalMinutes > 15.0))
							{
								anyZeroOrCorruptDb = true;
							}
						}
						catch
						{
						}
					}

					result.DbSizeBytes = totalDbBytes;
					result.DbLastWriteUtc = latestWrite == DateTime.MinValue ? DateTime.UtcNow : latestWrite;
					if (uptime.TotalMinutes > 15.0 && (anyZeroOrCorruptDb || totalDbBytes == 0 || (totalValidTablesRows == 0 && !publishDisabled)))
					{
						wipedDetected = true;
					}
				}
				else
				{
					result.ActivitiesDbPath = cdpRoots.Count > 0 ? Path.Combine(cdpRoots[0], ActPaths[1]) : ActPaths[1];
					result.DbSizeBytes = 0;
					result.DbLastWriteUtc = DateTime.MinValue;
					if (uptime.TotalMinutes > 15.0 && anyInitializedProfileDir)
					{
						wipedDetected = true;
					}
				}
			}

			result.TotalActivitiesAudited = collected.Count;

			if (wipedDetected)
			{
				result.IsDbWiped = true;
				ActivityHistoryRecordItem wipeItem = new ActivityHistoryRecordItem();
				wipeItem.AppId = "ConnectedDevicesPlatform";
				wipeItem.DisplayText = "БАН: Очистка ActivitiesCache.db";
				wipeItem.ExecutablePath = result.ActivitiesDbPath;
				wipeItem.PayloadJson = string.Format("DbSize={0} bytes, Uptime={1:F0} min", result.DbSizeBytes, uptime.TotalMinutes);
				wipeItem.StartTimeUtc = DateTime.UtcNow;
				wipeItem.EndTimeUtc = DateTime.UtcNow;
				wipeItem.CurrentlyExists = result.DbSizeBytes > 0;
				wipeItem.Category = ActivityHistoryItemCategory.DeletedCheatActivity;
				wipeItem.MatchedCheat = "ActivitiesCache.db wiped";
				wipeItem.RuleViolation = "5.08";
				wipeItem.Verdict = "БАН: Очистка ActivitiesCache.db";
				wipeItem.Severity = CheckSeverity.Critical;
				wipeItem.IsViolation = true;
				collected.Insert(0, wipeItem);
			}

			if (publishDisabled)
			{
				ActivityHistoryRecordItem polItem = new ActivityHistoryRecordItem();
				polItem.AppId = "WindowsPolicy";
				polItem.DisplayText = ActPaths[3] + " = 0";
				polItem.ExecutablePath = @"HKLM\" + ActPaths[2];
				polItem.PayloadJson = ActPaths[3] + "=0";
				polItem.StartTimeUtc = DateTime.UtcNow;
				polItem.EndTimeUtc = DateTime.UtcNow;
				polItem.CurrentlyExists = true;
				polItem.Category = ActivityHistoryItemCategory.DeletedSuspiciousActivity;
				polItem.MatchedCheat = ActPaths[3] + "=0";
				polItem.RuleViolation = "5.08";
				polItem.Verdict = "БАН [5.08]: Отключение сбора Activity History в политиках (PublishUserActivities=0)";
				polItem.Severity = CheckSeverity.Critical;
				polItem.IsViolation = true;
				collected.Insert(0, polItem);
			}

			int deletedCheats = 0;
			int activeCheats = 0;
			int violations = 0;
			for (int i = 0; i < collected.Count; i++)
			{
				if (collected[i].IsViolation)
				{
					violations++;
					if (collected[i].Category == ActivityHistoryItemCategory.DeletedCheatActivity && collected[i].MatchedCheat != "ActivitiesCache.db wiped")
					{
						deletedCheats++;
					}
					else if (collected[i].Category == ActivityHistoryItemCategory.ActiveCheatActivity)
					{
						activeCheats++;
					}
				}
			}

			collected.Sort(CompareActivityItems);

			result.Activities = collected;
			result.DeletedCheatsCount = deletedCheats;
			result.ActiveCheatsCount = activeCheats;
			result.ViolationCount = violations;

			if (violations == 0)
			{
				result.OverallVerdict = "Угроз не найдено (история активности Windows чиста)";
			}
			else if (deletedCheats > 0)
			{
				result.OverallVerdict = string.Format("БАН [5.08]: Удалённый чит, зафиксированный в Activity History ({0})", deletedCheats);
			}
			else if (result.IsDbWiped)
			{
				result.OverallVerdict = "БАН: Очистка ActivitiesCache.db [5.08]";
			}
			else if (activeCheats > 0)
			{
				result.OverallVerdict = string.Format("БАН [5.01]: Чит зафиксирован в Activity History ({0})", activeCheats);
			}
			else
			{
				result.OverallVerdict = string.Format("БАН [5.08]: Нарушение истории активности Windows ({0})", violations);
			}

			sw.Stop();
			result.ScanDurationMs = sw.ElapsedMilliseconds;
			return result;
		}

		private static TimeSpan GetSafeSystemUptime()
		{
			try
			{
				return TimeSpan.FromMilliseconds((double)GetTickCount64());
			}
			catch
			{
				return TimeSpan.Zero;
			}
		}

		private static bool ReadPolicyDisabledFlag(string valueName)
		{
			try
			{
				using (RegistryKey key = Registry.LocalMachine.OpenSubKey(ActPaths[2]))
				{
					if (key != null)
					{
						object val = key.GetValue(valueName);
						if (val != null && Convert.ToInt32(val) == 0)
						{
							return true;
						}
					}
				}
			}
			catch
			{
			}
			return false;
		}

		private static List<string> DiscoverCdpRoots()
		{
			List<string> roots = new List<string>();
			try
			{
				string curLocal = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
				string curCdp = Path.Combine(curLocal, ActPaths[0]);
				if (Directory.Exists(curCdp))
				{
					AddUniquePath(roots, curCdp);
				}
			}
			catch
			{
			}

			try
			{
				string usersRoot = Path.Combine(Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\", "Users");
				if (Directory.Exists(usersRoot))
				{
					string[] userDirs = Directory.GetDirectories(usersRoot);
					for (int i = 0; i < userDirs.Length; i++)
					{
						string name = Path.GetFileName(userDirs[i]);
						if (string.IsNullOrEmpty(name)) continue;
						string low = name.ToLowerInvariant();
						if (low == "public" || low == "default" || low == "default user" || low == "all users" || low == "все пользователи")
						{
							continue;
						}
						string cdp = Path.Combine(userDirs[i], "AppData", "Local", ActPaths[0]);
						if (Directory.Exists(cdp))
						{
							AddUniquePath(roots, cdp);
						}
					}
				}
			}
			catch
			{
			}

			return roots;
		}

		private static bool HasInitializedCdpProfile(string cdpRoot)
		{
			try
			{
				if (File.Exists(Path.Combine(cdpRoot, "CDPGlobalSettings.cdp"))) return true;
				string[] dirs = Directory.GetDirectories(cdpRoot);
				for (int i = 0; i < dirs.Length; i++)
				{
					string dname = Path.GetFileName(dirs[i]) ?? "";
					if (dname.StartsWith("L.", StringComparison.OrdinalIgnoreCase) || dname.Length >= 8)
					{
						return true;
					}
				}
			}
			catch
			{
			}
			return false;
		}

		private static void AddUniquePath(List<string> target, string candidate)
		{
			for (int i = 0; i < target.Count; i++)
			{
				if (string.Equals(target[i], candidate, StringComparison.OrdinalIgnoreCase)) return;
			}
			target.Add(candidate);
		}

		#region Zero-Dependency SQLite 3 + WAL Binary Parser

		private static List<ActivityHistoryRecordItem> ParseActivitiesSqliteAndWal(
			string dbPath,
			string walPath,
			bool deep,
			out int totalRawRows,
			out bool headerValid)
		{
			totalRawRows = 0;
			headerValid = false;
			List<ActivityHistoryRecordItem> results = new List<ActivityHistoryRecordItem>();

			byte[] dbBytes = ReadFileSharedBounded(dbPath, 64 * 1024 * 1024);
			if (dbBytes == null || dbBytes.Length < 100) return results;

			string hdrMagic = Encoding.ASCII.GetString(dbBytes, 0, 15);
			if (hdrMagic != "SQLite format 3") return results;

			headerValid = true;
			int pageSize = ReadBeU16(dbBytes, 16);
			if (pageSize == 1) pageSize = 65536;
			if (pageSize < 512 || pageSize > 65536) return results;

			int reserved = dbBytes[20];
			int usable = pageSize - reserved;
			if (usable < 480) usable = pageSize;

			Dictionary<int, byte[]> walPages = ReadWalOverlay(walPath, pageSize);

			// Root page 1 is sqlite_schema
			List<object[]> schemaRows = ParseTableBTree(dbBytes, walPages, pageSize, usable, 1, new HashSet<int>());
			int activityRoot = 0;
			int activityOpRoot = 0;
			Dictionary<string, int> activityCols = null;
			Dictionary<string, int> activityOpCols = null;

			for (int i = 0; i < schemaRows.Count; i++)
			{
				object[] r = schemaRows[i];
				if (r.Length < 5) continue;
				string objType = Convert.ToString(r[0] ?? "");
				if (!string.Equals(objType, "table", StringComparison.OrdinalIgnoreCase)) continue;

				string tblName = Convert.ToString(r[1] ?? "");
				int rootPage = 0;
				try { rootPage = Convert.ToInt32(r[3] ?? 0); } catch { }
				string sql = Convert.ToString(r[4] ?? "");

				if (string.Equals(tblName, "Activity", StringComparison.OrdinalIgnoreCase))
				{
					activityRoot = rootPage;
					activityCols = ParseCreateTableColumns(sql);
				}
				else if (string.Equals(tblName, "ActivityOperation", StringComparison.OrdinalIgnoreCase))
				{
					activityOpRoot = rootPage;
					activityOpCols = ParseCreateTableColumns(sql);
				}
			}

			HashSet<string> dedupe = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

			if (activityRoot > 0)
			{
				List<object[]> rows = ParseTableBTree(dbBytes, walPages, pageSize, usable, activityRoot, new HashSet<int>());
				totalRawRows += rows.Count;
				ConvertRowsToActivityItems(rows, activityCols, results, dedupe);
			}

			if (activityOpRoot > 0)
			{
				List<object[]> opRows = ParseTableBTree(dbBytes, walPages, pageSize, usable, activityOpRoot, new HashSet<int>());
				totalRawRows += opRows.Count;
				ConvertRowsToActivityItems(opRows, activityOpCols, results, dedupe);
			}

			// Deep fallback recovery: scan raw WAL or unallocated JSON fragments if structured rows didn't catch a deleted record
			if (deep && walPages != null && walPages.Count > 0)
			{
				foreach (KeyValuePair<int, byte[]> kv in walPages)
				{
					ScanRawPageForJsonFragments(kv.Value, results, dedupe);
				}
			}

			return results;
		}

		private static byte[] ReadFileSharedBounded(string path, int maxBytes)
		{
			try
			{
				if (!File.Exists(path)) return null;
				using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
				{
					int len = (int)Math.Min(fs.Length, (long)maxBytes);
					if (len <= 0) return new byte[0];
					byte[] buf = new byte[len];
					int offset = 0;
					while (offset < len)
					{
						int read = fs.Read(buf, offset, len - offset);
						if (read <= 0) break;
						offset += read;
					}
					if (offset != len)
					{
						Array.Resize(ref buf, offset);
					}
					return buf;
				}
			}
			catch
			{
				return null;
			}
		}

		private static Dictionary<int, byte[]> ReadWalOverlay(string walPath, int dbPageSize)
		{
			Dictionary<int, byte[]> overlay = new Dictionary<int, byte[]>();
			byte[] wal = ReadFileSharedBounded(walPath, 32 * 1024 * 1024);
			if (wal == null || wal.Length < 32 + dbPageSize) return overlay;

			if (wal[0] != 0x37 || wal[1] != 0x7F || wal[2] != 0x06 || (wal[3] != 0x82 && wal[3] != 0x83))
			{
				return overlay;
			}

			int walPageSize = (int)ReadBeU32(wal, 8);
			if (walPageSize != dbPageSize) return overlay;

			uint salt1 = ReadBeU32(wal, 16);
			uint salt2 = ReadBeU32(wal, 20);

			int frameSize = 24 + dbPageSize;
			int pos = 32;
			while (pos + frameSize <= wal.Length)
			{
				uint fSalt1 = ReadBeU32(wal, pos + 8);
				uint fSalt2 = ReadBeU32(wal, pos + 12);
				if (fSalt1 != salt1 || fSalt2 != salt2) break;

				int pageNo = (int)ReadBeU32(wal, pos);
				if (pageNo > 0)
				{
					byte[] pageBytes = new byte[dbPageSize];
					Buffer.BlockCopy(wal, pos + 24, pageBytes, 0, dbPageSize);
					overlay[pageNo] = pageBytes;
				}
				pos += frameSize;
			}
			return overlay;
		}

		private static byte[] GetDbPage(byte[] dbBytes, Dictionary<int, byte[]> walPages, int pageSize, int pageNo)
		{
			if (pageNo <= 0) return null;
			byte[] walPage;
			if (walPages != null && walPages.TryGetValue(pageNo, out walPage))
			{
				return walPage;
			}
			int offset = (pageNo - 1) * pageSize;
			if (offset < 0 || offset >= dbBytes.Length) return null;
			int copyLen = Math.Min(pageSize, dbBytes.Length - offset);
			byte[] page = new byte[copyLen];
			Buffer.BlockCopy(dbBytes, offset, page, 0, copyLen);
			return page;
		}

		private static List<object[]> ParseTableBTree(
			byte[] dbBytes,
			Dictionary<int, byte[]> walPages,
			int pageSize,
			int usable,
			int pageNo,
			HashSet<int> visited)
		{
			List<object[]> rows = new List<object[]>();
			if (pageNo <= 0 || !visited.Add(pageNo) || visited.Count > 20000) return rows;

			byte[] page = GetDbPage(dbBytes, walPages, pageSize, pageNo);
			if (page == null) return rows;

			int hdrOff = (pageNo == 1) ? 100 : 0;
			if (hdrOff + 12 > page.Length) return rows;

			byte pageType = page[hdrOff];
			int cellCount = ReadBeU16(page, hdrOff + 3);
			int ptrStart = hdrOff + ((pageType == 0x05) ? 12 : 8);
			if (ptrStart + cellCount * 2 > page.Length) return rows;

			if (pageType == 0x05)
			{
				for (int i = 0; i < cellCount; i++)
				{
					int cellOff = ReadBeU16(page, ptrStart + i * 2);
					if (cellOff + 4 <= page.Length)
					{
						int childPage = (int)ReadBeU32(page, cellOff);
						rows.AddRange(ParseTableBTree(dbBytes, walPages, pageSize, usable, childPage, visited));
					}
				}
				int rightMost = (int)ReadBeU32(page, hdrOff + 8);
				rows.AddRange(ParseTableBTree(dbBytes, walPages, pageSize, usable, rightMost, visited));
			}
			else if (pageType == 0x0D)
			{
				int maxLocal = usable - 35;
				int minLocal = ((usable - 12) * 32 / 255) - 23;
				int ovfPayloadPerPage = usable - 4;

				for (int i = 0; i < cellCount; i++)
				{
					int cellOff = ReadBeU16(page, ptrStart + i * 2);
					if (cellOff >= page.Length) continue;

					int pos = cellOff;
					long payloadLenLong = ReadVarint(page, ref pos);
					if (payloadLenLong <= 0 || payloadLenLong > 16 * 1024 * 1024) continue;
					ReadVarint(page, ref pos); // rowId

					int payloadLen = (int)payloadLenLong;
					int localLen = payloadLen;
					if (payloadLen > maxLocal && ovfPayloadPerPage > 0)
					{
						int k = minLocal + ((payloadLen - minLocal) % ovfPayloadPerPage);
						localLen = (k <= maxLocal) ? k : minLocal;
					}

					byte[] pay = new byte[payloadLen];
					int copyLocal = Math.Min(localLen, Math.Min(payloadLen, page.Length - pos));
					if (copyLocal > 0) Buffer.BlockCopy(page, pos, pay, 0, copyLocal);

					int got = copyLocal;
					if (got < payloadLen && pos + localLen + 4 <= page.Length)
					{
						int ovfPage = (int)ReadBeU32(page, pos + localLen);
						int guard = 0;
						while (ovfPage > 0 && got < payloadLen && guard < 1000)
						{
							guard++;
							byte[] ovfBuf = GetDbPage(dbBytes, walPages, pageSize, ovfPage);
							if (ovfBuf == null || ovfBuf.Length < 4) break;
							int nextOvf = (int)ReadBeU32(ovfBuf, 0);
							int chunkMax = Math.Min(ovfPayloadPerPage, ovfBuf.Length - 4);
							int chunk = Math.Min(chunkMax, payloadLen - got);
							if (chunk > 0) Buffer.BlockCopy(ovfBuf, 4, pay, got, chunk);
							got += chunk;
							ovfPage = nextOvf;
						}
					}

					rows.Add(DecodeSqliteRecord(pay));
				}
			}

			return rows;
		}

		private static object[] DecodeSqliteRecord(byte[] pay)
		{
			if (pay == null || pay.Length == 0) return new object[0];
			int pos = 0;
			long hdrSize = ReadVarint(pay, ref pos);
			if (hdrSize <= 0 || hdrSize > pay.Length) return new object[0];

			List<long> serialTypes = new List<long>();
			while (pos < hdrSize && pos < pay.Length)
			{
				serialTypes.Add(ReadVarint(pay, ref pos));
			}

			int dataPos = (int)hdrSize;
			object[] values = new object[serialTypes.Count];
			for (int i = 0; i < serialTypes.Count; i++)
			{
				long st = serialTypes[i];
				int len = SerialTypeLength(st);
				if (dataPos + len > pay.Length)
				{
					values[i] = null;
					break;
				}
				if (st == 0) values[i] = null;
				else if (st == 8) values[i] = 0L;
				else if (st == 9) values[i] = 1L;
				else if (st >= 1 && st <= 6) values[i] = ReadSignedBe(pay, dataPos, len);
				else if (st == 7 && len == 8)
				{
					byte[] dblBytes = new byte[8];
					for (int b = 0; b < 8; b++) dblBytes[7 - b] = pay[dataPos + b];
					values[i] = BitConverter.ToDouble(dblBytes, 0);
				}
				else if (st >= 13 && (st % 2) == 1)
				{
					values[i] = Encoding.UTF8.GetString(pay, dataPos, len);
				}
				else if (st >= 12 && (st % 2) == 0)
				{
					byte[] blob = new byte[len];
					Buffer.BlockCopy(pay, dataPos, blob, 0, len);
					values[i] = blob;
				}
				dataPos += len;
			}
			return values;
		}

		private static int SerialTypeLength(long st)
		{
			if (st >= 12) return (int)((st - 12) / 2);
			switch ((int)st)
			{
				case 0:
				case 8:
				case 9: return 0;
				case 1: return 1;
				case 2: return 2;
				case 3: return 3;
				case 4: return 4;
				case 5: return 6;
				case 6:
				case 7: return 8;
				default: return 0;
			}
		}

		private static int ReadBeU16(byte[] b, int o)
		{
			return ((int)b[o] << 8) | (int)b[o + 1];
		}

		private static uint ReadBeU32(byte[] b, int o)
		{
			return ((uint)b[o] << 24) | ((uint)b[o + 1] << 16) | ((uint)b[o + 2] << 8) | (uint)b[o + 3];
		}

		private static long ReadVarint(byte[] b, ref int pos)
		{
			long res = 0;
			for (int i = 0; i < 8; i++)
			{
				if (pos >= b.Length) return res;
				byte v = b[pos++];
				res = (res << 7) | (long)(uint)(v & 0x7F);
				if ((v & 0x80) == 0) return res;
			}
			if (pos >= b.Length) return res;
			byte v9 = b[pos++];
			return (res << 8) | (long)(uint)v9;
		}

		private static long ReadSignedBe(byte[] b, int o, int len)
		{
			long val = (b[o] & 0x80) != 0 ? -1L : 0L;
			for (int i = 0; i < len; i++)
			{
				val = (val << 8) | (long)(uint)b[o + i];
			}
			return val;
		}

		private static Dictionary<string, int> ParseCreateTableColumns(string createSql)
		{
			Dictionary<string, int> map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
			if (string.IsNullOrEmpty(createSql)) return map;

			int open = createSql.IndexOf('(');
			int close = createSql.LastIndexOf(')');
			if (open < 0 || close <= open) return map;

			string inner = createSql.Substring(open + 1, close - open - 1);
			List<string> defs = SplitTopLevelCommas(inner);
			int idx = 0;
			for (int i = 0; i < defs.Count; i++)
			{
				string def = defs[i].Trim();
				if (string.IsNullOrEmpty(def)) continue;
				string low = def.ToLowerInvariant();
				if (low.StartsWith("constraint ") || low.StartsWith("primary key") || low.StartsWith("unique") || low.StartsWith("foreign key"))
				{
					continue;
				}
				string colName = ExtractFirstIdentifier(def);
				if (!string.IsNullOrEmpty(colName))
				{
					map[colName] = idx;
					idx++;
				}
			}
			return map;
		}

		private static List<string> SplitTopLevelCommas(string s)
		{
			List<string> parts = new List<string>();
			int depth = 0;
			int start = 0;
			for (int i = 0; i < s.Length; i++)
			{
				char ch = s[i];
				if (ch == '(') depth++;
				else if (ch == ')' && depth > 0) depth--;
				else if (ch == ',' && depth == 0)
				{
					parts.Add(s.Substring(start, i - start));
					start = i + 1;
				}
			}
			if (start < s.Length) parts.Add(s.Substring(start));
			return parts;
		}

		private static string ExtractFirstIdentifier(string colDef)
		{
			string t = colDef.Trim();
			if (t.StartsWith("["))
			{
				int end = t.IndexOf(']');
				if (end > 1) return t.Substring(1, end - 1).Trim();
			}
			if (t.StartsWith("\"") || t.StartsWith("`"))
			{
				char q = t[0];
				int end = t.IndexOf(q, 1);
				if (end > 1) return t.Substring(1, end - 1).Trim();
			}
			int sp = t.IndexOfAny(new char[] { ' ', '\t', '\r', '\n' });
			return sp > 0 ? t.Substring(0, sp).Trim() : t;
		}

		#endregion

		#region Row Conversion & JSON / Timestamp Helpers

		private static void ConvertRowsToActivityItems(
			List<object[]> rows,
			Dictionary<string, int> colMap,
			List<ActivityHistoryRecordItem> output,
			HashSet<string> dedupe)
		{
			for (int i = 0; i < rows.Count; i++)
			{
				object[] row = rows[i];
				if (row == null || row.Length < 4) continue;

				string appIdRaw = GetColString(row, colMap, "AppId", 1);
				string appActId = GetColString(row, colMap, "AppActivityId", 3);
				string payload = DecodeBlobOrString(GetColObj(row, colMap, "Payload", 12));
				string clipPayload = DecodeBlobOrString(GetColObj(row, colMap, "ClipboardPayload", 22));
				string origPayload = DecodeBlobOrString(GetColObj(row, colMap, "OriginalPayload", 24));

				string combinedPayload = payload;
				if (!string.IsNullOrEmpty(clipPayload))
				{
					combinedPayload = string.IsNullOrEmpty(combinedPayload)
						? clipPayload
						: (combinedPayload + " | CLIP: " + clipPayload);
				}
				if (string.IsNullOrEmpty(combinedPayload) && !string.IsNullOrEmpty(origPayload))
				{
					combinedPayload = origPayload;
				}

				DateTime startUtc = ParseSqliteTimestamp(GetColObj(row, colMap, "StartTime", 18));
				DateTime endUtc = ParseSqliteTimestamp(GetColObj(row, colMap, "EndTime", 19));
				DateTime modUtc = ParseSqliteTimestamp(GetColObj(row, colMap, "LastModifiedTime", 10));
				if (startUtc == DateTime.MinValue) startUtc = modUtc;
				if (endUtc == DateTime.MinValue) endUtc = startUtc;

				string exePath = ExtractBestExecutableOrTarget(appIdRaw, combinedPayload, appActId);
				string displayText = ExtractDisplayText(combinedPayload, exePath, appIdRaw);
				int durationSec = ExtractJsonInt(combinedPayload, "activeDurationSeconds");
				if (durationSec <= 0 && endUtc > startUtc && startUtc > DateTime.MinValue)
				{
					double diff = (endUtc - startUtc).TotalSeconds;
					if (diff > 0 && diff < 86400.0 * 7.0) durationSec = (int)diff;
				}

				string key = (appIdRaw ?? "") + "|" + exePath + "|" + displayText + "|" + startUtc.Ticks.ToString();
				if (!dedupe.Add(key)) continue;

				ActivityHistoryRecordItem item = new ActivityHistoryRecordItem();
				item.AppId = ExtractCleanAppIdLabel(appIdRaw);
				item.DisplayText = displayText;
				item.ExecutablePath = exePath;
				item.PayloadJson = combinedPayload ?? "";
				item.StartTimeUtc = startUtc;
				item.EndTimeUtc = endUtc;
				item.ActiveDurationSeconds = durationSec;

				output.Add(ClassifyActivityItem(item, null));
			}
		}

		private static void ScanRawPageForJsonFragments(
			byte[] pageBytes,
			List<ActivityHistoryRecordItem> output,
			HashSet<string> dedupe)
		{
			if (pageBytes == null || pageBytes.Length < 16) return;
			try
			{
				string text = Encoding.UTF8.GetString(pageBytes);
				MatchCollection mc = Regex.Matches(text, @"\{[^{}]{10,400}(?:""application""|""displayText""|""programName"")[^{}]{5,400}\}", RegexOptions.IgnoreCase);
				for (int i = 0; i < mc.Count; i++)
				{
					string frag = mc[i].Value;
					string exePath = ExtractBestExecutableOrTarget(frag, frag, "");
					string disp = ExtractDisplayText(frag, exePath, frag);
					if (string.IsNullOrEmpty(exePath) && string.IsNullOrEmpty(disp)) continue;

					string key = "WALRAW|" + exePath + "|" + disp;
					if (!dedupe.Add(key)) continue;

					ActivityHistoryRecordItem item = new ActivityHistoryRecordItem();
					item.AppId = ExtractCleanAppIdLabel(frag);
					item.DisplayText = disp;
					item.ExecutablePath = exePath;
					item.PayloadJson = frag;
					item.StartTimeUtc = DateTime.UtcNow;
					item.EndTimeUtc = DateTime.UtcNow;
					output.Add(ClassifyActivityItem(item, null));
				}
			}
			catch
			{
			}
		}

		private static object GetColObj(object[] row, Dictionary<string, int> colMap, string colName, int fallbackIdx)
		{
			int idx = fallbackIdx;
			if (colMap != null)
			{
				int mapped;
				if (!colMap.TryGetValue(colName, out mapped)) return null;
				idx = mapped;
			}
			if (idx < 0 || idx >= row.Length) return null;
			return row[idx];
		}

		private static string GetColString(object[] row, Dictionary<string, int> colMap, string colName, int fallbackIdx)
		{
			object o = GetColObj(row, colMap, colName, fallbackIdx);
			return o == null ? "" : Convert.ToString(o);
		}

		private static string DecodeBlobOrString(object o)
		{
			if (o == null) return "";
			string s = o as string;
			if (s != null) return s;
			byte[] b = o as byte[];
			if (b == null || b.Length == 0) return "";
			try
			{
				return Encoding.UTF8.GetString(b).TrimEnd('\0');
			}
			catch
			{
				return "";
			}
		}

		private static DateTime ParseSqliteTimestamp(object raw)
		{
			if (raw == null) return DateTime.MinValue;
			try
			{
				long v = Convert.ToInt64(raw);
				if (v <= 0) return DateTime.MinValue;
				if (v > 100000000000000000L)
				{
					return DateTime.FromFileTimeUtc(v);
				}
				DateTime epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
				if (v > 4102444800L) // likely ms since epoch
				{
					return epoch.AddMilliseconds((double)v);
				}
				return epoch.AddSeconds((double)v);
			}
			catch
			{
				return DateTime.MinValue;
			}
		}

		private static string ExtractCleanAppIdLabel(string appIdRaw)
		{
			if (string.IsNullOrEmpty(appIdRaw)) return "";
			List<string> apps = ExtractAllJsonValues(appIdRaw, "application");
			for (int i = 0; i < apps.Count; i++)
			{
				string a = ExpandKnownPath(apps[i]);
				if (!string.IsNullOrEmpty(a)) return a;
			}
			return appIdRaw;
		}

		private static string ExtractBestExecutableOrTarget(string appIdRaw, string payloadJson, string appActId)
		{
			List<string> candidates = new List<string>();
			if (!string.IsNullOrEmpty(appIdRaw))
			{
				candidates.AddRange(ExtractAllJsonValues(appIdRaw, "application"));
				if (!appIdRaw.TrimStart().StartsWith("[") && !appIdRaw.TrimStart().StartsWith("{"))
				{
					candidates.Add(appIdRaw);
				}
			}
			if (!string.IsNullOrEmpty(payloadJson))
			{
				candidates.AddRange(ExtractAllJsonValues(payloadJson, "programName"));
				candidates.AddRange(ExtractAllJsonValues(payloadJson, "contentUri"));
				candidates.AddRange(ExtractAllJsonValues(payloadJson, "appDisplayName"));
				candidates.AddRange(ExtractAllJsonValues(payloadJson, "displayText"));
			}
			if (!string.IsNullOrEmpty(appActId))
			{
				candidates.Add(appActId);
			}

			for (int i = 0; i < candidates.Count; i++)
			{
				string expanded = ExpandKnownPath(candidates[i]);
				if (LooksLikeWindowsFilePath(expanded))
				{
					return expanded;
				}
			}
			for (int i = 0; i < candidates.Count; i++)
			{
				string expanded = ExpandKnownPath(candidates[i]);
				if (!string.IsNullOrEmpty(expanded))
				{
					return expanded;
				}
			}
			return "";
		}

		private static string ExtractDisplayText(string payloadJson, string exePath, string appIdRaw)
		{
			if (!string.IsNullOrEmpty(payloadJson))
			{
				List<string> dt = ExtractAllJsonValues(payloadJson, "displayText");
				if (dt.Count > 0 && !string.IsNullOrEmpty(dt[0])) return dt[0];
				List<string> adn = ExtractAllJsonValues(payloadJson, "appDisplayName");
				if (adn.Count > 0 && !string.IsNullOrEmpty(adn[0])) return adn[0];
				List<string> desc = ExtractAllJsonValues(payloadJson, "description");
				if (desc.Count > 0 && !string.IsNullOrEmpty(desc[0])) return desc[0];
			}
			if (!string.IsNullOrEmpty(exePath))
			{
				try
				{
					if (LooksLikeWindowsFilePath(exePath))
					{
						string f = Path.GetFileName(exePath);
						if (!string.IsNullOrEmpty(f)) return f;
					}
				}
				catch
				{
				}
				return exePath;
			}
			return ExtractCleanAppIdLabel(appIdRaw);
		}

		private static List<string> ExtractAllJsonValues(string json, string key)
		{
			List<string> list = new List<string>();
			if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(key)) return list;

			MatchCollection mc = Regex.Matches(
				json,
				"\"" + Regex.Escape(key) + "\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"",
				RegexOptions.IgnoreCase);
			for (int i = 0; i < mc.Count; i++)
			{
				string raw = mc[i].Groups[1].Value;
				string unesc = UnescapeJsonString(raw);
				if (!string.IsNullOrEmpty(unesc)) list.Add(unesc);
			}
			return list;
		}

		private static int ExtractJsonInt(string json, string key)
		{
			if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(key)) return 0;
			Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*(\\d+)", RegexOptions.IgnoreCase);
			if (m.Success)
			{
				int v;
				if (int.TryParse(m.Groups[1].Value, out v)) return v;
			}
			return 0;
		}

		private static string UnescapeJsonString(string s)
		{
			if (string.IsNullOrEmpty(s)) return "";
			if (s.IndexOf('\\') < 0) return s;

			StringBuilder sb = new StringBuilder(s.Length);
			for (int i = 0; i < s.Length; i++)
			{
				char c = s[i];
				if (c == '\\' && i + 1 < s.Length)
				{
					char next = s[++i];
					if (next == '\\') sb.Append('\\');
					else if (next == '"') sb.Append('"');
					else if (next == '/') sb.Append('/');
					else if (next == 'n') sb.Append('\n');
					else if (next == 'r') sb.Append('\r');
					else if (next == 't') sb.Append('\t');
					else if (next == 'u' && i + 4 < s.Length)
					{
						int code;
						if (int.TryParse(s.Substring(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
						{
							sb.Append((char)code);
							i += 4;
						}
						else
						{
							sb.Append(next);
						}
					}
					else
					{
						sb.Append(next);
					}
				}
				else
				{
					sb.Append(c);
				}
			}
			return sb.ToString();
		}

		private static string ExpandKnownPath(string path)
		{
			if (string.IsNullOrEmpty(path)) return "";
			string p = path.Trim();
			try
			{
				p = Environment.ExpandEnvironmentVariables(p);
			}
			catch
			{
			}

			// Known Folder GUIDs used by Windows Timeline AppId
			string[][] guidMap = new string[][]
			{
				new string[] { "{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}", Environment.GetFolderPath(Environment.SpecialFolder.System) },
				new string[] { "{6D809377-6AF0-444B-8957-A3773F02200E}", Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) },
				new string[] { "{7C5A40EF-A0FB-4BFC-874A-C0F2E0B9FA8E}", Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) },
				new string[] { "{F38BF404-1D43-42F2-9305-67DE0B28FC23}", Environment.GetFolderPath(Environment.SpecialFolder.Windows) }
			};

			for (int i = 0; i < guidMap.Length; i++)
			{
				if (p.StartsWith(guidMap[i][0], StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(guidMap[i][1]))
				{
					string rest = p.Substring(guidMap[i][0].Length).TrimStart('\\');
					p = Path.Combine(guidMap[i][1], rest);
					break;
				}
			}
			return p;
		}

		private static bool LooksLikeWindowsFilePath(string s)
		{
			if (string.IsNullOrEmpty(s)) return false;
			if (s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || s.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
			{
				return false;
			}
			return (s.Length >= 4 && char.IsLetter(s[0]) && s[1] == ':' && (s[2] == '\\' || s[2] == '/'))
				|| s.StartsWith("\\\\");
		}

		#endregion

		#region Classification & Correlation

		private static ActivityHistoryRecordItem ClassifyActivityItem(ActivityHistoryRecordItem src, bool? overrideExists)
		{
			ActivityHistoryRecordItem item = new ActivityHistoryRecordItem();
			item.AppId = src.AppId ?? "";
			item.DisplayText = src.DisplayText ?? "";
			item.ExecutablePath = ExpandKnownPath(src.ExecutablePath ?? "");
			item.PayloadJson = src.PayloadJson ?? "";
			item.StartTimeUtc = src.StartTimeUtc;
			item.EndTimeUtc = src.EndTimeUtc;
			item.ActiveDurationSeconds = src.ActiveDurationSeconds;

			bool isFilePath = LooksLikeWindowsFilePath(item.ExecutablePath);
			if (overrideExists.HasValue)
			{
				item.CurrentlyExists = overrideExists.Value;
			}
			else if (src.CurrentlyExists && !isFilePath)
			{
				item.CurrentlyExists = true;
			}
			else if (isFilePath)
			{
				// Allow synthetic override of CurrentlyExists when explicitly provided on a non-file test or disk check
				bool existsOnDisk = false;
				try { existsOnDisk = File.Exists(item.ExecutablePath); } catch { }
				item.CurrentlyExists = src.CurrentlyExists || existsOnDisk;
			}
			else
			{
				item.CurrentlyExists = true;
			}

			string combinedLower = (item.AppId + " " + item.DisplayText + " " + item.ExecutablePath + " " + item.PayloadJson).ToLowerInvariant();
			if (IsOwnOrWindowsSystemData(combinedLower))
			{
				item.Category = ActivityHistoryItemCategory.NormalActivity;
				item.MatchedCheat = "";
				item.RuleViolation = "";
				item.Verdict = "Штатная активность Windows / инструмента проверки";
				item.Severity = CheckSeverity.Info;
				item.IsViolation = false;
				return item;
			}

			bool isWiperMatch = false;
			string matched = MatchCheatOrWipeToken(combinedLower, out isWiperMatch);

			if (!string.IsNullOrEmpty(matched))
			{
				item.MatchedCheat = matched;
				item.IsViolation = true;
				item.Severity = CheckSeverity.Critical;

				if (!item.CurrentlyExists)
				{
					item.Category = ActivityHistoryItemCategory.DeletedCheatActivity;
					item.RuleViolation = "5.08";
					item.Verdict = string.Format("БАН [5.08]: Удалённый чит, зафиксированный в Activity History ({0})", matched);
				}
				else
				{
					item.Category = ActivityHistoryItemCategory.ActiveCheatActivity;
					item.RuleViolation = isWiperMatch ? "5.08" : "5.01";
					item.Verdict = string.Format("БАН [{0}]: Чит зафиксирован в Activity History ({1})", item.RuleViolation, matched);
				}
			}
			else if (isFilePath && !item.CurrentlyExists && !IsSafeUtilityEntry(combinedLower) && IsSuspiciousDeletedUserBinary(item.ExecutablePath))
			{
				item.Category = ActivityHistoryItemCategory.DeletedSuspiciousActivity;
				item.MatchedCheat = Path.GetFileName(item.ExecutablePath);
				item.RuleViolation = "5.08 (Проверить)";
				item.Verdict = "Удалённый пользовательский исполняемый файл в Activity History (требуется проверка)";
				item.Severity = CheckSeverity.Warning;
				item.IsViolation = false;
			}
			else
			{
				item.Category = ActivityHistoryItemCategory.NormalActivity;
				item.MatchedCheat = "";
				item.RuleViolation = "";
				item.Verdict = IsSafeUtilityEntry(combinedLower)
					? "Разрешённая регламентом утилита"
					: "Штатная активность Windows";
				item.Severity = CheckSeverity.Info;
				item.IsViolation = false;
			}

			return item;
		}

		private static bool IsOwnOrWindowsSystemData(string combinedLower)
		{
			if (string.IsNullOrEmpty(combinedLower)) return false;
			return combinedLower.Contains("mccheatchecker")
				|| combinedLower.Contains("\\antigravity\\brain\\")
				|| combinedLower.Contains("windows.data.");
		}

		private static bool IsSafeUtilityEntry(string combinedLower)
		{
			if (string.IsNullOrEmpty(combinedLower)) return false;
			for (int i = 0; i < SafeUtilityTokens.Length; i++)
			{
				if (combinedLower.Contains(SafeUtilityTokens[i])) return true;
			}
			return false;
		}

		private static bool IsSuspiciousDeletedUserBinary(string exePath)
		{
			if (string.IsNullOrEmpty(exePath)) return false;
			string low = exePath.ToLowerInvariant();
			if (!(low.EndsWith(".exe") || low.EndsWith(".jar") || low.EndsWith(".bat") || low.EndsWith(".ps1") || low.EndsWith(".dll")))
			{
				return false;
			}
			if (low.Contains("\\windows\\") || low.Contains("\\temp\\") || low.Contains("\\appdata\\local\\temp\\")
				|| low.Contains("\\programdata\\package cache\\") || low.Contains("unins") || low.Contains("updater")
				|| low.Contains("setup") || low.Contains("installer") || low.Contains("\\scratch\\"))
			{
				return false;
			}
			return true;
		}

		private static string MatchCheatOrWipeToken(string textLower, out bool isWiper)
		{
			isWiper = false;
			if (string.IsNullOrEmpty(textLower)) return "";

			for (int i = 0; i < WipeTokens.Length; i++)
			{
				string tok = WipeTokens[i];
				if (!string.IsNullOrEmpty(tok) && MatchTokenSmart(textLower, tok))
				{
					isWiper = true;
					return tok;
				}
			}

			for (int i = 0; i < CheatTokens.Length; i++)
			{
				string tok = CheatTokens[i];
				if (!string.IsNullOrEmpty(tok) && MatchTokenSmart(textLower, tok))
				{
					return tok;
				}
			}

			// Boundary check for "expensive" (e.g. Expensive.exe / expensive.cc)
			if (Regex.IsMatch(textLower, @"(?:^|[\\/\s._-])expensive(?:[\\/\s._-]|$|\.exe|\.jar)", RegexOptions.IgnoreCase))
			{
				return "expensive";
			}

			return "";
		}

		private static bool MatchTokenSmart(string textLower, string tok)
		{
			if (tok.Length <= 5 || tok == "drip" || tok == "vape" || tok == "boze" || tok == "koid" || tok == "wurst" || tok == "xenos")
			{
				string pattern = @"(?:^|[\\/\s""'=._-])" + Regex.Escape(tok) + @"(?:$|[\\/\s""'=._-]|\.exe|\.jar|\.dll|\.zip|lite|client)";
				return Regex.IsMatch(textLower, pattern, RegexOptions.IgnoreCase);
			}
			return textLower.Contains(tok);
		}

		private static int CompareActivityItems(ActivityHistoryRecordItem a, ActivityHistoryRecordItem b)
		{
			int cmp = b.IsViolation.CompareTo(a.IsViolation);
			if (cmp != 0) return cmp;
			cmp = b.Severity.CompareTo(a.Severity);
			if (cmp != 0) return cmp;
			return b.StartTimeUtc.CompareTo(a.StartTimeUtc);
		}

		#endregion
	}
}
