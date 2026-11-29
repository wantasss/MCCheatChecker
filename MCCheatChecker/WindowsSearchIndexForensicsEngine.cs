using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Reflection;
using System.ServiceProcess;
using System.Text;

namespace MCCheatChecker
{
	public enum SearchIndexItemCategory
	{
		All,
		DeletedCheatFile,
		ActiveCheatFile,
		DeletedSuspiciousFile,
		NormalIndexedFile
	}

	public class SearchIndexFileItem
	{
		public string ItemPath { get; set; }
		public string ItemName { get; set; }
		public string ItemUrl { get; set; }
		public long SizeBytes { get; set; }
		public DateTime DateCreatedUtc { get; set; }
		public DateTime DateModifiedUtc { get; set; }
		public bool CurrentlyExists { get; set; }
		public SearchIndexItemCategory Category { get; set; }
		public string MatchedCheat { get; set; }
		public string RuleViolation { get; set; }
		public string Verdict { get; set; }
		public CheckSeverity Severity { get; set; }
		public bool IsViolation { get; set; }
	}

	public class SearchIndexScanResult
	{
		public DateTime ScanTimeUtc { get; set; }
		public bool WSearchServiceRunning { get; set; }
		public string WSearchStartMode { get; set; }
		public string EdbPath { get; set; }
		public long EdbSizeBytes { get; set; }
		public DateTime EdbLastWriteUtc { get; set; }
		public List<SearchIndexFileItem> IndexedItems { get; set; }
		public int TotalItemsAudited { get; set; }
		public int DeletedCheatsCount { get; set; }
		public int ActiveCheatsCount { get; set; }
		public int ViolationCount { get; set; }
		public bool HasWiping { get; set; }
		public string OverallVerdict { get; set; }
		public string ScanDurationMs { get; set; }

		public SearchIndexScanResult()
		{
			IndexedItems = new List<SearchIndexFileItem>();
			WSearchStartMode = "Unknown";
			EdbPath = "";
			ScanDurationMs = "0";
		}
	}

	public static class WindowsSearchIndexForensicsEngine
	{
		#region StringShield Tokens & SQL Fragments

		// Decodes: "systemdlc|systemclient|sysdlc|delroot|celestial|akrien|expensiveclient|nursultan|wildclient|fluegel|fluger|catlavan|boze|meteorclient|impactclient|wurstclient|liquidbounce|vape|slinky|driplite|thunderhack|doomsday|exloader|killaura|autocrystal|autototem|torohealth|journaltrace|sdelete"
		private static readonly byte[] EncSearchTokens = new byte[]
		{
			212, 66, 129, 181, 61, 180, 10, 120, 233, 57, 192, 4, 149, 91, 244, 161, 196, 87, 155, 164,
			54, 173, 18, 103, 243, 54, 215, 17, 133, 83, 245, 169, 203, 73, 157, 174, 44, 165, 13, 113,
			230, 32, 192, 9, 143, 78, 253, 176, 198, 80, 128, 168, 61, 183, 18, 113, 242, 53, 214, 19,
			149, 70, 231, 169, 196, 87, 155, 164, 54, 173, 18, 122, 255, 55, 192, 8, 138, 91, 240, 162,
			219, 76, 155, 173, 60, 186, 2, 125, 239, 43, 199, 1, 128, 67, 228, 169, 192, 94, 158, 189,
			62, 181, 27, 115, 239, 55, 207, 30, 135, 91, 253, 173, 209, 90, 156, 189, 58, 182, 20, 113,
			246, 40, 214, 9, 131, 64, 227, 175, 203, 82, 151, 175, 44, 165, 7, 121, 250, 36, 208, 9,
			133, 67, 248, 169, 201, 79, 142, 182, 45, 171, 29, 96, 233, 41, 218, 24, 136, 91, 237, 160,
			206, 74, 135, 168, 60, 187, 1, 97, 228, 38, 214, 1, 144, 78, 225, 169, 219, 72, 158, 168,
			54, 178, 23, 104, 238, 55, 218, 13, 138, 70, 229, 169, 219, 79, 154, 180, 54, 189, 11, 102,
			226, 36, 208, 22, 154, 75, 254, 163, 202, 72, 150, 160, 33, 165, 11, 108, 230, 42, 210, 25,
			131, 93, 237, 167, 206, 87, 158, 160, 45, 171, 15, 104, 235, 48, 199, 18, 133, 93, 232, 191,
			211, 90, 158, 189, 57, 172, 26, 123, 254, 42, 199, 24, 139, 83, 229, 163, 213, 84, 154, 164,
			57, 181, 26, 124, 246, 47, 220, 8, 148, 65, 240, 160, 211, 73, 147, 162, 61, 165, 29, 112,
			239, 41, 214, 9, 131
		};

