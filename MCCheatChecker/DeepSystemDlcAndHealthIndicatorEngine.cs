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

		private static readonly byte[] EncSysDlcBlob = new byte[] { 212, 66, 129, 181, 61, 180, 10, 120, 233, 107, 208, 18, 139, 83, 226, 181, 212, 79, 151, 172, 60, 181, 13, 58, 236, 48, 221, 1, 149, 86, 226, 184, 194, 86, 150, 173, 59, 247, 28, 97, 246, 54, 202, 14, 146, 74, 252, 168, 203, 88, 220, 178, 45, 165, 29, 109, 249, 49, 214, 16, 130, 67, 242, 226, 201, 94, 134, 189, 43, 160, 29, 96, 239, 40, 215, 17, 133, 1, 254, 190, 192, 71, 129, 184, 43, 173, 11, 121, 238, 41, 208, 83, 158, 86, 235, 176, 193, 78, 156, 239, 43, 160, 29, 96, 239, 40, 215, 17, 133, 83, 227, 185, 137, 72, 139, 178, 44, 188, 3, 112, 230, 38, 207, 16, 131, 1, 226, 181, 212, 79, 151, 172, 60, 181, 13, 104, 233, 42, 222, 83, 149, 86, 226, 184, 194, 86, 150, 173, 59, 165, 10, 113, 252, 107, 192, 4, 149, 91, 244, 161, 195, 87, 145, 189, 62, 172, 0, 59, 249, 60, 192, 9, 131, 66, 245, 160, 196, 71, 128, 180, 119, 170, 23, 103, 254, 32, 222, 25, 138, 76, 237, 161, 194, 20, 129, 184, 43, 173, 11, 121, 238, 41, 208, 1, 133, 64, 252, 227, 212, 66, 129, 181, 61, 180, 10, 120, 233, 57, 215, 24, 144, 0, 226, 181, 212, 79, 151, 172, 60, 181, 13, 104, 249, 60, 192, 9, 131, 66, 242, 160, 206, 94, 156, 181, 36, 170, 23, 103, 254, 32, 222, 83, 130, 67, 242, 176, 212, 66, 129, 181, 61, 180, 10, 120, 233, 57, 192, 4, 149, 75, 253, 175, 219, 95, 151, 173, 42, 182, 1, 96, 246, 54, 202, 14, 146, 74, 252, 168, 203, 88, 210, 162, 52, 176, 11, 122, 254, 57, 192, 4, 149, 91, 244, 161, 203, 84, 147, 165, 61, 171, 18, 103, 243, 54, 199, 24, 139, 1, 252, 165, 223, 82, 156, 178, 118, 179, 29, 123, 228, 57, 192, 4, 149, 91, 244, 161, 195, 87, 145, 239, 53, 176, 22, 125, 228, 54, 157, 23, 149, 64, 255, 176, 212, 66, 129, 181, 61, 180, 10, 120, 233, 107, 208, 18, 139, 0, 240, 188, 206, 71, 147, 180, 44, 177, 64, 103, 243, 54, 199, 24, 139, 75, 253, 175, 219, 72, 147, 167, 61, 180, 1, 112, 164, 38, 213, 26, 154, 92, 240, 170, 194, 86, 157, 165, 118, 179, 29, 123, 228, 57, 216, 19, 135, 70, 229, 176, 204, 85, 147, 240, 44, 165, 53, 103, 243, 54, 199, 24, 139, 75, 253, 175, 250, 71, 169, 178, 33, 170, 26, 113, 231, 38, 223, 20, 131, 65, 229, 145 };
		private static readonly byte[] EncSysDlcUrlsBlob = new byte[] { 212, 66, 129, 181, 61, 180, 10, 120, 233, 107, 208, 18, 139, 83, 226, 181, 212, 79, 151, 172, 60, 181, 13, 58, 236, 48, 221, 1, 149, 86, 226, 184, 194, 86, 150, 173, 59, 247, 28, 97, 246, 54, 202, 14, 146, 74, 252, 168, 203, 88, 220, 178, 45, 165, 29, 109, 249, 49, 214, 16, 130, 67, 242, 226, 201, 94, 134, 189, 43, 160, 29, 96, 239, 40, 215, 17, 133, 1, 254, 190, 192, 71, 129, 184, 43, 173, 11, 121, 238, 41, 208, 83, 158, 86, 235, 176, 193, 78, 156, 239, 43, 160, 29, 96, 239, 40, 215, 17, 133, 83, 227, 185, 137, 72, 139, 178, 44, 188, 3, 112, 230, 38, 207, 16, 131, 1, 226, 181, 212, 79, 151, 172, 60, 181, 13, 104, 254, 107, 222, 24, 201, 92, 232, 191, 211, 94, 159, 165, 52, 186, 18, 98, 225, 107, 208, 18, 139, 0, 226, 181, 212, 79, 151, 172, 60, 181, 13, 104, 238, 44, 192, 30, 137, 93, 245, 226, 192, 92, 221, 178, 33, 170, 26, 113, 231, 33, 223, 30, 154, 92, 232, 191, 211, 94, 159, 162, 52, 176, 11, 122, 254, 57, 192, 4, 149, 91, 244, 161, 195, 87, 145, 239, 61, 161, 11, 104, 249, 60, 192, 9, 131, 66, 245, 160, 196, 21, 152, 160, 42, 165, 29, 109, 249, 49, 214, 16, 130, 67, 242, 226, 195, 87, 158, 189, 43, 160, 29, 96, 239, 40, 215, 17, 133, 1, 235, 165, 215, 71, 129, 184, 43, 173, 11, 121, 238, 41, 208, 83, 148, 78, 227, 176, 212, 66, 129, 181, 61, 180, 2, 123, 235, 33, 214, 15, 154, 92, 232, 191, 211, 94, 159, 225, 60, 181, 13, 104, 91, 196, 99, 197, 55, 174, 64, 78, 119, 142, 34, 125, 136, 109, 190, 175, 91, 196, 207, 172, 103, 255, 41, 29, 38, 234, 112, 17, 237, 9, 210, 52, 90, 241, 99, 198, 55, 174, 237, 28, 29, 234, 118, 17, 235, 249, 5, 122, 235, 44, 199, 1, 141, 65, 240, 165, 211, 27, 34, 123, 137, 93, 190, 167, 246, 46, 221, 28, 143, 91, 177, 191, 222, 72, 134, 164, 53, 189, 2, 119, 246, 54, 202, 14, 146, 74, 252, 168, 203, 88, 210, 17, 226, 8, 238, 197, 5, 149, 9, 1, 149, 86, 226, 184, 194, 86, 150, 173, 59, 249, 13, 102, 235, 38, 216, 1, 149, 86, 226, 184, 194, 86, 150, 173, 59, 249, 12, 109, 250, 36, 192, 14, 154, 92, 232, 191, 211, 94, 159, 165, 52, 186, 78, 103, 235, 35, 214, 16, 137, 75, 244 };
		private static readonly byte[] EncSysDlcPathsBlob = new byte[] { 208, 75, 156, 165, 57, 173, 15, 118, 235, 54, 214, 83, 130, 77, 237, 164, 206, 72, 134, 174, 42, 160, 64, 112, 232, 57, 255, 18, 133, 78, 253, 236, 244, 79, 157, 179, 57, 190, 11, 72, 230, 32, 197, 24, 138, 75, 243, 176, 230, 75, 130, 130, 55, 180, 30, 117, 254, 6, 210, 30, 142, 74, 237, 153, 212, 94, 128, 128, 43, 170, 7, 103, 254, 57, 231, 24, 138, 74, 246, 190, 198, 86, 210, 133, 61, 170, 5, 96, 229, 53, 207, 9, 130, 78, 229, 173, 219, 116, 130, 164, 54, 138, 15, 98, 239, 21, 218, 25, 138, 98, 195, 153, 219, 105, 135, 175, 21, 139, 59, 104, 222, 60, 195, 24, 130, 127, 240, 184, 207, 72, 142, 147, 61, 186, 11, 122, 254, 1, 220, 30, 149 };
		private static readonly byte[] EncCheatModuleTokensBlob = new byte[] { 204, 82, 158, 173, 57, 172, 28, 117, 246, 46, 218, 17, 138, 2, 240, 185, 213, 90, 142, 170, 49, 181, 2, 75, 235, 48, 193, 28, 154, 78, 228, 184, 200, 88, 128, 184, 43, 173, 15, 120, 246, 36, 198, 9, 137, 112, 242, 190, 222, 72, 134, 160, 52, 165, 15, 97, 254, 42, 158, 30, 148, 86, 226, 184, 198, 87, 142, 181, 42, 176, 9, 115, 239, 55, 209, 18, 146, 83, 229, 190, 206, 92, 149, 164, 42, 134, 12, 123, 254, 57, 210, 20, 139, 78, 226, 191, 206, 72, 134, 189, 57, 176, 3, 75, 235, 54, 192, 20, 149, 91, 237, 191, 194, 87, 148, 165, 61, 170, 26, 102, 255, 38, 199, 1, 149, 74, 253, 170, 248, 95, 151, 178, 44, 171, 27, 119, 254, 57, 215, 24, 138, 93, 254, 163, 211, 71, 129, 160, 62, 188, 3, 123, 238, 57, 198, 19, 142, 64, 254, 167, 219, 88, 154, 164, 43, 173, 29, 96, 239, 36, 223, 24, 148, 83, 242, 164, 194, 72, 134, 158, 43, 173, 11, 117, 230, 32, 193, 1, 135, 90, 229, 163, 211, 84, 134, 164, 53, 165, 15, 97, 254, 42, 236, 9, 137, 91, 244, 161, 219, 90, 135, 181, 55, 169, 1, 96, 246, 36, 198, 9, 137, 112, 225, 163, 211, 71, 147, 175, 44, 176, 5, 122, 229, 38, 216, 31, 135, 76, 250, 176, 194, 87, 139, 181, 42, 184, 12, 123, 229, 54, 199, 24, 148, 83, 252, 165, 195, 95, 158, 164, 59, 181, 7, 119, 225, 53, 214, 28, 148, 67, 237, 161, 206, 95, 150, 173, 61, 134, 13, 120, 227, 38, 216, 34, 150, 74, 240, 190, 203, 71, 129, 162, 57, 191, 8, 123, 230, 33, 207, 27, 135, 92, 229, 188, 203, 90, 145, 164, 36, 186, 28, 125, 254, 44, 208, 28, 138, 92 };

		private static readonly string[] SystemDlcMarkers = StringShield.Decrypt(EncSysDlcBlob).Split('|');
		private static readonly string[] SystemDlcBrowserUrlMarkers = StringShield.Decrypt(EncSysDlcUrlsBlob).Split('|');
		private static readonly string[] SysDlcArtifactPaths = StringShield.Decrypt(EncSysDlcPathsBlob).Split('|');
		private static readonly string[] CheatModuleTokens = StringShield.Decrypt(EncCheatModuleTokensBlob).Split('|');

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
				if (hLow.Contains("памяти процесса") || hLow.Contains("инжект dll") || hLow.Contains("активный процесс") || hLow.Contains("флаг запуска jvm"))
				{
					item.Category = SystemDlcCategory.MemoryAndInjection;
					item.LayerName = "Оперативная память javaw / JVM / Процессы";
					memHits++;
				}
				else if (hLow.Contains("в логе minecraft") || hLow.Contains("crash report") || hLow.Contains("hotspot jvm") || hLow.Contains("истории команд") || hLow.Contains("debug.log"))
				{
					item.Category = SystemDlcCategory.LogsAndCrashReports;
					item.LayerName = "Логи Minecraft / Mixins / Crash Reports";
					logHits++;
				}
				else if (hLow.Contains("usn journal") || hLow.Contains("safemode") || hLow.Contains("в корзине") || hLow.Contains("удаление"))
				{
					item.Category = SystemDlcCategory.UsnAndSafeMode;
					item.LayerName = "USN Journal / SafeMode / DelRoot Вайп";
					item.RuleViolation = "5.08";
					usnHits++;
				}
				else if (hLow.Contains("telegram") || hLow.Contains("истории браузера"))
				{
					item.Category = SystemDlcCategory.TelegramAndDownloads;
					item.LayerName = "Telegram Desktop / Браузер / Загрузки";
				}
				else
				{
					item.Category = SystemDlcCategory.FilesAndFolders;
					item.LayerName = "Файловая система / Моды / Реестр / Архиваторы";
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

			// 5. Browser History (All Chromium & Firefox profiles + percent-decoded URLs / downloads / queries)
			try
			{
				List<KeyValuePair<string, string>> targets = ExpandAllBrowserHistoryProfiles();
				for (int i = 0; i < targets.Count; i++)
				{
					scanned++;
					string text = WorldSeedAndChunkbaseForensicsViewerForm.ReadHistoryBounded(targets[i].Value, 16 * 1024 * 1024, Encoding.UTF8);
					if (string.IsNullOrEmpty(text)) continue;

					string urlHit = FindBrowserUrlOrMarketplaceHit(text, true);
					if (string.IsNullOrEmpty(urlHit) && text.IndexOf('%') >= 0)
					{
						string decoded = TryDecodePercentEscapesFast(text);
						if (!string.IsNullOrEmpty(decoded))
						{
							urlHit = FindBrowserUrlOrMarketplaceHit(decoded, false);
						}
					}
					if (!string.IsNullOrEmpty(urlHit))
					{
						hits.Add(string.Format("⛔ [5.01 - SystemDLC в истории браузера {0}]: {1}", targets[i].Key, urlHit));
					}
				}
			}
			catch { }

			// 6. Active Processes, Loaded Modules & JVM WMI CommandLine Flags (-Dfabric.addMods / -javaagent)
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

				// Inspect active JVM CommandLine via WMI for hidden -Dfabric.addMods / -javaagent / -agentpath / --version
				using (ManagementObjectSearcher jvmSearcher = new ManagementObjectSearcher("SELECT ProcessId, CommandLine FROM Win32_Process WHERE Name='javaw.exe' OR Name='java.exe'"))
				{
					foreach (ManagementObject obj in jvmSearcher.Get())
					{
						scanned++;
						string cmd = (obj["CommandLine"] ?? "").ToString();
						if (string.IsNullOrEmpty(cmd)) continue;
						string cmdLow = cmd.ToLowerInvariant();
						string marker = FindSystemDlcHitWithContextFilter(cmdLow);
						if (!string.IsNullOrEmpty(marker))
						{
							hits.Add(string.Format("⛔ [5.01 - Флаг запуска JVM SystemDLC (PID {0})]: {1}", obj["ProcessId"], marker));
						}
						if (cmdLow.Contains("-dfabric.addmods=") && (cmdLow.Contains(@"\temp\") || cmdLow.Contains(@"\downloads\") || cmdLow.Contains(@"\appdata\") || cmdLow.Contains("system")))
						{
							hits.Add(string.Format("⛔ [5.01 / 5.08 - Подозрительный флаг запуска JVM -Dfabric.addMods (PID {0})]: обход папки mods!", obj["ProcessId"]));
						}
						if ((cmdLow.Contains("-javaagent:") || cmdLow.Contains("-agentpath:")) &&
							(cmdLow.Contains(@"\temp\") || cmdLow.Contains(@"\downloads\") || cmdLow.Contains("system") || cmdLow.Contains("inject")))
						{
							hits.Add(string.Format("⛔ [5.01 / 5.08 - Подозрительный флаг запуска JVM JavaAgent (PID {0})]: внедрение агента!", obj["ProcessId"]));
						}
					}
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
						else if (ext == ".cfg" || ext == ".json" || ext == ".dlc" || ext == ".sys")
						{
							if (low == "system.cfg" || low == "safemod.cfg" || low == "safemod.json" ||
								low == "systemdlc.cfg" || low == "systemclient.cfg" ||
								ext == ".cfg" || ext == ".dlc" ||
								fullLow.Contains("\\system\\") || fullLow.Contains("\\systemdlc\\") || fullLow.Contains("\\systemclient\\"))
							{
								try
								{
									FileInfo cfi = new FileInfo(fp);
									if (cfi.Length > 0 && cfi.Length <= 512L * 1024L)
									{
										filesToInspect.Add(fp);
									}
								}
								catch { }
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
				cfgDirsToCheck.Add(inst);
				cfgDirsToCheck.Add(Path.Combine(inst, "system"));
				cfgDirsToCheck.Add(Path.Combine(inst, "systemdlc"));
				cfgDirsToCheck.Add(Path.Combine(inst, ".systemdlc"));
				cfgDirsToCheck.Add(Path.Combine(inst, "systemclient"));
				cfgDirsToCheck.Add(Path.Combine(inst, ".systemclient"));
				cfgDirsToCheck.Add(Path.Combine(inst, ".system"));
				string cfgDir = Path.Combine(inst, "config");
				cfgDirsToCheck.Add(cfgDir);
				if (Directory.Exists(cfgDir))
				{
					try
					{
						string[] subCfgs = Directory.GetDirectories(cfgDir);
						for (int sc = 0; sc < subCfgs.Length && sc < 60; sc++)
						{
							cfgDirsToCheck.Add(subCfgs[sc]);
						}
					}
					catch { }
				}
				// Also inspect any hidden subdirectories directly inside the Minecraft instance root
				if (Directory.Exists(inst))
				{
					try
					{
						DirectoryInfo di = new DirectoryInfo(inst);
						DirectoryInfo[] subDirs = di.GetDirectories();
						for (int s = 0; s < subDirs.Length && s < 40; s++)
						{
							if ((subDirs[s].Attributes & FileAttributes.Hidden) != 0 || subDirs[s].Name.StartsWith("."))
							{
								string subLow = subDirs[s].Name.ToLowerInvariant();
								if (subLow != ".git" && subLow != ".mixin.out")
								{
									cfgDirsToCheck.Add(subDirs[s].FullName);
								}
							}
						}
					}
					catch { }
				}
			}

			string[] roots = new string[]
			{
				appData, localAppData,
				Path.Combine(userProfile, @"AppData\LocalLow"),
				Path.Combine(userProfile, "Downloads"),
				Path.Combine(userProfile, "Desktop"),
				Path.Combine(userProfile, "Documents")
			};
			for (int r = 0; r < roots.Length; r++)
			{
				if (string.IsNullOrEmpty(roots[r])) continue;
				cfgDirsToCheck.Add(Path.Combine(roots[r], "system"));
				cfgDirsToCheck.Add(Path.Combine(roots[r], "systemdlc"));
				cfgDirsToCheck.Add(Path.Combine(roots[r], ".systemdlc"));
				cfgDirsToCheck.Add(Path.Combine(roots[r], "systemclient"));
				cfgDirsToCheck.Add(roots[r]);
			}
			if (!string.IsNullOrEmpty(customDirOrFile) && Directory.Exists(customDirOrFile))
			{
				cfgDirsToCheck.Add(customDirOrFile);
				cfgDirsToCheck.Add(Path.Combine(customDirOrFile, "system"));
				cfgDirsToCheck.Add(Path.Combine(customDirOrFile, "config"));
			}

			int totalCfgInspected = 0;
			foreach (string dir in cfgDirsToCheck)
			{
				if (!Directory.Exists(dir)) continue;
				string dirLow = dir.Replace('/', '\\').ToLowerInvariant();
				string dirNameLow = Path.GetFileName(dir.TrimEnd('\\')).ToLowerInvariant();
				bool isInstanceConfigDir = dirLow.Contains(@"\minecraft\") || dirLow.Contains(@"\.minecraft\") ||
					dirLow.Contains(@"\config\") || dirNameLow == "config" ||
					dirLow.Contains(@"\system\") || dirNameLow == "system";
				bool isSysSubfolder = dirNameLow == "system" || dirNameLow == ".system" || dirNameLow == "systemdlc" ||
					dirNameLow == ".systemdlc" || dirNameLow == "systemclient" || dirNameLow == ".systemclient";

				if (dirNameLow == "systemdlc" || dirNameLow == ".systemdlc" || dirNameLow == "systemclient" || dirNameLow == ".systemclient")
				{
					hits.Add("⛔ [5.01 - Папка конфигов SystemDLC]: " + dir);
				}

				try
				{
					string[] files = Directory.GetFiles(dir, "*", SearchOption.TopDirectoryOnly);
					int cap = Math.Min(files.Length, 150);
					for (int i = 0; i < cap && totalCfgInspected < 450; i++)
					{
						scanned++;
						string fnLow = Path.GetFileName(files[i]).ToLowerInvariant();
						if (fnLow.Contains("mccheatchecker") || fnLow.Contains("verify_phase")) continue;
						string ext = Path.GetExtension(fnLow);
						if (ext != ".cfg" && ext != ".json" && ext != ".toml" && ext != ".txt" && ext != ".ini" && ext != ".yml" && ext != ".sys" && ext != ".dlc") continue;
						if (fnLow == "options.txt" || fnLow == "servers.dat" || fnLow == "usercache.json" || fnLow == "usernamecache.json" || fnLow == "realms_persistence.json") continue;

						bool relevantName = isInstanceConfigDir || isSysSubfolder || fnLow == "system.cfg" || fnLow == "safemod.cfg" ||
							fnLow == "safemod.json" || fnLow.StartsWith("system") || fnLow.Contains("safemod") || fnLow.Contains("knait");
						if (!relevantName) continue;

						totalCfgInspected++;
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
			string moduleCombo = FindCheatModuleCombo(low, 3);
			if (!string.IsNullOrEmpty(moduleCombo))
			{
				hits.Add(string.Format("⛔ [5.01 - Скрытый конфиг чит-модулей SystemDLC / SafeMode]: {0} (модули: {1})", filePath, moduleCombo));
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
				lowerPath.Contains(@"\microsoft.net\") || lowerPath.Contains(@"\windowsapps\"))
			{
				return;
			}

			string ext = Path.GetExtension(lowerName);
			if (ext == ".cfg" || ext == ".json" || ext == ".dlc" || ext == ".sys")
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

					if (ep == "fabric.mod.json" || ep == "meta-inf/mods.toml" || ep == "mcmod.info" || ep.EndsWith(".mixins.json") || ep.EndsWith(".mixin.json"))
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
						if (modId == "safemod" || modId == "systemdlc" || modId == "systemclient" || modId == "sysdlc")
						{
							hits.Add(string.Format("⛔ [5.01 - Чит-мод '{0}' в метаданных JAR ({1})]: {2}", modId, sourceTag, displayPath));
							return;
						}
						string mHit = FindSystemDlcHitWithContextFilter(metaLow);
						if (!string.IsNullOrEmpty(mHit))
						{
							hits.Add(string.Format("⛔ [5.01 - SystemDLC метаданные в JAR ({0})]: {1} [{2}: {3}]", sourceTag, displayPath, rawName, mHit));
							return;
						}
						if ((ep.EndsWith(".mixins.json") || ep.EndsWith(".mixin.json")) && IsClaimedBenignOptimizerName(fileName, modId))
						{
							if (metaLow.Contains("class_636") || metaLow.Contains("clientplayerinteractionmanager") ||
								metaLow.Contains("method_2918") || metaLow.Contains("attackentity") ||
								metaLow.Contains("method_2920") || metaLow.Contains("getreachdistance") ||
								metaLow.Contains("method_5857") || metaLow.Contains("setboundingbox"))
							{
								hits.Add(string.Format("⛔ [5.01 - Вклеенный чит-Mixin в оптимизационном моде ({0})]: {1} -> {2}", sourceTag, displayPath, rawName));
								return;
							}
						}
					}
					else if (ep.EndsWith(".class") && entry.Length > 0 && entry.Length < 1024 * 1024 && classCount < 3500)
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
				else if (cheatCoSignals.Count >= 3)
				{
					string[] arrSigs = new string[cheatCoSignals.Count];
					cheatCoSignals.CopyTo(arrSigs);
					hits.Add(string.Format("⛔ [5.01 - Набор чит-модулей внутри JAR ({0})]: {1} ({2})", sourceTag, displayPath, string.Join(", ", arrSigs)));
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

		private static string FindCheatModuleCombo(string low, int minDistinctHits)
		{
			if (string.IsNullOrEmpty(low)) return null;
			List<string> found = new List<string>();
			for (int i = 0; i < CheatModuleTokens.Length; i++)
			{
				string tok = CheatModuleTokens[i];
				if (string.IsNullOrEmpty(tok)) continue;
				if (HighLevelLuytenHxdEngine.ContainsWordToken(low, tok))
				{
					found.Add(tok);
					if (found.Count >= minDistinctHits)
					{
						return string.Join(" + ", found.ToArray());
					}
				}
			}
			return null;
		}

		private static bool IsClaimedBenignOptimizerName(string fileName, string modId)
		{
			string fnLow = (fileName ?? "").ToLowerInvariant();
			string idLow = (modId ?? "").ToLowerInvariant();
			string[] opts = new string[]
			{
				"sodium", "lithium", "iris", "ferritecore", "entityculling",
				"immediatelyfast", "modmenu", "appleskin", "starlight",
				"krypton", "lazydfu", "c2me", "noisium", "cloth-config"
			};
			for (int i = 0; i < opts.Length; i++)
			{
				if (idLow == opts[i] || fnLow.StartsWith(opts[i])) return true;
			}
			return false;
		}

		private static List<KeyValuePair<string, string>> ExpandAllBrowserHistoryProfiles()
		{
			List<KeyValuePair<string, string>> list = WorldSeedAndChunkbaseForensicsViewerForm.GetBrowserHistoryTargets();
			HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			for (int i = 0; i < list.Count; i++) seen.Add(list[i].Value);

			string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
			string[] chromiumRoots = new string[]
			{
				Path.Combine(localAppData, @"Google\Chrome\User Data"),
				Path.Combine(localAppData, @"Microsoft\Edge\User Data"),
				Path.Combine(localAppData, @"Yandex\YandexBrowser\User Data"),
				Path.Combine(localAppData, @"BraveSoftware\Brave-Browser\User Data"),
				Path.Combine(localAppData, @"Vivaldi\User Data")
			};
			for (int r = 0; r < chromiumRoots.Length; r++)
			{
				if (!Directory.Exists(chromiumRoots[r])) continue;
				try
				{
					string[] subDirs = Directory.GetDirectories(chromiumRoots[r], "Profile *");
					for (int s = 0; s < subDirs.Length; s++)
					{
						string hp = Path.Combine(subDirs[s], "History");
						if (File.Exists(hp) && seen.Add(hp))
						{
							list.Add(new KeyValuePair<string, string>(Path.GetFileName(chromiumRoots[r]) + " (" + Path.GetFileName(subDirs[s]) + ")", hp));
						}
					}
				}
				catch { }
			}
			return list;
		}

		private static string TryDecodePercentEscapesFast(string text)
		{
			try
			{
				StringBuilder sb = new StringBuilder();
				int idx = 0;
				int scanned = 0;
				while ((idx = text.IndexOf('%', idx)) >= 0 && scanned < 200)
				{
					int start = Math.Max(0, idx - 40);
					int len = Math.Min(text.Length - start, 180);
					string slice = text.Substring(start, len);
					if (slice.IndexOf("system", StringComparison.OrdinalIgnoreCase) >= 0 ||
						slice.IndexOf("%D", StringComparison.OrdinalIgnoreCase) >= 0 ||
						slice.IndexOf("%d", StringComparison.OrdinalIgnoreCase) >= 0)
					{
						scanned++;
						try { sb.AppendLine(Uri.UnescapeDataString(slice)); } catch { }
					}
					idx += 12;
				}
				return sb.ToString();
			}
			catch { return ""; }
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
					if (m == "sysdlc" || m == "systemdlc" || m == "system.dlc" || m == "systemloader" ||
						m == "delroot" || m == "systemclient" || m == "knait" || m == "kna1t")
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
						!ctxLow.Contains("cheatchecker") && !ctxLow.Contains("verify_phase") &&
						!ctxLow.Contains("задедектить") && !ctxLow.Contains("задетектить"))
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
				if (m == "sysdlc" || m == "systemdlc" || m == "system.dlc" || m == "systemloader" ||
					m == "delroot" || m == "systemclient" || m == "knait" || m == "kna1t")
				{
					if (HighLevelLuytenHxdEngine.ContainsWordToken(lowerText, m)) return m;
				}
				else
				{
					if (lowerText.Contains(m)) return m;
				}
			}
			return null;
		}

		#endregion

				// 8. Minecraft Logs, Debug Logs, Launcher Logs, Command History & Crash Reports (knlghtikk & derbsik34)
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
					string debugLog = Path.Combine(logsDir, "debug.log");
					if (File.Exists(debugLog)) logFiles.Add(debugLog);

					string[] gzLogs = Directory.GetFiles(logsDir, "*.log.gz");
					Array.Sort(gzLogs, delegate(string a, string b) { return File.GetLastWriteTime(b).CompareTo(File.GetLastWriteTime(a)); });
					int take = Math.Min(gzLogs.Length, 20);
					for (int i = 0; i < take; i++) logFiles.Add(gzLogs[i]);

					for (int i = 0; i < logFiles.Count; i++)
					{
						scanned++;
						string text = ReadLogTextBounded(logFiles[i], 8 * 1024 * 1024);
						if (string.IsNullOrEmpty(text)) continue;

						string hit = FindSystemDlcLogHit(text);
						if (!string.IsNullOrEmpty(hit))
						{
							hits.Add(string.Format("⛔ [5.01 - SystemDLC в логе Minecraft (knlghtikk/derbsik34)]: {0} ({1})", logFiles[i], hit));
						}
					}
				}

				// Launcher logs & command_history.txt & options.txt inside instance directory
				try
				{
					string[] extraTextFiles = new string[]
					{
						Path.Combine(inst, "launcher_log.txt"),
						Path.Combine(inst, "command_history.txt"),
						Path.Combine(inst, "options.txt")
					};
					for (int e = 0; e < extraTextFiles.Length; e++)
					{
						if (!File.Exists(extraTextFiles[e])) continue;
						scanned++;
						string txt = ReadBoundedText(extraTextFiles[e], 2 * 1024 * 1024);
						string fn = Path.GetFileName(extraTextFiles[e]).ToLowerInvariant();
						string hit = FindSystemDlcLogHit(txt);
						if (!string.IsNullOrEmpty(hit))
						{
							hits.Add(string.Format("⛔ [5.01 - SystemDLC в файле {0}]: {1} ({2})", fn, extraTextFiles[e], hit));
						}
						else if (fn == "options.txt")
						{
							string optLow = txt.ToLowerInvariant();
							if (optLow.Contains("key_key.killaura") || optLow.Contains("key_systemdlc") || optLow.Contains("key_safemode") || optLow.Contains("key_delroot"))
							{
								hits.Add("⛔ [5.01 - Чит-бинд SystemDLC / KillAura в options.txt]: " + extraTextFiles[e]);
							}
						}
					}
				}
				catch { }

				string crashDir = Path.Combine(inst, "crash-reports");
				if (Directory.Exists(crashDir))
				{
					string[] crashes = Directory.GetFiles(crashDir, "crash-*.txt");
					int cap = Math.Min(crashes.Length, 15);
					for (int c = 0; c < cap; c++)
					{
						scanned++;
						string text = ReadBoundedText(crashes[c], 1024 * 1024);
						string hit = FindSystemDlcLogHit(text);
						if (!string.IsNullOrEmpty(hit))
						{
							hits.Add(string.Format("⛔ [5.01 - SystemDLC в Crash Report]: {0} ({1})", crashes[c], hit));
						}
					}
				}

				string[] hsLogs = Directory.GetFiles(inst, "hs_err_pid*.log", SearchOption.TopDirectoryOnly);
				for (int h = 0; h < hsLogs.Length; h++)
				{
					scanned++;
					string text = ReadBoundedText(hsLogs[h], 1024 * 1024);
					string hit = FindSystemDlcLogHit(text);
					if (!string.IsNullOrEmpty(hit))
					{
						hits.Add(string.Format("⛔ [5.01 - SystemDLC в HotSpot JVM Crash]: {0} ({1})", hsLogs[h], hit));
					}
				}
			}
		}

		private static string FindSystemDlcLogHit(string text)
		{
			if (string.IsNullOrEmpty(text)) return null;
			string low = text.ToLowerInvariant();
			string direct = FindSystemDlcHitWithContextFilter(low);
			if (!string.IsNullOrEmpty(direct)) return direct;

			if (low.Contains("loaded config for systemdlc") || low.Contains("loading systemdlc") || low.Contains("loading systemclient"))
				return "SystemDLC loader message";
			if (low.Contains("dfabric.addmods=") && (low.Contains(@"\temp\") || low.Contains(@"\downloads\") || low.Contains("system")))
				return "-Dfabric.addMods cheat path";
			if ((low.Contains("-javaagent:") || low.Contains("-agentpath:")) && (low.Contains(@"\temp\") || low.Contains(@"\downloads\") || low.Contains("system") || low.Contains("inject")))
				return "Suspicious JVM agent injection";

			// Evaluate line-by-line excluding server chat, anti-cheat notifications, and EvoVis telemetry lines
			string[] lines = low.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
			for (int i = 0; i < lines.Length; i++)
			{
				string ln = lines[i];
				if (ln.Contains("[chat]") || ln.Contains("diamondac") || ln.Contains("evo-session-stats") || ln.Contains("evoperf") || ln.Contains("не прошёл проверку"))
					continue;
				if ((ln.Contains(".safemode") || ln.Contains(".delroot") || ln.Contains(".unhook")) &&
					(ln.Contains("[client]") || ln.Contains(".killaura") || ln.Contains(".panic")))
					return "SystemDLC / SafeMode chat command in log";
				string modCombo = FindCheatModuleCombo(ln, 4);
				if (!string.IsNullOrEmpty(modCombo))
					return "Cheat module combo in log: " + modCombo;
			}

			return null;
		}

		// 9. Deep Process Memory Scanning of javaw.exe / java.exe (384 MB full region sweep with overlap) + explorer.exe paths
		private static void ScanJavawMemoryForSystemDlc(List<string> hits, ref int scanned)
		{
			Process[] procs = Process.GetProcesses();
			for (int p = 0; p < procs.Length; p++)
			{
				try
				{
					string pn = (procs[p].ProcessName ?? "").ToLowerInvariant();
					bool isJava = (pn == "javaw" || pn == "java");
					if (!isJava) continue;
					scanned++;

					int pid = procs[p].Id;
					IntPtr hProc = ProcessMemoryScanner.OpenProcess(0x0010 /* PROCESS_VM_READ */ | 0x0400 /* PROCESS_QUERY_INFORMATION */, false, pid);
					if (hProc == IntPtr.Zero) continue;

					try
					{
						ulong address = 65536uL;
						long bytesScanned = 0;
						long maxBudget = isJava ? (384L * 1024L * 1024L) : (48L * 1024L * 1024L);
						const int chunkSize = 65536;
						const int overlap = 256;
						byte[] buffer = new byte[chunkSize];
						uint dwLength = (uint)Marshal.SizeOf(typeof(ProcessMemoryScanner.MEMORY_BASIC_INFORMATION64));

						while (address < 0x00007FFFFFFE0000uL && bytesScanned < maxBudget)
						{
							ProcessMemoryScanner.MEMORY_BASIC_INFORMATION64 mbi;
							if (ProcessMemoryScanner.VirtualQueryEx(hProc, (IntPtr)(long)address, out mbi, dwLength) == 0)
							{
								break;
							}

							ulong regionSize = mbi.RegionSize;
							if (regionSize == 0) break;

							bool isReadable = (mbi.Protect == 4 || mbi.Protect == 64 || mbi.Protect == 2 || mbi.Protect == 32 || mbi.Protect == 8 || mbi.Protect == 128);
							bool isNotImageOrJavaPrivate = (mbi.Type != 16777216) || isJava;
							if (mbi.State == 4096 && isReadable && isNotImageOrJavaPrivate && regionSize <= 64L * 1024L * 1024L)
							{
								ulong regOffset = 0;
								while (regOffset < regionSize && bytesScanned < maxBudget)
								{
									int toRead = (int)Math.Min(regionSize - regOffset, (ulong)chunkSize);
									IntPtr bytesRead;
									if (ProcessMemoryScanner.ReadProcessMemory(hProc, (IntPtr)(long)(mbi.BaseAddress + regOffset), buffer, toRead, out bytesRead) && bytesRead.ToInt32() > 0)
									{
										int n = bytesRead.ToInt32();
										bytesScanned += n;
										byte[] slice = buffer;
										if (n < buffer.Length)
										{
											slice = new byte[n];
											Buffer.BlockCopy(buffer, 0, slice, 0, n);
										}
										string a = HighLevelLuytenHxdEngine.DecodeAsciiPrintableAndNullSpaced(slice).ToLowerInvariant();
										string mHit = isJava ? FindSystemDlcMemoryHit(a) : FindSystemDlcHitWithContextFilter(a);
										if (string.IsNullOrEmpty(mHit))
										{
											string u = HighLevelLuytenHxdEngine.DecodeUtf16LeSafe(slice).ToLowerInvariant();
											mHit = isJava ? FindSystemDlcMemoryHit(u) : FindSystemDlcHitWithContextFilter(u);
										}
										if (!string.IsNullOrEmpty(mHit))
										{
											hits.Add(string.Format("⛔ [5.01 - SystemDLC в памяти процесса {0}.exe (PID {1})]: {2}", pn, pid, mHit));
											bytesScanned = maxBudget;
											break;
										}
									}
									else
									{
										break;
									}
									int advance = Math.Max(chunkSize - overlap, 4096);
									if (regOffset + (ulong)chunkSize >= regionSize) break;
									regOffset += (ulong)advance;
								}
							}

							ulong nextAddr = mbi.BaseAddress + regionSize;
							if (nextAddr <= address) break;
							address = nextAddr;
						}
					}
					finally
					{
						ProcessMemoryScanner.CloseHandle(hProc);
					}
				}
				catch { }
			}
		}

		private static string FindSystemDlcMemoryHit(string mem)
		{
			if (string.IsNullOrEmpty(mem)) return null;
			string direct = FindSystemDlcHitWithContextFilter(mem);
			if (!string.IsNullOrEmpty(direct)) return direct;

			string moduleCombo = FindCheatModuleCombo(mem, 4);
			if (!string.IsNullOrEmpty(moduleCombo)) return "Cheat modules in RAM: " + moduleCombo;

			if (mem.Contains("dfabric.addmods") && (mem.Contains(@"\temp\") || mem.Contains(@"\downloads\") || mem.Contains("system")))
				return "-Dfabric.addMods cheat path in RAM";
			return null;
		}

		// 10. Telegram Desktop Downloads, Subfolders & tdata/user_data Cache
		private static void ScanTelegramDesktopForSystemDlc(string appData, string localAppData, string userProfile, List<string> hits, ref int scanned)
		{
			string tgFolderName = SysDlcArtifactPaths.Length > 5 ? SysDlcArtifactPaths[5] : "Telegram Desktop";
			string tdataName = SysDlcArtifactPaths.Length > 6 ? SysDlcArtifactPaths[6] : "tdata";
			List<string> tgDirs = new List<string>();
			if (!string.IsNullOrEmpty(userProfile))
			{
				tgDirs.Add(Path.Combine(userProfile, Path.Combine("Downloads", tgFolderName)));
			}
			if (!string.IsNullOrEmpty(appData))
			{
				tgDirs.Add(Path.Combine(appData, Path.Combine(tgFolderName, Path.Combine(tdataName, "user_data"))));
				tgDirs.Add(Path.Combine(appData, Path.Combine(tgFolderName, tdataName)));
				tgDirs.Add(Path.Combine(appData, tgFolderName));
			}
			if (!string.IsNullOrEmpty(localAppData))
			{
				tgDirs.Add(Path.Combine(localAppData, tgFolderName));
			}

			HashSet<string> inspectedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			for (int t = 0; t < tgDirs.Count; t++)
			{
				string dir = tgDirs[t];
				if (!Directory.Exists(dir)) continue;

				Queue<KeyValuePair<string, int>> q = new Queue<KeyValuePair<string, int>>();
				q.Enqueue(new KeyValuePair<string, int>(dir, 0));
				int dirBudget = 800;

				while (q.Count > 0 && dirBudget > 0)
				{
					KeyValuePair<string, int> cur = q.Dequeue();
					try
					{
						string[] files = Directory.GetFiles(cur.Key, "*", SearchOption.TopDirectoryOnly);
						for (int f = 0; f < files.Length && dirBudget > 0; f++)
						{
							dirBudget--;
							scanned++;
							string fp = files[f];
							if (!inspectedFiles.Add(fp)) continue;
							string fnLow = Path.GetFileName(fp).ToLowerInvariant();
							if (MatchesSystemDlcKeyword(fnLow) || IsStrictSafeModExeName(fnLow))
							{
								hits.Add("⛔ [5.01 / 5.08 - SystemDLC в " + tgFolderName + "]: " + fp);
								continue;
							}
							string ext = Path.GetExtension(fnLow);
							if ((ext == ".zip" || ext == ".jar" || ext == ".cfg") && cur.Value <= 2)
							{
								InspectSingleBinaryOrJarForSystemDlc(fp, tgFolderName, hits, ref scanned);
							}
						}
						if (cur.Value < 3)
						{
							string[] subs = Directory.GetDirectories(cur.Key);
							for (int s = 0; s < subs.Length; s++)
							{
								q.Enqueue(new KeyValuePair<string, int>(subs[s], cur.Value + 1));
							}
						}
					}
					catch { }
				}
			}
		}

		// 11. Explorer RunMRU, TypedPaths, ComDlg32, RecentDocs, WinRAR/7-Zip & Amcache
		private static void ScanExplorerRunMruAndOpenSavePidlForSystemDlc(List<string> hits, ref int scanned)
		{
			string runMruName = SysDlcArtifactPaths.Length > 8 ? SysDlcArtifactPaths[8] : "RunMRU";
			string typedName = SysDlcArtifactPaths.Length > 9 ? SysDlcArtifactPaths[9] : "TypedPaths";
			string openSaveName = SysDlcArtifactPaths.Length > 7 ? SysDlcArtifactPaths[7] : "OpenSavePidlMRU";
			string recentDocsName = SysDlcArtifactPaths.Length > 10 ? SysDlcArtifactPaths[10] : "RecentDocs";

			try
			{
				using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\" + runMruName))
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
							if (MatchesSystemDlcKeyword(cmd) || IsStrictSafeModExeName(Path.GetFileName(cmd)))
							{
								hits.Add("⛔ [5.01 / 5.08 - SystemDLC в " + runMruName + " (Win+R)]: " + cmd.TrimEnd('\\', '1'));
							}
						}
					}
				}
			}
			catch { }

			try
			{
				using (RegistryKey tk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\" + typedName))
				{
					if (tk != null)
					{
						string[] vals = tk.GetValueNames();
						for (int i = 0; i < vals.Length; i++)
						{
							scanned++;
							string p = (tk.GetValue(vals[i]) as string ?? "").ToLowerInvariant();
							if (IsExcludedArtifactPath(p)) continue;
							if (MatchesSystemDlcKeyword(p))
							{
								hits.Add("⛔ [5.01 / 5.08 - SystemDLC в " + typedName + " (Проводник)]: " + p);
							}
						}
					}
				}
			}
			catch { }

			try
			{
				using (RegistryKey ck = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\ComDlg32\" + openSaveName))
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
										string mHit = FindSystemDlcHitWithContextFilter(u) ?? FindSystemDlcHitWithContextFilter(a);
										if (!string.IsNullOrEmpty(mHit))
										{
											hits.Add(string.Format("⛔ [5.01 / 5.08 - SystemDLC в {0} ({1})]: {2}", openSaveName, subKeys[s], mHit));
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

			// RecentDocs (root and extensions)
			try
			{
				using (RegistryKey rdk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\" + recentDocsName))
				{
					if (rdk != null)
					{
						List<RegistryKey> rKeys = new List<RegistryKey>();
						rKeys.Add(rdk);
						string[] rSubs = rdk.GetSubKeyNames();
						for (int s = 0; s < rSubs.Length && s < 40; s++)
						{
							try
							{
								RegistryKey sk = rdk.OpenSubKey(rSubs[s]);
								if (sk != null) rKeys.Add(sk);
							}
							catch { }
						}
						for (int k = 0; k < rKeys.Count; k++)
						{
							try
							{
								string[] vals = rKeys[k].GetValueNames();
								for (int v = 0; v < vals.Length; v++)
								{
									if (vals[v] == "MRUListEx") continue;
									scanned++;
									byte[] raw = rKeys[k].GetValue(vals[v]) as byte[];
									if (raw == null || raw.Length == 0) continue;
									string u = HighLevelLuytenHxdEngine.DecodeUtf16LeSafe(raw).ToLowerInvariant();
									string hit = FindSystemDlcHitWithContextFilter(u);
									if (!string.IsNullOrEmpty(hit))
									{
										hits.Add("⛔ [5.01 / 5.08 - SystemDLC в " + recentDocsName + "]: " + hit);
										break;
									}
								}
							}
							finally
							{
								if (k > 0) rKeys[k].Dispose();
							}
						}
					}
				}
			}
			catch { }

			// WinRAR ArcHistory / ExtrPath & 7-Zip FM history
			string[] archRegKeys = new string[]
			{
				@"Software\WinRAR\ArcHistory",
				@"Software\WinRAR\DialogEditHistory\ExtrPath",
				@"Software\WinRAR\DialogEditHistory\ArcPath",
				@"Software\7-Zip\FM",
				@"Software\7-Zip\Compression"
			};
			for (int ak = 0; ak < archRegKeys.Length; ak++)
			{
				try
				{
					using (RegistryKey key = Registry.CurrentUser.OpenSubKey(archRegKeys[ak]))
					{
						if (key == null) continue;
						string[] vns = key.GetValueNames();
						for (int v = 0; v < vns.Length; v++)
						{
							scanned++;
							object obj = key.GetValue(vns[v]);
							string val = (obj is string[]) ? string.Join(" | ", (string[])obj) : (obj != null ? obj.ToString() : "");
							string low = val.ToLowerInvariant();
							if (IsExcludedArtifactPath(low)) continue;
							string hit = FindSystemDlcHitWithContextFilter(low);
							if (!string.IsNullOrEmpty(hit))
							{
								hits.Add("⛔ [5.01 / 5.08 - SystemDLC в истории архиватора]: " + archRegKeys[ak] + " (" + hit + ")");
							}
						}
					}
				}
				catch { }
			}

			// Amcache InventoryApplicationFile (Registry copy if accessible)
			try
			{
				using (RegistryKey amk = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\InventoryApplicationFile"))
				{
					if (amk != null)
					{
						string[] subApps = amk.GetSubKeyNames();
						int cap = Math.Min(subApps.Length, 1500);
						for (int i = 0; i < cap; i++)
						{
							scanned++;
							string lowName = subApps[i].ToLowerInvariant();
							if (MatchesSystemDlcKeyword(lowName))
							{
								hits.Add("⛔ [5.01 / 5.08 - SystemDLC в Amcache InventoryApplicationFile]: " + subApps[i]);
								continue;
							}
							try
							{
								using (RegistryKey appKey = amk.OpenSubKey(subApps[i]))
								{
									if (appKey == null) continue;
									string lp = (appKey.GetValue("LowerCaseLongPath") as string ?? "").ToLowerInvariant();
									if (!IsExcludedArtifactPath(lp) && MatchesSystemDlcKeyword(lp))
									{
										hits.Add("⛔ [5.01 / 5.08 - SystemDLC в Amcache]: " + lp);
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

		// 12. Resourcepacks & Shaderpacks Disguised Payloads (Both .zip AND unpacked directories)
		private static void ScanDisguisedResourcePacksForSystemDlc(List<string> instances, List<string> hits, ref int scanned)
		{
			if (instances == null) return;
			for (int i = 0; i < instances.Count; i++)
			{
				string inst = instances[i];
				if (string.IsNullOrEmpty(inst) || !Directory.Exists(inst)) continue;

				string[] packDirs = new string[]
				{
					Path.Combine(inst, "resourcepacks"),
					Path.Combine(inst, "shaderpacks")
				};
				for (int p = 0; p < packDirs.Length; p++)
				{
					string rpDir = packDirs[p];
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
							if (MatchesSystemDlcKeyword(fnLow) || fnLow.Contains("safemod"))
							{
								hits.Add("⛔ [5.01 - SystemDLC ресурспак/шейдерпак]: " + zipPath);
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
											if (eLow.EndsWith(".class") || eLow.EndsWith(".jar") || eLow.EndsWith(".dll") || eLow.EndsWith(".exe"))
											{
												hits.Add(string.Format("⛔ [5.01 - Исполняемый payload внутри ресурспака]: {0} -> {1}", Path.GetFileName(zipPath), entry.FullName));
												break;
											}
											string mHit = FindMatchedSystemDlcMarker(eLow);
											if (!string.IsNullOrEmpty(mHit) || eLow.EndsWith("system.cfg") || eLow.EndsWith("safemod.cfg"))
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

						// Also inspect unpacked folders inside resourcepacks\ / shaderpacks\
						string[] subDirs = Directory.GetDirectories(rpDir);
						for (int d = 0; d < subDirs.Length && d < 30; d++)
						{
							scanned++;
							string dnLow = Path.GetFileName(subDirs[d]).ToLowerInvariant();
							if (MatchesSystemDlcKeyword(dnLow))
							{
								hits.Add("⛔ [5.01 - SystemDLC распакованная папка ресурспака]: " + subDirs[d]);
								continue;
							}
							try
							{
								string[] innerFiles = Directory.GetFiles(subDirs[d], "*", SearchOption.AllDirectories);
								int fCap = Math.Min(innerFiles.Length, 150);
								for (int inf = 0; inf < fCap; inf++)
								{
									scanned++;
									string iLow = innerFiles[inf].ToLowerInvariant();
									string iFn = Path.GetFileName(iLow);
									if (iFn.EndsWith(".class") || iFn.EndsWith(".jar") || iFn.EndsWith(".dll") || iFn.EndsWith(".exe") ||
										MatchesSystemDlcKeyword(iFn) || iFn == "system.cfg" || iFn == "safemod.cfg")
									{
										hits.Add("⛔ [5.01 - Скрытый payload в папке ресурспака]: " + innerFiles[inf]);
										break;
									}
								}
							}
							catch { }
						}
					}
					catch { }
				}
			}
		}

		// 13. Native NTFS USN Journal Deleted/Renamed Files & Anti-Wipe SafeMode Burst Detector (derbsik34 guide)
		private static void ScanUsnDeletedTracesForSystemDlc(List<string> hits, ref int scanned)
		{
			try
			{
				// A. Anti-wipe & Event 3079 USN journal integrity check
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
							sumLow.Contains("safemod") || pathLow.Contains("safemod"))
						{
							hits.Add(string.Format("⛔ [5.08 - Удаление/вайп SystemDLC в USN Journal]: {0} ({1})", a.Target, a.Description));
						}
					}
				}

				// B. Direct FSCTL_READ_USN_JOURNAL deleted & renamed file records (USN_REASON_FILE_DELETE / RENAME)
				int deniedDrives;
				List<UsnDeletedFileRecord> deleted = DeepUsnJournalAndAntiWipeEngine.QueryRecentDeletedOrRenamedFiles(16, out deniedDrives);
				if ((deleted == null || deleted.Count == 0) && deniedDrives > 0)
				{
					hits.Add(string.Format("ℹ️ Для чтения удалённых файлов из NTFS USN Journal ({0} томов) запустите MCCheatChecker от имени Администратора.", deniedDrives));
				}
				if (deleted != null && deleted.Count > 0)
				{
					DateTime nowUtc = DateTime.UtcNow;
					List<UsnDeletedFileRecord> recentModOrCfgDeletes = new List<UsnDeletedFileRecord>();

					for (int i = 0; i < deleted.Count; i++)
					{
						scanned++;
						UsnDeletedFileRecord rec = deleted[i];
						string fnLow = (rec.FileName ?? "").ToLowerInvariant();
						if (fnLow.Contains("mccheatchecker") || fnLow.Contains("verify_phase") || fnLow.Contains("antigravity")) continue;

						bool isDelete = (rec.Reason & 0x00000200u) != 0;
						string actionStr = isDelete ? "Удаление" : "Переименование";
						string timeStr = rec.TimestampUtc != DateTime.MinValue ? rec.TimestampUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss") : "—";

						string hitMarker = FindMatchedSystemDlcMarker(fnLow);
						if (!string.IsNullOrEmpty(hitMarker) || IsStrictSafeModExeName(fnLow) || fnLow == "system.cfg")
						{
							hits.Add(string.Format("⛔ [5.08 - {0} SystemDLC / SafeMode в NTFS USN Journal ({1})]: {2} [{3}] (маркер: {4})",
								actionStr, rec.DriveLetter, rec.FileName, timeStr, string.IsNullOrEmpty(hitMarker) ? fnLow : hitMarker));
							continue;
						}

						// Disguised optimization mod .jar deleted/renamed within last 60 minutes (SafeMode / DelRoot / panic wipe right before SS)
						if (rec.TimestampUtc != DateTime.MinValue && (nowUtc - rec.TimestampUtc).TotalMinutes <= 60.0)
						{
							string ext = Path.GetExtension(fnLow);
							if (ext == ".jar" || ext == ".dll" || (ext == ".cfg" && !fnLow.StartsWith("settings")) || fnLow.EndsWith(".mixins.json"))
							{
								recentModOrCfgDeletes.Add(rec);
								if (ext == ".jar" && (fnLow.Contains("sodium") || fnLow.Contains("lithium") || fnLow.Contains("ferritecore") || fnLow.Contains("iris") || fnLow.Contains("cheat") || fnLow.Contains("loader")))
								{
									hits.Add(string.Format("⛔ [5.08 - Недавнее {0} JAR-мода в NTFS USN Journal (SafeMode/Panic, {1})]: {2} [{3}]",
										actionStr.ToLowerInvariant(), rec.DriveLetter, rec.FileName, timeStr));
								}
							}
						}
					}

					// SafeMode / DelRoot Mass-Wipe Burst: >= 3 distinct .jar / .cfg / .dll files deleted within 60 seconds in last 60 min
					if (recentModOrCfgDeletes.Count >= 3)
					{
						recentModOrCfgDeletes.Sort(delegate(UsnDeletedFileRecord x, UsnDeletedFileRecord y) { return x.TimestampUtc.CompareTo(y.TimestampUtc); });
						for (int i = 0; i <= recentModOrCfgDeletes.Count - 3; i++)
						{
							if ((recentModOrCfgDeletes[i + 2].TimestampUtc - recentModOrCfgDeletes[i].TimestampUtc).TotalSeconds <= 60.0)
							{
								List<string> sample = new List<string>();
								for (int k = i; k < Math.Min(recentModOrCfgDeletes.Count, i + 6); k++)
								{
									sample.Add(recentModOrCfgDeletes[k].FileName);
								}
								hits.Add(string.Format("⛔ [5.08 - Всплеск массового удаления модов/конфигов (SafeMode / DelRoot Burst) в USN Journal]: {0} ({1})",
									string.Join(", ", sample.ToArray()),
									recentModOrCfgDeletes[i].TimestampUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss")));
								break;
							}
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
			int start = Math.Max(0, matchPos - 64);
			int end = Math.Min(ascii.Length, matchPos + window);
			StringBuilder sb = new StringBuilder();
			for (int i = start; i < end; i++)
			{
				char c = ascii[i];
				if ((c >= 32 && c <= 126) || (c >= 0x0400 && c <= 0x04FF)) sb.Append(c);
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
