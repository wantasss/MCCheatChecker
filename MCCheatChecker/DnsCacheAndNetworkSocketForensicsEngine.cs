using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;

namespace MCCheatChecker
{
	public enum DnsNetworkItemCategory
	{
		All,
		CheatDnsRecord,
		FlushedDnsCache,
		SuspiciousTcpConnection,
		HostsFileTampering,
		NormalDnsRecord,
		NormalSocket
	}

	public class DnsCacheEntryItem
	{
		public string EntryName { get; set; }
		public string RecordType { get; set; }
		public int TimeToLiveSeconds { get; set; }
		public string Data { get; set; }
		public DnsNetworkItemCategory Category { get; set; }
		public string MatchedCheat { get; set; }
		public string RuleViolation { get; set; }
		public string Verdict { get; set; }
		public CheckSeverity Severity { get; set; }
		public bool IsViolation { get; set; }

		public DnsCacheEntryItem()
		{
			EntryName = "";
			RecordType = "";
			Data = "";
			MatchedCheat = "";
			RuleViolation = "";
			Verdict = "";
			Severity = CheckSeverity.Info;
		}
	}

	public class DnsNetworkSocketItem
	{
		public string Protocol { get; set; }
		public string LocalAddress { get; set; }
		public string RemoteAddress { get; set; }
		public string State { get; set; }
		public int ProcessId { get; set; }
		public string ProcessName { get; set; }
		public bool IsMinecraftProcess { get; set; }
		public DnsNetworkItemCategory Category { get; set; }
		public string MatchedCheat { get; set; }
		public string RuleViolation { get; set; }
		public string Verdict { get; set; }
		public CheckSeverity Severity { get; set; }
		public bool IsViolation { get; set; }

		public DnsNetworkSocketItem()
		{
			Protocol = "";
			LocalAddress = "";
			RemoteAddress = "";
			State = "";
			ProcessName = "";
			MatchedCheat = "";
			RuleViolation = "";
			Verdict = "";
			Severity = CheckSeverity.Info;
		}
	}

	public class DnsNetworkScanResult
	{
		public DateTime ScanTimeUtc { get; set; }
		public TimeSpan SystemUptime { get; set; }
		public int TotalDnsRecords { get; set; }
		public int TotalSockets { get; set; }
		public bool DnsCacheFlushed { get; set; }
		public int CheatDomainsCount { get; set; }
		public int SuspiciousSocketsCount { get; set; }
		public bool HostsTampered { get; set; }
		public int ViolationCount { get; set; }
		public string OverallVerdict { get; set; }
		public List<DnsCacheEntryItem> DnsEntries { get; set; }
		public List<DnsNetworkSocketItem> Sockets { get; set; }
		public long ScanDurationMs { get; set; }

		public DnsNetworkScanResult()
		{
			OverallVerdict = "";
			DnsEntries = new List<DnsCacheEntryItem>();
			Sockets = new List<DnsNetworkSocketItem>();
		}
	}

	public static class DnsCacheAndNetworkSocketForensicsEngine
	{
		#region Win32 P/Invoke

		private const int AfInet = 2;
		private const int AfInet6 = 23;
		private const int TcpTableOwnerPidAll = 5;
		private const int UdpTableOwnerPid = 1;
		private const int DnsFreeRecordList = 1;

