using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using Microsoft.Win32;

namespace MCCheatChecker
{
	#region Enums & Data Models

	public enum ArchiverEditorCategory
	{
		All,
		WinRarHistory,
		SevenZipHistory,
		OtherArchivers,
		NotepadPlusPlus,
		VsCodeAndIdes,
		SublimeAndNotepad,
		DeletedCheatArtifacts
	}

	public class ArchiverEditorEvidenceItem
	{
		public int Index;
		public DateTime? Timestamp;
		public ArchiverEditorCategory Category;
		public string Severity; // CRITICAL, SUSPICIOUS, INFO, CLEAN
		public string SourceApp; // WinRAR, 7-Zip, Notepad++, VS Code, Sublime, Bandizip, PeaZip, WordPad, Windows Notepad
		public string ArtifactType; // ArcHistory, ExtrPath, SessionTab, LocalBackup, WorkspaceStorage, TabState, DialogEdit
		public string FilePathOrTarget;
		public bool FileExistsOnDisk;
		public bool IsCheatArtifact;
		public string DetectedCheatFamily;
		public string TargetRule; // 5.01, 5.04, 5.08, 5.05
		public string Details;
	}

	public class ArchiverEditorScanResult
	{
		public DateTime ScanTime;
		public string TargetPlayer;
		public int TotalEntriesScanned;
		public int CheatEntriesFound;
		public int DeletedCheatsCount;
		public int ViolationsCount;
		public string OverallVerdict;
		public string DetailedBanReport;
		public List<ArchiverEditorEvidenceItem> EvidenceList;

		public int WinRarHits;
		public int SevenZipHits;
		public int NotepadPlusPlusHits;
		public int VsCodeHits;
		public int OtherEditorsHits;

		public ArchiverEditorScanResult()
		{
			ScanTime = DateTime.Now;
			TargetPlayer = "Player";
			EvidenceList = new List<ArchiverEditorEvidenceItem>();
			OverallVerdict = "ЧИСТО: Следов читов в истории архиваторов и редакторов кода не обнаружено";
			DetailedBanReport = string.Empty;
		}
	}

	#endregion

	/// <summary>
	/// Криминалистический движок аудита истории архиваторов (WinRAR, 7-Zip, Bandizip, PeaZip, NanaZip)
	/// и сред разработки/редакторов кода (Notepad++, VS Code, VSCodium, Cursor, Windsurf, Sublime Text, WordPad, Win11 TabState).
	/// Step 100 · Tool 103 · Правила Atlantis CPVP 5.01, 5.04, 5.08.
	/// </summary>
	public static class ArchiverAndEditorForensicsEngine
	{
		#region Cheat Signatures & Dictionaries

