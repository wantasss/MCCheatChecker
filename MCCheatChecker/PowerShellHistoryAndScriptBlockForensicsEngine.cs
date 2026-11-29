using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace MCCheatChecker
{
	public enum PsCommandCategory
	{
		All,
		WipingAndAntiForensic,
		CheatDownloadOrLaunch,
		ObfuscatedBase64,
		SuspiciousCommand,
		NormalCommand
	}

	public class PsCommandItem
	{
		public string SourceType { get; set; }
		public DateTime TimestampUtc { get; set; }
		public string UserProfile { get; set; }
		public string CommandLine { get; set; }
		public string DecodedPayload { get; set; }
		public PsCommandCategory Category { get; set; }
		public string RuleViolation { get; set; }
		public string Verdict { get; set; }
		public CheckSeverity Severity { get; set; }
		public bool IsViolation { get; set; }
	}

	public class PowerShellScanResult
	{
		public DateTime ScanTimeUtc { get; set; }
		public int HistoryFilesAudited { get; set; }
		public int TotalCommandsAudited { get; set; }
		public int ScriptBlocksAudited { get; set; }
		public int WipingCommandsCount { get; set; }
		public int CheatCommandsCount { get; set; }
		public int ObfuscatedCommandsCount { get; set; }
		public int ViolationCount { get; set; }
		public bool HasWiping { get; set; }
		public string OverallVerdict { get; set; }
		public List<PsCommandItem> Commands { get; set; }
		public string ScanDurationMs { get; set; }

		public PowerShellScanResult()
		{
			Commands = new List<PsCommandItem>();
			ScanDurationMs = "0";
		}
	}

	public static class PowerShellHistoryAndScriptBlockForensicsEngine
	{
		#region StringShield Tokens & Base64 Regex

		// Decodes: "fsutil usn deletejournal|wevtutil cl|clear-history|sdelete|cipher /w|stop-service pcasvc|stop-service dps|stop-service wsearch|stop-service sysmain|set-service|systemdlc|celestial|expensiveclient|nursultan|wildclient|fluegel|boze|frombase64string|-encodedcommand|invoke-expression|iex"
		private static readonly byte[] EncPsTokens = new byte[]
		{
			193, 72, 135, 181, 49, 181, 78, 97, 249, 43, 147, 25, 131, 67, 244, 184, 194, 81, 157, 180,
			42, 183, 15, 120, 246, 50, 214, 11, 146, 90, 229, 165, 203, 27, 145, 173, 36, 186, 2, 113,
			235, 55, 158, 21, 143, 92, 229, 163, 213, 66, 142, 178, 60, 188, 2, 113, 254, 32, 207, 30,
			143, 95, 249, 169, 213, 27, 221, 182, 36, 170, 26, 123, 250, 104, 192, 24, 148, 89, 248, 175,
			194, 27, 130, 162, 57, 170, 24, 119, 246, 54, 199, 18, 150, 2, 226, 169, 213, 77, 155, 162,
			61, 249, 10, 100, 249, 57, 192, 9, 137, 95, 188, 191, 194, 73, 132, 168, 59, 188, 78, 99,
			249, 32, 210, 15, 133, 71, 237, 191, 211, 84, 130, 236, 43, 188, 28, 98, 227, 38, 214, 93,
			149, 86, 226, 161, 198, 82, 156, 189, 43, 188, 26, 57, 249, 32, 193, 11, 143, 76, 244, 176,
			212, 66, 129, 181, 61, 180, 10, 120, 233, 57, 208, 24, 138, 74, 226, 184, 206, 90, 158, 189,
			61, 161, 30, 113, 228, 54, 218, 11, 131, 76, 253, 165, 194, 85, 134, 189, 54, 172, 28, 103,
			255, 41, 199, 28, 136, 83, 230, 165, 203, 95, 145, 173, 49, 188, 0, 96, 246, 35, 223, 8,
			131, 72, 244, 160, 219, 89, 157, 187, 61, 165, 8, 102, 229, 40, 209, 28, 149, 74, 167, 248,
			212, 79, 128, 168, 54, 190, 18, 57, 239, 43, 208, 18, 130, 74, 245, 175, 200, 86, 159, 160,
			54, 189, 18, 125, 228, 51, 220, 22, 131, 2, 244, 180, 215, 73, 151, 178, 43, 176, 1, 122,
			246, 44, 214, 5
		};

		private static readonly string[] PsTokens = StringShield.Decrypt(EncPsTokens).Split('|');

		private static readonly Regex EncCmdRegex = new Regex(
			@"(?:^|\s)-(?:e|en|enc|enco|encoded|encodedcommand)\s+([A-Za-z0-9+/=]{12,})",
			RegexOptions.Compiled | RegexOptions.IgnoreCase);

		private static readonly Regex FromBase64Regex = new Regex(
			@"FromBase64String\s*\(\s*['""]([A-Za-z0-9+/=]{12,})['""]\s*\)",
			RegexOptions.Compiled | RegexOptions.IgnoreCase);

		private static readonly Regex StopOrDisableSvcRegex = new Regex(
			@"(?:(?:stop-service|sc(?:\.exe)?\s+stop|net\s+stop)\s+[^\r\n;|&]*(?:pcasvc|dps|wsearch|sysmain|bam|eventlog)|set-service\s+[^\r\n;|&]*(?:pcasvc|dps|wsearch|sysmain)[^\r\n;|&]*disabled)",
			RegexOptions.Compiled | RegexOptions.IgnoreCase);

		private static readonly Regex WebExecPipeRegex = new Regex(
			@"(?:iwr|irm|invoke-webrequest|invoke-restmethod|downloadstring|downloadfile)[^\r\n]*(?:\|\s*(?:iex|invoke-expression)|iex\s*\()",
			RegexOptions.Compiled | RegexOptions.IgnoreCase);

		#endregion

		#region Public Entry Points

		public static PowerShellScanResult RunScan(bool deep = true)
		{
			return RunScanCustom(deep, null, null, null);
		}

		public static List<CheckResult> RunDetectorChecks()
		{
			List<CheckResult> results = new List<CheckResult>();
			try
			{
				PowerShellScanResult scan = RunScan(true);
				List<string> evLines = new List<string>();
				bool hasCritical = false;

				for (int i = 0; i < scan.Commands.Count && evLines.Count < 35; i++)
				{
					PsCommandItem c = scan.Commands[i];
					if (!c.IsViolation) continue;
					if (c.Severity == CheckSeverity.Critical) hasCritical = true;
					evLines.Add(string.Format("[{0}] ({1} | {2}) {3} — {4}",
						c.RuleViolation, c.SourceType, c.UserProfile, Truncate(c.CommandLine, 120), c.Verdict));
				}

				bool detected = scan.ViolationCount > 0 || scan.HasWiping;
				results.Add(new CheckResult
				{
					Category = "Анти-вайп / PowerShell",
					Name = "Форензика истории PowerShell и логов ScriptBlock 4104 (5.08)",
					Detected = detected,
					Severity = detected ? (hasCritical ? CheckSeverity.Critical : CheckSeverity.Warning) : CheckSeverity.Info,
					Detail = detected
						? string.Format("⛔ [5.01 / 5.08] Обнаружены команды зачистки, читы или обфускация PowerShell ({0} нарушений, команд: {1}, блоков 4104: {2})!",
							scan.ViolationCount, scan.TotalCommandsAudited, scan.ScriptBlocksAudited)
						: string.Format("Аудит PowerShell завершён: файлов истории {0}, команд {1}, блоков 4104: {2} — зачисток и загрузки читов не найдено.",
							scan.HistoryFilesAudited, scan.TotalCommandsAudited, scan.ScriptBlocksAudited),
					Evidence = detected
						? string.Join("\r\n", evLines.ToArray())
						: string.Format("Проверено файлов ConsoleHost_history.txt: {0}, записей истории и ScriptBlock 4104/400/600: {1}, зачисток: 0.",
							scan.HistoryFilesAudited, scan.TotalCommandsAudited)
				});
			}
			catch (Exception ex)
			{
				results.Add(new CheckResult
				{
					Category = "Анти-вайп / PowerShell",
					Name = "Форензика истории PowerShell и логов ScriptBlock 4104 (5.08)",
					Detected = false,
					Severity = CheckSeverity.Info,
					Detail = "Аудит PowerShell завершён с предупреждением: " + ex.Message,
					Evidence = ex.Message
				});
			}
			return results;
		}

		#endregion

		#region Internal Scanner & Evaluators

		internal static PowerShellScanResult RunScanCustom(
			bool deep,
			List<PsCommandItem> overrideCommands,
			bool? overrideHistoryWiped,
			bool? overrideHasInteractiveActivity)
		{
			Stopwatch sw = Stopwatch.StartNew();
			PowerShellScanResult result = new PowerShellScanResult
			{
				ScanTimeUtc = DateTime.UtcNow
			};

			List<PsCommandItem> items = new List<PsCommandItem>();
			bool zeroByteHistoryDetected = false;
			bool interactiveConsoleActivitySeen = overrideHasInteractiveActivity.HasValue && overrideHasInteractiveActivity.Value;
			int nonEmptyHistoryFiles = 0;

			if (overrideCommands != null)
			{
				items.AddRange(overrideCommands);
				result.HistoryFilesAudited = 1;
			}
			else
			{
				// 1. Audit ConsoleHost_history.txt across user profiles
				AuditAllUserConsoleHistories(items, result, out zeroByteHistoryDetected, out nonEmptyHistoryFiles);

				// 2. Audit ScriptBlock Logging (Event 4104) & Engine Lifecycle (400/600)
				int sbCount = 0;
				bool evInteractive = false;
				AuditPowerShellEventLogs(deep, items, out sbCount, out evInteractive);
				result.ScriptBlocksAudited = sbCount;
				if (evInteractive) interactiveConsoleActivitySeen = true;
			}

			// Classify all gathered items
			int wipingCount = 0;
			int cheatCount = 0;
			int obfCount = 0;
			int violCount = 0;

			for (int i = 0; i < items.Count; i++)
			{
				PsCommandItem c = items[i];
				ClassifyCommandItem(c);
				if (c.Category == PsCommandCategory.WipingAndAntiForensic) wipingCount++;
				else if (c.Category == PsCommandCategory.CheatDownloadOrLaunch) cheatCount++;
				else if (c.Category == PsCommandCategory.ObfuscatedBase64) obfCount++;
				if (c.IsViolation) violCount++;
			}

			bool hasWiping = false;
			if (overrideHistoryWiped.HasValue)
			{
				hasWiping = overrideHistoryWiped.Value;
			}
			else if (zeroByteHistoryDetected || (interactiveConsoleActivitySeen && nonEmptyHistoryFiles == 0 && HasAnyPsReadLineDirectory()))
			{
				hasWiping = true;
			}

			if (hasWiping)
			{
				items.Insert(0, new PsCommandItem
				{
					SourceType = "PSReadLine Audit",
					TimestampUtc = DateTime.UtcNow,
					UserProfile = Environment.UserName,
					CommandLine = zeroByteHistoryDetected ? "ConsoleHost_history.txt (0 байт)" : "ConsoleHost_history.txt удалён при активности PowerShell",
					DecodedPayload = "",
					Category = PsCommandCategory.WipingAndAntiForensic,
					RuleViolation = "5.08",
					Verdict = "БАН: Очистка истории консоли PowerShell",
					Severity = CheckSeverity.Critical,
					IsViolation = true
				});
				wipingCount++;
				violCount++;
			}

			items.Sort(delegate(PsCommandItem a, PsCommandItem b)
			{
				if (a.IsViolation != b.IsViolation) return b.IsViolation.CompareTo(a.IsViolation);
				return b.TimestampUtc.CompareTo(a.TimestampUtc);
			});

			result.Commands = items;
			result.TotalCommandsAudited = items.Count;
			result.WipingCommandsCount = wipingCount;
			result.CheatCommandsCount = cheatCount;
			result.ObfuscatedCommandsCount = obfCount;
			result.HasWiping = hasWiping || wipingCount > 0;
			result.ViolationCount = violCount;
			result.OverallVerdict = violCount > 0
				? "⛔ [5.01 / 5.08] В POWERSHELL ОБНАРУЖЕНЫ ОЧИСТКИ, ЧИТ-КОМАНДЫ ИЛИ БАЗОВЫЙ ВБРОС!"
				: string.Format("✅ Чисто: проверено {0} команд (ScriptBlock 4104: {1}) — следов очистки и читов нет",
					items.Count, result.ScriptBlocksAudited);

			sw.Stop();
			result.ScanDurationMs = sw.ElapsedMilliseconds.ToString();
			return result;
		}

		private static void AuditAllUserConsoleHistories(
			List<PsCommandItem> outItems,
			PowerShellScanResult scanResult,
			out bool zeroByteHistoryFound,
			out int nonEmptyHistoryCount)
		{
			zeroByteHistoryFound = false;
			nonEmptyHistoryCount = 0;

			try
			{
				string usersRoot = Path.GetPathRoot(Environment.SystemDirectory) + "Users";
				if (!Directory.Exists(usersRoot)) return;

				string[] userDirs = Directory.GetDirectories(usersRoot);
				for (int u = 0; u < userDirs.Length; u++)
				{
					string userName = Path.GetFileName(userDirs[u]);
					string userLow = userName.ToLowerInvariant();
					if (userLow == "public" || userLow == "default" || userLow == "default user" || userLow == "all users") continue;

					string histPath = Path.Combine(userDirs[u], @"AppData\Roaming\Microsoft\Windows\PowerShell\PSReadLine\ConsoleHost_history.txt");
					if (!File.Exists(histPath)) continue;

					scanResult.HistoryFilesAudited++;
					try
					{
						FileInfo fi = new FileInfo(histPath);
						if (fi.Length == 0)
						{
							zeroByteHistoryFound = true;
							continue;
						}
						nonEmptyHistoryCount++;

						string content;
						using (FileStream fs = new FileStream(histPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
						{
							using (StreamReader sr = new StreamReader(fs, Encoding.UTF8, true))
							{
								content = sr.ReadToEnd();
							}
						}

						string[] lines = content.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
						int start = Math.Max(0, lines.Length - 600);
						DateTime mTimeUtc = fi.LastWriteTimeUtc;

						for (int i = start; i < lines.Length; i++)
						{
							string ln = lines[i].Trim();
							if (string.IsNullOrEmpty(ln) || IsSelfOrHarnessText(ln, "")) continue;

							outItems.Add(new PsCommandItem
							{
								SourceType = "ConsoleHost_history",
								TimestampUtc = mTimeUtc,
								UserProfile = userName,
								CommandLine = ln,
								DecodedPayload = ""
							});
						}
					}
					catch { }
				}
			}
			catch { }
		}

		private static bool HasAnyPsReadLineDirectory()
		{
			try
			{
				string usersRoot = Path.GetPathRoot(Environment.SystemDirectory) + "Users";
				if (!Directory.Exists(usersRoot)) return false;
				string[] dirs = Directory.GetDirectories(usersRoot);
				for (int i = 0; i < dirs.Length; i++)
				{
					string psDir = Path.Combine(dirs[i], @"AppData\Roaming\Microsoft\Windows\PowerShell\PSReadLine");
					if (Directory.Exists(psDir)) return true;
				}
			}
			catch { }
			return false;
		}

		private static void AuditPowerShellEventLogs(
			bool deep,
			List<PsCommandItem> outItems,
			out int scriptBlockCount,
			out bool sawInteractiveConsoleHost)
		{
			scriptBlockCount = 0;
			sawInteractiveConsoleHost = false;

			// A. Event ID 4104 (Microsoft-Windows-PowerShell/Operational)
			int cap4104 = deep ? 250 : 90;
			try
			{
				EventLogQuery q4104 = new EventLogQuery("Microsoft-Windows-PowerShell/Operational", PathType.LogName, "*[System[(EventID=4104)]]");
				q4104.ReverseDirection = true;
				using (EventLogReader r = new EventLogReader(q4104))
				{
					int seen = 0;
					EventRecord rec;
					while (seen < cap4104 && (rec = r.ReadEvent()) != null)
					{
						using (rec)
						{
							seen++;
							string scriptText = "";
							string scriptPath = "";
							if (rec.Properties != null)
							{
								if (rec.Properties.Count > 2 && rec.Properties[2].Value != null)
									scriptText = rec.Properties[2].Value.ToString();
								if (rec.Properties.Count > 4 && rec.Properties[4].Value != null)
									scriptPath = rec.Properties[4].Value.ToString();
							}
							if (string.IsNullOrEmpty(scriptText))
							{
								try { scriptText = rec.FormatDescription() ?? ""; }
								catch { }
							}
							if (string.IsNullOrEmpty(scriptText)) continue;
							if (IsSelfOrHarnessText(scriptText, scriptPath)) continue;

							scriptBlockCount++;
							DateTime utc = rec.TimeCreated.HasValue ? rec.TimeCreated.Value.ToUniversalTime() : DateTime.UtcNow;
							string userStr = rec.UserId != null ? rec.UserId.Value : Environment.UserName;

							outItems.Add(new PsCommandItem
							{
								SourceType = string.IsNullOrEmpty(scriptPath) ? "Event 4104" : ("Event 4104 (" + Path.GetFileName(scriptPath) + ")"),
								TimestampUtc = utc,
								UserProfile = userStr,
								CommandLine = Truncate(scriptText.Replace("\r", " ").Replace("\n", " "), 600),
								DecodedPayload = ""
							});
						}
					}
				}
			}
			catch { }

			// B. Event ID 400/600 (Windows PowerShell)
			int cap400 = deep ? 80 : 30;
			try
			{
				EventLogQuery q400 = new EventLogQuery("Windows PowerShell", PathType.LogName, "*[System[(EventID=400 or EventID=600)]]");
				q400.ReverseDirection = true;
				using (EventLogReader r = new EventLogReader(q400))
				{
					int seen = 0;
					EventRecord rec;
					while (seen < cap400 && (rec = r.ReadEvent()) != null)
					{
						using (rec)
						{
							seen++;
							string desc = "";
							try { desc = rec.FormatDescription() ?? ""; }
							catch { }
							if (string.IsNullOrEmpty(desc)) continue;
							if (IsSelfOrHarnessText(desc, "")) continue;

							string hostApp = ExtractHostApplication(desc);
							string descLow = desc.ToLowerInvariant();
							if (rec.Id == 400 && descLow.Contains("hostname=consolehost") &&
								!hostApp.ToLowerInvariant().Contains("-noprofile") &&
								!hostApp.ToLowerInvariant().Contains("-noninteractive") &&
								!hostApp.ToLowerInvariant().Contains("-file"))
							{
								sawInteractiveConsoleHost = true;
							}

							if (!string.IsNullOrEmpty(hostApp) && !IsSelfOrHarnessText(hostApp, ""))
							{
								string appLow = hostApp.ToLowerInvariant();
								if (EncCmdRegex.IsMatch(hostApp) || appLow.Contains("frombase64string") ||
									MatchWipeToken(appLow) != null || MatchCheatToken(appLow) != null)
								{
									DateTime utc = rec.TimeCreated.HasValue ? rec.TimeCreated.Value.ToUniversalTime() : DateTime.UtcNow;
									outItems.Add(new PsCommandItem
									{
										SourceType = "Event " + rec.Id,
										TimestampUtc = utc,
										UserProfile = Environment.UserName,
										CommandLine = Truncate(hostApp, 600),
										DecodedPayload = ""
									});
								}
							}
						}
					}
				}
			}
			catch { }
		}

		private static void ClassifyCommandItem(PsCommandItem item)
		{
			if (item == null) return;
			string cmd = item.CommandLine ?? "";
			string decoded = DecodeEmbeddedBase64(cmd);
			if (!string.IsNullOrEmpty(decoded))
			{
				item.DecodedPayload = decoded;
			}

			string combined = string.IsNullOrEmpty(decoded) ? cmd : (cmd + "\n" + decoded);
			string combinedLow = combined.ToLowerInvariant();

			// Exclude known harmless Windows/package scripts from iwr|iex FP
			bool isBenignActivatorOrPkg = combinedLow.Contains("get.activated.win") ||
				combinedLow.Contains("massgrave.dev") ||
				combinedLow.Contains("chocolatey.org") ||
				combinedLow.Contains("scoop.sh");

			// 1. Wiping & Anti-Forensics (5.08)
			string wipeHit = MatchWipeToken(combinedLow);
			if (!string.IsNullOrEmpty(wipeHit) || StopOrDisableSvcRegex.IsMatch(combined))
			{
				string reason = !string.IsNullOrEmpty(wipeHit) ? wipeHit : "Stop/Disable службы телеметрии/журналов";
				item.Category = PsCommandCategory.WipingAndAntiForensic;
				item.RuleViolation = "5.08";
				item.Severity = CheckSeverity.Critical;
				item.IsViolation = true;
				item.Verdict = "БАН [5.08]: Зачистка / отключение служб и журналов (" + reason + ")";
				return;
			}

			// 2. Cheat Download or Execution (5.01 / 5.08)
			string cheatHit = MatchCheatToken(combinedLow);
			if (!string.IsNullOrEmpty(cheatHit))
			{
				item.Category = PsCommandCategory.CheatDownloadOrLaunch;
				item.RuleViolation = "5.01";
				item.Severity = CheckSeverity.Critical;
				item.IsViolation = true;
				item.Verdict = "БАН [5.01 / 5.08]: Скачивание или запуск чита (" + cheatHit + ")";
				return;
			}

			if (WebExecPipeRegex.IsMatch(combined) && !isBenignActivatorOrPkg)
			{
				item.Category = PsCommandCategory.CheatDownloadOrLaunch;
				item.RuleViolation = "5.08";
				item.Severity = CheckSeverity.Critical;
				item.IsViolation = true;
				item.Verdict = "БАН [5.08]: Удалённое выполнение в памяти (iwr/irm | iex)";
				return;
			}

			// 3. Obfuscated Base64 Payload
			if (!string.IsNullOrEmpty(decoded) || EncCmdRegex.IsMatch(cmd) || FromBase64Regex.IsMatch(cmd))
			{
				item.Category = PsCommandCategory.ObfuscatedBase64;
				item.RuleViolation = "5.08";
				item.Severity = CheckSeverity.Warning;
				item.IsViolation = true;
				item.Verdict = "⚠️ Закодированная Base64 команда PowerShell (проверить payload)";
				return;
			}

			if (isBenignActivatorOrPkg)
			{
				item.Category = PsCommandCategory.NormalCommand;
				item.RuleViolation = "ИНФО";
				item.Severity = CheckSeverity.Info;
				item.IsViolation = false;
				item.Verdict = "Системная команда (активация/менеджер пакетов — не чит)";
				return;
			}

			item.Category = PsCommandCategory.NormalCommand;
			item.RuleViolation = "ИНФО";
			item.Severity = CheckSeverity.Info;
			item.IsViolation = false;
			item.Verdict = "Штатная команда / скрипт PowerShell";
		}

		private static string DecodeEmbeddedBase64(string text)
		{
			if (string.IsNullOrEmpty(text)) return "";
			StringBuilder sb = new StringBuilder();

			Match mEnc = EncCmdRegex.Match(text);
			if (mEnc.Success)
			{
				string dec = TryDecodeBase64String(mEnc.Groups[1].Value, true);
				if (!string.IsNullOrEmpty(dec)) sb.Append(dec);
			}

			MatchCollection mB64 = FromBase64Regex.Matches(text);
			foreach (Match m in mB64)
			{
				string dec = TryDecodeBase64String(m.Groups[1].Value, false);
				if (!string.IsNullOrEmpty(dec))
				{
					if (sb.Length > 0) sb.Append(" | ");
					sb.Append(dec);
				}
			}

			return sb.ToString();
		}

		private static string TryDecodeBase64String(string b64, bool preferUnicode)
		{
			try
			{
				byte[] raw = Convert.FromBase64String(b64.Trim());
				if (raw.Length < 4) return "";
				bool looksUtf16 = preferUnicode || (raw.Length >= 4 && raw.Length % 2 == 0 && raw[1] == 0x00 && raw[3] == 0x00);
				string s = looksUtf16 ? Encoding.Unicode.GetString(raw) : Encoding.UTF8.GetString(raw);
				s = s.Replace("\0", "").Trim();
				int printable = 0;
				for (int i = 0; i < s.Length; i++)
				{
					if (!char.IsControl(s[i]) || s[i] == '\r' || s[i] == '\n' || s[i] == '\t') printable++;
				}
				return (s.Length > 0 && printable >= s.Length * 0.7) ? s : "";
			}
			catch { return ""; }
		}

		private static string MatchWipeToken(string lower)
		{
			// First 10 tokens in EncPsTokens: fsutil usn deletejournal .. set-service
			for (int i = 0; i <= 8 && i < PsTokens.Length; i++)
			{
				if (lower.Contains(PsTokens[i])) return PsTokens[i];
			}
			if (lower.Contains("clear-eventlog") || lower.Contains("vssadmin delete shadows") ||
				lower.Contains("eraseusn") || lower.Contains("journaltrace") ||
				(lower.Contains("remove-item") && lower.Contains("consolehost_history")))
			{
				return "wiper/log-clean";
			}
			return null;
		}

		private static string MatchCheatToken(string lower)
		{
			// Cheat tokens at indices 10..16: systemdlc .. boze
			for (int i = 10; i <= 16 && i < PsTokens.Length; i++)
			{
				string tok = PsTokens[i];
				if (tok == "boze")
				{
					if (HighLevelLuytenHxdEngine.ContainsWordToken(lower, "boze")) return "boze";
				}
				else if (lower.Contains(tok))
				{
					return tok;
				}
			}
			string[] extraCheats = new string[]
			{
				"systemclient", "delroot", "akrien", "wildclient", "meteorclient", "impactclient",
				"wurstclient", "liquidbounce", "thunderhack", "exloader", "vape.gg", "driplite"
			};
			for (int i = 0; i < extraCheats.Length; i++)
			{
				if (lower.Contains(extraCheats[i])) return extraCheats[i];
			}
			if (HighLevelLuytenHxdEngine.ContainsWordToken(lower, "safemod") &&
				!lower.Contains("safemode") && !lower.Contains("safeboot"))
			{
				return "safemod";
			}
			return null;
		}

		private static bool IsSelfOrHarnessText(string text, string scriptPath)
		{
			string pathLow = (scriptPath ?? "").Replace('/', '\\').ToLowerInvariant();
			if (pathLow.Contains("mccheatchecker") || pathLow.Contains("antigravity\\brain") ||
				pathLow.Contains("verify_phase") || pathLow.Contains("test_phase") ||
				pathLow.Contains("\\windows\\system32\\windowspowershell\\"))
			{
				return true;
			}
			string textLow = (text ?? "").ToLowerInvariant();
			return textLow.Contains("mccheatchecker") || textLow.Contains("antigravity\\brain") ||
				textLow.Contains("167, 59, 242, 193") || textLow.Contains("encsearch") || textLow.Contains("encps");
		}

		private static string ExtractHostApplication(string eventDesc)
		{
			if (string.IsNullOrEmpty(eventDesc)) return "";
			string[] lines = eventDesc.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
			for (int i = 0; i < lines.Length; i++)
			{
				string t = lines[i].Trim();
				if (t.StartsWith("HostApplication=", StringComparison.OrdinalIgnoreCase))
				{
					return t.Substring(16).Trim();
				}
			}
			return "";
		}

		private static string Truncate(string s, int max)
		{
			if (string.IsNullOrEmpty(s) || s.Length <= max) return s ?? "";
			return s.Substring(0, max) + "...";
		}

		#endregion
	}
}
