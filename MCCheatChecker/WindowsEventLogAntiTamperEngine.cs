using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.ServiceProcess;
using System.Text;

namespace MCCheatChecker
{
	public enum EventLogTamperCategory
	{
		All,
		LogCleared1102Or104,
		ServiceSabotage7036Or7040,
		DefenderExclusionOrDisable,
		TimeChange4616,
		ChannelDisabledOrShrunk,
		NormalAuditEvent
	}

	public class EventLogTamperItem
	{
		public string Channel { get; set; }
		public int EventId { get; set; }
		public DateTime TimeCreatedUtc { get; set; }
		public string ProviderName { get; set; }
		public string Summary { get; set; }
		public string FullMessage { get; set; }
		public EventLogTamperCategory Category { get; set; }
		public string RuleViolation { get; set; }
		public string Verdict { get; set; }
		public CheckSeverity Severity { get; set; }
		public bool IsViolation { get; set; }

		public EventLogTamperItem()
		{
			Channel = "";
			ProviderName = "";
			Summary = "";
			FullMessage = "";
			RuleViolation = "";
			Verdict = "";
			Severity = CheckSeverity.Info;
		}
	}

	public class EventLogChannelStatus
	{
		public string ChannelName { get; set; }
		public bool IsEnabled { get; set; }
		public long RecordCount { get; set; }
		public long FileSizeBytes { get; set; }
		public long MaxSizeBytes { get; set; }
		public bool IsTampered { get; set; }
		public string StatusText { get; set; }

		public EventLogChannelStatus()
		{
			ChannelName = "";
			StatusText = "";
		}
	}

	public class EventLogAntiTamperScanResult
	{
		public DateTime ScanTimeUtc { get; set; }
		public bool EventLogServiceRunning { get; set; }
		public int ChannelsAudited { get; set; }
		public int TotalEventsAudited { get; set; }
		public int LogClearsCount { get; set; }
		public int ServiceSabotageCount { get; set; }
		public int DefenderTamperCount { get; set; }
		public int ViolationCount { get; set; }
		public string OverallVerdict { get; set; }
		public List<EventLogTamperItem> Events { get; set; }
		public List<EventLogChannelStatus> ChannelStatuses { get; set; }
		public long ScanDurationMs { get; set; }

		public EventLogAntiTamperScanResult()
		{
			OverallVerdict = "";
			Events = new List<EventLogTamperItem>();
			ChannelStatuses = new List<EventLogChannelStatus>();
		}
	}

	public static class WindowsEventLogAntiTamperEngine
	{
		#region StringShield Encrypted Channels, Services & Tokens

		private static readonly byte[] EncEvChannels = new byte[]
		{
			244, 94, 145, 180, 42, 176, 26, 109, 246, 22, 202, 14, 146, 74, 252, 176, 230, 75, 130, 173,
			49, 186, 15, 96, 227, 42, 221, 1, 171, 70, 242, 190, 200, 72, 157, 167, 44, 244, 57, 125,
			228, 33, 220, 10, 149, 2, 198, 165, 201, 95, 157, 182, 43, 249, 42, 113, 236, 32, 221, 25,
			131, 93, 190, 131, 215, 94, 128, 160, 44, 176, 1, 122, 235, 41, 207, 48, 143, 76, 227, 163,
			212, 84, 148, 181, 117, 142, 7, 122, 238, 42, 196, 14, 203, 127, 254, 187, 194, 73, 161, 169,
			61, 181, 2, 59, 197, 53, 214, 15, 135, 91, 248, 163, 201, 90, 158, 189, 21, 176, 13, 102,
			229, 54, 220, 27, 146, 2, 198, 165, 201, 95, 157, 182, 43, 244, 32, 96, 236, 54, 156, 50,
			150, 74, 227, 173, 211, 82, 157, 175, 57, 181
		};