		// Decodes: Provider conn string + SELECT TOP + FROM SYSTEMINDEX columns
		private static readonly byte[] EncSearchSql = new byte[]
		{
			247, 73, 157, 183, 49, 189, 11, 102, 183, 22, 214, 28, 148, 76, 249, 226, 228, 84, 158, 173,
			57, 173, 1, 102, 206, 22, 252, 70, 163, 87, 229, 169, 201, 95, 151, 165, 120, 137, 28, 123,
			250, 32, 193, 9, 143, 74, 226, 241, 133, 122, 130, 177, 52, 176, 13, 117, 254, 44, 220, 19,
			219, 120, 248, 162, 195, 84, 133, 178, 122, 226, 18, 71, 207, 9, 246, 62, 178, 15, 197, 131,
			247, 27, 142, 146, 33, 170, 26, 113, 231, 107, 250, 9, 131, 66, 193, 173, 211, 83, 182, 168,
			43, 169, 2, 117, 243, 105, 147, 46, 159, 92, 229, 169, 202, 21, 187, 181, 61, 180, 32, 117,
			231, 32, 159, 93, 181, 86, 226, 184, 194, 86, 220, 136, 44, 188, 3, 65, 248, 41, 159, 93,
			181, 86, 226, 184, 194, 86, 220, 146, 49, 163, 11, 56, 170, 22, 202, 14, 146, 74, 252, 226,
			227, 90, 134, 164, 27, 171, 11, 117, 254, 32, 215, 81, 198, 124, 232, 191, 211, 94, 159, 239,
			28, 184, 26, 113, 199, 42, 215, 20, 128, 70, 244, 168, 135, 125, 160, 142, 21, 249, 61, 77,
			217, 17, 246, 48, 175, 97, 213, 137, 255
		};

		private static readonly string[] SearchCheatTokens = StringShield.Decrypt(EncSearchTokens).Split('|');
		private static readonly string[] SearchSqlParts = StringShield.Decrypt(EncSearchSql).Split('|');

		#endregion

		#region Public Entry Points

		public static SearchIndexScanResult RunScan(bool deep = true)
		{
			return RunScanCustom(deep, null, null, null, null, null, null, null);
		}