		[StructLayout(LayoutKind.Sequential)]
		private struct DNS_CACHE_ENTRY
		{
			public IntPtr pNext;
			public IntPtr pszName;
			public ushort wType;
			public ushort wDataLength;
			public uint dwFlags;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct MIB_TCPROW_OWNER_PID
		{
			public uint state;
			public uint localAddr;
			public uint localPort;
			public uint remoteAddr;
			public uint remotePort;
			public int owningPid;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct MIB_TCP6ROW_OWNER_PID
		{
			[MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
			public byte[] localAddr;
			public uint localScopeId;
			public uint localPort;
			[MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
			public byte[] remoteAddr;
			public uint remoteScopeId;
			public uint remotePort;
			public uint state;
			public int owningPid;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct MIB_UDPROW_OWNER_PID
		{
			public uint localAddr;
			public uint localPort;
			public int owningPid;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct MIB_UDP6ROW_OWNER_PID
		{
			[MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
			public byte[] localAddr;
			public uint localScopeId;
			public uint localPort;
			public int owningPid;
		}

		[DllImport("kernel32.dll")]
		private static extern ulong GetTickCount64();

		[DllImport("dnsapi.dll", EntryPoint = "DnsGetCacheDataTable", CharSet = CharSet.Unicode, SetLastError = true)]
		private static extern int DnsGetCacheDataTable(out IntPtr ppDnsCacheEntry);

		[DllImport("dnsapi.dll", EntryPoint = "DnsFree")]
		private static extern void DnsFree(IntPtr pData, int freeType);

		[DllImport("iphlpapi.dll", SetLastError = true)]
		private static extern uint GetExtendedTcpTable(IntPtr pTcpTable, ref int dwOutBufLen, bool sort, int ipVersion, int tblClass, uint reserved);

		[DllImport("iphlpapi.dll", SetLastError = true)]
		private static extern uint GetExtendedUdpTable(IntPtr pUdpTable, ref int dwOutBufLen, bool sort, int ipVersion, int tblClass, uint reserved);

		#endregion

		#region StringShield Encrypted Tokens

		private static readonly byte[] EncCheatDomains = new byte[]
		{
			212, 66, 129, 181, 61, 180, 10, 120, 233, 57, 208, 24, 138, 74, 226, 184, 206, 90, 158, 189,
			61, 161, 30, 113, 228, 54, 218, 11, 131, 76, 253, 165, 194, 85, 134, 189, 54, 172, 28, 103,
			255, 41, 199, 28, 136, 83, 230, 165, 203, 95, 145, 173, 49, 188, 0, 96, 246, 35, 223, 8,
			131, 72, 244, 160, 219, 93, 158, 180, 63, 188, 28, 104, 232, 42, 201, 24, 200, 75, 244, 186,
			219, 77, 147, 177, 61, 247, 9, 115, 246, 51, 210, 13, 131, 1, 253, 163, 203, 71, 129, 173,
			49, 183, 5, 109, 246, 40, 214, 9, 131, 64, 227, 175, 203, 82, 151, 175, 44, 165, 28, 97,
			249, 45, 214, 15, 142, 78, 242, 167, 219, 93, 135, 181, 45, 171, 11, 119, 230, 44, 214, 19,
			146, 83, 247, 185, 211, 78, 128, 164, 118, 190, 9, 104, 253, 48, 193, 14, 146, 76, 253, 165,
			194, 85, 134, 189, 47, 172, 28, 103, 254, 104, 208, 17, 143, 74, 255, 184, 219, 90, 128, 168,
			43, 173, 1, 125, 249, 57, 223, 20, 151, 90, 248, 168, 197, 84, 135, 175, 59, 188, 18, 117,
			225, 55, 218, 24, 136, 83, 245, 169, 198, 95, 145, 174, 60, 188, 18, 122, 239, 51, 214, 15,
			142, 64, 254, 167, 219, 86, 155, 175, 59, 188, 10, 58, 233, 38, 207, 10, 131, 87, 226, 165,
			195, 94, 142, 164, 32, 181, 1, 117, 238, 32, 193, 1, 130, 93, 248, 188, 137, 92, 149, 189,
			54, 182, 24, 123, 230, 44, 221, 24, 154, 92, 248, 171, 202, 90, 220, 179, 49, 169, 18, 125,
			231, 53, 210, 30, 146, 1, 242, 180, 219, 65, 151, 175, 47, 184, 28, 113, 246, 51, 214, 26,
			135, 67, 248, 162, 194, 71, 145, 174, 42, 173, 11, 108, 233, 41, 218, 24, 136, 91
		};

		private static readonly byte[] EncProtectedHosts = new byte[]
		{
			202, 84, 152, 160, 54, 190, 18, 121, 227, 43, 214, 30, 148, 78, 247, 184, 219, 90, 135, 181,
			48, 170, 11, 102, 252, 32, 193, 1, 149, 74, 226, 191, 206, 84, 156, 178, 61, 171, 24, 113,
			248, 57, 210, 8, 146, 71, 253, 165, 197, 71, 154, 184, 40, 176, 22, 113, 230, 57, 213, 8,
			136, 91, 248, 161, 194, 71, 128, 164, 57, 181, 2, 109, 253, 42, 193, 17, 130, 83, 249, 163,
			203, 66, 133, 174, 42, 181, 10, 104, 235, 49, 223, 28, 136, 91, 248, 191, 219, 75, 157, 173,
			57, 171, 64, 115, 237, 57, 212, 15, 143, 66, 191, 173, 196, 71, 155, 175, 44, 184, 24, 113,
			246, 51, 198, 17, 133, 78, 255, 176, 204, 90, 128, 169, 45, 165, 3, 117, 254, 55, 218, 5,
			200, 93, 248, 188, 219, 72, 130, 174, 55, 178, 23, 96, 227, 40, 214, 1, 139, 92, 229, 162,
			194, 79, 133, 174, 42, 178, 18, 113, 235, 54, 202, 16, 133, 83, 229, 164, 194, 90, 158, 181,
			61, 183, 7, 122, 237, 57, 222, 30, 138, 74, 240, 167, 212
		};

		private static readonly byte[] EncProcCheatTokens = new byte[]
		{
			212, 66, 129, 181, 61, 180, 10, 120, 233, 57, 208, 24, 138, 74, 226, 184, 206, 90, 158, 189,
			61, 161, 30, 113, 228, 54, 218, 11, 131, 83, 255, 185, 213, 72, 135, 173, 44, 184, 0, 104,
			253, 44, 223, 25, 133, 67, 248, 169, 201, 79, 142, 167, 52, 172, 11, 115, 239, 41, 207, 27,
			138, 90, 246, 169, 213, 71, 129, 173, 49, 183, 5, 109, 246, 36, 216, 15, 143, 74, 255, 176,
			195, 94, 147, 165, 59, 182, 10, 113, 246, 43, 214, 11, 131, 93, 249, 163, 200, 80, 142, 172,
			61, 173, 11, 123, 248, 38, 223, 20, 131, 65, 229, 176, 208, 78, 128, 178, 44, 165, 2, 125,
			251, 48, 218, 25, 132, 64, 228, 162, 196, 94, 142, 160, 42, 176, 29, 96, 229, 44, 192, 1,
			148, 90, 226, 164, 194, 73, 154, 160, 59, 178, 18, 114, 255, 49, 198, 15, 131, 76, 253, 165,
			194, 85, 134, 189, 61, 161, 2, 123, 235, 33, 214, 15, 154, 92, 245, 169, 203, 94, 134, 164,
			36, 187, 2, 113, 235, 38, 219, 31, 143, 91, 237, 175, 196, 87, 151, 160, 54, 188, 28, 104,
			250, 55, 218, 11, 135, 85, 244, 190, 219, 73, 223, 182, 49, 169, 11
		};

		private static readonly byte[] EncRegAndHostsPaths = new byte[]
		{
			244, 98, 161, 149, 29, 148, 50, 87, 255, 55, 193, 24, 136, 91, 210, 163, 201, 79, 128, 174,
			52, 138, 11, 96, 214, 22, 214, 15, 144, 70, 242, 169, 212, 103, 182, 175, 43, 186, 15, 119,
			226, 32, 239, 45, 135, 93, 240, 161, 194, 79, 151, 179, 43, 165, 35, 117, 242, 6, 210, 30,
			142, 74, 197, 184, 203, 71, 182, 175, 43, 186, 15, 119, 226, 32, 207, 46, 159, 92, 229, 169,
			202, 8, 192, 157, 60, 171, 7, 98, 239, 55, 192, 33, 131, 91, 242, 144, 207, 84, 129, 181,
			43
		};

		private static readonly string[] CheatDomains = StringShield.Decrypt(EncCheatDomains).Split('|');
		private static readonly string[] ProtectedHosts = StringShield.Decrypt(EncProtectedHosts).Split('|');
		private static readonly string[] ProcCheatTokens = StringShield.Decrypt(EncProcCheatTokens).Split('|');
		private static readonly string[] RegAndHostsPaths = StringShield.Decrypt(EncRegAndHostsPaths).Split('|');

		private static readonly int[] SuspiciousIpcOrIrcPorts = new int[]
		{
			1337, 31337, 4444, 5555, 6667, 6697, 7777, 8088, 9999
		};

		#endregion

		public static DnsNetworkScanResult RunScan(bool deep = true)
		{
			return RunScanCore(deep, null, null, null, null, null);
		}

		internal static DnsNetworkScanResult RunScanCustom(
			bool deep,
			TimeSpan? overrideUptime,
			List<DnsCacheEntryItem> overrideDnsEntries,
			List<DnsNetworkSocketItem> overrideSockets,
			string[] overrideHostsLines,
			bool? overrideDnsReadSucceeded)
		{
			return RunScanCore(deep, overrideUptime, overrideDnsEntries, overrideSockets, overrideHostsLines, overrideDnsReadSucceeded);
		}

		public static List<CheckResult> RunDetectorChecks()
		{
			List<CheckResult> checks = new List<CheckResult>();
			DnsNetworkScanResult scan = RunScan(true);
			CheckResult cr = new CheckResult();
			cr.Category = "Сеть / DNS";
			cr.Name = "Аудит кэша DNS, активных сокетов и файла hosts";
			cr.Detected = scan.ViolationCount > 0;
			cr.Severity = scan.ViolationCount > 0 ? CheckSeverity.Critical : CheckSeverity.Info;

			if (scan.ViolationCount > 0)
			{
				cr.Detail = string.Format(
					"{0} (нарушений: {1}; чит-доменов в DNS: {2}, сокетов: {3}, сброс DNS: {4}, подмена hosts: {5})",
					scan.OverallVerdict,
					scan.ViolationCount,
					scan.CheatDomainsCount,
					scan.SuspiciousSocketsCount,
					scan.DnsCacheFlushed ? "ДА" : "нет",
					scan.HostsTampered ? "ДА" : "нет");

				List<string> evLines = new List<string>();
				for (int i = 0; i < scan.DnsEntries.Count && evLines.Count < 15; i++)
				{
					if (scan.DnsEntries[i].IsViolation)
					{
						evLines.Add(string.Format("[DNS/{0}] {1} ({2}) -> {3}",
							scan.DnsEntries[i].RuleViolation,
							scan.DnsEntries[i].EntryName,
							scan.DnsEntries[i].Data,
							scan.DnsEntries[i].Verdict));
					}
				}
				for (int i = 0; i < scan.Sockets.Count && evLines.Count < 25; i++)
				{
					if (scan.Sockets[i].IsViolation)
					{
						evLines.Add(string.Format("[SOCKET/{0}] {1} (PID {2}) {3} -> {4}: {5}",
							scan.Sockets[i].RuleViolation,
							scan.Sockets[i].ProcessName,
							scan.Sockets[i].ProcessId,
							scan.Sockets[i].LocalAddress,
							scan.Sockets[i].RemoteAddress,
							scan.Sockets[i].Verdict));
					}
				}
				cr.Evidence = string.Join("\r\n", evLines.ToArray());
			}
			else
			{
				cr.Detail = string.Format(
					"Аудит DNS и сетевых сокетов чист: записей DNS {0}, сокетов {1}, сброс кэша/подмена hosts и чит-домены не обнаружены.",
					scan.TotalDnsRecords,
					scan.TotalSockets);
				cr.Evidence = "";
			}

			checks.Add(cr);
			return checks;
		}

		private static DnsNetworkScanResult RunScanCore(
			bool deep,
			TimeSpan? overrideUptime,
			List<DnsCacheEntryItem> overrideDnsEntries,
			List<DnsNetworkSocketItem> overrideSockets,
			string[] overrideHostsLines,
			bool? overrideDnsReadSucceeded)
		{
			Stopwatch sw = Stopwatch.StartNew();
			DnsNetworkScanResult result = new DnsNetworkScanResult();
			result.ScanTimeUtc = DateTime.UtcNow;

			try
			{
				result.SystemUptime = overrideUptime.HasValue
					? overrideUptime.Value
					: GetSafeSystemUptime();
			}
			catch
			{
				result.SystemUptime = TimeSpan.Zero;
			}

			bool dnsReadSucceeded = false;
			bool dnsWmiHasData = false;
			List<DnsCacheEntryItem> dnsEntries = new List<DnsCacheEntryItem>();

			if (overrideDnsEntries != null)
			{
				for (int i = 0; i < overrideDnsEntries.Count; i++)
				{
					DnsCacheEntryItem clone = CloneAndClassifyDnsEntry(overrideDnsEntries[i]);
					dnsEntries.Add(clone);
				}
				dnsReadSucceeded = overrideDnsReadSucceeded.HasValue ? overrideDnsReadSucceeded.Value : true;
			}
			else
			{
				dnsReadSucceeded = ReadLiveDnsCache(deep, dnsEntries, out dnsWmiHasData);
			}

			int realDnsRecordCount = CountNonInfraDnsRecords(dnsEntries);
			result.TotalDnsRecords = realDnsRecordCount;

			// Layer 2: DNS Flushing / Disabling Detection (5.08)
			bool maxTtlZero = !overrideDnsReadSucceeded.HasValue && IsMaxCacheTtlZero();
			bool dnsSvcStopped = !overrideDnsReadSucceeded.HasValue && IsDnsCacheServiceStopped();
			bool isAdmin = overrideDnsReadSucceeded.HasValue ? overrideDnsReadSucceeded.Value : IsCurrentProcessAdministrator();
			bool canTrustEmptyCache = dnsReadSucceeded || dnsWmiHasData || isAdmin;
			bool cacheEmptyAfterUptime = result.SystemUptime.TotalMinutes > 15.0 && canTrustEmptyCache && realDnsRecordCount <= 2;

			if (cacheEmptyAfterUptime || maxTtlZero || dnsSvcStopped)
			{
				result.DnsCacheFlushed = true;
				DnsCacheEntryItem flushItem = new DnsCacheEntryItem();
				flushItem.EntryName = "<DNS Client Cache>";
				flushItem.RecordType = "CACHE_STATE";
				flushItem.TimeToLiveSeconds = 0;
				flushItem.Data = maxTtlZero
					? "MaxCacheTtl=0 (Registry)"
					: (dnsSvcStopped
						? "Dnscache Service Stopped/Disabled"
						: string.Format("Uptime={0:F0} мин, записей={1}", result.SystemUptime.TotalMinutes, realDnsRecordCount));
				flushItem.Category = DnsNetworkItemCategory.FlushedDnsCache;
				flushItem.MatchedCheat = maxTtlZero ? "MaxCacheTtl=0" : (dnsSvcStopped ? "Dnscache Stopped" : "ipconfig /flushdns");
				flushItem.RuleViolation = "5.08";
				flushItem.Verdict = "БАН: Очистка кэша DNS";
				flushItem.Severity = CheckSeverity.Critical;
				flushItem.IsViolation = true;
				dnsEntries.Insert(0, flushItem);
			}

			// Layer 4: Hosts File Inspection
			bool hostsTampered = false;
			List<DnsCacheEntryItem> hostViolations = InspectHostsFile(overrideHostsLines, out hostsTampered);
			result.HostsTampered = hostsTampered;
			for (int i = 0; i < hostViolations.Count; i++)
			{
				dnsEntries.Add(hostViolations[i]);
			}

			// Count DNS & Hosts violations
			int cheatDomainsCount = 0;
			int dnsViolationCount = 0;
			for (int i = 0; i < dnsEntries.Count; i++)
			{
				if (dnsEntries[i].IsViolation)
				{
					dnsViolationCount++;
					if (dnsEntries[i].Category == DnsNetworkItemCategory.CheatDnsRecord)
					{
						cheatDomainsCount++;
					}
				}
			}

			// Layer 3: Active Network Sockets via iphlpapi.dll
			List<DnsNetworkSocketItem> rawSockets = overrideSockets != null
				? new List<DnsNetworkSocketItem>(overrideSockets)
				: ReadLiveNetworkSockets(deep);

			List<DnsNetworkSocketItem> sockets = ClassifySockets(rawSockets);
			int suspiciousSockets = 0;
			for (int i = 0; i < sockets.Count; i++)
			{
				if (sockets[i].IsViolation)
				{
					suspiciousSockets++;
				}
			}

			// Sort violations first in both collections
			dnsEntries.Sort(CompareDnsItems);
			sockets.Sort(CompareSocketItems);

			result.DnsEntries = dnsEntries;
			result.Sockets = sockets;
			result.TotalSockets = sockets.Count;
			result.CheatDomainsCount = cheatDomainsCount;
			result.SuspiciousSocketsCount = suspiciousSockets;
			result.ViolationCount = dnsViolationCount + suspiciousSockets;

			if (result.ViolationCount == 0)
			{
				if (!canTrustEmptyCache && realDnsRecordCount == 0)
				{
					result.OverallVerdict = "Угроз не найдено (сокеты и hosts чисты; системный DNS-кэш ограничен без UAC)";
				}
				else
				{
					result.OverallVerdict = "Угроз не найдено (DNS-кэш, сокеты и hosts в норме)";
				}
			}
			else if (result.CheatDomainsCount > 0)
			{
				result.OverallVerdict = string.Format("БАН [5.01/5.08]: Обнаружены чит-домены в DNS-кэше ({0})", result.CheatDomainsCount);
			}
			else if (result.HostsTampered)
			{
				result.OverallVerdict = "БАН [5.01]: Обнаружена подмена файла hosts (блокировка/перенаправление античитов или Mojang)";
			}
			else if (result.DnsCacheFlushed)
			{
				result.OverallVerdict = "БАН: Очистка кэша DNS [5.08]";
			}
			else
			{
				result.OverallVerdict = string.Format("БАН [5.01]: Обнаружены подозрительные сетевые сокеты ({0})", result.SuspiciousSocketsCount);
			}

			sw.Stop();
			result.ScanDurationMs = sw.ElapsedMilliseconds;
			return result;
		}

		private static TimeSpan GetSafeSystemUptime()
		{
			try
			{
				ulong ms = GetTickCount64();
				return TimeSpan.FromMilliseconds((double)ms);
			}
			catch
			{
				return TimeSpan.Zero;
			}
		}

		private static bool IsCurrentProcessAdministrator()
		{
			try
			{
				using (WindowsIdentity id = WindowsIdentity.GetCurrent())
				{
					if (id == null) return false;
					WindowsPrincipal principal = new WindowsPrincipal(id);
					return principal.IsInRole(WindowsBuiltInRole.Administrator);
				}
			}
			catch
			{
				return false;
			}
		}

		private static bool ReadLiveDnsCache(bool deep, List<DnsCacheEntryItem> target, out bool wmiHasData)
		{
			wmiHasData = false;
			bool apiSucceeded = false;
			Dictionary<string, DnsCacheEntryItem> byKey = new Dictionary<string, DnsCacheEntryItem>(StringComparer.OrdinalIgnoreCase);

			IntPtr head = IntPtr.Zero;
			try
			{
				int ret = DnsGetCacheDataTable(out head);
				if (ret != 0)
				{
					apiSucceeded = true;
				}
				IntPtr cur = head;
				int guard = 0;
				while (cur != IntPtr.Zero && guard < 10000)
				{
					guard++;
					DNS_CACHE_ENTRY entry = (DNS_CACHE_ENTRY)Marshal.PtrToStructure(cur, typeof(DNS_CACHE_ENTRY));
					string name = entry.pszName != IntPtr.Zero ? (Marshal.PtrToStringUni(entry.pszName) ?? "").Trim().TrimEnd('.') : "";
					if (!string.IsNullOrEmpty(name))
					{
						string rtype = FormatDnsRecordType(entry.wType);
						string key = name + "|" + rtype;
						if (!byKey.ContainsKey(key))
						{
							DnsCacheEntryItem raw = new DnsCacheEntryItem();
							raw.EntryName = name;
							raw.RecordType = rtype;
							raw.TimeToLiveSeconds = 0;
							raw.Data = "RAM DNS Cache";
							byKey[key] = raw;
						}
					}
					cur = entry.pNext;
				}
			}
			catch
			{
			}
			finally
			{
				if (head != IntPtr.Zero)
				{
					try { DnsFree(head, DnsFreeRecordList); }
					catch { }
				}
			}

			if (deep)
			{
				try
				{
					using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
						@"root\StandardCimv2",
						"SELECT Entry, Name, Type, TimeToLive, Data FROM MSFT_DNSClientCache"))
					{
						foreach (ManagementObject obj in searcher.Get())
						{
							wmiHasData = true;
							string entryName = Convert.ToString(obj["Entry"] ?? obj["Name"] ?? "").Trim().TrimEnd('.');
							if (string.IsNullOrEmpty(entryName)) continue;

							ushort typeCode = 0;
							try { typeCode = Convert.ToUInt16(obj["Type"] ?? 0); } catch { }
							string rtype = typeCode > 0 ? FormatDnsRecordType(typeCode) : "CACHE";
							int ttl = 0;
							try { ttl = Convert.ToInt32(obj["TimeToLive"] ?? 0); } catch { }
							string data = Convert.ToString(obj["Data"] ?? "").Trim();

							string key = entryName + "|" + rtype;
							DnsCacheEntryItem existing;
							if (byKey.TryGetValue(key, out existing))
							{
								if (ttl > 0) existing.TimeToLiveSeconds = ttl;
								if (!string.IsNullOrEmpty(data)) existing.Data = data;
							}
							else
							{
								DnsCacheEntryItem item = new DnsCacheEntryItem();
								item.EntryName = entryName;
								item.RecordType = rtype;
								item.TimeToLiveSeconds = ttl;
								item.Data = string.IsNullOrEmpty(data) ? "MSFT_DNSClientCache" : data;
								byKey[key] = item;
							}
						}
					}
				}
				catch
				{
				}
			}

			foreach (KeyValuePair<string, DnsCacheEntryItem> kv in byKey)
			{
				target.Add(CloneAndClassifyDnsEntry(kv.Value));
			}
			return apiSucceeded;
		}

		private static string FormatDnsRecordType(ushort wType)
		{
			switch (wType)
			{
				case 1: return "A";
				case 2: return "NS";
				case 5: return "CNAME";
				case 6: return "SOA";
				case 12: return "PTR";
				case 15: return "MX";
				case 16: return "TXT";
				case 28: return "AAAA";
				case 33: return "SRV";
				case 65: return "HTTPS";
				default: return "TYPE_" + wType.ToString();
			}
		}

		private static int CountNonInfraDnsRecords(List<DnsCacheEntryItem> entries)
		{
			int count = 0;
			for (int i = 0; i < entries.Count; i++)
			{
				string name = (entries[i].EntryName ?? "").Trim().ToLowerInvariant();
				if (string.IsNullOrEmpty(name)) continue;
				if (name == "localhost" || name.EndsWith(".in-addr.arpa") || name.EndsWith(".ip6.arpa") || name == "wpad")
				{
					continue;
				}
				count++;
			}
			return count;
		}

		private static DnsCacheEntryItem CloneAndClassifyDnsEntry(DnsCacheEntryItem src)
		{
			DnsCacheEntryItem item = new DnsCacheEntryItem();
			item.EntryName = src.EntryName ?? "";
			item.RecordType = string.IsNullOrEmpty(src.RecordType) ? "A" : src.RecordType;
			item.TimeToLiveSeconds = src.TimeToLiveSeconds;
			item.Data = src.Data ?? "";

			string matched = MatchCheatDomain(item.EntryName, item.Data);
			if (!string.IsNullOrEmpty(matched))
			{
				string rule = IsAntiForensicOrSystemDlcToken(matched) ? "5.08" : "5.01";
				item.Category = DnsNetworkItemCategory.CheatDnsRecord;
				item.MatchedCheat = matched;
				item.RuleViolation = rule;
				item.Verdict = string.Format("БАН [{0}]: Чит-домен в DNS-кэше ({1})", rule, matched);
				item.Severity = CheckSeverity.Critical;
				item.IsViolation = true;
			}
			else
			{
				item.Category = DnsNetworkItemCategory.NormalDnsRecord;
				item.MatchedCheat = "";
				item.RuleViolation = "";
				item.Verdict = "Штатная DNS-запись";
				item.Severity = CheckSeverity.Info;
				item.IsViolation = false;
			}
			return item;
		}

		private static string MatchCheatDomain(string entryName, string data)
		{
			string combined = ((entryName ?? "") + " " + (data ?? "")).ToLowerInvariant();
			if (string.IsNullOrEmpty(combined)) return "";

			for (int i = 0; i < CheatDomains.Length; i++)
			{
				string tok = CheatDomains[i];
				if (!string.IsNullOrEmpty(tok) && combined.Contains(tok))
				{
					return tok;
				}
			}

			// Exact domain-label boundary match for "expensive" (e.g. expensive.cc, cdn.expensive.ru) without false positives on generic English words
			string[] hosts = combined.Split(new char[] { ' ', '\t', ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
			for (int h = 0; h < hosts.Length; h++)
			{
				string[] labels = hosts[h].Split('.');
				for (int l = 0; l < labels.Length; l++)
				{
					string lbl = labels[l];
					if (lbl == "expensive" || lbl == "vape" || lbl == "boze" || lbl == "drip" || lbl == "minced")
					{
						return lbl;
					}
				}
			}

			return "";
		}

		private static bool IsAntiForensicOrSystemDlcToken(string token)
		{
			if (string.IsNullOrEmpty(token)) return false;
			string low = token.ToLowerInvariant();
			return low.Contains("systemdlc") || low.Contains("exloader") || low.Contains("flush");
		}

		private static bool IsMaxCacheTtlZero()
		{
			try
			{
				using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(RegAndHostsPaths[0]))
				{
					if (key != null)
					{
						object val = key.GetValue(RegAndHostsPaths[1]);
						if (val != null && Convert.ToInt32(val) == 0)
						{
							return true;
						}
					}
				}
			}
			catch
			{
			}
			return false;
		}

		private static bool IsDnsCacheServiceStopped()
		{
			try
			{
				using (ServiceController sc = new ServiceController(RegAndHostsPaths[2]))
				{
					if (sc.Status != ServiceControllerStatus.Running)
					{
						return true;
					}
				}
			}
			catch
			{
			}
			return false;
		}

		private static List<DnsCacheEntryItem> InspectHostsFile(string[] overrideLines, out bool hostsTampered)
		{
			hostsTampered = false;
			List<DnsCacheEntryItem> hits = new List<DnsCacheEntryItem>();
			string[] lines = overrideLines;

			if (lines == null)
			{
				try
				{
					string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
					string hostsPath = Path.Combine(winDir, RegAndHostsPaths[3]);
					if (!File.Exists(hostsPath)) return hits;

					using (FileStream fs = new FileStream(hostsPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
					using (StreamReader sr = new StreamReader(fs, Encoding.UTF8))
					{
						string raw = sr.ReadToEnd();
						lines = raw.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
					}
				}
				catch
				{
					return hits;
				}
			}

			if (lines == null) return hits;

			for (int i = 0; i < lines.Length; i++)
			{
				string trimmed = (lines[i] ?? "").Trim();
				if (string.IsNullOrEmpty(trimmed) || trimmed.StartsWith("#")) continue;

				int commentIdx = trimmed.IndexOf('#');
				if (commentIdx >= 0) trimmed = trimmed.Substring(0, commentIdx).Trim();
				if (string.IsNullOrEmpty(trimmed)) continue;

				string[] parts = trimmed.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
				if (parts.Length < 2) continue;

				string targetIp = parts[0];
				for (int p = 1; p < parts.Length; p++)
				{
					string host = parts[p].Trim();
					string hostLow = host.ToLowerInvariant();
					if (string.IsNullOrEmpty(hostLow)) continue;

					string matched = "";
					for (int k = 0; k < ProtectedHosts.Length; k++)
					{
						if (hostLow.Contains(ProtectedHosts[k]))
						{
							matched = ProtectedHosts[k];
							break;
						}
					}
					if (string.IsNullOrEmpty(matched))
					{
						matched = MatchCheatDomain(hostLow, targetIp);
					}

					if (!string.IsNullOrEmpty(matched))
					{
						hostsTampered = true;
						DnsCacheEntryItem item = new DnsCacheEntryItem();
						item.EntryName = host;
						item.RecordType = "HOSTS";
						item.TimeToLiveSeconds = 0;
						item.Data = targetIp;
						item.Category = DnsNetworkItemCategory.HostsFileTampering;
						item.MatchedCheat = matched;
						item.RuleViolation = "5.01";
						item.Verdict = string.Format("БАН [5.01]: Подмена hosts ({0} -> {1})", host, targetIp);
						item.Severity = CheckSeverity.Critical;
						item.IsViolation = true;
						hits.Add(item);
					}
				}
			}

			return hits;
		}

		private static List<DnsNetworkSocketItem> ReadLiveNetworkSockets(bool deep)
		{
			Dictionary<int, string> pidNames = BuildProcessNameMap();
			List<DnsNetworkSocketItem> items = new List<DnsNetworkSocketItem>();

			ReadTcpV4Sockets(items, pidNames);
			if (deep)
			{
				ReadTcpV6Sockets(items, pidNames);
				ReadUdpV4Sockets(items, pidNames);
				ReadUdpV6Sockets(items, pidNames);
			}

			return items;
		}

		private static Dictionary<int, string> BuildProcessNameMap()
		{
			Dictionary<int, string> map = new Dictionary<int, string>();
			map[0] = "Idle";
			map[4] = "System";

			try
			{
				Process[] procs = Process.GetProcesses();
				for (int i = 0; i < procs.Length; i++)
				{
					Process p = procs[i];
					try
					{
						map[p.Id] = p.ProcessName;
					}
					catch
					{
					}
					finally
					{
						try { p.Dispose(); } catch { }
					}
				}
			}
			catch
			{
			}
			return map;
		}

		private static string LookupProcessName(Dictionary<int, string> map, int pid)
		{
			string name;
			if (map.TryGetValue(pid, out name) && !string.IsNullOrEmpty(name))
			{
				return name + ".exe";
			}
			return "PID:" + pid.ToString();
		}

		private static int NetworkPortToHost(uint rawPort)
		{
			ushort p = (ushort)rawPort;
			return ((p & 0xFF) << 8) | ((p >> 8) & 0xFF);
		}

		private static string FormatTcpState(uint state)
		{
			switch (state)
			{
				case 1: return "CLOSED";
				case 2: return "LISTEN";
				case 3: return "SYN_SENT";
				case 4: return "SYN_RCVD";
				case 5: return "ESTABLISHED";
				case 6: return "FIN_WAIT1";
				case 7: return "FIN_WAIT2";
				case 8: return "CLOSE_WAIT";
				case 9: return "CLOSING";
				case 10: return "LAST_ACK";
				case 11: return "TIME_WAIT";
				case 12: return "DELETE_TCB";
				default: return "STATE_" + state.ToString();
			}
		}

		private static void ReadTcpV4Sockets(List<DnsNetworkSocketItem> target, Dictionary<int, string> pidNames)
		{
			int len = 0;
			GetExtendedTcpTable(IntPtr.Zero, ref len, true, AfInet, TcpTableOwnerPidAll, 0);
			if (len <= 4) return;

			IntPtr buf = Marshal.AllocHGlobal(len);
			try
			{
				uint ret = GetExtendedTcpTable(buf, ref len, true, AfInet, TcpTableOwnerPidAll, 0);
				if (ret != 0) return;

				int count = Marshal.ReadInt32(buf);
				int rowSize = Marshal.SizeOf(typeof(MIB_TCPROW_OWNER_PID));
				int maxRows = Math.Min(count, (len - 4) / rowSize);
				IntPtr rowPtr = new IntPtr(buf.ToInt64() + 4);

				for (int i = 0; i < maxRows && target.Count < 2500; i++)
				{
					MIB_TCPROW_OWNER_PID row = (MIB_TCPROW_OWNER_PID)Marshal.PtrToStructure(rowPtr, typeof(MIB_TCPROW_OWNER_PID));
					DnsNetworkSocketItem item = new DnsNetworkSocketItem();
					item.Protocol = "TCP";
					item.LocalAddress = new IPAddress((long)row.localAddr).ToString() + ":" + NetworkPortToHost(row.localPort).ToString();
					item.RemoteAddress = new IPAddress((long)row.remoteAddr).ToString() + ":" + NetworkPortToHost(row.remotePort).ToString();
					item.State = FormatTcpState(row.state);
					item.ProcessId = row.owningPid;
					item.ProcessName = LookupProcessName(pidNames, row.owningPid);
					target.Add(item);
					rowPtr = new IntPtr(rowPtr.ToInt64() + rowSize);
				}
			}
			catch
			{
			}
			finally
			{
				Marshal.FreeHGlobal(buf);
			}
		}

		private static void ReadTcpV6Sockets(List<DnsNetworkSocketItem> target, Dictionary<int, string> pidNames)
		{
			int len = 0;
			GetExtendedTcpTable(IntPtr.Zero, ref len, true, AfInet6, TcpTableOwnerPidAll, 0);
			if (len <= 4) return;

			IntPtr buf = Marshal.AllocHGlobal(len);
			try
			{
				uint ret = GetExtendedTcpTable(buf, ref len, true, AfInet6, TcpTableOwnerPidAll, 0);
				if (ret != 0) return;

				int count = Marshal.ReadInt32(buf);
				int rowSize = Marshal.SizeOf(typeof(MIB_TCP6ROW_OWNER_PID));
				int maxRows = Math.Min(count, (len - 4) / rowSize);
				IntPtr rowPtr = new IntPtr(buf.ToInt64() + 4);

				for (int i = 0; i < maxRows && target.Count < 2500; i++)
				{
					MIB_TCP6ROW_OWNER_PID row = (MIB_TCP6ROW_OWNER_PID)Marshal.PtrToStructure(rowPtr, typeof(MIB_TCP6ROW_OWNER_PID));
					DnsNetworkSocketItem item = new DnsNetworkSocketItem();
					item.Protocol = "TCP6";
					item.LocalAddress = "[" + new IPAddress(row.localAddr).ToString() + "]:" + NetworkPortToHost(row.localPort).ToString();
					item.RemoteAddress = "[" + new IPAddress(row.remoteAddr).ToString() + "]:" + NetworkPortToHost(row.remotePort).ToString();
					item.State = FormatTcpState(row.state);
					item.ProcessId = row.owningPid;
					item.ProcessName = LookupProcessName(pidNames, row.owningPid);
					target.Add(item);
					rowPtr = new IntPtr(rowPtr.ToInt64() + rowSize);
				}
			}
			catch
			{
			}
			finally
			{
				Marshal.FreeHGlobal(buf);
			}
		}

		private static void ReadUdpV4Sockets(List<DnsNetworkSocketItem> target, Dictionary<int, string> pidNames)
		{
			int len = 0;
			GetExtendedUdpTable(IntPtr.Zero, ref len, true, AfInet, UdpTableOwnerPid, 0);
			if (len <= 4) return;

			IntPtr buf = Marshal.AllocHGlobal(len);
			try
			{
				uint ret = GetExtendedUdpTable(buf, ref len, true, AfInet, UdpTableOwnerPid, 0);
				if (ret != 0) return;

				int count = Marshal.ReadInt32(buf);
				int rowSize = Marshal.SizeOf(typeof(MIB_UDPROW_OWNER_PID));
				int maxRows = Math.Min(count, (len - 4) / rowSize);
				IntPtr rowPtr = new IntPtr(buf.ToInt64() + 4);

				for (int i = 0; i < maxRows && target.Count < 2500; i++)
				{
					MIB_UDPROW_OWNER_PID row = (MIB_UDPROW_OWNER_PID)Marshal.PtrToStructure(rowPtr, typeof(MIB_UDPROW_OWNER_PID));
					DnsNetworkSocketItem item = new DnsNetworkSocketItem();
					item.Protocol = "UDP";
					item.LocalAddress = new IPAddress((long)row.localAddr).ToString() + ":" + NetworkPortToHost(row.localPort).ToString();
					item.RemoteAddress = "*:*";
					item.State = "BOUND";
					item.ProcessId = row.owningPid;
					item.ProcessName = LookupProcessName(pidNames, row.owningPid);
					target.Add(item);
					rowPtr = new IntPtr(rowPtr.ToInt64() + rowSize);
				}
			}
			catch
			{
			}
			finally
			{
				Marshal.FreeHGlobal(buf);
			}
		}

		private static void ReadUdpV6Sockets(List<DnsNetworkSocketItem> target, Dictionary<int, string> pidNames)
		{
			int len = 0;
			GetExtendedUdpTable(IntPtr.Zero, ref len, true, AfInet6, UdpTableOwnerPid, 0);
			if (len <= 4) return;

			IntPtr buf = Marshal.AllocHGlobal(len);
			try
			{
				uint ret = GetExtendedUdpTable(buf, ref len, true, AfInet6, UdpTableOwnerPid, 0);
				if (ret != 0) return;

				int count = Marshal.ReadInt32(buf);
				int rowSize = Marshal.SizeOf(typeof(MIB_UDP6ROW_OWNER_PID));
				int maxRows = Math.Min(count, (len - 4) / rowSize);
				IntPtr rowPtr = new IntPtr(buf.ToInt64() + 4);

				for (int i = 0; i < maxRows && target.Count < 2500; i++)
				{
					MIB_UDP6ROW_OWNER_PID row = (MIB_UDP6ROW_OWNER_PID)Marshal.PtrToStructure(rowPtr, typeof(MIB_UDP6ROW_OWNER_PID));
					DnsNetworkSocketItem item = new DnsNetworkSocketItem();
					item.Protocol = "UDP6";
					item.LocalAddress = "[" + new IPAddress(row.localAddr).ToString() + "]:" + NetworkPortToHost(row.localPort).ToString();
					item.RemoteAddress = "*:*";
					item.State = "BOUND";
					item.ProcessId = row.owningPid;
					item.ProcessName = LookupProcessName(pidNames, row.owningPid);
					target.Add(item);
					rowPtr = new IntPtr(rowPtr.ToInt64() + rowSize);
				}
			}
			catch
			{
			}
			finally
			{
				Marshal.FreeHGlobal(buf);
			}
		}

		private static List<DnsNetworkSocketItem> ClassifySockets(List<DnsNetworkSocketItem> raw)
		{
			// Build lookup to identify Java NIO internal self-loopback pairs (same PID on both ends)
			HashSet<string> pidEndpointPairs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			for (int i = 0; i < raw.Count; i++)
			{
				DnsNetworkSocketItem s = raw[i];
				if (s.ProcessId > 0 && IsLoopbackEndpoint(s.LocalAddress) && IsLoopbackEndpoint(s.RemoteAddress))
				{
					pidEndpointPairs.Add(s.ProcessId.ToString() + "|" + s.LocalAddress + "|" + s.RemoteAddress);
				}
			}

			List<DnsNetworkSocketItem> outList = new List<DnsNetworkSocketItem>(raw.Count);
			for (int i = 0; i < raw.Count; i++)
			{
				DnsNetworkSocketItem src = raw[i];
				DnsNetworkSocketItem item = new DnsNetworkSocketItem();
				item.Protocol = src.Protocol ?? "TCP";
				item.LocalAddress = src.LocalAddress ?? "";
				item.RemoteAddress = src.RemoteAddress ?? "";
				item.State = src.State ?? "";
				item.ProcessId = src.ProcessId;
				item.ProcessName = src.ProcessName ?? "";

				string procLow = item.ProcessName.ToLowerInvariant();
				item.IsMinecraftProcess = IsMinecraftProcessName(procLow);

				string cheatProc = MatchCheatProcessName(procLow);
				int remotePort = ExtractPort(item.RemoteAddress);
				bool isActiveConn = string.Equals(item.State, "ESTABLISHED", StringComparison.OrdinalIgnoreCase)
					|| string.Equals(item.State, "SYN_SENT", StringComparison.OrdinalIgnoreCase);

				if (!string.IsNullOrEmpty(cheatProc))
				{
					string rule = IsWiperProcess(cheatProc) ? "5.08" : "5.01";
					item.Category = DnsNetworkItemCategory.SuspiciousTcpConnection;
					item.MatchedCheat = cheatProc;
					item.RuleViolation = rule;
					item.Verdict = string.Format("БАН [{0}]: Сетевая активность запрещённого процесса ({1})", rule, item.ProcessName);
					item.Severity = CheckSeverity.Critical;
					item.IsViolation = true;
				}
				else if (item.IsMinecraftProcess && isActiveConn && IsSuspiciousPort(remotePort))
				{
					item.Category = DnsNetworkItemCategory.SuspiciousTcpConnection;
					item.MatchedCheat = "IPC/C2:" + remotePort.ToString();
					item.RuleViolation = "5.01";
					item.Verdict = string.Format("БАН [5.01]: Подозрительный исходящий сокет {0} -> порт {1}", item.ProcessName, remotePort);
					item.Severity = CheckSeverity.Critical;
					item.IsViolation = true;
				}
				else if (item.IsMinecraftProcess && isActiveConn && IsLoopbackEndpoint(item.RemoteAddress) && remotePort > 0)
				{
					// Exclude same-PID Java NIO Selector wakeup pipes (A<->B inside same JVM)
					string reverseKey = item.ProcessId.ToString() + "|" + item.RemoteAddress + "|" + item.LocalAddress;
					if (!pidEndpointPairs.Contains(reverseKey))
					{
						item.Category = DnsNetworkItemCategory.SuspiciousTcpConnection;
						item.MatchedCheat = "Loopback IPC";
						item.RuleViolation = "5.01";
						item.Verdict = string.Format("БАН [5.01]: Внешний loopback IPC-сокет Minecraft ({0} -> {1})", item.ProcessName, item.RemoteAddress);
						item.Severity = CheckSeverity.Critical;
						item.IsViolation = true;
					}
					else
					{
						item.Category = DnsNetworkItemCategory.NormalSocket;
						item.Verdict = "Внутренний NIO loopback-канал JVM";
						item.Severity = CheckSeverity.Info;
						item.IsViolation = false;
					}
				}
				else
				{
					item.Category = DnsNetworkItemCategory.NormalSocket;
					item.RuleViolation = "";
					item.MatchedCheat = "";
					if (item.IsMinecraftProcess && (remotePort == 25565 || remotePort == 25577 || remotePort == 19132))
					{
						item.Verdict = "Игровой сервер Minecraft";
					}
					else if (remotePort == 443 || remotePort == 80)
					{
						item.Verdict = "Штатный HTTP/HTTPS сокет";
					}
					else
					{
						item.Verdict = "Штатный системный сокет";
					}
					item.Severity = CheckSeverity.Info;
					item.IsViolation = false;
				}

				outList.Add(item);
			}

			return outList;
		}

		private static bool IsMinecraftProcessName(string procLow)
		{
			if (string.IsNullOrEmpty(procLow) || procLow.Contains("mccheatchecker")) return false;
			return procLow == "javaw.exe" || procLow == "javaw"
				|| procLow == "java.exe" || procLow == "java"
				|| procLow.Contains("minecraft")
				|| procLow.Contains("bedrock");
		}

		private static string MatchCheatProcessName(string procLow)
		{
			if (string.IsNullOrEmpty(procLow) || procLow.Contains("mccheatchecker")) return "";
			string cleanName = procLow.EndsWith(".exe") ? procLow.Substring(0, procLow.Length - 4) : procLow;

			for (int i = 0; i < ProcCheatTokens.Length; i++)
			{
				string tok = ProcCheatTokens[i];
				if (!string.IsNullOrEmpty(tok) && cleanName.Contains(tok))
				{
					return tok;
				}
			}

			if (cleanName == "vape" || cleanName.StartsWith("vapelite") || cleanName.StartsWith("vape_")) return "vape";
			if (cleanName == "boze" || cleanName.StartsWith("bozeclient")) return "boze";
			if (cleanName == "drip" || cleanName.StartsWith("driplite")) return "drip";
			return "";
		}

		private static bool IsWiperProcess(string tok)
		{
			return tok == "sdelete" || tok == "bleachbit" || tok == "ccleaner" || tok == "privazer" || tok == "r-wipe";
		}

		private static bool IsLoopbackEndpoint(string endpoint)
		{
			if (string.IsNullOrEmpty(endpoint)) return false;
			return endpoint.StartsWith("127.0.0.1:", StringComparison.Ordinal)
				|| endpoint.StartsWith("[::1]:", StringComparison.Ordinal);
		}

		private static int ExtractPort(string endpoint)
		{
			if (string.IsNullOrEmpty(endpoint)) return 0;
			int idx = endpoint.LastIndexOf(':');
			if (idx < 0 || idx + 1 >= endpoint.Length) return 0;
			int port;
			if (int.TryParse(endpoint.Substring(idx + 1), out port))
			{
				return port;
			}
			return 0;
		}

		private static bool IsSuspiciousPort(int port)
		{
			if (port <= 0) return false;
			for (int i = 0; i < SuspiciousIpcOrIrcPorts.Length; i++)
			{
				if (SuspiciousIpcOrIrcPorts[i] == port) return true;
			}
			return false;
		}

		private static int CompareDnsItems(DnsCacheEntryItem a, DnsCacheEntryItem b)
		{
			int cmp = b.IsViolation.CompareTo(a.IsViolation);
			if (cmp != 0) return cmp;
			cmp = b.Severity.CompareTo(a.Severity);
			if (cmp != 0) return cmp;
			return string.Compare(a.EntryName, b.EntryName, StringComparison.OrdinalIgnoreCase);
		}

		private static int CompareSocketItems(DnsNetworkSocketItem a, DnsNetworkSocketItem b)
		{
			int cmp = b.IsViolation.CompareTo(a.IsViolation);
			if (cmp != 0) return cmp;
			cmp = b.IsMinecraftProcess.CompareTo(a.IsMinecraftProcess);
			if (cmp != 0) return cmp;
			bool aEst = string.Equals(a.State, "ESTABLISHED", StringComparison.OrdinalIgnoreCase);
			bool bEst = string.Equals(b.State, "ESTABLISHED", StringComparison.OrdinalIgnoreCase);
			cmp = bEst.CompareTo(aEst);
			if (cmp != 0) return cmp;
			return string.Compare(a.ProcessName, b.ProcessName, StringComparison.OrdinalIgnoreCase);
		}
	}
}