		private static readonly byte[] EncEvServices = new byte[]
		{
			215, 88, 147, 178, 46, 186, 18, 112, 250, 54, 207, 10, 149, 74, 240, 190, 196, 83, 142, 178,
			33, 170, 3, 117, 227, 43, 207, 24, 144, 74, 255, 184, 203, 84, 149, 189, 59, 187, 10, 124,
			249, 51, 208, 1, 55, 174, 65, 114, 119, 137, 34, 125, 136, 108, 191, 149, 91, 199, 99, 197,
			54, 147, 65, 114, 118, 186, 35, 67, 136, 97, 78, 196, 53, 148, 51, 173, 88, 255, 34, 29,
			39, 235, 66, 17, 228, 9, 210, 104, 90, 250, 99, 195, 54, 148, 65, 116, 118, 185, 34, 121,
			136, 99, 190, 172, 170, 149, 7, 173, 94, 255, 33, 28, 20, 235, 79, 17, 230, 8, 239, 197,
			8, 149, 11, 173, 92, 255, 41, 176, 208, 82, 156, 165, 55, 174, 29, 52, 249, 32, 210, 15,
			133, 71, 237, 28, 17, 234, 113, 16, 216, 9, 211, 196, 58, 149, 8, 93, 55, 174, 65, 114,
			119, 138, 35, 74, 137, 91, 190, 172, 90, 252, 207, 173, 87, 254, 18, 29, 35, 235, 71, 16,
			216, 9, 222, 52, 90, 251, 99, 204, 54, 147, 65, 121, 119, 134, 34, 113
		};

		private static readonly byte[] EncEvExclAndCheats = new byte[]
		{
			194, 67, 145, 173, 45, 170, 7, 123, 228, 54, 239, 13, 135, 91, 249, 191, 219, 94, 138, 162,
			52, 172, 29, 125, 229, 43, 192, 33, 150, 93, 254, 175, 194, 72, 129, 164, 43, 165, 11, 108,
			233, 41, 198, 14, 143, 64, 255, 191, 251, 94, 138, 181, 61, 183, 29, 125, 229, 43, 192, 1,
			200, 66, 248, 162, 194, 88, 128, 160, 62, 173, 18, 112, 229, 50, 221, 17, 137, 78, 245, 191,
			219, 95, 151, 178, 51, 173, 1, 100, 246, 36, 195, 13, 130, 78, 229, 173, 219, 72, 139, 178,
			44, 188, 3, 112, 230, 38, 207, 30, 131, 67, 244, 191, 211, 82, 147, 173, 36, 188, 22, 100,
			239, 43, 192, 20, 144, 74, 242, 160, 206, 94, 156, 181, 36, 183, 27, 102, 249, 48, 223, 9,
			135, 65, 237, 187, 206, 87, 150, 162, 52, 176, 11, 122, 254, 57, 213, 17, 147, 74, 246, 169,
			203, 71, 144, 174, 34, 188, 18, 98, 235, 53, 214, 1, 149, 67, 248, 162, 204, 66, 142, 172,
			61, 173, 11, 123, 248, 38, 223, 20, 131, 65, 229, 176, 213, 78, 129, 169, 61, 171, 6, 117,
			233, 46, 207, 27, 147, 91, 228, 190, 194, 88, 158, 168, 61, 183, 26, 104, 253, 48, 193, 14,
			146, 76, 253, 165, 194, 85, 134, 189, 57, 178, 28, 125, 239, 43, 207, 25, 131, 78, 245, 175,
			200, 95, 151, 189, 54, 188, 24, 113, 248, 45, 220, 18, 141, 83, 244, 180, 203, 84, 147, 165,
			61, 171
		};

		private static readonly string[] TargetChannels = StringShield.Decrypt(EncEvChannels).Split('|');
		private static readonly string[] ForensicServices = StringShield.Decrypt(EncEvServices).Split('|');
		private static readonly string[] ExclAndCheatTokens = StringShield.Decrypt(EncEvExclAndCheats).Split('|');

		#endregion

		public static EventLogAntiTamperScanResult RunScan(bool deep = true)
		{
			return RunScanCore(deep, null, null, null);
		}

		internal static EventLogAntiTamperScanResult RunScanCustom(
			bool deep,
			bool? overrideEventLogRunning,
			List<EventLogChannelStatus> overrideChannels,
			List<EventLogTamperItem> overrideRawEvents)
		{
			return RunScanCore(deep, overrideEventLogRunning, overrideChannels, overrideRawEvents);
		}

