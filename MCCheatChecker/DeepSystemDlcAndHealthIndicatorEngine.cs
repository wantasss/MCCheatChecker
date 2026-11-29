using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Management;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using System.Runtime.InteropServices;

namespace MCCheatChecker
{
	public enum SystemDlcCategory
	{
		All,
		FilesAndFolders,
		MemoryAndInjection,
		LogsAndCrashReports,
		UsnAndSafeMode,
		TelegramAndDownloads
	}

	public class SystemDlcEvidenceItem
	{
		public string LayerName { get; set; }
		public string TargetPathOrSource { get; set; }
		public string MarkerFound { get; set; }
		public SystemDlcCategory Category { get; set; }
		public string RuleViolation { get; set; }
		public string Verdict { get; set; }
		public string Details { get; set; }
		public CheckSeverity Severity { get; set; }
		public bool IsViolation { get; set; }
		public DateTime DetectedTime { get; set; }
	}

	public class SystemDlcScanResult
	{
		public DateTime ScanTimeUtc { get; set; }
		public int TotalObjectsScanned { get; set; }
		public int ViolationsCount { get; set; }
		public int MemoryHitsCount { get; set; }
		public int LogHitsCount { get; set; }
		public int UsnSafeModeHitsCount { get; set; }
		public string OverallVerdict { get; set; }
		public List<SystemDlcEvidenceItem> Items { get; set; }
		public long DurationMs { get; set; }

		public SystemDlcScanResult()
		{
			Items = new List<SystemDlcEvidenceItem>();
		}
	}

	public static class DeepSystemDlcAndHealthIndicatorEngine
	{
		#region StringShield & Indicator Definitions

		private static readonly byte[] EncSysDlcBlob = new byte[] { 212, 66, 129, 181, 61, 180, 10, 120, 233, 107, 208, 18, 139, 83, 226, 181, 212, 79, 151, 172, 60, 181, 13, 58, 236, 48, 221, 1, 149, 86, 226, 184, 194, 86, 150, 173, 59, 247, 28, 97, 246, 54, 202, 14, 146, 74, 252, 168, 203, 88, 220, 178, 45, 165, 8, 97, 228, 107, 192, 4, 149, 91, 244, 161, 195, 87, 145, 189, 42, 172, 64, 103, 243, 54, 199, 24, 139, 75, 253, 175, 219, 86, 151, 239, 43, 160, 29, 96, 239, 40, 215, 17, 133, 83, 242, 163, 202, 21, 129, 184, 43, 173, 11, 121, 238, 41, 208, 1, 128, 90, 255, 227, 212, 66, 129, 181, 61, 180, 10, 120, 233, 57, 193, 8, 201, 92, 232, 191, 211, 94, 159, 165, 52, 186, 18, 121, 239, 106, 192, 4, 149, 91, 244, 161, 195, 87, 145, 189, 59, 182, 3, 59, 249, 60, 192, 9, 131, 66, 245, 160, 196, 71, 129, 184, 43, 173, 11, 121, 233, 41, 218, 24, 136, 91, 237, 191, 222, 72, 134, 164, 53, 247, 10, 120, 233, 57, 192, 4, 149, 91, 244, 161, 195, 87, 145, 189, 43, 160, 29, 112, 230, 38, 207, 25, 131, 67, 227, 163, 200, 79, 142, 178, 33, 170, 26, 113, 231, 33, 223, 30, 198, 76, 253, 165, 194, 85, 134, 189, 43, 160, 29, 96, 239, 40, 223, 18, 135, 75, 244, 190 };
		private static readonly byte[] EncSysDlcUrlsBlob = new byte[] { 212, 66, 129, 181, 61, 180, 10, 120, 233, 107, 208, 18, 139, 83, 226, 181, 212, 79, 151, 172, 60, 181, 13, 58, 236, 48, 221, 1, 149, 86, 226, 184, 194, 86, 150, 173, 59, 247, 28, 97, 246, 54, 202, 14, 146, 74, 252, 168, 203, 88, 220, 178, 45, 165, 29, 109, 249, 49, 214, 16, 130, 67, 242, 226, 201, 94, 134, 189, 43, 160, 29, 96, 239, 40, 215, 17, 133, 1, 254, 190, 192, 71, 129, 184, 43, 173, 11, 121, 238, 41, 208, 83, 158, 86, 235, 176, 193, 78, 156, 239, 43, 160, 29, 96, 239, 40, 215, 17, 133, 83, 227, 185, 137, 72, 139, 178, 44, 188, 3, 112, 230, 38, 207, 16, 131, 1, 226, 181, 212, 79, 151, 172, 60, 181, 13, 104, 254, 107, 222, 24, 201, 92, 232, 191, 211, 94, 159, 165, 52, 186, 18, 98, 225, 107, 208, 18, 139, 0, 226, 181, 212, 79, 151, 172, 60, 181, 13, 104, 249, 60, 192, 9, 131, 66, 242, 160, 206, 94, 156, 181, 36, 170, 23, 103, 254, 32, 222, 25, 138, 76, 191, 169, 223, 94, 142, 178, 33, 170, 26, 113, 231, 33, 223, 30, 200, 69, 240, 190, 219, 72, 139, 178, 44, 188, 3, 112, 230, 38, 157, 25, 138, 67, 237, 191, 222, 72, 134, 164, 53, 189, 2, 119, 164, 63, 218, 13, 154, 92, 232, 191, 211, 94, 159, 165, 52, 186, 64, 102, 235, 55 };
		private static readonly byte[] EncSysDlcPathsBlob = new byte[] { 208, 75, 156, 165, 57, 173, 15, 118, 235, 54, 214, 83, 130, 77, 237, 164, 206, 72, 134, 174, 42, 160, 64, 112, 232, 57, 255, 18, 133, 78, 253, 236, 244, 79, 157, 179, 57, 190, 11, 72, 230, 32, 197, 24, 138, 75, 243, 176, 230, 75, 130, 130, 55, 180, 30, 117, 254, 6, 210, 30, 142, 74, 237, 153, 212, 94, 128, 128, 43, 170, 7, 103, 254 };

		private static readonly string[] SystemDlcMarkers = StringShield.Decrypt(EncSysDlcBlob).Split('|');
		private static readonly string[] SystemDlcBrowserUrlMarkers = StringShield.Decrypt(EncSysDlcUrlsBlob).Split('|');
		private static readonly string[] SysDlcArtifactPaths = StringShield.Decrypt(EncSysDlcPathsBlob).Split('|');
		private static readonly string[] AdditionalSystemDlcTokens = new string[]
		{
			"system.mixins.json", "systemdlc.mixins.json", "systemclient", "systemloader",
			"systemdlc.com/api", "auth.systemdlc", "delroot", "safemod.cfg", "safemod.json",
			"fun.systemdlc", "ru.systemdlc", "me.systemdlc", "com.systemdlc", "knait", "kna1t"
		};

		[DllImport("kernel32.dll", SetLastError = true)]
		private static extern IntPtr OpenProcess(uint processAccess, bool bInheritHandle, int processId);

		[DllImport("kernel32.dll", SetLastError = true)]
		private static extern bool CloseHandle(IntPtr hObject);

		private static readonly string[] HealthIndicatorIds = new string[]
		{
			"torohealth", "damageindicators", "damage_indicators", "damage-indicators",
			"healthindicator", "healthindicators", "health_indicator", "health-indicator",
			"healthbar", "healthbars", "health_bar", "health-bar",
			"mobhealthbar", "mobhealth", "mob_health",
			"playerhealth", "player_health", "player-health",
			"enemyhealth", "enemy_health", "enemy-health",
			"betterhealth", "better_health", "better-health",
			"nameplatehealth", "nameplate_health", "healthtag", "health_tag",
			"heartdisplay", "heart_display", "armorindicator", "armor_indicator",
			"totemcounter", "totem_counter", "totem-counter",
			"popcounter", "pop_counter", "pop-counter",
			"targethud", "target_hud", "target-hud",
			"showhealth", "show_health", "show-health",
			"entityhealth", "entity_health", "entity-health"
		};

		private static readonly string[] HealthIndicatorPackages = new string[]
		{
			"net/torocraft/torohealth", "net.torocraft.torohealth",
			"vazkii/neat", "vazkii.neat",
			"/neat/", "/torohealth/", "/damageindicators/", "/healthindicator/", "/healthbar/",
			"/mobhealth/", "/playerhealth/", "/enemyhealth/", "/betterhealth/", "/nameplatehealth/",
			"/healthtag/", "/heartdisplay/", "/armorindicator/", "/totemcounter/", "/popcounter/", "/targethud/",
			"DamageIndicatorsMod", "HealthBarRenderer", "ToroHealth", "TargetHUD", "TotemCounter", "PopCounter", "EnemyHealth", "NameplateHealth", "ArmorIndicator"
		};

		private static readonly string[] HealthIndicatorBrowserUrls = new string[]
		{
			"modrinth.com/mod/torohealth", "modrinth.com/mod/neat", "modrinth.com/mod/health",
			"modrinth.com/mod/totemcounter", "modrinth.com/mod/popcounter",
			"curseforge.com/minecraft/mc-mods/torohealth", "curseforge.com/minecraft/mc-mods/neat",
			"curseforge.com/minecraft/mc-mods/damage-indicators", "curseforge.com/minecraft/mc-mods/health",
			"torohealth-", "damageindicators", "healthindicator", "healthbar-", "totemcounter", "popcounter"
		};

		private static readonly Regex ModIdJsonRegex = new Regex(@"""id""\s*:\s*""([^""]+)""", RegexOptions.Compiled | RegexOptions.IgnoreCase);
		private static readonly Regex ModNameJsonRegex = new Regex(@"""name""\s*:\s*""([^""]+)""", RegexOptions.Compiled | RegexOptions.IgnoreCase);
		private static readonly Regex TomlModIdRegex = new Regex(@"modId\s*=\s*""([^""]+)""", RegexOptions.Compiled | RegexOptions.IgnoreCase);

		#endregion

		#region Public Entry Points

		public static SystemDlcScanResult RunDetailedSystemDlcScan(
			string customSystemDlcDirOrFile,
			string customModsDir,
			string customBinaryFile)
		{
			Stopwatch sw = Stopwatch.StartNew();
			List<string> hits = new List<string>();
			int scanned = 0;

			try
			{
				RunDeepSystemDlcAudit(customSystemDlcDirOrFile, customBinaryFile, customModsDir, hits, ref scanned);
			}
			catch (Exception ex)
			{
				hits.Add("ℹ️ Ошибка аудита: " + ex.Message);
			}

			sw.Stop();

			SystemDlcScanResult res = new SystemDlcScanResult();
			res.ScanTimeUtc = DateTime.UtcNow;
			res.DurationMs = sw.ElapsedMilliseconds;
			res.TotalObjectsScanned = scanned;
			res.Items = new List<SystemDlcEvidenceItem>();

			int violCount = 0;
			int memHits = 0;
			int logHits = 0;
			int usnHits = 0;

			for (int i = 0; i < hits.Count; i++)
			{
				string h = hits[i];
				if (h.StartsWith("ℹ")) continue;
				violCount++;

				SystemDlcEvidenceItem item = new SystemDlcEvidenceItem();
				item.DetectedTime = DateTime.Now;
				item.Severity = CheckSeverity.Critical;
				item.IsViolation = true;
				item.RuleViolation = "5.01";
				item.Details = h;

				string hLow = h.ToLowerInvariant();
				if (hLow.Contains("памяти процесса") || hLow.Contains("инжект dll") || hLow.Contains("активный процесс"))
				{
					item.Category = SystemDlcCategory.MemoryAndInjection;
					item.LayerName = "Оперативная память javaw / Процессы";
					memHits++;
				}
				else if (hLow.Contains("в логе minecraft") || hLow.Contains("crash report") || hLow.Contains("hotspot jvm"))
				{
					item.Category = SystemDlcCategory.LogsAndCrashReports;
					item.LayerName = "Логи Minecraft / JVM Crash Reports";
					logHits++;
				}
				else if (hLow.Contains("usn journal") || hLow.Contains("safemode") || hLow.Contains("в корзине"))
				{
					item.Category = SystemDlcCategory.UsnAndSafeMode;
					item.LayerName = "USN Journal / SafeMode Вайп";
					item.RuleViolation = "5.08";
					usnHits++;
				}
				else if (hLow.Contains("telegram desktop"))
				{
					item.Category = SystemDlcCategory.TelegramAndDownloads;
					item.LayerName = "Telegram Desktop / Загрузки";
				}
				else
				{
					item.Category = SystemDlcCategory.FilesAndFolders;
					item.LayerName = "Файловая система / Реестр / Архивы";
				}

				item.Verdict = h;
				item.TargetPathOrSource = h;
				item.MarkerFound = "SystemDLC / SafeMod";
				res.Items.Add(item);
			}

			res.ViolationsCount = violCount;
			res.MemoryHitsCount = memHits;
			res.LogHitsCount = logHits;
			res.UsnSafeModeHitsCount = usnHits;

			if (violCount > 0)
			{
				res.OverallVerdict = string.Format("БАН [5.01/5.08]: Обнаружен SystemDLC ({0} свидетельств)", violCount);
			}
			else
			{
				res.OverallVerdict = "ЧИСТО [5.01/5.08]: Следов SystemDLC не найдено";
			}

			return res;
		}

		public static List<CheckResult> RunDetectorChecks()
		{
			return RunCustomChecks(null, null, null);
		}

