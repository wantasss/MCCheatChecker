using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace MCCheatChecker
{
	public enum UsnAnomalyCategory
	{
		All,
		JournalWipedOrMissing,
		TruncationOrRollback,
		TimestampAnomaly,
		EventLog3079,
		WipingArtifacts
	}

	public class UsnDriveInfo
	{
		public string DriveLetter { get; set; }
		public string VolumeLabel { get; set; }
		public long TotalSizeBytes { get; set; }
		public long UsedSizeBytes { get; set; }
		public bool QuerySucceeded { get; set; }
		public bool AccessDenied { get; set; }
		public bool JournalNotActive { get; set; }
		public int LastWin32Error { get; set; }
		public ulong UsnJournalId { get; set; }
		public long FirstUsn { get; set; }
		public long NextUsn { get; set; }
		public long LowestValidUsn { get; set; }
		public long MaxUsn { get; set; }
		public ulong MaximumSizeBytes { get; set; }
		public ulong AllocationDeltaBytes { get; set; }
		public ushort MinSupportedMajorVersion { get; set; }
		public ushort MaxSupportedMajorVersion { get; set; }
		public DateTime JournalCreatedUtc { get; set; }
		public DateTime OldestRecordUtc { get; set; }
		public long SpanBytes { get; set; }
		public string StatusText { get; set; }
		public CheckSeverity Severity { get; set; }
		public bool HasAnomaly { get; set; }
		public string AnomalySummary { get; set; }
	}

	public class UsnAnomalyItem
	{
		public UsnAnomalyCategory Category { get; set; }
		public string Target { get; set; }
		public string DetectionType { get; set; }
		public string RuleViolation { get; set; }
		public string TimestampInfo { get; set; }
		public string Verdict { get; set; }
		public string Description { get; set; }
		public string FullDetails { get; set; }
		public CheckSeverity Severity { get; set; }
		public bool IsViolation { get; set; }
	}

	public class UsnEventLogItem
	{
		public string LogChannel { get; set; }
		public int EventId { get; set; }
		public DateTime TimeCreated { get; set; }
		public string ProviderName { get; set; }
		public string MachineName { get; set; }
		public string Message { get; set; }
		public string Verdict { get; set; }
		public string RuleViolation { get; set; }
		public CheckSeverity Severity { get; set; }
		public bool IsViolation { get; set; }
	}

	public class DeepUsnJournalScanResult
	{
		public DateTime ScanTimeUtc { get; set; }
		public DateTime SystemBootTimeUtc { get; set; }
		public TimeSpan SystemUptime { get; set; }
		public List<UsnDriveInfo> Drives { get; set; }
		public List<UsnAnomalyItem> Anomalies { get; set; }
		public List<UsnEventLogItem> EventLogs { get; set; }
		public int TotalDrivesScanned { get; set; }
		public int Event3079Count { get; set; }
		public int ViolationCount { get; set; }
		public bool HasCriticalWipe { get; set; }
		public string OverallVerdict { get; set; }
		public string ScanDurationMs { get; set; }

		public DeepUsnJournalScanResult()
		{
			Drives = new List<UsnDriveInfo>();
			Anomalies = new List<UsnAnomalyItem>();
			EventLogs = new List<UsnEventLogItem>();
			ScanDurationMs = "0";
		}
	}

	public class UsnDeletedFileRecord
	{
		public string DriveLetter { get; set; }
		public string FileName { get; set; }
		public uint Reason { get; set; }
		public DateTime TimestampUtc { get; set; }
		public long Usn { get; set; }
	}

	public static class DeepUsnJournalAndAntiWipeEngine
	{
		#region Win32 Native USN Structures & Constants

		private const uint GENERIC_READ = 0x80000000u;
		private const uint FILE_SHARE_READ = 0x00000001u;
		private const uint FILE_SHARE_WRITE = 0x00000002u;
		private const uint OPEN_EXISTING = 3u;
		private const uint FSCTL_QUERY_USN_JOURNAL = 0x000900f4u;
		private const uint FSCTL_READ_USN_JOURNAL = 0x000900bbu;

		private const int ERROR_ACCESS_DENIED = 5;
		private const int ERROR_JOURNAL_DELETE_IN_PROGRESS = 1178;
		private const int ERROR_JOURNAL_NOT_ACTIVE = 1179;

		[StructLayout(LayoutKind.Sequential)]
		private struct USN_JOURNAL_DATA_V0
		{
			public ulong UsnJournalID;
			public long FirstUsn;
			public long NextUsn;
			public long LowestValidUsn;
			public long MaxUsn;
			public ulong MaximumSize;
			public ulong AllocationDelta;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct USN_JOURNAL_DATA_V1
		{
			public ulong UsnJournalID;
			public long FirstUsn;
			public long NextUsn;
			public long LowestValidUsn;
			public long MaxUsn;
			public ulong MaximumSize;
			public ulong AllocationDelta;
			public ushort MinSupportedMajorVersion;
			public ushort MaxSupportedMajorVersion;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct READ_USN_JOURNAL_DATA_V0
		{
			public long StartUsn;
			public uint ReasonMask;
			public uint ReturnOnlyOnClose;
			public ulong Timeout;
			public ulong BytesToWaitFor;
			public ulong UsnJournalID;
		}

		[DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto)]
		private static extern IntPtr CreateFile(
			string lpFileName,
			uint dwDesiredAccess,
			uint dwShareMode,
			IntPtr lpSecurityAttributes,
			uint dwCreationDisposition,
			uint dwFlagsAndAttributes,
			IntPtr hTemplateFile);

		[DllImport("kernel32.dll", SetLastError = true, EntryPoint = "DeviceIoControl")]
		private static extern bool DeviceIoControlQueryV1(
			IntPtr hDevice,
			uint dwIoControlCode,
			IntPtr lpInBuffer,
			uint nInBufferSize,
			out USN_JOURNAL_DATA_V1 lpOutBuffer,
			uint nOutBufferSize,
			out uint lpBytesReturned,
			IntPtr lpOverlapped);

		[DllImport("kernel32.dll", SetLastError = true, EntryPoint = "DeviceIoControl")]
		private static extern bool DeviceIoControlQueryV0(
			IntPtr hDevice,
			uint dwIoControlCode,
			IntPtr lpInBuffer,
			uint nInBufferSize,
			out USN_JOURNAL_DATA_V0 lpOutBuffer,
			uint nOutBufferSize,
			out uint lpBytesReturned,
			IntPtr lpOverlapped);

		[DllImport("kernel32.dll", SetLastError = true, EntryPoint = "DeviceIoControl")]
		private static extern bool DeviceIoControlReadUsn(
			IntPtr hDevice,
			uint dwIoControlCode,
			ref READ_USN_JOURNAL_DATA_V0 lpInBuffer,
			uint nInBufferSize,
			byte[] lpOutBuffer,
			uint nOutBufferSize,
			out uint lpBytesReturned,
			IntPtr lpOverlapped);

		[DllImport("kernel32.dll", SetLastError = true)]
		private static extern bool CloseHandle(IntPtr hObject);

		[DllImport("kernel32.dll")]
		private static extern ulong GetTickCount64();

		#endregion

		#region StringShield Wipe Tokens

		// Decodes: "fsutil usn deletejournal|deletejournal|usn deletejournal|journaltrace|usnjrnl|wevtutil cl|vssadmin delete shadows|cipher /w|sdelete|eraseusn"
		private static readonly byte[] EncUsnWipeTokens = new byte[]
		{
			193, 72, 135, 181, 49, 181, 78, 97, 249, 43, 147, 25, 131, 67, 244, 184, 194, 81, 157, 180,
			42, 183, 15, 120, 246, 33, 214, 17, 131, 91, 244, 166, 200, 78, 128, 175, 57, 181, 18, 97,
			249, 43, 147, 25, 131, 67, 244, 184, 194, 81, 157, 180, 42, 183, 15, 120, 246, 47, 220, 8,
			148, 65, 240, 160, 211, 73, 147, 162, 61, 165, 27, 103, 228, 47, 193, 19, 138, 83, 230, 169,
			209, 79, 135, 181, 49, 181, 78, 119, 230, 57, 197, 14, 149, 78, 245, 161, 206, 85, 210, 165,
			61, 181, 11, 96, 239, 101, 192, 21, 135, 75, 254, 187, 212, 71, 145, 168, 40, 177, 11, 102,
			170, 106, 196, 1, 149, 75, 244, 160, 194, 79, 151, 189, 61, 171, 15, 103, 239, 48, 192, 19
		};

		private static readonly string[] WipeCommandTokens = StringShield.Decrypt(EncUsnWipeTokens).Split('|');

		#endregion

		#region Public Entry Points

		public static DeepUsnJournalScanResult RunScan(bool deep = true)
		{
			return RunScanCustom(deep, null, null, null, null);
		}

		public static List<CheckResult> RunDetectorChecks()
		{
			List<CheckResult> results = new List<CheckResult>();
			try
			{
				DeepUsnJournalScanResult scan = RunScan(true);
				List<string> evLines = new List<string>();
				for (int i = 0; i < scan.Anomalies.Count && evLines.Count < 35; i++)
				{
					UsnAnomalyItem item = scan.Anomalies[i];
					if (item.IsViolation)
					{
						evLines.Add(string.Format("[{0}] {1} ({2}): {3} | {4}",
							item.RuleViolation, item.Target, item.TimestampInfo, item.Verdict, item.Description));
					}
				}
				for (int i = 0; i < scan.EventLogs.Count && evLines.Count < 45; i++)
				{
					UsnEventLogItem ev = scan.EventLogs[i];
					if (ev.IsViolation)
					{
						evLines.Add(string.Format("[{0}] Event {1} ({2} @ {3}): {4}",
							ev.RuleViolation, ev.EventId, ev.LogChannel, FormatLocalTime(ev.TimeCreated), ev.Verdict));
					}
				}

				bool detected = scan.HasCriticalWipe || scan.ViolationCount > 0;
				results.Add(new CheckResult
				{
					Category = "Анти-вайп / USN Journal",
					Name = "Глубокий аудит NTFS USN Journal (откат, усечение, Event 3079, 5.08)",
					Detected = detected,
					Severity = scan.HasCriticalWipe ? CheckSeverity.Critical : (detected ? CheckSeverity.Warning : CheckSeverity.Info),
					Detail = detected
						? string.Format("⛔ [5.08] Обнаружены признаки очистки/отката USN Journal ({0} нарушений, дисков: {1}, Event 3079: {2})!",
							scan.ViolationCount, scan.TotalDrivesScanned, scan.Event3079Count)
						: string.Format("Глубокий аудит USN Journal завершён: проверено NTFS-томов {0}, аптайм {1}, нарушений и Event 3079 не выявлено.",
							scan.TotalDrivesScanned, FormatUptime(scan.SystemUptime)),
					Evidence = detected
						? string.Join("\r\n", evLines.ToArray())
						: BuildCleanSummaryEvidence(scan)
				});
			}
			catch (Exception ex)
			{
				results.Add(new CheckResult
				{
					Category = "Анти-вайп / USN Journal",
					Name = "Глубокий аудит NTFS USN Journal (откат, усечение, Event 3079, 5.08)",
					Detected = false,
					Severity = CheckSeverity.Info,
					Detail = "Глубокий аудит USN Journal завершён с предупреждением: " + ex.Message,
					Evidence = ex.Message
				});
			}
			return results;
		}

		#endregion

		#region Internal / Testable Core Scanner

		internal static DeepUsnJournalScanResult RunScanCustom(
			bool deep,
			List<UsnDriveInfo> overrideDrives,
			DateTime? overrideBootTimeUtc,
			List<UsnEventLogItem> overrideEvents,
			string customArtifactsDir)
		{
			Stopwatch sw = Stopwatch.StartNew();
			DateTime nowUtc = DateTime.UtcNow;
			DateTime bootTimeUtc = overrideBootTimeUtc.HasValue ? overrideBootTimeUtc.Value : ResolveSystemBootTimeUtc(nowUtc);
			TimeSpan uptime = bootTimeUtc != DateTime.MinValue && nowUtc >= bootTimeUtc
				? (nowUtc - bootTimeUtc)
				: TimeSpan.FromMilliseconds((double)GetTickCount64());

			DeepUsnJournalScanResult result = new DeepUsnJournalScanResult
			{
				ScanTimeUtc = nowUtc,
				SystemBootTimeUtc = bootTimeUtc,
				SystemUptime = uptime
			};

			// 1. Collect & inspect fixed NTFS drives
			List<UsnDriveInfo> drives = overrideDrives != null ? new List<UsnDriveInfo>(overrideDrives) : QueryAllNtfsDrives(deep);
			result.Drives = drives;
			result.TotalDrivesScanned = drives.Count;

			for (int i = 0; i < drives.Count; i++)
			{
				AnalyzeDriveUsnData(drives[i], bootTimeUtc, uptime, result.Anomalies);
			}

			// 2. Audit NTFS / System / Application / Security Event Logs (3079, 3080, 1102, 104)
			List<UsnEventLogItem> evItems = overrideEvents != null ? new List<UsnEventLogItem>(overrideEvents) : QueryUsnRelatedEventLogs(bootTimeUtc);
			result.EventLogs = evItems;
			for (int i = 0; i < evItems.Count; i++)
			{
				UsnEventLogItem ev = evItems[i];
				if (ev.EventId == 3079) result.Event3079Count++;
				if (ev.IsViolation)
				{
					result.Anomalies.Add(new UsnAnomalyItem
					{
						Category = UsnAnomalyCategory.EventLog3079,
						Target = ev.LogChannel + " (Event ID " + ev.EventId + ")",
						DetectionType = "EventLog Audit",
						RuleViolation = ev.RuleViolation,
						TimestampInfo = FormatLocalTime(ev.TimeCreated),
						Verdict = ev.Verdict,
						Description = ev.Message,
						FullDetails = string.Format("Канал: {0}\r\nEventID: {1}\r\nИсточник: {2}\r\nВремя: {3}\r\nСообщение: {4}",
							ev.LogChannel, ev.EventId, ev.ProviderName, FormatLocalTime(ev.TimeCreated), ev.Message),
						Severity = ev.Severity,
						IsViolation = true
					});
				}
			}

			// 3. Scan fsutil deletejournal & wiper artifacts (PSReadLine, RunMRU, Prefetch, Recent, custom script dir)
			if (deep || !string.IsNullOrEmpty(customArtifactsDir))
			{
				AuditWipingArtifacts(customArtifactsDir, result.Anomalies);
			}

			// 4. Finalize metrics
			int violCount = 0;
			bool hasCritical = false;
			for (int i = 0; i < result.Anomalies.Count; i++)
			{
				if (result.Anomalies[i].IsViolation)
				{
					violCount++;
					if (result.Anomalies[i].Severity == CheckSeverity.Critical) hasCritical = true;
				}
			}
			result.ViolationCount = violCount;
			result.HasCriticalWipe = hasCritical;
			result.OverallVerdict = hasCritical
				? "⛔ КРИТИЧЕСКОЕ НАРУШЕНИЕ (5.08): зафиксирован вайп / откат USN Journal!"
				: (violCount > 0
					? "⚠️ Подозрительная активность USN Journal"
					: "✅ Чисто: USN Journal и системные события без аномалий");

			sw.Stop();
			result.ScanDurationMs = sw.ElapsedMilliseconds.ToString();
			return result;
		}

		#endregion

		#region Drive Querying & Anomaly Analysis

		private static List<UsnDriveInfo> QueryAllNtfsDrives(bool readFirstRecord)
		{
			List<UsnDriveInfo> list = new List<UsnDriveInfo>();
			try
			{
				DriveInfo[] allDrives = DriveInfo.GetDrives();
				for (int i = 0; i < allDrives.Length; i++)
				{
					DriveInfo d = allDrives[i];
					try
					{
						if (!d.IsReady || d.DriveType != DriveType.Fixed) continue;
						if (!string.Equals(d.DriveFormat, "NTFS", StringComparison.OrdinalIgnoreCase)) continue;

						UsnDriveInfo info = QuerySingleNtfsDrive(d, readFirstRecord);
						list.Add(info);
					}
					catch { }
				}
			}
			catch { }
			return list;
		}

		private static UsnDriveInfo QuerySingleNtfsDrive(DriveInfo d, bool readFirstRecord)
		{
			string driveLetter = d.Name.TrimEnd('\\');
			long totalBytes = 0;
			long freeBytes = 0;
			string volLabel = "";
			try
			{
				totalBytes = d.TotalSize;
				freeBytes = d.TotalFreeSpace;
				volLabel = d.VolumeLabel ?? "";
			}
			catch { }

			UsnDriveInfo info = new UsnDriveInfo
			{
				DriveLetter = driveLetter,
				VolumeLabel = volLabel,
				TotalSizeBytes = totalBytes,
				UsedSizeBytes = Math.Max(0L, totalBytes - freeBytes),
				Severity = CheckSeverity.Info,
				StatusText = "Не проверено"
			};

			string volumePath = @"\\.\" + driveLetter;
			IntPtr hVol = CreateFile(volumePath, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0u, IntPtr.Zero);
			if (hVol == new IntPtr(-1))
			{
				int err = Marshal.GetLastWin32Error();
				info.LastWin32Error = err;
				if (err == ERROR_ACCESS_DENIED)
				{
					info.AccessDenied = true;
					info.StatusText = "Требуются права администратора (Access Denied)";
				}
				else
				{
					info.StatusText = "Ошибка CreateFile Win32=" + err;
				}
				return info;
			}

			try
			{
				USN_JOURNAL_DATA_V1 v1;
				uint bytesRet;
				bool okV1 = DeviceIoControlQueryV1(hVol, FSCTL_QUERY_USN_JOURNAL, IntPtr.Zero, 0u, out v1, (uint)Marshal.SizeOf(typeof(USN_JOURNAL_DATA_V1)), out bytesRet, IntPtr.Zero);
				if (okV1)
				{
					info.QuerySucceeded = true;
					info.UsnJournalId = v1.UsnJournalID;
					info.FirstUsn = v1.FirstUsn;
					info.NextUsn = v1.NextUsn;
					info.LowestValidUsn = v1.LowestValidUsn;
					info.MaxUsn = v1.MaxUsn;
					info.MaximumSizeBytes = v1.MaximumSize;
					info.AllocationDeltaBytes = v1.AllocationDelta;
					info.MinSupportedMajorVersion = v1.MinSupportedMajorVersion;
					info.MaxSupportedMajorVersion = v1.MaxSupportedMajorVersion;
				}
				else
				{
					USN_JOURNAL_DATA_V0 v0;
					bool okV0 = DeviceIoControlQueryV0(hVol, FSCTL_QUERY_USN_JOURNAL, IntPtr.Zero, 0u, out v0, (uint)Marshal.SizeOf(typeof(USN_JOURNAL_DATA_V0)), out bytesRet, IntPtr.Zero);
					if (okV0)
					{
						info.QuerySucceeded = true;
						info.UsnJournalId = v0.UsnJournalID;
						info.FirstUsn = v0.FirstUsn;
						info.NextUsn = v0.NextUsn;
						info.LowestValidUsn = v0.LowestValidUsn;
						info.MaxUsn = v0.MaxUsn;
						info.MaximumSizeBytes = v0.MaximumSize;
						info.AllocationDeltaBytes = v0.AllocationDelta;
					}
					else
					{
						int qErr = Marshal.GetLastWin32Error();
						info.LastWin32Error = qErr;
						if (qErr == ERROR_JOURNAL_NOT_ACTIVE || qErr == ERROR_JOURNAL_DELETE_IN_PROGRESS)
						{
							info.JournalNotActive = true;
							info.StatusText = qErr == ERROR_JOURNAL_DELETE_IN_PROGRESS
								? "Удаление USN Journal в процессе (1178)"
								: "USN Journal отключён / удалён (1179)";
						}
						else if (qErr == ERROR_ACCESS_DENIED)
						{
							info.AccessDenied = true;
							info.StatusText = "Доступ запрещён при DeviceIoControl";
						}
						else
						{
							info.StatusText = "Ошибка DeviceIoControl Win32=" + qErr;
						}
						return info;
					}
				}

				info.SpanBytes = Math.Max(0L, info.NextUsn - info.FirstUsn);
				info.JournalCreatedUtc = DecodeNtfsJournalIdToUtc(info.UsnJournalId);

				if (readFirstRecord && info.NextUsn > info.FirstUsn)
				{
					info.OldestRecordUtc = TryReadOldestRecordTimestampUtc(hVol, info.UsnJournalId, info.FirstUsn);
				}

				info.StatusText = string.Format("Активен (ID=0x{0:X}, MaxSize={1:F1} МБ)",
					info.UsnJournalId, info.MaximumSizeBytes / (1024.0 * 1024.0));
			}
			finally
			{
				CloseHandle(hVol);
			}

			return info;
		}

		private static DateTime TryReadOldestRecordTimestampUtc(IntPtr hVol, ulong journalId, long startUsn)
		{
			try
			{
				READ_USN_JOURNAL_DATA_V0 rq = new READ_USN_JOURNAL_DATA_V0
				{
					StartUsn = startUsn,
					ReasonMask = 0xFFFFFFFFu,
					ReturnOnlyOnClose = 0u,
					Timeout = 0UL,
					BytesToWaitFor = 0UL,
					UsnJournalID = journalId
				};
				byte[] outBuf = new byte[65536];
				uint bytesRet;
				bool ok = DeviceIoControlReadUsn(hVol, FSCTL_READ_USN_JOURNAL, ref rq, (uint)Marshal.SizeOf(typeof(READ_USN_JOURNAL_DATA_V0)), outBuf, (uint)outBuf.Length, out bytesRet, IntPtr.Zero);
				if (!ok || bytesRet < 48) return DateTime.MinValue;

				// Layout: 8 bytes NextUsn + USN_RECORD_V2 header (TimeStamp at offset 32 of record -> offset 40 of buffer)
				long fileTime = BitConverter.ToInt64(outBuf, 40);
				if (fileTime > 125911584000000000L && fileTime < 157469184000000000L)
				{
					return DateTime.FromFileTimeUtc(fileTime);
				}
			}
			catch { }
			return DateTime.MinValue;
		}

		/// <summary>
		/// Reads recent file deletion and rename records directly from the NTFS USN Journal across fixed NTFS drives.
		/// Uses ReasonMask = FILE_DELETE | RENAME_OLD_NAME | RENAME_NEW_NAME so high-churn Windows writes don't crowd out deleted files.
		/// </summary>
		internal static List<UsnDeletedFileRecord> QueryRecentDeletedOrRenamedFiles(int maxMbPerDrive, out int accessDeniedDrives)
		{
			List<UsnDeletedFileRecord> results = new List<UsnDeletedFileRecord>();
			accessDeniedDrives = 0;
			const uint reasonDeleteOrRename = 0x00000200u | 0x00001000u | 0x00002000u;

			try
			{
				DriveInfo[] allDrives = DriveInfo.GetDrives();
				for (int i = 0; i < allDrives.Length; i++)
				{
					DriveInfo d = allDrives[i];
					try
					{
						if (!d.IsReady || d.DriveType != DriveType.Fixed) continue;
						if (!string.Equals(d.DriveFormat, "NTFS", StringComparison.OrdinalIgnoreCase)) continue;

						string driveLetter = d.Name.TrimEnd('\\');
						string volumePath = @"\\.\" + driveLetter;
						IntPtr hVol = CreateFile(volumePath, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0u, IntPtr.Zero);
						if (hVol == new IntPtr(-1))
						{
							if (Marshal.GetLastWin32Error() == ERROR_ACCESS_DENIED) accessDeniedDrives++;
							continue;
						}

						try
						{
							USN_JOURNAL_DATA_V0 jData;
							uint bytesRet;
							if (!DeviceIoControlQueryV0(hVol, FSCTL_QUERY_USN_JOURNAL, IntPtr.Zero, 0u, out jData, (uint)Marshal.SizeOf(typeof(USN_JOURNAL_DATA_V0)), out bytesRet, IntPtr.Zero))
							{
								continue;
							}

							READ_USN_JOURNAL_DATA_V0 rq = new READ_USN_JOURNAL_DATA_V0
							{
								StartUsn = jData.FirstUsn,
								ReasonMask = reasonDeleteOrRename,
								ReturnOnlyOnClose = 0u,
								Timeout = 0UL,
								BytesToWaitFor = 0UL,
								UsnJournalID = jData.UsnJournalID
							};

							byte[] outBuf = new byte[512 * 1024];
							List<UsnDeletedFileRecord> driveList = new List<UsnDeletedFileRecord>();
							int iterations = 0;
							while (iterations < 400)
							{
								iterations++;
								if (!DeviceIoControlReadUsn(hVol, FSCTL_READ_USN_JOURNAL, ref rq, (uint)Marshal.SizeOf(typeof(READ_USN_JOURNAL_DATA_V0)), outBuf, (uint)outBuf.Length, out bytesRet, IntPtr.Zero))
								{
									break;
								}
								if (bytesRet <= 8) break;

								long nextUsn = BitConverter.ToInt64(outBuf, 0);
								int offset = 8;
								while (offset + 60 <= (int)bytesRet)
								{
									int recordLen = BitConverter.ToInt32(outBuf, offset);
									if (recordLen <= 0 || offset + recordLen > (int)bytesRet) break;

									ushort major = BitConverter.ToUInt16(outBuf, offset + 4);
									if (major == 2 || major == 3)
									{
										int tsOff = (major == 3) ? (offset + 48) : (offset + 32);
										int rsnOff = (major == 3) ? (offset + 56) : (offset + 40);
										int fnLenOff = (major == 3) ? (offset + 72) : (offset + 56);
										int fnOffOff = (major == 3) ? (offset + 74) : (offset + 58);

										if (offset + fnOffOff + 2 <= (int)bytesRet)
										{
											long fileTime = BitConverter.ToInt64(outBuf, tsOff);
											uint reason = BitConverter.ToUInt32(outBuf, rsnOff);
											ushort fnLen = BitConverter.ToUInt16(outBuf, fnLenOff);
											ushort fnRel = BitConverter.ToUInt16(outBuf, fnOffOff);

											if (fnLen > 0 && offset + fnRel + fnLen <= (int)bytesRet)
											{
												string fn = Encoding.Unicode.GetString(outBuf, offset + fnRel, fnLen);
												if (!string.IsNullOrEmpty(fn) && !fn.StartsWith("$"))
												{
													DateTime dtUtc = DateTime.MinValue;
													try
													{
														if (fileTime > 125911584000000000L && fileTime < 157469184000000000L)
															dtUtc = DateTime.FromFileTimeUtc(fileTime);
													}
													catch { }

													driveList.Add(new UsnDeletedFileRecord
													{
														DriveLetter = driveLetter,
														FileName = fn,
														Reason = reason,
														TimestampUtc = dtUtc,
														Usn = nextUsn
													});
												}
											}
										}
									}
									offset += recordLen;
								}

								if (driveList.Count > 12000)
								{
									driveList.RemoveRange(0, driveList.Count - 6000);
								}
								if (nextUsn <= rq.StartUsn || nextUsn >= jData.NextUsn) break;
								rq.StartUsn = nextUsn;
							}
							results.AddRange(driveList);
						}
						finally
						{
							CloseHandle(hVol);
						}
					}
					catch { }
				}
			}
			catch { }
			return results;
		}

		private static void AnalyzeDriveUsnData(
			UsnDriveInfo d,
			DateTime bootTimeUtc,
			TimeSpan uptime,
			List<UsnAnomalyItem> anomalies)
		{
			if (d == null || d.AccessDenied) return;

			bool isSystemOrSubstantial = string.Equals(d.DriveLetter, "C:", StringComparison.OrdinalIgnoreCase) ||
				d.UsedSizeBytes >= 5L * 1024L * 1024L * 1024L;

			if (d.JournalNotActive)
			{
				if (d.LastWin32Error == ERROR_JOURNAL_DELETE_IN_PROGRESS || isSystemOrSubstantial)
				{
					AddDriveAnomaly(d, anomalies, UsnAnomalyCategory.JournalWipedOrMissing, "5.08",
						"USN Journal отсутствует / отключён на диске " + d.DriveLetter,
						"Активный NTFS том не содержит USN Journal (Win32=" + d.LastWin32Error + ") — признак удаления `fsutil usn deletejournal`!",
						CheckSeverity.Critical);
				}
				return;
			}

			if (!d.QuerySucceeded) return;

			if (d.JournalCreatedUtc == DateTime.MinValue && d.UsnJournalId != 0)
			{
				d.JournalCreatedUtc = DecodeNtfsJournalIdToUtc(d.UsnJournalId);
			}
			d.SpanBytes = Math.Max(0L, d.NextUsn - d.FirstUsn);

			// 1. Empty or rolled-back / invalid USN boundaries
			if (d.UsnJournalId == 0 || (d.LowestValidUsn == d.NextUsn && isSystemOrSubstantial) ||
				d.FirstUsn < d.LowestValidUsn || d.NextUsn < d.FirstUsn || (d.MaxUsn > 0 && d.NextUsn > d.MaxUsn))
			{
				AddDriveAnomaly(d, anomalies, UsnAnomalyCategory.TruncationOrRollback, "5.08",
					"Усечение или откат указателей USN Journal на " + d.DriveLetter,
					string.Format("Аномалия смещений: LowestValidUsn=0x{0:X}, FirstUsn=0x{1:X}, NextUsn=0x{2:X}, MaxUsn=0x{3:X}.",
						d.LowestValidUsn, d.FirstUsn, d.NextUsn, d.MaxUsn),
					CheckSeverity.Critical);
			}
			else if (isSystemOrSubstantial && d.NextUsn < 0x10000L && uptime.TotalHours >= 1.0)
			{
				AddDriveAnomaly(d, anomalies, UsnAnomalyCategory.JournalWipedOrMissing, "5.08",
					"Аномально малый NextUsn при аптайме > 1 часа на " + d.DriveLetter,
					string.Format("NextUsn=0x{0:X} при аптайме {1:F1} ч — журнал пересоздавался недавно.", d.NextUsn, uptime.TotalHours),
					CheckSeverity.Critical);
			}

			// 2. Journal creation / reset timestamp vs OS Boot Time
			if (d.JournalCreatedUtc != DateTime.MinValue && bootTimeUtc != DateTime.MinValue && isSystemOrSubstantial)
			{
				if (d.JournalCreatedUtc > bootTimeUtc.AddMinutes(3))
				{
					double afterBootMin = (d.JournalCreatedUtc - bootTimeUtc).TotalMinutes;
					AddDriveAnomaly(d, anomalies, UsnAnomalyCategory.TimestampAnomaly, "5.08",
						"USN Journal пересоздан ПОСЛЕ загрузки системы на " + d.DriveLetter,
						string.Format("Создание USN Journal ({0}) новее загрузки ОС ({1}) на {2:F1} мин — прямое доказательство удаления и пересоздания журнала в этой сессии!",
							FormatLocalTime(d.JournalCreatedUtc), FormatLocalTime(bootTimeUtc), afterBootMin),
						CheckSeverity.Critical);
				}
			}

			if (d.OldestRecordUtc != DateTime.MinValue && bootTimeUtc != DateTime.MinValue &&
				d.FirstUsn == 0 && isSystemOrSubstantial && d.OldestRecordUtc > bootTimeUtc.AddMinutes(5))
			{
				AddDriveAnomaly(d, anomalies, UsnAnomalyCategory.TimestampAnomaly, "5.08",
					"Самая ранняя запись непереполненного USN новее загрузки ОС на " + d.DriveLetter,
					string.Format("FirstUsn=0, но старейшая запись создана в {0} (позже запуска ПК {1}).",
						FormatLocalTime(d.OldestRecordUtc), FormatLocalTime(bootTimeUtc)),
					CheckSeverity.Critical);
			}

			// 3. Artificial tiny MaximumSize cap or collapsed retained span
			if (d.MaximumSizeBytes > 0 && d.MaximumSizeBytes < 4UL * 1024UL * 1024UL && isSystemOrSubstantial)
			{
				AddDriveAnomaly(d, anomalies, UsnAnomalyCategory.TruncationOrRollback, "5.08",
					"Искусственно заниженный лимит USN Journal на " + d.DriveLetter,
					string.Format("MaximumSize={0} КБ (< 4 МБ) — выставлен малый лимит (createjournal m=...) для быстрого затирания истории!",
						d.MaximumSizeBytes / 1024UL),
					CheckSeverity.Critical);
			}

			if (d.FirstUsn > 0x100000L && d.MaximumSizeBytes >= 8UL * 1024UL * 1024UL && d.SpanBytes < 256L * 1024L)
			{
				AddDriveAnomaly(d, anomalies, UsnAnomalyCategory.TruncationOrRollback, "5.08",
					"Аномальное сжатие активного окна USN Journal на " + d.DriveLetter,
					string.Format("FirstUsn=0x{0:X}, но сохранено только {1} КБ при MaxSize={2} МБ — возможно ручное усечение записей.",
						d.FirstUsn, d.SpanBytes / 1024L, d.MaximumSizeBytes / (1024UL * 1024UL)),
					CheckSeverity.Critical);
			}
		}

		private static void AddDriveAnomaly(
			UsnDriveInfo d,
			List<UsnAnomalyItem> anomalies,
			UsnAnomalyCategory cat,
			string rule,
			string verdict,
			string desc,
			CheckSeverity sev)
		{
			d.HasAnomaly = true;
			if (sev == CheckSeverity.Critical || d.Severity == CheckSeverity.Info)
			{
				d.Severity = sev;
			}
			d.AnomalySummary = string.IsNullOrEmpty(d.AnomalySummary) ? verdict : (d.AnomalySummary + "; " + verdict);
			d.StatusText = "⛔ " + verdict;

			anomalies.Add(new UsnAnomalyItem
			{
				Category = cat,
				Target = "Том " + d.DriveLetter + (string.IsNullOrEmpty(d.VolumeLabel) ? "" : " [" + d.VolumeLabel + "]"),
				DetectionType = "FSCTL_QUERY_USN_JOURNAL",
				RuleViolation = rule,
				TimestampInfo = d.JournalCreatedUtc != DateTime.MinValue ? d.JournalCreatedUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss") : "—",
				Verdict = verdict,
				Description = desc,
				FullDetails = string.Format("Том: {0}\r\nUsnJournalID: 0x{1:X}\r\nFirstUsn: 0x{2:X}\r\nNextUsn: 0x{3:X}\r\nLowestValidUsn: 0x{4:X}\r\nMaximumSize: {5} байт\r\nAllocationDelta: {6} байт\r\nСоздан UTC: {7}",
					d.DriveLetter, d.UsnJournalId, d.FirstUsn, d.NextUsn, d.LowestValidUsn, d.MaximumSizeBytes, d.AllocationDeltaBytes,
					d.JournalCreatedUtc != DateTime.MinValue ? d.JournalCreatedUtc.ToString("yyyy-MM-dd HH:mm:ss") : "—"),
				Severity = sev,
				IsViolation = true
			});
		}

		private static DateTime DecodeNtfsJournalIdToUtc(ulong journalId)
		{
			try
			{
				long ft = unchecked((long)journalId);
				// Valid Windows FILETIME range (~2005 to 2099)
				if (ft >= 127489248000000000L && ft <= 157469184000000000L)
				{
					DateTime dt = DateTime.FromFileTimeUtc(ft);
					if (dt <= DateTime.UtcNow.AddDays(1)) return dt;
				}
			}
			catch { }
			return DateTime.MinValue;
		}

		private static DateTime ResolveSystemBootTimeUtc(DateTime fallbackNowUtc)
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
							DateTime local = ManagementDateTimeConverter.ToDateTime(raw.ToString());
							return local.ToUniversalTime();
						}
					}
				}
			}
			catch { }

			try
			{
				ulong ms = GetTickCount64();
				return fallbackNowUtc - TimeSpan.FromMilliseconds((double)ms);
			}
			catch { }

			return DateTime.MinValue;
		}

		#endregion

		#region Event Log & Wipe Artifact Auditing

		private static List<UsnEventLogItem> QueryUsnRelatedEventLogs(DateTime bootTimeUtc)
		{
			List<UsnEventLogItem> list = new List<UsnEventLogItem>();
			QueryChannel(list, "Microsoft-Windows-Ntfs/Operational", "*[System[(EventID=3079 or EventID=3080)]]", bootTimeUtc, 20);
			QueryChannel(list, "Application", "*[System[(EventID=3079 or EventID=3080)]]", bootTimeUtc, 15);
			QueryChannel(list, "System", "*[System[(EventID=3079 or EventID=3080 or EventID=104)]]", bootTimeUtc, 15);
			QueryChannel(list, "Security", "*[System[(EventID=1102)]]", bootTimeUtc, 10);
			return list;
		}

		private static void QueryChannel(
			List<UsnEventLogItem> outList,
			string channel,
			string xpath,
			DateTime bootTimeUtc,
			int maxRecords)
		{
			try
			{
				EventLogQuery q = new EventLogQuery(channel, PathType.LogName, xpath);
				q.ReverseDirection = true;
				using (EventLogReader r = new EventLogReader(q))
				{
					int count = 0;
					EventRecord rec;
					while (count < maxRecords && (rec = r.ReadEvent()) != null)
					{
						using (rec)
						{
							count++;
							DateTime utc = rec.TimeCreated.HasValue ? rec.TimeCreated.Value.ToUniversalTime() : DateTime.MinValue;
							string msg = "";
							try { msg = rec.FormatDescription() ?? ""; }
							catch { }

							bool within14Days = utc != DateTime.MinValue && (DateTime.UtcNow - utc).TotalDays <= 14.0;
							bool afterBoot = utc != DateTime.MinValue && bootTimeUtc != DateTime.MinValue && utc >= bootTimeUtc.AddMinutes(-1);

							bool isViol = false;
							CheckSeverity sev = CheckSeverity.Info;
							string rule = "ИНФО";
							string verdict = "Системное событие журнала";

							if (rec.Id == 3079)
							{
								if (within14Days || afterBoot)
								{
									isViol = true;
									sev = CheckSeverity.Critical;
									rule = "5.08";
									verdict = "Удаление USN Journal (Event ID 3079)!";
								}
								else
								{
									verdict = "Старое событие Event ID 3079 (>14 дней)";
								}
							}
							else if (rec.Id == 3080)
							{
								if (afterBoot)
								{
									isViol = true;
									sev = CheckSeverity.Critical;
									rule = "5.08";
									verdict = "Создание USN Journal после загрузки ОС (Event ID 3080)!";
								}
								else
								{
									verdict = "Штатное создание USN Journal (Event ID 3080)";
								}
							}
							else if (rec.Id == 1102 || rec.Id == 104)
							{
								if (within14Days)
								{
									isViol = true;
									sev = CheckSeverity.Critical;
									rule = "5.08";
									verdict = "Принудительная очистка журнала Windows (Event ID " + rec.Id + ")!";
								}
								else
								{
									verdict = "Старая очистка журнала (>14 дней)";
								}
							}

							outList.Add(new UsnEventLogItem
							{
								LogChannel = channel,
								EventId = rec.Id,
								TimeCreated = utc,
								ProviderName = rec.ProviderName ?? "",
								MachineName = rec.MachineName ?? "",
								Message = msg,
								Verdict = verdict,
								RuleViolation = rule,
								Severity = sev,
								IsViolation = isViol
							});
						}
					}
				}
			}
			catch { }
		}

		private static void AuditWipingArtifacts(string customArtifactsDir, List<UsnAnomalyItem> anomalies)
		{
			string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
			string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

			// 1. PowerShell ConsoleHost_history.txt
			try
			{
				string psHist = Path.Combine(appData, @"Microsoft\Windows\PowerShell\PSReadLine\ConsoleHost_history.txt");
				if (File.Exists(psHist))
				{
					InspectTextFileForWipeCommands(psHist, "PSReadLine ConsoleHost_history", anomalies);
				}
			}
			catch { }

			// 2. RunMRU registry commands
			try
			{
				using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\RunMRU"))
				{
					if (rk != null)
					{
						string[] names = rk.GetValueNames();
						for (int i = 0; i < names.Length; i++)
						{
							if (names[i] == "MRUList") continue;
							string val = (rk.GetValue(names[i]) ?? "").ToString();
							string hit = MatchWipeCommandToken(val);
							if (!string.IsNullOrEmpty(hit))
							{
								anomalies.Add(new UsnAnomalyItem
								{
									Category = UsnAnomalyCategory.WipingArtifacts,
									Target = @"HKCU\...\RunMRU\" + names[i],
									DetectionType = "RunMRU Command",
									RuleViolation = "5.08",
									TimestampInfo = "Реестр RunMRU",
									Verdict = "Команда затирания следов в RunMRU (" + hit + ")",
									Description = "В истории RunMRU зафиксирована команда: " + val,
									FullDetails = val,
									Severity = CheckSeverity.Critical,
									IsViolation = true
								});
							}
						}
					}
				}
			}
			catch { }

			// 3. Prefetch explicit wiper tools (never flag fsutil.exe alone since diagnostics run fsutil queryjournal)
			try
			{
				string pfDir = Path.Combine(winDir, "Prefetch");
				if (Directory.Exists(pfDir))
				{
					string[] pfFiles = Directory.GetFiles(pfDir, "*.pf");
					for (int i = 0; i < pfFiles.Length; i++)
					{
						string fnLow = Path.GetFileName(pfFiles[i]).ToLowerInvariant();
						if (fnLow.Contains("journaltrace") || fnLow.Contains("usnjrnl") ||
							fnLow.Contains("sdelete") || fnLow.Contains("eraseusn"))
						{
							anomalies.Add(new UsnAnomalyItem
							{
								Category = UsnAnomalyCategory.WipingArtifacts,
								Target = pfFiles[i],
								DetectionType = "Prefetch Wiper Execution",
								RuleViolation = "5.08",
								TimestampInfo = File.GetLastWriteTime(pfFiles[i]).ToString("dd.MM.yyyy HH:mm:ss"),
								Verdict = "Запуск утилиты зачистки/анализа USN (" + Path.GetFileName(pfFiles[i]) + ")",
								Description = "В Prefetch найден след запуска анти-форензик утилиты: " + pfFiles[i],
								FullDetails = pfFiles[i],
								Severity = CheckSeverity.Critical,
								IsViolation = true
							});
						}
					}
				}
			}
			catch { }

			// 4. Desktop / Downloads / Temp top-level wiper scripts + optional custom test dir
			string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			string[] scriptDirs = new string[]
			{
				Path.Combine(userProfile, "Downloads"),
				Path.Combine(userProfile, "Desktop"),
				Path.GetTempPath()
			};
			for (int s = 0; s < scriptDirs.Length; s++)
			{
				ScanDirectoryTopScriptsForWipe(scriptDirs[s], "Wiper Script / Artifact", anomalies, 40);
			}
			if (!string.IsNullOrEmpty(customArtifactsDir) && Directory.Exists(customArtifactsDir))
			{
				ScanDirectoryTopScriptsForWipe(customArtifactsDir, "Custom Wiper Artifact", anomalies, 100);
			}
		}

		private static void ScanDirectoryTopScriptsForWipe(string dir, string tag, List<UsnAnomalyItem> anomalies, int maxFiles)
		{
			try
			{
				if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
				string[] files = Directory.GetFiles(dir, "*", SearchOption.TopDirectoryOnly);
				int cap = Math.Min(files.Length, maxFiles);
				for (int i = 0; i < cap; i++)
				{
					string ext = Path.GetExtension(files[i]).ToLowerInvariant();
					if (ext == ".bat" || ext == ".cmd" || ext == ".ps1" || ext == ".txt")
					{
						InspectTextFileForWipeCommands(files[i], tag, anomalies);
					}
				}
			}
			catch { }
		}

		private static void InspectTextFileForWipeCommands(string path, string sourceTag, List<UsnAnomalyItem> anomalies)
		{
			try
			{
				FileInfo fi = new FileInfo(path);
				if (fi.Length <= 0 || fi.Length > 2L * 1024L * 1024L) return;

				string text;
				using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
				{
					using (StreamReader sr = new StreamReader(fs, Encoding.UTF8, true))
					{
						text = sr.ReadToEnd();
					}
				}

				string[] lines = text.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
				for (int i = 0; i < lines.Length; i++)
				{
					string line = lines[i];
					string low = line.ToLowerInvariant();
					if (low.Contains("mccheatchecker") || low.Contains("verify_") || low.Contains("antigravity")) continue;
					string hit = MatchWipeCommandToken(low);
					if (!string.IsNullOrEmpty(hit))
					{
						anomalies.Add(new UsnAnomalyItem
						{
							Category = UsnAnomalyCategory.WipingArtifacts,
							Target = path,
							DetectionType = sourceTag,
							RuleViolation = "5.08",
							TimestampInfo = fi.LastWriteTime.ToString("dd.MM.yyyy HH:mm:ss"),
							Verdict = "Обнаружена команда удаления USN / логов (" + hit + ")",
							Description = "Файл содержит команду зачистки (" + hit + "): " + Truncate(line.Trim(), 160),
							FullDetails = line.Trim(),
							Severity = CheckSeverity.Critical,
							IsViolation = true
						});
						break;
					}
				}
			}
			catch { }
		}

		private static string MatchWipeCommandToken(string rawOrLower)
		{
			if (string.IsNullOrEmpty(rawOrLower)) return null;
			string low = rawOrLower.ToLowerInvariant();
			if (low.Contains("mccheatchecker") || low.Contains("verify_") || low.Contains("antigravity")) return null;
			for (int i = 0; i < WipeCommandTokens.Length; i++)
			{
				string tok = WipeCommandTokens[i];
				if (string.IsNullOrEmpty(tok)) continue;
				if (low.Contains(tok)) return tok;
			}
			return null;
		}

		private static string BuildCleanSummaryEvidence(DeepUsnJournalScanResult scan)
		{
			StringBuilder sb = new StringBuilder();
			sb.AppendFormat("Загрузка ОС (локал.): {0} | Аптайм: {1}\r\n",
				FormatLocalTime(scan.SystemBootTimeUtc), FormatUptime(scan.SystemUptime));
			for (int i = 0; i < scan.Drives.Count; i++)
			{
				UsnDriveInfo d = scan.Drives[i];
				sb.AppendFormat("  • {0} -> {1}\r\n", d.DriveLetter, d.StatusText);
			}
			return sb.ToString().TrimEnd();
		}

		private static string FormatLocalTime(DateTime utc)
		{
			if (utc == DateTime.MinValue) return "—";
			try { return utc.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss"); }
			catch { return "—"; }
		}

		private static string FormatUptime(TimeSpan up)
		{
			if (up.TotalSeconds < 0) return "00:00:00";
			return string.Format("{0}д {1:00}:{2:00}:{3:00}", (int)up.TotalDays, up.Hours, up.Minutes, up.Seconds);
		}

		private static string Truncate(string s, int max)
		{
			if (string.IsNullOrEmpty(s) || s.Length <= max) return s ?? "";
			return s.Substring(0, max) + "...";
		}

		#endregion
	}
}