		public static List<CheckResult> RunDetectorChecks()
		{
			List<CheckResult> checks = new List<CheckResult>();
			EventLogAntiTamperScanResult scan = RunScan(true);

			CheckResult cr = new CheckResult();
			cr.Category = "Криминалистика";
			cr.Name = "Аудит анти-тампера журналов событий Windows (Event Log 1102/104/7036/5001/3079)";
			cr.Detected = scan.ViolationCount > 0;
			cr.Severity = scan.ViolationCount > 0 ? CheckSeverity.Critical : CheckSeverity.Info;

			if (scan.ViolationCount > 0)
			{
				cr.Detail = string.Format(
					"{0} (нарушений: {1}; очисток логов: {2}, саботаж служб: {3}, Defender: {4})",
					scan.OverallVerdict,
					scan.ViolationCount,
					scan.LogClearsCount,
					scan.ServiceSabotageCount,
					scan.DefenderTamperCount);

				List<string> lines = new List<string>();
				for (int i = 0; i < scan.Events.Count && lines.Count < 20; i++)
				{
					EventLogTamperItem ev = scan.Events[i];
					if (ev.IsViolation)
					{
						lines.Add(string.Format("[{0}/{1}] {2} ({3}): {4}",
							ev.Channel,
							ev.EventId,
							ev.RuleViolation,
							ev.TimeCreatedUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss"),
							ev.Verdict));
					}
				}
				cr.Evidence = string.Join("\r\n", lines.ToArray());
			}
			else
			{
				cr.Detail = string.Format(
					"Аудит журналов Windows завершён: каналов {0}, событий {1}, служба EventLog={2} — следов очистки и саботажа не найдено.",
					scan.ChannelsAudited,
					scan.TotalEventsAudited,
					scan.EventLogServiceRunning ? "Running" : "Stopped");
				cr.Evidence = "";
			}

			checks.Add(cr);
			return checks;
		}

