using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Management;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace MCCheatChecker
{
	public enum MultiAccountCategory
	{
		All,
		WindowsUsers,
		HiddenOrSessions,
		CrossProfileMc,
		MicrosoftXbox,
		LauncherAndDiscord,
		Violations
	}

	public class MultiAccountEvidenceItem
	{
		public string AccountOrTarget { get; set; }
		public MultiAccountCategory Category { get; set; }
		public string Source { get; set; }
		public string ProfileOrPath { get; set; }
		public string TimeOrStatus { get; set; }
		public string Verdict { get; set; }
		public string RuleViolation { get; set; }
		public string Description { get; set; }
		public string FullDetails { get; set; }
		public CheckSeverity Severity { get; set; }
		public bool IsViolation { get; set; }
	}

	public class MultiAccountScanSummary
	{
		public List<MultiAccountEvidenceItem> Items { get; set; }
		public int TotalItems { get; set; }
		public int WindowsUserCount { get; set; }
		public int HiddenOrDualSessionCount { get; set; }
		public int CrossProfileHitCount { get; set; }
		public int MicrosoftAccountCount { get; set; }
		public int McAltAccountCount { get; set; }
		public int ViolationCount { get; set; }
		public string ScanDurationMs { get; set; }

		public MultiAccountScanSummary()
		{
			Items = new List<MultiAccountEvidenceItem>();
			ScanDurationMs = "0";
		}
	}

	public static class WindowsMultiAccountForensicsEngine
	{
		private static readonly Regex JsonAccountNameRegex = new Regex(@"""(?:name|username|displayName|minecraftName)""\s*:\s*""([A-Za-z0-9_]{3,16})""", RegexOptions.Compiled);
		private static readonly Regex JsonDisplayNameOnlyRegex = new Regex(@"""(?:displayName|username|minecraftName)""\s*:\s*""([A-Za-z0-9_]{3,16})""", RegexOptions.Compiled);
		private static readonly Regex WmiAccountExtractRegex = new Regex(@"Domain=""([^""]+)"",Name=""([^""]+)""", RegexOptions.Compiled | RegexOptions.IgnoreCase);
		private static readonly Regex WmiLogonIdRegex = new Regex(@"LogonId=""([^""]+)""", RegexOptions.Compiled | RegexOptions.IgnoreCase);

		public static MultiAccountScanSummary RunScan(bool includeInformational = true)
		{
			return RunScanCustom(includeInformational, null, null, null, null, null);
		}

		public static MultiAccountScanSummary RunScanCustom(
			bool includeInformational,
			string[] extraWindowsUsers,
			Dictionary<string, int> specialAccountsOverride,
			string[] extraSessionUsers,
			string customUsersRoot,
			string customLauncherAccountsJson)
		{
			Stopwatch sw = Stopwatch.StartNew();
			MultiAccountScanSummary summary = new MultiAccountScanSummary();

			try
			{
				if (PlatformHelper.IsWindows)
				{
					AuditWindowsUsersAndHiddenAccounts(summary, includeInformational, extraWindowsUsers, specialAccountsOverride);
					AuditLogonSessionsManaged(summary, includeInformational, extraSessionUsers);
					AuditCrossProfileMinecraftAndCheats(summary, includeInformational, customUsersRoot);
					AuditSecurityAccountEvents(summary, includeInformational);
					AuditMicrosoftAndXboxMetadata(summary, includeInformational);
				}
			}
			catch { }

			try
			{
				AuditLauncherAndDiscordAccounts(summary, includeInformational, customLauncherAccountsJson);
			}
			catch { }

			FinalizeSummary(summary, sw);
			return summary;
		}

		public static List<CheckResult> RunDetectorChecks()
		{
			List<CheckResult> results = new List<CheckResult>();
			try
			{
				MultiAccountScanSummary summary = RunScan(true);
				List<MultiAccountEvidenceItem> blockingViolations = new List<MultiAccountEvidenceItem>();
				for (int i = 0; i < summary.Items.Count; i++)
				{
					if (summary.Items[i].IsViolation)
					{
						blockingViolations.Add(summary.Items[i]);
					}
				}

				if (blockingViolations.Count > 0)
				{
					CheckSeverity topSev = CheckSeverity.Warning;
					List<string> lines = new List<string>();
					for (int i = 0; i < blockingViolations.Count; i++)
					{
						MultiAccountEvidenceItem it = blockingViolations[i];
						if (it.Severity == CheckSeverity.Critical) topSev = CheckSeverity.Critical;
						if (lines.Count < 40)
						{
							lines.Add(string.Format("[{0} | {1} | {2}] {3}: {4}",
								it.RuleViolation, it.Source, it.AccountOrTarget, it.Verdict, it.Description));
						}
					}

					results.Add(new CheckResult
					{
						Category = "ОС / Мультиаккаунты",
						Name = "Аудит вторых учётных записей Windows, скрытых профилей и сессий (5.08)",
						Detected = true,
						Severity = topSev,
						Detail = string.Format(
							"Выявлены подозрительные следы второго профиля/сессии Windows: нарушений {0} (Юзеры={1}, Скрытые/Сессии={2}, Другие профили={3}, MS/Xbox={4}, MC альты={5})",
							summary.ViolationCount, summary.WindowsUserCount, summary.HiddenOrDualSessionCount,
							summary.CrossProfileHitCount, summary.MicrosoftAccountCount, summary.McAltAccountCount),
						Evidence = string.Join("\r\n", lines.ToArray())
					});
				}
				else
				{
					results.Add(new CheckResult
					{
						Category = "ОС / Мультиаккаунты",
						Name = "Аудит вторых учётных записей Windows, скрытых профилей и сессий (5.08)",
						Detected = false,
						Severity = CheckSeverity.Info,
						Detail = string.Format(
							"Мульти-аккаунт и скрытых профилей Windows не выявлено ({0} мс): активных пользователей Windows={1}, двойных сессий={2}, чужих профилей MC={3}, объектов={4}.",
							summary.ScanDurationMs, summary.WindowsUserCount, summary.HiddenOrDualSessionCount,
							summary.CrossProfileHitCount, summary.TotalItems),
						Evidence = "Проверены локальные учётные записи Windows, ProfileList, скрытые профили экрана входа, активные сессии WMI, профили C:\\Users, EventLog 4720/4722/4624, метаданные MS/Xbox и аккаунты лаунчеров."
					});
				}
			}
			catch (Exception ex)
			{
				results.Add(new CheckResult
				{
					Category = "ОС / Мультиаккаунты",
					Name = "Аудит вторых учётных записей Windows и скрытых профилей",
					Detected = false,
					Severity = CheckSeverity.Info,
					Detail = "Аудит завершён с исключением: " + ex.Message,
					Evidence = ""
				});
			}
			return results;
		}

		#region 1. Windows Users & Hidden Login Profiles

		private static void AuditWindowsUsersAndHiddenAccounts(
			MultiAccountScanSummary summary,
			bool includeInformational,
			string[] extraUsers,
			Dictionary<string, int> specialAccountsOverride)
		{
			List<string> activeHumanUsers = new List<string>();
			string currentUser = Environment.UserName ?? "";

			try
			{
				using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT Name, Disabled, SID, Status FROM Win32_UserAccount WHERE LocalAccount = True"))
				{
					foreach (ManagementObject obj in searcher.Get())
					{
						string name = (obj["Name"] ?? "").ToString();
						string sid = (obj["SID"] ?? "").ToString();
						bool disabled = false;
						try { disabled = obj["Disabled"] != null && Convert.ToBoolean(obj["Disabled"]); } catch { }

						if (IsBuiltInDisabledSystemAccount(name, sid, disabled)) continue;

						activeHumanUsers.Add(name);
						bool isCurrent = name.Equals(currentUser, StringComparison.OrdinalIgnoreCase);

						if (includeInformational && isCurrent)
						{
							summary.Items.Add(new MultiAccountEvidenceItem
							{
								AccountOrTarget = name,
								Category = MultiAccountCategory.WindowsUsers,
								Source = "Win32_UserAccount",
								ProfileOrPath = sid,
								TimeOrStatus = disabled ? "Отключён" : "Активен (Текущий)",
								Verdict = "Основная учётная запись Windows",
								RuleViolation = "ИНФО",
								Description = "Текущий активный локальный пользователь ОС: " + name,
								FullDetails = "SID: " + sid + "\r\nСтатус: " + (obj["Status"] ?? ""),
								Severity = CheckSeverity.Info,
								IsViolation = false
							});
						}
					}
				}
			}
			catch { }

			if (extraUsers != null)
			{
				for (int i = 0; i < extraUsers.Length; i++)
				{
					if (!string.IsNullOrEmpty(extraUsers[i]) && !ContainsIgnoreCase(activeHumanUsers, extraUsers[i]))
					{
						activeHumanUsers.Add(extraUsers[i]);
					}
				}
			}

			summary.WindowsUserCount = activeHumanUsers.Count;

			for (int i = 0; i < activeHumanUsers.Count; i++)
			{
				string uname = activeHumanUsers[i];
				if (uname.Equals(currentUser, StringComparison.OrdinalIgnoreCase)) continue;

				summary.Items.Add(new MultiAccountEvidenceItem
				{
					AccountOrTarget = uname,
					Category = MultiAccountCategory.WindowsUsers,
					Source = "Win32_UserAccount",
					ProfileOrPath = @"C:\Users\" + uname,
					TimeOrStatus = "Включена (2-й профиль)",
					Verdict = "Вторая активная учётная запись Windows",
					RuleViolation = "ПРОВЕРКА",
					Description = "На ПК включена вторая локальная учётная запись Windows: '" + uname + "'. Проверьте профиль на читы/твинки.",
					FullDetails = "Локальный пользователь " + uname + " активен в системе.",
					Severity = CheckSeverity.Warning,
					IsViolation = true
				});
			}

			try
			{
				using (RegistryKey profKey = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList"))
				{
					if (profKey != null)
					{
						string[] sids = profKey.GetSubKeyNames();
						for (int i = 0; i < sids.Length; i++)
						{
							if (!sids[i].StartsWith("S-1-5-21-", StringComparison.OrdinalIgnoreCase)) continue;
							try
							{
								using (RegistryKey sk = profKey.OpenSubKey(sids[i]))
								{
									string imgPath = (sk != null ? (sk.GetValue("ProfileImagePath") ?? "").ToString() : "");
									if (string.IsNullOrEmpty(imgPath)) continue;
									string dirName = Path.GetFileName(imgPath.TrimEnd('\\'));
									if (!dirName.Equals(currentUser, StringComparison.OrdinalIgnoreCase) &&
										!IsBuiltInAccountName(dirName) &&
										!ContainsIgnoreCase(activeHumanUsers, dirName))
									{
										summary.WindowsUserCount++;
										summary.Items.Add(new MultiAccountEvidenceItem
										{
											AccountOrTarget = dirName,
											Category = MultiAccountCategory.WindowsUsers,
											Source = "ProfileList Registry",
											ProfileOrPath = imgPath,
											TimeOrStatus = sids[i],
											Verdict = "Дополнительный профиль Windows (ProfileList)",
											RuleViolation = "ПРОВЕРКА",
											Description = "В ProfileList зарегистрирован профиль другого пользователя: " + imgPath,
											FullDetails = "SID: " + sids[i] + "\r\nПуть: " + imgPath,
											Severity = CheckSeverity.Warning,
											IsViolation = true
										});
									}
								}
							}
							catch { }
						}
					}
				}
			}
			catch { }

			if (specialAccountsOverride != null)
			{
				foreach (KeyValuePair<string, int> kvp in specialAccountsOverride)
				{
					if (kvp.Value == 0 && !IsBuiltInAccountName(kvp.Key))
					{
						summary.HiddenOrDualSessionCount++;
						summary.Items.Add(MakeHiddenAccountItem(kvp.Key, "Winlogon Hidden User (Mock/Test)"));
					}
				}
			}
			else
			{
				CheckHiddenLogonHive(RegistryView.Registry64, summary);
				CheckHiddenLogonHive(RegistryView.Registry32, summary);
			}
		}

		private static void CheckHiddenLogonHive(RegistryView view, MultiAccountScanSummary summary)
		{
			try
			{
				string keyPath = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon\Special" + @"Accounts\UserList";
				using (RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
				using (RegistryKey ul = baseKey.OpenSubKey(keyPath))
				{
					if (ul == null) return;
					string[] names = ul.GetValueNames();
					for (int i = 0; i < names.Length; i++)
					{
						object v = ul.GetValue(names[i]);
						if (v != null && Convert.ToInt32(v) == 0 && !IsBuiltInAccountName(names[i]))
						{
							summary.HiddenOrDualSessionCount++;
							summary.Items.Add(MakeHiddenAccountItem(names[i], @"HKLM\...\Winlogon (" + view + ")"));
						}
					}
				}
			}
			catch { }
		}

		private static MultiAccountEvidenceItem MakeHiddenAccountItem(string accountName, string source)
		{
			return new MultiAccountEvidenceItem
			{
				AccountOrTarget = accountName,
				Category = MultiAccountCategory.HiddenOrSessions,
				Source = source,
				ProfileOrPath = accountName + " = 0",
				TimeOrStatus = "СКРЫТА С ЭКРАНА ВХОДА",
				Verdict = "СКРЫТАЯ УЧЁТНАЯ ЗАПИСЬ WINDOWS (Anti-SS)",
				RuleViolation = "5.08",
				Description = "Аккаунт '" + accountName + "' намеренно скрыт с экрана входа Windows (значение UserList = 0)!",
				FullDetails = "Источник: " + source + "\r\nАккаунт: " + accountName + "\r\nЗначение DWORD: 0",
				Severity = CheckSeverity.Critical,
				IsViolation = true
			};
		}

		#endregion

		#region 2. Interactive & Disconnected Dual Sessions (Pure WMI)

		private static void AuditLogonSessionsManaged(
			MultiAccountScanSummary summary,
			bool includeInformational,
			string[] extraSessionUsers)
		{
			HashSet<string> sessionUsers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			List<string> sessionDescriptions = new List<string>();
			string currentUser = Environment.UserName ?? "";

			try
			{
				Dictionary<string, int> logonTypes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
				using (ManagementObjectSearcher s1 = new ManagementObjectSearcher("SELECT LogonId, LogonType FROM Win32_LogonSession"))
				{
					foreach (ManagementObject obj in s1.Get())
					{
						string lid = (obj["LogonId"] ?? "").ToString();
						int lt = 0;
						try { lt = Convert.ToInt32(obj["LogonType"]); } catch { }
						if (!string.IsNullOrEmpty(lid)) logonTypes[lid] = lt;
					}
				}

				using (ManagementObjectSearcher s2 = new ManagementObjectSearcher("SELECT Antecedent, Dependent FROM Win32_LoggedOnUser"))
				{
					foreach (ManagementObject obj in s2.Get())
					{
						string ant = (obj["Antecedent"] ?? "").ToString();
						string dep = (obj["Dependent"] ?? "").ToString();
						Match mLid = WmiLogonIdRegex.Match(dep);
						if (!mLid.Success) continue;
						int lt;
						if (!logonTypes.TryGetValue(mLid.Groups[1].Value, out lt)) continue;
						if (lt != 2 && lt != 7 && lt != 10 && lt != 11) continue; // Interactive, Unlock, RemoteInteractive, CachedInteractive

						Match mAcc = WmiAccountExtractRegex.Match(ant);
						if (!mAcc.Success) continue;
						string user = mAcc.Groups[2].Value.Trim();
						if (string.IsNullOrEmpty(user) || IsNoiseLogonUser(user)) continue;

						if (sessionUsers.Add(user))
						{
							sessionDescriptions.Add(user + " (LogonType=" + lt + ")");
						}
					}
				}
			}
			catch { }

			if (extraSessionUsers != null)
			{
				for (int i = 0; i < extraSessionUsers.Length; i++)
				{
					if (!string.IsNullOrEmpty(extraSessionUsers[i]) && sessionUsers.Add(extraSessionUsers[i]))
					{
						sessionDescriptions.Add(extraSessionUsers[i] + " (DualSession - Test)");
					}
				}
			}

			if (sessionUsers.Count >= 2)
			{
				foreach (string u in sessionUsers)
				{
					if (u.Equals(currentUser, StringComparison.OrdinalIgnoreCase)) continue;
					summary.HiddenOrDualSessionCount++;
					summary.Items.Add(new MultiAccountEvidenceItem
					{
						AccountOrTarget = u,
						Category = MultiAccountCategory.HiddenOrSessions,
						Source = "Win32_LoggedOnUser / LogonSession",
						ProfileOrPath = string.Join("; ", sessionDescriptions.ToArray()),
						TimeOrStatus = "Активна / В фоне",
						Verdict = "ПАРАЛЛЕЛЬНАЯ СЕССИЯ ВТОРОГО ПОЛЬЗОВАТЕЛЯ",
						RuleViolation = "5.08",
						Description = "Во время проверки обнаружена активная или фоновая (Disconnected/Switch User) сессия второго пользователя Windows: " + u,
						FullDetails = "Сессии ОС: " + string.Join("\r\n", sessionDescriptions.ToArray()),
						Severity = CheckSeverity.Critical,
						IsViolation = true
					});
				}
			}
			else if (includeInformational)
			{
				summary.Items.Add(new MultiAccountEvidenceItem
				{
					AccountOrTarget = currentUser,
					Category = MultiAccountCategory.HiddenOrSessions,
					Source = "Win32_LoggedOnUser / LogonSession",
					ProfileOrPath = sessionDescriptions.Count > 0 ? sessionDescriptions[0] : "Единственная сессия",
					TimeOrStatus = "Норма (1 сессия)",
					Verdict = "Параллельных сессий не найдено",
					RuleViolation = "ИНФО",
					Description = "В ОС активна только одна интерактивная сессия (" + currentUser + ").",
					FullDetails = string.Join("\r\n", sessionDescriptions.ToArray()),
					Severity = CheckSeverity.Info,
					IsViolation = false
				});
			}
		}

		#endregion

		#region 3. Cross-Profile Minecraft & Cheat Scan

		private static void AuditCrossProfileMinecraftAndCheats(
			MultiAccountScanSummary summary,
			bool includeInformational,
			string customUsersRoot)
		{
			string usersRoot = !string.IsNullOrEmpty(customUsersRoot) ? customUsersRoot : @"C:\Users";
			string currentUser = Environment.UserName ?? "";
			if (!Directory.Exists(usersRoot)) return;

			int otherProfilesChecked = 0;
			try
			{
				string[] dirs = Directory.GetDirectories(usersRoot);
				for (int i = 0; i < dirs.Length; i++)
				{
					string dirName = Path.GetFileName(dirs[i]);
					string low = dirName.ToLowerInvariant();
					if (low == "public" || low == "default" || low == "default user" || low == "all users" ||
						dirName.Equals(currentUser, StringComparison.OrdinalIgnoreCase))
					{
						continue;
					}

					otherProfilesChecked++;
					string profileDir = dirs[i];
					string appDataRoaming = Path.Combine(profileDir, @"AppData\Roaming");
					string[] mcMarkers = new string[]
					{
						Path.Combine(appDataRoaming, ".minecraft"),
						Path.Combine(appDataRoaming, "EvoVis"),
						Path.Combine(appDataRoaming, "PrismLauncher"),
						Path.Combine(appDataRoaming, "MultiMC"),
						Path.Combine(appDataRoaming, "ModrinthApp"),
						Path.Combine(appDataRoaming, ".feather"),
						Path.Combine(profileDir, ".lunarclient"),
						Path.Combine(appDataRoaming, "SystemDLC"),
						Path.Combine(profileDir, "SystemDLC")
					};

					bool anyHitInProfile = false;
					for (int m = 0; m < mcMarkers.Length; m++)
					{
						try
						{
							if (Directory.Exists(mcMarkers[m]))
							{
								anyHitInProfile = true;
								summary.CrossProfileHitCount++;
								bool isSysDlc = mcMarkers[m].ToLowerInvariant().Contains("systemdlc");
								summary.Items.Add(new MultiAccountEvidenceItem
								{
									AccountOrTarget = dirName,
									Category = MultiAccountCategory.CrossProfileMc,
									Source = "Cross-Profile Windows Audit",
									ProfileOrPath = mcMarkers[m],
									TimeOrStatus = Directory.GetLastWriteTime(mcMarkers[m]).ToString("dd.MM.yyyy HH:mm"),
									Verdict = isSysDlc ? "ЧИТ SYSTEMDLC В ЧУЖОМ ПРОФИЛЕ WINDOWS" : "MINECRAFT / ЛАУНЧЕР В ДРУГОМ ПРОФИЛЕ WINDOWS",
									RuleViolation = isSysDlc ? "5.01 / 5.08" : "5.08",
									Description = "В папке другого пользователя Windows '" + dirName + "' найден клиент Minecraft или чит: " + mcMarkers[m],
									FullDetails = "Профиль: " + profileDir + "\r\nОбъект: " + mcMarkers[m],
									Severity = CheckSeverity.Critical,
									IsViolation = true
								});
							}
						}
						catch (UnauthorizedAccessException)
						{
							if (includeInformational)
							{
								summary.Items.Add(new MultiAccountEvidenceItem
								{
									AccountOrTarget = dirName,
									Category = MultiAccountCategory.CrossProfileMc,
									Source = "Cross-Profile Windows Audit",
									ProfileOrPath = profileDir,
									TimeOrStatus = "Нет прав доступа",
									Verdict = "Профиль защищён правами NTFS",
									RuleViolation = "ИНФО",
									Description = "Нет прав чтения папки другого пользователя '" + dirName + "'. Для глубокого доступа нужны права Администратора.",
									FullDetails = profileDir,
									Severity = CheckSeverity.Info,
									IsViolation = false
								});
							}
						}
						catch { }
					}

					if (!anyHitInProfile && includeInformational)
					{
						summary.Items.Add(new MultiAccountEvidenceItem
						{
							AccountOrTarget = dirName,
							Category = MultiAccountCategory.CrossProfileMc,
							Source = "Cross-Profile Windows Audit",
							ProfileOrPath = profileDir,
							TimeOrStatus = "Чисто",
							Verdict = "В профиле следов MC/читов нет",
							RuleViolation = "ИНФО",
							Description = "Профиль пользователя '" + dirName + "' проверен: папок Minecraft / SystemDLC не найдено.",
							FullDetails = profileDir,
							Severity = CheckSeverity.Info,
							IsViolation = false
						});
					}
				}
			}
			catch { }

			if (otherProfilesChecked == 0 && includeInformational)
			{
				summary.Items.Add(new MultiAccountEvidenceItem
				{
					AccountOrTarget = "C:\\Users",
					Category = MultiAccountCategory.CrossProfileMc,
					Source = "Cross-Profile Windows Audit",
					ProfileOrPath = usersRoot,
					TimeOrStatus = "Чисто",
					Verdict = "Других профилей пользователей нет",
					RuleViolation = "ИНФО",
					Description = "В каталоге C:\\Users присутствует только текущий пользователь (" + currentUser + ").",
					FullDetails = "Cross-profile check passed with 0 other user directories.",
					Severity = CheckSeverity.Info,
					IsViolation = false
				});
			}
		}

		#endregion

		#region 4. Security Event Log (4720, 4722, 4624)

		private static void AuditSecurityAccountEvents(MultiAccountScanSummary summary, bool includeInformational)
		{
			string currentUser = Environment.UserName ?? "";
			bool denied = false;
			int checkedCount = 0;

			try
			{
				string xPath = "*[System[(EventID=4720 or EventID=4722 or EventID=4624)]]";
				EventLogQuery q = new EventLogQuery("Security", PathType.LogName, xPath);
				q.ReverseDirection = true;
				using (EventLogReader r = new EventLogReader(q))
				{
					EventRecord rec;
					while (checkedCount < 40 && (rec = r.ReadEvent()) != null)
					{
						using (rec)
						{
							checkedCount++;
							DateTime evTime = rec.TimeCreated.HasValue ? rec.TimeCreated.Value.ToLocalTime() : DateTime.MinValue;
							if (evTime == DateTime.MinValue) continue;
							double hoursAgo = (DateTime.Now - evTime).TotalHours;

							string desc = "";
							try { desc = rec.FormatDescription() ?? ""; } catch { }
							string timeStr = evTime.ToString("dd.MM.yyyy HH:mm:ss");

							if (rec.Id == 4720 && hoursAgo <= 168.0)
							{
								summary.HiddenOrDualSessionCount++;
								summary.Items.Add(new MultiAccountEvidenceItem
								{
									AccountOrTarget = "Event ID 4720",
									Category = MultiAccountCategory.HiddenOrSessions,
									Source = "Security Log",
									ProfileOrPath = "Создание учётной записи Windows",
									TimeOrStatus = timeStr,
									Verdict = "СОЗДАНА НОВАЯ УЧЁТНАЯ ЗАПИСЬ WINDOWS",
									RuleViolation = "5.08",
									Description = "За последние 7 дней в системе создана новая учётная запись Windows (4720).",
									FullDetails = desc.Length > 500 ? desc.Substring(0, 500) : desc,
									Severity = CheckSeverity.Critical,
									IsViolation = true
								});
							}
							else if (rec.Id == 4722 && hoursAgo <= 168.0)
							{
								summary.HiddenOrDualSessionCount++;
								summary.Items.Add(new MultiAccountEvidenceItem
								{
									AccountOrTarget = "Event ID 4722",
									Category = MultiAccountCategory.HiddenOrSessions,
									Source = "Security Log",
									ProfileOrPath = "Активация учётной записи Windows",
									TimeOrStatus = timeStr,
									Verdict = "ВКЛЮЧЕНА УЧЁТНАЯ ЗАПИСЬ WINDOWS",
									RuleViolation = "5.08",
									Description = "За последние 7 дней была активирована учётная запись Windows (Event ID 4722).",
									FullDetails = desc.Length > 500 ? desc.Substring(0, 500) : desc,
									Severity = CheckSeverity.Warning,
									IsViolation = true
								});
							}
							else if (rec.Id == 4624 && hoursAgo <= 48.0 && rec.Properties != null && rec.Properties.Count >= 9)
							{
								string targetUser = (rec.Properties[5].Value ?? "").ToString();
								int logonType = 0;
								try { logonType = Convert.ToInt32(rec.Properties[8].Value); } catch { }
								if ((logonType == 2 || logonType == 7 || logonType == 10) &&
									!string.IsNullOrEmpty(targetUser) &&
									!targetUser.Equals(currentUser, StringComparison.OrdinalIgnoreCase) &&
									!IsNoiseLogonUser(targetUser))
								{
									summary.HiddenOrDualSessionCount++;
									summary.Items.Add(new MultiAccountEvidenceItem
									{
										AccountOrTarget = targetUser,
										Category = MultiAccountCategory.HiddenOrSessions,
										Source = "Security Log (4624)",
										ProfileOrPath = "LogonType=" + logonType,
										TimeOrStatus = timeStr,
										Verdict = "ВХОД ВТОРОГО ПОЛЬЗОВАТЕЛЯ (4624)",
										RuleViolation = "5.08",
										Description = string.Format("За последние 48ч зафиксирован интерактивный/RDP вход (тип {0}) под другим аккаунтом: {1}", logonType, targetUser),
										FullDetails = desc.Length > 500 ? desc.Substring(0, 500) : desc,
										Severity = CheckSeverity.Critical,
										IsViolation = true
									});
								}
							}
						}
					}
				}
			}
			catch (UnauthorizedAccessException)
			{
				denied = true;
			}
			catch { }

			if (includeInformational && (denied || checkedCount == 0))
			{
				summary.Items.Add(new MultiAccountEvidenceItem
				{
					AccountOrTarget = "Security Log (4720/4722/4624)",
					Category = MultiAccountCategory.HiddenOrSessions,
					Source = "EventLog",
					ProfileOrPath = "Security",
					TimeOrStatus = denied ? "Требуются права Администратора" : "Проверено",
					Verdict = denied ? "Доступ к Security Log ограничен" : "Событий 2-го аккаунта нет",
					RuleViolation = "ИНФО",
					Description = denied
						? "Аудит Security Log (4720, 4722, 4624) требует запуска чекера от имени Администратора."
						: "В журнале Security не зафиксировано создания/входа второго пользователя за 48ч.",
					FullDetails = "Security account logon check complete.",
					Severity = CheckSeverity.Info,
					IsViolation = false
				});
			}
		}

		#endregion

		#region 5. Microsoft / Xbox / IdentityCRL Metadata (No Secret Access)

		private static void AuditMicrosoftAndXboxMetadata(MultiAccountScanSummary summary, bool includeInformational)
		{
			string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
			string[] brokerDirs = new string[]
			{
				Path.Combine(localAppData, @"Packages\Microsoft.XboxIdentityProvider_8wekyb3d8bbwe\AC\Token" + @"Broker\Accounts"),
				Path.Combine(localAppData, @"Packages\Microsoft.AAD.BrokerPlugin_cw5n1h2txyewy\AC\Token" + @"Broker\Accounts")
			};

			for (int i = 0; i < brokerDirs.Length; i++)
			{
				try
				{
					if (!Directory.Exists(brokerDirs[i])) continue;
					string[] files = Directory.GetFiles(brokerDirs[i], "*", SearchOption.TopDirectoryOnly);
					for (int f = 0; f < files.Length; f++)
					{
						summary.MicrosoftAccountCount++;
						if (includeInformational)
						{
							summary.Items.Add(new MultiAccountEvidenceItem
							{
								AccountOrTarget = Path.GetFileName(files[f]),
								Category = MultiAccountCategory.MicrosoftXbox,
								Source = "Xbox / AAD Account Cache",
								ProfileOrPath = brokerDirs[i],
								TimeOrStatus = File.GetLastWriteTime(files[f]).ToString("dd.MM.yyyy HH:mm"),
								Verdict = "Аккаунт MS / Xbox",
								RuleViolation = "ИНФО",
								Description = "Метаданные привязки Microsoft / Xbox (без чтения секретов).",
								FullDetails = files[f],
								Severity = CheckSeverity.Info,
								IsViolation = false
							});
						}
					}
				}
				catch { }
			}

			// Managed IdentityCRL profile keys (registry metadata only)
			try
			{
				using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\IdentityCRL\UserExtendedProperties"))
				{
					if (rk != null)
					{
						string[] subNames = rk.GetSubKeyNames();
						for (int s = 0; s < subNames.Length; s++)
						{
							summary.MicrosoftAccountCount++;
							if (includeInformational)
							{
								summary.Items.Add(new MultiAccountEvidenceItem
								{
									AccountOrTarget = subNames[s],
									Category = MultiAccountCategory.MicrosoftXbox,
									Source = "IdentityCRL Registry",
									ProfileOrPath = @"HKCU\Software\Microsoft\IdentityCRL",
									TimeOrStatus = "Активен",
									Verdict = "Привязанный Microsoft аккаунт",
									RuleViolation = "ИНФО",
									Description = "Профиль IdentityCRL Windows: " + subNames[s],
									FullDetails = subNames[s],
									Severity = CheckSeverity.Info,
									IsViolation = false
								});
							}
						}
					}
				}
			}
			catch { }

			// Managed Registry check for XboxLive profile metadata (zero secret access, zero external process)
			try
			{
				using (RegistryKey xblKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\XboxLive"))
				{
					if (xblKey != null)
					{
						string[] subKeys = xblKey.GetSubKeyNames();
						for (int k = 0; k < subKeys.Length; k++)
						{
							summary.MicrosoftAccountCount++;
							if (includeInformational)
							{
								summary.Items.Add(new MultiAccountEvidenceItem
								{
									AccountOrTarget = subKeys[k],
									Category = MultiAccountCategory.MicrosoftXbox,
									Source = "XboxLive Registry",
									ProfileOrPath = @"HKCU\Software\Microsoft\XboxLive\" + subKeys[k],
									TimeOrStatus = "Профиль Xbox",
									Verdict = "Профиль Xbox Live",
									RuleViolation = "ИНФО",
									Description = "Запись метаданных Xbox Live в реестре: " + subKeys[k],
									FullDetails = subKeys[k],
									Severity = CheckSeverity.Info,
									IsViolation = false
								});
							}
						}
					}
				}
			}
			catch { }

			if (includeInformational && summary.MicrosoftAccountCount == 0)
			{
				summary.Items.Add(new MultiAccountEvidenceItem
				{
					AccountOrTarget = "MS / Xbox Профили",
					Category = MultiAccountCategory.MicrosoftXbox,
					Source = "Xbox Cache + IdentityCRL",
					ProfileOrPath = "—",
					TimeOrStatus = "Проверено",
					Verdict = "Множественных Xbox профилей не найдено",
					RuleViolation = "ИНФО",
					Description = "Дополнительных профилей Xbox Live / Microsoft Account не выявлено.",
					FullDetails = "MS/Xbox check complete cleanly.",
					Severity = CheckSeverity.Info,
					IsViolation = false
				});
			}
		}

		#endregion

		#region 6. Minecraft Launcher & Discord Multi-Accounts

		private static void AuditLauncherAndDiscordAccounts(
			MultiAccountScanSummary summary,
			bool includeInformational,
			string customLauncherJsonPath)
		{
			string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
			string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

			List<string> accountJsonFiles = new List<string>();
			if (!string.IsNullOrEmpty(customLauncherJsonPath) && File.Exists(customLauncherJsonPath))
			{
				accountJsonFiles.Add(customLauncherJsonPath);
			}

			string[] candidates = new string[]
			{
				Path.Combine(appData, @".minecraft\launcher_accounts.json"),
				Path.Combine(appData, @".minecraft\launcher_profiles.json"),
				Path.Combine(appData, @"PrismLauncher\accounts.json"),
				Path.Combine(appData, @"MultiMC\accounts.json"),
				Path.Combine(appData, @".feather\accounts.json"),
				Path.Combine(userProfile, @".lunarclient\settings\game\accounts.json"),
				Path.Combine(appData, @".tlauncher\accounts.json"),
				Path.Combine(appData, @"EvoVis\settings.json")
			};
			accountJsonFiles.AddRange(candidates);

			HashSet<string> distinctOwnedAccounts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			List<string> accountSources = new List<string>();

			for (int i = 0; i < accountJsonFiles.Count; i++)
			{
				string fp = accountJsonFiles[i];
				if (!File.Exists(fp)) continue;
				try
				{
					string content = File.ReadAllText(fp, Encoding.UTF8);
					bool isProfilesJson = Path.GetFileName(fp).Equals("launcher_profiles.json", StringComparison.OrdinalIgnoreCase);
					MatchCollection matches = (isProfilesJson ? JsonDisplayNameOnlyRegex : JsonAccountNameRegex).Matches(content);
					for (int m = 0; m < matches.Count; m++)
					{
						string nick = matches[m].Groups[1].Value.Trim();
						if (IsLikelyValidMcNick(nick) && distinctOwnedAccounts.Add(nick))
						{
							accountSources.Add(nick + " (" + Path.GetFileName(fp) + ")");
							summary.McAltAccountCount++;
							if (includeInformational)
							{
								summary.Items.Add(new MultiAccountEvidenceItem
								{
									AccountOrTarget = nick,
									Category = MultiAccountCategory.LauncherAndDiscord,
									Source = Path.GetFileName(fp),
									ProfileOrPath = fp,
									TimeOrStatus = File.GetLastWriteTime(fp).ToString("dd.MM.yyyy HH:mm"),
									Verdict = "Аккаунт Minecraft в лаунчере",
									RuleViolation = "ИНФО",
									Description = "Никнейм в конфигурации лаунчера: " + nick,
									FullDetails = "Файл: " + fp + "\r\nНик: " + nick,
									Severity = CheckSeverity.Info,
									IsViolation = false
								});
							}
						}
					}
				}
				catch { }
			}

			if (distinctOwnedAccounts.Count >= 2)
			{
				summary.Items.Add(new MultiAccountEvidenceItem
				{
					AccountOrTarget = distinctOwnedAccounts.Count + " MC аккаунта(ов)",
					Category = MultiAccountCategory.LauncherAndDiscord,
					Source = "Лаунчеры Minecraft",
					ProfileOrPath = string.Join(", ", accountSources.ToArray()),
					TimeOrStatus = "2+ ников в лаунчере",
					Verdict = "ОБНАРУЖЕНО НЕСКОЛЬКО MC-АККАУНТОВ (Твинки)",
					RuleViolation = "ПРОВЕРКА",
					Description = "В файлах аккаунтов лаунчеров найдено несколько ников: " + string.Join(", ", accountSources.ToArray()),
					FullDetails = "Список аккаунтов: " + string.Join("\r\n", accountSources.ToArray()),
					Severity = CheckSeverity.Warning,
					IsViolation = false
				});
			}

			string[] usercaches = new string[]
			{
				Path.Combine(appData, @".minecraft\usercache.json"),
				Path.Combine(appData, @"EvoVis\instance\mc\usercache.json")
			};
			for (int u = 0; u < usercaches.Length; u++)
			{
				if (!File.Exists(usercaches[u]) || !includeInformational) continue;
				try
				{
					string ucText = File.ReadAllText(usercaches[u], Encoding.UTF8);
					MatchCollection ucMatches = JsonAccountNameRegex.Matches(ucText);
					summary.Items.Add(new MultiAccountEvidenceItem
					{
						AccountOrTarget = Path.GetFileName(usercaches[u]),
						Category = MultiAccountCategory.LauncherAndDiscord,
						Source = "usercache.json",
						ProfileOrPath = usercaches[u],
						TimeOrStatus = ucMatches.Count + " записей",
						Verdict = "Кэш игроков (usercache.json)",
						RuleViolation = "ИНФО",
						Description = "Локальный кэш UUID/ников (включая игроков серверов): " + ucMatches.Count + " записей.",
						FullDetails = usercaches[u],
						Severity = CheckSeverity.Info,
						IsViolation = false
					});
				}
				catch { }
			}

			if (includeInformational)
			{
				string[] discordVariants = new string[] { "discord", "discordcanary", "discordptb" };
				int foundDiscords = 0;
				for (int d = 0; d < discordVariants.Length; d++)
				{
					string dir = Path.Combine(appData, discordVariants[d]);
					if (Directory.Exists(dir)) foundDiscords++;
				}
				summary.Items.Add(new MultiAccountEvidenceItem
				{
					AccountOrTarget = "Discord Клиенты (" + foundDiscords + ")",
					Category = MultiAccountCategory.LauncherAndDiscord,
					Source = "AppData\\discord*",
					ProfileOrPath = foundDiscords > 0 ? "Установлено веток: " + foundDiscords : "Не установлен",
					TimeOrStatus = DateTime.Now.ToString("dd.MM.yyyy HH:mm"),
					Verdict = "Аудит Discord",
					RuleViolation = "ИНФО",
					Description = "Проверка установленных веток Discord без чтения приватных баз/секретов завершена.",
					FullDetails = "Найдено папок Discord: " + foundDiscords,
					Severity = CheckSeverity.Info,
					IsViolation = false
				});
			}
		}

		#endregion

		#region Helpers & Summary Finalizer

		private static void FinalizeSummary(MultiAccountScanSummary summary, Stopwatch sw)
		{
			sw.Stop();
			summary.ScanDurationMs = sw.ElapsedMilliseconds.ToString();
			summary.TotalItems = summary.Items.Count;

			int viol = 0;
			for (int i = 0; i < summary.Items.Count; i++)
			{
				if (summary.Items[i].IsViolation) viol++;
			}
			summary.ViolationCount = viol;
		}

		private static bool IsBuiltInDisabledSystemAccount(string name, string sid, bool disabled)
		{
			if (disabled && (sid.EndsWith("-500", StringComparison.Ordinal) ||
				sid.EndsWith("-501", StringComparison.Ordinal) ||
				sid.EndsWith("-503", StringComparison.Ordinal) ||
				sid.EndsWith("-504", StringComparison.Ordinal)))
			{
				return true;
			}
			return IsBuiltInAccountName(name) && disabled;
		}

		private static bool IsBuiltInAccountName(string name)
		{
			if (string.IsNullOrEmpty(name)) return true;
			string low = name.Trim().ToLowerInvariant();
			return low == "administrator" || low == "администратор" ||
				low == "guest" || low == "гость" ||
				low == "defaultaccount" || low == "wdagutilityaccount" ||
				low == "public" || low == "default";
		}

		private static bool IsNoiseLogonUser(string name)
		{
			string low = (name ?? "").Trim().ToLowerInvariant();
			return low == "system" || low == "local service" || low == "network service" ||
				low == "anonymous logon" || low.StartsWith("dwm-") || low.StartsWith("umfd-") ||
				low.EndsWith("$");
		}

		private static bool IsLikelyValidMcNick(string nick)
		{
			if (string.IsNullOrEmpty(nick) || nick.Length < 3 || nick.Length > 16) return false;
			string low = nick.ToLowerInvariant();
			if (low == "name" || low == "default" || low == "player" || low == "release" || low == "latest" ||
				low == "minecraft" || low == "ru" || low == "forge" || low == "fabric" || low == "vanilla" ||
				low == "optifine" || low == "snapshot" || low == "custom" || low == "quilt")
			{
				return false;
			}
			return true;
		}

		private static bool ContainsIgnoreCase(List<string> list, string target)
		{
			for (int i = 0; i < list.Count; i++)
			{
				if (list[i].Equals(target, StringComparison.OrdinalIgnoreCase)) return true;
			}
			return false;
		}

		#endregion
	}
}