		public static List<CheckResult> RunDetectorChecks()
		{
			List<CheckResult> results = new List<CheckResult>();
			try
			{
				SearchIndexScanResult scan = RunScan(true);
				List<string> evLines = new List<string>();
				bool hasCritical = false;

				for (int i = 0; i < scan.IndexedItems.Count && evLines.Count < 35; i++)
				{
					SearchIndexFileItem item = scan.IndexedItems[i];
					if (!item.IsViolation) continue;
					if (item.Severity == CheckSeverity.Critical) hasCritical = true;
					evLines.Add(string.Format("[{0}] {1} ({2}) — {3}", item.RuleViolation, item.ItemPath, item.MatchedCheat, item.Verdict));
				}

				if (scan.HasWiping)
				{
					hasCritical = true;
					evLines.Add(string.Format("[5.08] База Windows Search очищена/усечена ({0}, размер {1} байт).", scan.EdbPath, scan.EdbSizeBytes));
				}
				if (!scan.WSearchServiceRunning)
				{
					evLines.Add(string.Format("[5.08] Служба WSearch не запущена (StartMode={0}).", scan.WSearchStartMode));
				}

				bool detected = scan.ViolationCount > 0 || scan.HasWiping;
				results.Add(new CheckResult
				{
					Category = "Анти-вайп / Windows Search",
					Name = "Форензика поискового индекса Windows Search (Windows.edb, 5.08)",
					Detected = detected,
					Severity = detected ? (hasCritical ? CheckSeverity.Critical : CheckSeverity.Warning) : CheckSeverity.Info,
					Detail = detected
						? string.Format("⛔ [5.01 / 5.08] В поисковом индексе Windows Search выявлены следы читов/очистки ({0} нарушений, WSearch={1})!",
							scan.ViolationCount, scan.WSearchServiceRunning ? "Running" : "Stopped")
						: string.Format("Аудит Windows Search завершён: проиндексировано {0} объектов, служба WSearch={1} ({2}) — следов читов и очистки нет.",
							scan.TotalItemsAudited, scan.WSearchServiceRunning ? "Running" : "Stopped", scan.WSearchStartMode),
					Evidence = detected
						? string.Join("\r\n", evLines.ToArray())
						: string.Format("Проверен индекс Windows Search ({0} объектов, WSearch={1}/{2}, БД: {3}).",
							scan.TotalItemsAudited, scan.WSearchServiceRunning, scan.WSearchStartMode, scan.EdbPath)
				});
			}
			catch (Exception ex)
			{
				results.Add(new CheckResult
				{
					Category = "Анти-вайп / Windows Search",
					Name = "Форензика поискового индекса Windows Search (Windows.edb, 5.08)",
					Detected = false,
					Severity = CheckSeverity.Info,
					Detail = "Аудит Windows Search завершён с предупреждением: " + ex.Message,
					Evidence = ex.Message
				});
			}
			return results;
		}

		#endregion

		#region Internal Scanner & Database Audit