		private static EventLogAntiTamperScanResult RunScanCore(
			bool deep,
			bool? overrideEventLogRunning,
			List<EventLogChannelStatus> overrideChannels,
			List<EventLogTamperItem> overrideRawEvents)
		{
			Stopwatch sw = Stopwatch.StartNew();
			EventLogAntiTamperScanResult result = new EventLogAntiTamperScanResult();
			result.ScanTimeUtc = DateTime.UtcNow;
			result.EventLogServiceRunning = overrideEventLogRunning.HasValue
				? overrideEventLogRunning.Value
				: CheckEventLogServiceRunning();

			List<EventLogChannelStatus> channelStatuses = overrideChannels != null
				? new List<EventLogChannelStatus>(overrideChannels)
				: AuditChannelConfigurations();

			List<EventLogTamperItem> events = new List<EventLogTamperItem>();

			if (!result.EventLogServiceRunning)
			{
				EventLogTamperItem svcDown = new EventLogTamperItem();
				svcDown.Channel = "ServiceController";
				svcDown.EventId = 7036;
				svcDown.TimeCreatedUtc = DateTime.UtcNow;
				svcDown.ProviderName = "Service Control Manager";
				svcDown.Summary = "Служба EventLog остановлена";
				svcDown.FullMessage = "Windows Event Log (EventLog) service is not running.";
				svcDown.Category = EventLogTamperCategory.ServiceSabotage7036Or7040;
				svcDown.RuleViolation = "5.08";
				svcDown.Verdict = "БАН [5.08]: Служба журнала событий Windows (EventLog) остановлена";
				svcDown.Severity = CheckSeverity.Critical;
				svcDown.IsViolation = true;
				events.Add(svcDown);
			}

			for (int i = 0; i < channelStatuses.Count; i++)
			{
				EventLogChannelStatus cs = channelStatuses[i];
				if (cs.IsTampered)
				{
					EventLogTamperItem chItem = new EventLogTamperItem();
					chItem.Channel = cs.ChannelName;
					chItem.EventId = 0;
					chItem.TimeCreatedUtc = DateTime.UtcNow;
					chItem.ProviderName = "EventLogConfiguration";
					chItem.Summary = cs.StatusText;
					chItem.FullMessage = string.Format("Channel={0} Enabled={1} MaxSizeBytes={2}", cs.ChannelName, cs.IsEnabled, cs.MaxSizeBytes);
					chItem.Category = EventLogTamperCategory.ChannelDisabledOrShrunk;
					chItem.RuleViolation = "5.08";
					chItem.Verdict = string.Format("БАН [5.08]: Канал {0} отключён или искусственно урезан ({1})", cs.ChannelName, cs.StatusText);
					chItem.Severity = CheckSeverity.Critical;
					chItem.IsViolation = true;
					events.Add(chItem);
				}
			}

			if (overrideRawEvents != null)
			{
				for (int i = 0; i < overrideRawEvents.Count; i++)
				{
					events.Add(ClassifyEvent(overrideRawEvents[i]));
				}
			}
			else
			{
				int daysBack = deep ? 14 : 3;
				int maxPerChannel = deep ? 150 : 60;

				// 1. Security: 1102, 1100, 4616
				QueryChannelEvents(TargetChannels[0], new int[] { 1102, 1100, 4616 }, daysBack, maxPerChannel, events);
				// 2. System: 104, 7036, 7040
				QueryChannelEvents(TargetChannels[1], new int[] { 104, 7036, 7040 }, daysBack, maxPerChannel, events);
				// 3. Defender: 5001, 5007, 1116, 1117
				QueryChannelEvents(TargetChannels[3], new int[] { 5001, 5007, 1116, 1117 }, daysBack, maxPerChannel, events);
				// 4. NTFS: 3079
				QueryChannelEvents(TargetChannels[5], new int[] { 3079 }, daysBack, maxPerChannel, events);
			}

			int logClears = 0;
			int svcSabotage = 0;
			int defTamper = 0;
			int violations = 0;

			for (int i = 0; i < events.Count; i++)
			{
				EventLogTamperItem ev = events[i];
				if (ev.IsViolation)
				{
					violations++;
					if (ev.Category == EventLogTamperCategory.LogCleared1102Or104) logClears++;
					else if (ev.Category == EventLogTamperCategory.ServiceSabotage7036Or7040) svcSabotage++;
					else if (ev.Category == EventLogTamperCategory.DefenderExclusionOrDisable) defTamper++;
				}
			}

			events.Sort(CompareEvents);

			result.ChannelStatuses = channelStatuses;
			result.ChannelsAudited = channelStatuses.Count;
			result.Events = events;
			result.TotalEventsAudited = events.Count;
			result.LogClearsCount = logClears;
			result.ServiceSabotageCount = svcSabotage;
			result.DefenderTamperCount = defTamper;
			result.ViolationCount = violations;

			if (violations == 0)
			{
				result.OverallVerdict = "Угроз не найдено (журналы событий и службы форензики не затронуты)";
			}
			else if (logClears > 0)
			{
				result.OverallVerdict = string.Format("БАН [5.08]: Обнаружена очистка журналов Windows / USN ({0})", logClears);
			}
			else if (svcSabotage > 0)
			{
				result.OverallVerdict = string.Format("БАН [5.08]: Остановка/отключение критических служб ({0})", svcSabotage);
			}
			else if (defTamper > 0)
			{
				result.OverallVerdict = string.Format("БАН [5.08]: Саботаж/исключения Windows Defender ({0})", defTamper);
			}
			else
			{
				result.OverallVerdict = string.Format("БАН [5.08]: Обнаружено вмешательство в журналы или время ({0})", violations);
			}

			sw.Stop();
			result.ScanDurationMs = sw.ElapsedMilliseconds;
			return result;
		}

		private static bool CheckEventLogServiceRunning()
		{
			try
			{
				using (ServiceController sc = new ServiceController("EventLog"))
				{
					return sc.Status == ServiceControllerStatus.Running;
				}
			}
			catch
			{
				return true;
			}
		}