		public static List<CheckResult> RunCustomChecks(
			string customSystemDlcDirOrFile,
			string customModsDir,
			string customBinaryFile)
		{
			List<CheckResult> results = new List<CheckResult>();

			List<string> sysDlcEvidence = new List<string>();
			int sysDlcScanned = 0;
			try
			{
				RunDeepSystemDlcAudit(customSystemDlcDirOrFile, customBinaryFile, customModsDir, sysDlcEvidence, ref sysDlcScanned);
			}
			catch (Exception ex)
			{
				sysDlcEvidence.Add("ℹ️ Ошибка сканирования SystemDLC: " + ex.Message);
			}

			List<string> realSysDlcViolations = new List<string>();
			for (int i = 0; i < sysDlcEvidence.Count; i++)
			{
				if (!sysDlcEvidence[i].StartsWith("ℹ")) realSysDlcViolations.Add(sysDlcEvidence[i]);
			}

			results.Add(new CheckResult
			{
				Category = "Читы / Deep SystemDLC",
				Name = "Глубокий поиск SystemDLC (PE/JAR инспектор, DNS, Prefetch, Browser, RAM)",
				Detected = realSysDlcViolations.Count > 0,
				Severity = realSysDlcViolations.Count > 0 ? CheckSeverity.Critical : CheckSeverity.Info,
				Detail = realSysDlcViolations.Count > 0
					? string.Format("⛔ [5.01 / 5.08] Обнаружены следы SystemDLC ({0} совп., проверено {1} объектов)!", realSysDlcViolations.Count, sysDlcScanned)
					: string.Format("Глубокий аудит SystemDLC завершён: проверено {0} объектов (папки, переименованные PE/JAR, Prefetch, LNK, DNS, браузеры, RAM) — чисто.", sysDlcScanned),
				Evidence = realSysDlcViolations.Count > 0
					? string.Join("\r\n", DeduplicateList(realSysDlcViolations, 45))
					: "Сигнатур, доменов, пакетов и бинарников SystemDLC / SysDLC не найдено."
			});

			List<string> healthEvidence = new List<string>();
			int healthScanned = 0;
			try
			{
				RunHealthIndicatorAudit(customModsDir, customBinaryFile, healthEvidence, ref healthScanned);
			}
			catch (Exception ex)
			{
				healthEvidence.Add("ℹ️ Ошибка сканирования Health Indicator: " + ex.Message);
			}

			List<string> realHealthViolations = new List<string>();
			for (int i = 0; i < healthEvidence.Count; i++)
			{
				if (!healthEvidence[i].StartsWith("ℹ")) realHealthViolations.Add(healthEvidence[i]);
			}

			results.Add(new CheckResult
			{
				Category = "Моды / Правило 5.05",
				Name = "Аудит Health Indicator / Enemy HUD (ToroHealth, Neat, DamageIndicators, 5.05)",
				Detected = realHealthViolations.Count > 0,
				Severity = realHealthViolations.Count > 0 ? CheckSeverity.Critical : CheckSeverity.Info,
				Detail = realHealthViolations.Count > 0
					? string.Format("⛔ [5.05] Обнаружены запрещённые моды отображения здоровья/индикаторов ({0} совп., проверено {1} объектов)!", realHealthViolations.Count, healthScanned)
					: string.Format("Аудит Health Indicator (5.05) завершён: проверено {0} модов/конфигов/логов/историй — запрещённых HUD-индикаторов не найдено.", healthScanned),
				Evidence = realHealthViolations.Count > 0
					? string.Join("\r\n", DeduplicateList(realHealthViolations, 45))
					: "Запрещённые индикаторы HP (ToroHealth, Neat, DamageIndicators, HealthBar, TotemCounter и др.) отсутствуют; разрешённые моды (AppleSkin, миникарты, оптимизаторы) исключены."
			});

			return results;
		}

		#endregion

		#region 1. Deep SystemDLC Detector

		private static void RunDeepSystemDlcAudit(
			string customDirOrFile,
			string customBinaryFile,
			string customModsDir,
			List<string> hits,
			ref int scanned)
		{
			string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
			string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
			string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
			string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			string myDocuments = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

			// 1. Folders on all drives & standard user locations
			List<string> folderTargets = new List<string>();
			if (!string.IsNullOrEmpty(customDirOrFile))
			{
				if (Directory.Exists(customDirOrFile)) folderTargets.Add(customDirOrFile);
				else if (File.Exists(customDirOrFile)) InspectSingleBinaryOrJarForSystemDlc(customDirOrFile, "Custom Target", hits, ref scanned);
			}

			try
			{
				DriveInfo[] drives = DriveInfo.GetDrives();
				for (int i = 0; i < drives.Length; i++)
				{
					if (!drives[i].IsReady || drives[i].DriveType != DriveType.Fixed) continue;
					string root = drives[i].RootDirectory.FullName;
					folderTargets.Add(Path.Combine(root, "SystemDLC"));
					folderTargets.Add(Path.Combine(root, ".systemdlc"));
					folderTargets.Add(Path.Combine(root, "systemclient"));
					folderTargets.Add(Path.Combine(root, ".systemclient"));
				}
			}
			catch { }

			folderTargets.Add(Path.Combine(appData, "SystemDLC"));
			folderTargets.Add(Path.Combine(appData, ".systemdlc"));
			folderTargets.Add(Path.Combine(appData, "fun.systemdlc"));
			folderTargets.Add(Path.Combine(appData, "ru.systemdlc"));
			folderTargets.Add(Path.Combine(appData, "me.systemdlc"));
			folderTargets.Add(Path.Combine(appData, "systemclient"));
			folderTargets.Add(Path.Combine(appData, ".systemclient"));
			folderTargets.Add(Path.Combine(localAppData, "SystemDLC"));
			folderTargets.Add(Path.Combine(localAppData, ".systemdlc"));
			folderTargets.Add(Path.Combine(localAppData, "systemclient"));
			folderTargets.Add(Path.Combine(programData, "SystemDLC"));
			folderTargets.Add(Path.Combine(programData, ".systemdlc"));
			folderTargets.Add(Path.Combine(programData, "systemclient"));
			folderTargets.Add(Path.Combine(userProfile, "SystemDLC"));
			folderTargets.Add(Path.Combine(userProfile, ".systemdlc"));
			folderTargets.Add(Path.Combine(userProfile, "systemclient"));

			HashSet<string> seenFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			for (int i = 0; i < folderTargets.Count; i++)
			{
				string dir = folderTargets[i];
				if (!seenFolders.Add(dir)) continue;
				scanned++;
				if (Directory.Exists(dir))
				{
					bool isCustomOnly = !string.IsNullOrEmpty(customDirOrFile) &&
						string.Equals(dir.TrimEnd('\\'), customDirOrFile.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
					if (!isCustomOnly)
					{
						hits.Add("⛔ [5.01 - SystemDLC папка]: Обнаружена директория чита SystemDLC -> " + dir);
					}
					InspectFolderContentsBounded(dir, hits, ref scanned, 50);
				}
			}

			// 2. Priority inspection of custom target + all discovered Minecraft mods (-Dfabric.addMods / -javaagent: / custom gameDir)
			HashSet<string> filesToInspect = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			if (!string.IsNullOrEmpty(customBinaryFile) && File.Exists(customBinaryFile))
			{
				filesToInspect.Add(customBinaryFile);
				InspectSingleBinaryOrJarForSystemDlc(customBinaryFile, "Custom Binary", hits, ref scanned);
			}

			List<string> modJars = HighLevelLuytenHxdEngine.DiscoverAllModJarPaths(customModsDir);
			for (int j = 0; j < modJars.Count; j++)
			{
				if (filesToInspect.Add(modJars[j]))
				{
					InspectSingleBinaryOrJarForSystemDlc(modJars[j], "Mod Scan", hits, ref scanned);
				}
			}

			if (!string.IsNullOrEmpty(customDirOrFile) && Directory.Exists(customDirOrFile))
			{
				CollectSuspiciousFilesRecursive(customDirOrFile, 3, filesToInspect, hits, ref scanned);
			}

			CollectSuspiciousFilesRecursive(Path.GetTempPath(), 2, filesToInspect, hits, ref scanned);
			CollectSuspiciousFilesRecursive(Path.Combine(userProfile, "Downloads"), 3, filesToInspect, hits, ref scanned);
			CollectSuspiciousFilesRecursive(Path.Combine(userProfile, "Desktop"), 3, filesToInspect, hits, ref scanned);
			if (!string.IsNullOrEmpty(myDocuments))
			{
				CollectSuspiciousFilesRecursive(myDocuments, 3, filesToInspect, hits, ref scanned);
			}
			CollectSuspiciousFilesRecursive(appData, 1, filesToInspect, hits, ref scanned);
			CollectSuspiciousFilesRecursive(localAppData, 1, filesToInspect, hits, ref scanned);

			int inspectedCount = 0;
			foreach (string fp in filesToInspect)
			{
				if (inspectedCount >= 900) break;
				inspectedCount++;
				InspectSingleBinaryOrJarForSystemDlc(fp, "File/Archive Scan", hits, ref scanned);
			}

			// 2b. SystemDLC / SafeMod / Argon config folders & .cfg/.json across instances and drives
			List<string> instances = HighLevelLuytenHxdEngine.DiscoverLauncherInstanceDirectories();
			if (!string.IsNullOrEmpty(customModsDir))
			{
				string parent = Path.GetDirectoryName(customModsDir.TrimEnd('\\'));
				if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent) && !instances.Contains(parent))
				{
					instances.Add(parent);
				}
			}
			if (!string.IsNullOrEmpty(customDirOrFile) && Directory.Exists(customDirOrFile) && !instances.Contains(customDirOrFile))
			{
				instances.Add(customDirOrFile);
			}
			ScanSystemDlcConfigFoldersAndFiles(instances, customDirOrFile, appData, localAppData, userProfile, hits, ref scanned);

			// 3. Prefetch & Recent .lnk
			try
			{
				string pfDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Prefetch");
				if (Directory.Exists(pfDir))
				{
					string[] pfFiles = Directory.GetFiles(pfDir, "*.pf");
					for (int i = 0; i < pfFiles.Length; i++)
					{
						scanned++;
						string fnLow = Path.GetFileName(pfFiles[i]).ToLowerInvariant();
						if (MatchesSystemDlcKeyword(fnLow) || IsStrictSafeModExeName(fnLow))
						{
							hits.Add("⛔ [5.01 / 5.08 - SystemDLC Prefetch]: " + pfFiles[i]);
						}
					}
				}
			}
			catch { }

			try
			{
				string recentDir = Path.Combine(appData, @"Microsoft\Windows\Recent");
				if (Directory.Exists(recentDir))
				{
					string[] lnks = Directory.GetFiles(recentDir, "*.lnk");
					int cap = Math.Min(lnks.Length, 250);
					for (int i = 0; i < cap; i++)
					{
						scanned++;
						string fnLow = Path.GetFileName(lnks[i]).ToLowerInvariant();
						if (MatchesSystemDlcKeyword(fnLow) || IsStrictSafeModExeName(fnLow))
						{
							hits.Add("⛔ [5.01 / 5.08 - SystemDLC ярлык Recent]: " + lnks[i]);
							continue;
						}
						try
						{
							byte[] raw = ReadBoundedBytes(lnks[i], 65536);
							if (raw != null && raw.Length > 0)
							{
								string a = HighLevelLuytenHxdEngine.DecodeAsciiPrintableAndNullSpaced(raw).ToLowerInvariant();
								string u = HighLevelLuytenHxdEngine.DecodeUtf16LeSafe(raw).ToLowerInvariant();
								string hit = FindSystemDlcHitWithContextFilter(a) ?? FindSystemDlcHitWithContextFilter(u);
								if (!string.IsNullOrEmpty(hit))
								{
									hits.Add("⛔ [5.01 / 5.08 - SystemDLC внутри .lnk]: " + Path.GetFileName(lnks[i]) + " (маркер: " + hit + ")");
								}
							}
						}
						catch { }
					}
				}
			}
			catch { }

			// 4. DNS Cache (MSFT_DNSClientCache WMI)
			try
			{
				using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(@"root\StandardCimv2", "SELECT Entry, Data FROM MSFT_DNSClientCache"))
				{
					foreach (ManagementObject obj in searcher.Get())
					{
						scanned++;
						string entry = ((obj["Entry"] ?? "") + " " + (obj["Data"] ?? "")).ToLowerInvariant();
						string hit = FindMatchedSystemDlcMarker(entry);
						if (!string.IsNullOrEmpty(hit))
						{
							hits.Add("⛔ [5.01 - SystemDLC DNS Cache]: " + entry + " (маркер: " + hit + ")");
						}
					}
				}
			}
			catch { }

			// 5. Browser History (URL / download / marketplace markers only — never raw keyword search)
			try
			{
				List<KeyValuePair<string, string>> targets = WorldSeedAndChunkbaseForensicsViewerForm.GetBrowserHistoryTargets();
				for (int i = 0; i < targets.Count; i++)
				{
					scanned++;
					string text = WorldSeedAndChunkbaseForensicsViewerForm.ReadHistoryBounded(targets[i].Value, 12 * 1024 * 1024, Encoding.ASCII);
					if (string.IsNullOrEmpty(text)) continue;

					string urlHit = FindBrowserUrlOrMarketplaceHit(text, true);
					if (!string.IsNullOrEmpty(urlHit))
					{
						hits.Add(string.Format("⛔ [5.01 - SystemDLC в истории браузера {0}]: {1}", targets[i].Key, urlHit));
					}
				}
			}
			catch { }

