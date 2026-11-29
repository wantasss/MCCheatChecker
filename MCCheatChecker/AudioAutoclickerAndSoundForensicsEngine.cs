using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Management;
using System.Text;
using Microsoft.Win32;

namespace MCCheatChecker
{
	public enum AudioForensicCategory
	{
		All,
		SoundClickerProcess,
		MicCaptureSession,
		VirtualAudioCable,
		ResourcepackPayload,
		InjectedAudioDll
	}

	public class AudioAnomalyItem
	{
		public AudioForensicCategory Category { get; set; }
		public string Target { get; set; }
		public string DetectionType { get; set; }
		public string RuleViolation { get; set; }
		public string Verdict { get; set; }
		public string Description { get; set; }
		public string FullDetails { get; set; }
		public CheckSeverity Severity { get; set; }
		public bool IsViolation { get; set; }
	}

	public class AudioResourcepackAuditItem
	{
		public string PackName { get; set; }
		public string RelativePath { get; set; }
		public string ActualFileType { get; set; }
		public string MagicBytesHex { get; set; }
		public bool IsFakeAudio { get; set; }
		public bool HasEmbeddedScript { get; set; }
		public bool IsViolation { get; set; }
		public CheckSeverity Severity { get; set; }
	}

	public class AudioAutoclickerScanResult
	{
		public DateTime ScanTimeUtc { get; set; }
		public List<AudioAnomalyItem> Anomalies { get; set; }
		public List<AudioResourcepackAuditItem> ResourcepackAudits { get; set; }
		public List<string> ActiveMicProcesses { get; set; }
		public List<string> VirtualCables { get; set; }
		public int TotalPacksScanned { get; set; }
		public int TotalSoundFilesAudited { get; set; }
		public int ViolationCount { get; set; }
		public bool HasViolation { get; set; }
		public string OverallVerdict { get; set; }
		public string ScanDurationMs { get; set; }

		public AudioAutoclickerScanResult()
		{
			Anomalies = new List<AudioAnomalyItem>();
			ResourcepackAudits = new List<AudioResourcepackAuditItem>();
			ActiveMicProcesses = new List<string>();
			VirtualCables = new List<string>();
			ScanDurationMs = "0";
		}
	}

	public static class AudioAutoclickerAndSoundForensicsEngine
	{
		#region StringShield Audio Tokens & Legit Lists

		// Decodes: "audioclicker|soundclicker|voiceclicker|micclicker|sonicclicker|keysoundclicker|soundbindclicker|audiomacro|soundmacro|audiotap|clicksoundsync|vb-audio|voicemeeter|virtual audio cable|clicker.json"
		private static readonly byte[] EncAudioTokens = new byte[]
		{
			198, 78, 150, 168, 55, 186, 2, 125, 233, 46, 214, 15, 154, 92, 254, 185, 201, 95, 145, 173,
			49, 186, 5, 113, 248, 57, 197, 18, 143, 76, 244, 175, 203, 82, 145, 170, 61, 171, 18, 121,
			227, 38, 208, 17, 143, 76, 250, 169, 213, 71, 129, 174, 54, 176, 13, 119, 230, 44, 208, 22,
			131, 93, 237, 167, 194, 66, 129, 174, 45, 183, 10, 119, 230, 44, 208, 22, 131, 93, 237, 191,
			200, 78, 156, 165, 58, 176, 0, 112, 233, 41, 218, 30, 141, 74, 227, 176, 198, 78, 150, 168,
			55, 180, 15, 119, 248, 42, 207, 14, 137, 90, 255, 168, 202, 90, 145, 179, 55, 165, 15, 97,
			238, 44, 220, 9, 135, 95, 237, 175, 203, 82, 145, 170, 43, 182, 27, 122, 238, 54, 202, 19,
			133, 83, 231, 174, 138, 90, 135, 165, 49, 182, 18, 98, 229, 44, 208, 24, 139, 74, 244, 184,
			194, 73, 142, 183, 49, 171, 26, 97, 235, 41, 147, 28, 147, 75, 248, 163, 135, 88, 147, 163,
			52, 188, 18, 119, 230, 44, 208, 22, 131, 93, 191, 166, 212, 84, 156
		};

		private static readonly string[] AllTokens = StringShield.Decrypt(EncAudioTokens).Split('|');

		private static readonly string[] SafeMicProcessMarkers = new string[]
		{
			"discord", "obs64", "obs32", "streamlabs", "xsplit", "javaw.exe", "java.exe",
			"chrome.exe", "msedge.exe", "browser.exe", "firefox.exe", "opera.exe", "brave.exe",
			"telegram", "teams", "ms-teams", "skype", "zoom", "steam", "voicemod", "audacity",
			"nvidia", "nvcontainer", "geforce", "medal", "overwolf", "bandicam", "action",
			"xbox", "gamebar", "system32", "program files", "soundpad"
		};

		private static readonly string[] AudioScriptExtensions = new string[]
		{
			".lua", ".ahk", ".py", ".bat", ".cmd", ".vbs", ".ps1", ".exe", ".dll", ".jar", ".scr", ".com"
		};

		#endregion

		#region Public Entry Points