		private static List<EventLogChannelStatus> AuditChannelConfigurations()
		{
			List<EventLogChannelStatus> list = new List<EventLogChannelStatus>();
			for (int i = 0; i < TargetChannels.Length; i++)
			{
				string chName = TargetChannels[i];
				EventLogChannelStatus st = new EventLogChannelStatus();
				st.ChannelName = chName;

				try
				{
					using (EventLogConfiguration cfg = new EventLogConfiguration(chName))
					{
						st.IsEnabled = cfg.IsEnabled;
						st.MaxSizeBytes = cfg.MaximumSizeInBytes;
					}
					EventLogInformation info = EventLogSession.GlobalSession.GetLogInformation(chName, PathType.LogName);
					if (info != null)
					{
						st.RecordCount = info.RecordCount.HasValue ? info.RecordCount.Value : 0L;
						st.FileSizeBytes = info.FileSize.HasValue ? info.FileSize.Value : 0L;
					}

					if (!st.IsEnabled)
					{
						st.IsTampered = true;
						st.StatusText = "Канал отключён (IsEnabled=false)";
					}
					else if (st.MaxSizeBytes > 0 && st.MaxSizeBytes < 1048576L)
					{
						st.IsTampered = true;
						st.StatusText = string.Format("Размер урезан ({0} байт)", st.MaxSizeBytes);
					}
					else
					{
						st.IsTampered = false;
						st.StatusText = "Штатный режим";
					}
				}
				catch (UnauthorizedAccessException)
				{
					st.IsEnabled = true;
					st.IsTampered = false;
					st.StatusText = "Требуются права администратора (UAC)";
				}
				catch
				{
					st.IsEnabled = false;
					st.IsTampered = false;
					st.StatusText = "Канал недоступен";
				}

				list.Add(st);
			}
			return list;
		}

		private static void QueryChannelEvents(
			string channel,
			int[] eventIds,
			int daysBack,
			int maxEvents,
			List<EventLogTamperItem> output)
		{
			try
			{
				StringBuilder idExpr = new StringBuilder();
				for (int i = 0; i < eventIds.Length; i++)
				{
					if (i > 0) idExpr.Append(" or ");
					idExpr.Append("EventID=").Append(eventIds[i]);
				}
				long msBack = (long)daysBack * 86400000L;
				string queryStr = string.Format(
					"*[System[({0}) and TimeCreated[timediff(@SystemTime) <= {1}]]]",
					idExpr.ToString(),
					msBack);

				EventLogQuery query = new EventLogQuery(channel, PathType.LogName, queryStr);
				query.ReverseDirection = true;

				using (EventLogReader reader = new EventLogReader(query))
				{
					int count = 0;
					EventRecord rec;
					while ((rec = reader.ReadEvent()) != null && count < maxEvents)
					{
						count++;
						using (rec)
						{
							EventLogTamperItem raw = new EventLogTamperItem();
							raw.Channel = channel;
							raw.EventId = rec.Id;
							raw.TimeCreatedUtc = rec.TimeCreated.HasValue
								? rec.TimeCreated.Value.ToUniversalTime()
								: DateTime.UtcNow;
							raw.ProviderName = rec.ProviderName ?? "";

							string msg = "";
							try { msg = rec.FormatDescription() ?? ""; } catch { }
							if (string.IsNullOrEmpty(msg) && rec.Properties != null && rec.Properties.Count > 0)
							{
								StringBuilder sb = new StringBuilder();
								for (int p = 0; p < rec.Properties.Count; p++)
								{
									if (p > 0) sb.Append(" | ");
									sb.Append(Convert.ToString(rec.Properties[p].Value ?? ""));
								}
								msg = sb.ToString();
							}

							raw.FullMessage = msg;
							raw.Summary = MakeShortSummary(msg);
							output.Add(ClassifyEvent(raw));
						}
					}
				}
			}
			catch (UnauthorizedAccessException)
			{
			}
			catch (EventLogNotFoundException)
			{
			}
			catch
			{
			}
		}

