using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MCCheatChecker
{
	public class UsnJournalDeepForensicsViewerForm : Form
	{
		private string targetPlayer;
		private DeepUsnJournalScanResult lastResult;
		private List<UsnDriveInfo> allDrives = new List<UsnDriveInfo>();
		private List<UsnEventLogItem> allEvents = new List<UsnEventLogItem>();
		private List<UsnAnomalyItem> allAnomalies = new List<UsnAnomalyItem>();
		private UsnAnomalyCategory currentFilter = UsnAnomalyCategory.All;
		private int scanGeneration = 0;
		private bool isScanning = false;

		private Label lblTitle;
		private Label lblSubtitle;
		private Label lblScanStatus;
		private DarkTextBox txtSearch;

		private KpiCard kpiDrives;
		private KpiCard kpiJournalStatus;
		private KpiCard kpiUptimeHours;
		private KpiCard kpiAnomalies3079;
		private KpiCard kpiVerdict508;

		private DarkButton btnFilterAll;
		private DarkButton btnFilterWiped;
		private DarkButton btnFilterTruncated;
		private DarkButton btnFilterTimestamp;
		private DarkButton btnFilter3079;
		private DarkButton btnFilterWipeArtifacts;

		private DarkTabView tabMain;
		private DarkListView lvDrives;
		private DarkListView lvEvents;
		private DarkListView lvAnomalies;

		private DarkTabView tabDetails;
		private DarkTextBoxMultiline txtDetailProtocol;
		private DarkTextBoxMultiline txtBanGuide;

		private DarkButton btnRescan;
		private DarkButton btnExportHtml;
		private DarkButton btnCopyBan;
		private DarkButton btnClose;

		public UsnJournalDeepForensicsViewerForm() : this("")
		{
		}

		public UsnJournalDeepForensicsViewerForm(string playerName)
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
			this.Text = "🧬 Глубокий инспектор USN Journal, откатов и зачистки 3079 (Tool 92 / Step 89) — MCCheatChecker";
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

			// Header Panel
			Panel pnlHeader = new Panel();
			pnlHeader.Dock = DockStyle.Top;
			pnlHeader.Height = 72;
			pnlHeader.BackColor = Ui.Surface;
			pnlHeader.Padding = new Padding(16, 10, 16, 6);

			lblTitle = new Label();
			lblTitle.Text = "ГЛУБОКИЙ АНАЛИЗАТОР USN JOURNAL: ОТКАТЫ, ОБРЕЗАНИЕ И УДАЛЕНИЕ ЖУРНАЛА (5.08)";
			lblTitle.Font = Ui.FontTitle(12f, true);
			lblTitle.ForeColor = Ui.AccentTeal;
			lblTitle.AutoSize = true;
			lblTitle.Location = new Point(16, 10);
			pnlHeader.Controls.Add(lblTitle);

			lblSubtitle = new Label();
			lblSubtitle.Text = string.Format("Игрок: {0} | Запрос NTFS томов (DeviceIoControl V0/V1), корреляция Uptime vs Journal Age, Event 3079/3080 и индикаторы очистки", targetPlayer);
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

			kpiDrives = new KpiCard("NTFS ТОМОВ", Ui.AccentTeal, "Проверено локальных дисков");
			kpiDrives.Size = new Size(258, 68);
			kpiDrives.Location = new Point(12, 8);

			kpiJournalStatus = new KpiCard("СТАТУС USN ЖУРНАЛА", Ui.AccentGreen, "Активные / доступные тома");
			kpiJournalStatus.Size = new Size(258, 68);
			kpiJournalStatus.Location = new Point(280, 8);

			kpiUptimeHours = new KpiCard("UPTIME ОС (ЧАСОВ)", Ui.AccentBlue, "Сверка запуска ОС и USN ID");
			kpiUptimeHours.Size = new Size(258, 68);
			kpiUptimeHours.Location = new Point(548, 8);

			kpiAnomalies3079 = new KpiCard("АНОМАЛИИ / EVENT 3079", Ui.AccentOrange, "Откат, сброс, события NTFS");
			kpiAnomalies3079.Size = new Size(258, 68);
			kpiAnomalies3079.Location = new Point(816, 8);
			kpiAnomalies3079.Click += delegate { SetFilter(UsnAnomalyCategory.EventLog3079); };

			kpiVerdict508 = new KpiCard("ВЕРДИКТ 5.08 (ВАЙП)", Ui.AccentRed, "Критическая зачистка USN");
			kpiVerdict508.Size = new Size(262, 68);
			kpiVerdict508.Location = new Point(1084, 8);
			kpiVerdict508.Click += delegate { SetFilter(UsnAnomalyCategory.All); };

			pnlKpis.Controls.Add(kpiDrives);
			pnlKpis.Controls.Add(kpiJournalStatus);
			pnlKpis.Controls.Add(kpiUptimeHours);
			pnlKpis.Controls.Add(kpiAnomalies3079);
			pnlKpis.Controls.Add(kpiVerdict508);

			// Filter & Search Panel
			Panel pnlFilters = new Panel();
			pnlFilters.Dock = DockStyle.Top;
			pnlFilters.Height = 82;
			pnlFilters.BackColor = Ui.Surface;
			pnlFilters.Padding = new Padding(12, 8, 12, 8);

			btnFilterAll = CreateFilterButton("Все аномалии (0)", 12, 8, 148, UsnAnomalyCategory.All);
			btnFilterAll.AccentStyle = true;
			btnFilterWiped = CreateFilterButton("🚨 Сброшен/Удалён (0)", 166, 8, 178, UsnAnomalyCategory.JournalWipedOrMissing);
			btnFilterTruncated = CreateFilterButton("📉 Откат/Сжатие (0)", 350, 8, 168, UsnAnomalyCategory.TruncationOrRollback);
			btnFilterTimestamp = CreateFilterButton("⏱️ Дата/Uptime (0)", 524, 8, 162, UsnAnomalyCategory.TimestampAnomaly);
			btnFilter3079 = CreateFilterButton("📜 Event 3079 (0)", 692, 8, 152, UsnAnomalyCategory.EventLog3079);
			btnFilterWipeArtifacts = CreateFilterButton("🧹 Следы очистки (0)", 850, 8, 176, UsnAnomalyCategory.WipingArtifacts);

			Label lblSearch = new Label();
			lblSearch.Text = "🔍 Поиск (диск, 3079, USN ID, вердикт):";
			lblSearch.AutoSize = true;
			lblSearch.ForeColor = Ui.TextSecondary;
			lblSearch.Location = new Point(12, 50);

			txtSearch = new DarkTextBox();
			txtSearch.Size = new Size(310, 24);
			txtSearch.Location = new Point(285, 47);
			txtSearch.TextChanged += delegate { ApplyFiltersAndRender(); };

			lblScanStatus = new Label();
			lblScanStatus.Text = "Ожидание запуска глубокой проверки USN Journal...";
			lblScanStatus.AutoSize = true;
			lblScanStatus.ForeColor = Ui.AccentTeal;
			lblScanStatus.Location = new Point(615, 50);

			pnlFilters.Controls.Add(btnFilterAll);
			pnlFilters.Controls.Add(btnFilterWiped);
			pnlFilters.Controls.Add(btnFilterTruncated);
			pnlFilters.Controls.Add(btnFilterTimestamp);
			pnlFilters.Controls.Add(btnFilter3079);
			pnlFilters.Controls.Add(btnFilterWipeArtifacts);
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

			// Top Panel: 3-Tab Data View
			tabMain = new DarkTabView();
			tabMain.Dock = DockStyle.Fill;

			lvDrives = CreateListView();
			lvDrives.Columns.Add("#", 40);
			lvDrives.Columns.Add("Том", 65);
			lvDrives.Columns.Add("Метка", 115);
			lvDrives.Columns.Add("USN Journal ID", 155);
			lvDrives.Columns.Add("FirstUsn / NextUsn", 215);
			lvDrives.Columns.Add("LowestValid / MaxSize", 195);
			lvDrives.Columns.Add("Создан (UTC)", 140);
			lvDrives.Columns.Add("Старейшая запись", 140);
			lvDrives.Columns.Add("Статус / Аномалия", 255);
			lvDrives.SelectedIndexChanged += delegate { UpdateSelectedDriveDetail(); };

			lvEvents = CreateListView();
			lvEvents.Columns.Add("#", 40);
			lvEvents.Columns.Add("Время (UTC/Лок.)", 145);
			lvEvents.Columns.Add("Журнал", 220);
			lvEvents.Columns.Add("Event ID", 80);
			lvEvents.Columns.Add("Источник", 170);
			lvEvents.Columns.Add("Правило", 80);
			lvEvents.Columns.Add("Вердикт", 180);
			lvEvents.Columns.Add("Сообщение события", 410);
			lvEvents.SelectedIndexChanged += delegate { UpdateSelectedEventDetail(); };

			lvAnomalies = CreateListView();
			lvAnomalies.Columns.Add("#", 40);
			lvAnomalies.Columns.Add("Категория", 160);
			lvAnomalies.Columns.Add("Цель / Диск", 165);
			lvAnomalies.Columns.Add("Тип индикатора", 195);
			lvAnomalies.Columns.Add("Время / Дельта", 155);
			lvAnomalies.Columns.Add("Правило", 80);
			lvAnomalies.Columns.Add("Уровень", 90);
			lvAnomalies.Columns.Add("Вердикт", 435);
			lvAnomalies.SelectedIndexChanged += delegate { UpdateSelectedAnomalyDetail(); };

			tabMain.AddPage("Метаданные дисков NTFS (USN)", lvDrives);
			tabMain.AddPage("События ОС (3079 / NTFS / Security)", lvEvents);
			tabMain.AddPage("Выявленные аномалии и откат USN (5.08)", lvAnomalies);
			splitMain.Panel1.Controls.Add(tabMain);

			// Bottom Panel: Detail Tabs
			tabDetails = new DarkTabView();
			tabDetails.Dock = DockStyle.Fill;

			txtDetailProtocol = new DarkTextBoxMultiline();
			txtDetailProtocol.Dock = DockStyle.Fill;
			txtDetailProtocol.ReadOnly = true;

			txtBanGuide = new DarkTextBoxMultiline();
			txtBanGuide.Dock = DockStyle.Fill;
			txtBanGuide.ReadOnly = true;

			tabDetails.AddPage("Криминалистический протокол и Uptime-корреляция", txtDetailProtocol);
			tabDetails.AddPage("Вердикт 5.08 и Команда бана", txtBanGuide);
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
			btnCopyBan.Text = "📋 Скопировать бан 5.08";
			btnCopyBan.Size = new Size(200, 32);
			btnCopyBan.Location = new Point(348, 10);
			btnCopyBan.Click += delegate { CopyBanCommand(); };

			btnClose = new DarkButton();
			btnClose.Text = "❌ Закрыть";
			btnClose.Size = new Size(105, 32);
			btnClose.Location = new Point(556, 10);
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

		private DarkButton CreateFilterButton(string text, int x, int y, int width, UsnAnomalyCategory cat)
		{
			DarkButton btn = new DarkButton();
			btn.Text = text;
			btn.Size = new Size(width, 30);
			btn.Location = new Point(x, y);
			btn.Click += delegate { SetFilter(cat); };
			return btn;
		}

		private void PopulateInitialPlaceholders()
		{
			txtDetailProtocol.Text = "Выполняется низкоуровневый запрос журналов NTFS USN и событий 3079...";
			txtBanGuide.Text = BuildBanSummaryText();
		}

		private void SetFilter(UsnAnomalyCategory cat)
		{
			currentFilter = cat;
			btnFilterAll.AccentStyle = (cat == UsnAnomalyCategory.All);
			btnFilterWiped.AccentStyle = (cat == UsnAnomalyCategory.JournalWipedOrMissing);
			btnFilterTruncated.AccentStyle = (cat == UsnAnomalyCategory.TruncationOrRollback);
			btnFilterTimestamp.AccentStyle = (cat == UsnAnomalyCategory.TimestampAnomaly);
			btnFilter3079.AccentStyle = (cat == UsnAnomalyCategory.EventLog3079);
			btnFilterWipeArtifacts.AccentStyle = (cat == UsnAnomalyCategory.WipingArtifacts);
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
				lblScanStatus.Text = "⏳ Опрос NTFS томов (FSCTL_QUERY_USN_JOURNAL), Uptime и журналов 3079...";
			}

			ThreadPool.QueueUserWorkItem(delegate
			{
				DeepUsnJournalScanResult res = null;
				Exception scanError = null;
				try
				{
					res = DeepUsnJournalAndAntiWipeEngine.RunScan(true);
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
							lblScanStatus.Text = "Ошибка сканирования USN: " + scanError.Message;
							txtDetailProtocol.Text = scanError.ToString();
							return;
						}
						ApplyScanResult(res);
					});
				}
				catch { }
			});
		}

		private void ApplyScanResult(DeepUsnJournalScanResult res)
		{
			lastResult = res ?? new DeepUsnJournalScanResult();
			allDrives = lastResult.Drives != null ? new List<UsnDriveInfo>(lastResult.Drives) : new List<UsnDriveInfo>();
			allEvents = lastResult.EventLogs != null ? new List<UsnEventLogItem>(lastResult.EventLogs) : new List<UsnEventLogItem>();
			allAnomalies = lastResult.Anomalies != null ? new List<UsnAnomalyItem>(lastResult.Anomalies) : new List<UsnAnomalyItem>();

			int activeJournals = 0;
			foreach (UsnDriveInfo d in allDrives)
			{
				if (d.QuerySucceeded && !d.JournalNotActive) activeJournals++;
			}

			int uptimeHours = (int)Math.Max(0, Math.Floor(lastResult.SystemUptime.TotalHours));
			kpiDrives.SetValue(lastResult.TotalDrivesScanned);
			kpiJournalStatus.SetValue(activeJournals);
			kpiUptimeHours.SetValue(uptimeHours);
			kpiAnomalies3079.SetValue(lastResult.ViolationCount + lastResult.Event3079Count);
			kpiVerdict508.SetValue(lastResult.HasCriticalWipe ? 1 : 0);

			UpdateFilterCounts();

			string dur = string.IsNullOrEmpty(lastResult.ScanDurationMs) ? "0" : lastResult.ScanDurationMs;
			if (lastResult.HasCriticalWipe || lastResult.ViolationCount > 0)
			{
				lblScanStatus.ForeColor = Ui.AccentRed;
				lblScanStatus.Text = string.Format("Готово ({0} мс) | 🚨 5.08 ОБНАРУЖЕНА ЗАЧИСТКА USN: {1} (Event 3079: {2})", dur, lastResult.ViolationCount, lastResult.Event3079Count);
			}
			else
			{
				lblScanStatus.ForeColor = Ui.AccentGreen;
				lblScanStatus.Text = string.Format("Готово ({0} мс) | 🟢 Томов: {1}, Uptime: {2:F1}ч, Event 3079: {3} — {4}",
					dur, lastResult.TotalDrivesScanned, lastResult.SystemUptime.TotalHours, lastResult.Event3079Count,
					string.IsNullOrEmpty(lastResult.OverallVerdict) ? "Чисто" : lastResult.OverallVerdict);
			}

			txtDetailProtocol.Text = BuildGlobalSummaryText();
			txtBanGuide.Text = BuildBanSummaryText();
			ApplyFiltersAndRender();
		}

		private void UpdateFilterCounts()
		{
			int cAll = allAnomalies.Count;
			int cWiped = 0;
			int cTrunc = 0;
			int cTime = 0;
			int c3079 = 0;
			int cArt = 0;

			foreach (UsnAnomalyItem a in allAnomalies)
			{
				if (a.Category == UsnAnomalyCategory.JournalWipedOrMissing) cWiped++;
				else if (a.Category == UsnAnomalyCategory.TruncationOrRollback) cTrunc++;
				else if (a.Category == UsnAnomalyCategory.TimestampAnomaly) cTime++;
				else if (a.Category == UsnAnomalyCategory.EventLog3079) c3079++;
				else if (a.Category == UsnAnomalyCategory.WipingArtifacts) cArt++;
			}

			btnFilterAll.Text = string.Format("Все аномалии ({0})", cAll);
			btnFilterWiped.Text = string.Format("🚨 Сброшен/Удалён ({0})", cWiped);
			btnFilterTruncated.Text = string.Format("📉 Откат/Сжатие ({0})", cTrunc);
			btnFilterTimestamp.Text = string.Format("⏱️ Дата/Uptime ({0})", cTime);
			btnFilter3079.Text = string.Format("📜 Event 3079 ({0})", c3079);
			btnFilterWipeArtifacts.Text = string.Format("🧹 Следы очистки ({0})", cArt);
		}

		private void ApplyFiltersAndRender()
		{
			string search = (txtSearch != null && txtSearch.Text != null) ? txtSearch.Text.ToLowerInvariant().Trim() : "";

			// 1. Render Drives
			lvDrives.BeginUpdate();
			lvDrives.Items.Clear();
			int idx = 1;
			foreach (UsnDriveInfo d in allDrives)
			{
				if (!string.IsNullOrEmpty(search))
				{
					bool hit = ContainsIgnoreCase(d.DriveLetter, search) ||
							   ContainsIgnoreCase(d.VolumeLabel, search) ||
							   ContainsIgnoreCase(d.StatusText, search) ||
							   ContainsIgnoreCase(d.AnomalySummary, search) ||
							   ContainsIgnoreCase("0x" + d.UsnJournalId.ToString("X"), search);
					if (!hit) continue;
				}
				ListViewItem lvi = new ListViewItem(idx.ToString());
				lvi.SubItems.Add(d.DriveLetter ?? "—");
				lvi.SubItems.Add(string.IsNullOrEmpty(d.VolumeLabel) ? "—" : d.VolumeLabel);
				lvi.SubItems.Add(d.UsnJournalId > 0 ? ("0x" + d.UsnJournalId.ToString("X16")) : (d.AccessDenied ? "Нет прав (UAC)" : "—"));
				lvi.SubItems.Add(string.Format("{0:N0} / {1:N0}", d.FirstUsn, d.NextUsn));
				lvi.SubItems.Add(string.Format("{0:N0} / {1} МБ", d.LowestValidUsn, d.MaximumSizeBytes / (1024UL * 1024UL)));
				lvi.SubItems.Add(FormatUtc(d.JournalCreatedUtc));
				lvi.SubItems.Add(FormatUtc(d.OldestRecordUtc));
				lvi.SubItems.Add(string.IsNullOrEmpty(d.AnomalySummary) ? (d.StatusText ?? "—") : d.AnomalySummary);
				lvi.ForeColor = GetSeverityColor(d.Severity, d.HasAnomaly);
				lvi.Tag = d;
				lvDrives.Items.Add(lvi);
				idx++;
			}
			lvDrives.EndUpdate();

			// 2. Render Events
			lvEvents.BeginUpdate();
			lvEvents.Items.Clear();
			idx = 1;
			foreach (UsnEventLogItem ev in allEvents)
			{
				if (!string.IsNullOrEmpty(search))
				{
					bool hit = ContainsIgnoreCase(ev.EventId.ToString(), search) ||
							   ContainsIgnoreCase(ev.LogChannel, search) ||
							   ContainsIgnoreCase(ev.ProviderName, search) ||
							   ContainsIgnoreCase(ev.Verdict, search) ||
							   ContainsIgnoreCase(ev.Message, search);
					if (!hit) continue;
				}
				ListViewItem lvi = new ListViewItem(idx.ToString());
				lvi.SubItems.Add(FormatUtc(ev.TimeCreated));
				lvi.SubItems.Add(ev.LogChannel ?? "—");
				lvi.SubItems.Add(ev.EventId.ToString());
				lvi.SubItems.Add(ev.ProviderName ?? "—");
				lvi.SubItems.Add(string.IsNullOrEmpty(ev.RuleViolation) ? "—" : ev.RuleViolation);
				lvi.SubItems.Add(ev.Verdict ?? "—");
				lvi.SubItems.Add(CompactSingleLine(ev.Message, 140));
				lvi.ForeColor = GetSeverityColor(ev.Severity, ev.IsViolation);
				lvi.Tag = ev;
				lvEvents.Items.Add(lvi);
				idx++;
			}
			lvEvents.EndUpdate();

			// 3. Render Anomalies
			lvAnomalies.BeginUpdate();
			lvAnomalies.Items.Clear();
			idx = 1;
			foreach (UsnAnomalyItem a in allAnomalies)
			{
				if (currentFilter != UsnAnomalyCategory.All && a.Category != currentFilter) continue;
				if (!string.IsNullOrEmpty(search))
				{
					bool hit = ContainsIgnoreCase(a.Target, search) ||
							   ContainsIgnoreCase(a.DetectionType, search) ||
							   ContainsIgnoreCase(a.Verdict, search) ||
							   ContainsIgnoreCase(a.Description, search) ||
							   ContainsIgnoreCase(a.FullDetails, search);
					if (!hit) continue;
				}
				ListViewItem lvi = new ListViewItem(idx.ToString());
				lvi.SubItems.Add(FormatCategoryName(a.Category));
				lvi.SubItems.Add(a.Target ?? "—");
				lvi.SubItems.Add(a.DetectionType ?? "—");
				lvi.SubItems.Add(a.TimestampInfo ?? "—");
				lvi.SubItems.Add(string.IsNullOrEmpty(a.RuleViolation) ? (a.IsViolation ? "5.08" : "ИНФО") : a.RuleViolation);
				lvi.SubItems.Add(a.Severity.ToString());
				lvi.SubItems.Add(a.Verdict ?? "—");
				lvi.ForeColor = GetSeverityColor(a.Severity, a.IsViolation);
				lvi.Tag = a;
				lvAnomalies.Items.Add(lvi);
				idx++;
			}
			lvAnomalies.EndUpdate();
			if (isScanning && lvDrives.Items.Count == 0)
			{
				txtDetailProtocol.Text = "⏳ Идёт опрос журналов NTFS USN...";
			}
		}

		private static bool ContainsIgnoreCase(string source, string termLower)
		{
			return !string.IsNullOrEmpty(source) && source.ToLowerInvariant().Contains(termLower);
		}

		private static string FormatUtc(DateTime dt)
		{
			if (dt.Year <= 1970 || dt == DateTime.MinValue) return "—";
			return dt.ToString("dd.MM.yyyy HH:mm:ss");
		}

		private static string CompactSingleLine(string text, int maxLen)
		{
			if (string.IsNullOrEmpty(text)) return "—";
			string single = text.Replace("\r", " ").Replace("\n", " ").Trim();
			if (single.Length > maxLen) return single.Substring(0, maxLen - 3) + "...";
			return single;
		}

		private static Color GetSeverityColor(CheckSeverity sev, bool isViol)
		{
			if (sev == CheckSeverity.Critical || isViol) return Ui.AccentRed;
			if (sev == CheckSeverity.Warning || sev == CheckSeverity.NeedsCheck) return Ui.AccentOrange;
			return Ui.AccentGreen;
		}

		private static string FormatCategoryName(UsnAnomalyCategory cat)
		{
			switch (cat)
			{
				case UsnAnomalyCategory.JournalWipedOrMissing: return "🚨 Сброшен/Удалён";
				case UsnAnomalyCategory.TruncationOrRollback: return "📉 Откат/Сжатие";
				case UsnAnomalyCategory.TimestampAnomaly: return "⏱️ Дата/Uptime";
				case UsnAnomalyCategory.EventLog3079: return "📜 Event 3079";
				case UsnAnomalyCategory.WipingArtifacts: return "🧹 Следы очистки";
				default: return "📋 Все";
			}
		}

		private void UpdateSelectedDriveDetail()
		{
			if (lvDrives.SelectedItems.Count == 0) return;
			UsnDriveInfo d = lvDrives.SelectedItems[0].Tag as UsnDriveInfo;
			if (d == null) return;

			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== МЕТАДАННЫЕ USN ЖУРНАЛА ТОМА NTFS ===");
			sb.AppendLine(string.Format("Том / Метка:          {0} ({1})", d.DriveLetter, string.IsNullOrEmpty(d.VolumeLabel) ? "—" : d.VolumeLabel));
			sb.AppendLine(string.Format("Объём (Всего/Занято): {0:F2} ГБ / {1:F2} ГБ", d.TotalSizeBytes / (1024.0 * 1024.0 * 1024.0), d.UsedSizeBytes / (1024.0 * 1024.0 * 1024.0)));
			sb.AppendLine(string.Format("Статус запроса IOCTL: {0} (Win32Err={1}, AccessDenied={2})", d.StatusText, d.LastWin32Error, d.AccessDenied));
			sb.AppendLine(string.Format("UsnJournalId:         0x{0:X16}", d.UsnJournalId));
			sb.AppendLine(string.Format("FirstUsn:             {0:N0}", d.FirstUsn));
			sb.AppendLine(string.Format("NextUsn:              {0:N0}", d.NextUsn));
			sb.AppendLine(string.Format("LowestValidUsn:       {0:N0}", d.LowestValidUsn));
			sb.AppendLine(string.Format("MaxUsn:               {0:N0}", d.MaxUsn));
			sb.AppendLine(string.Format("Span (Next-First):    {0:N0} байт", d.SpanBytes));
			sb.AppendLine(string.Format("MaximumSize:          {0:N0} байт ({1:F1} МБ)", d.MaximumSizeBytes, d.MaximumSizeBytes / (1024.0 * 1024.0)));
			sb.AppendLine(string.Format("AllocationDelta:      {0:N0} байт", d.AllocationDeltaBytes));
			sb.AppendLine(string.Format("Версия USN API:       V{0} .. V{1}", d.MinSupportedMajorVersion, d.MaxSupportedMajorVersion));
			sb.AppendLine(string.Format("Создан журнал (UTC):  {0}", FormatUtc(d.JournalCreatedUtc)));
			sb.AppendLine(string.Format("Старейшая запись:     {0}", FormatUtc(d.OldestRecordUtc)));
			sb.AppendLine(string.Format("Аномалии тома:        {0}", string.IsNullOrEmpty(d.AnomalySummary) ? "Нет" : d.AnomalySummary));
			txtDetailProtocol.Text = sb.ToString();
		}

		private void UpdateSelectedEventDetail()
		{
			if (lvEvents.SelectedItems.Count == 0) return;
			UsnEventLogItem ev = lvEvents.SelectedItems[0].Tag as UsnEventLogItem;
			if (ev == null) return;

			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== СОБЫТИЕ ЖУРНАЛА WINDOWS (NTFS / EVENT 3079) ===");
			sb.AppendLine(string.Format("Канал журнала:  {0}", ev.LogChannel));
			sb.AppendLine(string.Format("Event ID:       {0}", ev.EventId));
			sb.AppendLine(string.Format("Время:          {0}", FormatUtc(ev.TimeCreated)));
			sb.AppendLine(string.Format("Источник:       {0}", ev.ProviderName));
			sb.AppendLine(string.Format("Компьютер:      {0}", ev.MachineName));
			sb.AppendLine(string.Format("Вердикт:        {0} ({1})", ev.Verdict, ev.RuleViolation));
			sb.AppendLine();
			sb.AppendLine("Текст события:");
			sb.AppendLine(string.IsNullOrEmpty(ev.Message) ? "—" : ev.Message);
			txtDetailProtocol.Text = sb.ToString();
		}

		private void UpdateSelectedAnomalyDetail()
		{
			if (lvAnomalies.SelectedItems.Count == 0) return;
			UsnAnomalyItem a = lvAnomalies.SelectedItems[0].Tag as UsnAnomalyItem;
			if (a == null) return;

			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== КАРТОЧКА АНОМАЛИИ USN JOURNAL ===");
			sb.AppendLine(string.Format("Категория:     {0}", FormatCategoryName(a.Category)));
			sb.AppendLine(string.Format("Цель:          {0}", a.Target));
			sb.AppendLine(string.Format("Индикатор:     {0}", a.DetectionType));
			sb.AppendLine(string.Format("Время/Дельта:  {0}", a.TimestampInfo));
			sb.AppendLine(string.Format("Правило:       {0}", a.RuleViolation));
			sb.AppendLine(string.Format("Уровень:       {0}", a.Severity));
			sb.AppendLine(string.Format("Вердикт:       {0}", a.Verdict));
			sb.AppendLine();
			sb.AppendLine("Описание:");
			sb.AppendLine(string.IsNullOrEmpty(a.Description) ? "—" : a.Description);
			sb.AppendLine();
			sb.AppendLine("Подробности:");
			sb.AppendLine(string.IsNullOrEmpty(a.FullDetails) ? "—" : a.FullDetails);
			txtDetailProtocol.Text = sb.ToString();
		}

		private string BuildGlobalSummaryText()
		{
			if (lastResult == null) return "Нет данных.";
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== СВОДКА ГЛУБОКОГО АУДИТА USN JOURNAL (TOOL 92 / STEP 89) ===");
			sb.AppendLine(string.Format("Время проверки (UTC): {0}", FormatUtc(lastResult.ScanTimeUtc)));
			sb.AppendLine(string.Format("Запуск ОС (UTC):      {0}", FormatUtc(lastResult.SystemBootTimeUtc)));
			sb.AppendLine(string.Format("Uptime системы:       {0:F2} ч ({1} д {2} ч {3} м)",
				lastResult.SystemUptime.TotalHours, lastResult.SystemUptime.Days, lastResult.SystemUptime.Hours, lastResult.SystemUptime.Minutes));
			sb.AppendLine(string.Format("Проверено NTFS томов: {0}", lastResult.TotalDrivesScanned));
			sb.AppendLine(string.Format("Событий 3079/NTFS:    {0}", lastResult.Event3079Count));
			sb.AppendLine(string.Format("Нарушений (5.08):     {0}", lastResult.ViolationCount));
			sb.AppendLine(string.Format("Критический вайп:     {0}", lastResult.HasCriticalWipe ? "ДА (БАН 5.08)" : "Нет"));
			sb.AppendLine(string.Format("Общий вердикт:        {0}", string.IsNullOrEmpty(lastResult.OverallVerdict) ? "Чисто" : lastResult.OverallVerdict));
			return sb.ToString();
		}

		private string BuildBanSummaryText()
		{
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== ВЕРДИКТ ПО СТАТЬЕ 5.08 (УДАЛЕНИЕ И ОБРЕЗАНИЕ USN JOURNAL) ===");
			if (lastResult != null && (lastResult.HasCriticalWipe || lastResult.ViolationCount > 0))
			{
				sb.AppendLine("🚨 ЗАФИКСИРОВАНО ОБНУЛЕНИЕ / ОТКАТ ИЛИ УДАЛЕНИЕ ЖУРНАЛА USN (5.08)!");
				sb.AppendLine("Рекомендуемая команда бана:");
				sb.AppendLine(BuildBanCommand());
			}
			else
			{
				sb.AppendLine("🟢 Журналы NTFS USN всех доступных томов консистентны; событий 3079 и следов обрезания после старта ОС не обнаружено.");
			}
			sb.AppendLine();
			sb.AppendLine("Что контролирует модуль:");
			sb.AppendLine(" - Выявление обнулённых указателей (LowestValidUsn == NextUsn), отсутствующего журнала и сжатия лимита.");
			sb.AppendLine(" - Корреляция времени создания UsnJournalID и старейшей записи с моментом загрузки ОС (Uptime).");
			sb.AppendLine(" - Аудит событий 3079 / 3080 / 1102 / 104 и следов запуска утилит удаления журнала.");
			return sb.ToString();
		}

		private string BuildBanCommand()
		{
			int viol = lastResult != null ? lastResult.ViolationCount : 0;
			int ev3079 = lastResult != null ? lastResult.Event3079Count : 0;
			return string.Format("/ban {0} 30d 5.08 - Очистка / откат NTFS USN Journal (аномалий: {1}, Event 3079: {2})", targetPlayer, viol, ev3079);
		}

		private void CopyBanCommand()
		{
			string cmd = BuildBanCommand();
			try
			{
				Clipboard.SetText(cmd);
				MessageBox.Show("Команда бана 5.08 скопирована в буфер обмена:\n\n" + cmd, "Успешно", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
			sfd.FileName = string.Format("DeepUsnJournal_{0}_{1:yyyyMMdd_HHmm}.html", targetPlayer, DateTime.Now);

			if (sfd.ShowDialog() == DialogResult.OK)
			{
				try
				{
					StringBuilder sb = new StringBuilder();
					sb.AppendLine("<!DOCTYPE html><html><head><meta charset='utf-8'>");
					sb.AppendLine("<title>Глубокий отчёт USN Journal (5.08)</title>");
					sb.AppendLine("<style>");
					sb.AppendLine("body { background: #0c1017; color: #c9d1d9; font-family: 'Segoe UI', Tahoma, sans-serif; padding: 22px; }");
					sb.AppendLine("h1, h2 { color: #2ee6d6; }");
					sb.AppendLine(".meta { color: #8b949e; margin-bottom: 18px; }");
					sb.AppendLine("table { width: 100%; border-collapse: collapse; margin: 14px 0 24px 0; font-size: 13px; }");
					sb.AppendLine("th, td { border: 1px solid #30363d; padding: 8px 10px; text-align: left; word-break: break-word; }");
					sb.AppendLine("th { background: #161b22; color: #8b949e; }");
					sb.AppendLine("tr:nth-child(even) { background: #111620; }");
					sb.AppendLine(".crit { color: #f85149; font-weight: bold; }");
					sb.AppendLine(".warn { color: #ffa726; }");
					sb.AppendLine(".ok { color: #66bb6a; }");
					sb.AppendLine("</style></head><body>");
					sb.AppendLine(string.Format("<h1>🧬 Глубокий отчёт USN Journal (5.08): {0}</h1>", HtmlEsc(targetPlayer)));
					sb.AppendLine(string.Format("<div class='meta'>Дата: {0:dd.MM.yyyy HH:mm:ss} | Томов: {1} | Event 3079: {2} | Нарушений: {3}</div>",
						DateTime.Now,
						lastResult != null ? lastResult.TotalDrivesScanned : allDrives.Count,
						lastResult != null ? lastResult.Event3079Count : 0,
						lastResult != null ? lastResult.ViolationCount : 0));

					sb.AppendLine("<h2>Диски NTFS (USN Metadata)</h2><table>");
					sb.AppendLine("<tr><th>Том</th><th>USN ID</th><th>First / Next</th><th>LowestValid</th><th>MaxSize (MB)</th><th>Создан UTC</th><th>Статус</th></tr>");
					foreach (UsnDriveInfo d in allDrives)
					{
						string cls = (d.Severity == CheckSeverity.Critical || d.HasAnomaly) ? "crit" : "ok";
						sb.AppendLine(string.Format("<tr class='{0}'><td>{1}</td><td>0x{2:X16}</td><td>{3:N0} / {4:N0}</td><td>{5:N0}</td><td>{6}</td><td>{7}</td><td>{8}</td></tr>",
							cls, HtmlEsc(d.DriveLetter), d.UsnJournalId, d.FirstUsn, d.NextUsn, d.LowestValidUsn,
							d.MaximumSizeBytes / (1024UL * 1024UL), HtmlEsc(FormatUtc(d.JournalCreatedUtc)),
							HtmlEsc(string.IsNullOrEmpty(d.AnomalySummary) ? (d.StatusText ?? "—") : d.AnomalySummary)));
					}
					sb.AppendLine("</table>");

					sb.AppendLine("<h2>Аномалии и откат USN</h2><table>");
					sb.AppendLine("<tr><th>Категория</th><th>Цель</th><th>Индикатор</th><th>Правило</th><th>Вердикт</th></tr>");
					foreach (UsnAnomalyItem a in allAnomalies)
					{
						string cls = (a.Severity == CheckSeverity.Critical || a.IsViolation) ? "crit" : ((a.Severity == CheckSeverity.Warning) ? "warn" : "ok");
						sb.AppendLine(string.Format("<tr class='{0}'><td>{1}</td><td>{2}</td><td>{3}</td><td>{4}</td><td>{5}</td></tr>",
							cls, HtmlEsc(FormatCategoryName(a.Category)), HtmlEsc(a.Target ?? "—"), HtmlEsc(a.DetectionType ?? "—"),
							HtmlEsc(a.RuleViolation ?? "—"), HtmlEsc(a.Verdict ?? "—")));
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