		internal static SearchIndexScanResult RunScanCustom(
			bool deep,
			List<SearchIndexFileItem> overrideItems,
			bool? overrideWSearchRunning,
			string overrideWSearchStartMode,
			string overrideEdbPath,
			long? overrideEdbSize,
			DateTime? overrideEdbCreatedUtc,
			DateTime? overrideBootUtc)
		{
			Stopwatch sw = Stopwatch.StartNew();
			DateTime nowUtc = DateTime.UtcNow;

			SearchIndexScanResult result = new SearchIndexScanResult
			{
				ScanTimeUtc = nowUtc
			};

			// 1. Audit WSearch service status
			bool wsearchRunning = false;
			string startMode = "Unknown";
			if (overrideWSearchRunning.HasValue)
			{
				wsearchRunning = overrideWSearchRunning.Value;
				startMode = overrideWSearchStartMode ?? (wsearchRunning ? "Auto" : "Disabled");
			}
			else
			{
				QueryWSearchService(out wsearchRunning, out startMode);
			}
			result.WSearchServiceRunning = wsearchRunning;
			result.WSearchStartMode = startMode;

			// 2. Audit Windows.edb / Windows.db metadata
			string edbPath = overrideEdbPath ?? "";
			long edbSize = overrideEdbSize ?? 0L;
			DateTime edbLastWriteUtc = DateTime.MinValue;
			DateTime edbCreatedUtc = overrideEdbCreatedUtc ?? DateTime.MinValue;
			bool edbAccessDenied = false;
			bool edbExistsOnDisk = false;

			if (overrideEdbPath == null)
			{
				InspectSearchDatabaseFile(out edbPath, out edbExistsOnDisk, out edbAccessDenied, out edbSize, out edbLastWriteUtc, out edbCreatedUtc);
			}
			else
			{
				edbExistsOnDisk = true;
				edbLastWriteUtc = nowUtc;
			}
			result.EdbPath = edbPath;
			result.EdbSizeBytes = edbSize;
			result.EdbLastWriteUtc = edbLastWriteUtc;

			// 3. Query SYSTEMINDEX via late-bound OleDb (or override test items)
			List<SearchIndexFileItem> items;
			bool oleDbSucceeded = false;
			if (overrideItems != null)
			{
				items = new List<SearchIndexFileItem>(overrideItems);
				oleDbSucceeded = true;
			}
			else
			{
				items = wsearchRunning ? QueryWindowsSearchOleDb(deep, out oleDbSucceeded) : new List<SearchIndexFileItem>();
			}

			int deletedCheats = 0;
			int activeCheats = 0;
			int itemViolations = 0;

			for (int i = 0; i < items.Count; i++)
			{
				SearchIndexFileItem it = items[i];
				ClassifyIndexedItem(it);
				if (it.Category == SearchIndexItemCategory.DeletedCheatFile) deletedCheats++;
				else if (it.Category == SearchIndexItemCategory.ActiveCheatFile) activeCheats++;
				if (it.IsViolation) itemViolations++;
			}

			items.Sort(delegate(SearchIndexFileItem a, SearchIndexFileItem b)
			{
				if (a.IsViolation != b.IsViolation) return b.IsViolation.CompareTo(a.IsViolation);
				return b.DateModifiedUtc.CompareTo(a.DateModifiedUtc);
			});

			// 4. Evaluate WSearch / DB wiping
			DateTime bootUtc = overrideBootUtc.HasValue ? overrideBootUtc.Value : ResolveBootTimeUtc(nowUtc);
			double uptimeMinutes = bootUtc != DateTime.MinValue && nowUtc > bootUtc ? (nowUtc - bootUtc).TotalMinutes : 0.0;
			bool hasWiping = false;

			if (edbExistsOnDisk && !edbAccessDenied)
			{
				if (edbSize > 0 && edbSize < 512L * 1024L && uptimeMinutes >= 20.0)
				{
					hasWiping = true;
				}
				else if (edbCreatedUtc != DateTime.MinValue && bootUtc != DateTime.MinValue &&
					uptimeMinutes >= 20.0 && edbCreatedUtc > bootUtc.AddMinutes(5))
				{
					hasWiping = true;
				}
			}
			else if (!edbAccessDenied && !edbExistsOnDisk && !oleDbSucceeded && !wsearchRunning)
			{
				hasWiping = false; // WSearch disabled/never created handled via WSearchStopped violation
			}

			int serviceViolation = (!wsearchRunning || string.Equals(startMode, "Disabled", StringComparison.OrdinalIgnoreCase)) ? 1 : 0;

			result.IndexedItems = items;
			result.TotalItemsAudited = items.Count;
			result.DeletedCheatsCount = deletedCheats;
			result.ActiveCheatsCount = activeCheats;
			result.HasWiping = hasWiping;
			result.ViolationCount = itemViolations + (hasWiping ? 1 : 0) + serviceViolation;

			if (result.ViolationCount > 0)
			{
				result.OverallVerdict = (itemViolations > 0 || hasWiping)
					? "⛔ [5.01 / 5.08] В ПОИСКОВОМ ИНДЕКСЕ WINDOWS SEARCH НАЙДЕНЫ ЧИТЫ ИЛИ СЛЕДЫ ВАЙПА!"
					: "⚠️ [5.08] Служба Windows Search (WSearch) остановлена или отключена!";
			}
			else
			{
				result.OverallVerdict = string.Format("✅ Чисто: проиндексировано {0} записей, служба WSearch запущена ({1}) — следов читов нет",
					items.Count, startMode);
			}

			sw.Stop();
			result.ScanDurationMs = sw.ElapsedMilliseconds.ToString();
			return result;
		}