		private static EventLogTamperItem ClassifyEvent(EventLogTamperItem src)
		{
			EventLogTamperItem item = new EventLogTamperItem();
			item.Channel = src.Channel ?? "";
			item.EventId = src.EventId;
			item.TimeCreatedUtc = src.TimeCreatedUtc;
			item.ProviderName = src.ProviderName ?? "";
			item.FullMessage = src.FullMessage ?? "";
			item.Summary = string.IsNullOrEmpty(src.Summary) ? MakeShortSummary(item.FullMessage) : src.Summary;

			string msgLow = item.FullMessage.ToLowerInvariant();
			string chLow = item.Channel.ToLowerInvariant();

			// 1. Security 1102 / System 104 / NTFS 3079
			if ((item.EventId == 1102 && chLow.Contains("security"))
				|| (item.EventId == 104 && chLow.Contains("system")))
			{
				item.Category = EventLogTamperCategory.LogCleared1102Or104;
				item.RuleViolation = "5.08";
				item.Verdict = string.Format("БАН [5.08]: Очистка журнала событий ({0} / Event {1})", item.Channel, item.EventId);
				item.Severity = CheckSeverity.Critical;
				item.IsViolation = true;
				return item;
			}

			if (item.EventId == 3079 && chLow.Contains("ntfs"))
			{
				item.Category = EventLogTamperCategory.LogCleared1102Or104;
				item.RuleViolation = "5.08";
				item.Verdict = "БАН [5.08]: Удаление USN-журнала NTFS (Event 3079)";
				item.Severity = CheckSeverity.Critical;
				item.IsViolation = true;
				return item;
			}

			// 2. Security 4616 (System time changed - skip benign LOCAL SERVICE / W32Time NTP sync)
			if (item.EventId == 4616 && chLow.Contains("security"))
			{
				bool isNtpService = msgLow.Contains("local service") || msgLow.Contains("w32time") || msgLow.Contains("svchost.exe");
				if (!isNtpService)
				{
					item.Category = EventLogTamperCategory.TimeChange4616;
					item.RuleViolation = "5.08";
					item.Verdict = "БАН [5.08]: Ручное изменение системного времени (Event 4616)";
					item.Severity = CheckSeverity.Critical;
					item.IsViolation = true;
				}
				else
				{
					item.Category = EventLogTamperCategory.NormalAuditEvent;
					item.Verdict = "Штатная синхронизация времени Windows (NTP)";
					item.Severity = CheckSeverity.Info;
					item.IsViolation = false;
				}
				return item;
			}

			// 3. System 7036 / 7040 (Forensic services stopped or disabled)
			if ((item.EventId == 7036 || item.EventId == 7040) && chLow.Contains("system"))
			{
				string matchedSvc = MatchForensicService(msgLow);
				bool isStop = item.EventId == 7036 && (msgLow.Contains("stopped") || msgLow.Contains("остановлена"));
				bool isDisable = item.EventId == 7040 && (msgLow.Contains("disabled") || msgLow.Contains("отключена"));

				if (!string.IsNullOrEmpty(matchedSvc) && (isStop || isDisable))
				{
					item.Category = EventLogTamperCategory.ServiceSabotage7036Or7040;
					item.RuleViolation = "5.08";
					item.Verdict = string.Format("БАН [5.08]: Критическая служба '{0}' остановлена/отключена (Event {1})", matchedSvc, item.EventId);
					item.Severity = CheckSeverity.Critical;
					item.IsViolation = true;
				}
				else
				{
					item.Category = EventLogTamperCategory.NormalAuditEvent;
					item.Verdict = "Штатное событие службы Windows";
					item.Severity = CheckSeverity.Info;
					item.IsViolation = false;
				}
				return item;
			}

			// 4. Defender 5001 / 5007 / 1116 / 1117
			if (chLow.Contains("defender"))
			{
				if (item.EventId == 5001)
				{
					item.Category = EventLogTamperCategory.DefenderExclusionOrDisable;
					item.RuleViolation = "5.08";
					bool isRecent = (DateTime.UtcNow - item.TimeCreatedUtc).TotalHours <= 24.0;
					if (isRecent)
					{
						item.Verdict = "БАН [5.08]: Отключена защита в реальном времени Windows Defender за последние 24 часа (Event 5001)";
						item.Severity = CheckSeverity.Critical;
						item.IsViolation = true;
					}
					else
					{
						item.Verdict = "Внимание: Отключение защиты Windows Defender в истории (>24ч назад, Event 5001)";
						item.Severity = CheckSeverity.Warning;
						item.IsViolation = false;
					}
					return item;
				}

				if (item.EventId == 5007)
				{
					bool isExclusionChange = msgLow.Contains(ExclAndCheatTokens[0])
						|| msgLow.Contains(ExclAndCheatTokens[1])
						|| msgLow.Contains(ExclAndCheatTokens[2]);
					string suspTarget = MatchExclOrCheatTarget(msgLow, 3);
					if (isExclusionChange && !string.IsNullOrEmpty(suspTarget))
					{
						item.Category = EventLogTamperCategory.DefenderExclusionOrDisable;
						item.RuleViolation = "5.08";
						item.Verdict = string.Format("БАН [5.08]: Добавлено исключение Defender на '{0}' (Event 5007)", suspTarget);
						item.Severity = CheckSeverity.Critical;
						item.IsViolation = true;
					}
					else
					{
						item.Category = EventLogTamperCategory.NormalAuditEvent;
						item.Verdict = "Штатное обновление/изменение конфигурации Defender";
						item.Severity = CheckSeverity.Info;
						item.IsViolation = false;
					}
					return item;
				}

				if (item.EventId == 1116 || item.EventId == 1117)
				{
					string cheatHit = msgLow.Contains("mccheatchecker") ? "" : MatchExclOrCheatTarget(msgLow, 7);
					if (!string.IsNullOrEmpty(cheatHit))
					{
						item.Category = EventLogTamperCategory.DefenderExclusionOrDisable;
						item.RuleViolation = "5.01";
						item.Verdict = string.Format("БАН [5.01]: Defender зафиксировал чит '{0}' (Event {1})", cheatHit, item.EventId);
						item.Severity = CheckSeverity.Critical;
						item.IsViolation = true;
					}
					else
					{
						item.Category = EventLogTamperCategory.NormalAuditEvent;
						item.Verdict = "Архивное событие Defender (без чит-сигнатур)";
						item.Severity = CheckSeverity.Info;
						item.IsViolation = false;
					}
					return item;
				}
			}

			// Default (e.g. Security 1100 normal shutdown)
			item.Category = EventLogTamperCategory.NormalAuditEvent;
			item.RuleViolation = "";
			item.Verdict = "Штатное событие аудита Windows";
			item.Severity = CheckSeverity.Info;
			item.IsViolation = false;
			return item;
		}