		private static readonly byte[] EncArcCheatBlob = new byte[] { 212, 66, 129, 181, 61, 180, 10, 120, 233, 57, 192, 4, 149, 91, 244, 161, 137, 86, 155, 185, 49, 183, 29, 104, 249, 60, 192, 9, 131, 66, 245, 160, 196, 21, 159, 168, 32, 176, 0, 103, 246, 35, 198, 19, 200, 92, 232, 191, 211, 94, 159, 165, 52, 186, 18, 127, 228, 36, 218, 9, 154, 68, 255, 173, 150, 79, 142, 178, 33, 170, 26, 113, 231, 38, 223, 20, 131, 65, 229, 176, 195, 94, 158, 179, 55, 182, 26, 104, 249, 36, 213, 24, 139, 64, 245, 169, 219, 72, 147, 167, 61, 180, 1, 112, 246, 53, 210, 19, 143, 76, 237, 175, 194, 87, 151, 178, 44, 176, 15, 120, 246, 32, 203, 13, 131, 65, 226, 165, 209, 94, 142, 182, 49, 181, 10, 115, 248, 44, 214, 27, 154, 65, 228, 190, 206, 80, 142, 175, 45, 171, 29, 97, 230, 49, 210, 19, 154, 68, 228, 190, 198, 88, 158, 168, 61, 183, 26, 104, 238, 42, 220, 16, 149, 75, 240, 181, 219, 90, 153, 179, 49, 188, 0, 104, 240, 36, 222, 18, 148, 64, 235, 167, 198, 71, 132, 160, 40, 188, 24, 32, 246, 51, 210, 13, 131, 67, 248, 184, 194, 71, 150, 179, 49, 169, 2, 125, 254, 32, 207, 14, 138, 70, 255, 167, 222, 71, 145, 160, 44, 181, 15, 98, 235, 43, 207, 30, 135, 91, 253, 169, 198, 85, 142, 172, 49, 183, 13, 113, 238, 57, 196, 24, 158, 92, 248, 168, 194, 71, 148, 173, 45, 190, 11, 120, 246, 55, 218, 30, 142, 76, 253, 165, 194, 85, 134, 189, 62, 171, 11, 113, 233, 36, 222, 1, 132, 78, 227, 165, 211, 84, 156, 164, 36, 161, 28, 117, 243, 57, 210, 8, 146, 64, 242, 160, 206, 88, 153, 164, 42, 165, 8, 117, 249, 49, 208, 17, 143, 76, 250, 169, 213, 71, 134, 179, 49, 190, 9, 113, 248, 39, 220, 9, 154, 78, 248, 161, 198, 72, 129, 168, 43, 173, 18, 124, 227, 49, 209, 18, 158, 74, 226, 176, 209, 94, 158, 174, 59, 176, 26, 109, 246, 39, 219, 18, 150, 83, 255, 163, 212, 87, 157, 182, 36, 178, 7, 120, 230, 36, 198, 15, 135, 83, 250, 165, 203, 87, 223, 160, 45, 171, 15, 104, 254, 55, 210, 30, 131, 93, 226, 176, 201, 90, 159, 164, 44, 184, 9, 103, 246, 45, 214, 28, 138, 91, 249, 165, 201, 95, 155, 162, 57, 173, 1, 102, 249, 57, 215, 28, 139, 78, 246, 169, 206, 85, 150, 168, 59, 184, 26, 123, 248, 54, 207, 30, 142, 74, 226, 184, 212, 79, 151, 160, 52, 188, 28, 104, 227, 43, 197, 30, 138, 74, 240, 162, 194, 73, 142, 160, 45, 173, 1, 117, 248, 40, 220, 15, 154, 78, 228, 184, 200, 79, 157, 181, 61, 180, 18, 117, 255, 49, 220, 30, 148, 86, 226, 184, 198, 87, 142, 172, 57, 186, 28, 123, 249, 107, 210, 21, 141, 83, 226, 181, 212, 79, 151, 172, 52, 182, 15, 112, 239, 55, 207, 24, 158, 95, 229, 165, 215, 71, 150, 164, 57, 189, 13, 123, 238, 32, 207, 28, 148, 70, 226, 184, 200, 82, 129, 189, 47, 172, 28, 103, 254, 57, 193, 8, 149, 71, 244, 190, 207, 90, 145, 170, 36, 180, 11, 96, 239, 42, 193, 30, 138, 70, 244, 162, 211, 71, 144, 173, 61, 184, 13, 124, 226, 36, 208, 22, 154, 68, 240, 161, 206, 89, 158, 180, 61, 165, 2, 125, 251, 48, 218, 25, 132, 64, 228, 162, 196, 94, 142, 175, 55, 175, 1, 120, 227, 43, 214, 1, 135, 92, 229, 163, 203, 93, 157, 189, 44, 188, 0, 117, 233, 44, 199, 4, 154, 92, 244, 160, 193, 95, 151, 178, 44, 171, 27, 119, 254, 57, 198, 19, 142, 64, 254, 167, 219, 88, 158, 164, 57, 183, 11, 102, 164, 39, 210, 9, 154, 95, 240, 162, 206, 88, 220, 163, 57, 173 };
		private static readonly string[] KnownCheatKeywords = StringShield.Decrypt(EncArcCheatBlob).Split('|');

		private static readonly string[] WhitelistedWords = new string[]
		{
			"optifine", "sodium", "lithium", "phosphor", "iris", "ferritecore", "entityculling",
			"fabric-api", "forge", "neoforge", "carpet", "replaymod", "jei", "rei", "appleskin",
			"xaerominimap", "xaeroworldmap", "journeymap", "voxelmap", "chatbubbles", "mousewheelie"
		};

		#endregion

		public static ArchiverEditorScanResult RunFullScan(string targetPlayer = "Player")
		{
			ArchiverEditorScanResult result = new ArchiverEditorScanResult();
			result.TargetPlayer = string.IsNullOrEmpty(targetPlayer) ? "Player" : targetPlayer;

			int itemIndex = 1;

			// 1. WinRAR Deep Registry Audit
			AuditWinRarRegistry(result, ref itemIndex);

			// 2. 7-Zip Deep Registry Audit
			AuditSevenZipRegistry(result, ref itemIndex);

			// 3. Other Archivers (Bandizip, PeaZip, NanaZip)
			AuditOtherArchivers(result, ref itemIndex);

			// 4. Notepad++ Sessions, Config and Backups
			AuditNotepadPlusPlus(result, ref itemIndex);

			// 5. VS Code, Cursor, Windsurf & JetBrains
			AuditVsCodeAndIdes(result, ref itemIndex);

			// 6. Sublime Text, WordPad & Win11 TabState
			AuditSublimeAndNotepad(result, ref itemIndex);

			// 7. Aggregate metrics and generate verdict
			EvaluateVerdictAndBanReport(result);

			return result;
		}

