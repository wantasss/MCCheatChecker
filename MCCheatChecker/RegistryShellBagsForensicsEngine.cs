using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace MCCheatChecker
{
	public enum ShellBagItemCategory
	{
		All,
		DeletedCheatFolder,
		ActiveCheatFolder,
		RemovableMediaFolder,
		DeletedNormalFolder,
		NormalFolder
	}

	public class ShellBagFolderItem
	{
		public string Path { get; set; }
		public string FolderName { get; set; }
		public string DriveLetter { get; set; }
		public int SlotIndex { get; set; }
		public int MRUOrder { get; set; }
		public int NodeSlot { get; set; }
		public DateTime CreatedUtc { get; set; }
		public DateTime ModifiedUtc { get; set; }
		public DateTime AccessedUtc { get; set; }
		public bool CurrentlyExists { get; set; }
		public bool IsRemovableDrive { get; set; }
		public string MatchedCheat { get; set; }
		public ShellBagItemCategory Category { get; set; }
		public string RuleViolation { get; set; }
		public string Verdict { get; set; }
		public CheckSeverity Severity { get; set; }
		public bool IsViolation { get; set; }
	}

	public class ShellBagsScanResult
	{
		public DateTime ScanTimeUtc { get; set; }
		public List<ShellBagFolderItem> Folders { get; set; }
		public int TotalFoldersReconstructed { get; set; }
		public int DeletedFoldersCount { get; set; }
		public int RemovableMediaFoldersCount { get; set; }
		public int CheatFoldersCount { get; set; }
		public int ViolationCount { get; set; }
		public bool HasWiping { get; set; }
		public string OverallVerdict { get; set; }
		public string ScanDurationMs { get; set; }

		public ShellBagsScanResult()
		{
			Folders = new List<ShellBagFolderItem>();
			ScanDurationMs = "0";
		}
	}

	public static class RegistryShellBagsForensicsEngine
	{
		#region StringShield Cheat Folder Tokens & KnownFolders

		// Decodes: "celestial|akrien|expensive|nursultan|wildclient|wild client|fluegel|fluger|catlean|catlavan|boze|meteorclient|meteor-client|impactclient|wurst|liquidbounce|systemdlc|systemclient|delroot|baritone|autototem|anchoraura|crystalaura|killaura|thunderhack|vape|slinky|driplite|doomsday|exloader"
		private static readonly byte[] EncShellBagTokens = new byte[]
		{
			196, 94, 158, 164, 43, 173, 7, 117, 230, 57, 210, 22, 148, 70, 244, 162, 219, 94, 138, 177,
			61, 183, 29, 125, 252, 32, 207, 19, 147, 93, 226, 185, 203, 79, 147, 175, 36, 174, 7, 120,
			238, 38, 223, 20, 131, 65, 229, 176, 208, 82, 158, 165, 120, 186, 2, 125, 239, 43, 199, 1,
			128, 67, 228, 169, 192, 94, 158, 189, 62, 181, 27, 115, 239, 55, 207, 30, 135, 91, 253, 169,
			198, 85, 142, 162, 57, 173, 2, 117, 252, 36, 221, 1, 132, 64, 235, 169, 219, 86, 151, 181,
			61, 182, 28, 119, 230, 44, 214, 19, 146, 83, 252, 169, 211, 94, 157, 179, 117, 186, 2, 125,
			239, 43, 199, 1, 143, 66, 225, 173, 196, 79, 145, 173, 49, 188, 0, 96, 246, 50, 198, 15,
			149, 91, 237, 160, 206, 74, 135, 168, 60, 187, 1, 97, 228, 38, 214, 1, 149, 86, 226, 184,
			194, 86, 150, 173, 59, 165, 29, 109, 249, 49, 214, 16, 133, 67, 248, 169, 201, 79, 142, 165,
			61, 181, 28, 123, 229, 49, 207, 31, 135, 93, 248, 184, 200, 85, 151, 189, 57, 172, 26, 123,
			254, 42, 199, 24, 139, 83, 240, 162, 196, 83, 157, 179, 57, 172, 28, 117, 246, 38, 193, 4,
			149, 91, 240, 160, 198, 78, 128, 160, 36, 178, 7, 120, 230, 36, 198, 15, 135, 83, 229, 164,
			210, 85, 150, 164, 42, 177, 15, 119, 225, 57, 197, 28, 150, 74, 237, 191, 203, 82, 156, 170,
			33, 165, 10, 102, 227, 53, 223, 20, 146, 74, 237, 168, 200, 84, 159, 178, 60, 184, 23, 104,
			239, 61, 223, 18, 135, 75, 244, 190
		};

		private static readonly string[] CheatTokens = StringShield.Decrypt(EncShellBagTokens).Split('|');

		private static readonly string[] BagMruRegistryPaths = new string[]
		{
			@"Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\BagMRU",
			@"Software\Microsoft\Windows\Shell\BagMRU"
		};

		private struct ParsedPidlSegment
		{
			public string FolderName;
			public string DriveLetter;
			public bool IsVirtualRoot;
			public DateTime CreatedUtc;
			public DateTime ModifiedUtc;
			public DateTime AccessedUtc;
		}

		#endregion

		#region Public Entry Points

		public static ShellBagsScanResult RunScan(bool deep = true)
		{
			return RunScanCustom(deep, null, null, null);
		}

		public static List<CheckResult> RunDetectorChecks()
		{
			List<CheckResult> results = new List<CheckResult>();
			try
			{
				ShellBagsScanResult scan = RunScan(true);
				List<string> evLines = new List<string>();
				for (int i = 0; i < scan.Folders.Count && evLines.Count < 35; i++)
				{
					ShellBagFolderItem f = scan.Folders[i];
					if (f.IsViolation)
					{
						evLines.Add(string.Format("[{0}] {1} ({2}) — {3}", f.RuleViolation, f.Path, f.MatchedCheat, f.Verdict));
					}
				}
				if (scan.HasWiping)
				{
					evLines.Add("[5.08] Подозрение на очистку реестра ShellBags (BagMRU пуст при старой установке ОС).");
				}

				bool detected = scan.ViolationCount > 0 || scan.HasWiping;
				results.Add(new CheckResult
				{
					Category = "Анти-вайп / ShellBags",
					Name = "Форензика ShellBags: удалённые папки читов, USB и очистка BagMRU (5.08)",
					Detected = detected,
					Severity = detected ? CheckSeverity.Critical : CheckSeverity.Info,
					Detail = detected
						? string.Format("⛔ [5.08 / 5.01] В ShellBags обнаружены следы читов или очистки истории папок ({0} нарушений из {1} путей)!",
							scan.ViolationCount + (scan.HasWiping ? 1 : 0), scan.TotalFoldersReconstructed)
						: string.Format("Аудит ShellBags завершён: реконструировано {0} папок (удалённых: {1}, USB/сменных: {2}) — следов читов и очистки нет.",
							scan.TotalFoldersReconstructed, scan.DeletedFoldersCount, scan.RemovableMediaFoldersCount),
					Evidence = detected
						? string.Join("\r\n", evLines.ToArray())
						: string.Format("Проверены ветки BagMRU (реконструировано {0} путей, удалённых: {1}, сменных дисков: {2}, очистка BagMRU: нет).",
							scan.TotalFoldersReconstructed, scan.DeletedFoldersCount, scan.RemovableMediaFoldersCount)
				});
			}
			catch (Exception ex)
			{
				results.Add(new CheckResult
				{
					Category = "Анти-вайп / ShellBags",
					Name = "Форензика ShellBags: удалённые папки читов, USB и очистка BagMRU (5.08)",
					Detected = false,
					Severity = CheckSeverity.Info,
					Detail = "Аудит ShellBags завершён с предупреждением: " + ex.Message,
					Evidence = ex.Message
				});
			}
			return results;
		}

		#endregion

		#region Internal Core Scanner & Classification

		internal static ShellBagsScanResult RunScanCustom(
			bool deep,
			List<ShellBagFolderItem> overrideFolders,
			bool? overrideWiped,
			DateTime? overrideInstallUtc)
		{
			Stopwatch sw = Stopwatch.StartNew();
			ShellBagsScanResult result = new ShellBagsScanResult
			{
				ScanTimeUtc = DateTime.UtcNow
			};

			Dictionary<string, DriveType> driveTypeMap = BuildDriveTypeMap();
			Dictionary<Guid, string> knownFolderMap = BuildKnownFolderMap();

			bool bagKeyExists = false;
			bool recentDocsHasData = HasRecentDocsUsage();
			List<ShellBagFolderItem> reconstructed;

			if (overrideFolders != null)
			{
				bagKeyExists = true;
				reconstructed = new List<ShellBagFolderItem>(overrideFolders);
				for (int i = 0; i < reconstructed.Count; i++)
				{
					ClassifyFolderItem(reconstructed[i], driveTypeMap, true);
				}
			}
			else
			{
				reconstructed = new List<ShellBagFolderItem>();
				HashSet<string> seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
				int maxDepth = deep ? 10 : 6;

				for (int k = 0; k < BagMruRegistryPaths.Length; k++)
				{
					try
					{
						using (RegistryKey rootKey = Registry.CurrentUser.OpenSubKey(BagMruRegistryPaths[k]))
						{
							if (rootKey == null) continue;
							bagKeyExists = true;
							TraverseBagMru(rootKey, "", "", 0, maxDepth, knownFolderMap, driveTypeMap, seenPaths, reconstructed);
						}
					}
					catch { }
				}
			}

			int deletedCount = 0;
			int removableCount = 0;
			int cheatCount = 0;
			int violCount = 0;

			for (int i = 0; i < reconstructed.Count; i++)
			{
				ShellBagFolderItem f = reconstructed[i];
				if (!f.CurrentlyExists) deletedCount++;
				if (f.IsRemovableDrive) removableCount++;
				if (!string.IsNullOrEmpty(f.MatchedCheat)) cheatCount++;
				if (f.IsViolation) violCount++;
			}

			bool hasWiping = false;
			if (overrideWiped.HasValue)
			{
				hasWiping = overrideWiped.Value;
			}
			else
			{
				DateTime installUtc = overrideInstallUtc.HasValue ? overrideInstallUtc.Value : ReadOsInstallDateUtc();
				double installAgeDays = installUtc != DateTime.MinValue ? (DateTime.UtcNow - installUtc).TotalDays : 0.0;
				if (bagKeyExists && reconstructed.Count == 0 && installAgeDays >= 3.0 && recentDocsHasData)
				{
					hasWiping = true;
				}
			}

			reconstructed.Sort(delegate(ShellBagFolderItem a, ShellBagFolderItem b)
			{
				if (a.IsViolation != b.IsViolation) return b.IsViolation.CompareTo(a.IsViolation);
				return string.Compare(a.Path, b.Path, StringComparison.OrdinalIgnoreCase);
			});

			result.Folders = reconstructed;
			result.TotalFoldersReconstructed = reconstructed.Count;
			result.DeletedFoldersCount = deletedCount;
			result.RemovableMediaFoldersCount = removableCount;
			result.CheatFoldersCount = cheatCount;
			result.HasWiping = hasWiping;
			result.ViolationCount = violCount + (hasWiping ? 1 : 0);
			result.OverallVerdict = result.ViolationCount > 0
				? "⛔ [5.08] ОБНАРУЖЕНЫ СЛЕДЫ УДАЛЁННЫХ ЧИТ-ПАПОК / USB / ОЧИСТКИ SHELLBAGS!"
				: string.Format("✅ Чисто: реконструировано {0} папок ShellBags (удалённых: {1}, USB: {2}) — нарушений не выявлено",
					reconstructed.Count, deletedCount, removableCount);

			sw.Stop();
			result.ScanDurationMs = sw.ElapsedMilliseconds.ToString();
			return result;
		}

		private static void TraverseBagMru(
			RegistryKey key,
			string currentPath,
			string currentDriveLetter,
			int depth,
			int maxDepth,
			Dictionary<Guid, string> knownFolderMap,
			Dictionary<string, DriveType> driveTypeMap,
			HashSet<string> seenPaths,
			List<ShellBagFolderItem> outList)
		{
			if (key == null || depth > maxDepth || outList.Count >= 6000) return;

			Dictionary<int, int> slotToMruOrder = ParseMruListEx(key.GetValue("MRUListEx") as byte[]);
			string[] valNames;
			try { valNames = key.GetValueNames(); }
			catch { return; }

			Dictionary<string, ParsedPidlSegment> slotSegments = new Dictionary<string, ParsedPidlSegment>(StringComparer.Ordinal);
			for (int i = 0; i < valNames.Length; i++)
			{
				string vn = valNames[i];
				int slotIdx;
				if (!int.TryParse(vn, out slotIdx)) continue;

				byte[] pidlBytes = key.GetValue(vn) as byte[];
				if (pidlBytes == null || pidlBytes.Length < 6) continue;

				ParsedPidlSegment seg = ParsePidlItem(pidlBytes, knownFolderMap);
				slotSegments[vn] = seg;

				string nextPath = CombineShellPath(currentPath, seg);
				if (string.IsNullOrEmpty(nextPath) || seg.IsVirtualRoot) continue;

				string effDrive = !string.IsNullOrEmpty(seg.DriveLetter)
					? seg.DriveLetter
					: (!string.IsNullOrEmpty(currentDriveLetter) ? currentDriveLetter : ExtractDriveLetter(nextPath));

				if (seenPaths.Add(nextPath))
				{
					int childNodeSlot = ReadChildNodeSlot(key, vn);
					int mruOrder;
					if (!slotToMruOrder.TryGetValue(slotIdx, out mruOrder)) mruOrder = -1;

					ShellBagFolderItem item = new ShellBagFolderItem
					{
						Path = nextPath,
						FolderName = !string.IsNullOrEmpty(seg.FolderName) ? seg.FolderName : Path.GetFileName(nextPath.TrimEnd('\\')),
						DriveLetter = effDrive,
						SlotIndex = slotIdx,
						MRUOrder = mruOrder,
						NodeSlot = childNodeSlot,
						CreatedUtc = seg.CreatedUtc,
						ModifiedUtc = seg.ModifiedUtc,
						AccessedUtc = seg.AccessedUtc,
						CurrentlyExists = Directory.Exists(nextPath) || File.Exists(nextPath)
					};
					if (string.IsNullOrEmpty(item.FolderName)) item.FolderName = nextPath;

					ClassifyFolderItem(item, driveTypeMap, false);
					outList.Add(item);
				}
			}

			string[] subKeys;
			try { subKeys = key.GetSubKeyNames(); }
			catch { return; }

			for (int i = 0; i < subKeys.Length; i++)
			{
				string subName = subKeys[i];
				string nextPath = currentPath;
				string nextDrive = currentDriveLetter;

				ParsedPidlSegment seg;
				if (slotSegments.TryGetValue(subName, out seg))
				{
					string combined = CombineShellPath(currentPath, seg);
					if (!string.IsNullOrEmpty(combined)) nextPath = combined;
					if (!string.IsNullOrEmpty(seg.DriveLetter)) nextDrive = seg.DriveLetter;
					else if (string.IsNullOrEmpty(nextDrive)) nextDrive = ExtractDriveLetter(nextPath);
				}

				try
				{
					using (RegistryKey child = key.OpenSubKey(subName))
					{
						if (child != null)
						{
							TraverseBagMru(child, nextPath, nextDrive, depth + 1, maxDepth, knownFolderMap, driveTypeMap, seenPaths, outList);
						}
					}
				}
				catch { }
			}
		}

		private static void ClassifyFolderItem(
			ShellBagFolderItem item,
			Dictionary<string, DriveType> driveTypeMap,
			bool trustPresetExistence)
		{
			if (string.IsNullOrEmpty(item.DriveLetter))
			{
				item.DriveLetter = ExtractDriveLetter(item.Path);
			}
			if (!trustPresetExistence && !item.CurrentlyExists && !string.IsNullOrEmpty(item.Path))
			{
				try { item.CurrentlyExists = Directory.Exists(item.Path) || File.Exists(item.Path); }
				catch { }
			}

			if (!string.IsNullOrEmpty(item.DriveLetter))
			{
				DriveType dt;
				if (!driveTypeMap.TryGetValue(item.DriveLetter, out dt))
				{
					// Unmounted drive letter (e.g. disconnected E:\ USB drive)
					item.IsRemovableDrive = true;
				}
				else if (dt == DriveType.Removable || dt == DriveType.CDRom)
				{
					item.IsRemovableDrive = true;
				}
			}

			string matched = MatchCheatFolderPath(item.Path, item.FolderName);
			item.MatchedCheat = matched ?? "";

			if (!string.IsNullOrEmpty(matched))
			{
				if (item.IsRemovableDrive)
				{
					item.Category = item.CurrentlyExists ? ShellBagItemCategory.RemovableMediaFolder : ShellBagItemCategory.DeletedCheatFolder;
					item.RuleViolation = "5.08";
					item.Severity = CheckSeverity.Critical;
					item.IsViolation = true;
					item.Verdict = "БАН: Чит запускался с USB-накопителя";
				}
				else if (!item.CurrentlyExists)
				{
					item.Category = ShellBagItemCategory.DeletedCheatFolder;
					item.RuleViolation = "5.08";
					item.Severity = CheckSeverity.Critical;
					item.IsViolation = true;
					item.Verdict = "БАН: Удалённая папка с читами в ShellBags (Сокрытие/удаление следов)";
				}
				else
				{
					item.Category = ShellBagItemCategory.ActiveCheatFolder;
					item.RuleViolation = "5.01";
					item.Severity = CheckSeverity.Critical;
					item.IsViolation = true;
					item.Verdict = "БАН: Активная папка с читами в истории ShellBags";
				}
				return;
			}

			item.RuleViolation = "ИНФО";
			item.Severity = CheckSeverity.Info;
			item.IsViolation = false;
			if (item.IsRemovableDrive)
			{
				item.Category = ShellBagItemCategory.RemovableMediaFolder;
				item.Verdict = item.CurrentlyExists ? "Папка на USB / съёмном диске" : "Отключённый USB / съёмный диск";
			}
			else if (!item.CurrentlyExists)
			{
				item.Category = ShellBagItemCategory.DeletedNormalFolder;
				item.Verdict = "Удалённая/перемещённая обычная папка";
			}
			else
			{
				item.Category = ShellBagItemCategory.NormalFolder;
				item.Verdict = "Существующая штатная папка";
			}
		}

		#endregion

		#region Binary PIDL / SHITEMID & Beef0004 Parser

		private static ParsedPidlSegment ParsePidlItem(byte[] bytes, Dictionary<Guid, string> knownFolderMap)
		{
			ParsedPidlSegment seg = new ParsedPidlSegment();
			if (bytes == null || bytes.Length < 4) return seg;

			byte itemType = bytes[2];

			// 1. Root / KnownFolder / Special GUID item (0x1F or 0x2E)
			if ((itemType == 0x1F || itemType == 0x2E) && bytes.Length >= 20)
			{
				byte[] gBytes = new byte[16];
				Buffer.BlockCopy(bytes, 4, gBytes, 0, 16);
				Guid g = new Guid(gBytes);

				if (g == new Guid("20D04FE0-3AEA-1069-A2D8-08002B30309D") ||
					g == new Guid("F874310E-B6B7-47DC-BC84-B9E6B38F5903"))
				{
					seg.IsVirtualRoot = true;
					return seg;
				}

				string resolvedKnown;
				if (knownFolderMap.TryGetValue(g, out resolvedKnown) && !string.IsNullOrEmpty(resolvedKnown))
				{
					seg.FolderName = resolvedKnown;
					seg.DriveLetter = ExtractDriveLetter(resolvedKnown);
					return seg;
				}

				// Delegate / Storage folder (e.g. 0x1F 0x00 0x2F /E:\)
				string embeddedDrive = TryFindDriveRootInBytes(bytes);
				if (!string.IsNullOrEmpty(embeddedDrive))
				{
					seg.FolderName = embeddedDrive;
					seg.DriveLetter = embeddedDrive.Substring(0, 2);
					return seg;
				}
			}

			// 2. Drive Letter entry (0x23, 0x25, 0x29, 0x2F)
			if ((itemType & 0x70) == 0x20 || bytes.Length <= 28)
			{
				string driveRoot = TryFindDriveRootInBytes(bytes);
				if (!string.IsNullOrEmpty(driveRoot))
				{
					seg.FolderName = driveRoot;
					seg.DriveLetter = driveRoot.Substring(0, 2);
					return seg;
				}
			}

			// 3. File / Directory Entry (0x31, 0x32, 0x35, 0x36) or CFSF Delegate Entry (0x74) + 0xBEEF0004 Extension Block
			if (((itemType & 0x70) == 0x30 || itemType == 0x74) && bytes.Length >= 18)
			{
				if (itemType == 0x74 && bytes.Length >= 26)
				{
					// Wrapped inner 0x31/0x32 item in CFSF: +6 ModDate, +8 ModTime from offset 12 -> bytes 18..21
					ushort innerModDate = BitConverter.ToUInt16(bytes, 18);
					ushort innerModTime = BitConverter.ToUInt16(bytes, 20);
					seg.ModifiedUtc = DosDateTimeToUtc(innerModDate, innerModTime);
				}
				else
				{
					ushort modDosDate = BitConverter.ToUInt16(bytes, 8);
					ushort modDosTime = BitConverter.ToUInt16(bytes, 10);
					seg.ModifiedUtc = DosDateTimeToUtc(modDosDate, modDosTime);
				}

				string shortName = ReadAsciiZ(bytes, itemType == 0x74 ? 24 : 14, bytes.Length);
				int beefOffset = FindBeef0004Offset(bytes, 14);
				string longName = null;

				if (beefOffset >= 0 && beefOffset + 16 <= bytes.Length)
				{
					// Beef0004 layout: +4:CreateDate, +6:CreateTime, +8:AccessDate, +10:AccessTime
					ushort crDate = BitConverter.ToUInt16(bytes, beefOffset + 4);
					ushort crTime = BitConverter.ToUInt16(bytes, beefOffset + 6);
					ushort acDate = BitConverter.ToUInt16(bytes, beefOffset + 8);
					ushort acTime = BitConverter.ToUInt16(bytes, beefOffset + 10);
					seg.CreatedUtc = DosDateTimeToUtc(crDate, crTime);
					seg.AccessedUtc = DosDateTimeToUtc(acDate, acTime);

					longName = ExtractBeefUnicodeLongName(bytes, beefOffset);
				}

				string chosen = !string.IsNullOrEmpty(longName) ? longName : shortName;
				if (IsValidSegmentName(chosen))
				{
					seg.FolderName = chosen;
				}
				return seg;
			}

			// 4. Fallback Unicode / ASCII extraction inside complex shell items (MTP / Zip / Library)
			string fbDrive = TryFindDriveRootInBytes(bytes);
			if (!string.IsNullOrEmpty(fbDrive))
			{
				seg.FolderName = fbDrive;
				seg.DriveLetter = fbDrive.Substring(0, 2);
				return seg;
			}

			string uni = FindBestUnicodeString(bytes, 8);
			if (IsValidSegmentName(uni))
			{
				seg.FolderName = uni;
			}
			else
			{
				string asc = FindBestAsciiString(bytes, 8);
				if (IsValidSegmentName(asc)) seg.FolderName = asc;
			}
			return seg;
		}

		private static string TryFindDriveRootInBytes(byte[] bytes)
		{
			for (int i = 0; i < bytes.Length - 2; i++)
			{
				byte b0 = bytes[i];
				if (((b0 >= (byte)'A' && b0 <= (byte)'Z') || (b0 >= (byte)'a' && b0 <= (byte)'z')) &&
					bytes[i + 1] == (byte)':' && bytes[i + 2] == (byte)'\\')
				{
					if (i == 0 || bytes[i - 1] == 0 || bytes[i - 1] == (byte)'/' || bytes[i - 1] == 0x2F)
					{
						return char.ToUpperInvariant((char)b0) + ":\\";
					}
				}
			}
			return null;
		}

		private static int FindBeef0004Offset(byte[] bytes, int startOffset)
		{
			int limit = bytes.Length - 16;
			for (int i = startOffset; i <= limit; i++)
			{
				if (bytes[i] == 0x04 && bytes[i + 1] == 0x00 && bytes[i + 2] == 0xEF && bytes[i + 3] == 0xBE)
				{
					return i;
				}
			}
			return -1;
		}

		private static string ExtractBeefUnicodeLongName(byte[] bytes, int beefOffset)
		{
			int version = beefOffset >= 2 ? BitConverter.ToUInt16(bytes, beefOffset - 2) : 0;
			int guessOffset;
			if (version == 9) guessOffset = beefOffset + 42;
			else if (version == 8) guessOffset = beefOffset + 38;
			else if (version == 7) guessOffset = beefOffset + 34;
			else guessOffset = beefOffset + 16;

			if (guessOffset > beefOffset + 12 && guessOffset + 4 < bytes.Length)
			{
				string candidate = ReadUnicodeZ(bytes, guessOffset);
				if (IsValidSegmentName(candidate)) return candidate;
			}

			return FindBestUnicodeString(bytes, beefOffset + 12);
		}

		private static string FindBestUnicodeString(byte[] bytes, int startOffset)
		{
			for (int i = startOffset; i < bytes.Length - 4; i++)
			{
				bool hi0Ok = bytes[i + 1] == 0x00 || bytes[i + 1] == 0x04;
				bool hi1Ok = bytes[i + 3] == 0x00 || bytes[i + 3] == 0x04;
				bool lo0Ok = bytes[i + 1] == 0x04 || (bytes[i] >= 0x20 && bytes[i] < 0xFF);
				bool lo1Ok = bytes[i + 3] == 0x04 || (bytes[i + 2] >= 0x20 && bytes[i + 2] < 0xFF);
				if (hi0Ok && hi1Ok && lo0Ok && lo1Ok)
				{
					string s = ReadUnicodeZ(bytes, i);
					if (IsValidSegmentName(s) && s.Length >= 2) return s;
				}
			}
			return null;
		}

		private static string FindBestAsciiString(byte[] bytes, int startOffset)
		{
			for (int i = startOffset; i < bytes.Length - 3; i++)
			{
				if (bytes[i] >= 0x20 && bytes[i] <= 0x7E &&
					bytes[i + 1] >= 0x20 && bytes[i + 1] <= 0x7E &&
					bytes[i + 2] >= 0x20 && bytes[i + 2] <= 0x7E)
				{
					string s = ReadAsciiZ(bytes, i, bytes.Length);
					if (IsValidSegmentName(s) && s.Length >= 2) return s;
				}
			}
			return null;
		}

		private static string ReadAsciiZ(byte[] bytes, int start, int maxEnd)
		{
			int end = start;
			int cap = Math.Min(bytes.Length, maxEnd);
			while (end < cap && bytes[end] != 0) end++;
			if (end <= start) return "";
			try { return Encoding.Default.GetString(bytes, start, end - start).Trim(); }
			catch { return ""; }
		}

		private static string ReadUnicodeZ(byte[] bytes, int start)
		{
			int end = start;
			while (end + 1 < bytes.Length && !(bytes[end] == 0 && bytes[end + 1] == 0))
			{
				end += 2;
			}
			int len = end - start;
			if (len < 2 || len > 520) return "";
			try { return Encoding.Unicode.GetString(bytes, start, len).Trim(); }
			catch { return ""; }
		}

		private static DateTime DosDateTimeToUtc(ushort dosDate, ushort dosTime)
		{
			if (dosDate == 0) return DateTime.MinValue;
			int day = dosDate & 0x1F;
			int month = (dosDate >> 5) & 0x0F;
			int year = ((dosDate >> 9) & 0x7F) + 1980;
			int sec = (dosTime & 0x1F) * 2;
			int min = (dosTime >> 5) & 0x3F;
			int hour = (dosTime >> 11) & 0x1F;
			if (year < 2000 || year > 2099 || month < 1 || month > 12 || day < 1 || day > 31 || hour > 23 || min > 59 || sec > 59)
			{
				return DateTime.MinValue;
			}
			try
			{
				DateTime dt = new DateTime(year, month, day, hour, min, sec, DateTimeKind.Utc);
				return dt <= DateTime.UtcNow.AddDays(1) ? dt : DateTime.MinValue;
			}
			catch { return DateTime.MinValue; }
		}

		private static bool IsValidSegmentName(string name)
		{
			if (string.IsNullOrEmpty(name)) return false;
			string t = name.Trim();
			if (t.Length == 0 || t.Length > 260) return false;
			if (t.StartsWith("{") && t.EndsWith("}")) return false;
			for (int i = 0; i < t.Length; i++)
			{
				char c = t[i];
				if (char.IsControl(c)) return false;
			}
			return true;
		}

		#endregion

		#region Path Reconstruction, Cheat Matching & System Helpers

		private static string CombineShellPath(string parent, ParsedPidlSegment seg)
		{
			if (seg.IsVirtualRoot || string.IsNullOrEmpty(seg.FolderName)) return parent;
			string fn = seg.FolderName.Trim();
			if (fn.Length >= 3 && char.IsLetter(fn[0]) && fn[1] == ':' && fn[2] == '\\')
			{
				return fn;
			}
			if (string.IsNullOrEmpty(parent)) return fn;
			return parent.EndsWith("\\") ? (parent + fn) : (parent + "\\" + fn);
		}

		private static string ExtractDriveLetter(string path)
		{
			if (!string.IsNullOrEmpty(path) && path.Length >= 2 && char.IsLetter(path[0]) && path[1] == ':')
			{
				return char.ToUpperInvariant(path[0]) + ":";
			}
			return "";
		}

		private static Dictionary<int, int> ParseMruListEx(byte[] raw)
		{
			Dictionary<int, int> map = new Dictionary<int, int>();
			if (raw == null || raw.Length < 4) return map;
			int order = 0;
			for (int i = 0; i + 4 <= raw.Length; i += 4)
			{
				int slot = BitConverter.ToInt32(raw, i);
				if (slot < 0) break;
				if (!map.ContainsKey(slot))
				{
					map[slot] = order++;
				}
			}
			return map;
		}

		private static int ReadChildNodeSlot(RegistryKey parentKey, string subName)
		{
			try
			{
				using (RegistryKey sub = parentKey.OpenSubKey(subName))
				{
					if (sub != null)
					{
						object ns = sub.GetValue("NodeSlot");
						if (ns != null)
						{
							int parsed;
							if (int.TryParse(ns.ToString(), out parsed)) return parsed;
						}
					}
				}
			}
			catch { }
			return 0;
		}

		private static string MatchCheatFolderPath(string fullPath, string folderName)
		{
			string pathLow = (fullPath ?? "").Replace('/', '\\').ToLowerInvariant();
			string nameLow = (folderName ?? "").ToLowerInvariant();

			if (pathLow.Contains("mccheatchecker") || pathLow.Contains("verify_phase") ||
				pathLow.Contains("antigravity\\brain") || pathLow.Contains("screenshare"))
			{
				return null;
			}

			// Exact safemod check (never Windows SafeMode)
			if (HighLevelLuytenHxdEngine.ContainsWordToken(nameLow, "safemod") &&
				!nameLow.Contains("safemode") && !nameLow.Contains("safeboot"))
			{
				return "safemod";
			}

			// Guarded English nouns to avoid false positives on unrelated games/media folders
			if (HighLevelLuytenHxdEngine.ContainsWordToken(nameLow, "wild"))
			{
				if (nameLow == "wild" || nameLow.Contains("wildclient") || nameLow.Contains("wild client")) return "wild";
			}
			if (HighLevelLuytenHxdEngine.ContainsWordToken(nameLow, "impact"))
			{
				if ((nameLow == "impact" || nameLow.Contains("impactclient") || nameLow.Contains("impact client") || pathLow.Contains("minecraft")) &&
					!pathLow.Contains("genshin"))
				{
					return "impact";
				}
			}
			if (HighLevelLuytenHxdEngine.ContainsWordToken(nameLow, "meteor"))
			{
				if (nameLow == "meteor" || nameLow.Contains("meteorclient") || nameLow.Contains("meteor-client") || pathLow.Contains("minecraft"))
				{
					return "meteor";
				}
			}
			if (HighLevelLuytenHxdEngine.ContainsWordToken(nameLow, "xray") || HighLevelLuytenHxdEngine.ContainsWordToken(nameLow, "x-ray"))
			{
				if (nameLow == "xray" || nameLow == "x-ray" || pathLow.Contains("minecraft") || pathLow.Contains("resourcepacks") || pathLow.Contains("texture"))
				{
					return "xray";
				}
			}

			for (int i = 0; i < CheatTokens.Length; i++)
			{
				string tok = CheatTokens[i];
				if (string.IsNullOrEmpty(tok)) continue;
				if (tok == "expensive")
				{
					if (HighLevelLuytenHxdEngine.ContainsWordToken(nameLow, "expensive") &&
						(nameLow == "expensive" || nameLow.Contains("expensiveclient") || nameLow.Contains("client") || pathLow.Contains("minecraft")))
					{
						return "expensive";
					}
					continue;
				}
				if (HighLevelLuytenHxdEngine.ContainsWordToken(nameLow, tok))
				{
					return tok;
				}
				if (tok.Length >= 6 && HighLevelLuytenHxdEngine.ContainsWordToken(pathLow, tok))
				{
					return tok;
				}
			}
			return null;
		}

		private static Dictionary<string, DriveType> BuildDriveTypeMap()
		{
			Dictionary<string, DriveType> map = new Dictionary<string, DriveType>(StringComparer.OrdinalIgnoreCase);
			try
			{
				DriveInfo[] all = DriveInfo.GetDrives();
				for (int i = 0; i < all.Length; i++)
				{
					string letter = all[i].Name.TrimEnd('\\');
					map[letter] = all[i].DriveType;
				}
			}
			catch { }
			return map;
		}

		private static Dictionary<Guid, string> BuildKnownFolderMap()
		{
			Dictionary<Guid, string> map = new Dictionary<Guid, string>();
			string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			map[new Guid("59031A47-3F72-44A7-89C5-5595FE6B30EE")] = profile;
			map[new Guid("B4BFCC3A-DB2C-424C-B029-7FE99A87C641")] = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
			map[new Guid("374DE290-123F-4565-9164-39C4925E467B")] = Path.Combine(profile, "Downloads");
			map[new Guid("088E3905-0323-4B02-9826-5D99428E115F")] = Path.Combine(profile, "Downloads");
			map[new Guid("FDD39AD0-238F-46AF-ADB4-6C85480369C7")] = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
			map[new Guid("D3162B92-9365-467A-956B-92703ACA08AF")] = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
			map[new Guid("33E28130-4E1E-4676-835A-98395C3BC3BB")] = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
			map[new Guid("F86FA3AB-70D2-4FC7-9C99-FCBF05467F3A")] = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
			map[new Guid("18989B1D-99B5-455B-841C-AB7C74E4DDFC")] = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
			map[new Guid("A0953C92-50DC-43BF-BE83-3742FED03C9C")] = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
			map[new Guid("4BD8D571-6D19-48D3-BE97-422220080E43")] = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
			map[new Guid("3DFDF296-DBEC-4FB4-81D1-6A3438BCF4DE")] = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
			map[new Guid("3EB685DB-65F9-4CF6-A03A-E3EF65729F3D")] = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
			map[new Guid("F1B32785-6FBA-4FCF-9D55-7B8E7F157091")] = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
			return map;
		}

		private static DateTime ReadOsInstallDateUtc()
		{
			try
			{
				using (RegistryKey rk = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
				{
					if (rk != null)
					{
						object val = rk.GetValue("InstallDate");
						long unixSec;
						if (val != null && long.TryParse(val.ToString(), out unixSec) && unixSec > 946684800L)
						{
							return new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(unixSec);
						}
					}
				}
			}
			catch { }
			return DateTime.MinValue;
		}

		private static bool HasRecentDocsUsage()
		{
			try
			{
				using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\RecentDocs"))
				{
					if (rk != null && (rk.ValueCount > 2 || rk.SubKeyCount > 2)) return true;
				}
			}
			catch { }
			return false;
		}

		#endregion
	}
}