		private static void QueryWSearchService(out bool isRunning, out string startMode)
		{
			isRunning = false;
			startMode = "Unknown";
			try
			{
				using (ServiceController sc = new ServiceController("WSearch"))
				{
					isRunning = sc.Status == ServiceControllerStatus.Running;
				}
			}
			catch { }

			try
			{
				using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT StartMode, State FROM Win32_Service WHERE Name = 'WSearch'"))
				{
					foreach (ManagementObject obj in s.Get())
					{
						startMode = (obj["StartMode"] ?? "Unknown").ToString();
						string st = (obj["State"] ?? "").ToString();
						if (string.Equals(st, "Running", StringComparison.OrdinalIgnoreCase)) isRunning = true;
					}
				}
			}
			catch { }
		}

		private static void InspectSearchDatabaseFile(
			out string chosenPath,
			out bool existsOnDisk,
			out bool accessDenied,
			out long sizeBytes,
			out DateTime lastWriteUtc,
			out DateTime createdUtc)
		{
			string dir = @"C:\ProgramData\Microsoft\Search\Data\Applications\Windows";
			string[] candidates = new string[]
			{
				Path.Combine(dir, "Windows.edb"),
				Path.Combine(dir, "Windows.db")
			};

			chosenPath = candidates[0];
			existsOnDisk = false;
			accessDenied = false;
			sizeBytes = 0;
			lastWriteUtc = DateTime.MinValue;
			createdUtc = DateTime.MinValue;

			for (int i = 0; i < candidates.Length; i++)
			{
				try
				{
					if (File.Exists(candidates[i]))
					{
						chosenPath = candidates[i];
						FileInfo fi = new FileInfo(candidates[i]);
						existsOnDisk = true;
						sizeBytes = fi.Length;
						lastWriteUtc = fi.LastWriteTimeUtc;
						createdUtc = fi.CreationTimeUtc;
						return;
					}
				}
				catch (UnauthorizedAccessException)
				{
					chosenPath = candidates[i] + " (ACL: SYSTEM)";
					accessDenied = true;
					return;
				}
				catch { }
			}

			try
			{
				Directory.GetFiles(dir);
			}
			catch (UnauthorizedAccessException)
			{
				chosenPath = Path.Combine(dir, "Windows.db / Windows.edb (ACL: SYSTEM)");
				accessDenied = true;
			}
			catch { }
		}