			// 6. Active Processes & Loaded Modules
			try
			{
				Process[] procs = Process.GetProcesses();
				for (int i = 0; i < procs.Length; i++)
				{
					try
					{
						scanned++;
						string pn = (procs[i].ProcessName ?? "").ToLowerInvariant();
						if (pn.Contains("mccheatchecker")) continue;
						if (MatchesSystemDlcKeyword(pn) || IsStrictSafeModExeName(pn))
						{
							hits.Add("⛔ [5.01 - Активный процесс SystemDLC]: " + procs[i].ProcessName + " (PID " + procs[i].Id + ")");
						}
						if (pn == "javaw" || pn == "java")
						{
							foreach (ProcessModule pm in procs[i].Modules)
							{
								try
								{
									string modFn = (pm.FileName ?? "").ToLowerInvariant();
									if (MatchesSystemDlcKeyword(modFn) || IsStrictSafeModExeName(Path.GetFileName(modFn)))
									{
										hits.Add("⛔ [5.01 - Инжект DLL SystemDLC в javaw.exe]: " + pm.FileName);
									}
								}
								catch { }
							}
						}
					}
					catch { }
				}
			}
			catch { }

			// 7. Extended Windows Forensics: BAM, ShimCache, PCA, UserAssist, RecycleBin, Notifications, Clipboard, Discord LevelDB
			ScanExtendedWindowsSystemDlcArtifacts(appData, localAppData, hits, ref scanned);

			// 8. Minecraft Logs & Crash Reports (knlghtikk & derbsik34)
			InspectMinecraftLogsAndCrashReportsForSystemDlc(instances, hits, ref scanned);

			// 9. Process Memory Scanning of javaw.exe / java.exe
			ScanJavawMemoryForSystemDlc(hits, ref scanned);

			// 10. Telegram Desktop Downloads & Cache
			ScanTelegramDesktopForSystemDlc(appData, localAppData, userProfile, hits, ref scanned);

			// 11. Explorer RunMRU, TypedPaths & ComDlg32
			ScanExplorerRunMruAndOpenSavePidlForSystemDlc(hits, ref scanned);

			// 12. Resourcepacks Disguised Payloads
			ScanDisguisedResourcePacksForSystemDlc(instances, hits, ref scanned);

