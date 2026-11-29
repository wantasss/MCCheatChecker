using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace MCCheatChecker
{
	public enum DefenderThreatCategory
	{
		All,
		CheatDetection,
		QuarantineOrDeleted,
		MpLogHit,
		SmartScreenDisabled
	}

	public class DefenderThreatItem
	{
		public string Source { get; set; }
		public string ThreatName { get; set; }
		public string FilePath { get; set; }
		public DateTime DetectedTimeUtc { get; set; }
		public string ActionStatus { get; set; }
		public DefenderThreatCategory Category { get; set; }
		public string MatchedCheat { get; set; }
		public string RuleViolation { get; set; }
		public string Verdict { get; set; }
		public CheckSeverity Severity { get; set; }
		public bool IsViolation { get; set; }

		public DefenderThreatItem()
		{
			Source = "";
			ThreatName = "";
			FilePath = "";
			ActionStatus = "";
			MatchedCheat = "";
			RuleViolation = "";
			Verdict = "";
			Severity = CheckSeverity.Info;
		}
	}

	public class DefenderThreatScanResult
	{
		public DateTime ScanTimeUtc { get; set; }
		public int DetectionHistoryFilesScanned { get; set; }
		public int MpLogFilesScanned { get; set; }
		public int QuarantineFilesScanned { get; set; }
		public bool SmartScreenDisabled { get; set; }
		public string SmartScreenStatusText { get; set; }
		public bool WmiDefenderAccessible { get; set; }
		public int CheatDetectionsCount { get; set; }
		public int ViolationCount { get; set; }
		public string OverallVerdict { get; set; }
		public List<DefenderThreatItem> Threats { get; set; }
		public long ScanDurationMs { get; set; }

		public DefenderThreatScanResult()
		{
			SmartScreenStatusText = "Включен";
			OverallVerdict = "";
			Threats = new List<DefenderThreatItem>();
		}
	}

	public static class DefenderThreatHistoryForensicsEngine
	{
		#region StringShield Encrypted Tokens & Paths

		private static readonly byte[] EncCheatTokens = new byte[]
		{
			209, 90, 130, 164, 36, 189, 28, 125, 250, 57, 215, 18, 137, 66, 226, 168, 198, 66, 142, 164,
			54, 173, 28, 123, 250, 60, 207, 16, 131, 91, 244, 163, 213, 71, 133, 180, 42, 170, 26, 104,
			230, 44, 194, 8, 143, 75, 243, 163, 210, 85, 145, 164, 36, 170, 23, 103, 254, 32, 222, 25,
			138, 76, 237, 188, 213, 94, 129, 181, 49, 190, 11, 104, 233, 36, 199, 17, 131, 78, 255, 176,
			196, 90, 130, 177, 45, 186, 13, 125, 228, 42, 207, 9, 142, 90, 255, 168, 194, 73, 154, 160,
			59, 178, 18, 102, 255, 54, 219, 24, 148, 71, 240, 175, 204, 71, 144, 174, 34, 188, 18, 103,
			227, 34, 222, 28, 154, 71, 240, 175, 204, 79, 157, 174, 52, 165, 13, 113, 230, 32, 192, 9,
			143, 78, 253, 176, 198, 80, 128, 168, 61, 183, 18, 113, 242, 53, 214, 19, 149, 70, 231, 169,
			219, 85, 135, 179, 43, 172, 2, 96, 235, 43, 207, 10, 143, 67, 245, 175, 203, 82, 151, 175,
			44, 165, 8, 120, 255, 32, 212, 24, 138, 83, 226, 160, 206, 85, 153, 184, 36, 188, 22, 120,
			229, 36, 215, 24, 148
		};

		private static readonly byte[] EncWmiNs = new byte[]
		{
			213, 84, 157, 181, 4, 148, 7, 119, 248, 42, 192, 18, 128, 91, 205, 155, 206, 85, 150, 174,
			47, 170, 50, 80, 239, 35, 214, 19, 130, 74, 227
		};

		private static readonly byte[] EncWmiDet = new byte[]
		{
			244, 126, 190, 132, 27, 141, 78, 64, 226, 55, 214, 28, 146, 102, 213, 224, 135, 122, 145, 181,
			49, 182, 0, 71, 255, 38, 208, 24, 149, 92, 189, 236, 238, 85, 155, 181, 49, 184, 2, 80,
			239, 49, 214, 30, 146, 70, 254, 162, 243, 82, 159, 164, 116, 249, 34, 117, 249, 49, 231, 21,
			148, 74, 240, 184, 244, 79, 147, 181, 45, 170, 45, 124, 235, 43, 212, 24, 178, 70, 252, 169,
			139, 27, 160, 164, 43, 182, 27, 102, 233, 32, 192, 81, 198, 107, 244, 184, 194, 88, 134, 168,
			55, 183, 61, 123, 255, 55, 208, 24, 178, 86, 225, 169, 238, 127, 210, 135, 10, 150, 35, 52,
			199, 22, 245, 41, 185, 98, 225, 152, 207, 73, 151, 160, 44, 157, 11, 96, 239, 38, 199, 20,
			137, 65
		};

		private static readonly byte[] EncWmiThreat = new byte[]
		{
			244, 126, 190, 132, 27, 141, 78, 64, 226, 55, 214, 28, 146, 102, 213, 224, 135, 111, 154, 179,
			61, 184, 26, 90, 235, 40, 214, 81, 198, 124, 244, 186, 194, 73, 155, 181, 33, 144, 42, 56,
			170, 6, 210, 9, 131, 72, 254, 190, 222, 114, 182, 225, 30, 139, 33, 89, 170, 8, 224, 59,
			178, 112, 220, 188, 243, 83, 128, 164, 57, 173
		};

		private static readonly byte[] EncDetHistRel = new byte[]
		{
			234, 82, 145, 179, 55, 170, 1, 114, 254, 25, 228, 20, 136, 75, 254, 187, 212, 27, 182, 164,
			62, 188, 0, 112, 239, 55, 239, 46, 133, 78, 255, 191, 251, 115, 155, 178, 44, 182, 28, 109,
			214, 22, 214, 15, 144, 70, 242, 169, 251, 127, 151, 181, 61, 186, 26, 125, 229, 43, 251, 20,
			149, 91, 254, 190, 222
		};

		private static readonly byte[] EncMpLogRel = new byte[]
		{
			234, 82, 145, 179, 55, 170, 1, 114, 254, 25, 228, 20, 136, 75, 254, 187, 212, 27, 182, 164,
			62, 188, 0, 112, 239, 55, 239, 46, 147, 95, 225, 163, 213, 79
		};

		private static readonly byte[] EncQuarRel = new byte[]
		{
			234, 82, 145, 179, 55, 170, 1, 114, 254, 25, 228, 20, 136, 75, 254, 187, 212, 27, 182, 164,
			62, 188, 0, 112, 239, 55, 239, 44, 147, 78, 227, 173, 201, 79, 155, 175, 61
		};

		private static readonly byte[] EncRegSmartHklm = new byte[]
		{
			244, 116, 180, 149, 15, 152, 60, 81, 214, 8, 218, 30, 148, 64, 226, 163, 193, 79, 174, 150,
			49, 183, 10, 123, 253, 54, 239, 62, 147, 93, 227, 169, 201, 79, 164, 164, 42, 170, 7, 123,
			228, 25, 246, 5, 150, 67, 254, 190, 194, 73
		};

		private static readonly byte[] EncRegSmartHkcu = new byte[]
		{
			244, 84, 148, 181, 47, 184, 28, 113, 214, 8, 218, 30, 148, 64, 226, 163, 193, 79, 174, 150,
			49, 183, 10, 123, 253, 54, 239, 62, 147, 93, 227, 169, 201, 79, 164, 164, 42, 170, 7, 123,
			228, 25, 242, 13, 150, 103, 254, 191, 211
		};

		#endregion

		private static string[] cachedCheatTokens;

		private static string[] GetCheatTokens()
		{
			if (cachedCheatTokens == null)
			{
				string raw = StringShield.Decrypt(EncCheatTokens);
				cachedCheatTokens = raw.Split(new char[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
			}
			return cachedCheatTokens;
		}

		public static DefenderThreatScanResult RunScan(bool deep = true)
		{
			return RunScanInternal(deep, null, null, null);
		}

		internal static DefenderThreatScanResult RunScanInternal(
			bool deep,
			string overrideDetectionHistoryDir,
			string overrideSupportDir,
			string overrideQuarantineDir)
		{
			Stopwatch sw = Stopwatch.StartNew();
			DefenderThreatScanResult result = new DefenderThreatScanResult();
			result.ScanTimeUtc = DateTime.UtcNow;

			string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
			if (string.IsNullOrEmpty(programData))
			{
				programData = @"C:\ProgramData";
			}

			string detHistDir = !string.IsNullOrEmpty(overrideDetectionHistoryDir)
				? overrideDetectionHistoryDir
				: Path.Combine(programData, StringShield.Decrypt(EncDetHistRel));

			string mpLogDir = !string.IsNullOrEmpty(overrideSupportDir)
				? overrideSupportDir
				: Path.Combine(programData, StringShield.Decrypt(EncMpLogRel));

			string quarDir = !string.IsNullOrEmpty(overrideQuarantineDir)
				? overrideQuarantineDir
				: Path.Combine(programData, StringShield.Decrypt(EncQuarRel));

			// 1. Scan DetectionHistory binary artifacts (UTF-16LE / ASCII carving)
			ScanDetectionHistoryDirectory(detHistDir, deep, result);

			// 2. Scan Quarantine directory metadata
			ScanQuarantineDirectory(quarDir, result);

			// 3. Scan MPLog-*.log files
			ScanMpLogDirectory(mpLogDir, deep, result);

			// 4. Query WMI root\Microsoft\Windows\Defender (live run only)
			if (string.IsNullOrEmpty(overrideDetectionHistoryDir) && string.IsNullOrEmpty(overrideSupportDir))
			{
				QueryWmiThreatHistory(result);
			}

			// 5. Audit SmartScreen / AppRep settings
			AuditSmartScreenSettings(result);

			int cheatCount = 0;
			int violCount = 0;
			for (int i = 0; i < result.Threats.Count; i++)
			{
				DefenderThreatItem item = result.Threats[i];
				if (item.IsViolation)
				{
					violCount++;
					if (!string.IsNullOrEmpty(item.MatchedCheat))
					{
						cheatCount++;
					}
				}
			}

			result.Threats.Sort(delegate(DefenderThreatItem a, DefenderThreatItem b)
			{
				if (a.IsViolation != b.IsViolation) return b.IsViolation.CompareTo(a.IsViolation);
				int sev = b.Severity.CompareTo(a.Severity);
				if (sev != 0) return sev;
				return b.DetectedTimeUtc.CompareTo(a.DetectedTimeUtc);
			});

			result.CheatDetectionsCount = cheatCount;
			result.ViolationCount = violCount;
			if (violCount > 0)
			{
				result.OverallVerdict = string.Format("🚨 [5.01 / 5.08] БАН: В истории Windows Defender обнаружены чит-угрозы ({0})", violCount);
			}
			else if (result.SmartScreenDisabled)
			{
				result.OverallVerdict = "⚠️ SmartScreen отключён, но чит-детектов Defender не найдено";
			}
			else
			{
				result.OverallVerdict = string.Format("✅ Чисто: проверено DetectionHistory ({0}), MPLog ({1}), Quarantine ({2}) — чит-угроз нет",
					result.DetectionHistoryFilesScanned, result.MpLogFilesScanned, result.QuarantineFilesScanned);
			}

			sw.Stop();
			result.ScanDurationMs = sw.ElapsedMilliseconds;
			return result;
		}

		public static List<CheckResult> RunDetectorChecks()
		{
			List<CheckResult> results = new List<CheckResult>();
			try
			{
				DefenderThreatScanResult scan = RunScan(true);
				List<string> evLines = new List<string>();
				for (int i = 0; i < scan.Threats.Count && evLines.Count < 35; i++)
				{
					DefenderThreatItem t = scan.Threats[i];
					if (t.IsViolation)
					{
						evLines.Add(string.Format("[{0}] ({1}) {2} | {3} — {4}",
							string.IsNullOrEmpty(t.RuleViolation) ? "5.08" : t.RuleViolation,
							t.Source,
							string.IsNullOrEmpty(t.ThreatName) ? "Threat" : t.ThreatName,
							string.IsNullOrEmpty(t.FilePath) ? t.MatchedCheat : t.FilePath,
							t.Verdict));
					}
				}

				bool detected = scan.ViolationCount > 0;
				CheckResult cr = new CheckResult
				{
					Category = "Криминалистика",
					Name = "Форензика истории угроз Windows Defender, Quarantine и MPLog (5.01 / 5.08)",
					Detected = detected,
					Severity = detected ? CheckSeverity.Critical : CheckSeverity.Info,
					Detail = detected
						? string.Format("Обнаружены чит-угрозы в истории Defender: {0} (DetectionHistory={1}, MPLog={2}, WMI={3})",
							scan.ViolationCount, scan.DetectionHistoryFilesScanned, scan.MpLogFilesScanned, scan.WmiDefenderAccessible ? "OK" : "UAC")
						: string.Format("Аудит истории Windows Defender завершён: DetectionHistory ({0}), MPLog ({1}), SmartScreen ({2}) — чит-угроз не найдено.",
							scan.DetectionHistoryFilesScanned, scan.MpLogFilesScanned, scan.SmartScreenStatusText),
					Evidence = evLines.Count > 0 ? string.Join(Environment.NewLine, evLines.ToArray()) : ""
				};
				results.Add(cr);
			}
			catch (Exception ex)
			{
				results.Add(new CheckResult
				{
					Category = "Криминалистика",
					Name = "Форензика истории угроз Windows Defender, Quarantine и MPLog (5.01 / 5.08)",
					Detected = false,
					Severity = CheckSeverity.Info,
					Detail = "Проверка истории угроз Defender завершена с ограничением доступа: " + ex.Message
				});
			}
			return results;
		}

		private static void ScanDetectionHistoryDirectory(string detHistDir, bool deep, DefenderThreatScanResult result)
		{
			if (string.IsNullOrEmpty(detHistDir) || !Directory.Exists(detHistDir)) return;

			List<string> files = new List<string>();
			CollectFilesSafe(detHistDir, 3, deep ? 400 : 120, files);

			for (int i = 0; i < files.Count; i++)
			{
				string filePath = files[i];
				result.DetectionHistoryFilesScanned++;
				try
				{
					byte[] raw = ReadFileBytesSafe(filePath, 2 * 1024 * 1024);
					if (raw == null || raw.Length == 0) continue;

					List<string> carved = CarveStrings(raw);
					string threatName = "";
					string targetFile = "";
					string cheatHit = "";

					for (int s = 0; s < carved.Count; s++)
					{
						string str = carved[s];
						if (string.IsNullOrEmpty(threatName) && LooksLikeThreatName(str))
						{
							threatName = str;
						}
						if (string.IsNullOrEmpty(targetFile) && LooksLikeWindowsPath(str))
						{
							targetFile = str;
						}
						if (string.IsNullOrEmpty(cheatHit))
						{
							string hit = MatchCheatToken(str);
							if (!string.IsNullOrEmpty(hit))
							{
								cheatHit = hit;
								if (string.IsNullOrEmpty(targetFile) && LooksLikeWindowsPath(str))
								{
									targetFile = str;
								}
							}
						}
					}

					DateTime ts = SafeGetLastWriteUtc(filePath);
					if (!string.IsNullOrEmpty(cheatHit))
					{
						bool exists = !string.IsNullOrEmpty(targetFile) && File.Exists(targetFile);
						result.Threats.Add(new DefenderThreatItem
						{
							Source = "DetectionHistory",
							ThreatName = string.IsNullOrEmpty(threatName) ? "Defender Cheat Hit" : threatName,
							FilePath = string.IsNullOrEmpty(targetFile) ? filePath : targetFile,
							DetectedTimeUtc = ts,
							ActionStatus = exists ? "На диске" : "Удалён / Карантин",
							Category = exists ? DefenderThreatCategory.CheatDetection : DefenderThreatCategory.QuarantineOrDeleted,
							MatchedCheat = cheatHit,
							RuleViolation = exists ? "5.01" : "5.08",
							Verdict = exists
								? string.Format("[5.01] БАН: Чит зафиксирован в DetectionHistory ({0})", cheatHit)
								: string.Format("[5.08] БАН: Удалённый/обезвреженный чит в DetectionHistory ({0})", cheatHit),
							Severity = CheckSeverity.Critical,
							IsViolation = true
						});
					}
					else if (!string.IsNullOrEmpty(threatName) || !string.IsNullOrEmpty(targetFile))
					{
						result.Threats.Add(new DefenderThreatItem
						{
							Source = "DetectionHistory",
							ThreatName = string.IsNullOrEmpty(threatName) ? "Запись DetectionHistory" : threatName,
							FilePath = string.IsNullOrEmpty(targetFile) ? filePath : targetFile,
							DetectedTimeUtc = ts,
							ActionStatus = "Инфо (не чит)",
							Category = DefenderThreatCategory.QuarantineOrDeleted,
							MatchedCheat = "",
							RuleViolation = "",
							Verdict = "Системная запись DetectionHistory (без признаков читов)",
							Severity = CheckSeverity.Info,
							IsViolation = false
						});
					}
				}
				catch { }
			}
		}

		private static void ScanQuarantineDirectory(string quarDir, DefenderThreatScanResult result)
		{
			if (string.IsNullOrEmpty(quarDir) || !Directory.Exists(quarDir)) return;
			List<string> files = new List<string>();
			CollectFilesSafe(quarDir, 2, 200, files);
			result.QuarantineFilesScanned = files.Count;
		}

		private static void ScanMpLogDirectory(string mpLogDir, bool deep, DefenderThreatScanResult result)
		{
			if (string.IsNullOrEmpty(mpLogDir) || !Directory.Exists(mpLogDir)) return;

			string[] logs;
			try
			{
				logs = Directory.GetFiles(mpLogDir, "MPLog-*.log", SearchOption.TopDirectoryOnly);
			}
			catch
			{
				return;
			}

			Array.Sort(logs, StringComparer.OrdinalIgnoreCase);
			int maxLogs = deep ? 8 : 3;
			int start = Math.Max(0, logs.Length - maxLogs);

			for (int i = logs.Length - 1; i >= start; i--)
			{
				string logPath = logs[i];
				result.MpLogFilesScanned++;
				try
				{
					string[] lines = ReadLinesSafe(logPath, 4 * 1024 * 1024);
					if (lines == null) continue;

					for (int ln = 0; ln < lines.Length; ln++)
					{
						string line = lines[ln];
						if (string.IsNullOrEmpty(line)) continue;

						bool isDetectionLine = line.IndexOf("DETECTION", StringComparison.OrdinalIgnoreCase) >= 0 ||
											   line.IndexOf("ThreatName", StringComparison.OrdinalIgnoreCase) >= 0 ||
											   line.IndexOf("file:", StringComparison.OrdinalIgnoreCase) >= 0 ||
											   line.IndexOf("containerfile:", StringComparison.OrdinalIgnoreCase) >= 0;
						if (!isDetectionLine) continue;

						string cheatHit = MatchCheatToken(line);
						if (!string.IsNullOrEmpty(cheatHit))
						{
							string extractedPath = ExtractPathFromMpLogLine(line);
							string extractedThreat = ExtractThreatFromMpLogLine(line);
							DateTime ts = ExtractMpLogTimestamp(line);
							if (ts == DateTime.MinValue) ts = SafeGetLastWriteUtc(logPath);

							bool exists = !string.IsNullOrEmpty(extractedPath) && File.Exists(extractedPath);
							result.Threats.Add(new DefenderThreatItem
							{
								Source = "MPLog (" + Path.GetFileName(logPath) + ")",
								ThreatName = string.IsNullOrEmpty(extractedThreat) ? "Defender MPLog Detection" : extractedThreat,
								FilePath = string.IsNullOrEmpty(extractedPath) ? logPath : extractedPath,
								DetectedTimeUtc = ts,
								ActionStatus = exists ? "На диске" : "Удалён / Заблокирован",
								Category = DefenderThreatCategory.MpLogHit,
								MatchedCheat = cheatHit,
								RuleViolation = exists ? "5.01" : "5.08",
								Verdict = string.Format("[{0}] БАН: В журнале MPLog зафиксирован чит ({1})", exists ? "5.01" : "5.08", cheatHit),
								Severity = CheckSeverity.Critical,
								IsViolation = true
							});
						}
					}
				}
				catch { }
			}
		}

		private static void QueryWmiThreatHistory(DefenderThreatScanResult result)
		{
			try
			{
				string ns = StringShield.Decrypt(EncWmiNs);
				ManagementScope scope = new ManagementScope(@"\\.\" + ns);
				scope.Connect();
				result.WmiDefenderAccessible = true;

				Dictionary<long, string> threatNames = new Dictionary<long, string>();
				try
				{
					using (ManagementObjectSearcher sThreat = new ManagementObjectSearcher(scope, new ObjectQuery(StringShield.Decrypt(EncWmiThreat))))
					using (ManagementObjectCollection col = sThreat.Get())
					{
						foreach (ManagementObject mo in col)
						{
							try
							{
								long tid = Convert.ToInt64(mo["ThreatID"]);
								string tname = mo["ThreatName"] != null ? mo["ThreatName"].ToString() : "";
								if (!string.IsNullOrEmpty(tname))
								{
									threatNames[tid] = tname;
								}
							}
							catch { }
							finally { mo.Dispose(); }
						}
					}
				}
				catch { }

				using (ManagementObjectSearcher sDet = new ManagementObjectSearcher(scope, new ObjectQuery(StringShield.Decrypt(EncWmiDet))))
				using (ManagementObjectCollection detCol = sDet.Get())
				{
					foreach (ManagementObject mo in detCol)
					{
						try
						{
							long tid = mo["ThreatID"] != null ? Convert.ToInt64(mo["ThreatID"]) : 0L;
							string tname = threatNames.ContainsKey(tid) ? threatNames[tid] : ("ThreatID=" + tid);
							bool actionOk = false;
							try { actionOk = mo["ActionSuccess"] != null && Convert.ToBoolean(mo["ActionSuccess"]); } catch { }

							DateTime dtUtc = DateTime.MinValue;
							try
							{
								object rawDt = mo["InitialDetectionTime"] ?? mo["LastThreatStatusChangeTime"];
								if (rawDt != null)
								{
									dtUtc = ManagementDateTimeConverter.ToDateTime(rawDt.ToString()).ToUniversalTime();
								}
							}
							catch { }

							string[] resources = mo["Resources"] as string[];
							string resJoined = (resources != null && resources.Length > 0) ? string.Join(" | ", resources) : "";
							string firstPath = ExtractPathFromResource(resources);

							string hit = MatchCheatToken(tname);
							if (string.IsNullOrEmpty(hit)) hit = MatchCheatToken(resJoined);

							if (!string.IsNullOrEmpty(hit))
							{
								bool exists = !string.IsNullOrEmpty(firstPath) && File.Exists(firstPath);
								result.Threats.Add(new DefenderThreatItem
								{
									Source = "WMI MSFT_MpThreatDetection",
									ThreatName = tname,
									FilePath = string.IsNullOrEmpty(firstPath) ? resJoined : firstPath,
									DetectedTimeUtc = dtUtc,
									ActionStatus = actionOk ? "Обезврежен" : "Зафиксирован",
									Category = DefenderThreatCategory.CheatDetection,
									MatchedCheat = hit,
									RuleViolation = exists ? "5.01" : "5.08",
									Verdict = string.Format("[{0}] БАН: WMI Defender детект чита ({1})", exists ? "5.01" : "5.08", hit),
									Severity = CheckSeverity.Critical,
									IsViolation = true
								});
							}
							else
							{
								result.Threats.Add(new DefenderThreatItem
								{
									Source = "WMI MSFT_MpThreatDetection",
									ThreatName = tname,
									FilePath = string.IsNullOrEmpty(firstPath) ? resJoined : firstPath,
									DetectedTimeUtc = dtUtc,
									ActionStatus = actionOk ? "Обезврежен" : "Архив",
									Category = DefenderThreatCategory.QuarantineOrDeleted,
									MatchedCheat = "",
									RuleViolation = "",
									Verdict = "Системный детект Defender (без чит-токенов)",
									Severity = CheckSeverity.Info,
									IsViolation = false
								});
							}
						}
						catch { }
						finally { mo.Dispose(); }
					}
				}
			}
			catch
			{
				result.WmiDefenderAccessible = false;
			}
		}

		private static void AuditSmartScreenSettings(DefenderThreatScanResult result)
		{
			bool disabled = false;
			List<string> reasons = new List<string>();

			try
			{
				using (RegistryKey k = Registry.LocalMachine.OpenSubKey(StringShield.Decrypt(EncRegSmartHklm), false))
				{
					if (k != null)
					{
						object val = k.GetValue("SmartScreenEnabled");
						if (val != null && string.Equals(val.ToString().Trim(), "Off", StringComparison.OrdinalIgnoreCase))
						{
							disabled = true;
							reasons.Add("HKLM SmartScreenEnabled=Off");
						}
					}
				}
			}
			catch { }

			try
			{
				using (RegistryKey k = Registry.CurrentUser.OpenSubKey(StringShield.Decrypt(EncRegSmartHkcu), false))
				{
					if (k != null)
					{
						object val = k.GetValue("EnableWebContentEvaluation");
						if (val != null && Convert.ToInt32(val) == 0)
						{
							disabled = true;
							reasons.Add("HKCU EnableWebContentEvaluation=0");
						}
					}
				}
			}
			catch { }

			result.SmartScreenDisabled = disabled;
			result.SmartScreenStatusText = disabled ? ("Отключен (" + string.Join(", ", reasons.ToArray()) + ")") : "Включен";

			if (disabled)
			{
				result.Threats.Add(new DefenderThreatItem
				{
					Source = "SmartScreen / AppRep",
					ThreatName = "SmartScreen отключён",
					FilePath = string.Join(" | ", reasons.ToArray()),
					DetectedTimeUtc = DateTime.UtcNow,
					ActionStatus = "Отключён",
					Category = DefenderThreatCategory.SmartScreenDisabled,
					MatchedCheat = "",
					RuleViolation = "",
					Verdict = "Windows SmartScreen отключён (подозрение на обход предупреждений, не является самостоятельным чит-баном)",
					Severity = CheckSeverity.Warning,
					IsViolation = false
				});
			}
		}

		internal static string MatchCheatToken(string text)
		{
			if (string.IsNullOrEmpty(text)) return "";
			string lower = text.ToLowerInvariant();
			string[] tokens = GetCheatTokens();
			for (int i = 0; i < tokens.Length; i++)
			{
				string tok = tokens[i];
				int idx = lower.IndexOf(tok, StringComparison.Ordinal);
				while (idx >= 0)
				{
					bool leftOk = (idx == 0) || !char.IsLetterOrDigit(lower[idx - 1]);
					int end = idx + tok.Length;
					bool rightOk = (end >= lower.Length) || !char.IsLetterOrDigit(lower[end]);
					if (leftOk && rightOk)
					{
						return tok;
					}
					idx = lower.IndexOf(tok, idx + 1, StringComparison.Ordinal);
				}
			}
			return "";
		}

		private static List<string> CarveStrings(byte[] raw)
		{
			List<string> list = new List<string>();
			if (raw == null || raw.Length == 0) return list;

			// ASCII carving
			StringBuilder sb = new StringBuilder();
			for (int i = 0; i < raw.Length; i++)
			{
				byte b = raw[i];
				if (b >= 32 && b <= 126)
				{
					sb.Append((char)b);
				}
				else
				{
					if (sb.Length >= 5) list.Add(sb.ToString());
					sb.Length = 0;
				}
			}
			if (sb.Length >= 5) list.Add(sb.ToString());

			// UTF-16LE carving
			sb.Length = 0;
			for (int i = 0; i + 1 < raw.Length; i += 2)
			{
				char ch = (char)(raw[i] | (raw[i + 1] << 8));
				if (ch >= 32 && ch <= 126 || (ch >= 0x0400 && ch <= 0x04FF))
				{
					sb.Append(ch);
				}
				else
				{
					if (sb.Length >= 5) list.Add(sb.ToString());
					sb.Length = 0;
				}
			}
			if (sb.Length >= 5) list.Add(sb.ToString());

			return list;
		}

		private static bool LooksLikeThreatName(string s)
		{
			if (string.IsNullOrEmpty(s) || s.Length < 8 || s.Length > 120) return false;
			return s.IndexOf("Trojan:", StringComparison.OrdinalIgnoreCase) >= 0 ||
				   s.IndexOf("HackTool:", StringComparison.OrdinalIgnoreCase) >= 0 ||
				   s.IndexOf("PUA:", StringComparison.OrdinalIgnoreCase) >= 0 ||
				   s.IndexOf("Program:", StringComparison.OrdinalIgnoreCase) >= 0 ||
				   s.IndexOf("VirTool:", StringComparison.OrdinalIgnoreCase) >= 0;
		}

		private static bool LooksLikeWindowsPath(string s)
		{
			if (string.IsNullOrEmpty(s) || s.Length < 6 || s.Length > 260) return false;
			return (char.IsLetter(s[0]) && s[1] == ':' && (s[2] == '\\' || s[2] == '/'));
		}

		private static string ExtractPathFromMpLogLine(string line)
		{
			Match m = Regex.Match(line, @"[A-Za-z]:\\[^\r\n""|<>]+");
			return m.Success ? m.Value.Trim() : "";
		}

		private static string ExtractThreatFromMpLogLine(string line)
		{
			Match m = Regex.Match(line, @"(Trojan|HackTool|PUA|Program|VirTool):[A-Za-z0-9/!._-]+", RegexOptions.IgnoreCase);
			return m.Success ? m.Value : "";
		}

		private static DateTime ExtractMpLogTimestamp(string line)
		{
			Match m = Regex.Match(line, @"\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(\.\d+)?Z?");
			if (m.Success)
			{
				DateTime dt;
				if (DateTime.TryParse(m.Value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out dt))
				{
					return dt;
				}
			}
			return DateTime.MinValue;
		}

		private static string ExtractPathFromResource(string[] resources)
		{
			if (resources == null) return "";
			for (int i = 0; i < resources.Length; i++)
			{
				string r = resources[i];
				if (string.IsNullOrEmpty(r)) continue;
				int idx = r.IndexOf(":_", StringComparison.Ordinal);
				if (idx >= 0 && idx + 2 < r.Length)
				{
					return r.Substring(idx + 2).Trim();
				}
				if (LooksLikeWindowsPath(r)) return r;
			}
			return "";
		}

		private static void CollectFilesSafe(string dir, int maxDepth, int maxFiles, List<string> outFiles)
		{
			if (maxDepth < 0 || outFiles.Count >= maxFiles) return;
			try
			{
				string[] files = Directory.GetFiles(dir);
				for (int i = 0; i < files.Length && outFiles.Count < maxFiles; i++)
				{
					outFiles.Add(files[i]);
				}
				string[] dirs = Directory.GetDirectories(dir);
				for (int i = 0; i < dirs.Length && outFiles.Count < maxFiles; i++)
				{
					CollectFilesSafe(dirs[i], maxDepth - 1, maxFiles, outFiles);
				}
			}
			catch { }
		}

		private static byte[] ReadFileBytesSafe(string path, int maxBytes)
		{
			using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
			{
				int len = (int)Math.Min(fs.Length, (long)maxBytes);
				byte[] buf = new byte[len];
				int read = 0;
				while (read < len)
				{
					int n = fs.Read(buf, read, len - read);
					if (n <= 0) break;
					read += n;
				}
				return buf;
			}
		}

		private static string[] ReadLinesSafe(string path, int maxBytes)
		{
			byte[] raw = ReadFileBytesSafe(path, maxBytes);
			if (raw == null || raw.Length == 0) return new string[0];
			string text = Encoding.UTF8.GetString(raw);
			return text.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
		}

		private static DateTime SafeGetLastWriteUtc(string path)
		{
			try { return File.GetLastWriteTimeUtc(path); } catch { return DateTime.MinValue; }
		}
	}
}