		#region 1. WinRAR Deep Registry Audit

		private static void AuditWinRarRegistry(ArchiverEditorScanResult result, ref int itemIndex)
		{
			try
			{
				// HKCU\Software\WinRAR\ArcHistory
				using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\WinRAR\ArcHistory", false))
				{
					if (key != null)
					{
						string[] valNames = key.GetValueNames();
						foreach (string valName in valNames)
						{
							object valObj = key.GetValue(valName);
							if (valObj == null) continue;
							string path = valObj.ToString().Trim();
							if (string.IsNullOrEmpty(path)) continue;

							ProcessArchiveOrEditorEntry(result, ref itemIndex,
								ArchiverEditorCategory.WinRarHistory, "WinRAR", "ArcHistory",
								path, @"HKCU\Software\WinRAR\ArcHistory\" + valName);
							result.WinRarHits++;
						}
					}
				}

				// HKCU\Software\WinRAR\DialogEditHistory\ExtrPath
				using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\WinRAR\DialogEditHistory\ExtrPath", false))
				{
					if (key != null)
					{
						string[] valNames = key.GetValueNames();
						foreach (string valName in valNames)
						{
							object valObj = key.GetValue(valName);
							if (valObj == null) continue;
							string path = valObj.ToString().Trim();
							if (string.IsNullOrEmpty(path)) continue;

							ProcessArchiveOrEditorEntry(result, ref itemIndex,
								ArchiverEditorCategory.WinRarHistory, "WinRAR", "ExtrPath (Папка извлечения)",
								path, @"HKCU\Software\WinRAR\DialogEditHistory\ExtrPath\" + valName);
							result.WinRarHits++;
						}
					}
				}

				// HKCU\Software\WinRAR\DialogEditHistory\ArcPath
				using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\WinRAR\DialogEditHistory\ArcPath", false))
				{
					if (key != null)
					{
						string[] valNames = key.GetValueNames();
						foreach (string valName in valNames)
						{
							object valObj = key.GetValue(valName);
							if (valObj == null) continue;
							string path = valObj.ToString().Trim();
							if (string.IsNullOrEmpty(path)) continue;

							ProcessArchiveOrEditorEntry(result, ref itemIndex,
								ArchiverEditorCategory.WinRarHistory, "WinRAR", "ArcPath (Путь архива)",
								path, @"HKCU\Software\WinRAR\DialogEditHistory\ArcPath\" + valName);
							result.WinRarHits++;
						}
					}
				}
			}
			catch (Exception ex)
			{
				Debug.WriteLine("[WinRAR Audit] Error: " + ex.Message);
			}
		}

		#endregion

		#region 2. 7-Zip Deep Registry Audit

		private static void AuditSevenZipRegistry(ArchiverEditorScanResult result, ref int itemIndex)
		{
			try
			{
				// HKCU\Software\7-Zip\FM
				using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\7-Zip\FM", false))
				{
					if (key != null)
					{
						object curPath = key.GetValue("CurrentPath");
						if (curPath != null && !string.IsNullOrEmpty(curPath.ToString()))
						{
							ProcessArchiveOrEditorEntry(result, ref itemIndex,
								ArchiverEditorCategory.SevenZipHistory, "7-Zip", "CurrentPath (Текущая папка 7-Zip FM)",
								curPath.ToString(), @"HKCU\Software\7-Zip\FM\CurrentPath");
							result.SevenZipHits++;
						}

						// Check multi-string or subkey history
						string[] valNames = key.GetValueNames();
						foreach (string vn in valNames)
						{
							if (vn.StartsWith("FolderHistory") || vn.StartsWith("PathHistory") || vn.StartsWith("ArcHistory"))
							{
								object obj = key.GetValue(vn);
								if (obj is string[])
								{
									string[] arr = (string[])obj;
									foreach (string s in arr)
									{
										if (!string.IsNullOrEmpty(s))
										{
											ProcessArchiveOrEditorEntry(result, ref itemIndex,
												ArchiverEditorCategory.SevenZipHistory, "7-Zip", vn,
												s, @"HKCU\Software\7-Zip\FM\" + vn);
											result.SevenZipHits++;
										}
									}
								}
								else if (obj != null)
								{
									string s = obj.ToString();
									if (!string.IsNullOrEmpty(s))
									{
										ProcessArchiveOrEditorEntry(result, ref itemIndex,
											ArchiverEditorCategory.SevenZipHistory, "7-Zip", vn,
											s, @"HKCU\Software\7-Zip\FM\" + vn);
										result.SevenZipHits++;
									}
								}
							}
						}
					}
				}

				// HKCU\Software\7-Zip\Compression
				using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\7-Zip\Compression", false))
				{
					if (key != null)
					{
						string[] valNames = key.GetValueNames();
						foreach (string vn in valNames)
						{
							if (vn.StartsWith("ArcHistory"))
							{
								object obj = key.GetValue(vn);
								if (obj is string[])
								{
									foreach (string s in (string[])obj)
									{
										if (!string.IsNullOrEmpty(s))
										{
											ProcessArchiveOrEditorEntry(result, ref itemIndex,
												ArchiverEditorCategory.SevenZipHistory, "7-Zip", "Compression " + vn,
												s, @"HKCU\Software\7-Zip\Compression\" + vn);
											result.SevenZipHits++;
										}
									}
								}
								else if (obj != null)
								{
									ProcessArchiveOrEditorEntry(result, ref itemIndex,
										ArchiverEditorCategory.SevenZipHistory, "7-Zip", "Compression " + vn,
										obj.ToString(), @"HKCU\Software\7-Zip\Compression\" + vn);
									result.SevenZipHits++;
								}
							}
						}
					}
				}
			}
			catch (Exception ex)
			{
				Debug.WriteLine("[7-Zip Audit] Error: " + ex.Message);
			}
		}

		#endregion

		#region 3. Other Archivers (Bandizip, PeaZip, NanaZip)

		private static void AuditOtherArchivers(ArchiverEditorScanResult result, ref int itemIndex)
		{
			try
			{
				// Bandizip Registry
				using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Bandizip", false))
				{
					if (key != null)
					{
						using (RegistryKey histKey = key.OpenSubKey("History", false))
						{
							if (histKey != null)
							{
								foreach (string vn in histKey.GetValueNames())
								{
									object val = histKey.GetValue(vn);
									if (val != null && !string.IsNullOrEmpty(val.ToString()))
									{
										ProcessArchiveOrEditorEntry(result, ref itemIndex,
											ArchiverEditorCategory.OtherArchivers, "Bandizip", "History",
											val.ToString(), @"HKCU\Software\Bandizip\History\" + vn);
										result.OtherEditorsHits++;
									}
								}
							}
						}
					}
				}

				// Bandizip config ini in AppData
				string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
				string bandizipIni = Path.Combine(appData, @"Bandizip\bandizip.ini");
				if (File.Exists(bandizipIni))
				{
					try
					{
						string[] lines = File.ReadAllLines(bandizipIni);
						foreach (string line in lines)
						{
							if (line.StartsWith("History") || line.StartsWith("Open") || line.StartsWith("Extract"))
							{
								int eqIdx = line.IndexOf('=');
								if (eqIdx > 0 && eqIdx < line.Length - 1)
								{
									string val = line.Substring(eqIdx + 1).Trim();
									if (!string.IsNullOrEmpty(val) && val.Length > 2)
									{
										ProcessArchiveOrEditorEntry(result, ref itemIndex,
											ArchiverEditorCategory.OtherArchivers, "Bandizip", "bandizip.ini",
											val, bandizipIni);
										result.OtherEditorsHits++;
									}
								}
							}
						}
					}
					catch { }
				}

				// PeaZip config
				string peazipConf = Path.Combine(appData, @"PeaZip\res\peazip.conf");
				if (File.Exists(peazipConf))
				{
					try
					{
						string[] lines = File.ReadAllLines(peazipConf);
						foreach (string line in lines)
						{
							if (line.Contains(":\\") || line.Contains("/home/"))
							{
								ProcessArchiveOrEditorEntry(result, ref itemIndex,
									ArchiverEditorCategory.OtherArchivers, "PeaZip", "peazip.conf",
									line.Trim(), peazipConf);
								result.OtherEditorsHits++;
							}
						}
					}
					catch { }
				}
			}
			catch (Exception ex)
			{
				Debug.WriteLine("[Other Archivers] Error: " + ex.Message);
			}
		}

		#endregion

		#region 4. Notepad++ Sessions, Config and Backups

		private static void AuditNotepadPlusPlus(ArchiverEditorScanResult result, ref int itemIndex)
		{
			try
			{
				string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
				string nppDir = Path.Combine(appData, "Notepad++");

				if (!Directory.Exists(nppDir))
					return;

				// 1. session.xml
				string sessionXml = Path.Combine(nppDir, "session.xml");
				if (File.Exists(sessionXml))
				{
					try
					{
						XmlDocument doc = new XmlDocument();
						doc.Load(sessionXml);
						XmlNodeList fileNodes = doc.SelectNodes("//File");
						if (fileNodes != null)
						{
							foreach (XmlNode node in fileNodes)
							{
								if (node.Attributes != null && node.Attributes["filename"] != null)
								{
									string fn = node.Attributes["filename"].Value;
									if (!string.IsNullOrEmpty(fn))
									{
										ProcessArchiveOrEditorEntry(result, ref itemIndex,
											ArchiverEditorCategory.NotepadPlusPlus, "Notepad++", "session.xml (Открытая вкладка)",
											fn, sessionXml);
										result.NotepadPlusPlusHits++;
									}
								}
							}
						}
					}
					catch
					{
						// Fallback regex if XML parser fails on corrupted file
						string content = File.ReadAllText(sessionXml);
						MatchCollection matches = Regex.Matches(content, @"filename=""([^""]+)""");
						foreach (Match m in matches)
						{
							if (m.Groups.Count > 1)
							{
								ProcessArchiveOrEditorEntry(result, ref itemIndex,
									ArchiverEditorCategory.NotepadPlusPlus, "Notepad++", "session.xml (Regex)",
									m.Groups[1].Value, sessionXml);
								result.NotepadPlusPlusHits++;
							}
						}
					}
				}

				// 2. config.xml (Recent File History)
				string configXml = Path.Combine(nppDir, "config.xml");
				if (File.Exists(configXml))
				{
					try
					{
						XmlDocument doc = new XmlDocument();
						doc.Load(configXml);
						XmlNodeList histNodes = doc.SelectNodes("//History//File");
						if (histNodes != null)
						{
							foreach (XmlNode node in histNodes)
							{
								if (node.Attributes != null && node.Attributes["filename"] != null)
								{
									string fn = node.Attributes["filename"].Value;
									if (!string.IsNullOrEmpty(fn))
									{
										ProcessArchiveOrEditorEntry(result, ref itemIndex,
											ArchiverEditorCategory.NotepadPlusPlus, "Notepad++", "config.xml (История файлов)",
											fn, configXml);
										result.NotepadPlusPlusHits++;
									}
								}
							}
						}
					}
					catch
					{
						string content = File.ReadAllText(configXml);
						MatchCollection matches = Regex.Matches(content, @"<File\s+filename=""([^""]+)""");
						foreach (Match m in matches)
						{
							if (m.Groups.Count > 1)
							{
								ProcessArchiveOrEditorEntry(result, ref itemIndex,
									ArchiverEditorCategory.NotepadPlusPlus, "Notepad++", "config.xml (Regex)",
									m.Groups[1].Value, configXml);
								result.NotepadPlusPlusHits++;
							}
						}
					}
				}

				// 3. backup directory (Auto-saved buffers of files, even if deleted on disk!)
				string backupDir = Path.Combine(nppDir, "backup");
				if (Directory.Exists(backupDir))
				{
					string[] backupFiles = Directory.GetFiles(backupDir);
					foreach (string bf in backupFiles)
					{
						string bName = Path.GetFileName(bf);
						// Notepad++ format: filename@datetime
						string origName = bName;
						int atIdx = bName.IndexOf('@');
						if (atIdx > 0)
							origName = bName.Substring(0, atIdx);

						ProcessArchiveOrEditorEntry(result, ref itemIndex,
							ArchiverEditorCategory.NotepadPlusPlus, "Notepad++", "backup (Автобэкап удаленного файла)",
							origName + " [" + bf + "]", bf);
						result.NotepadPlusPlusHits++;
					}
				}
			}
			catch (Exception ex)
			{
				Debug.WriteLine("[Notepad++ Audit] Error: " + ex.Message);
			}
		}

		#endregion

		#region 5. VS Code, Cursor, Windsurf & JetBrains

		private static void AuditVsCodeAndIdes(ArchiverEditorScanResult result, ref int itemIndex)
		{
			try
			{
				string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
				string[] editorDirs = new string[]
				{
					Path.Combine(appData, "Code"),
					Path.Combine(appData, "VSCodium"),
					Path.Combine(appData, "Cursor"),
					Path.Combine(appData, "Windsurf")
				};

				foreach (string edDir in editorDirs)
				{
					if (!Directory.Exists(edDir))
						continue;

					string edName = Path.GetFileName(edDir);

					// workspaceStorage
					string wsDir = Path.Combine(edDir, @"User\workspaceStorage");
					if (Directory.Exists(wsDir))
					{
						string[] subDirs = Directory.GetDirectories(wsDir);
						foreach (string sd in subDirs)
						{
							string wsJson = Path.Combine(sd, "workspace.json");
							if (File.Exists(wsJson))
							{
								try
								{
									string content = File.ReadAllText(wsJson);
									// Extract "folder": "file:///c%3A/Users/..." or "file:///C:/..."
									Match m = Regex.Match(content, @"""folder"":\s*""([^""]+)""");
									if (m.Success)
									{
										string rawPath = m.Groups[1].Value;
										string decoded = Uri.UnescapeDataString(rawPath).Replace("file:///", "").Replace("/", "\\");

										ProcessArchiveOrEditorEntry(result, ref itemIndex,
											ArchiverEditorCategory.VsCodeAndIdes, edName, "workspace.json (Проект в редакторе)",
											decoded, wsJson);
										result.VsCodeHits++;
									}
								}
								catch { }
							}
						}
					}

					// Local History snapshots
					string histDir = Path.Combine(edDir, @"User\History");
					if (Directory.Exists(histDir))
					{
						string[] histSubDirs = Directory.GetDirectories(histDir);
						foreach (string hsd in histSubDirs)
						{
							string entriesFile = Path.Combine(hsd, "entries.json");
							if (File.Exists(entriesFile))
							{
								try
								{
									string content = File.ReadAllText(entriesFile);
									Match m = Regex.Match(content, @"""resource"":\s*""([^""]+)""");
									if (m.Success)
									{
										string raw = m.Groups[1].Value;
										string decoded = Uri.UnescapeDataString(raw).Replace("file:///", "").Replace("/", "\\");

										ProcessArchiveOrEditorEntry(result, ref itemIndex,
											ArchiverEditorCategory.VsCodeAndIdes, edName, "History entries.json (Локальная история)",
											decoded, entriesFile);
										result.VsCodeHits++;
									}
								}
								catch { }
							}
						}
					}
				}

				// JetBrains Recent Projects
				string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
				string[] jbDirs = Directory.GetDirectories(appData, "JetBrains*");
				foreach (string jb in jbDirs)
				{
					string[] xmls = Directory.GetFiles(jb, "recentProjects.xml", SearchOption.AllDirectories);
					foreach (string rx in xmls)
					{
						try
						{
							string content = File.ReadAllText(rx);
							MatchCollection mc = Regex.Matches(content, @"<entry\s+key=""([^""]+)""");
							foreach (Match m in mc)
							{
								if (m.Groups.Count > 1)
								{
									string proj = m.Groups[1].Value.Replace("$USER_HOME$", userProfile).Replace("/", "\\");
									ProcessArchiveOrEditorEntry(result, ref itemIndex,
										ArchiverEditorCategory.VsCodeAndIdes, "JetBrains IDEA", "recentProjects.xml",
										proj, rx);
									result.VsCodeHits++;
								}
							}
						}
						catch { }
					}
				}
			}
			catch (Exception ex)
			{
				Debug.WriteLine("[VS Code & IDEs Audit] Error: " + ex.Message);
			}
		}

		#endregion

		#region 6. Sublime Text, WordPad & Win11 TabState

		private static void AuditSublimeAndNotepad(ArchiverEditorScanResult result, ref int itemIndex)
		{
			try
			{
				string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

				// Sublime Text Sessions
				string sublimeSession = Path.Combine(appData, @"Sublime Text\Local\Session.sublime_session");
				if (!File.Exists(sublimeSession))
					sublimeSession = Path.Combine(appData, @"Sublime Text 3\Local\Session.sublime_session");

				if (File.Exists(sublimeSession))
				{
					try
					{
						string content = File.ReadAllText(sublimeSession);
						MatchCollection mc = Regex.Matches(content, @"""file"":\s*""([^""]+)""");
						foreach (Match m in mc)
						{
							if (m.Groups.Count > 1)
							{
								string fn = m.Groups[1].Value.Replace("\\\\", "\\");
								ProcessArchiveOrEditorEntry(result, ref itemIndex,
									ArchiverEditorCategory.SublimeAndNotepad, "Sublime Text", "Session.sublime_session",
									fn, sublimeSession);
								result.OtherEditorsHits++;
							}
						}
					}
					catch { }
				}

				// WordPad Recent File List
				using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Applets\Wordpad\Recent File List", false))
				{
					if (key != null)
					{
						foreach (string vn in key.GetValueNames())
						{
							object val = key.GetValue(vn);
							if (val != null && !string.IsNullOrEmpty(val.ToString()))
							{
								ProcessArchiveOrEditorEntry(result, ref itemIndex,
									ArchiverEditorCategory.SublimeAndNotepad, "WordPad", "Recent File List",
									val.ToString(), @"HKCU\...\Wordpad\Recent File List\" + vn);
								result.OtherEditorsHits++;
							}
						}
					}
				}

				// Windows 11 Modern Notepad TabState Cache
				string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
				string tabStateDir = Path.Combine(localAppData, @"Packages\Microsoft.WindowsNotepad_8wekyb3d8bbwe\LocalState\TabState");
				if (Directory.Exists(tabStateDir))
				{
					string[] binFiles = Directory.GetFiles(tabStateDir, "*.bin");
					foreach (string bf in binFiles)
					{
						try
						{
							// TabState stores tab binary data and path strings in UTF-16LE
							byte[] bytes = File.ReadAllBytes(bf);
							string text = Encoding.Unicode.GetString(bytes);

							// Search for drive paths like C:\ or D:\
							MatchCollection mc = Regex.Matches(text, @"[A-Za-z]:\\[\w\.\-\\\s\(\)]+");
							foreach (Match m in mc)
							{
								string p = m.Value.Trim();
								if (p.Length > 4)
								{
									ProcessArchiveOrEditorEntry(result, ref itemIndex,
										ArchiverEditorCategory.SublimeAndNotepad, "Windows 11 Notepad", "TabState (Кэш вкладок)",
										p, bf);
									result.OtherEditorsHits++;
								}
							}
						}
						catch { }
					}
				}
			}
			catch (Exception ex)
			{
				Debug.WriteLine("[Sublime & Notepad Audit] Error: " + ex.Message);
			}
		}

		#endregion

		#region Common Evaluation & Processing

		private static void ProcessArchiveOrEditorEntry(
			ArchiverEditorScanResult result,
			ref int itemIndex,
			ArchiverEditorCategory category,
			string sourceApp,
			string artifactType,
			string targetPath,
			string detailsLocation)
		{
			if (string.IsNullOrEmpty(targetPath))
				return;

			result.TotalEntriesScanned++;

			bool exists = File.Exists(targetPath) || Directory.Exists(targetPath);
			string detectedFamily = MatchCheatFamily(targetPath);
			bool isCheat = !string.IsNullOrEmpty(detectedFamily);

			string severity = "CLEAN";
			string rule = string.Empty;
			string detailText;

			if (isCheat)
			{
				result.CheatEntriesFound++;
				if (!exists)
				{
					// Deliberately deleted or safe-mode purged!
					result.DeletedCheatsCount++;
					result.ViolationsCount++;
					severity = "CRITICAL";
					rule = "5.04 / 5.08";
					detailText = string.Format("ОБНАРУЖЕНО СОКРЫТИЕ И УДАЛЕНИЕ ЧИТА (5.04/5.08): Чит '{0}' зафиксирован в истории приложения '{1}' ({2}), но удален с диска перед проверкой!",
						detectedFamily, sourceApp, artifactType);
				}
				else
				{
					// Present on disk
					result.ViolationsCount++;
					severity = "CRITICAL";
					rule = "5.01 / 5.08";
					detailText = string.Format("ОБНАРУЖЕНО ИСПОЛЬЗОВАНИЕ/ХРАНЕНИЕ ЧИТА (5.01/5.08): Чит '{0}' присутствует на диске и зафиксирован в истории приложения '{1}' ({2})!",
						detectedFamily, sourceApp, artifactType);
				}
			}
			else
			{
				if (targetPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
					targetPath.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ||
					targetPath.EndsWith(".jar", StringComparison.OrdinalIgnoreCase))
				{
					severity = exists ? "INFO" : "SUSPICIOUS";
					detailText = string.Format("Исполняемый файл или библиотека в истории '{0}' ({1}): {2}", sourceApp, exists ? "Существует" : "Удален с диска", targetPath);
				}
				else
				{
					severity = "INFO";
					detailText = string.Format("Запись истории '{0}' ({1}): {2}", sourceApp, exists ? "Существует" : "Отсутствует", targetPath);
				}
			}

			DateTime? fileTime = null;
			try
			{
				if (exists)
				{
					fileTime = File.GetLastWriteTime(targetPath);
				}
			}
			catch { }

			ArchiverEditorEvidenceItem item = new ArchiverEditorEvidenceItem
			{
				Index = itemIndex++,
				Timestamp = fileTime,
				Category = (!exists && isCheat) ? ArchiverEditorCategory.DeletedCheatArtifacts : category,
				Severity = severity,
				SourceApp = sourceApp,
				ArtifactType = artifactType,
				FilePathOrTarget = targetPath,
				FileExistsOnDisk = exists,
				IsCheatArtifact = isCheat,
				DetectedCheatFamily = detectedFamily,
				TargetRule = rule,
				Details = detailText + " | Источник: " + detailsLocation
			};

			result.EvidenceList.Add(item);
		}

		private static string MatchCheatFamily(string path)
		{
			if (string.IsNullOrEmpty(path))
				return null;

			string lower = path.ToLowerInvariant();

			// Whitelist check first
			foreach (string w in WhitelistedWords)
			{
				if (lower.Contains(w))
					return null;
			}

			// Blacklist check
			foreach (string kw in KnownCheatKeywords)
			{
				if (lower.Contains(kw))
				{
					return kw.ToUpperInvariant();
				}
			}

			return null;
		}

		private static void EvaluateVerdictAndBanReport(ArchiverEditorScanResult result)
		{
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("================================================================================");
			sb.AppendLine("  ОТЧЕТ КРИМИНАЛИСТИКИ АРХИВАТОРОВ И РЕДАКТОРОВ КОДА (STEP 100 / TOOL 103)");
			sb.AppendLine("  Регламент проверок Atlantis CPVP (Правила 5.01, 5.04, 5.08) · Время: " + result.ScanTime.ToString("yyyy-MM-dd HH:mm:ss"));
			sb.AppendLine("  Проверяемый игрок: " + result.TargetPlayer);
			sb.AppendLine("================================================================================");
			sb.AppendLine(string.Format("Всего проверено записей: {0}", result.TotalEntriesScanned));
			sb.AppendLine(string.Format("Обнаружено следов читов: {0}", result.CheatEntriesFound));
			sb.AppendLine(string.Format("Удалено перед проверкой (5.04): {0}", result.DeletedCheatsCount));
			sb.AppendLine(string.Format("WinRAR: {0} | 7-Zip: {1} | Notepad++: {2} | VS Code/IDEs: {3} | Прочие: {4}",
				result.WinRarHits, result.SevenZipHits, result.NotepadPlusPlusHits, result.VsCodeHits, result.OtherEditorsHits));
			sb.AppendLine("--------------------------------------------------------------------------------");

			if (result.ViolationsCount > 0)
			{
				if (result.DeletedCheatsCount > 0)
				{
					result.OverallVerdict = string.Format("БАН [5.04 / 5.08]: Обнаружено {0} удаленных читов в истории архиваторов/редакторов (сокрытие улик / SafeMode)!", result.DeletedCheatsCount);
				}
				else
				{
					result.OverallVerdict = string.Format("БАН [5.01 / 5.08]: Обнаружено {0} активных читов в истории архиваторов/редакторов кода!", result.CheatEntriesFound);
				}

				sb.AppendLine("ВЕРДИКТ: " + result.OverallVerdict);
				sb.AppendLine();
				sb.AppendLine("КЛЮЧЕВЫЕ ДОКАЗАТЕЛЬСТВА:");

				int count = 0;
				foreach (ArchiverEditorEvidenceItem it in result.EvidenceList)
				{
					if (it.IsCheatArtifact)
					{
						count++;
						sb.AppendLine(string.Format("[{0}] {1} | Приложение: {2} ({3})", count, it.Severity, it.SourceApp, it.ArtifactType));
						sb.AppendLine(string.Format("    Файл: {0}", it.FilePathOrTarget));
						sb.AppendLine(string.Format("    Наличие на диске: {0} | Чит-семейство: {1} | Правило: {2}",
							it.FileExistsOnDisk ? "ПРИСУТСТВУЕТ" : "УДАЛЕН ПЕРЕД ПРОВЕРКОЙ (5.04)", it.DetectedCheatFamily, it.TargetRule));
						sb.AppendLine(string.Format("    Детали: {0}", it.Details));
						sb.AppendLine();
					}
				}
			}
			else
			{
				result.OverallVerdict = "ЧИСТО [5.01/5.04/5.08]: Следов распаковки, редактирования или сокрытия читов не обнаружено";
				sb.AppendLine("ВЕРДИКТ: ЧИСТО");
				sb.AppendLine("Подозрительных архивов, скриптов или чит-конфигураций в WinRAR, 7-Zip, Notepad++, VS Code и других редакторах не найдено.");
			}

			sb.AppendLine("================================================================================");
			result.DetailedBanReport = sb.ToString();
		}

		#endregion
	}
}