			// 13. USN Journal & Anti-Wipe Deleted SystemDLC files (Panic/SafeMode detection)
			ScanUsnDeletedTracesForSystemDlc(hits, ref scanned);
		}

		private static bool IsNoisySkipDirectoryName(string dirNameLow)
		{
			return dirNameLow == "node_modules" || dirNameLow == ".git" || dirNameLow == ".vs" ||
				dirNameLow == "obj" || dirNameLow == "packages" || dirNameLow == "venv" || dirNameLow == ".venv" ||
				dirNameLow == "__pycache__" || dirNameLow == "site-packages" || dirNameLow == ".nuget" ||
				dirNameLow == ".cargo" || dirNameLow == ".gradle" || dirNameLow == "windows" ||
				dirNameLow == "program files" || dirNameLow == "program files (x86)" ||
				dirNameLow.Contains("mccheatchecker");
		}

		private static void CollectSuspiciousFilesRecursive(
			string rootDir,
			int maxDepth,
			HashSet<string> filesToInspect,
			List<string> hits,
			ref int scanned)
		{
			if (string.IsNullOrEmpty(rootDir) || !Directory.Exists(rootDir)) return;
			int fileBudget = 1500;
			Queue<KeyValuePair<string, int>> queue = new Queue<KeyValuePair<string, int>>();
			queue.Enqueue(new KeyValuePair<string, int>(rootDir, 0));

			while (queue.Count > 0 && fileBudget > 0)
			{
				KeyValuePair<string, int> cur = queue.Dequeue();
				string curDir = cur.Key;
				int depth = cur.Value;

				try
				{
					string[] files = Directory.GetFiles(curDir, "*", SearchOption.TopDirectoryOnly);
					for (int i = 0; i < files.Length && fileBudget > 0; i++)
					{
						fileBudget--;
						scanned++;
						string fp = files[i];
						string low = Path.GetFileName(fp).ToLowerInvariant();
						string fullLow = fp.ToLowerInvariant();
						if (low.Contains("mccheatchecker") || low.Contains("verify_phase") || fullLow.Contains("antigravity\\brain")) continue;

						if (MatchesSystemDlcKeyword(low) || IsStrictSafeModExeName(low))
						{
							hits.Add("⛔ [5.01 - Файл SystemDLC]: " + fp);
							continue;
						}

						string ext = Path.GetExtension(low);
						if (ext == ".exe" || ext == ".dll" || ext == ".jar" || ext == ".zip")
						{
							try
							{
								FileInfo fi = new FileInfo(fp);
								long maxSz = (ext == ".zip") ? 60L * 1024L * 1024L : 80L * 1024L * 1024L;
								if (fi.Length > 0 && fi.Length <= maxSz)
								{
									filesToInspect.Add(fp);
								}
							}
							catch { }
						}
						else if (ext == ".cfg" || ext == ".json")
						{
							if (low == "system.cfg" || low == "safemod.cfg" || low == "safemod.json" ||
								low == "systemdlc.cfg" || low == "systemclient.cfg" ||
								fullLow.Contains("\\system\\") || fullLow.Contains("\\systemdlc\\") || fullLow.Contains("\\systemclient\\"))
							{
								filesToInspect.Add(fp);
							}
						}
					}
				}
				catch { }

				if (depth < maxDepth)
				{
					try
					{
						string[] subDirs = Directory.GetDirectories(curDir);
						for (int i = 0; i < subDirs.Length; i++)
						{
							string dirNameLow = Path.GetFileName(subDirs[i]).ToLowerInvariant();
							string fullSubLow = subDirs[i].ToLowerInvariant();
							if (IsNoisySkipDirectoryName(dirNameLow) || fullSubLow.Contains("antigravity\\brain")) continue;

							if (MatchesSystemDlcKeyword(dirNameLow) || dirNameLow == "safemod")
							{
								hits.Add("⛔ [5.01 - Скрытая папка SystemDLC]: " + subDirs[i]);
								InspectFolderContentsBounded(subDirs[i], hits, ref scanned, 30);
							}
							if (depth == 0 && (dirNameLow == "appdata" || dirNameLow == "application data" || dirNameLow == "local settings")) continue;
							queue.Enqueue(new KeyValuePair<string, int>(subDirs[i], depth + 1));
						}
					}
					catch { }
				}
			}
		}

		private static void InspectFolderContentsBounded(string dirPath, List<string> hits, ref int scanned, int maxFiles)
		{
			try
			{
				string[] files = Directory.GetFiles(dirPath, "*", SearchOption.TopDirectoryOnly);
				int cap = Math.Min(files.Length, maxFiles);
				for (int i = 0; i < cap; i++)
				{
					scanned++;
					string ext = Path.GetExtension(files[i]).ToLowerInvariant();
					if (ext == ".exe" || ext == ".dll" || ext == ".jar" || ext == ".zip" || ext == ".cfg" || ext == ".json")
					{
						InspectSingleBinaryOrJarForSystemDlc(files[i], "SystemDLC Dir", hits, ref scanned);
					}
				}
			}
			catch { }
		}

		private static void ScanSystemDlcConfigFoldersAndFiles(
			List<string> instances,
			string customDirOrFile,
			string appData,
			string localAppData,
			string userProfile,
			List<string> hits,
			ref int scanned)
		{
			HashSet<string> cfgDirsToCheck = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			for (int i = 0; i < instances.Count; i++)
			{
				string inst = instances[i];
				if (string.IsNullOrEmpty(inst)) continue;
				cfgDirsToCheck.Add(Path.Combine(inst, "system"));
				cfgDirsToCheck.Add(Path.Combine(inst, "systemdlc"));
				cfgDirsToCheck.Add(Path.Combine(inst, ".systemdlc"));
				cfgDirsToCheck.Add(Path.Combine(inst, "systemclient"));
				cfgDirsToCheck.Add(Path.Combine(inst, ".systemclient"));
				cfgDirsToCheck.Add(Path.Combine(inst, "config"));
			}

			string[] roots = new string[]
			{
				appData, localAppData,
				Path.Combine(userProfile, "Downloads"),
				Path.Combine(userProfile, "Desktop"),
				Path.Combine(userProfile, "Documents")
			};
			for (int r = 0; r < roots.Length; r++)
			{
				if (string.IsNullOrEmpty(roots[r])) continue;
				cfgDirsToCheck.Add(Path.Combine(roots[r], "system"));
				cfgDirsToCheck.Add(Path.Combine(roots[r], "systemdlc"));
				cfgDirsToCheck.Add(Path.Combine(roots[r], "systemclient"));
				cfgDirsToCheck.Add(roots[r]);
			}
			if (!string.IsNullOrEmpty(customDirOrFile) && Directory.Exists(customDirOrFile))
			{
				cfgDirsToCheck.Add(customDirOrFile);
				cfgDirsToCheck.Add(Path.Combine(customDirOrFile, "system"));
				cfgDirsToCheck.Add(Path.Combine(customDirOrFile, "config"));
			}

			foreach (string dir in cfgDirsToCheck)
			{
				if (!Directory.Exists(dir)) continue;
				string dirNameLow = Path.GetFileName(dir.TrimEnd('\\')).ToLowerInvariant();
				bool isSysSubfolder = dirNameLow == "system" || dirNameLow == "systemdlc" ||
					dirNameLow == ".systemdlc" || dirNameLow == "systemclient" || dirNameLow == ".systemclient";

				if (dirNameLow == "systemdlc" || dirNameLow == ".systemdlc" || dirNameLow == "systemclient" || dirNameLow == ".systemclient")
				{
					hits.Add("⛔ [5.01 - Папка конфигов SystemDLC]: " + dir);
				}

				try
				{
					string[] files = Directory.GetFiles(dir, "*", SearchOption.TopDirectoryOnly);
					int cap = Math.Min(files.Length, 100);
					for (int i = 0; i < cap; i++)
					{
						scanned++;
						string fnLow = Path.GetFileName(files[i]).ToLowerInvariant();
						if (fnLow.Contains("mccheatchecker") || fnLow.Contains("verify_phase")) continue;
						string ext = Path.GetExtension(fnLow);
						if (ext != ".cfg" && ext != ".json" && ext != ".txt" && ext != ".ini" && ext != ".yml") continue;

						bool relevantName = isSysSubfolder || fnLow == "system.cfg" || fnLow == "safemod.cfg" ||
							fnLow == "safemod.json" || fnLow.StartsWith("system") || fnLow.Contains("safemod");
						if (!relevantName) continue;

						string txt = ReadBoundedText(files[i], 512 * 1024);
						InspectConfigTextForSystemDlc(files[i], txt, isSysSubfolder, hits);
					}
				}
				catch { }
			}
		}

		private static void InspectConfigTextForSystemDlc(string filePath, string rawText, bool insideSystemFolder, List<string> hits)
		{
			if (string.IsNullOrEmpty(filePath)) return;
			string fnLow = Path.GetFileName(filePath).ToLowerInvariant();
			string low = (rawText ?? "").ToLowerInvariant();
			string safeHit = FindSystemDlcHitWithContextFilter(low);
			if (!string.IsNullOrEmpty(safeHit))
			{
				hits.Add(string.Format("⛔ [5.01 - Конфиг SystemDLC]: {0} (маркер: {1})", filePath, safeHit));
				return;
			}
			if (fnLow == "safemod.cfg" || fnLow == "safemod.json")
			{
				hits.Add("⛔ [5.01 - Конфиг SafeMod / Argon]: " + filePath);
				return;
			}
			string combo = FindSafeModOrArgonCombo(low);
			if (!string.IsNullOrEmpty(combo))
			{
				hits.Add(string.Format("⛔ [5.01 - Конфиг модулей SafeMod / Argon]: {0} ({1})", filePath, combo));
				return;
			}
			string pathLow = filePath.Replace('/', '\\').ToLowerInvariant();
			if (insideSystemFolder && fnLow == "system.cfg" && pathLow.Contains("minecraft"))
			{
				hits.Add("⛔ [5.01 - Конфиг SystemDLC (system\\system.cfg в Minecraft)]: " + filePath);
			}
		}

		private static void InspectSingleBinaryOrJarForSystemDlc(
			string filePath,
			string sourceTag,
			List<string> hits,
			ref int scanned)
		{
			if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return;
			scanned++;
			string lowerPath = filePath.Replace('/', '\\').ToLowerInvariant();
			string lowerName = Path.GetFileName(lowerPath);
			if (lowerPath.Contains("mccheatchecker") || lowerPath.Contains("screenshare") ||
				lowerPath.Contains("verify_phase") || lowerPath.Contains("antigravity\\brain") ||
				lowerPath.Contains(@"\windows\") || lowerPath.Contains(@"\program files\") ||
				lowerPath.Contains(@"\program files (x86)\") || lowerPath.Contains(@"\programs\antigravity\") ||
				CheatDatabases.IsWhitelistedPath(lowerPath))
			{
				return;
			}

			string ext = Path.GetExtension(lowerName);
			if (ext == ".cfg" || ext == ".json")
			{
				bool inSys = lowerPath.Contains("\\system\\") || lowerPath.Contains("\\systemdlc\\") || lowerPath.Contains("\\systemclient\\");
				string cfgTxt = ReadBoundedText(filePath, 512 * 1024);
				InspectConfigTextForSystemDlc(filePath, cfgTxt, inSys, hits);
				return;
			}

			if (ext == ".jar")
			{
				try
				{
					using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
					{
						InspectJarStreamForSystemDlc(fs, filePath, Path.GetFileName(filePath), sourceTag, hits, ref scanned);
					}
				}
				catch { }
				return;
			}

			if (ext == ".zip")
			{
				InspectZipArchiveForSystemDlc(filePath, sourceTag, hits, ref scanned);
				return;
			}

			if (ext == ".exe" || ext == ".dll")
			{
				if (ext == ".dll" && ProcessMemoryScanner.IsLegitimateMinecraftNativeDll(lowerName, lowerPath)) return;
				if (HighLevelLuytenHxdEngine.IsFileAuthenticodeSigned(filePath)) return;

				try
				{
					long len = new FileInfo(filePath).Length;
					if (len < 16 || len > 80L * 1024L * 1024L) return;
					byte[] raw = ReadHeadAndTailBytes(filePath, 12 * 1024 * 1024, 4 * 1024 * 1024);
					if (raw == null || raw.Length == 0) return;

					string aLow = HighLevelLuytenHxdEngine.DecodeAsciiPrintableAndNullSpaced(raw).ToLowerInvariant();
					string hit = FindSystemDlcHitWithContextFilter(aLow) ?? FindSafeModBinaryMarker(aLow);
					if (string.IsNullOrEmpty(hit))
					{
						string uLow = HighLevelLuytenHxdEngine.DecodeUtf16LeSafe(raw).ToLowerInvariant();
						hit = FindSystemDlcHitWithContextFilter(uLow) ?? FindSafeModBinaryMarker(uLow);
					}
					if (!string.IsNullOrEmpty(hit))
					{
						hits.Add(string.Format("⛔ [5.01 - Переименованный/скрытый PE SystemDLC ({0})]: {1} (сигнатура: {2})", sourceTag, filePath, hit));
					}
				}
				catch { }
			}
		}

		private static void InspectJarStreamForSystemDlc(
			Stream jarStream,
			string displayPath,
			string fileName,
			string sourceTag,
			List<string> hits,
			ref int scanned)
		{
			using (ZipArchive zip = new ZipArchive(jarStream, ZipArchiveMode.Read, true))
			{
				int classCount = 0;
				int rawClassCount = 0;
				bool hasRealOptPackage = false;
				bool hasSafeModCp = false;
				string modId = "";
				List<string> unexpectedDlls = new List<string>();
				HashSet<string> cheatCoSignals = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

				foreach (ZipArchiveEntry entry in zip.Entries)
				{
					string rawName = entry.FullName ?? "";
					string ep = rawName.ToLowerInvariant();
					if (ep.EndsWith(".class")) rawClassCount++;
					if (ep.StartsWith("net/caffeinemc/") || ep.StartsWith("me/jellysquid/") ||
						ep.StartsWith("net/irisshaders/") || ep.StartsWith("net/coderbot/"))
					{
						hasRealOptPackage = true;
					}
					if (ep.EndsWith(".dll"))
					{
						string dllName = Path.GetFileName(ep);
						if (!ProcessMemoryScanner.IsLegitimateMinecraftNativeDll(dllName, rawName))
						{
							unexpectedDlls.Add(rawName);
						}
					}

					string pkgHit = FindMatchedSystemDlcMarker(ep);
					if (!string.IsNullOrEmpty(pkgHit) || ep.Contains("/safemod/") || ep.StartsWith("safemod/"))
					{
						hits.Add(string.Format("⛔ [5.01 - SystemDLC внутри JAR ({0})]: {1} -> {2}", sourceTag, displayPath, rawName));
						return;
					}

					if (ep == "fabric.mod.json" || ep == "meta-inf/mods.toml" || ep == "mcmod.info" || ep.EndsWith(".mixins.json"))
					{
						string meta = HighLevelLuytenHxdEngine.ReadZipEntryText(entry, 128 * 1024);
						if (ep == "fabric.mod.json")
						{
							Match mId = ModIdJsonRegex.Match(meta);
							if (mId.Success) modId = mId.Groups[1].Value.Trim().ToLowerInvariant();
						}
						else if (ep == "meta-inf/mods.toml")
						{
							Match mId = TomlModIdRegex.Match(meta);
							if (mId.Success) modId = mId.Groups[1].Value.Trim().ToLowerInvariant();
						}
						string metaLow = meta.ToLowerInvariant();
						if (modId == "safemod")
						{
							hits.Add(string.Format("⛔ [5.01 - SafeMod в метаданных JAR ({0})]: {1}", sourceTag, displayPath));
							return;
						}
						string mHit = FindSystemDlcHitWithContextFilter(metaLow);
						if (!string.IsNullOrEmpty(mHit))
						{
							hits.Add(string.Format("⛔ [5.01 - SystemDLC метаданные в JAR ({0})]: {1} [{2}: {3}]", sourceTag, displayPath, rawName, mHit));
							return;
						}
					}
					else if (ep.EndsWith(".class") && entry.Length > 0 && entry.Length < 1024 * 1024 && classCount < 1500)
					{
						classCount++;
						byte[] cb = HighLevelLuytenHxdEngine.ReadZipEntryBytes(entry, 512 * 1024);
						List<string> cp = HighLevelLuytenHxdEngine.ExtractClassConstantPoolAndText(cb);
						for (int c = 0; c < cp.Count; c++)
						{
							string cpLow = cp[c].ToLowerInvariant();
							string cpHit = FindSystemDlcHitWithContextFilter(cpLow);
							if (!string.IsNullOrEmpty(cpHit))
							{
								hits.Add(string.Format("⛔ [5.01 - SystemDLC в классе JAR ({0})]: {1} -> {2} ({3})", sourceTag, fileName, rawName, cpHit));
								return;
							}
							if (HighLevelLuytenHxdEngine.ContainsWordToken(cpLow, "safemod") && !cpLow.Contains("safemode") && !cpLow.Contains("safeboot"))
							{
								hasSafeModCp = true;
							}
							CollectCheatCoSignals(cpLow, cheatCoSignals);
						}
					}
				}

				if (hasSafeModCp && cheatCoSignals.Count > 0)
				{
					hits.Add(string.Format("⛔ [5.01 - SafeMod + чит-модули в JAR ({0})]: {1}", sourceTag, fileName));
				}
				if (unexpectedDlls.Count > 0)
				{
					hits.Add(string.Format("⛔ [5.01 - Встроенная неизвестная DLL в JAR ({0})]: {1} -> {2}", sourceTag, displayPath, unexpectedDlls[0]));
				}
				if (IsSpoofedOptimizationJar(fileName, modId, rawClassCount, hasRealOptPackage))
				{
					hits.Add(string.Format("⛔ [5.01 - Поддельный мод оптимизации (отсутствуют реальные пакеты)]: {0}", displayPath));
				}
			}
		}

		private static void InspectZipArchiveForSystemDlc(string zipPath, string sourceTag, List<string> hits, ref int scanned)
		{
			try
			{
				FileInfo zfi = new FileInfo(zipPath);
				if (zfi.Length <= 0 || zfi.Length > 60L * 1024L * 1024L) return;

				using (ZipArchive zip = ZipFile.OpenRead(zipPath))
				{
					int inspected = 0;
					foreach (ZipArchiveEntry entry in zip.Entries)
					{
						if (inspected >= 80) break;
						string rawName = entry.FullName ?? "";
						string ep = rawName.ToLowerInvariant();
						string nameHit = FindMatchedSystemDlcMarker(ep);
						if (!string.IsNullOrEmpty(nameHit) || ep.EndsWith("/safemod.cfg") || ep == "safemod.cfg")
						{
							hits.Add(string.Format("⛔ [5.01 - SystemDLC внутри ZIP-архива ({0})]: {1} -> {2}", sourceTag, zipPath, rawName));
							return;
						}

						string eExt = Path.GetExtension(ep);
						if (eExt == ".jar" && entry.Length > 0 && entry.Length <= 30L * 1024L * 1024L)
						{
							inspected++;
							scanned++;
							using (Stream es = entry.Open())
							{
								using (MemoryStream ms = new MemoryStream())
								{
									CopyStreamBounded(es, ms, 30 * 1024 * 1024);
									ms.Position = 0;
									InspectJarStreamForSystemDlc(ms, zipPath + "::" + rawName, Path.GetFileName(rawName), "ZIP->" + sourceTag, hits, ref scanned);
								}
							}
						}
						else if ((eExt == ".cfg" || eExt == ".json" || eExt == ".txt") && entry.Length > 0 && entry.Length <= 512 * 1024)
						{
							inspected++;
							scanned++;
							string txt = HighLevelLuytenHxdEngine.ReadZipEntryText(entry, 512 * 1024);
							bool isSysDir = ep.Contains("/system/") || ep.StartsWith("system/") || ep.Contains("systemdlc") || ep.Contains("systemclient");
							InspectConfigTextForSystemDlc(zipPath + "::" + rawName, txt, isSysDir, hits);
						}
						else if ((eExt == ".exe" || eExt == ".dll") && entry.Length >= 64 && entry.Length <= 25L * 1024L * 1024L)
						{
							if (eExt == ".dll" && ProcessMemoryScanner.IsLegitimateMinecraftNativeDll(Path.GetFileName(ep), rawName)) continue;
							inspected++;
							scanned++;
							using (Stream es = entry.Open())
							{
								using (MemoryStream ms = new MemoryStream())
								{
									CopyStreamBounded(es, ms, 12 * 1024 * 1024);
									byte[] raw = ms.ToArray();
									string aLow = HighLevelLuytenHxdEngine.DecodeAsciiPrintableAndNullSpaced(raw).ToLowerInvariant();
									string hit = FindSystemDlcHitWithContextFilter(aLow) ?? FindSafeModBinaryMarker(aLow);
									if (string.IsNullOrEmpty(hit))
									{
										string uLow = HighLevelLuytenHxdEngine.DecodeUtf16LeSafe(raw).ToLowerInvariant();
										hit = FindSystemDlcHitWithContextFilter(uLow) ?? FindSafeModBinaryMarker(uLow);
									}
									if (!string.IsNullOrEmpty(hit))
									{
										hits.Add(string.Format("⛔ [5.01 - PE SystemDLC внутри ZIP-архива ({0})]: {1} -> {2} ({3})", sourceTag, zipPath, rawName, hit));
										return;
									}
								}
							}
						}
					}
				}
			}
			catch { }
		}

		private static void ScanExtendedWindowsSystemDlcArtifacts(
			string appData,
			string localAppData,
			List<string> hits,
			ref int scanned)
		{
			// A. BAM (Background Activity Moderator)
			string[] bamPaths = new string[]
			{
				@"SYSTEM\CurrentControlSet\Services\bam\State\UserSettings",
				@"SYSTEM\CurrentControlSet\Services\bam\UserSettings"
			};
			for (int b = 0; b < bamPaths.Length; b++)
			{
				try
				{
					using (RegistryKey root = Registry.LocalMachine.OpenSubKey(bamPaths[b]))
					{
						if (root == null) continue;
						string[] sids = root.GetSubKeyNames();
						for (int s = 0; s < sids.Length; s++)
						{
							try
							{
								using (RegistryKey sk = root.OpenSubKey(sids[s]))
								{
									if (sk == null) continue;
									string[] vals = sk.GetValueNames();
									for (int v = 0; v < vals.Length; v++)
									{
										scanned++;
										string vnLow = (vals[v] ?? "").ToLowerInvariant();
										if (IsExcludedArtifactPath(vnLow)) continue;
										string hit = FindMatchedSystemDlcMarker(vnLow);
										if (!string.IsNullOrEmpty(hit) || IsStrictSafeModExeName(Path.GetFileName(vnLow)))
										{
											hits.Add("⛔ [5.01 / 5.08 - SystemDLC в BAM]: " + vals[v]);
										}
									}
								}
							}
							catch { }
						}
					}
				}
				catch { }
			}

			// B. ShimCache (AppCompatCache)
			try
			{
				string cacheValName = SysDlcArtifactPaths.Length > 3 ? SysDlcArtifactPaths[3] : "";
				if (!string.IsNullOrEmpty(cacheValName))
				{
					using (RegistryKey smKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\AppCompatCache"))
					{
						if (smKey != null)
						{
							byte[] raw = smKey.GetValue(cacheValName) as byte[];
							if (raw != null && raw.Length > 0)
							{
								scanned++;
								int take = Math.Min(raw.Length, 6 * 1024 * 1024);
								if (take < raw.Length) Array.Resize(ref raw, take);
								string uLow = HighLevelLuytenHxdEngine.DecodeUtf16LeSafe(raw).ToLowerInvariant();
								string aLow = HighLevelLuytenHxdEngine.DecodeAsciiPrintableAndNullSpaced(raw).ToLowerInvariant();
								string hit = FindSystemDlcHitWithContextFilter(uLow) ?? FindSystemDlcHitWithContextFilter(aLow) ??
									FindSafeModPathHitWithFilter(uLow);
								if (!string.IsNullOrEmpty(hit))
								{
									hits.Add("⛔ [5.01 / 5.08 - SystemDLC в ShimCache]: " + hit);
								}
							}
						}
					}
				}
			}
			catch { }

			// C. PCA (Program Compatibility Assistant Store & Persisted)
			string[] pcaKeys = new string[]
			{
				@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Compatibility Assistant\Store",
				@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Compatibility Assistant\Persisted"
			};
			for (int p = 0; p < pcaKeys.Length; p++)
			{
				try
				{
					using (RegistryKey pk = Registry.CurrentUser.OpenSubKey(pcaKeys[p]))
					{
						if (pk == null) continue;
						string[] vals = pk.GetValueNames();
						for (int v = 0; v < vals.Length; v++)
						{
							scanned++;
							string vnLow = (vals[v] ?? "").ToLowerInvariant();
							if (IsExcludedArtifactPath(vnLow)) continue;
							if (MatchesSystemDlcKeyword(vnLow) || IsStrictSafeModExeName(Path.GetFileName(vnLow)))
							{
								hits.Add("⛔ [5.01 / 5.08 - SystemDLC в PCA]: " + vals[v]);
							}
						}
					}
				}
				catch { }
			}

			// D. UserAssist (ROT13)
			try
			{
				string uaFolder = SysDlcArtifactPaths.Length > 4 ? SysDlcArtifactPaths[4] : "";
				if (!string.IsNullOrEmpty(uaFolder))
				{
					using (RegistryKey uaRoot = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\" + uaFolder))
					{
						if (uaRoot != null)
						{
							string[] guids = uaRoot.GetSubKeyNames();
							for (int g = 0; g < guids.Length; g++)
							{
								try
								{
									using (RegistryKey cnt = uaRoot.OpenSubKey(guids[g] + @"\Count"))
									{
										if (cnt == null) continue;
										string[] vals = cnt.GetValueNames();
										for (int v = 0; v < vals.Length; v++)
										{
											scanned++;
											string decoded = DecodeRot13(vals[v]);
											string decLow = decoded.ToLowerInvariant();
											if (IsExcludedArtifactPath(decLow)) continue;
											if (MatchesSystemDlcKeyword(decLow) || IsStrictSafeModExeName(Path.GetFileName(decLow)))
											{
												hits.Add("⛔ [5.01 / 5.08 - SystemDLC в UserAssist]: " + decoded);
											}
										}
									}
								}
								catch { }
							}
						}
					}
				}
			}
			catch { }

			// E. Recycle Bin ($I* metadata files)
			try
			{
				DriveInfo[] drives = DriveInfo.GetDrives();
				for (int d = 0; d < drives.Length; d++)
				{
					if (!drives[d].IsReady || drives[d].DriveType != DriveType.Fixed) continue;
					string rbRoot = Path.Combine(drives[d].RootDirectory.FullName, "$Recycle.Bin");
					if (!Directory.Exists(rbRoot)) continue;
					string[] sidDirs = Directory.GetDirectories(rbRoot);
					for (int s = 0; s < sidDirs.Length; s++)
					{
						try
						{
							string[] metaFiles = Directory.GetFiles(sidDirs[s], "$I*", SearchOption.TopDirectoryOnly);
							int cap = Math.Min(metaFiles.Length, 150);
							for (int m = 0; m < cap; m++)
							{
								scanned++;
								byte[] raw = ReadBoundedBytes(metaFiles[m], 4096);
								if (raw == null || raw.Length < 28) continue;
								string delPath = HighLevelLuytenHxdEngine.DecodeUtf16LeSafe(raw);
								string delLow = delPath.ToLowerInvariant();
								if (IsExcludedArtifactPath(delLow)) continue;
								string hit = FindMatchedSystemDlcMarker(delLow);
								if (!string.IsNullOrEmpty(hit) || IsStrictSafeModExeName(Path.GetFileName(delLow)) ||
									delLow.Contains("safemod.cfg") || delLow.Contains("safemod.json"))
								{
									hits.Add("⛔ [5.01 / 5.08 - Удалённый файл SystemDLC в Корзине]: " + ExtractCleanUrlSnippet(delPath, 0, 120));
								}
							}
						}
						catch { }
					}
				}
			}
			catch { }

			// F. Windows Notifications & Clipboard History
			try
			{
				if (SysDlcArtifactPaths.Length > 1)
				{
					string wpnPath = Path.Combine(localAppData, @"Microsoft\Windows\Notifications\" + SysDlcArtifactPaths[0]);
					if (File.Exists(wpnPath))
					{
						scanned++;
						string wpnTxt = ReadMixedSqlOrBinaryText(wpnPath, 10 * 1024 * 1024);
						string wpnHit = FindBrowserUrlOrMarketplaceHit(wpnTxt, false) ?? FindSafeModComboSnippet(wpnTxt);
						if (!string.IsNullOrEmpty(wpnHit))
						{
							hits.Add("⛔ [5.01 - SystemDLC в уведомлениях Windows]: " + wpnHit);
						}
					}

					string clipPath = Path.Combine(localAppData, @"Microsoft\Windows\Clipboard\" + SysDlcArtifactPaths[1]);
					if (File.Exists(clipPath))
					{
						scanned++;
						string clipTxt = ReadMixedSqlOrBinaryText(clipPath, 8 * 1024 * 1024);
						string clipHit = FindBrowserUrlOrMarketplaceHit(clipTxt, false) ?? FindSafeModComboSnippet(clipTxt);
						if (!string.IsNullOrEmpty(clipHit))
						{
							hits.Add("⛔ [5.01 - SystemDLC в истории буфера обмена Windows]: " + clipHit);
						}
					}
				}
			}
			catch { }

			// G. Discord LevelDB
			try
			{
				if (SysDlcArtifactPaths.Length > 2 && !string.IsNullOrEmpty(appData))
				{
					string[] discordFlavors = new string[] { "discord", "discordcanary", "discordptb" };
					for (int f = 0; f < discordFlavors.Length; f++)
					{
						string ldbDir = Path.Combine(appData, discordFlavors[f] + "\\" + SysDlcArtifactPaths[2]);
						if (!Directory.Exists(ldbDir)) continue;
						string[] files = Directory.GetFiles(ldbDir, "*", SearchOption.TopDirectoryOnly);
						int cap = Math.Min(files.Length, 35);
						for (int i = 0; i < cap; i++)
						{
							string ext = Path.GetExtension(files[i]).ToLowerInvariant();
							if (ext != ".ldb" && ext != ".log") continue;
							scanned++;
							string dbTxt = WorldSeedAndChunkbaseForensicsViewerForm.ReadHistoryBounded(files[i], 4 * 1024 * 1024, Encoding.ASCII);
							if (string.IsNullOrEmpty(dbTxt)) continue;
							string dcHit = FindBrowserUrlOrMarketplaceHit(dbTxt, false);
							if (!string.IsNullOrEmpty(dcHit))
							{
								hits.Add(string.Format("⛔ [5.01 - SystemDLC в Discord ({0})]: {1}", discordFlavors[f], dcHit));
								break;
							}
						}
					}
				}
			}
			catch { }
		}

		private static bool IsExcludedArtifactPath(string low)
		{
			return string.IsNullOrEmpty(low) || low.Contains("mccheatchecker") ||
				low.Contains("screenshare") || low.Contains("verify_phase") ||
				low.Contains("antigravity\\brain") || low.Contains("safemode") || low.Contains("safeboot");
		}

		private static bool IsStrictSafeModExeName(string fnLow)
		{
			if (string.IsNullOrEmpty(fnLow)) return false;
			if (fnLow.Contains("safemode") || fnLow.Contains("safeboot")) return false;
			return HighLevelLuytenHxdEngine.ContainsWordToken(fnLow, "safemod");
		}

		private static string FindSafeModBinaryMarker(string low)
		{
			if (string.IsNullOrEmpty(low) || !HighLevelLuytenHxdEngine.ContainsWordToken(low, "safemod")) return null;
			if (low.Contains("safemode") || low.Contains("safeboot") || low.Contains("bcdedit") || low.Contains("winload")) return null;
			if (low.Contains("selfdestruct") || low.Contains("delroot") || low.Contains("killaura") ||
				low.Contains("autocrystal") || low.Contains("targethud") || low.Contains("systemdlc"))
			{
				return "safemod+cheat";
			}
			return null;
		}

		private static string FindSafeModPathHitWithFilter(string low)
		{
			if (string.IsNullOrEmpty(low)) return null;
			int idx = 0;
			while ((idx = low.IndexOf("safemod", idx, StringComparison.Ordinal)) >= 0)
			{
				string ctx = ExtractCleanUrlSnippet(low, idx, 80).ToLowerInvariant();
				if (!IsExcludedArtifactPath(ctx) &&
					(ctx.Contains("safemod.exe") || ctx.Contains("\\safemod\\") || ctx.Contains("safemod.jar") || ctx.Contains("safemod.cfg")))
				{
					return ctx;
				}
				idx += 7;
			}
			return null;
		}

		private static string FindSafeModComboSnippet(string text)
		{
			if (string.IsNullOrEmpty(text)) return null;
			string low = text.ToLowerInvariant();
			int idx = 0;
			while ((idx = low.IndexOf("safemod", idx, StringComparison.Ordinal)) >= 0)
			{
				string ctx = ExtractCleanUrlSnippet(text, idx, 100);
				string ctxLow = ctx.ToLowerInvariant();
				if (!IsExcludedArtifactPath(ctxLow) && HighLevelLuytenHxdEngine.ContainsWordToken(ctxLow, "safemod") &&
					!string.IsNullOrEmpty(FindSafeModOrArgonCombo(ctxLow)))
				{
					return ctx;
				}
				idx += 7;
			}
			return null;
		}

		private static void CollectCheatCoSignals(string cpLow, HashSet<string> coSignals)
		{
			if (HighLevelLuytenHxdEngine.ContainsWordToken(cpLow, "selfdestruct")) coSignals.Add("SelfDestruct");
			if (HighLevelLuytenHxdEngine.ContainsWordToken(cpLow, "delroot")) coSignals.Add("DelRoot");
			if (HighLevelLuytenHxdEngine.ContainsWordToken(cpLow, "killaura")) coSignals.Add("KillAura");
			if (HighLevelLuytenHxdEngine.ContainsWordToken(cpLow, "autocrystal")) coSignals.Add("AutoCrystal");
			if (HighLevelLuytenHxdEngine.ContainsWordToken(cpLow, "triggerbot")) coSignals.Add("TriggerBot");
			if (HighLevelLuytenHxdEngine.ContainsWordToken(cpLow, "aimassist")) coSignals.Add("AimAssist");
			if (HighLevelLuytenHxdEngine.ContainsWordToken(cpLow, "targethud")) coSignals.Add("TargetHUD");
			if (HighLevelLuytenHxdEngine.ContainsWordToken(cpLow, "torohealth")) coSignals.Add("ToroHealth");
		}

		private static string FindSafeModOrArgonCombo(string low)
		{
			if (string.IsNullOrEmpty(low)) return null;
			HashSet<string> hits = new HashSet<string>(StringComparer.Ordinal);
			if (HighLevelLuytenHxdEngine.ContainsWordToken(low, "safemod") && !low.Contains("safemode") && !low.Contains("safeboot")) hits.Add("SafeMod");
			if (HighLevelLuytenHxdEngine.ContainsWordToken(low, "selfdestruct")) hits.Add("SelfDestruct");
			if (HighLevelLuytenHxdEngine.ContainsWordToken(low, "delroot")) hits.Add("DelRoot");
			if (HighLevelLuytenHxdEngine.ContainsWordToken(low, "killaura")) hits.Add("KillAura");
			if (HighLevelLuytenHxdEngine.ContainsWordToken(low, "autocrystal")) hits.Add("AutoCrystal");
			if (HighLevelLuytenHxdEngine.ContainsWordToken(low, "triggerbot")) hits.Add("TriggerBot");
			if (HighLevelLuytenHxdEngine.ContainsWordToken(low, "aimassist")) hits.Add("AimAssist");
			if (HighLevelLuytenHxdEngine.ContainsWordToken(low, "targethud")) hits.Add("TargetHUD");
			if (HighLevelLuytenHxdEngine.ContainsWordToken(low, "hudeditor")) hits.Add("HudEditor");
			if (hits.Count >= 2)
			{
				return string.Join(" + ", new List<string>(hits).ToArray());
			}
			return null;
		}

		private static string FindSystemDlcHitWithContextFilter(string lowerText)
		{
			if (string.IsNullOrEmpty(lowerText)) return null;
			for (int i = 0; i < SystemDlcMarkers.Length; i++)
			{
				string m = SystemDlcMarkers[i];
				int idx = 0;
				while ((idx = lowerText.IndexOf(m, idx, StringComparison.Ordinal)) >= 0)
				{
					bool boundaryOk = true;
					if (m == "sysdlc" || m == "systemdlc" || m == "system.dlc" || m == "systemloader" || m == "delroot" || m == "systemclient")
					{
						boundaryOk = IsTokenBoundaryAt(lowerText, idx, m.Length);
					}
					if (boundaryOk)
					{
						string ctx = ExtractCleanUrlSnippet(lowerText, idx, 90).ToLowerInvariant();
						if (!IsExcludedArtifactPath(ctx))
						{
							return m + " (" + ctx + ")";
						}
					}
					idx += m.Length;
				}
			}
			return null;
		}

		private static string FindBrowserUrlOrMarketplaceHit(string rawAsciiOrText, bool requireExplicitDomainForMarket)
		{
			if (string.IsNullOrEmpty(rawAsciiOrText)) return null;
			for (int m = 0; m < SystemDlcBrowserUrlMarkers.Length; m++)
			{
				string marker = SystemDlcBrowserUrlMarkers[m];
				int idx = 0;
				while ((idx = rawAsciiOrText.IndexOf(marker, idx, StringComparison.OrdinalIgnoreCase)) >= 0)
				{
					string ctx = ExtractCleanUrlSnippet(rawAsciiOrText, idx, 95);
					string ctxLow = ctx.ToLowerInvariant();
					if (!ctxLow.Contains("mccheatchecker") && !ctxLow.Contains("screenshare") &&
						!ctxLow.Contains("cheatchecker") && !ctxLow.Contains("verify_phase"))
					{
						return string.Format("'{0}' ({1})", marker, ctx);
					}
					idx += marker.Length;
				}
			}

			string[] marketTokens = new string[] { "funpay", "yougame" };
			for (int m = 0; m < marketTokens.Length; m++)
			{
				string mk = marketTokens[m];
				int idx = 0;
				while ((idx = rawAsciiOrText.IndexOf(mk, idx, StringComparison.OrdinalIgnoreCase)) >= 0)
				{
					string ctx = ExtractCleanUrlSnippet(rawAsciiOrText, idx, 130);
					string ctxLow = ctx.ToLowerInvariant();
					if (!ctxLow.Contains("mccheatchecker") && !ctxLow.Contains("screenshare") &&
						(ctxLow.Contains("systemdlc") || ctxLow.Contains("systemclient") || ctxLow.Contains("delroot")))
					{
						if (!requireExplicitDomainForMarket || ctxLow.Contains("http") || ctxLow.Contains(mk + "."))
						{
							return string.Format("'{0}+systemdlc' ({1})", mk, ctx);
						}
					}
					idx += mk.Length;
				}
			}
			return null;
		}

		private static bool IsTokenBoundaryAt(string text, int start, int len)
		{
			if (start > 0)
			{
				char prev = text[start - 1];
				if (char.IsLetterOrDigit(prev) || prev == '_') return false;
			}
			int end = start + len;
			if (end < text.Length)
			{
				char next = text[end];
				if (char.IsLetterOrDigit(next) || next == '_') return false;
			}
			return true;
		}

		private static bool MatchesSystemDlcKeyword(string lowerText)
		{
			return !string.IsNullOrEmpty(FindMatchedSystemDlcMarker(lowerText));
		}

		private static string FindMatchedSystemDlcMarker(string lowerText)
		{
			if (string.IsNullOrEmpty(lowerText)) return null;
			for (int i = 0; i < SystemDlcMarkers.Length; i++)
			{
				string m = SystemDlcMarkers[i];
				if (m == "sysdlc" || m == "systemdlc" || m == "system.dlc" || m == "systemloader" || m == "delroot" || m == "systemclient")
				{
					if (HighLevelLuytenHxdEngine.ContainsWordToken(lowerText, m)) return m;
				}
				else
				{
					if (lowerText.Contains(m)) return m;
				}
			}
			for (int j = 0; j < AdditionalSystemDlcTokens.Length; j++)
			{
				string t = AdditionalSystemDlcTokens[j];
				if (t == "systemclient" || t == "systemloader" || t == "delroot" || t == "knait" || t == "kna1t")
				{
					if (HighLevelLuytenHxdEngine.ContainsWordToken(lowerText, t)) return t;
				}
				else
				{
					if (lowerText.Contains(t)) return t;
				}
			}
			return null;
		}

		#endregion

				// 8. Minecraft Logs & Crash Reports (knlghtikk & derbsik34)
		private static void InspectMinecraftLogsAndCrashReportsForSystemDlc(List<string> instances, List<string> hits, ref int scanned)
		{
			if (instances == null) return;
			for (int instIdx = 0; instIdx < instances.Count; instIdx++)
			{
				string inst = instances[instIdx];
				if (string.IsNullOrEmpty(inst) || !Directory.Exists(inst)) continue;

				string logsDir = Path.Combine(inst, "logs");
				if (Directory.Exists(logsDir))
				{
					List<string> logFiles = new List<string>();
					string latest = Path.Combine(logsDir, "latest.log");
					if (File.Exists(latest)) logFiles.Add(latest);

					string[] gzLogs = Directory.GetFiles(logsDir, "*.log.gz");
					Array.Sort(gzLogs, delegate(string a, string b) { return File.GetLastWriteTime(b).CompareTo(File.GetLastWriteTime(a)); });
					int take = Math.Min(gzLogs.Length, 15);
					for (int i = 0; i < take; i++) logFiles.Add(gzLogs[i]);

					for (int i = 0; i < logFiles.Count; i++)
					{
						scanned++;
						string text = ReadLogTextBounded(logFiles[i], 4 * 1024 * 1024);
						if (string.IsNullOrEmpty(text)) continue;

						string hit = FindSystemDlcLogHit(text);
						if (!string.IsNullOrEmpty(hit))
						{
							hits.Add(string.Format("⛔ [5.01 - SystemDLC в логе Minecraft (knlghtikk/derbsik34)]: {0} ({1})", Path.GetFileName(logFiles[i]), hit));
						}
					}
				}

				string crashDir = Path.Combine(inst, "crash-reports");
				if (Directory.Exists(crashDir))
				{
					string[] crashes = Directory.GetFiles(crashDir, "crash-*.txt");
					int cap = Math.Min(crashes.Length, 10);
					for (int c = 0; c < cap; c++)
					{
						scanned++;
						string text = ReadBoundedText(crashes[c], 512 * 1024);
						string hit = FindSystemDlcLogHit(text);
						if (!string.IsNullOrEmpty(hit))
						{
							hits.Add(string.Format("⛔ [5.01 - SystemDLC в Crash Report]: {0} ({1})", Path.GetFileName(crashes[c]), hit));
						}
					}
				}

				string[] hsLogs = Directory.GetFiles(inst, "hs_err_pid*.log", SearchOption.TopDirectoryOnly);
				for (int h = 0; h < hsLogs.Length; h++)
				{
					scanned++;
					string text = ReadBoundedText(hsLogs[h], 512 * 1024);
					string hit = FindSystemDlcLogHit(text);
					if (!string.IsNullOrEmpty(hit))
					{
						hits.Add(string.Format("⛔ [5.01 - SystemDLC в HotSpot JVM Crash]: {0} ({1})", Path.GetFileName(hsLogs[h]), hit));
					}
				}
			}
		}

		private static string FindSystemDlcLogHit(string text)
		{
			if (string.IsNullOrEmpty(text)) return null;
			string low = text.ToLowerInvariant();
			if (low.Contains("system.mixins.json") || low.Contains("systemdlc.mixins.json")) return "system.mixins.json";
			if (low.Contains("fun.systemdlc") || low.Contains("ru.systemdlc") || low.Contains("me.systemdlc") || low.Contains("com.systemdlc")) return "systemdlc package";
			if (low.Contains("systemdlc.com") || low.Contains("systemdlc.fun") || low.Contains("systemdlc.su")) return "systemdlc domain";
			if (low.Contains("[systemdlc]") || low.Contains("[systemclient]")) return "[SystemDLC] logger tag";
			if (low.Contains("knait") && (low.Contains("systemdlc") || low.Contains("systemclient") || low.Contains("config"))) return "knait SystemDLC config";
			if (low.Contains("loaded config for systemdlc") || low.Contains("loading systemdlc") || low.Contains("loading systemclient")) return "SystemDLC loader message";
			return null;
		}

		// 9. Process Memory Scanning of javaw.exe / java.exe
		private static void ScanJavawMemoryForSystemDlc(List<string> hits, ref int scanned)
		{
			Process[] procs = Process.GetProcesses();
			for (int p = 0; p < procs.Length; p++)
			{
				try
				{
					string pn = (procs[p].ProcessName ?? "").ToLowerInvariant();
					if (pn != "javaw" && pn != "java") continue;
					scanned++;

					int pid = procs[p].Id;
					IntPtr hProc = OpenProcess(0x0010 /* PROCESS_VM_READ */ | 0x0400 /* PROCESS_QUERY_INFORMATION */, false, pid);
					if (hProc == IntPtr.Zero) continue;

					try
					{
						ulong address = 65536uL;
						int chunksRead = 0;
						byte[] buffer = new byte[65536];
						uint dwLength = (uint)Marshal.SizeOf(typeof(ProcessMemoryScanner.MEMORY_BASIC_INFORMATION64));

						while (address < 0x00007FFFFFFE0000uL && chunksRead < 250)
						{
							ProcessMemoryScanner.MEMORY_BASIC_INFORMATION64 mbi;
							if (ProcessMemoryScanner.VirtualQueryEx(hProc, (IntPtr)(long)address, out mbi, dwLength) == 0)
							{
								break;
							}

							ulong regionSize = mbi.RegionSize;
							if (regionSize == 0) break;

							bool isWritable = (mbi.Protect == 4 || mbi.Protect == 64);
							if (mbi.State == 4096 && isWritable && mbi.Type != 16777216 && regionSize <= 8388608uL)
							{
								int toRead = (int)Math.Min(regionSize, 65536uL);
								IntPtr bytesRead;
								if (ProcessMemoryScanner.ReadProcessMemory(hProc, (IntPtr)(long)address, buffer, toRead, out bytesRead) && bytesRead.ToInt32() > 0)
								{
									chunksRead++;
									int n = bytesRead.ToInt32();
									string a = Encoding.ASCII.GetString(buffer, 0, n).ToLowerInvariant();
									string u = Encoding.Unicode.GetString(buffer, 0, n).ToLowerInvariant();

									string mHit = FindSystemDlcMemoryHit(a) ?? FindSystemDlcMemoryHit(u);
									if (!string.IsNullOrEmpty(mHit))
									{
										hits.Add(string.Format("⛔ [5.01 - SystemDLC в памяти процесса javaw.exe (PID {0})]: {1}", pid, mHit));
										break;
									}
								}
							}

							address += regionSize;
						}
					}
					finally
					{
						CloseHandle(hProc);
					}
				}
				catch { }
			}
		}

		private static string FindSystemDlcMemoryHit(string mem)
		{
			if (string.IsNullOrEmpty(mem)) return null;
			if (mem.Contains("systemdlc.com") || mem.Contains("systemdlc.fun") || mem.Contains("systemdlc.su") || mem.Contains("systemdlc.ru"))
				return "systemdlc domain in RAM";
			if (mem.Contains("fun.systemdlc") || mem.Contains("ru.systemdlc") || mem.Contains("me.systemdlc") || mem.Contains("com.systemdlc"))
				return "systemdlc package in RAM";
			if (mem.Contains("system.mixins.json") || mem.Contains("systemdlc.mixins.json"))
				return "systemdlc mixin in RAM";
			if (mem.Contains("systemclient") && (mem.Contains("cheat") || mem.Contains("client") || mem.Contains("killaura") || mem.Contains("autocrystal") || mem.Contains("targethud")))
				return "systemclient in RAM";
			if (mem.Contains("safemode") && (mem.Contains("systemdlc") || mem.Contains("systemclient") || mem.Contains("delroot")))
				return "SafeMode + SystemDLC in RAM";
			if (mem.Contains("delroot") && (mem.Contains("systemdlc") || mem.Contains("systemclient")))
				return "delroot + SystemDLC in RAM";
			if (mem.Contains("knait") && (mem.Contains("systemdlc") || mem.Contains("systemclient")))
				return "knait SystemDLC config in RAM";
			return null;
		}

		// 10. Telegram Desktop Downloads & Cache
		private static void ScanTelegramDesktopForSystemDlc(string appData, string localAppData, string userProfile, List<string> hits, ref int scanned)
		{
			List<string> tgDirs = new List<string>();
			if (!string.IsNullOrEmpty(userProfile))
			{
				tgDirs.Add(Path.Combine(userProfile, @"Downloads\Telegram Desktop"));
			}
			if (!string.IsNullOrEmpty(appData))
			{
				tgDirs.Add(Path.Combine(appData, @"Telegram Desktop\tdata"));
				tgDirs.Add(Path.Combine(appData, @"Telegram Desktop"));
			}
			if (!string.IsNullOrEmpty(localAppData))
			{
				tgDirs.Add(Path.Combine(localAppData, @"Telegram Desktop"));
			}

			for (int t = 0; t < tgDirs.Count; t++)
			{
				string dir = tgDirs[t];
				if (!Directory.Exists(dir)) continue;

				try
				{
					string[] files = Directory.GetFiles(dir, "*", SearchOption.TopDirectoryOnly);
					int cap = Math.Min(files.Length, 100);
					for (int f = 0; f < cap; f++)
					{
						scanned++;
						string fnLow = Path.GetFileName(files[f]).ToLowerInvariant();
						if (MatchesSystemDlcKeyword(fnLow) || IsStrictSafeModExeName(fnLow) ||
							fnLow.Contains("knait") || fnLow.Contains("systemdlc") || fnLow.Contains("systemclient"))
						{
							hits.Add("⛔ [5.01 / 5.08 - SystemDLC в Telegram Desktop]: " + files[f]);
						}
					}
				}
				catch { }
			}
		}

		// 11. Explorer RunMRU, TypedPaths & ComDlg32
		private static void ScanExplorerRunMruAndOpenSavePidlForSystemDlc(List<string> hits, ref int scanned)
		{
			try
			{
				using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\RunMRU"))
				{
					if (rk != null)
					{
						string[] vals = rk.GetValueNames();
						for (int i = 0; i < vals.Length; i++)
						{
							if (vals[i] == "MRUList") continue;
							scanned++;
							string cmd = (rk.GetValue(vals[i]) as string ?? "").ToLowerInvariant();
							if (IsExcludedArtifactPath(cmd)) continue;
							if (MatchesSystemDlcKeyword(cmd) || cmd.Contains("systemdlc") || cmd.Contains("systemclient") || IsStrictSafeModExeName(Path.GetFileName(cmd)))
							{
								hits.Add("⛔ [5.01 / 5.08 - SystemDLC в RunMRU (Win+R)]: " + cmd.TrimEnd('\\', '1'));
							}
						}
					}
				}
			}
			catch { }

			try
			{
				using (RegistryKey tk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\TypedPaths"))
				{
					if (tk != null)
					{
						string[] vals = tk.GetValueNames();
						for (int i = 0; i < vals.Length; i++)
						{
							scanned++;
							string p = (tk.GetValue(vals[i]) as string ?? "").ToLowerInvariant();
							if (IsExcludedArtifactPath(p)) continue;
							if (MatchesSystemDlcKeyword(p) || p.Contains("systemdlc") || p.Contains("systemclient"))
							{
								hits.Add("⛔ [5.01 / 5.08 - SystemDLC в TypedPaths (Проводник)]: " + p);
							}
						}
					}
				}
			}
			catch { }

			try
			{
				using (RegistryKey ck = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\ComDlg32\OpenSavePidlMRU"))
				{
					if (ck != null)
					{
						string[] subKeys = ck.GetSubKeyNames();
						for (int s = 0; s < subKeys.Length; s++)
						{
							try
							{
								using (RegistryKey extKey = ck.OpenSubKey(subKeys[s]))
								{
									if (extKey == null) continue;
									string[] vals = extKey.GetValueNames();
									for (int v = 0; v < vals.Length; v++)
									{
										if (vals[v] == "MRUListEx") continue;
										scanned++;
										byte[] raw = extKey.GetValue(vals[v]) as byte[];
										if (raw == null || raw.Length == 0) continue;
										string u = HighLevelLuytenHxdEngine.DecodeUtf16LeSafe(raw).ToLowerInvariant();
										string a = HighLevelLuytenHxdEngine.DecodeAsciiPrintableAndNullSpaced(raw).ToLowerInvariant();
										if (MatchesSystemDlcKeyword(u) || MatchesSystemDlcKeyword(a) ||
											u.Contains("systemdlc") || a.Contains("systemdlc") ||
											u.Contains("systemclient") || a.Contains("systemclient"))
										{
											hits.Add("⛔ [5.01 / 5.08 - SystemDLC в диалогах открытия файлов OpenSavePidlMRU]: " + subKeys[s]);
											break;
										}
									}
								}
							}
							catch { }
						}
					}
				}
			}
			catch { }
		}

		// 12. Resourcepacks Disguised Payloads
		private static void ScanDisguisedResourcePacksForSystemDlc(List<string> instances, List<string> hits, ref int scanned)
		{
			if (instances == null) return;
			for (int i = 0; i < instances.Count; i++)
			{
				string inst = instances[i];
				if (string.IsNullOrEmpty(inst) || !Directory.Exists(inst)) continue;
				string rpDir = Path.Combine(inst, "resourcepacks");
				if (!Directory.Exists(rpDir)) continue;

				try
				{
					string[] zips = Directory.GetFiles(rpDir, "*.zip", SearchOption.TopDirectoryOnly);
					int cap = Math.Min(zips.Length, 40);
					for (int z = 0; z < cap; z++)
					{
						scanned++;
						string zipPath = zips[z];
						string fnLow = Path.GetFileName(zipPath).ToLowerInvariant();
						if (MatchesSystemDlcKeyword(fnLow) || fnLow.Contains("systemdlc") || fnLow.Contains("systemclient") || fnLow.Contains("safemod"))
						{
							hits.Add("⛔ [5.01 - SystemDLC ресурспак]: " + zipPath);
							continue;
						}

						try
						{
							using (FileStream fs = new FileStream(zipPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
							{
								using (ZipArchive archive = new ZipArchive(fs, ZipArchiveMode.Read, true))
								{
									foreach (ZipArchiveEntry entry in archive.Entries)
									{
										string eLow = (entry.FullName ?? "").ToLowerInvariant();
										if (eLow.EndsWith(".class") || eLow.EndsWith(".jar") || eLow.EndsWith(".dll"))
										{
											hits.Add(string.Format("⛔ [5.01 - Исполняемый payload внутри ресурспака]: {0} -> {1}", Path.GetFileName(zipPath), entry.FullName));
											break;
										}
										if (eLow.Contains("system.mixins.json") || eLow.Contains("systemdlc") || eLow.Contains("systemclient") ||
											eLow.EndsWith("system.cfg") || eLow.EndsWith("safemod.cfg"))
										{
											hits.Add(string.Format("⛔ [5.01 - Конфиг SystemDLC внутри ресурспака]: {0} -> {1}", Path.GetFileName(zipPath), entry.FullName));
											break;
										}
									}
								}
							}
						}
						catch { }
					}
				}
				catch { }
			}
		}

		// 13. USN Journal & Anti-Wipe Deleted SystemDLC files (Panic/SafeMode detection)
		private static void ScanUsnDeletedTracesForSystemDlc(List<string> hits, ref int scanned)
		{
			try
			{
				DeepUsnJournalScanResult usn = DeepUsnJournalAndAntiWipeEngine.RunScan(false);
				if (usn != null && usn.Anomalies != null)
				{
					for (int i = 0; i < usn.Anomalies.Count; i++)
					{
						scanned++;
						UsnAnomalyItem a = usn.Anomalies[i];
						string sumLow = ((a.Description ?? "") + " " + (a.FullDetails ?? "")).ToLowerInvariant();
						string pathLow = (a.Target ?? "").ToLowerInvariant();
						if (MatchesSystemDlcKeyword(sumLow) || MatchesSystemDlcKeyword(pathLow) ||
							sumLow.Contains("systemdlc") || pathLow.Contains("systemdlc") ||
							sumLow.Contains("systemclient") || pathLow.Contains("systemclient") ||
							sumLow.Contains("safemod") || pathLow.Contains("safemod"))
						{
							hits.Add(string.Format("⛔ [5.08 - Удаление SystemDLC в USN Journal (Anti-Wipe / SafeMode)]: {0} ({1})", a.Target, a.Description));
						}
					}
				}
			}
			catch { }
		}

		#region 2. Health Indicators & Enemy HUD Detector (Atlantis 5.05)

		private static void RunHealthIndicatorAudit(
			string customModsDir,
			string customBinaryFile,
			List<string> hits,
			ref int scanned)
		{
			string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			List<string> modJars = HighLevelLuytenHxdEngine.DiscoverAllModJarPaths(customModsDir);

			if (!string.IsNullOrEmpty(customBinaryFile) && File.Exists(customBinaryFile) &&
				customBinaryFile.EndsWith(".jar", StringComparison.OrdinalIgnoreCase) && !modJars.Contains(customBinaryFile))
			{
				modJars.Add(customBinaryFile);
			}

			for (int i = 0; i < modJars.Count; i++)
			{
				InspectJarForHealthIndicator(modJars[i], hits, ref scanned);
			}

			// Multi-launcher config/ & logs/ folders
			List<string> instances = HighLevelLuytenHxdEngine.DiscoverLauncherInstanceDirectories();
			if (!string.IsNullOrEmpty(customModsDir))
			{
				string parent = Path.GetDirectoryName(customModsDir.TrimEnd('\\'));
				if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent) && !instances.Contains(parent))
				{
					instances.Add(parent);
				}
			}

			for (int i = 0; i < instances.Count; i++)
			{
				InspectLauncherConfigsForHealthHud(Path.Combine(instances[i], "config"), hits, ref scanned);
				InspectLauncherLogsForHealthHud(Path.Combine(instances[i], "logs"), hits, ref scanned);
			}

			// Downloads, Desktop (depth 2 for hidden/renamed health indicator JARs), Prefetch
			string[] dropDirs = new string[]
			{
				Path.Combine(userProfile, "Downloads"),
				Path.Combine(userProfile, "Desktop")
			};
			for (int d = 0; d < dropDirs.Length; d++)
			{
				try
				{
					if (!Directory.Exists(dropDirs[d])) continue;
					string[] topFiles = Directory.GetFiles(dropDirs[d], "*.jar", SearchOption.TopDirectoryOnly);
					for (int f = 0; f < topFiles.Length; f++)
					{
						InspectJarForHealthIndicator(topFiles[f], hits, ref scanned);
					}
					string[] subDirs = Directory.GetDirectories(dropDirs[d]);
					for (int s = 0; s < subDirs.Length; s++)
					{
						string subLow = Path.GetFileName(subDirs[s]).ToLowerInvariant();
						if (IsNoisySkipDirectoryName(subLow)) continue;
						try
						{
							string[] subFiles = Directory.GetFiles(subDirs[s], "*.jar", SearchOption.TopDirectoryOnly);
							for (int f = 0; f < subFiles.Length; f++)
							{
								InspectJarForHealthIndicator(subFiles[f], hits, ref scanned);
							}
						}
						catch { }
					}
				}
				catch { }
			}

			try
			{
				string pfDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Prefetch");
				if (Directory.Exists(pfDir))
				{
					string[] pfFiles = Directory.GetFiles(pfDir, "*.pf");
					for (int i = 0; i < pfFiles.Length; i++)
					{
						scanned++;
						string fnLow = Path.GetFileName(pfFiles[i]).ToLowerInvariant();
						string hit = FindHealthIndicatorIdMatch(fnLow, fnLow);
						if (!string.IsNullOrEmpty(hit))
						{
							hits.Add("⛔ [5.05 - Health Indicator в Prefetch]: " + pfFiles[i] + " (маркер: " + hit + ")");
						}
					}
				}
			}
			catch { }

			// Browser History for Modrinth/CurseForge Health Indicator downloads/pages
			try
			{
				List<KeyValuePair<string, string>> targets = WorldSeedAndChunkbaseForensicsViewerForm.GetBrowserHistoryTargets();
				for (int i = 0; i < targets.Count; i++)
				{
					scanned++;
					string text = WorldSeedAndChunkbaseForensicsViewerForm.ReadHistoryBounded(targets[i].Value, 12 * 1024 * 1024, Encoding.ASCII);
					if (string.IsNullOrEmpty(text)) continue;

					for (int u = 0; u < HealthIndicatorBrowserUrls.Length; u++)
					{
						string urlPat = HealthIndicatorBrowserUrls[u];
						int pos = text.IndexOf(urlPat, StringComparison.OrdinalIgnoreCase);
						if (pos >= 0)
						{
							string snip = ExtractCleanUrlSnippet(text, pos, 95);
							string snipLow = snip.ToLowerInvariant();
							if (snipLow.Contains("appleskin") || snipLow.Contains("mccheatchecker") || snipLow.Contains("xaero")) continue;
							hits.Add(string.Format("⛔ [5.05 - Health Indicator в истории браузера {0}]: {1} ({2})", targets[i].Key, urlPat, snip));
							break;
						}
					}
				}
			}
			catch { }
		}

		private static void InspectJarForHealthIndicator(string jarPath, List<string> hits, ref int scanned)
		{
			if (string.IsNullOrEmpty(jarPath) || !File.Exists(jarPath)) return;
			scanned++;

			string fileName = Path.GetFileName(jarPath);
			string fnLow = fileName.ToLowerInvariant();
			bool hasExplicitHealthFileHit = !string.IsNullOrEmpty(FindHealthIndicatorIdMatch(fnLow, fnLow)) || IsStrictNeatJarFileName(fnLow);
			if (hasExplicitHealthFileHit && !IsExcludedBenignModForHealthCheck(fnLow, "", jarPath))
			{
				string fnHit = FindHealthIndicatorIdMatch(fnLow, fnLow);
				hits.Add(string.Format("⛔ [5.05 - Запрещённый Health Indicator мод (Файл)]: {0} (маркер: {1})", jarPath, IsStrictNeatJarFileName(fnLow) ? "neat" : fnHit));
				return;
			}

			try
			{
				using (ZipArchive zip = ZipFile.OpenRead(jarPath))
				{
					string modId = "";
					string modName = "";
					bool hasRealOptPackage = false;
					int rawClassCount = 0;
					List<string> unexpectedDlls = new List<string>();
					List<string> strongPkgHits = new List<string>();
					List<string> genericHealthHits = new List<string>();
					int classChecked = 0;

					foreach (ZipArchiveEntry entry in zip.Entries)
					{
						string ep = (entry.FullName ?? "").ToLowerInvariant();
						if (ep.EndsWith(".class")) rawClassCount++;
						if (ep.StartsWith("net/caffeinemc/") || ep.StartsWith("me/jellysquid/") ||
							ep.StartsWith("net/irisshaders/") || ep.StartsWith("net/coderbot/"))
						{
							hasRealOptPackage = true;
						}
						if (ep.EndsWith(".dll"))
						{
							string dllName = Path.GetFileName(ep);
							if (!ProcessMemoryScanner.IsLegitimateMinecraftNativeDll(dllName, entry.FullName))
							{
								unexpectedDlls.Add(entry.FullName);
							}
						}

						if (ep == "fabric.mod.json")
						{
							string json = HighLevelLuytenHxdEngine.ReadZipEntryText(entry, 128 * 1024);
							Match mId = ModIdJsonRegex.Match(json);
							if (mId.Success) modId = mId.Groups[1].Value.Trim().ToLowerInvariant();
							Match mName = ModNameJsonRegex.Match(json);
							if (mName.Success) modName = mName.Groups[1].Value.Trim().ToLowerInvariant();

							if (modId == "neat" || modName == "neat" ||
								!string.IsNullOrEmpty(FindHealthIndicatorIdMatch(modId, modName)))
							{
								genericHealthHits.Add(string.Format("fabric.mod.json (id={0}, name={1})", modId, modName));
							}
						}
						else if (ep == "meta-inf/mods.toml" || ep == "meta-inf/neoforge.mods.toml" || ep == "mcmod.info")
						{
							string txt = HighLevelLuytenHxdEngine.ReadZipEntryText(entry, 128 * 1024);
							Match mId = TomlModIdRegex.Match(txt);
							if (mId.Success) modId = mId.Groups[1].Value.Trim().ToLowerInvariant();
							if (modId == "neat" || !string.IsNullOrEmpty(FindHealthIndicatorIdMatch(modId, txt.ToLowerInvariant())))
							{
								genericHealthHits.Add(string.Format("манифест {0} (id={1})", entry.FullName, string.IsNullOrEmpty(modId) ? "?" : modId));
							}
						}

						string pkgHit = FindHealthIndicatorPackageMatch(ep);
						if (!string.IsNullOrEmpty(pkgHit))
						{
							strongPkgHits.Add(entry.FullName + " (" + pkgHit + ")");
						}

						if (ep.EndsWith(".class") && entry.Length > 0 && entry.Length < 1024 * 1024 && classChecked < 1200)
						{
							classChecked++;
							byte[] cb = HighLevelLuytenHxdEngine.ReadZipEntryBytes(entry, 512 * 1024);
							List<string> cp = HighLevelLuytenHxdEngine.ExtractClassConstantPoolAndText(cb);
							for (int c = 0; c < cp.Count; c++)
							{
								string tok = cp[c];
								string pkgCpHit = FindHealthIndicatorPackageMatch(tok);
								if (!string.IsNullOrEmpty(pkgCpHit))
								{
									strongPkgHits.Add(entry.FullName + " -> " + pkgCpHit);
									break;
								}
							}
						}
					}

					bool isSpoofedOpt = IsSpoofedOptimizationJar(fileName, modId, rawClassCount, hasRealOptPackage);
					bool verifiedBenign = !isSpoofedOpt && IsExcludedBenignModForHealthCheck(fnLow, modId, jarPath);

					// Spoofed core optimization or hidden ToroHealth/Neat/DamageIndicators inside ANY mod
					if (strongPkgHits.Count > 0 && (!verifiedBenign || isSpoofedOpt || ContainsUnambiguousHealthClass(strongPkgHits)))
					{
						hits.Add(string.Format("⛔ [5.05 - Health Indicator внутри JAR ({0})]: {1} -> {2}",
							isSpoofedOpt ? "ПОДМЕНА ОПТИМИЗАТОРА" : "пакет/CP", fileName, strongPkgHits[0]));
						return;
					}
					if (!verifiedBenign && genericHealthHits.Count > 0)
					{
						hits.Add(string.Format("⛔ [5.05 - Health Indicator в метаданных мода]: {0} ({1})", fileName, genericHealthHits[0]));
					}
					if (isSpoofedOpt)
					{
						hits.Add(string.Format("⛔ [5.01 / 5.05 - Подмена оптимизационного мода ({0})]: отсутствует оригинальный пакет ({1})", fileName, jarPath));
					}
					if (unexpectedDlls.Count > 0)
					{
						hits.Add(string.Format("⛔ [5.01 - Неизвестная встроенная DLL внутри мода]: {0} -> {1}", fileName, unexpectedDlls[0]));
					}
				}
			}
			catch { }
		}

		private static bool IsSpoofedOptimizationJar(string fileName, string modId, int rawClassCount, bool hasRealOptPackage)
		{
			if (hasRealOptPackage || rawClassCount <= 0) return false;
			string fnLow = (fileName ?? "").ToLowerInvariant();
			string idLow = (modId ?? "").ToLowerInvariant();
			if (idLow.Contains("extra") || idLow.Contains("options") || idLow.Contains("compat") || idLow.Contains("addon") || idLow.Contains("fix"))
			{
				if (idLow != "sodium" && idLow != "lithium" && idLow != "iris") return false;
			}
			if (fnLow.Contains("extra") || fnLow.Contains("options") || fnLow.Contains("compat") || fnLow.Contains("addon"))
			{
				if (idLow != "sodium" && idLow != "lithium" && idLow != "iris") return false;
			}
			return idLow == "sodium" || idLow == "lithium" || idLow == "iris" ||
				fnLow == "sodium.jar" || fnLow == "lithium.jar" || fnLow == "iris.jar" ||
				fnLow.StartsWith("sodium-") || fnLow.StartsWith("sodium_") ||
				fnLow.StartsWith("lithium-") || fnLow.StartsWith("lithium_") ||
				fnLow.StartsWith("iris-") || fnLow.StartsWith("iris_");
		}

		private static bool ContainsUnambiguousHealthClass(List<string> hits)
		{
			for (int i = 0; i < hits.Count; i++)
			{
				string low = hits[i].ToLowerInvariant();
				if (low.Contains("torohealth") || low.Contains("damageindicators") || low.Contains("vazkii/neat") ||
					low.Contains("healthbarrenderer") || low.Contains("/torohealth/") || low.Contains("/neat/"))
				{
					return true;
				}
			}
			return false;
		}

		private static void InspectLauncherConfigsForHealthHud(string configDir, List<string> hits, ref int scanned)
		{
			try
			{
				if (!Directory.Exists(configDir)) return;
				string[] files = Directory.GetFiles(configDir, "*", SearchOption.TopDirectoryOnly);
				for (int i = 0; i < files.Length; i++)
				{
					scanned++;
					string fn = Path.GetFileName(files[i]);
					string low = fn.ToLowerInvariant();
					if (low.Contains("appleskin") || low.Contains("xaero") || low.Contains("journeymap") ||
						low.Contains("voxelmap") || low.Contains("statuseffect")) continue;

					if (low == "neat.toml" || low == "neat-client.toml" || low == "neat-common.toml" || low == "neat.cfg")
					{
						hits.Add("⛔ [5.05 - Конфиг мода Neat (Health Bar)]: " + files[i]);
						continue;
					}
					string hit = FindHealthIndicatorIdMatch(low, low);
					if (!string.IsNullOrEmpty(hit))
					{
						hits.Add("⛔ [5.05 - Конфиг Health Indicator мода]: " + files[i] + " (" + hit + ")");
					}
				}
			}
			catch { }
		}

		private static void InspectLauncherLogsForHealthHud(string logsDir, List<string> hits, ref int scanned)
		{
			try
			{
				if (!Directory.Exists(logsDir)) return;
				List<string> logFiles = new List<string>();
				string latest = Path.Combine(logsDir, "latest.log");
				if (File.Exists(latest)) logFiles.Add(latest);

				string[] gzLogs = Directory.GetFiles(logsDir, "*.log.gz");
				Array.Sort(gzLogs, delegate(string a, string b) { return File.GetLastWriteTime(b).CompareTo(File.GetLastWriteTime(a)); });
				int take = Math.Min(gzLogs.Length, 8);
				for (int i = 0; i < take; i++) logFiles.Add(gzLogs[i]);

				for (int i = 0; i < logFiles.Count; i++)
				{
					scanned++;
					string text = ReadLogTextBounded(logFiles[i], 3 * 1024 * 1024);
					if (string.IsNullOrEmpty(text)) continue;

					string[] lines = text.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
					for (int l = 0; l < lines.Length; l++)
					{
						string line = lines[l];
						if (line.Length > 500) continue;
						string low = line.ToLowerInvariant();
						if (!low.Contains("mod") && !low.Contains("loading") && !low.Contains("loaded") && !low.Contains("fabricloader")) continue;
						if (low.Contains("appleskin") || low.Contains("statuseffect")) continue;

						if (low.Contains("vazkii") && HighLevelLuytenHxdEngine.ContainsWordToken(low, "neat"))
						{
							hits.Add("⛔ [5.05 - Neat (Health Bar) в логе MC]: " + Path.GetFileName(logFiles[i]));
							break;
						}
						string hit = FindHealthIndicatorIdMatch(low, low);
						if (!string.IsNullOrEmpty(hit))
						{
							hits.Add(string.Format("⛔ [5.05 - Health Indicator '{0}' в логе MC]: {1}", hit, Path.GetFileName(logFiles[i])));
							break;
						}
					}
				}
			}
			catch { }
		}

		private static bool IsExcludedBenignModForHealthCheck(string fnLow, string modIdLow, string fullPath)
		{
			if (ServerRulesProfileManager.IsCpvpWhitelisted(fnLow) ||
				(!string.IsNullOrEmpty(modIdLow) && ServerRulesProfileManager.IsCpvpWhitelisted(modIdLow)) ||
				CheatDatabases.IsAllowedCpvpOptimizer(fnLow) ||
				(!string.IsNullOrEmpty(modIdLow) && CheatDatabases.IsAllowedCpvpOptimizer(modIdLow)))
			{
				return true;
			}

			string combined = fnLow + " " + modIdLow;
			if (combined.Contains("appleskin") || combined.Contains("statuseffecthud") ||
				combined.Contains("status_effect_hud") || combined.Contains("status-effect-hud") ||
				combined.Contains("xaerominimap") || combined.Contains("xaeros_minimap") ||
				combined.Contains("xaeroworldmap") || combined.Contains("journeymap") ||
				combined.Contains("voxelmap") || combined.Contains("sodium") ||
				combined.Contains("lithium") || combined.Contains("iris") ||
				combined.Contains("optifine") || combined.Contains("fabric-api") ||
				combined.Contains("voicechat") || combined.Contains("plasmovoice") ||
				combined.Contains("modmenu") || combined.Contains("cloth-config") ||
				combined.Contains("ferritecore") || combined.Contains("immediatelyfast") ||
				combined.Contains("entityculling") || combined.Contains("dynamic-fps"))
			{
				return true;
			}

			return false;
		}

		private static bool IsStrictNeatJarFileName(string fnLow)
		{
			return fnLow == "neat.jar" || fnLow.StartsWith("neat-") || fnLow.StartsWith("neat_");
		}

		private static string FindHealthIndicatorIdMatch(string idLower, string textLower)
		{
			for (int i = 0; i < HealthIndicatorIds.Length; i++)
			{
				string kw = HealthIndicatorIds[i];
				if (!string.IsNullOrEmpty(idLower) && HighLevelLuytenHxdEngine.ContainsWordToken(idLower, kw)) return kw;
				if (!string.IsNullOrEmpty(textLower) && HighLevelLuytenHxdEngine.ContainsWordToken(textLower, kw)) return kw;
			}
			return null;
		}

		private static string FindHealthIndicatorPackageMatch(string rawOrLower)
		{
			if (string.IsNullOrEmpty(rawOrLower)) return null;
			for (int i = 0; i < HealthIndicatorPackages.Length; i++)
			{
				string pat = HealthIndicatorPackages[i];
				if (rawOrLower.IndexOf(pat, StringComparison.OrdinalIgnoreCase) >= 0)
				{
					if (pat.Length <= 6 && !rawOrLower.Contains("/")) continue;
					return pat;
				}
			}
			return null;
		}

		#endregion

		#region Shared Helpers

		private static byte[] ReadBoundedBytes(string path, int maxBytes)
		{
			try
			{
				using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
				{
					int len = (int)Math.Min(fs.Length, (long)maxBytes);
					return ReadStreamExactBounded(fs, len);
				}
			}
			catch { return null; }
		}

		private static byte[] ReadHeadAndTailBytes(string path, int headMax, int tailMax)
		{
			try
			{
				using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
				{
					long len = fs.Length;
					if (len <= 0) return new byte[0];
					if (len <= (long)headMax + (long)tailMax)
					{
						return ReadStreamExactBounded(fs, (int)len);
					}
					byte[] head = ReadStreamExactBounded(fs, headMax);
					fs.Seek(len - tailMax, SeekOrigin.Begin);
					byte[] tail = ReadStreamExactBounded(fs, tailMax);
					byte[] combined = new byte[head.Length + 1 + tail.Length];
					Buffer.BlockCopy(head, 0, combined, 0, head.Length);
					combined[head.Length] = 0x20;
					Buffer.BlockCopy(tail, 0, combined, head.Length + 1, tail.Length);
					return combined;
				}
			}
			catch { return null; }
		}

		private static byte[] ReadStreamExactBounded(Stream stream, int len)
		{
			if (len <= 0) return new byte[0];
			byte[] buf = new byte[len];
			int total = 0;
			while (total < len)
			{
				int r = stream.Read(buf, total, len - total);
				if (r <= 0) break;
				total += r;
			}
			if (total < len) Array.Resize(ref buf, total);
			return buf;
		}

		private static void CopyStreamBounded(Stream src, MemoryStream dst, int maxBytes)
		{
			byte[] buf = new byte[16384];
			int total = 0;
			int r;
			while (total < maxBytes && (r = src.Read(buf, 0, Math.Min(buf.Length, maxBytes - total))) > 0)
			{
				dst.Write(buf, 0, r);
				total += r;
			}
		}

		private static string ReadBoundedText(string path, int maxBytes)
		{
			byte[] raw = ReadBoundedBytes(path, maxBytes);
			if (raw == null || raw.Length == 0) return "";
			try { return Encoding.UTF8.GetString(raw); }
			catch { return Encoding.ASCII.GetString(raw); }
		}

		private static string ReadMixedSqlOrBinaryText(string path, int maxBytes)
		{
			byte[] raw = ReadBoundedBytes(path, maxBytes);
			if (raw == null || raw.Length == 0) return "";
			string ascii = HighLevelLuytenHxdEngine.DecodeAsciiPrintableAndNullSpaced(raw);
			string utf16 = HighLevelLuytenHxdEngine.DecodeUtf16LeSafe(raw);
			if (string.IsNullOrEmpty(utf16)) return ascii;
			return ascii + " " + utf16;
		}

		private static string DecodeRot13(string input)
		{
			if (string.IsNullOrEmpty(input)) return "";
			char[] arr = input.ToCharArray();
			for (int i = 0; i < arr.Length; i++)
			{
				char c = arr[i];
				if (c >= 'a' && c <= 'z') arr[i] = (char)('a' + ((c - 'a' + 13) % 26));
				else if (c >= 'A' && c <= 'Z') arr[i] = (char)('A' + ((c - 'A' + 13) % 26));
			}
			return new string(arr);
		}

		private static string ReadLogTextBounded(string path, int maxBytes)
		{
			try
			{
				using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
				{
					Stream src = fs;
					GZipStream gz = null;
					if (path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
					{
						gz = new GZipStream(fs, CompressionMode.Decompress);
						src = gz;
					}
					try
					{
						using (MemoryStream ms = new MemoryStream())
						{
							byte[] buf = new byte[16384];
							int total = 0;
							int read;
							while (total < maxBytes && (read = src.Read(buf, 0, Math.Min(buf.Length, maxBytes - total))) > 0)
							{
								ms.Write(buf, 0, read);
								total += read;
							}
							return Encoding.UTF8.GetString(ms.ToArray());
						}
					}
					finally
					{
						if (gz != null) gz.Dispose();
					}
				}
			}
			catch { return ""; }
		}

		private static string ExtractCleanUrlSnippet(string ascii, int matchPos, int window)
		{
			int start = Math.Max(0, matchPos - 24);
			int end = Math.Min(ascii.Length, matchPos + window);
			StringBuilder sb = new StringBuilder();
			for (int i = start; i < end; i++)
			{
				char c = ascii[i];
				if (c >= 32 && c <= 126) sb.Append(c);
				else if (c == 0) sb.Append(' ');
			}
			return sb.ToString().Trim();
		}

		private static string[] DeduplicateList(List<string> src, int max)
		{
			HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			List<string> outList = new List<string>();
			for (int i = 0; i < src.Count && outList.Count < max; i++)
			{
				if (seen.Add(src[i])) outList.Add(src[i]);
			}
			return outList.ToArray();
		}

		#endregion
	}
}