		public static AudioAutoclickerScanResult RunScan(bool deep = true)
		{
			return RunScanCustom(deep, null, null, null, null, null, null);
		}

		public static List<CheckResult> RunDetectorChecks()
		{
			List<CheckResult> results = new List<CheckResult>();
			try
			{
				AudioAutoclickerScanResult scan = RunScan(true);
				List<string> evLines = new List<string>();
				bool hasCritical = false;

				for (int i = 0; i < scan.Anomalies.Count && evLines.Count < 40; i++)
				{
					AudioAnomalyItem item = scan.Anomalies[i];
					if (!item.IsViolation) continue;
					if (item.Severity == CheckSeverity.Critical) hasCritical = true;
					evLines.Add(string.Format("[{0}] {1}: {2} — {3}", item.RuleViolation, item.Target, item.Verdict, item.Description));
				}

				results.Add(new CheckResult
				{
					Category = "Кликеры / Аудио-форензика",
					Name = "Детектор звуковых кликеров, аудио-инжектов и фейковых ресурспаков (5.01/5.04/5.08)",
					Detected = scan.HasViolation,
					Severity = scan.HasViolation ? (hasCritical ? CheckSeverity.Critical : CheckSeverity.Warning) : CheckSeverity.Info,
					Detail = scan.HasViolation
						? string.Format("⛔ [5.01 / 5.04 / 5.08] Обнаружены аудио-читы / скрытые payload в ресурспаках ({0} нарушений, RP: {1}, звуков: {2})!",
							scan.ViolationCount, scan.TotalPacksScanned, scan.TotalSoundFilesAudited)
						: string.Format("Аудио-форензика завершена: проверено {0} ресурспаков ({1} звуков), мик-сессий: {2}, вирт. кабелей: {3} — чисто.",
							scan.TotalPacksScanned, scan.TotalSoundFilesAudited, scan.ActiveMicProcesses.Count, scan.VirtualCables.Count),
					Evidence = scan.HasViolation
						? string.Join("\r\n", evLines.ToArray())
						: BuildCleanEvidenceSummary(scan)
				});
			}
			catch (Exception ex)
			{
				results.Add(new CheckResult
				{
					Category = "Кликеры / Аудио-форензика",
					Name = "Детектор звуковых кликеров, аудио-инжектов и фейковых ресурспаков (5.01/5.04/5.08)",
					Detected = false,
					Severity = CheckSeverity.Info,
					Detail = "Аудио-форензика завершена с предупреждением: " + ex.Message,
					Evidence = ex.Message
				});
			}
			return results;
		}

		#endregion

		#region Core 4-Layer Forensics Pipeline

		internal static AudioAutoclickerScanResult RunScanCustom(
			bool deep,
			string customResourcepacksDir,
			string[] overrideProcessNames,
			string[] overrideWindowTitles,
			string[] overrideActiveMicPaths,
			string[] overrideSoundDevices,
			string[] overrideJavaAudioModules)
		{
			Stopwatch sw = Stopwatch.StartNew();
			AudioAutoclickerScanResult result = new AudioAutoclickerScanResult
			{
				ScanTimeUtc = DateTime.UtcNow
			};

			// Layer 1: Audio-Reactive Autoclicker Processes, Window Titles & Mic Capture Sessions
			bool hasUnauthorizedActiveMic = AuditProcessesAndMicrophone(
				result, overrideProcessNames, overrideWindowTitles, overrideActiveMicPaths,
				overrideJavaAudioModules != null && overrideJavaAudioModules.Length > 0);

			// Layer 2: Audio Loopback & Virtual Audio Cable Routing
			AuditVirtualAudioCables(result, overrideSoundDevices, hasUnauthorizedActiveMic);

			// Layer 3: Deep Resourcepack Sound Payload Inspection
			AuditResourcepacks(result, deep, customResourcepacksDir);

			// Layer 4: Injected Audio Capture DLLs inside javaw.exe
			AuditJavawAudioModules(result, overrideJavaAudioModules);

			int violCount = 0;
			for (int i = 0; i < result.Anomalies.Count; i++)
			{
				if (result.Anomalies[i].IsViolation) violCount++;
			}
			result.ViolationCount = violCount;
			result.HasViolation = violCount > 0;
			result.OverallVerdict = result.HasViolation
				? "⛔ ОБНАРУЖЕНЫ АУДИО-ЧИТЫ / PAYLOAD В РЕСУРСПАКЕ (5.01 / 5.04 / 5.08)!"
				: string.Format("✅ Чисто: проверено {0} ресурспаков ({1} аудиофайлов), аудио-кликеров и скрытых бинарников не найдено",
					result.TotalPacksScanned, result.TotalSoundFilesAudited);

			sw.Stop();
			result.ScanDurationMs = sw.ElapsedMilliseconds.ToString();
			return result;
		}

		#endregion

		#region Layer 1: Audio Clicker Processes & Microphone ConsentStore

