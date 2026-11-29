using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MCCheatChecker
{
	public class WindowsEventLogAntiTamperViewerForm : Form
	{
		private string targetPlayer;
		private EventLogAntiTamperScanResult lastResult;
		private List<EventLogTamperItem> allEvents = new List<EventLogTamperItem>();
		private List<EventLogChannelStatus> channelStatuses = new List<EventLogChannelStatus>();
		private EventLogTamperCategory currentFilter = EventLogTamperCategory.All;
		private bool showAllRecordsActive = false;
		private int scanGeneration = 0;
		private bool isScanning = false;

		private Label lblTitle;
		private Label lblSubtitle;
		private Label lblScanStatus;
		private DarkTextBox txtSearch;

		private KpiCard kpiTotalEvents;
		private KpiCard kpiLogClears;
		private KpiCard kpiServiceSabotage;
		private KpiCard kpiDefenderTamper;
		private KpiCard kpiVerdict;

		private FlowLayoutPanel filterPanel;
		private Dictionary<EventLogTamperCategory, Button> filterButtons = new Dictionary<EventLogTamperCategory, Button>();
		private Button btnShowAllRecords;

		private TabControl tabControl;
		private TabPage tabViolations;
		private TabPage tabAllEvents;
		private TabPage tabChannels;

		private DarkListView lvViolations;
		private DarkListView lvAllEvents;
		private DarkListView lvChannels;

		private TextBox txtDetails;
		private TextBox txtBanVerdict;

		private Button btnRefresh;
		private Button btnExportHtml;
		private Button btnCopyBan;
		private Button btnClose;

		public WindowsEventLogAntiTamperViewerForm() : this("")
		{
		}

		public WindowsEventLogAntiTamperViewerForm(string playerName)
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
			this.Text = "Аудит саботажа журналов событий Windows (Event Log Anti-Tamper) — Tool 100";
			this.Size = new Size(1220, 820);
			this.MinimumSize = new Size(1060, 680);
			this.StartPosition = FormStartPosition.CenterParent;
			this.BackColor = Ui.Backdrop;
			this.ForeColor = Ui.TextPrimary;
			this.Font = Ui.FontBody(9f);
			this.KeyPreview = true;

			this.KeyDown += delegate(object sender, KeyEventArgs e)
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

			Panel topPanel = new Panel();
			topPanel.Dock = DockStyle.Top;
			topPanel.Height = 85;
			topPanel.BackColor = Ui.Surface;
			topPanel.Padding = new Padding(15, 12, 15, 8);

			lblTitle = new Label();
			lblTitle.Text = "🛡️ АУДИТ АНТИ-ТАМПЕРА И САБОТАЖА ЖУРНАЛОВ WINDOWS EVENT LOG (TOOL 100)";
			lblTitle.Font = Ui.FontTitle(11f, true);
			lblTitle.ForeColor = Ui.TextPrimary;
			lblTitle.AutoSize = true;
			lblTitle.Location = new Point(15, 10);
			topPanel.Controls.Add(lblTitle);

			lblSubtitle = new Label();
			lblSubtitle.Text = string.Format("Игрок: {0}  |  Регламент CPVP Atlantis 5.08  |  Очистка (1102/104), Саботаж служб (7036/7040), Defender (5001/5007), Время (4616)", targetPlayer);
			lblSubtitle.Font = Ui.FontBody(8.5f);
			lblSubtitle.ForeColor = Ui.TextMuted;
			lblSubtitle.AutoSize = true;
			lblSubtitle.Location = new Point(16, 38);
			topPanel.Controls.Add(lblSubtitle);

			lblScanStatus = new Label();
			lblScanStatus.Text = "Статус: Ожидание сканирования...";
			lblScanStatus.Font = Ui.FontBody(8.5f);
			lblScanStatus.ForeColor = Ui.AccentTeal;
			lblScanStatus.AutoSize = true;
			lblScanStatus.Location = new Point(16, 58);
			topPanel.Controls.Add(lblScanStatus);

			Panel kpiPanel = new Panel();
			kpiPanel.Dock = DockStyle.Top;
			kpiPanel.Height = 100;
			kpiPanel.BackColor = Ui.Backdrop;
			kpiPanel.Padding = new Padding(10, 8, 10, 8);

			TableLayoutPanel kpiLayout = new TableLayoutPanel();
			kpiLayout.Dock = DockStyle.Fill;
			kpiLayout.ColumnCount = 5;
			kpiLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
			kpiLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
			kpiLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
			kpiLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
			kpiLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));

			kpiTotalEvents = new KpiCard("СОБЫТИЙ В АУДИТЕ", Ui.AccentTeal, "В журналах системы");
			kpiLogClears = new KpiCard("ОЧИСТКА ЛОГОВ (1102/104)", Ui.AccentOrange, "Факты сброса журналов");
			kpiServiceSabotage = new KpiCard("САБОТАЖ СЛУЖБ (7036)", Ui.AccentOrange, "PcaSvc/DPS/SysMain");
			kpiDefenderTamper = new KpiCard("ТАМПЕР DEFENDER", Ui.AccentRed, "5001/5007 отключение/исключения");
			kpiVerdict = new KpiCard("ВЕРДИКТ 5.08", Ui.AccentGreen, "Регламент CPVP Atlantis");

			kpiLayout.Controls.Add(kpiTotalEvents, 0, 0);
			kpiLayout.Controls.Add(kpiLogClears, 1, 0);
			kpiLayout.Controls.Add(kpiServiceSabotage, 2, 0);
			kpiLayout.Controls.Add(kpiDefenderTamper, 3, 0);
			kpiLayout.Controls.Add(kpiVerdict, 4, 0);
			kpiPanel.Controls.Add(kpiLayout);

			Panel filterContainer = new Panel();
			filterContainer.Dock = DockStyle.Top;
			filterContainer.Height = 44;
			filterContainer.BackColor = Ui.Surface;
			filterContainer.Padding = new Padding(12, 6, 12, 6);

			filterPanel = new FlowLayoutPanel();
			filterPanel.Dock = DockStyle.Fill;
			filterPanel.FlowDirection = FlowDirection.LeftToRight;
			filterPanel.WrapContents = false;
			filterPanel.AutoScroll = true;

			CreateFilterButton(EventLogTamperCategory.All, "Все события");
			CreateFilterButton(EventLogTamperCategory.LogCleared1102Or104, "Очистка логов (1102/104)");
			CreateFilterButton(EventLogTamperCategory.ServiceSabotage7036Or7040, "Саботаж служб (7036/7040)");
			CreateFilterButton(EventLogTamperCategory.DefenderExclusionOrDisable, "Защита Defender (5001/5007)");
			CreateFilterButton(EventLogTamperCategory.TimeChange4616, "Смена времени (4616)");
			CreateFilterButton(EventLogTamperCategory.ChannelDisabledOrShrunk, "Каналы логов");

			btnShowAllRecords = new Button();
			btnShowAllRecords.Text = "👁️ Обычные события";
			btnShowAllRecords.Font = Ui.FontBody(8.5f);
			btnShowAllRecords.AutoSize = true;
			btnShowAllRecords.Height = 28;
			btnShowAllRecords.FlatStyle = FlatStyle.Flat;
			btnShowAllRecords.FlatAppearance.BorderSize = 1;
			btnShowAllRecords.FlatAppearance.BorderColor = Ui.Border;
			btnShowAllRecords.BackColor = Ui.Backdrop;
			btnShowAllRecords.ForeColor = Ui.TextMuted;
			btnShowAllRecords.Click += delegate
			{
				showAllRecordsActive = !showAllRecordsActive;
				btnShowAllRecords.BackColor = showAllRecordsActive ? Ui.AccentTeal : Ui.Backdrop;
				btnShowAllRecords.ForeColor = showAllRecordsActive ? Color.White : Ui.TextMuted;
				ApplyFilterAndSearch();
			};
			filterPanel.Controls.Add(btnShowAllRecords);

			txtSearch = new DarkTextBox();
			txtSearch.Width = 190;
			txtSearch.Height = 26;
			txtSearch.Text = "";
			txtSearch.TextChanged += delegate
			{
				ApplyFilterAndSearch();
			};

			Label lblSearch = new Label();
			lblSearch.Text = "Поиск:";
			lblSearch.Font = Ui.FontBody(8.5f);
			lblSearch.ForeColor = Ui.TextMuted;
			lblSearch.AutoSize = true;
			lblSearch.Padding = new Padding(8, 6, 2, 0);
			filterPanel.Controls.Add(lblSearch);
			filterPanel.Controls.Add(txtSearch);

			filterContainer.Controls.Add(filterPanel);

			Panel bottomPanel = new Panel();
			bottomPanel.Dock = DockStyle.Bottom;
			bottomPanel.Height = 52;
			bottomPanel.BackColor = Ui.Surface;
			bottomPanel.Padding = new Padding(12, 8, 12, 8);

			btnRefresh = new Button();
			btnRefresh.Text = "🔄 Сканировать заново (F5)";
			btnRefresh.Font = Ui.FontBody(9f);
			btnRefresh.Size = new Size(210, 34);
			btnRefresh.Location = new Point(12, 9);
			btnRefresh.FlatStyle = FlatStyle.Flat;
			btnRefresh.BackColor = Ui.Backdrop;
			btnRefresh.ForeColor = Ui.AccentTeal;
			btnRefresh.FlatAppearance.BorderColor = Ui.AccentTeal;
			btnRefresh.Click += delegate { StartAsyncScan(); };
			bottomPanel.Controls.Add(btnRefresh);

			btnExportHtml = new Button();
			btnExportHtml.Text = "📑 Экспорт отчёта (HTML)";
			btnExportHtml.Font = Ui.FontBody(9f);
			btnExportHtml.Size = new Size(195, 34);
			btnExportHtml.Location = new Point(230, 9);
			btnExportHtml.FlatStyle = FlatStyle.Flat;
			btnExportHtml.BackColor = Ui.Backdrop;
			btnExportHtml.ForeColor = Ui.AccentGreen;
			btnExportHtml.FlatAppearance.BorderColor = Ui.AccentGreen;
			btnExportHtml.Click += delegate { ExportHtmlReport(); };
			bottomPanel.Controls.Add(btnExportHtml);

			btnCopyBan = new Button();
			btnCopyBan.Text = "📋 Скопировать вердикт бана (5.08)";
			btnCopyBan.Font = Ui.FontBody(9f);
			btnCopyBan.Size = new Size(260, 34);
			btnCopyBan.Location = new Point(433, 9);
			btnCopyBan.FlatStyle = FlatStyle.Flat;
			btnCopyBan.BackColor = Ui.Backdrop;
			btnCopyBan.ForeColor = Ui.AccentOrange;
			btnCopyBan.FlatAppearance.BorderColor = Ui.AccentOrange;
			btnCopyBan.Click += delegate { CopyBanVerdictToClipboard(); };
			bottomPanel.Controls.Add(btnCopyBan);

			btnClose = new Button();
			btnClose.Text = "Закрыть (Esc)";
			btnClose.Font = Ui.FontBody(9f);
			btnClose.Size = new Size(130, 34);
			btnClose.Location = new Point(1060, 9);
			btnClose.Anchor = AnchorStyles.Top | AnchorStyles.Right;
			btnClose.FlatStyle = FlatStyle.Flat;
			btnClose.BackColor = Ui.Backdrop;
			btnClose.ForeColor = Ui.TextMuted;
			btnClose.FlatAppearance.BorderColor = Ui.Border;
			btnClose.Click += delegate { this.Close(); };
			bottomPanel.Controls.Add(btnClose);

			SplitContainer mainSplit = new SplitContainer();
			mainSplit.Dock = DockStyle.Fill;
			mainSplit.Orientation = Orientation.Horizontal;
			mainSplit.SplitterDistance = 370;
			mainSplit.BackColor = Ui.Border;

			tabControl = new TabControl();
			tabControl.Dock = DockStyle.Fill;
			tabControl.Font = Ui.FontBody(9f);

			tabViolations = new TabPage("🚨 Нарушения и саботаж (0)");
			tabViolations.BackColor = Ui.Backdrop;
			lvViolations = CreateDarkListView();
			tabViolations.Controls.Add(lvViolations);

			tabAllEvents = new TabPage("📋 Все события аудита (0)");
			tabAllEvents.BackColor = Ui.Backdrop;
			lvAllEvents = CreateDarkListView();
			tabAllEvents.Controls.Add(lvAllEvents);

			tabChannels = new TabPage("📊 Каналы Event Log");
			tabChannels.BackColor = Ui.Backdrop;
			lvChannels = CreateChannelsListView();
			tabChannels.Controls.Add(lvChannels);

			tabControl.TabPages.Add(tabViolations);
			tabControl.TabPages.Add(tabAllEvents);
			tabControl.TabPages.Add(tabChannels);

			mainSplit.Panel1.Controls.Add(tabControl);

			TabControl detailsTabControl = new TabControl();
			detailsTabControl.Dock = DockStyle.Fill;

			TabPage tabDetails = new TabPage("ℹ️ Детали выбранного события");
			tabDetails.BackColor = Ui.Backdrop;
			txtDetails = new TextBox();
			txtDetails.Dock = DockStyle.Fill;
			txtDetails.Multiline = true;
			txtDetails.ReadOnly = true;
			txtDetails.ScrollBars = ScrollBars.Vertical;
			txtDetails.BackColor = Ui.Surface;
			txtDetails.ForeColor = Ui.TextPrimary;
			txtDetails.Font = new Font("Consolas", 9.5f, FontStyle.Regular);
			txtDetails.BorderStyle = BorderStyle.None;
			tabDetails.Controls.Add(txtDetails);

			TabPage tabBanInfo = new TabPage("⚖️ Готовый вердикт бана (Atlantis 5.08)");
			tabBanInfo.BackColor = Ui.Backdrop;
			txtBanVerdict = new TextBox();
			txtBanVerdict.Dock = DockStyle.Fill;
			txtBanVerdict.Multiline = true;
			txtBanVerdict.ReadOnly = true;
			txtBanVerdict.ScrollBars = ScrollBars.Vertical;
			txtBanVerdict.BackColor = Ui.Surface;
			txtBanVerdict.ForeColor = Ui.AccentOrange;
			txtBanVerdict.Font = new Font("Consolas", 10f, FontStyle.Regular);
			txtBanVerdict.BorderStyle = BorderStyle.None;
			tabBanInfo.Controls.Add(txtBanVerdict);

			detailsTabControl.TabPages.Add(tabDetails);
			detailsTabControl.TabPages.Add(tabBanInfo);

			mainSplit.Panel2.Controls.Add(detailsTabControl);

			this.Controls.Add(mainSplit);
			this.Controls.Add(filterContainer);
			this.Controls.Add(kpiPanel);
			this.Controls.Add(topPanel);
			this.Controls.Add(bottomPanel);

			lvViolations.SelectedIndexChanged += delegate
			{
				if (lvViolations.SelectedItems.Count > 0)
				{
					EventLogTamperItem item = lvViolations.SelectedItems[0].Tag as EventLogTamperItem;
					ShowEventDetails(item);
				}
			};

			lvAllEvents.SelectedIndexChanged += delegate
			{
				if (lvAllEvents.SelectedItems.Count > 0)
				{
					EventLogTamperItem item = lvAllEvents.SelectedItems[0].Tag as EventLogTamperItem;
					ShowEventDetails(item);
				}
			};

			lvChannels.SelectedIndexChanged += delegate
			{
				if (lvChannels.SelectedItems.Count > 0)
				{
					EventLogChannelStatus ch = lvChannels.SelectedItems[0].Tag as EventLogChannelStatus;
					ShowChannelDetails(ch);
				}
			};

			UpdateFilterButtonStyles();
		}

		private void CreateFilterButton(EventLogTamperCategory cat, string text)
		{
			Button btn = new Button();
			btn.Text = text;
			btn.Tag = cat;
			btn.Font = Ui.FontBody(8.5f);
			btn.AutoSize = true;
			btn.Height = 28;
			btn.FlatStyle = FlatStyle.Flat;
			btn.FlatAppearance.BorderSize = 1;
			btn.FlatAppearance.BorderColor = Ui.Border;
			btn.BackColor = Ui.Backdrop;
			btn.ForeColor = Ui.TextMuted;
			btn.Click += delegate
			{
				currentFilter = (EventLogTamperCategory)btn.Tag;
				UpdateFilterButtonStyles();
				ApplyFilterAndSearch();
			};
			filterPanel.Controls.Add(btn);
			filterButtons[cat] = btn;
		}

		private void UpdateFilterButtonStyles()
		{
			foreach (KeyValuePair<EventLogTamperCategory, Button> kvp in filterButtons)
			{
				bool active = kvp.Key == currentFilter;
				kvp.Value.BackColor = active ? Ui.AccentTeal : Ui.Backdrop;
				kvp.Value.ForeColor = active ? Color.White : Ui.TextMuted;
				kvp.Value.FlatAppearance.BorderColor = active ? Ui.AccentTeal : Ui.Border;
			}
		}

		private DarkListView CreateDarkListView()
		{
			DarkListView lv = new DarkListView();
			lv.Dock = DockStyle.Fill;
			lv.View = View.Details;
			lv.FullRowSelect = true;
			lv.GridLines = true;
			lv.HeaderStyle = ColumnHeaderStyle.Nonclickable;

			lv.Columns.Add("Канал", 140);
			lv.Columns.Add("Event ID", 75);
			lv.Columns.Add("Время (Local)", 135);
			lv.Columns.Add("Правило", 95);
			lv.Columns.Add("Категория", 160);
			lv.Columns.Add("Вердикт", 220);
			lv.Columns.Add("Описание / Сводка", 350);

			return lv;
		}

		private DarkListView CreateChannelsListView()
		{
			DarkListView lv = new DarkListView();
			lv.Dock = DockStyle.Fill;
			lv.View = View.Details;
			lv.FullRowSelect = true;
			lv.GridLines = true;
			lv.HeaderStyle = ColumnHeaderStyle.Nonclickable;

			lv.Columns.Add("Имя канала", 280);
			lv.Columns.Add("Включен", 80);
			lv.Columns.Add("Записей", 90);
			lv.Columns.Add("Размер (КБ)", 110);
			lv.Columns.Add("Макс. размер (МБ)", 125);
			lv.Columns.Add("Статус целостности", 200);
			lv.Columns.Add("Подробности", 270);

			return lv;
		}

		private void PopulateInitialPlaceholders()
		{
			txtDetails.Text = "Выберите событие из таблицы выше для просмотра подробностей криминалистического анализа.";
			txtBanVerdict.Text = "Нажмите 'Сканировать заново (F5)' для проведения аудита журналов событий Windows.";
		}

		private void StartAsyncScan()
		{
			if (isScanning) return;
			isScanning = true;
			int gen = Interlocked.Increment(ref scanGeneration);

			lblScanStatus.Text = "Статус: Выполняется аудит каналов Event Log (1102, 104, 7036, 5001, 3079)...";
			lblScanStatus.ForeColor = Ui.AccentOrange;
			btnRefresh.Enabled = false;

			ThreadPool.QueueUserWorkItem(delegate
			{
				EventLogAntiTamperScanResult res = null;
				try
				{
					res = WindowsEventLogAntiTamperEngine.RunScan(true);
				}
				catch (Exception ex)
				{
					res = new EventLogAntiTamperScanResult();
					res.OverallVerdict = "Ошибка сканирования: " + ex.Message;
				}

				if (gen != scanGeneration) return;

				try
				{
					this.BeginInvoke((MethodInvoker)delegate
					{
						if (gen != scanGeneration || this.IsDisposed) return;
						isScanning = false;
						btnRefresh.Enabled = true;
						DisplayScanResults(res);
					});
				}
				catch { }
			});
		}

		private void DisplayScanResults(EventLogAntiTamperScanResult res)
		{
			lastResult = res;
			allEvents = res.Events != null ? new List<EventLogTamperItem>(res.Events) : new List<EventLogTamperItem>();
			channelStatuses = res.ChannelStatuses != null ? new List<EventLogChannelStatus>(res.ChannelStatuses) : new List<EventLogChannelStatus>();

			kpiTotalEvents.SetValue(res.TotalEventsAudited);
			kpiLogClears.SetValue(res.LogClearsCount);
			kpiServiceSabotage.SetValue(res.ServiceSabotageCount);
			kpiDefenderTamper.SetValue(res.DefenderTamperCount);
			kpiVerdict.SetValue(res.ViolationCount > 0 ? Math.Max(1, res.ViolationCount) : 0);

			lblScanStatus.Text = string.Format("Статус: Завершено за {0} мс  |  Аудировано {1} каналов, {2} событий",
				res.ScanDurationMs, res.ChannelsAudited, res.TotalEventsAudited);
			lblScanStatus.ForeColor = res.ViolationCount > 0 ? Ui.AccentRed : Ui.AccentGreen;

			PopulateChannelsList();
			ApplyFilterAndSearch();
			UpdateBanVerdictText(res);
		}

		private void PopulateChannelsList()
		{
			lvChannels.BeginUpdate();
			lvChannels.Items.Clear();

			for (int i = 0; i < channelStatuses.Count; i++)
			{
				EventLogChannelStatus ch = channelStatuses[i];
				ListViewItem lvi = new ListViewItem(ch.ChannelName);
				lvi.SubItems.Add(ch.IsEnabled ? "Да" : "НЕТ");
				lvi.SubItems.Add(ch.RecordCount >= 0 ? ch.RecordCount.ToString() : "N/A");
				lvi.SubItems.Add(ch.FileSizeBytes > 0 ? (ch.FileSizeBytes / 1024).ToString("N0") : "0");
				lvi.SubItems.Add(ch.MaxSizeBytes > 0 ? (ch.MaxSizeBytes / (1024 * 1024)).ToString() : "N/A");
				lvi.SubItems.Add(ch.IsTampered ? "⚠️ Саботаж / Сброс" : "Норма");
				lvi.SubItems.Add(ch.StatusText);
				lvi.Tag = ch;

				if (ch.IsTampered)
				{
					lvi.ForeColor = Ui.AccentRed;
				}
				else if (!ch.IsEnabled)
				{
					lvi.ForeColor = Ui.AccentOrange;
				}

				lvChannels.Items.Add(lvi);
			}

			lvChannels.EndUpdate();
		}

		private void ApplyFilterAndSearch()
		{
			if (lastResult == null) return;

			string search = txtSearch != null ? txtSearch.Text.Trim().ToLowerInvariant() : "";

			List<EventLogTamperItem> filteredViolations = new List<EventLogTamperItem>();
			List<EventLogTamperItem> filteredAll = new List<EventLogTamperItem>();

			for (int i = 0; i < allEvents.Count; i++)
			{
				EventLogTamperItem ev = allEvents[i];

				if (!showAllRecordsActive && !ev.IsViolation)
				{
					continue;
				}

				if (currentFilter != EventLogTamperCategory.All && ev.Category != currentFilter)
				{
					continue;
				}

				if (!string.IsNullOrEmpty(search))
				{
					bool match = (ev.Channel != null && ev.Channel.ToLowerInvariant().Contains(search))
						|| (ev.Summary != null && ev.Summary.ToLowerInvariant().Contains(search))
						|| (ev.Verdict != null && ev.Verdict.ToLowerInvariant().Contains(search))
						|| (ev.FullMessage != null && ev.FullMessage.ToLowerInvariant().Contains(search))
						|| ev.EventId.ToString().Contains(search);

					if (!match) continue;
				}

				filteredAll.Add(ev);
				if (ev.IsViolation)
				{
					filteredViolations.Add(ev);
				}
			}

			PopulateEventsListView(lvViolations, filteredViolations);
			PopulateEventsListView(lvAllEvents, filteredAll);

			tabViolations.Text = string.Format("🚨 Нарушения и саботаж ({0})", filteredViolations.Count);
			tabAllEvents.Text = string.Format("📋 Все события аудита ({0})", filteredAll.Count);
		}

		private void PopulateEventsListView(DarkListView lv, List<EventLogTamperItem> items)
		{
			lv.BeginUpdate();
			lv.Items.Clear();

			for (int i = 0; i < items.Count; i++)
			{
				EventLogTamperItem ev = items[i];
				ListViewItem lvi = new ListViewItem(ev.Channel);
				lvi.SubItems.Add(ev.EventId.ToString());
				lvi.SubItems.Add(ev.TimeCreatedUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss"));
				lvi.SubItems.Add(ev.RuleViolation);
				lvi.SubItems.Add(GetCategoryDisplayName(ev.Category));
				lvi.SubItems.Add(ev.Verdict);
				lvi.SubItems.Add(ev.Summary);
				lvi.Tag = ev;

				if (ev.IsViolation)
				{
					lvi.ForeColor = Ui.AccentRed;
				}
				else if (ev.Severity == CheckSeverity.Warning)
				{
					lvi.ForeColor = Ui.AccentOrange;
				}
				else
				{
					lvi.ForeColor = Ui.TextMuted;
				}

				lv.Items.Add(lvi);
			}

			lv.EndUpdate();
		}

		private string GetCategoryDisplayName(EventLogTamperCategory cat)
		{
			switch (cat)
			{
				case EventLogTamperCategory.LogCleared1102Or104:
					return "Очистка журнала (1102/104)";
				case EventLogTamperCategory.ServiceSabotage7036Or7040:
					return "Саботаж служб (7036/7040)";
				case EventLogTamperCategory.DefenderExclusionOrDisable:
					return "Защита Defender (5001/5007)";
				case EventLogTamperCategory.TimeChange4616:
					return "Смена времени (4616)";
				case EventLogTamperCategory.ChannelDisabledOrShrunk:
					return "Канал отключён / урезан";
				default:
					return "Аудит";
			}
		}

		private void ShowEventDetails(EventLogTamperItem ev)
		{
			if (ev == null) return;

			StringBuilder sb = new StringBuilder();
			sb.AppendLine("================================================================================");
			sb.AppendLine(string.Format("ЖУРНАЛ: {0}  |  EVENT ID: {1}  |  ВРЕМЯ: {2}", ev.Channel, ev.EventId, ev.TimeCreatedUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss")));
			sb.AppendLine(string.Format("КАТЕГОРИЯ: {0}  |  ПРАВИЛО: {1}  |  НАРУШЕНИЕ: {2}", GetCategoryDisplayName(ev.Category), ev.RuleViolation, ev.IsViolation ? "ДА (5.08)" : "НЕТ"));
			sb.AppendLine(string.Format("ИСТОЧНИК: {0}", ev.ProviderName));
			sb.AppendLine("================================================================================");
			sb.AppendLine();
			sb.AppendLine(string.Format("КРАТКИЙ ВЕРДИКТ:\r\n{0}", ev.Verdict));
			sb.AppendLine();
			sb.AppendLine(string.Format("СВОДКА:\r\n{0}", ev.Summary));
			sb.AppendLine();
			sb.AppendLine("ПОЛНЫЙ ТЕКСТ СОБЫТИЯ:");
			sb.AppendLine(ev.FullMessage);

			txtDetails.Text = sb.ToString();
		}

		private void ShowChannelDetails(EventLogChannelStatus ch)
		{
			if (ch == null) return;

			StringBuilder sb = new StringBuilder();
			sb.AppendLine("================================================================================");
			sb.AppendLine(string.Format("КАНАЛ EVENT LOG: {0}", ch.ChannelName));
			sb.AppendLine("================================================================================");
			sb.AppendLine(string.Format("Включен: {0}", ch.IsEnabled ? "Да" : "НЕТ (ОТКЛЮЧЕН)"));
			sb.AppendLine(string.Format("Количество записей: {0}", ch.RecordCount >= 0 ? ch.RecordCount.ToString("N0") : "Недоступно"));
			sb.AppendLine(string.Format("Текущий размер файла: {0} байт ({1} КБ)", ch.FileSizeBytes, (ch.FileSizeBytes / 1024).ToString("N0")));
			sb.AppendLine(string.Format("Максимальный размер: {0} байт ({1} МБ)", ch.MaxSizeBytes, (ch.MaxSizeBytes / (1024 * 1024)).ToString()));
			sb.AppendLine(string.Format("Саботаж / Сброс: {0}", ch.IsTampered ? "ОБНАРУЖЕН (Нарушение 5.08)" : "Не обнаружен"));
			sb.AppendLine();
			sb.AppendLine(string.Format("Статус: {0}", ch.StatusText));

			txtDetails.Text = sb.ToString();
		}

		private void UpdateBanVerdictText(EventLogAntiTamperScanResult res)
		{
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("================================================================================");
			sb.AppendLine(string.Format("КРИМИНАЛИСТИЧЕСКИЙ ВЕРДИКТ (ПРАВИЛО 5.08) — ИГРОК: {0}", targetPlayer));
			sb.AppendLine(string.Format("ДАТА И ВРЕМЯ ПРОВЕРКИ: {0}", DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss")));
			sb.AppendLine("================================================================================");
			sb.AppendLine();

			if (res.ViolationCount > 0)
			{
				sb.AppendLine(string.Format("🚨 ВЕРДИКТ: БАН (ПРАВИЛО 5.08 — ОТКАЗ / СОКРЫТИЕ / ОЧИСТКА СЛЕДОВ)"));
				sb.AppendLine(string.Format("Всего нарушений саботажа: {0}", res.ViolationCount));
				sb.AppendLine(string.Format("  - Факты очистки логов (Event 1102/104): {0}", res.LogClearsCount));
				sb.AppendLine(string.Format("  - Саботаж системных служб (Event 7036/7040): {0}", res.ServiceSabotageCount));
				sb.AppendLine(string.Format("  - Отключение/исключения Defender (5001/5007): {0}", res.DefenderTamperCount));
				sb.AppendLine();
				sb.AppendLine("ДЕТАЛИЗАЦИЯ ВЫЯВЛЕННЫХ ИНЦИДЕНТОВ:");

				int count = 0;
				for (int i = 0; i < res.Events.Count && count < 25; i++)
				{
					EventLogTamperItem ev = res.Events[i];
					if (ev.IsViolation)
					{
						count++;
						sb.AppendLine(string.Format("  {0}. [{1} / ID {2}] {3} — {4}",
							count,
							ev.Channel,
							ev.EventId,
							ev.TimeCreatedUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss"),
							ev.Verdict));
					}
				}
			}
			else
			{
				sb.AppendLine("🟢 ВЕРДИКТ: ЧИСТО (СЛЕДОВ САБОТАЖА И ОЧИСТКИ EVENT LOG НЕ ОБНАРУЖЕНО)");
				sb.AppendLine("Все ключевые каналы логирования (Security, System, Defender, NTFS) активны.");
				sb.AppendLine(string.Format("Проверено {0} каналов, {1} критических событий.", res.ChannelsAudited, res.TotalEventsAudited));
			}

			txtBanVerdict.Text = sb.ToString();
		}

		private void CopyBanVerdictToClipboard()
		{
			try
			{
				if (!string.IsNullOrEmpty(txtBanVerdict.Text))
				{
					Clipboard.SetText(txtBanVerdict.Text);
					MessageBox.Show("Готовый вердикт бана скопирован в буфер обмена!", "Готово", MessageBoxButtons.OK, MessageBoxIcon.Information);
				}
			}
			catch (Exception ex)
			{
				MessageBox.Show("Не удалось скопировать в буфер: " + ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
			}
		}

		private void ExportHtmlReport()
		{
			if (lastResult == null)
			{
				MessageBox.Show("Сначала выполните сканирование!", "Экспорт", MessageBoxButtons.OK, MessageBoxIcon.Warning);
				return;
			}

			SaveFileDialog sfd = new SaveFileDialog();
			sfd.Filter = "HTML Files (*.html)|*.html";
			sfd.FileName = string.Format("EventLog_AntiTamper_{0}_{1}.html", targetPlayer, DateTime.Now.ToString("yyyyMMdd_HHmmss"));

			if (sfd.ShowDialog() == DialogResult.OK)
			{
				try
				{
					StringBuilder sb = new StringBuilder();
					sb.AppendLine("<!DOCTYPE html><html><head><meta charset='utf-8'/><title>Event Log Anti-Tamper Report</title>");
					sb.AppendLine("<style>");
					sb.AppendLine("body { font-family: 'Segoe UI', Tahoma, sans-serif; background: #18191c; color: #dcddde; margin: 20px; }");
					sb.AppendLine("h1 { color: #00bcd4; } h2 { color: #f04747; } table { width: 100%; border-collapse: collapse; margin-top: 15px; }");
					sb.AppendLine("th, td { border: 1px solid #2f3136; padding: 8px 12px; text-align: left; }");
					sb.AppendLine("th { background: #202225; color: #b9bbbe; } tr:nth-child(even) { background: #2f3136; }");
					sb.AppendLine(".violation { color: #f04747; font-weight: bold; }");
					sb.AppendLine("</style></head><body>");

					sb.AppendLine(string.Format("<h1>Отчёт аудита Event Log Anti-Tamper (Tool 100) — Игрок: {0}</h1>", targetPlayer));
					sb.AppendLine(string.Format("<p>Дата проверки: {0}  |  Вердикт: <b>{1}</b></p>", DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss"), lastResult.OverallVerdict));

					sb.AppendLine("<h2>Выявленные нарушения и саботаж (5.08)</h2>");
					sb.AppendLine("<table><tr><th>Канал</th><th>ID</th><th>Время</th><th>Правило</th><th>Вердикт</th><th>Описание</th></tr>");

					for (int i = 0; i < lastResult.Events.Count; i++)
					{
						EventLogTamperItem ev = lastResult.Events[i];
						if (ev.IsViolation)
						{
							sb.AppendLine(string.Format("<tr class='violation'><td>{0}</td><td>{1}</td><td>{2}</td><td>{3}</td><td>{4}</td><td>{5}</td></tr>",
								ev.Channel, ev.EventId, ev.TimeCreatedUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss"), ev.RuleViolation, ev.Verdict, ev.Summary));
						}
					}
					sb.AppendLine("</table></body></html>");

					File.WriteAllText(sfd.FileName, sb.ToString(), Encoding.UTF8);
					MessageBox.Show("HTML-отчёт успешно сохранён:\n" + sfd.FileName, "Экспорт завершён", MessageBoxButtons.OK, MessageBoxIcon.Information);
				}
				catch (Exception ex)
				{
					MessageBox.Show("Ошибка при экспорте HTML: " + ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
				}
			}
		}
	}
}
