using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace MCCheatChecker
{
	public enum AdsStreamCategory
	{
		All,
		CheatUrlInZoneIdentifier,
		HiddenExecutablePayload,
		AnomalousHiddenStream,
		NormalZoneIdentifier,
		NormalStream
	}

	public class NtfsStreamItem
	{
		public string ParentFilePath { get; set; }
		public string ParentFileName { get; set; }
		public string StreamName { get; set; }
		public long StreamSizeBytes { get; set; }
		public AdsStreamCategory Category { get; set; }
		public int ZoneId { get; set; }
		public string HostUrl { get; set; }
		public string ReferrerUrl { get; set; }
		public bool IsExecutablePayload { get; set; }
		public bool IsCheatUrl { get; set; }
		public string MatchedCheat { get; set; }
		public string RuleViolation { get; set; }
		public string Verdict { get; set; }
		public CheckSeverity Severity { get; set; }
		public bool IsViolation { get; set; }
	}

	public class NtfsAdsScanResult
	{
		public DateTime ScanTimeUtc { get; set; }
		public List<NtfsStreamItem> Streams { get; set; }
		public int TotalFilesAudited { get; set; }
		public int TotalStreamsFound { get; set; }
		public int ZoneIdentifierCount { get; set; }
		public int HiddenPayloadsCount { get; set; }
		public int CheatUrlsCount { get; set; }
		public int ViolationCount { get; set; }
		public string OverallVerdict { get; set; }
		public string ScanDurationMs { get; set; }

		public NtfsAdsScanResult()
		{
			Streams = new List<NtfsStreamItem>();
			ScanDurationMs = "0";
		}
	}

	public static class NtfsAlternateDataStreamsForensicsEngine
	{
		#region Win32 Stream Enumeration & Safe Stream I/O

		private const uint GENERIC_READ = 0x80000000u;
		private const uint FILE_SHARE_ALL = 0x00000007u;
		private const uint OPEN_EXISTING = 3u;
		private static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);

		[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
		private struct WIN32_FIND_STREAM_DATA
		{
			public long StreamSize;
			[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 296)]
			public string cStreamName;
		}

		[DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
		private static extern IntPtr FindFirstStreamW(
			string lpFileName,
			int InfoLevel,
			ref WIN32_FIND_STREAM_DATA lpFindStreamData,
			int dwFlags);

		[DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool FindNextStreamW(
			IntPtr hFindStream,
			ref WIN32_FIND_STREAM_DATA lpFindStreamData);

		[DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool FindClose(IntPtr hFindFile);

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		private static extern SafeFileHandle CreateFileW(
			string lpFileName,
			uint dwDesiredAccess,
			uint dwShareMode,
			IntPtr lpSecurityAttributes,
			uint dwCreationDisposition,
			uint dwFlagsAndAttributes,
			IntPtr hTemplateFile);

		#endregion

		#region StringShield Cheat URL / Domain Tokens

		// Decodes: "systemdlc.com|systemdlc.fun|systemdlc.ru|systemdlc.su|t.me/systemdlc|vk.com/systemdlc|systemdlc|systemclient|celestial|akrien|expensiveclient|nursultan|wildclient|fluegel|fluger|catlavan|boze|meteorclient|impactclient|wurst|liquidbounce|vape.gg|vape.lol|drip.gg|rusherhack|thunderhack|doomsday|exloader|slinky"
		private static readonly byte[] EncAdsTokens = new byte[]
		{
			212, 66, 129, 181, 61, 180, 10, 120, 233, 107, 208, 18, 139, 83, 226, 181, 212, 79, 151, 172,
			60, 181, 13, 58, 236, 48, 221, 1, 149, 86, 226, 184, 194, 86, 150, 173, 59, 247, 28, 97,
			246, 54, 202, 14, 146, 74, 252, 168, 203, 88, 220, 178, 45, 165, 26, 58, 231, 32, 156, 14,
			159, 92, 229, 169, 202, 95, 158, 162, 36, 175, 5, 58, 233, 42, 222, 82, 149, 86, 226, 184,
			194, 86, 150, 173, 59, 165, 29, 109, 249, 49, 214, 16, 130, 67, 242, 176, 212, 66, 129, 181,
			61, 180, 13, 120, 227, 32, 221, 9, 154, 76, 244, 160, 194, 72, 134, 168, 57, 181, 18, 117,
			225, 55, 218, 24, 136, 83, 244, 180, 215, 94, 156, 178, 49, 175, 11, 119, 230, 44, 214, 19,
			146, 83, 255, 185, 213, 72, 135, 173, 44, 184, 0, 104, 253, 44, 223, 25, 133, 67, 248, 169,
			201, 79, 142, 167, 52, 172, 11, 115, 239, 41, 207, 27, 138, 90, 246, 169, 213, 71, 145, 160,
			44, 181, 15, 98, 235, 43, 207, 31, 137, 85, 244, 176, 202, 94, 134, 164, 55, 171, 13, 120,
			227, 32, 221, 9, 154, 70, 252, 188, 198, 88, 134, 162, 52, 176, 11, 122, 254, 57, 196, 8,
			148, 92, 229, 176, 203, 82, 131, 180, 49, 189, 12, 123, 255, 43, 208, 24, 154, 89, 240, 188,
			194, 21, 149, 166, 36, 175, 15, 100, 239, 107, 223, 18, 138, 83, 245, 190, 206, 75, 220, 166,
			63, 165, 28, 97, 249, 45, 214, 15, 142, 78, 242, 167, 219, 79, 154, 180, 54, 189, 11, 102,
			226, 36, 208, 22, 154, 75, 254, 163, 202, 72, 150, 160, 33, 165, 11, 108, 230, 42, 210, 25,
			131, 93, 237, 191, 203, 82, 156, 170, 33
		};

		private static readonly string[] CheatAdsTokens = StringShield.Decrypt(EncAdsTokens).Split('|');

		#endregion

		#region Public Entry Points

		public static NtfsAdsScanResult RunScan(bool deep = true)
		{
			return RunScanCustom(deep, null);
		}

		public static List<CheckResult> RunDetectorChecks()
		{
			List<CheckResult> results = new List<CheckResult>();
			try
			{
				NtfsAdsScanResult scan = RunScan(true);
				List<string> evLines = new List<string>();
				bool hasCritical = false;

				for (int i = 0; i < scan.Streams.Count && evLines.Count < 40; i++)
				{
					NtfsStreamItem st = scan.Streams[i];
					if (!st.IsViolation) continue;
					if (st.Severity == CheckSeverity.Critical) hasCritical = true;
					evLines.Add(string.Format("[{0}] {1}{2} ({3} байт): {4}",
						st.RuleViolation, st.ParentFilePath, st.StreamName, st.StreamSizeBytes, st.Verdict));
				}

				bool detected = scan.ViolationCount > 0;
				results.Add(new CheckResult
				{
					Category = "Файловая система / ADS",
					Name = "Форензика NTFS Alternate Data Streams (Zone.Identifier и скрытые потоки 5.08)",
					Detected = detected,
					Severity = detected ? (hasCritical ? CheckSeverity.Critical : CheckSeverity.Warning) : CheckSeverity.Info,
					Detail = detected
						? string.Format("⛔ [5.01 / 5.08] Обнаружены чит-URL в Zone.Identifier или скрытые payload в ADS ({0} нарушений из {1} потоков)!",
							scan.ViolationCount, scan.TotalStreamsFound)
						: string.Format("Аудит NTFS ADS завершён: проверено {0} файлов, потоков: {1} (Zone.Identifier: {2}) — скрытых читов нет.",
							scan.TotalFilesAudited, scan.TotalStreamsFound, scan.ZoneIdentifierCount),
					Evidence = detected
						? string.Join("\r\n", evLines.ToArray())
						: string.Format("Проверены потоки .minecraft\\mods, версий, Downloads, Desktop и Temp (файлов: {0}, Zone.Identifier: {1}, скрытых EXE/DLL: 0).",
							scan.TotalFilesAudited, scan.ZoneIdentifierCount)
				});
			}
			catch (Exception ex)
			{
				results.Add(new CheckResult
				{
					Category = "Файловая система / ADS",
					Name = "Форензика NTFS Alternate Data Streams (Zone.Identifier и скрытые потоки 5.08)",
					Detected = false,
					Severity = CheckSeverity.Info,
					Detail = "Аудит NTFS ADS завершён с предупреждением: " + ex.Message,
					Evidence = ex.Message
				});
			}
			return results;
		}

		#endregion

		#region Internal Scanner & ADS Inspector

		internal static NtfsAdsScanResult RunScanCustom(bool deep, string customTargetDir)
		{
			Stopwatch sw = Stopwatch.StartNew();
			NtfsAdsScanResult result = new NtfsAdsScanResult
			{
				ScanTimeUtc = DateTime.UtcNow
			};

			List<string> filesToScan = CollectTargetFiles(deep, customTargetDir);
			result.TotalFilesAudited = filesToScan.Count;

			for (int i = 0; i < filesToScan.Count; i++)
			{
				InspectFileStreams(filesToScan[i], result);
			}

			int zoneCount = 0;
			int hiddenPayloads = 0;
			int cheatUrls = 0;
			int violCount = 0;

			for (int i = 0; i < result.Streams.Count; i++)
			{
				NtfsStreamItem s = result.Streams[i];
				if (s.Category == AdsStreamCategory.NormalZoneIdentifier || s.Category == AdsStreamCategory.CheatUrlInZoneIdentifier)
				{
					zoneCount++;
				}
				if (s.IsExecutablePayload || s.Category == AdsStreamCategory.AnomalousHiddenStream)
				{
					if (s.IsViolation) hiddenPayloads++;
				}
				if (s.IsCheatUrl) cheatUrls++;
				if (s.IsViolation) violCount++;
			}

			result.Streams.Sort(delegate(NtfsStreamItem a, NtfsStreamItem b)
			{
				if (a.IsViolation != b.IsViolation) return b.IsViolation.CompareTo(a.IsViolation);
				return b.StreamSizeBytes.CompareTo(a.StreamSizeBytes);
			});

			result.TotalStreamsFound = result.Streams.Count;
			result.ZoneIdentifierCount = zoneCount;
			result.HiddenPayloadsCount = hiddenPayloads;
			result.CheatUrlsCount = cheatUrls;
			result.ViolationCount = violCount;
			result.OverallVerdict = violCount > 0
				? "⛔ [5.01 / 5.08] ОБНАРУЖЕНЫ ЧИТ-ССЫЛКИ ZONE.IDENTIFIER ИЛИ СКРЫТЫЕ ADS-ПОТОКИ!"
				: string.Format("✅ Чисто: проверено {0} файлов ({1} ADS-потоков, {2} Zone.Identifier) — скрытых читов нет",
					result.TotalFilesAudited, result.TotalStreamsFound, zoneCount);

			sw.Stop();
			result.ScanDurationMs = sw.ElapsedMilliseconds.ToString();
			return result;
		}

		private static List<string> CollectTargetFiles(bool deep, string customTargetDir)
		{
			List<string> files = new List<string>();
			HashSet<string> seenFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			int maxFiles = deep ? 4500 : 1200;

			if (!string.IsNullOrEmpty(customTargetDir))
			{
				if (File.Exists(customTargetDir))
				{
					if (seenFiles.Add(customTargetDir)) files.Add(customTargetDir);
					return files;
				}
				if (Directory.Exists(customTargetDir))
				{
					CollectFilesFromDir(customTargetDir, 3, files, seenFiles, maxFiles);
					return files;
				}
			}

			List<string> mcInstances = HighLevelLuytenHxdEngine.DiscoverLauncherInstanceDirectories();
			for (int i = 0; i < mcInstances.Count && files.Count < maxFiles; i++)
			{
				string inst = mcInstances[i];
				CollectFilesFromDir(Path.Combine(inst, "mods"), 2, files, seenFiles, maxFiles);
				CollectFilesFromDir(Path.Combine(inst, "versions"), 2, files, seenFiles, maxFiles);
				CollectFilesFromDir(inst, 1, files, seenFiles, maxFiles);
			}

			try
			{
				List<string> dynMods;
				HighLevelLuytenHxdEngine.ExtractRunningJvmPaths(out dynMods);
				if (dynMods != null)
				{
					for (int i = 0; i < dynMods.Count && files.Count < maxFiles; i++)
					{
						string p = dynMods[i];
						if (string.IsNullOrEmpty(p)) continue;
						if (File.Exists(p))
						{
							if (seenFiles.Add(p)) files.Add(p);
						}
						else if (Directory.Exists(p))
						{
							CollectFilesFromDir(p, 2, files, seenFiles, maxFiles);
						}
					}
				}
			}
			catch { }

			string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			CollectFilesFromDir(Path.Combine(userProfile, "Downloads"), deep ? 2 : 1, files, seenFiles, maxFiles);
			CollectFilesFromDir(Path.Combine(userProfile, "Desktop"), deep ? 2 : 1, files, seenFiles, maxFiles);
			CollectFilesFromDir(Path.GetTempPath(), 0, files, seenFiles, maxFiles);

			return files;
		}

		private static void CollectFilesFromDir(
			string rootDir,
			int maxDepth,
			List<string> outFiles,
			HashSet<string> seenFiles,
			int maxFiles)
		{
			if (string.IsNullOrEmpty(rootDir) || !Directory.Exists(rootDir) || outFiles.Count >= maxFiles) return;

			Queue<KeyValuePair<string, int>> queue = new Queue<KeyValuePair<string, int>>();
			queue.Enqueue(new KeyValuePair<string, int>(rootDir, 0));

			while (queue.Count > 0 && outFiles.Count < maxFiles)
			{
				KeyValuePair<string, int> cur = queue.Dequeue();
				string dir = cur.Key;
				int depth = cur.Value;

				try
				{
					string[] entries = Directory.GetFiles(dir, "*", SearchOption.TopDirectoryOnly);
					for (int i = 0; i < entries.Length && outFiles.Count < maxFiles; i++)
					{
						string fp = entries[i];
						string low = fp.ToLowerInvariant();
						if (low.Contains("mccheatchecker") || low.Contains("verify_phase") || low.Contains("antigravity\\brain")) continue;
						if (seenFiles.Add(fp)) outFiles.Add(fp);
					}
				}
				catch { }

				if (depth < maxDepth)
				{
					try
					{
						string[] subs = Directory.GetDirectories(dir);
						for (int i = 0; i < subs.Length; i++)
						{
							string dnLow = Path.GetFileName(subs[i]).ToLowerInvariant();
							if (dnLow == "node_modules" || dnLow == ".git" || dnLow == ".vs" || dnLow == "obj" ||
								dnLow == "venv" || dnLow == "__pycache__" || dnLow.Contains("mccheatchecker") ||
								subs[i].ToLowerInvariant().Contains("antigravity\\brain"))
							{
								continue;
							}
							queue.Enqueue(new KeyValuePair<string, int>(subs[i], depth + 1));
						}
					}
					catch { }
				}
			}
		}

		private static void InspectFileStreams(string filePath, NtfsAdsScanResult result)
		{
			WIN32_FIND_STREAM_DATA fsd = new WIN32_FIND_STREAM_DATA();
			IntPtr hFind = INVALID_HANDLE_VALUE;
			try
			{
				hFind = FindFirstStreamW(filePath, 0, ref fsd, 0);
				if (hFind == INVALID_HANDLE_VALUE) return;

				do
				{
					string rawName = fsd.cStreamName ?? "";
					if (string.IsNullOrEmpty(rawName) || string.Equals(rawName, "::$DATA", StringComparison.OrdinalIgnoreCase))
					{
						continue;
					}

					NtfsStreamItem item = AnalyzeSingleStream(filePath, rawName, fsd.StreamSize);
					if (item != null)
					{
						result.Streams.Add(item);
					}
				}
				while (FindNextStreamW(hFind, ref fsd));
			}
			catch { }
			finally
			{
				if (hFind != INVALID_HANDLE_VALUE) FindClose(hFind);
			}
		}

		private static NtfsStreamItem AnalyzeSingleStream(string filePath, string rawStreamName, long streamSize)
		{
			string cleanStream = rawStreamName;
			if (cleanStream.EndsWith(":$DATA", StringComparison.OrdinalIgnoreCase))
			{
				cleanStream = cleanStream.Substring(0, cleanStream.Length - 6);
			}
			if (string.IsNullOrEmpty(cleanStream) || cleanStream == ":") return null;

			string fileName = Path.GetFileName(filePath);
			string pathLow = filePath.Replace('/', '\\').ToLowerInvariant();
			string streamLow = cleanStream.ToLowerInvariant();
			bool inMinecraft = pathLow.Contains("minecraft") || pathLow.Contains(@"\mods\") || pathLow.Contains(@"\versions\");

			NtfsStreamItem item = new NtfsStreamItem
			{
				ParentFilePath = filePath,
				ParentFileName = fileName,
				StreamName = cleanStream,
				StreamSizeBytes = streamSize,
				ZoneId = -1,
				HostUrl = "",
				ReferrerUrl = "",
				MatchedCheat = ""
			};

			// 1. :Zone.Identifier inspection
			if (string.Equals(streamLow, ":zone.identifier", StringComparison.OrdinalIgnoreCase))
			{
				byte[] rawZone = ReadAdsBytesWin32(filePath + rawStreamName, 16384);
				string zoneText = rawZone != null && rawZone.Length > 0 ? Encoding.UTF8.GetString(rawZone) : "";
				ParseZoneIdentifierContent(zoneText, item);

				string combined = ((item.HostUrl ?? "") + " " + (item.ReferrerUrl ?? "") + " " + fileName).ToLowerInvariant();
				string hit = MatchCheatUrlOrName(combined);

				if (!string.IsNullOrEmpty(hit))
				{
					item.IsCheatUrl = true;
					item.MatchedCheat = hit;
					item.Category = AdsStreamCategory.CheatUrlInZoneIdentifier;
					item.RuleViolation = inMinecraft ? "5.01" : "5.08";
					item.Severity = CheckSeverity.Critical;
					item.IsViolation = true;
					item.Verdict = "БАН: Чит загружен из сети (Zone.Identifier: " + hit + ")";
				}
				else
				{
					item.Category = AdsStreamCategory.NormalZoneIdentifier;
					item.RuleViolation = "ИНФО";
					item.Severity = CheckSeverity.Info;
					item.IsViolation = false;
					item.Verdict = item.ZoneId >= 3 ? "Обычная интернет-метка (Zone 3)" : "Локальная метка безопасности";
				}
				return item;
			}

			// 2. Hidden / Alternate Non-Zone Data Streams
			if (IsKnownBenignSystemStream(streamLow))
			{
				item.Category = AdsStreamCategory.NormalStream;
				item.RuleViolation = "ИНФО";
				item.Severity = CheckSeverity.Info;
				item.IsViolation = false;
				item.Verdict = "Служебный поток Windows / ОС";
				return item;
			}

			byte[] head = ReadAdsBytesWin32(filePath + rawStreamName, 4096);
			bool hasMz = head != null && head.Length >= 2 && head[0] == 0x4D && head[1] == 0x5A;
			bool hasPk = head != null && head.Length >= 2 && head[0] == 0x50 && head[1] == 0x4B;
			bool hasElf = head != null && head.Length >= 4 && head[0] == 0x7F && head[1] == 0x45 && head[2] == 0x4C && head[3] == 0x46;
			bool hasPeInner = ContainsEmbeddedPe(head);
			bool hasExecExt = HasExecutableStreamExtension(streamLow);
			string streamCheatHit = MatchCheatUrlOrName(streamLow);

			if (hasMz || hasPk || hasElf || hasPeInner || hasExecExt || !string.IsNullOrEmpty(streamCheatHit))
			{
				string reason = hasMz ? "MZ/PE бинарник" :
					(hasPk ? "PK/ZIP/JAR архив" :
					(hasPeInner ? "Встроенный PE-заголовок" :
					(!string.IsNullOrEmpty(streamCheatHit) ? "Сигнатура чита: " + streamCheatHit : "Исполняемое расширение потока")));
				item.IsExecutablePayload = true;
				item.MatchedCheat = streamCheatHit ?? reason;
				item.Category = AdsStreamCategory.HiddenExecutablePayload;
				item.RuleViolation = "5.08";
				item.Severity = CheckSeverity.Critical;
				item.IsViolation = true;
				item.Verdict = "БАН: Сокрытие исполняемых файлов/читов в Alternate Data Streams (" + reason + ")";
				return item;
			}

			if (streamSize > 65536L)
			{
				item.Category = AdsStreamCategory.AnomalousHiddenStream;
				item.RuleViolation = "5.08";
				item.Severity = inMinecraft ? CheckSeverity.Critical : CheckSeverity.Warning;
				item.IsViolation = true;
				item.Verdict = string.Format("Аномальный скрытый ADS-поток > 64 КБ ({0:F1} КБ)", streamSize / 1024.0);
				return item;
			}

			item.Category = AdsStreamCategory.NormalStream;
			item.RuleViolation = "ИНФО";
			item.Severity = CheckSeverity.Info;
			item.IsViolation = false;
			item.Verdict = "Небольшой нестандартный поток ADS";
			return item;
		}

		private static void ParseZoneIdentifierContent(string text, NtfsStreamItem item)
		{
			if (string.IsNullOrEmpty(text)) return;
			string[] lines = text.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
			for (int i = 0; i < lines.Length; i++)
			{
				string ln = lines[i].Trim();
				if (ln.StartsWith("ZoneId=", StringComparison.OrdinalIgnoreCase))
				{
					int zid;
					if (int.TryParse(ln.Substring(7).Trim(), out zid)) item.ZoneId = zid;
				}
				else if (ln.StartsWith("HostUrl=", StringComparison.OrdinalIgnoreCase))
				{
					item.HostUrl = ln.Substring(8).Trim();
				}
				else if (ln.StartsWith("ReferrerUrl=", StringComparison.OrdinalIgnoreCase))
				{
					item.ReferrerUrl = ln.Substring(12).Trim();
				}
			}
		}

		private static byte[] ReadAdsBytesWin32(string adsFullPath, int maxBytes)
		{
			try
			{
				using (SafeFileHandle h = CreateFileW(adsFullPath, GENERIC_READ, FILE_SHARE_ALL, IntPtr.Zero, OPEN_EXISTING, 0u, IntPtr.Zero))
				{
					if (h == null || h.IsInvalid) return null;
					using (FileStream fs = new FileStream(h, FileAccess.Read))
					{
						int cap = fs.CanSeek && fs.Length > 0 ? (int)Math.Min(fs.Length, (long)maxBytes) : maxBytes;
						if (cap <= 0) return new byte[0];
						byte[] buf = new byte[cap];
						int total = 0;
						while (total < cap)
						{
							int r = fs.Read(buf, total, cap - total);
							if (r <= 0) break;
							total += r;
						}
						if (total < cap) Array.Resize(ref buf, total);
						return buf;
					}
				}
			}
			catch { return null; }
		}

		private static string MatchCheatUrlOrName(string lowerText)
		{
			if (string.IsNullOrEmpty(lowerText)) return null;
			if (lowerText.Contains("mccheatchecker") || lowerText.Contains("verify_phase") || lowerText.Contains("screenshare"))
			{
				return null;
			}

			if (HighLevelLuytenHxdEngine.ContainsWordToken(lowerText, "safemod") &&
				!lowerText.Contains("safemode") && !lowerText.Contains("safeboot"))
			{
				return "safemod";
			}
			if (HighLevelLuytenHxdEngine.ContainsWordToken(lowerText, "wild") &&
				(lowerText.Contains("wildclient") || lowerText.Contains("wild-client") || lowerText.Contains("wild_client")))
			{
				return "wildclient";
			}
			if (HighLevelLuytenHxdEngine.ContainsWordToken(lowerText, "expensive") &&
				(lowerText.Contains("expensiveclient") || lowerText.Contains("expensive.cc") || lowerText.Contains("expensive.xyz")))
			{
				return "expensive";
			}

			for (int i = 0; i < CheatAdsTokens.Length; i++)
			{
				string tok = CheatAdsTokens[i];
				if (string.IsNullOrEmpty(tok)) continue;
				if (tok == "wurst" || tok == "boze" || tok == "slinky" || tok == "systemdlc")
				{
					if (HighLevelLuytenHxdEngine.ContainsWordToken(lowerText, tok)) return tok;
					if (tok == "wurst" && lowerText.Contains("wurstclient")) return "wurstclient";
				}
				else if (lowerText.Contains(tok))
				{
					return tok;
				}
			}

			if ((lowerText.Contains("anonfiles") || lowerText.Contains("yougame") || lowerText.Contains("funpay")) &&
				(lowerText.Contains("cheat") || lowerText.Contains("client") || lowerText.Contains(".jar") || lowerText.Contains(".dll")))
			{
				return "cheat-host-link";
			}

			return null;
		}

		private static bool IsKnownBenignSystemStream(string streamLow)
		{
			return streamLow == ":smartscreen" ||
				streamLow == ":wofcompresseddata" ||
				streamLow == ":encryptable" ||
				streamLow == ":oplock" ||
				streamLow == ":favicon" ||
				streamLow == ":com.dropbox.attributes" ||
				streamLow == ":{4c8cc155-6c1e-11d1-8e41-00c04fb9386d}";
		}

		private static bool HasExecutableStreamExtension(string streamLow)
		{
			return streamLow.EndsWith(".exe") || streamLow.EndsWith(".dll") || streamLow.EndsWith(".jar") ||
				streamLow.EndsWith(".bat") || streamLow.EndsWith(".ps1") || streamLow.EndsWith(".vbs") ||
				streamLow.EndsWith(".cmd") || streamLow.EndsWith(".sys") || streamLow.EndsWith(".scr");
		}

		private static bool ContainsEmbeddedPe(byte[] bytes)
		{
			if (bytes == null || bytes.Length < 64) return false;
			int limit = bytes.Length - 64;
			for (int i = 0; i < limit; i++)
			{
				if (bytes[i] == 0x4D && bytes[i + 1] == 0x5A)
				{
					int peRel = BitConverter.ToInt32(bytes, i + 60);
					if (peRel > 0 && peRel < 1024 && (i + peRel + 4) <= bytes.Length)
					{
						int peOff = i + peRel;
						if (bytes[peOff] == 0x50 && bytes[peOff + 1] == 0x45 && bytes[peOff + 2] == 0x00 && bytes[peOff + 3] == 0x00)
						{
							return true;
						}
					}
				}
			}
			return false;
		}

		#endregion
	}
}