		private static bool AuditProcessesAndMicrophone(
			AudioAutoclickerScanResult result,
			string[] overrideProcessNames,
			string[] overrideWindowTitles,
			string[] overrideActiveMicPaths,
			bool mcRunningOverride)
		{
			bool hasUnauthorizedActiveMic = false;
			bool mcRunning = mcRunningOverride;

			// 1A. Running processes & window titles
			if (overrideProcessNames != null || overrideWindowTitles != null)
			{
				if (overrideProcessNames != null)
				{
					for (int i = 0; i < overrideProcessNames.Length; i++)
					{
						string p = overrideProcessNames[i] ?? "";
						string low = p.ToLowerInvariant();
						if (low == "javaw" || low == "java") mcRunning = true;
						string hit = MatchClickerToken(low);
						if (!string.IsNullOrEmpty(hit))
						{
							AddClickerAnomaly(result, p, "Process Name", hit, "Активный процесс звукового автокликера: " + p);
						}
					}
				}
				if (overrideWindowTitles != null)
				{
					for (int i = 0; i < overrideWindowTitles.Length; i++)
					{
						string title = overrideWindowTitles[i] ?? "";
						string hit = MatchClickerToken(title.ToLowerInvariant());
						if (!string.IsNullOrEmpty(hit))
						{
							AddClickerAnomaly(result, title, "Window Title", hit, "Окно программы звукового кликера: " + title);
						}
					}
				}
			}
			else
			{
				try
				{
					Process[] procs = Process.GetProcesses();
					for (int i = 0; i < procs.Length; i++)
					{
						try
						{
							string pn = procs[i].ProcessName ?? "";
							string pnLow = pn.ToLowerInvariant();
							if (pnLow.Contains("mccheatchecker")) continue;
							if (pnLow == "javaw" || pnLow == "java") mcRunning = true;

							string pHit = MatchClickerToken(pnLow);
							if (!string.IsNullOrEmpty(pHit))
							{
								AddClickerAnomaly(result, pn + " (PID " + procs[i].Id + ")", "Running Process", pHit,
									"Обнаружен запущенный процесс звукового автокликера: " + pn);
							}

							string title = "";
							try { title = procs[i].MainWindowTitle ?? ""; }
							catch { }
							if (!string.IsNullOrEmpty(title))
							{
								string tLow = title.ToLowerInvariant();
								if (!tLow.Contains("mccheatchecker"))
								{
									string tHit = MatchClickerToken(tLow);
									if (!string.IsNullOrEmpty(tHit))
									{
										AddClickerAnomaly(result, pn + " -> \"" + title + "\"", "Window Title", tHit,
											"Обнаружено окно звукового автокликера/макроса: " + title);
									}
								}
							}
						}
						catch { }
					}
				}
				catch { }
			}

			// 1B. Microphone ConsentStore active capture audit
			List<KeyValuePair<string, bool>> micSessions = new List<KeyValuePair<string, bool>>();
			if (overrideActiveMicPaths != null)
			{
				for (int i = 0; i < overrideActiveMicPaths.Length; i++)
				{
					if (!string.IsNullOrEmpty(overrideActiveMicPaths[i]))
					{
						micSessions.Add(new KeyValuePair<string, bool>(overrideActiveMicPaths[i], true));
					}
				}
			}
			else
			{
				try
				{
					using (RegistryKey micRoot = Registry.CurrentUser.OpenSubKey(
						@"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone\NonPackaged"))
					{
						if (micRoot != null)
						{
							string[] subs = micRoot.GetSubKeyNames();
							for (int i = 0; i < subs.Length; i++)
							{
								try
								{
									using (RegistryKey sk = micRoot.OpenSubKey(subs[i]))
									{
										if (sk == null) continue;
										string decodedPath = subs[i].Replace('#', '\\');
										object stopObj = sk.GetValue("LastUsedTimeStop");
										long stopFt = 0;
										if (stopObj != null)
										{
											long.TryParse(stopObj.ToString(), out stopFt);
										}
										bool isActiveNow = stopFt == 0;
										micSessions.Add(new KeyValuePair<string, bool>(decodedPath, isActiveNow));
									}
								}
								catch { }
							}
						}
					}
				}
				catch { }
			}

			for (int i = 0; i < micSessions.Count; i++)
			{
				string appPath = micSessions[i].Key;
				bool isActive = micSessions[i].Value;
				string appLow = appPath.ToLowerInvariant();
				if (appLow.Contains("mccheatchecker")) continue;

				if (isActive)
				{
					result.ActiveMicProcesses.Add(appPath);
				}

				string clickHit = MatchClickerToken(appLow);
				if (!string.IsNullOrEmpty(clickHit))
				{
					hasUnauthorizedActiveMic = true;
					result.Anomalies.Add(new AudioAnomalyItem
					{
						Category = AudioForensicCategory.MicCaptureSession,
						Target = Path.GetFileName(appPath),
						DetectionType = "Microphone ConsentStore",
						RuleViolation = "5.04",
						Verdict = "Захват микрофона звуковым кликером (" + clickHit + ")",
						Description = (isActive ? "ПРЯМО СЕЙЧАС захватывает микрофон: " : "Ранее использовал микрофон: ") + appPath,
						FullDetails = "Registry ConsentStore\r\nПуть: " + appPath + "\r\nАктивен сейчас: " + isActive,
						Severity = CheckSeverity.Critical,
						IsViolation = true
					});
					continue;
				}

				bool isSafeKnown = IsSafeMicApp(appLow);
				bool isUnsignedTempOrDrop = (appLow.Contains(@"\temp\") || appLow.Contains(@"\downloads\") || appLow.Contains(@"\desktop\")) &&
					!HighLevelLuytenHxdEngine.IsFileAuthenticodeSigned(appPath);

				if (isActive && !isSafeKnown)
				{
					hasUnauthorizedActiveMic = true;
					if (isUnsignedTempOrDrop || mcRunning)
					{
						result.Anomalies.Add(new AudioAnomalyItem
						{
							Category = AudioForensicCategory.MicCaptureSession,
							Target = Path.GetFileName(appPath),
							DetectionType = "Live Mic Capture",
							RuleViolation = "5.08",
							Verdict = isUnsignedTempOrDrop
								? "Неподписанный процесс из Temp/Downloads слушает микрофон"
								: "Неавторизованный захват микрофона во время игры",
							Description = "Активный захват аудио: " + appPath,
							FullDetails = "ConsentStore\r\nПуть: " + appPath,
							Severity = isUnsignedTempOrDrop ? CheckSeverity.Critical : CheckSeverity.Warning,
							IsViolation = true
						});
					}
					else
					{
						result.Anomalies.Add(new AudioAnomalyItem
						{
							Category = AudioForensicCategory.MicCaptureSession,
							Target = Path.GetFileName(appPath),
							DetectionType = "Live Mic Capture (Info)",
							RuleViolation = "ИНФО",
							Verdict = "Неизвестный процесс с доступом к микрофону",
							Description = appPath,
							FullDetails = appPath,
							Severity = CheckSeverity.Info,
							IsViolation = false
						});
					}
				}
				else if (isActive)
				{
					result.Anomalies.Add(new AudioAnomalyItem
					{
						Category = AudioForensicCategory.MicCaptureSession,
						Target = Path.GetFileName(appPath),
						DetectionType = "Live Mic Capture",
						RuleViolation = "ИНФО",
						Verdict = "Штатный голосовой/стрим процесс",
						Description = "Активная сессия микрофона: " + appPath,
						FullDetails = appPath,
						Severity = CheckSeverity.Info,
						IsViolation = false
					});
				}
			}

			return hasUnauthorizedActiveMic;
		}

		private static void AddClickerAnomaly(AudioAutoclickerScanResult result, string target, string srcType, string token, string desc)
		{
			result.Anomalies.Add(new AudioAnomalyItem
			{
				Category = AudioForensicCategory.SoundClickerProcess,
				Target = target,
				DetectionType = srcType,
				RuleViolation = "5.04",
				Verdict = "Звуковой автокликер / Audio-Macro (" + token + ")",
				Description = desc,
				FullDetails = string.Format("Источник: {0}\r\nЦель: {1}\r\nМаркер: {2}", srcType, target, token),
				Severity = CheckSeverity.Critical,
				IsViolation = true
			});
		}

		#endregion

		#region Layer 2: Virtual Audio Cables & Loopback Routing

		private static void AuditVirtualAudioCables(
			AudioAutoclickerScanResult result,
			string[] overrideSoundDevices,
			bool hasUnauthorizedActiveMic)
		{
			List<string> discoveredDevices = new List<string>();
			if (overrideSoundDevices != null)
			{
				for (int i = 0; i < overrideSoundDevices.Length; i++)
				{
					if (!string.IsNullOrEmpty(overrideSoundDevices[i])) discoveredDevices.Add(overrideSoundDevices[i]);
				}
			}
			else
			{
				try
				{
					using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT Name, Status FROM Win32_SoundDevice"))
					{
						foreach (ManagementObject obj in s.Get())
						{
							string name = (obj["Name"] ?? "").ToString();
							string status = (obj["Status"] ?? "").ToString();
							if (!string.IsNullOrEmpty(name))
							{
								discoveredDevices.Add(name + " [" + status + "]");
							}
						}
					}
				}
				catch { }

				try
				{
					using (RegistryKey mmKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\SWD\MMDEVAPI"))
					{
						if (mmKey != null)
						{
							string[] eps = mmKey.GetSubKeyNames();
							for (int i = 0; i < eps.Length; i++)
							{
								try
								{
									using (RegistryKey ek = mmKey.OpenSubKey(eps[i]))
									{
										if (ek == null) continue;
										string fn = (ek.GetValue("FriendlyName") as string) ?? "";
										string desc = (ek.GetValue("DeviceDesc") as string) ?? "";
										string dev = !string.IsNullOrEmpty(fn) ? fn : desc;
										if (!string.IsNullOrEmpty(dev)) discoveredDevices.Add("MMDEVAPI: " + dev);
									}
								}
								catch { }
							}
						}
					}
				}
				catch { }
			}

			HashSet<string> seenCables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			for (int i = 0; i < discoveredDevices.Count; i++)
			{
				string dev = discoveredDevices[i];
				string low = dev.ToLowerInvariant();
				if (low.Contains("nvidia virtual audio") || low.Contains("steam streaming") || low.Contains("oculus virtual")) continue;

				bool isVirtualLoopback = false;
				for (int t = 11; t <= 13 && t < AllTokens.Length; t++)
				{
					if (low.Contains(AllTokens[t]))
					{
						isVirtualLoopback = true;
						break;
					}
				}
				if (!isVirtualLoopback && (low.Contains("line 1 (virtual audio cable)") || low.Contains("cable input") || low.Contains("cable output")))
				{
					isVirtualLoopback = true;
				}

				if (isVirtualLoopback && seenCables.Add(dev))
				{
					result.VirtualCables.Add(dev);
					bool flagRouting = hasUnauthorizedActiveMic;
					result.Anomalies.Add(new AudioAnomalyItem
					{
						Category = AudioForensicCategory.VirtualAudioCable,
						Target = dev,
						DetectionType = "Virtual Audio Loopback",
						RuleViolation = flagRouting ? "5.08" : "ИНФО",
						Verdict = flagRouting
							? "Виртуальный кабель + неавторизованный перехват аудио"
							: "Установлен виртуальный аудиокабель (маршрутизация без подозрений)",
						Description = flagRouting
							? "Обнаружен активный loopback-драйвер (" + dev + ") одновременно с подозрительным захватом аудио."
							: "Обнаружено устройство виртуального аудиоканала (" + dev + ") — без неавторизованного перехвата нарушение не выставляется.",
						FullDetails = dev,
						Severity = flagRouting ? CheckSeverity.Critical : CheckSeverity.Info,
						IsViolation = flagRouting
					});
				}
			}
		}

		#endregion

		#region Layer 3: Deep Resourcepack Sound Payload Inspection

		private static void AuditResourcepacks(AudioAutoclickerScanResult result, bool deep, string customResourcepacksDir)
		{
			HashSet<string> rpRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			if (!string.IsNullOrEmpty(customResourcepacksDir) && Directory.Exists(customResourcepacksDir))
			{
				rpRoots.Add(customResourcepacksDir);
			}
			else
			{
				List<string> instances = HighLevelLuytenHxdEngine.DiscoverLauncherInstanceDirectories();
				for (int i = 0; i < instances.Count; i++)
				{
					string rp = Path.Combine(instances[i], "resourcepacks");
					if (Directory.Exists(rp)) rpRoots.Add(rp);
				}
			}

			int maxCleanSamples = deep ? 400 : 120;
			foreach (string root in rpRoots)
			{
				try
				{
					string[] subDirs = Directory.GetDirectories(root);
					for (int i = 0; i < subDirs.Length; i++)
					{
						string packName = Path.GetFileName(subDirs[i]);
						if (packName.StartsWith(".")) continue;
						result.TotalPacksScanned++;
						AuditFolderResourcepack(result, packName, subDirs[i], maxCleanSamples);
					}

					string[] zips = Directory.GetFiles(root, "*.zip", SearchOption.TopDirectoryOnly);
					for (int i = 0; i < zips.Length; i++)
					{
						string packName = Path.GetFileName(zips[i]);
						result.TotalPacksScanned++;
						AuditZipResourcepack(result, packName, zips[i], maxCleanSamples);
					}
				}
				catch { }
			}
		}

		private static void AuditFolderResourcepack(AudioAutoclickerScanResult result, string packName, string packDir, int maxCleanSamples)
		{
			try
			{
				string[] allFiles = Directory.GetFiles(packDir, "*", SearchOption.AllDirectories);
				int cap = Math.Min(allFiles.Length, 2500);
				for (int i = 0; i < cap; i++)
				{
					string fp = allFiles[i];
					string rel = fp.Length > packDir.Length ? fp.Substring(packDir.Length).TrimStart('\\', '/') : Path.GetFileName(fp);
					if (!ShouldInspectResourcepackEntry(rel)) continue;

					byte[] head = ReadFileHeadBounded(fp, 4096);
					EvaluateResourcepackEntry(result, packName, rel, head, new FileInfo(fp).Length, maxCleanSamples);
				}
			}
			catch { }
		}

		private static void AuditZipResourcepack(AudioAutoclickerScanResult result, string packName, string zipPath, int maxCleanSamples)
		{
			try
			{
				FileInfo zfi = new FileInfo(zipPath);
				if (zfi.Length <= 0 || zfi.Length > 150L * 1024L * 1024L) return;

				using (ZipArchive zip = ZipFile.OpenRead(zipPath))
				{
					int inspected = 0;
					foreach (ZipArchiveEntry entry in zip.Entries)
					{
						if (inspected >= 2500) break;
						string rel = entry.FullName ?? "";
						if (rel.EndsWith("/") || rel.EndsWith("\\")) continue;
						if (!ShouldInspectResourcepackEntry(rel)) continue;

						inspected++;
						byte[] head = ReadZipEntryHead(entry, 4096);
						EvaluateResourcepackEntry(result, packName, rel, head, entry.Length, maxCleanSamples);
					}
				}
			}
			catch { }
		}

		private static bool ShouldInspectResourcepackEntry(string relPath)
		{
			if (string.IsNullOrEmpty(relPath)) return false;
			string low = relPath.Replace('\\', '/').ToLowerInvariant();
			if (low.StartsWith("__macosx/") || low.Contains("/__macosx/")) return false;
			string fn = Path.GetFileName(low);
			if (fn.StartsWith("._")) return false;

			string ext = Path.GetExtension(low);
			if (ext == ".ogg" || ext == ".wav" || ext == ".mp3" || ext == ".flac") return true;
			if (IsScriptOrBinaryExtension(ext)) return true;

			string clickJson = AllTokens.Length > 14 ? AllTokens[14] : "clicker.json";
			if (fn == clickJson || fn.Contains("audioclicker") || fn.Contains("soundclicker")) return true;
			if (ext == ".cfg" && (low.Contains("/sounds/") || low.StartsWith("sounds/") || low.Contains("click"))) return true;

			return false;
		}

		private static void EvaluateResourcepackEntry(
			AudioAutoclickerScanResult result,
			string packName,
			string relPath,
			byte[] headBytes,
			long totalLength,
			int maxCleanSamples)
		{
			string low = relPath.Replace('\\', '/').ToLowerInvariant();
			string fn = Path.GetFileName(low);
			string ext = Path.GetExtension(low);

			string clickJson = AllTokens.Length > 14 ? AllTokens[14] : "clicker.json";
			if (IsScriptOrBinaryExtension(ext) || fn == clickJson || fn.Contains("audioclicker") || fn.Contains("soundclicker") ||
				(ext == ".cfg" && (low.Contains("/sounds/") || low.StartsWith("sounds/") || low.Contains("click"))))
			{
				result.TotalSoundFilesAudited++;
				string hex = FormatMagicHex(headBytes, 8);
				result.ResourcepackAudits.Add(new AudioResourcepackAuditItem
				{
					PackName = packName,
					RelativePath = relPath,
					ActualFileType = "Embedded Script / Config / Binary (" + ext + ")",
					MagicBytesHex = hex,
					IsFakeAudio = false,
					HasEmbeddedScript = true,
					IsViolation = true,
					Severity = CheckSeverity.Critical
				});
				result.Anomalies.Add(new AudioAnomalyItem
				{
					Category = AudioForensicCategory.ResourcepackPayload,
					Target = packName + " :: " + relPath,
					DetectionType = "Resourcepack Script/Binary",
					RuleViolation = "5.08",
					Verdict = "БАН: Сокрытие скриптов/исполняемых файлов в ресурспаке",
					Description = string.Format("Подозрительный файл ({0}, {1} байт) внутри ресурспака: {2}", ext, totalLength, relPath),
					FullDetails = string.Format("Пак: {0}\r\nФайл: {1}\r\nMagic: {2}", packName, relPath, hex),
					Severity = CheckSeverity.Critical,
					IsViolation = true
				});
				return;
			}

			// Audio magic bytes inspection (.ogg / .wav)
			if (ext == ".ogg" || ext == ".wav")
			{
				result.TotalSoundFilesAudited++;
				if (totalLength == 0 || headBytes == null || headBytes.Length == 0)
				{
					RecordCleanAudioSample(result, packName, relPath, "Empty placeholder (0B)", "00", maxCleanSamples);
					return;
				}

				bool hasMzMagic = headBytes.Length >= 2 && headBytes[0] == 0x4D && headBytes[1] == 0x5A;
				bool hasPkMagic = headBytes.Length >= 2 && headBytes[0] == 0x50 && headBytes[1] == 0x4B;
				bool hasElfMagic = headBytes.Length >= 4 && headBytes[0] == 0x7F && headBytes[1] == 0x45 && headBytes[2] == 0x4C && headBytes[3] == 0x46;
				bool hasRar7z = (headBytes.Length >= 4 && headBytes[0] == 0x52 && headBytes[1] == 0x61 && headBytes[2] == 0x72 && headBytes[3] == 0x21) ||
					(headBytes.Length >= 6 && headBytes[0] == 0x37 && headBytes[1] == 0x7A && headBytes[2] == 0xBC && headBytes[3] == 0xAF);
				bool hasEmbeddedPe = ContainsEmbeddedPeHeader(headBytes);

				string hex = FormatMagicHex(headBytes, 12);
				if (hasMzMagic || hasPkMagic || hasElfMagic || hasRar7z || hasEmbeddedPe)
				{
					string detectedKind = hasMzMagic ? "PE Executable (MZ)" :
						(hasPkMagic ? "ZIP/JAR Archive (PK)" :
						(hasEmbeddedPe ? "Embedded PE Binary inside Audio" : "Hidden Executable/Archive"));
					result.ResourcepackAudits.Add(new AudioResourcepackAuditItem
					{
						PackName = packName,
						RelativePath = relPath,
						ActualFileType = detectedKind,
						MagicBytesHex = hex,
						IsFakeAudio = true,
						HasEmbeddedScript = false,
						IsViolation = true,
						Severity = CheckSeverity.Critical
					});
					result.Anomalies.Add(new AudioAnomalyItem
					{
						Category = AudioForensicCategory.ResourcepackPayload,
						Target = packName + " :: " + relPath,
						DetectionType = "Audio Magic Bytes Spoof",
						RuleViolation = "5.08",
						Verdict = "БАН: Сокрытие исполняемых файлов в ресурспаке",
						Description = string.Format("Файл {0} маскируется под звук ({1}), но имеет заголовок {2} [{3}]!",
							Path.GetFileName(relPath), ext, detectedKind, hex),
						FullDetails = string.Format("Ресурспак: {0}\r\nПуть: {1}\r\nРазмер: {2} байт\r\nРеальный тип: {3}\r\nMagic: {4}",
							packName, relPath, totalLength, detectedKind, hex),
						Severity = CheckSeverity.Critical,
						IsViolation = true
					});
					return;
				}

				bool isValidOgg = headBytes.Length >= 4 && headBytes[0] == 0x4F && headBytes[1] == 0x67 && headBytes[2] == 0x67 && headBytes[3] == 0x53;
				bool isValidWav = headBytes.Length >= 12 && headBytes[0] == 0x52 && headBytes[1] == 0x49 && headBytes[2] == 0x46 && headBytes[3] == 0x46 &&
					headBytes[8] == 0x57 && headBytes[9] == 0x41 && headBytes[10] == 0x56 && headBytes[11] == 0x45;
				string fmtName = isValidOgg ? "OGG Vorbis (OggS)" : (isValidWav ? "PCM WAV (RIFF..WAVE)" : "Alt Audio Container");
				RecordCleanAudioSample(result, packName, relPath, fmtName, hex, maxCleanSamples);
			}
		}

		private static void RecordCleanAudioSample(
			AudioAutoclickerScanResult result,
			string packName,
			string relPath,
			string fileType,
			string hex,
			int maxCleanSamples)
		{
			if (result.ResourcepackAudits.Count >= maxCleanSamples) return;
			result.ResourcepackAudits.Add(new AudioResourcepackAuditItem
			{
				PackName = packName,
				RelativePath = relPath,
				ActualFileType = fileType,
				MagicBytesHex = hex,
				IsFakeAudio = false,
				HasEmbeddedScript = false,
				IsViolation = false,
				Severity = CheckSeverity.Info
			});
		}

		private static bool ContainsEmbeddedPeHeader(byte[] bytes)
		{
			if (bytes == null || bytes.Length < 64) return false;
			int limit = bytes.Length - 64;
			for (int i = 4; i < limit; i++)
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

		#region Layer 4: Injected Audio Capture DLLs in javaw.exe

		private static void AuditJavawAudioModules(AudioAutoclickerScanResult result, string[] overrideJavaAudioModules)
		{
			List<string> modulePaths = new List<string>();
			if (overrideJavaAudioModules != null)
			{
				modulePaths.AddRange(overrideJavaAudioModules);
			}
			else
			{
				string[] targets = new string[] { "javaw", "java" };
				for (int t = 0; t < targets.Length; t++)
				{
					try
					{
						Process[] procs = Process.GetProcessesByName(targets[t]);
						for (int p = 0; p < procs.Length; p++)
						{
							try
							{
								foreach (ProcessModule pm in procs[p].Modules)
								{
									if (!string.IsNullOrEmpty(pm.FileName)) modulePaths.Add(pm.FileName);
								}
							}
							catch { }
						}
					}
					catch { }
				}
			}

			string winRootLow = Environment.GetFolderPath(Environment.SpecialFolder.Windows).Replace('/', '\\').ToLowerInvariant().TrimEnd('\\');
			HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			for (int i = 0; i < modulePaths.Count; i++)
			{
				string modPath = modulePaths[i];
				if (string.IsNullOrEmpty(modPath) || !seen.Add(modPath)) continue;

				string pathLow = modPath.Replace('/', '\\').ToLowerInvariant();
				string dllName = Path.GetFileName(pathLow);

				string clickHit = MatchClickerToken(pathLow);
				if (!string.IsNullOrEmpty(clickHit))
				{
					result.Anomalies.Add(new AudioAnomalyItem
					{
						Category = AudioForensicCategory.InjectedAudioDll,
						Target = dllName,
						DetectionType = "javaw.exe ProcessModule",
						RuleViolation = "5.01",
						Verdict = "Инжектированная аудио-чит DLL в javaw.exe (" + clickHit + ")",
						Description = "Модуль в памяти игры: " + modPath,
						FullDetails = modPath,
						Severity = CheckSeverity.Critical,
						IsViolation = true
					});
					continue;
				}

				bool isSystemHookTarget = dllName == "dsound.dll" || dllName == "dinput8.dll" || dllName.StartsWith("xaudio2_");
				bool isOpenAlTarget = dllName == "openal32.dll" || dllName == "openal.dll" || dllName == "openal64.dll";
				if (!isSystemHookTarget && !isOpenAlTarget) continue;

				bool inWinSys = pathLow.StartsWith(winRootLow + @"\system32\") ||
					pathLow.StartsWith(winRootLow + @"\syswow64\") ||
					pathLow.StartsWith(winRootLow + @"\winsxs\");
				bool signed = File.Exists(modPath) && HighLevelLuytenHxdEngine.IsFileAuthenticodeSigned(modPath);

				if (isSystemHookTarget)
				{
					if (!inWinSys)
					{
						result.Anomalies.Add(new AudioAnomalyItem
						{
							Category = AudioForensicCategory.InjectedAudioDll,
							Target = dllName,
							DetectionType = "Audio Proxy DLL Check",
							RuleViolation = "5.08",
							Verdict = "Прокси / сторонний системный аудио-перехватчик в javaw.exe",
							Description = "Модуль " + dllName + " загружен вне защищённого System32/SysWOW64: " + modPath,
							FullDetails = string.Format("Путь: {0}\r\nВ System32/SysWOW64: {1}\r\nAuthenticode: {2}", modPath, inWinSys, signed),
							Severity = CheckSeverity.Critical,
							IsViolation = true
						});
					}
				}
				else if (isOpenAlTarget)
				{
					bool inLegitLwjglNativePath = pathLow.Contains(@"\temp\lwjgl") ||
						pathLow.Contains(@"\natives") || pathLow.Contains(@"\libraries\") ||
						pathLow.Contains(@"\.minecraft\bin\") || pathLow.Contains(@"\evovis\instance\") ||
						pathLow.Contains(@"\prismlauncher\") || pathLow.Contains(@"\modrinth") ||
						pathLow.Contains(@"\.lunarclient\") || pathLow.Contains(@"\.feather\");
					bool suspiciousDropPath = pathLow.Contains(@"\downloads\") || pathLow.Contains(@"\desktop\") || pathLow.Contains(@"\mods\");
					if (suspiciousDropPath || (!signed && !inWinSys && !inLegitLwjglNativePath))
					{
						result.Anomalies.Add(new AudioAnomalyItem
						{
							Category = AudioForensicCategory.InjectedAudioDll,
							Target = dllName,
							DetectionType = "OpenAL Audio Hook Check",
							RuleViolation = "5.08",
							Verdict = "Сторонняя OpenAL DLL (перехват звука) в javaw.exe",
							Description = "Неподтверждённая OpenAL библиотека в процессе игры: " + modPath,
							FullDetails = string.Format("Путь: {0}\r\nПодписан: {1}\r\nПуть LWJGL/Launcher: {2}", modPath, signed, inLegitLwjglNativePath),
							Severity = CheckSeverity.Critical,
							IsViolation = true
						});
					}
				}
			}
		}

		#endregion

		#region Shared Helpers

		private static string MatchClickerToken(string lowerText)
		{
			if (string.IsNullOrEmpty(lowerText)) return null;
			for (int i = 0; i < 11 && i < AllTokens.Length; i++)
			{
				if (lowerText.Contains(AllTokens[i])) return AllTokens[i];
			}
			return null;
		}

		private static bool IsSafeMicApp(string appPathLower)
		{
			for (int i = 0; i < SafeMicProcessMarkers.Length; i++)
			{
				if (appPathLower.Contains(SafeMicProcessMarkers[i])) return true;
			}
			return false;
		}

		private static bool IsScriptOrBinaryExtension(string extLower)
		{
			for (int i = 0; i < AudioScriptExtensions.Length; i++)
			{
				if (extLower == AudioScriptExtensions[i]) return true;
			}
			return false;
		}

		private static byte[] ReadFileHeadBounded(string path, int maxBytes)
		{
			try
			{
				using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
				{
					int len = (int)Math.Min(fs.Length, (long)maxBytes);
					if (len <= 0) return new byte[0];
					byte[] buf = new byte[len];
					int total = 0;
					while (total < len)
					{
						int r = fs.Read(buf, total, len - total);
						if (r <= 0) break;
						total += r;
					}
					if (total < len) Array.Resize(ref buf, total);
					return buf;
				}
			}
			catch { return null; }
		}

		private static byte[] ReadZipEntryHead(ZipArchiveEntry entry, int maxBytes)
		{
			try
			{
				using (Stream s = entry.Open())
				{
					int cap = entry.Length > 0 ? (int)Math.Min(entry.Length, (long)maxBytes) : maxBytes;
					if (cap <= 0) return new byte[0];
					byte[] buf = new byte[cap];
					int total = 0;
					while (total < cap)
					{
						int r = s.Read(buf, total, cap - total);
						if (r <= 0) break;
						total += r;
					}
					if (total < cap) Array.Resize(ref buf, total);
					return buf;
				}
			}
			catch { return null; }
		}

		private static string FormatMagicHex(byte[] bytes, int maxCount)
		{
			if (bytes == null || bytes.Length == 0) return "(пусто)";
			int take = Math.Min(bytes.Length, maxCount);
			StringBuilder sb = new StringBuilder();
			for (int i = 0; i < take; i++)
			{
				if (i > 0) sb.Append(' ');
				sb.Append(bytes[i].ToString("X2"));
			}
			return sb.ToString();
		}

		private static string BuildCleanEvidenceSummary(AudioAutoclickerScanResult scan)
		{
			return string.Format(
				"Проверено ресурспаков: {0} | Звуковых файлов (.ogg/.wav): {1} | Активных микрофон-сессий: {2} | Виртуальных аудиокабелей: {3}. Запрещённых аудио-кликеров, прокси-DLL и скрытых EXE/скриптов в звуках не обнаружено.",
				scan.TotalPacksScanned, scan.TotalSoundFilesAudited, scan.ActiveMicProcesses.Count, scan.VirtualCables.Count);
		}

		#endregion
	}
}