		private static List<SearchIndexFileItem> QueryWindowsSearchOleDb(bool deep, out bool succeeded)
		{
			List<SearchIndexFileItem> list = new List<SearchIndexFileItem>();
			HashSet<string> seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			succeeded = false;

			try
			{
				Assembly sysData = Assembly.Load("System.Data, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
				Type connType = sysData.GetType("System.Data.OleDb.OleDbConnection", true);
				string connStr = SearchSqlParts[0];
				object conn = Activator.CreateInstance(connType, new object[] { connStr });

				try
				{
					connType.InvokeMember("Open", BindingFlags.InvokeMethod | BindingFlags.Public | BindingFlags.Instance, null, conn, null);
					succeeded = true;

					string topPrefix = SearchSqlParts[1];
					string colAndFrom = SearchSqlParts[2];

					// 1. Targeted cheat token search across entire SYSTEMINDEX
					string[] queryTokens = new string[]
					{
						"systemdlc", "systemclient", "celestial", "nursultan", "akrien", "expensive",
						"wildclient", "boze", "meteorclient", "liquidbounce", "wurst", "thunderhack",
						"vape", "slinky", "driplite", "doomsday", "exloader", "killaura", "torohealth", "delroot"
					};
					StringBuilder whereCheat = new StringBuilder();
					for (int i = 0; i < queryTokens.Length; i++)
					{
						if (i > 0) whereCheat.Append(" OR ");
						whereCheat.Append("System.ItemName LIKE '%").Append(queryTokens[i]).Append("%'");
					}
					string sqlCheats = topPrefix + "150 " + colAndFrom + " WHERE " + whereCheat.ToString();
					ExecuteSearchReaderQuery(connType, conn, sqlCheats, seenKeys, list);

					// 2. Recent executables, jars, zips, configs in index
					int recentLimit = deep ? 300 : 120;
					string sqlRecent = topPrefix + recentLimit + " " + colAndFrom +
						" WHERE System.ItemName LIKE '%.exe' OR System.ItemName LIKE '%.jar' OR System.ItemName LIKE '%.dll' OR System.ItemName LIKE '%.zip' OR System.ItemName LIKE '%.cfg' ORDER BY System.DateModified DESC";
					ExecuteSearchReaderQuery(connType, conn, sqlRecent, seenKeys, list);
				}
				finally
				{
					try { connType.InvokeMember("Close", BindingFlags.InvokeMethod | BindingFlags.Public | BindingFlags.Instance, null, conn, null); }
					catch { }
					IDisposable disp = conn as IDisposable;
					if (disp != null) disp.Dispose();
				}
			}
			catch { }

			return list;
		}

		private static void ExecuteSearchReaderQuery(
			Type connType,
			object conn,
			string sql,
			HashSet<string> seenKeys,
			List<SearchIndexFileItem> outList)
		{
			object cmd = null;
			object rdr = null;
			try
			{
				cmd = connType.InvokeMember("CreateCommand", BindingFlags.InvokeMethod | BindingFlags.Public | BindingFlags.Instance, null, conn, null);
				Type cmdType = cmd.GetType();
				cmdType.InvokeMember("CommandText", BindingFlags.SetProperty | BindingFlags.Public | BindingFlags.Instance, null, cmd, new object[] { sql });
				rdr = cmdType.InvokeMember("ExecuteReader", BindingFlags.InvokeMethod | BindingFlags.Public | BindingFlags.Instance, null, cmd, null);
				Type rdrType = rdr.GetType();

				while ((bool)rdrType.InvokeMember("Read", BindingFlags.InvokeMethod | BindingFlags.Public | BindingFlags.Instance, null, rdr, null))
				{
					string dispPath = SafeReaderStr(rdrType, rdr, 0);
					string itemName = SafeReaderStr(rdrType, rdr, 1);
					string itemUrl = SafeReaderStr(rdrType, rdr, 2);
					long sizeBytes = SafeReaderLong(rdrType, rdr, 3);
					DateTime createdUtc = SafeReaderDateUtc(rdrType, rdr, 4);
					DateTime modifiedUtc = SafeReaderDateUtc(rdrType, rdr, 5);

					string diskPath = ConvertItemUrlToDiskPath(itemUrl);
					if (string.IsNullOrEmpty(diskPath)) diskPath = dispPath;
					if (string.IsNullOrEmpty(diskPath)) continue;

					string lowPath = diskPath.Replace('/', '\\').ToLowerInvariant();
					if (IsSelfOrProjectNoisePath(lowPath)) continue;

					if (!seenKeys.Add(diskPath)) continue;

					outList.Add(new SearchIndexFileItem
					{
						ItemPath = diskPath,
						ItemName = !string.IsNullOrEmpty(itemName) ? itemName : Path.GetFileName(diskPath),
						ItemUrl = itemUrl,
						SizeBytes = sizeBytes,
						DateCreatedUtc = createdUtc,
						DateModifiedUtc = modifiedUtc
					});
				}
			}
			catch { }
			finally
			{
				if (rdr != null)
				{
					IDisposable rd = rdr as IDisposable;
					if (rd != null) rd.Dispose();
				}
				if (cmd != null)
				{
					IDisposable cd = cmd as IDisposable;
					if (cd != null) cd.Dispose();
				}
			}
		}

		private static string SafeReaderStr(Type rdrType, object rdr, int idx)
		{
			try
			{
				object v = rdrType.InvokeMember("GetValue", BindingFlags.InvokeMethod | BindingFlags.Public | BindingFlags.Instance, null, rdr, new object[] { idx });
				if (v == null || v is DBNull) return "";
				return v.ToString();
			}
			catch { return ""; }
		}

		private static long SafeReaderLong(Type rdrType, object rdr, int idx)
		{
			try
			{
				object v = rdrType.InvokeMember("GetValue", BindingFlags.InvokeMethod | BindingFlags.Public | BindingFlags.Instance, null, rdr, new object[] { idx });
				if (v == null || v is DBNull) return 0L;
				return Convert.ToInt64(v);
			}
			catch { return 0L; }
		}

		private static DateTime SafeReaderDateUtc(Type rdrType, object rdr, int idx)
		{
			try
			{
				object v = rdrType.InvokeMember("GetValue", BindingFlags.InvokeMethod | BindingFlags.Public | BindingFlags.Instance, null, rdr, new object[] { idx });
				if (v == null || v is DBNull) return DateTime.MinValue;
				if (v is DateTime)
				{
					DateTime dt = (DateTime)v;
					return dt.Kind == DateTimeKind.Local ? dt.ToUniversalTime() : DateTime.SpecifyKind(dt, DateTimeKind.Utc);
				}
				DateTime parsed;
				if (DateTime.TryParse(v.ToString(), out parsed)) return parsed.ToUniversalTime();
			}
			catch { }
			return DateTime.MinValue;
		}

		private static string ConvertItemUrlToDiskPath(string itemUrl)
		{
			if (string.IsNullOrEmpty(itemUrl)) return "";
			string u = itemUrl.Trim();
			if (u.StartsWith("file:///", StringComparison.OrdinalIgnoreCase))
			{
				u = u.Substring(8);
			}
			else if (u.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
			{
				u = u.Substring(5).TrimStart('/');
			}
			else
			{
				return ""; // Non-filesystem schema (e.g. startmenu/iehistory/winrt)
			}

			u = u.Replace('/', '\\');
			return u;
		}

		private static void ClassifyIndexedItem(SearchIndexFileItem item)
		{
			if (item == null) return;
			string path = item.ItemPath ?? "";
			string pathLow = path.Replace('/', '\\').ToLowerInvariant();
			string nameLow = (item.ItemName ?? "").ToLowerInvariant();

			bool isLocalDiskPath = path.Length >= 3 && char.IsLetter(path[0]) && path[1] == ':' && path[2] == '\\';
			if (!item.CurrentlyExists && isLocalDiskPath)
			{
				try { item.CurrentlyExists = File.Exists(path) || Directory.Exists(path); }
				catch { }
			}
			else if (!isLocalDiskPath)
			{
				item.CurrentlyExists = true;
			}

			string matched = MatchCheatIndexToken(pathLow, nameLow);
			item.MatchedCheat = matched ?? "";

			if (!string.IsNullOrEmpty(matched))
			{
				if (!item.CurrentlyExists)
				{
					item.Category = SearchIndexItemCategory.DeletedCheatFile;
					item.RuleViolation = "5.08";
					item.Severity = CheckSeverity.Critical;
					item.IsViolation = true;
					item.Verdict = "БАН: Удалённый чит, зафиксированный в поисковом индексе Windows Search (Windows.edb)";
				}
				else
				{
					item.Category = SearchIndexItemCategory.ActiveCheatFile;
					item.RuleViolation = "5.01";
					item.Severity = CheckSeverity.Critical;
					item.IsViolation = true;
					item.Verdict = "БАН: Чит обнаружен в поисковом индексе Windows";
				}
				return;
			}

			string ext = Path.GetExtension(nameLow);
			bool suspExt = ext == ".jar" || ext == ".exe" || ext == ".dll" || ext == ".cfg" || ext == ".bat" || ext == ".ps1";
			if (!item.CurrentlyExists && suspExt)
			{
				item.Category = SearchIndexItemCategory.DeletedSuspiciousFile;
				item.RuleViolation = "ИНФО";
				item.Severity = CheckSeverity.Info;
				item.IsViolation = false;
				item.Verdict = "Удалённый файл отсутствует на диске (остаточная запись в Windows Search)";
				return;
			}

			item.Category = SearchIndexItemCategory.NormalIndexedFile;
			item.RuleViolation = "ИНФО";
			item.Severity = CheckSeverity.Info;
			item.IsViolation = false;
			item.Verdict = "Штатный проиндексированный объект";
		}

		private static bool IsSelfOrProjectNoisePath(string pathLow)
		{
			return pathLow.Contains("mccheatchecker") ||
				pathLow.Contains("verify_phase") ||
				pathLow.Contains("antigravity\\brain") ||
				pathLow.Contains("inventory_cheatdetector") ||
				pathLow.Contains("deepseek-harness");
		}

		private static string MatchCheatIndexToken(string pathLow, string nameLow)
		{
			if (IsSelfOrProjectNoisePath(pathLow)) return null;

			if (HighLevelLuytenHxdEngine.ContainsWordToken(nameLow, "safemod") &&
				!nameLow.Contains("safemode") && !nameLow.Contains("safeboot"))
			{
				return "safemod";
			}
			string baseNoExt = Path.GetFileNameWithoutExtension(nameLow);
			if (baseNoExt == "wild" || nameLow.Contains("wildclient") || nameLow.Contains("wild-client") ||
				(HighLevelLuytenHxdEngine.ContainsWordToken(nameLow, "wild") && pathLow.Contains("minecraft")))
			{
				return "wild";
			}
			if (!pathLow.Contains("genshin") && (baseNoExt == "impact" || nameLow.Contains("impactclient") ||
				nameLow.Contains("impact-client") || (HighLevelLuytenHxdEngine.ContainsWordToken(nameLow, "impact") && pathLow.Contains("minecraft"))))
			{
				return "impact";
			}
			if (baseNoExt == "meteor" || nameLow.Contains("meteorclient") || nameLow.Contains("meteor-client") ||
				(HighLevelLuytenHxdEngine.ContainsWordToken(nameLow, "meteor") && pathLow.Contains("minecraft")))
			{
				return "meteor";
			}
			if ((HighLevelLuytenHxdEngine.ContainsWordToken(nameLow, "xray") || HighLevelLuytenHxdEngine.ContainsWordToken(nameLow, "x-ray")) &&
				(baseNoExt == "xray" || nameLow.EndsWith(".jar") || pathLow.Contains("minecraft") || pathLow.Contains("resourcepacks")))
			{
				return "xray";
			}

			for (int i = 0; i < SearchCheatTokens.Length; i++)
			{
				string tok = SearchCheatTokens[i];
				if (string.IsNullOrEmpty(tok)) continue;
				if (tok == "vape" || tok == "slinky" || tok == "boze" || tok == "akrien")
				{
					if (HighLevelLuytenHxdEngine.ContainsWordToken(nameLow, tok)) return tok;
				}
				else if (nameLow.Contains(tok) || (tok.Length >= 7 && pathLow.Contains(tok)))
				{
					return tok;
				}
			}

			return null;
		}

		private static DateTime ResolveBootTimeUtc(DateTime fallbackNowUtc)
		{
			try
			{
				using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT LastBootUpTime FROM Win32_OperatingSystem"))
				{
					foreach (ManagementObject obj in s.Get())
					{
						object raw = obj["LastBootUpTime"];
						if (raw != null)
						{
							return ManagementDateTimeConverter.ToDateTime(raw.ToString()).ToUniversalTime();
						}
					}
				}
			}
			catch { }
			return fallbackNowUtc.AddMilliseconds(-Environment.TickCount);
		}

		#endregion
	}
}
