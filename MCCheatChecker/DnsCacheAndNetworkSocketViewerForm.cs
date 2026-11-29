using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MCCheatChecker
{
	public class DnsCacheAndNetworkSocketViewerForm : Form
	{
		private string targetPlayer;
		private DnsNetworkScanResult lastResult;
		private List<DnsCacheEntryItem> allDns = new List<DnsCacheEntryItem>();
		private List<DnsNetworkSocketItem> allSockets = new List<DnsNetworkSocketItem>();
		private DnsNetworkItemCategory currentFilter = DnsNetworkItemCategory.All;
		private bool filterNormalGroup = false;
		private int scanGeneration = 0;
		private bool isScanning = false;

		private Label lblTitle;
		private Label lblSubtitle;
		private Label lblScanStatus;
		private DarkTextBox txtSearch;

		private KpiCard kpiDnsRecords;
		private KpiCard kpiTotalSockets;
		private KpiCard kpiCheatDomains;
		private KpiCard kpiDnsStatus;
		private KpiCard kpiVerdict;

		private DarkButton btnFilterAll;
		private DarkButton btnFilterCheatDns;
		private DarkButton btnFilterFlushedDns;
		private DarkButton btnFilterSuspiciousSockets;
		private DarkButton btnFilterHosts;
		private DarkButton btnFilterNormal;

		private DarkTabView tabMain;
		private DarkListView lvViolations;
		private DarkListView lvDnsCache;
		private DarkListView lvSockets;

		private DarkTabView tabDetails;
		private DarkTextBoxMultiline txtDetailProtocol;
		private DarkTextBoxMultiline txtBanGuide;

		private DarkButton btnRescan;
		private DarkButton btnExportHtml;
		private DarkButton btnCopyBan;
		private DarkButton btnClose;

		public DnsCacheAndNetworkSocketViewerForm() : this("")
		{
		}

		public DnsCacheAndNetworkSocketViewerForm(string playerName)
		{
			this.targetPlayer = string.IsNullOrEmpty(playerName) ? "DefaultPlayer" : playerName;
			InitializeComponentCustom();
			PopulateInitialPlaceholders();
			this.Load += delegate
			{
				StartAsyncScan();
			};
		}

		private void InitializeComponentCustom()
		{
			this.Text = "🌐 Форензика кэша DNS и исходящих сетевых сокетов (Tool 98 / Step 95) — MCCheatChecker";
			this.Size = new Size(1380, 860);
			this.MinimumSize = new Size(1160, 680);
			this.StartPosition = FormStartPosition.CenterScreen;
			this.BackColor = Ui.Backdrop;
			this.ForeColor = Ui.TextPrimary;
			this.Font = Ui.FontBody(9f);
			this.Icon = SystemIcons.Shield;
			Ui.ApplyDarkScrollbars(this);
			this.KeyPreview = true;
			this.KeyDown += delegate(object s, KeyEventArgs e)
			{
				if (e.KeyCode == Keys.Escape)
				{
					this.Close();
				}
				else if (e.KeyCode == Keys.F5)
				{
					StartAsyncScan();
				}
			};

			// Header
			Panel pnlHeader = new Panel();
			pnlHeader.Dock = DockStyle.Top;
			pnlHeader.Height = 72;
			pnlHeader.BackColor = Ui.Surface;
			pnlHeader.Padding = new Padding(16, 10, 16, 6);

			lblTitle = new Label();
			lblTitle.Text = "ГЛУБОКИЙ ИНСПЕКТОР КЭША DNS (DNSAPI), ФАЙЛА HOSTS И ИСХОДЯЩИХ СОКЕТОВ TCP/UDP (5.01 / 5.08)";
			lblTitle.Font = Ui.FontTitle(12f, true);
			lblTitle.ForeColor = Ui.AccentTeal;
			lblTitle.AutoSize = true;
			lblTitle.Location = new Point(16, 10);
			pnlHeader.Controls.Add(lblTitle);

			lblSubtitle = new Label();
			lblSubtitle.Text = string.Format("Игрок: {0} | Аудит DnsGetCacheDataTable, контроль очистки кэша DNS (flushdns), GetExtendedTcpTable с привязкой к PID и аудит hosts", targetPlayer);
			lblSubtitle.Font = Ui.FontBody(8.8f);
			lblSubtitle.ForeColor = Ui.TextSecondary;
			lblSubtitle.AutoSize = true;
			lblSubtitle.Location = new Point(17, 38);
			pnlHeader.Controls.Add(lblSubtitle);

			// KPI Panel (5 Cards)
			Panel pnlKpis = new Panel();
			pnlKpis.Dock = DockStyle.Top;
			pnlKpis.Height = 86;
			pnlKpis.BackColor = Ui.Backdrop;
			pnlKpis.Padding = new Padding(10, 8, 10, 8);

			kpiDnsRecords = new KpiCard("ЗАПИСЕЙ КЭША DNS", Ui.AccentTeal, "DnsGetCacheDataTable / Hosts");
			kpiDnsRecords.Size = new Size(258, 68);
			kpiDnsRecords.Location = new Point(12, 8);
			kpiDnsRecords.Click += delegate { if (tabMain != null) tabMain.SelectedIndex = 1; };

			kpiTotalSockets = new KpiCard("АКТИВНЫХ СОКЕТОВ", Ui.AccentBlue, "TCP / UDP / IPv6 (PID)");
			kpiTotalSockets.Size = new Size(258, 68);
			kpiTotalSockets.Location = new Point(280, 8);
			kpiTotalSockets.Click += delegate { if (tabMain != null) tabMain.SelectedIndex = 2; };

			kpiCheatDomains = new KpiCard("ЧИТ-ДОМЕНОВ DNS", Ui.AccentRed, "Совпадения доменов читов");
			kpiCheatDomains.Size = new Size(258, 68);
			kpiCheatDomains.Location = new Point(548, 8);
			kpiCheatDomains.Click += delegate { SetFilter(DnsNetworkItemCategory.CheatDnsRecord, false); };

			kpiDnsStatus = new KpiCard("СБРОС DNS (5.08)", Ui.AccentOrange, "0 = Норма / 1 = Очистка кэша");
			kpiDnsStatus.Size = new Size(258, 68);
			kpiDnsStatus.Location = new Point(816, 8);
			kpiDnsStatus.Click += delegate { SetFilter(DnsNetworkItemCategory.FlushedDnsCache, false); };

			kpiVerdict = new KpiCard("ВЕРДИКТ 5.01 / 5.08", Ui.AccentPurple, "DNS / Сокеты / Подмена Hosts");
			kpiVerdict.Size = new Size(262, 68);
			kpiVerdict.Location = new Point(1084, 8);
			kpiVerdict.Click += delegate { SetFilter(DnsNetworkItemCategory.All, false); };

			pnlKpis.Controls.Add(kpiDnsRecords);
			pnlKpis.Controls.Add(kpiTotalSockets);
			pnlKpis.Controls.Add(kpiCheatDomains);
			pnlKpis.Controls.Add(kpiDnsStatus);
			pnlKpis.Controls.Add(kpiVerdict);

			// Filter & Search Panel (6 Filter Buttons)
			Panel pnlFilters = new Panel();
			pnlFilters.Dock = DockStyle.Top;
			pnlFilters.Height = 82;
			pnlFilters.BackColor = Ui.Surface;
			pnlFilters.Padding = new Padding(12, 8, 12, 8);

			btnFilterAll = CreateFilterButton("Все (0)", 12, 8, 95, delegate { SetFilter(DnsNetworkItemCategory.All, false); });
			btnFilterAll.AccentStyle = true;
			btnFilterCheatDns = CreateFilterButton("🚨 Домены читов в DNS (0)", 113, 8, 225, delegate { SetFilter(DnsNetworkItemCategory.CheatDnsRecord, false); });
			btnFilterFlushedDns = CreateFilterButton("🧹 Очистка кэша DNS (5.08) (0)", 344, 8, 230, delegate { SetFilter(DnsNetworkItemCategory.FlushedDnsCache, false); });
			btnFilterSuspiciousSockets = CreateFilterButton("🔥 Подозрительные соединения (0)", 580, 8, 250, delegate { SetFilter(DnsNetworkItemCategory.SuspiciousTcpConnection, false); });
			btnFilterHosts = CreateFilterButton("⚠️ Подмена hosts (0)", 836, 8, 185, delegate { SetFilter(DnsNetworkItemCategory.HostsFileTampering, false); });
			btnFilterNormal = CreateFilterButton("📁 Обычные записи (0)", 1027, 8, 205, delegate { SetFilter(DnsNetworkItemCategory.NormalDnsRecord, true); });

			Label lblSearch = new Label();
			lblSearch.Text = "🔍 Поиск (домен, IP, PID, процесс):";
			lblSearch.AutoSize = true;
			lblSearch.ForeColor = Ui.TextSecondary;
			lblSearch.Location = new Point(12, 50);

			txtSearch = new DarkTextBox();
			txtSearch.Size = new Size(310, 24);
			txtSearch.Location = new Point(265, 47);
			txtSearch.TextChanged += delegate { ApplyFiltersAndRender(); };

			lblScanStatus = new Label();
			lblScanStatus.Text = "Ожидание опроса кэша DNS и таблицы сокетов TCP/UDP...";
			lblScanStatus.AutoSize = true;
			lblScanStatus.ForeColor = Ui.AccentTeal;
			lblScanStatus.Location = new Point(595, 50);

			pnlFilters.Controls.Add(btnFilterAll);
			pnlFilters.Controls.Add(btnFilterCheatDns);
			pnlFilters.Controls.Add(btnFilterFlushedDns);
			pnlFilters.Controls.Add(btnFilterSuspiciousSockets);
			pnlFilters.Controls.Add(btnFilterHosts);
			pnlFilters.Controls.Add(btnFilterNormal);
			pnlFilters.Controls.Add(lblSearch);
			pnlFilters.Controls.Add(txtSearch);
			pnlFilters.Controls.Add(lblScanStatus);

			// SplitContainer
			DarkSplitContainer splitMain = new DarkSplitContainer();
			splitMain.Dock = DockStyle.Fill;
			splitMain.Orientation = Orientation.Horizontal;
			splitMain.SplitterDistance = 360;
			splitMain.SplitterWidth = 6;
			splitMain.BackColor = Ui.Border;

			// Top Panel: 3 Grid Tabs
			tabMain = new DarkTabView();
			tabMain.Dock = DockStyle.Fill;

			lvViolations = CreateListView();
			lvViolations.Columns.Add("#", 40);
			lvViolations.Columns.Add("Категория", 195);
			lvViolations.Columns.Add("Источник", 125);
			lvViolations.Columns.Add("Домен / IP:Порт / Hosts", 280);
			lvViolations.Columns.Add("Процесс (PID)", 145);
			lvViolations.Columns.Add("Совпадение / Данные", 195);
			lvViolations.Columns.Add("Правило", 70);
			lvViolations.Columns.Add("Вердикт", 270);
			lvViolations.SelectedIndexChanged += delegate { UpdateSelectedDetailFromTag(lvViolations); };

			lvDnsCache = CreateListView();
			lvDnsCache.Columns.Add("#", 40);
			lvDnsCache.Columns.Add("Категория", 185);
			lvDnsCache.Columns.Add("Домен / Имя записи", 290);
			lvDnsCache.Columns.Add("Тип", 70);
			lvDnsCache.Columns.Add("TTL (с)", 80);
			lvDnsCache.Columns.Add("Данные / Источник", 240);
			lvDnsCache.Columns.Add("Чит-домен", 140);
			lvDnsCache.Columns.Add("Вердикт", 275);
			lvDnsCache.SelectedIndexChanged += delegate { UpdateSelectedDetailFromTag(lvDnsCache); };

			lvSockets = CreateListView();
			lvSockets.Columns.Add("#", 40);
			lvSockets.Columns.Add("Протокол", 75);
			lvSockets.Columns.Add("Локальный адрес", 190);
			lvSockets.Columns.Add("Удалённый адрес", 195);
			lvSockets.Columns.Add("Состояние", 110);
			lvSockets.Columns.Add("PID", 70);
			lvSockets.Columns.Add("Процесс", 170);
			lvSockets.Columns.Add("MC", 55);
			lvSockets.Columns.Add("Вердикт", 415);
			lvSockets.SelectedIndexChanged += delegate { UpdateSelectedDetailFromTag(lvSockets); };

			tabMain.AddPage("Нарушения и читы", lvViolations);
			tabMain.AddPage("Кэш DNS (DnsClientCache)", lvDnsCache);
			tabMain.AddPage("Активные сетевые сокеты (TCP/UDP)", lvSockets);
			splitMain.Panel1.Controls.Add(tabMain);

			// Bottom Detail Tabs
			tabDetails = new DarkTabView();
			tabDetails.Dock = DockStyle.Fill;

			txtDetailProtocol = new DarkTextBoxMultiline();
			txtDetailProtocol.Dock = DockStyle.Fill;
			txtDetailProtocol.ReadOnly = true;

			txtBanGuide = new DarkTextBoxMultiline();
			txtBanGuide.Dock = DockStyle.Fill;
			txtBanGuide.ReadOnly = true;

			tabDetails.AddPage("Детали записи DNS / сокета и Uptime", txtDetailProtocol);
			tabDetails.AddPage("Вердикт 5.01 / 5.08 (DNS / Сокеты / Hosts) и Команда бана", txtBanGuide);
			splitMain.Panel2.Controls.Add(tabDetails);

			// Bottom Bar
			Panel pnlBottom = new Panel();
			pnlBottom.Dock = DockStyle.Bottom;
			pnlBottom.Height = 52;
			pnlBottom.BackColor = Ui.Surface;
			pnlBottom.Padding = new Padding(12, 10, 12, 10);

			btnRescan = new DarkButton();
			btnRescan.Text = "🔄 Сканировать (F5)";
			btnRescan.Size = new Size(165, 32);
			btnRescan.Location = new Point(12, 10);
			btnRescan.Click += delegate { StartAsyncScan(); };

			btnExportHtml = new DarkButton();
			btnExportHtml.Text = "📄 Экспорт HTML";
			btnExportHtml.Size = new Size(155, 32);
			btnExportHtml.Location = new Point(185, 10);
			btnExportHtml.Click += delegate { ExportHtmlReport(); };

			btnCopyBan = new DarkButton();
			btnCopyBan.Text = "📋 Копировать бан 5.01/5.08";
			btnCopyBan.Size = new Size(220, 32);
			btnCopyBan.Location = new Point(348, 10);
			btnCopyBan.Click += delegate { CopyBanCommand(); };

			btnClose = new DarkButton();
			btnClose.Text = "❌ Закрыть";
			btnClose.Size = new Size(105, 32);
			btnClose.Location = new Point(576, 10);
			btnClose.Click += delegate { this.Close(); };

			pnlBottom.Controls.Add(btnRescan);
			pnlBottom.Controls.Add(btnExportHtml);
			pnlBottom.Controls.Add(btnCopyBan);
			pnlBottom.Controls.Add(btnClose);

			this.Controls.Add(splitMain);
			this.Controls.Add(pnlFilters);
			this.Controls.Add(pnlKpis);
			this.Controls.Add(pnlHeader);
			this.Controls.Add(pnlBottom);
		}

		private static DarkListView CreateListView()
		{
			DarkListView lv = new DarkListView();
			lv.Dock = DockStyle.Fill;
			lv.View = View.Details;
			lv.FullRowSelect = true;
			lv.GridLines = true;
			lv.MultiSelect = false;
			return lv;
		}

		private DarkButton CreateFilterButton(string text, int x, int y, int width, EventHandler onClick)
		{
			DarkButton btn = new DarkButton();
			btn.Text = text;
			btn.Size = new Size(width, 30);
			btn.Location = new Point(x, y);
			btn.Click += onClick;
			return btn;
		}

		private void PopulateInitialPlaceholders()
		{
			txtDetailProtocol.Text = "Выполняется чтение кэша DNS (DnsGetCacheDataTable), файла hosts и таблицы сокетов TCP/UDP...";
			txtBanGuide.Text = BuildBanSummaryText();
		}

		private void SetFilter(DnsNetworkItemCategory cat, bool normalGroup)
		{
			currentFilter = cat;
			filterNormalGroup = normalGroup;
			btnFilterAll.AccentStyle = (!normalGroup && cat == DnsNetworkItemCategory.All);
			btnFilterCheatDns.AccentStyle = (!normalGroup && cat == DnsNetworkItemCategory.CheatDnsRecord);
			btnFilterFlushedDns.AccentStyle = (!normalGroup && cat == DnsNetworkItemCategory.FlushedDnsCache);
			btnFilterSuspiciousSockets.AccentStyle = (!normalGroup && cat == DnsNetworkItemCategory.SuspiciousTcpConnection);
			btnFilterHosts.AccentStyle = (!normalGroup && cat == DnsNetworkItemCategory.HostsFileTampering);
			btnFilterNormal.AccentStyle = normalGroup;
			ApplyFiltersAndRender();
		}

		public void StartAsyncScan()
		{
			scanGeneration++;
			int activeGen = scanGeneration;
			isScanning = true;
			if (btnRescan != null)
			{
				btnRescan.Enabled = false;
				btnRescan.Text = "⏳ Сканирование...";
			}
			if (lblScanStatus != null)
			{
				lblScanStatus.ForeColor = Ui.AccentTeal;
				lblScanStatus.Text = "⏳ Запрос dnsapi.dll (DnsGetCacheDataTable) и iphlpapi.dll (GetExtendedTcpTable)...";
			}

			ThreadPool.QueueUserWorkItem(delegate
			{
				DnsNetworkScanResult res = null;
				Exception scanError = null;
				try
				{
					res = DnsCacheAndNetworkSocketForensicsEngine.RunScan(true);
				}
				catch (Exception ex)
				{
					scanError = ex;
				}

				if (this.IsDisposed || !this.IsHandleCreated) return;
				try
				{
					this.BeginInvoke((MethodInvoker)delegate
					{
						if (this.IsDisposed || activeGen != scanGeneration) return;
						isScanning = false;
						if (btnRescan != null)
						{
							btnRescan.Enabled = true;
							btnRescan.Text = "🔄 Сканировать (F5)";
						}
						if (scanError != null)
						{
							lblScanStatus.ForeColor = Ui.AccentRed;
							lblScanStatus.Text = "Ошибка сетевой форензики: " + scanError.Message;
							txtDetailProtocol.Text = scanError.ToString();
							return;
						}
						ApplyScanResult(res);
					});
				}
				catch { }
			});
		}

		private void ApplyScanResult(DnsNetworkScanResult res)
		{
			lastResult = res ?? new DnsNetworkScanResult();
			allDns = lastResult.DnsEntries != null ? new List<DnsCacheEntryItem>(lastResult.DnsEntries) : new List<DnsCacheEntryItem>();
			allSockets = lastResult.Sockets != null ? new List<DnsNetworkSocketItem>(lastResult.Sockets) : new List<DnsNetworkSocketItem>();

			allDns.Sort(delegate(DnsCacheEntryItem a, DnsCacheEntryItem b)
			{
				if (a.IsViolation != b.IsViolation) return b.IsViolation.CompareTo(a.IsViolation);
				int sev = b.Severity.CompareTo(a.Severity);
				if (sev != 0) return sev;
				return string.Compare(a.EntryName ?? "", b.EntryName ?? "", StringComparison.OrdinalIgnoreCase);
			});

			allSockets.Sort(delegate(DnsNetworkSocketItem a, DnsNetworkSocketItem b)
			{
				if (a.IsViolation != b.IsViolation) return b.IsViolation.CompareTo(a.IsViolation);
				if (a.IsMinecraftProcess != b.IsMinecraftProcess) return b.IsMinecraftProcess.CompareTo(a.IsMinecraftProcess);
				int sev = b.Severity.CompareTo(a.Severity);
				if (sev != 0) return sev;
				return string.Compare(a.ProcessName ?? "", b.ProcessName ?? "", StringComparison.OrdinalIgnoreCase);
			});

			kpiDnsRecords.SetValue(lastResult.TotalDnsRecords);
			kpiTotalSockets.SetValue(lastResult.TotalSockets);
			kpiCheatDomains.SetValue(lastResult.CheatDomainsCount);
			kpiDnsStatus.SetValue(lastResult.DnsCacheFlushed ? 1 : 0);
			kpiVerdict.SetValue(lastResult.ViolationCount);

			UpdateFilterCounts();

			string flushLabel = lastResult.DnsCacheFlushed ? "СБРОШЕН" : "Норма";
			if (lastResult.ViolationCount > 0 || lastResult.DnsCacheFlushed || lastResult.HostsTampered)
			{
				lblScanStatus.ForeColor = Ui.AccentRed;
				lblScanStatus.Text = string.Format("Готово ({0} мс) | 🚨 СЕТЕВЫЕ УЛИКИ: {1} (Чит-DNS: {2}, Сокеты: {3}, FlushDNS: {4}, Hosts: {5})",
					lastResult.ScanDurationMs, lastResult.ViolationCount, lastResult.CheatDomainsCount, lastResult.SuspiciousSocketsCount,
					flushLabel, lastResult.HostsTampered ? "ПОДМЕНЁН" : "Чисто");
			}
			else
			{
				lblScanStatus.ForeColor = Ui.AccentGreen;
				lblScanStatus.Text = string.Format("Готово ({0} мс) | 🟢 DNS: {1}, Сокетов: {2}, Кэш DNS: {3}, Hosts: Чисто — Нарушений нет",
					lastResult.ScanDurationMs, lastResult.TotalDnsRecords, lastResult.TotalSockets, flushLabel);
			}

			txtDetailProtocol.Text = BuildGlobalSummaryText();
			txtBanGuide.Text = BuildBanSummaryText();
			ApplyFiltersAndRender();
		}

		private void UpdateFilterCounts()
		{
			int cAll = allDns.Count + allSockets.Count;
			int cCheatDns = 0;
			int cFlush = 0;
			int cSuspSock = 0;
			int cHosts = 0;
			int cNormal = 0;

			foreach (DnsCacheEntryItem d in allDns)
			{
				if (d.Category == DnsNetworkItemCategory.CheatDnsRecord) cCheatDns++;
				else if (d.Category == DnsNetworkItemCategory.FlushedDnsCache) cFlush++;
				else if (d.Category == DnsNetworkItemCategory.HostsFileTampering) cHosts++;
				else if (d.Category == DnsNetworkItemCategory.NormalDnsRecord) cNormal++;
			}
			foreach (DnsNetworkSocketItem s in allSockets)
			{
				if (s.Category == DnsNetworkItemCategory.SuspiciousTcpConnection) cSuspSock++;
				else if (s.Category == DnsNetworkItemCategory.NormalSocket) cNormal++;
			}

			btnFilterAll.Text = string.Format("Все ({0})", cAll);
			btnFilterCheatDns.Text = string.Format("🚨 Домены читов в DNS ({0})", cCheatDns);
			btnFilterFlushedDns.Text = string.Format("🧹 Очистка кэша DNS (5.08) ({0})", cFlush);
			btnFilterSuspiciousSockets.Text = string.Format("🔥 Подозрительные соединения ({0})", cSuspSock);
			btnFilterHosts.Text = string.Format("⚠️ Подмена hosts ({0})", cHosts);
			btnFilterNormal.Text = string.Format("📁 Обычные записи ({0})", cNormal);
		}

		private void ApplyFiltersAndRender()
		{
			string search = (txtSearch != null && txtSearch.Text != null) ? txtSearch.Text.Trim() : "";

			// 1. Violations & Cheats tab (combines DNS + Hosts + Flush + Suspicious Sockets)
			lvViolations.BeginUpdate();
			lvViolations.Items.Clear();
			int idx = 1;
			foreach (DnsCacheEntryItem d in allDns)
			{
				if (!d.IsViolation && d.Category == DnsNetworkItemCategory.NormalDnsRecord) continue;
				if (!MatchesCategory(d.Category) || !MatchesDnsSearch(d, search)) continue;
				ListViewItem lvi = new ListViewItem(idx.ToString());
				lvi.SubItems.Add(FormatCategoryName(d.Category));
				lvi.SubItems.Add("DNS / Hosts");
				lvi.SubItems.Add(d.EntryName ?? "—");
				lvi.SubItems.Add("—");
				lvi.SubItems.Add(!string.IsNullOrEmpty(d.MatchedCheat) ? d.MatchedCheat : (d.Data ?? "—"));
				lvi.SubItems.Add(string.IsNullOrEmpty(d.RuleViolation) ? "5.08" : d.RuleViolation);
				lvi.SubItems.Add(d.Verdict ?? "—");
				lvi.ForeColor = GetSeverityColor(d.Severity, d.IsViolation);
				lvi.Tag = d;
				lvViolations.Items.Add(lvi);
				idx++;
			}
			foreach (DnsNetworkSocketItem s in allSockets)
			{
				if (!s.IsViolation && s.Category == DnsNetworkItemCategory.NormalSocket) continue;
				if (!MatchesCategory(s.Category) || !MatchesSocketSearch(s, search)) continue;
				ListViewItem lvi = new ListViewItem(idx.ToString());
				lvi.SubItems.Add(FormatCategoryName(s.Category));
				lvi.SubItems.Add("Сокет " + (s.Protocol ?? "TCP"));
				lvi.SubItems.Add(string.Format("{0} -> {1}", s.LocalAddress ?? "", s.RemoteAddress ?? ""));
				lvi.SubItems.Add(string.Format("{0} ({1})", s.ProcessName ?? "—", s.ProcessId));
				lvi.SubItems.Add(string.IsNullOrEmpty(s.MatchedCheat) ? (s.State ?? "—") : s.MatchedCheat);
				lvi.SubItems.Add(string.IsNullOrEmpty(s.RuleViolation) ? "5.08" : s.RuleViolation);
				lvi.SubItems.Add(s.Verdict ?? "—");
				lvi.ForeColor = GetSeverityColor(s.Severity, s.IsViolation);
				lvi.Tag = s;
				lvViolations.Items.Add(lvi);
				idx++;
			}
			lvViolations.EndUpdate();

			// 2. DNS Cache tab
			lvDnsCache.BeginUpdate();
			lvDnsCache.Items.Clear();
			idx = 1;
			foreach (DnsCacheEntryItem d in allDns)
			{
				if (!MatchesCategory(d.Category) || !MatchesDnsSearch(d, search)) continue;
				ListViewItem lvi = new ListViewItem(idx.ToString());
				lvi.SubItems.Add(FormatCategoryName(d.Category));
				lvi.SubItems.Add(d.EntryName ?? "—");
				lvi.SubItems.Add(string.IsNullOrEmpty(d.RecordType) ? "—" : d.RecordType);
				lvi.SubItems.Add(d.TimeToLiveSeconds >= 0 ? d.TimeToLiveSeconds.ToString() : "—");
				lvi.SubItems.Add(string.IsNullOrEmpty(d.Data) ? "—" : d.Data);
				lvi.SubItems.Add(string.IsNullOrEmpty(d.MatchedCheat) ? "—" : d.MatchedCheat);
				lvi.SubItems.Add(d.Verdict ?? "—");
				lvi.ForeColor = GetSeverityColor(d.Severity, d.IsViolation);
				lvi.Tag = d;
				lvDnsCache.Items.Add(lvi);
				idx++;
			}
			lvDnsCache.EndUpdate();

			// 3. Active Network Sockets tab
			lvSockets.BeginUpdate();
			lvSockets.Items.Clear();
			idx = 1;
			foreach (DnsNetworkSocketItem s in allSockets)
			{
				if (!MatchesCategory(s.Category) || !MatchesSocketSearch(s, search)) continue;
				ListViewItem lvi = new ListViewItem(idx.ToString());
				lvi.SubItems.Add(s.Protocol ?? "TCP");
				lvi.SubItems.Add(s.LocalAddress ?? "—");
				lvi.SubItems.Add(s.RemoteAddress ?? "—");
				lvi.SubItems.Add(s.State ?? "—");
				lvi.SubItems.Add(s.ProcessId.ToString());
				lvi.SubItems.Add(s.ProcessName ?? "—");
				lvi.SubItems.Add(s.IsMinecraftProcess ? "MC" : "Нет");
				lvi.SubItems.Add(s.Verdict ?? "—");
				lvi.ForeColor = GetSeverityColor(s.Severity, s.IsViolation);
				lvi.Tag = s;
				lvSockets.Items.Add(lvi);
				idx++;
			}
			lvSockets.EndUpdate();

			if (isScanning && lvDnsCache.Items.Count == 0 && lvSockets.Items.Count == 0)
			{
				txtDetailProtocol.Text = "⏳ Идёт сбор кэша DNS (DnsGetCacheDataTable) и таблицы TCP/UDP сокетов...";
			}
		}

		private bool MatchesCategory(DnsNetworkItemCategory cat)
		{
			if (filterNormalGroup)
			{
				return cat == DnsNetworkItemCategory.NormalDnsRecord || cat == DnsNetworkItemCategory.NormalSocket;
			}
			if (currentFilter != DnsNetworkItemCategory.All && cat != currentFilter) return false;
			return true;
		}

		private static bool MatchesDnsSearch(DnsCacheEntryItem d, string search)
		{
			if (string.IsNullOrEmpty(search)) return true;
			return ContainsIgnoreCase(d.EntryName, search) ||
				   ContainsIgnoreCase(d.RecordType, search) ||
				   ContainsIgnoreCase(d.Data, search) ||
				   ContainsIgnoreCase(d.MatchedCheat, search) ||
				   ContainsIgnoreCase(d.RuleViolation, search) ||
				   ContainsIgnoreCase(d.Verdict, search);
		}

		private static bool MatchesSocketSearch(DnsNetworkSocketItem s, string search)
		{
			if (string.IsNullOrEmpty(search)) return true;
			return ContainsIgnoreCase(s.Protocol, search) ||
				   ContainsIgnoreCase(s.LocalAddress, search) ||
				   ContainsIgnoreCase(s.RemoteAddress, search) ||
				   ContainsIgnoreCase(s.State, search) ||
				   ContainsIgnoreCase(s.ProcessId.ToString(), search) ||
				   ContainsIgnoreCase(s.ProcessName, search) ||
				   ContainsIgnoreCase(s.MatchedCheat, search) ||
				   ContainsIgnoreCase(s.RuleViolation, search) ||
				   ContainsIgnoreCase(s.Verdict, search);
		}

		private static bool ContainsIgnoreCase(string source, string term)
		{
			if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(term)) return false;
			return source.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
		}

		private static string FormatUtc(DateTime dt)
		{
			if (dt.Year <= 1970 || dt == DateTime.MinValue) return "—";
			return dt.ToString("dd.MM.yyyy HH:mm:ss");
		}

		private static Color GetSeverityColor(CheckSeverity sev, bool isViol)
		{
			if (sev == CheckSeverity.Critical || isViol) return Ui.AccentRed;
			if (sev == CheckSeverity.Warning || sev == CheckSeverity.NeedsCheck) return Ui.AccentOrange;
			return Ui.AccentGreen;
		}

		private static string FormatCategoryName(DnsNetworkItemCategory cat)
		{
			switch (cat)
			{
				case DnsNetworkItemCategory.CheatDnsRecord: return "🚨 Чит-домен в DNS";
				case DnsNetworkItemCategory.FlushedDnsCache: return "🧹 Очистка кэша DNS";
				case DnsNetworkItemCategory.SuspiciousTcpConnection: return "🔥 Подозрительный сокет";
				case DnsNetworkItemCategory.HostsFileTampering: return "⚠️ Подмена файла hosts";
				case DnsNetworkItemCategory.NormalDnsRecord: return "🌐 Обычная запись DNS";
				case DnsNetworkItemCategory.NormalSocket: return "🔌 Штатный сокет";
				default: return "📋 Все";
			}
		}

		private void UpdateSelectedDetailFromTag(DarkListView sourceLv)
		{
			if (sourceLv == null || sourceLv.SelectedItems.Count == 0) return;
			object tag = sourceLv.SelectedItems[0].Tag;
			DnsCacheEntryItem d = tag as DnsCacheEntryItem;
			if (d != null)
			{
				StringBuilder sb = new StringBuilder();
				sb.AppendLine("=== КАРТОЧКА ЗАПИСИ КЭША DNS / ФАЙЛА HOSTS ===");
				sb.AppendLine(string.Format("Имя / Домен:        {0}", d.EntryName));
				sb.AppendLine(string.Format("Тип записи:         {0}", d.RecordType));
				sb.AppendLine(string.Format("TTL (сек):          {0}", d.TimeToLiveSeconds));
				sb.AppendLine(string.Format("Данные / Источник:  {0}", d.Data));
				sb.AppendLine(string.Format("Категория:          {0}", FormatCategoryName(d.Category)));
				sb.AppendLine(string.Format("Совпадение чита:    {0}", string.IsNullOrEmpty(d.MatchedCheat) ? "Нет" : d.MatchedCheat));
				sb.AppendLine(string.Format("Правило / Вердикт:  {0} — {1}", string.IsNullOrEmpty(d.RuleViolation) ? "ИНФО" : d.RuleViolation, d.Verdict));
				txtDetailProtocol.Text = sb.ToString();
				return;
			}

			DnsNetworkSocketItem s = tag as DnsNetworkSocketItem;
			if (s != null)
			{
				StringBuilder sb = new StringBuilder();
				sb.AppendLine("=== КАРТОЧКА СЕТЕВОГО СОКЕТА (IPHLPAPI GETEXTENDEDTCPTABLE) ===");
				sb.AppendLine(string.Format("Протокол:           {0} ({1})", s.Protocol, s.State));
				sb.AppendLine(string.Format("Локальный адрес:    {0}", s.LocalAddress));
				sb.AppendLine(string.Format("Удалённый адрес:    {0}", s.RemoteAddress));
				sb.AppendLine(string.Format("Процесс (PID):      {0} (PID={1}, Minecraft={2})", s.ProcessName, s.ProcessId, s.IsMinecraftProcess ? "Да" : "Нет"));
				sb.AppendLine(string.Format("Категория:          {0}", FormatCategoryName(s.Category)));
				sb.AppendLine(string.Format("Совпадение чита:    {0}", string.IsNullOrEmpty(s.MatchedCheat) ? "Нет" : s.MatchedCheat));
				sb.AppendLine(string.Format("Правило / Вердикт:  {0} — {1}", string.IsNullOrEmpty(s.RuleViolation) ? "ИНФО" : s.RuleViolation, s.Verdict));
				txtDetailProtocol.Text = sb.ToString();
			}
		}

		private string BuildGlobalSummaryText()
		{
			if (lastResult == null) return "Нет данных.";
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== СВОДКА СЕТЕВОЙ ФОРЕНЗИКИ DNS И СОКЕТОВ (TOOL 98 / STEP 95) ===");
			sb.AppendLine(string.Format("Время проверки (UTC):       {0}", FormatUtc(lastResult.ScanTimeUtc)));
			sb.AppendLine(string.Format("Аптайм системы (Uptime):    {0} д {1:D2}:{2:D2}:{3:D2}", (int)lastResult.SystemUptime.TotalDays, lastResult.SystemUptime.Hours, lastResult.SystemUptime.Minutes, lastResult.SystemUptime.Seconds));
			sb.AppendLine(string.Format("Записей кэша DNS:           {0}", lastResult.TotalDnsRecords));
			sb.AppendLine(string.Format("Активных сокетов (TCP/UDP): {0}", lastResult.TotalSockets));
			sb.AppendLine(string.Format("Очистка кэша DNS (5.08):    {0}", lastResult.DnsCacheFlushed ? "ДА (ПОДОЗРЕНИЕ НА FLUSHDNS)" : "Нет"));
			sb.AppendLine(string.Format("Чит-доменов в DNS:          {0}", lastResult.CheatDomainsCount));
			sb.AppendLine(string.Format("Подозрительных сокетов:     {0}", lastResult.SuspiciousSocketsCount));
			sb.AppendLine(string.Format("Подмена файла hosts:        {0}", lastResult.HostsTampered ? "ДА (БАН 5.08)" : "Нет"));
			sb.AppendLine(string.Format("Всего нарушений:            {0}", lastResult.ViolationCount));
			sb.AppendLine(string.Format("Общий вердикт:              {0}", string.IsNullOrEmpty(lastResult.OverallVerdict) ? "Чисто" : lastResult.OverallVerdict));
			return sb.ToString();
		}

		private string BuildBanSummaryText()
		{
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== ВЕРДИКТ ПО СТАТЬЯМ 5.01 / 5.08 (DNS КЭШ, HOSTS И СЕТЕВЫЕ СОКЕТЫ) ===");
			if (lastResult != null && (lastResult.ViolationCount > 0 || lastResult.DnsCacheFlushed || lastResult.HostsTampered))
			{
				sb.AppendLine("🚨 В КЭШЕ DNS, ФАЙЛЕ HOSTS ИЛИ СОКЕТАХ ОБНАРУЖЕНЫ ЧИТ-ДОМЕНЫ ИЛИ СЛЕДЫ ОЧИСТКИ!");
				sb.AppendLine("Рекомендуемая команда бана:");
				sb.AppendLine(BuildBanCommand());
			}
			else
			{
				sb.AppendLine("🟢 Аудит кэша DNS (dnsapi.dll), активных TCP/UDP сокетов и файла hosts не выявил нарушений.");
			}
			sb.AppendLine();
			sb.AppendLine("Принцип криминалистики DNS и сокетов:");
			sb.AppendLine(" - DnsGetCacheDataTable показывает недавно разрешённые домены лоадеров, серверов авторизации и сайтов читов.");
			sb.AppendLine(" - Пустой DNS-кэш при длительной работе ОС свидетельствует о намеренном выполнении ipconfig /flushdns (5.08).");
			sb.AppendLine(" - GetExtendedTcpTable сопоставляет подозрительные исходящие подключения с PID javaw.exe / скрытых лоадеров.");
			return sb.ToString();
		}

		private string BuildBanCommand()
		{
			if (lastResult != null && lastResult.DnsCacheFlushed)
			{
				return string.Format("/ban {0} 30d 5.08 - Очистка кэша DNS (ipconfig /flushdns) перед проверкой", targetPlayer);
			}
			if (lastResult != null && lastResult.HostsTampered)
			{
				return string.Format("/ban {0} 30d 5.08 - Подмена файла hosts для блокировки античита/Mojang", targetPlayer);
			}
			foreach (DnsCacheEntryItem d in allDns)
			{
				if (d.IsViolation)
				{
					string rule = string.IsNullOrEmpty(d.RuleViolation) ? "5.01" : d.RuleViolation;
					return string.Format("/ban {0} 30d {1} - Чит-домен в кэше DNS: {2}", targetPlayer, rule, d.EntryName);
				}
			}
			foreach (DnsNetworkSocketItem s in allSockets)
			{
				if (s.IsViolation)
				{
					string rule = string.IsNullOrEmpty(s.RuleViolation) ? "5.08" : s.RuleViolation;
					return string.Format("/ban {0} 30d {1} - Подозрительное соединение {2} -> {3}", targetPlayer, rule, s.ProcessName, s.RemoteAddress);
				}
			}
			return string.Format("/ban {0} 30d 5.08 - Чит-домены DNS / очистка кэша / подозрительный сокет", targetPlayer);
		}

		private void CopyBanCommand()
		{
			string cmd = BuildBanCommand();
			try
			{
				Clipboard.SetText(cmd);
				MessageBox.Show("Команда бана скопирована в буфер обмена:\n\n" + cmd, "Успешно", MessageBoxButtons.OK, MessageBoxIcon.Information);
			}
			catch (Exception ex)
			{
				MessageBox.Show("Ошибка буфера обмена: " + ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
			}
		}

		private void ExportHtmlReport()
		{
			SaveFileDialog sfd = new SaveFileDialog();
			sfd.Filter = "HTML отчет (*.html)|*.html";
			sfd.FileName = string.Format("DnsSocketForensics_{0}_{1:yyyyMMdd_HHmm}.html", targetPlayer, DateTime.Now);

			if (sfd.ShowDialog() == DialogResult.OK)
			{
				try
				{
					StringBuilder sb = new StringBuilder();
					sb.AppendLine("<!DOCTYPE html><html><head><meta charset='utf-8'>");
					sb.AppendLine("<title>Отчёт форензики кэша DNS и сетевых сокетов</title>");
					sb.AppendLine("<style>");
					sb.AppendLine("body { background: #0c1017; color: #c9d1d9; font-family: 'Segoe UI', Tahoma, sans-serif; padding: 22px; }");
					sb.AppendLine("h1 { color: #2ee6d6; margin-bottom: 6px; }");
					sb.AppendLine(".meta { color: #8b949e; margin-bottom: 18px; }");
					sb.AppendLine("table { width: 100%; border-collapse: collapse; margin-top: 16px; font-size: 13px; }");
					sb.AppendLine("th, td { border: 1px solid #30363d; padding: 8px 10px; text-align: left; word-break: break-word; }");
					sb.AppendLine("th { background: #161b22; color: #8b949e; }");
					sb.AppendLine("tr:nth-child(even) { background: #111620; }");
					sb.AppendLine(".crit { color: #f85149; font-weight: bold; }");
					sb.AppendLine(".warn { color: #ffa726; }");
					sb.AppendLine(".ok { color: #66bb6a; }");
					sb.AppendLine("</style></head><body>");
					sb.AppendLine(string.Format("<h1>🌐 Отчёт DNS Cache &amp; Outbound Sockets (5.01 / 5.08): {0}</h1>", HtmlEsc(targetPlayer)));
					sb.AppendLine(string.Format("<div class='meta'>Дата: {0:dd.MM.yyyy HH:mm:ss} | DNS: {1} | Сокетов: {2} | Чит-DNS: {3} | Сокеты(подозр): {4} | FlushDNS: {5} | Hosts: {6} | Нарушений: {7}</div>",
						DateTime.Now,
						lastResult != null ? lastResult.TotalDnsRecords : allDns.Count,
						lastResult != null ? lastResult.TotalSockets : allSockets.Count,
						lastResult != null ? lastResult.CheatDomainsCount : 0,
						lastResult != null ? lastResult.SuspiciousSocketsCount : 0,
						(lastResult != null && lastResult.DnsCacheFlushed) ? "ДА" : "Нет",
						(lastResult != null && lastResult.HostsTampered) ? "ДА" : "Нет",
						lastResult != null ? lastResult.ViolationCount : 0));

					sb.AppendLine("<table><tr><th>#</th><th>Источник</th><th>Цель (Домен / Адрес)</th><th>Процесс (PID)</th><th>Правило</th><th>Вердикт</th></tr>");
					int rowIdx = 1;
					foreach (DnsCacheEntryItem d in allDns)
					{
						string cls = (d.Severity == CheckSeverity.Critical || d.IsViolation) ? "crit" : ((d.Severity == CheckSeverity.Warning) ? "warn" : "ok");
						sb.AppendLine(string.Format("<tr class='{0}'><td>{1}</td><td>DNS ({2})</td><td>{3}</td><td>—</td><td>{4}</td><td>{5}</td></tr>",
							cls, rowIdx++, HtmlEsc(d.RecordType ?? ""), HtmlEsc(d.EntryName ?? "—"), HtmlEsc(d.RuleViolation ?? "—"), HtmlEsc(d.Verdict ?? "—")));
					}
					foreach (DnsNetworkSocketItem s in allSockets)
					{
						string cls = (s.Severity == CheckSeverity.Critical || s.IsViolation) ? "crit" : ((s.Severity == CheckSeverity.Warning) ? "warn" : "ok");
						sb.AppendLine(string.Format("<tr class='{0}'><td>{1}</td><td>{2}</td><td>{3} -&gt; {4}</td><td>{5} ({6})</td><td>{7}</td><td>{8}</td></tr>",
							cls, rowIdx++, HtmlEsc(s.Protocol ?? "TCP"), HtmlEsc(s.LocalAddress ?? ""), HtmlEsc(s.RemoteAddress ?? ""),
							HtmlEsc(s.ProcessName ?? "—"), s.ProcessId, HtmlEsc(s.RuleViolation ?? "—"), HtmlEsc(s.Verdict ?? "—")));
					}
					sb.AppendLine("</table></body></html>");
					File.WriteAllText(sfd.FileName, sb.ToString(), Encoding.UTF8);
					MessageBox.Show("HTML отчёт успешно сохранён:\n" + sfd.FileName, "Экспорт завершён", MessageBoxButtons.OK, MessageBoxIcon.Information);
				}
				catch (Exception ex)
				{
					MessageBox.Show("Ошибка экспорта HTML: " + ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
				}
			}
		}

		private static string HtmlEsc(string s)
		{
			if (string.IsNullOrEmpty(s)) return "";
			return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&#39;");
		}
	}
}