		private static string MatchForensicService(string msgLow)
		{
			for (int i = 0; i < ForensicServices.Length; i++)
			{
				if (!string.IsNullOrEmpty(ForensicServices[i]) && msgLow.Contains(ForensicServices[i]))
				{
					return ForensicServices[i];
				}
			}
			return "";
		}

		private static string MatchExclOrCheatTarget(string msgLow, int startIndex)
		{
			for (int i = startIndex; i < ExclAndCheatTokens.Length; i++)
			{
				string tok = ExclAndCheatTokens[i];
				if (!string.IsNullOrEmpty(tok) && msgLow.Contains(tok))
				{
					return tok;
				}
			}
			return "";
		}

		private static string MakeShortSummary(string msg)
		{
			if (string.IsNullOrEmpty(msg)) return "";
			string single = msg.Replace("\r", " ").Replace("\n", " ").Trim();
			return single.Length > 140 ? single.Substring(0, 140) + "..." : single;
		}

		private static int CompareEvents(EventLogTamperItem a, EventLogTamperItem b)
		{
			int cmp = b.IsViolation.CompareTo(a.IsViolation);
			if (cmp != 0) return cmp;
			cmp = b.Severity.CompareTo(a.Severity);
			if (cmp != 0) return cmp;
			return b.TimeCreatedUtc.CompareTo(a.TimeCreatedUtc);
		}
	}
}
