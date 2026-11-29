using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MCCheatChecker
{
	public class DefenderThreatHistoryViewerForm : Form
	{
		private string targetPlayer;
		private DefenderThreatScanResult lastResult;
		private List<DefenderThreatItem> allThreats = new List<DefenderThreatItem>();
		private DefenderThreatCategory currentFilter = DefenderThreatCategory.All;
		private int scanGeneration = 0;
		private bool isScanning = false;

		private Label lblTitle;
		private Label lblSubtitle;
		private Label lblScanStatus;
		private DarkTextBox txtSearch;

		private KpiCard kpiTotalThreats;
		private KpiCard kpiCheatDetections;
		private KpiCard kpiViolations;
		private KpiCard kpiFilesScanned;
		private KpiCard kpiSmartScreen;

		private DarkButton btnFilterAll;
		private DarkButton btnFilterCheatDetection;
		private DarkButton btnFilterQuarantine;
		private DarkButton btnFilterMpLog;
		private DarkButton btnFilterSmartScreen;

		private DarkTabView tabMain;
		private DarkListView lvViolations;
		private DarkListView lvAllThreats;
		private DarkListView lvSources;

		private DarkTabView tabDetails;
		private DarkTextBoxMultiline txtDetail;
		private DarkTextBoxMultiline txtBanGuide;

		private DarkButton btnRescan;
		private DarkButton btnExportHtml;
		private DarkButton btnCopyBan;
		private DarkButton btnClose;

		public DefenderThreatHistoryViewerForm() : this("")
		{
		}

		public DefenderThreatHistoryViewerForm(string playerName)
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
			this.Text = "🛡 История угроз Windows Defender, MPLog и SmartScreen (Tool 101 / Step 98) — MCCheatChecker";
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
			lblTitle.Text = "ФОРЕЗИКА ИСТОРИИ УГРОЗ WINDOWS DEFENDER, QUARANTINE, MPLOG И SMARTSCREEN (5.01 / 5.08)";
			lblTitle.Font = Ui.FontTitle(12f, true);
			lblTitle.ForeColor = Ui.AccentTeal;
			lblTitle.AutoSize = true;
			lblTitle.Location = new Point(16, 10);
			pnlHeader.Controls.Add(lblTitle);

			lblSubtitle = new Label();
			lblSubtitle.Text = string.Format("Игрок: {0} | Разбор DetectionHistory, MPLog-*.log, WMI MSFT_MpThreatDetection и политик SmartScreen", targetPlayer);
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

			kpiTotalThreats = new KpiCard("ВСЕГО ЗАПИСЕЙ", Ui.AccentTeal, "События Defender и MPLog");
			kpiTotalThreats.Size = new Size(258, 68);
			kpiTotalThreats.Location = new Point(12, 8);
			kpiTotalThreats.Click += delegate { SetFilter(DefenderThreatCategory.All); };

			kpiCheatDetections = new KpiCard("ДЕТЕКТЫ ЧИТОВ", Ui.AccentRed, "Совпадения с чит-базой");
			kpiCheatDetections.Size = new Size(258, 68);
			kpiCheatDetections.Location = new Point(280, 8);
			kpiCheatDetections.Click += delegate { SetFilter(DefenderThreatCategory.CheatDetection); };

			kpiViolations = new KpiCard("НАРУШЕНИЙ 5.01/5.08", Ui.AccentOrange, "Подтверждённые инциденты");
			kpiViolations.Size = new Size(258, 68);
			kpiViolations.Location = new Point(548, 8);
			kpiViolations.Click += delegate { SetFilter(DefenderThreatCategory.All); };

			kpiFilesScanned = new KpiCard("ФАЙЛОВ ИСТОРИИ", Ui.AccentTeal, "DetectionHistory + MPLog + Quarantine");
			kpiFilesScanned.Size = new Size(258, 68);
			kpiFilesScanned.Location = new Point(816, 8);
			kpiFilesScanned.Click += delegate { if (tabMain != null) tabMain.SelectedIndex = 2; };

			kpiSmartScreen = new KpiCard("SMARTSCREEN ОТКЛ.", Ui.AccentGreen, "Аудит AppRep / SmartScreen");
			kpiSmartScreen.Size = new Size(262, 68);
			kpiSmartScreen.Location = new Point(1084, 8);
			kpiSmartScreen.Click += delegate { SetFilter(DefenderThreatCategory.SmartScreenDisabled); };

			pnlKpis.Controls.Add(kpiTotalThreats);
			pnlKpis.Controls.Add(kpiCheatDetections);
			pnlKpis.Controls.Add(kpiViolations);
			pnlKpis.Controls.Add(kpiFilesScanned);
			pnlKpis.Controls.Add(kpiSmartScreen);

			// Filter & Search Panel (5 Filter Buttons)
			Panel pnlFilters = new Panel();
			pnlFilters.Dock = DockStyle.Top;
			pnlFilters.Height = 82;
			pnlFilters.BackColor = Ui.Surface;
			pnlFilters.Padding = new Padding(12, 8, 12, 8);

			btnFilterAll = CreateFilterButton("Все (0)", 12, 8, 115, delegate { SetFilter(DefenderThreatCategory.All); });
			btnFilterAll.AccentStyle = true;
			btnFilterCheatDetection = CreateFilterButton("🚨 Детекты читов (0)", 133, 8, 210, delegate { SetFilter(DefenderThreatCategory.CheatDetection); });
			btnFilterQuarantine = CreateFilterButton("🗑 Карантин / Удалённые (0)", 349, 8, 240, delegate { SetFilter(DefenderThreatCategory.QuarantineOrDeleted); });
			btnFilterMpLog = CreateFilterButton("📜 MPLog (0)", 595, 8, 165, delegate { SetFilter(DefenderThreatCategory.MpLogHit); });
			btnFilterSmartScreen = CreateFilterButton("🛡 SmartScreen (0)", 766, 8, 195, delegate { SetFilter(DefenderThreatCategory.SmartScreenDisabled); });

			Label lblSearch = new Label();
			lblSearch.Text = "🔍 Поиск (угроза, путь, источник, чит):";
			lblSearch.AutoSize = true;
			lblSearch.ForeColor = Ui.TextSecondary;
			lblSearch.Location = new Point(12, 50);

			txtSearch = new DarkTextBox();
			txtSearch.Size = new Size(320, 24);
			txtSearch.Location = new Point(285, 47);
			txtSearch.TextChanged += delegate { ApplyFiltersAndRender(); };

			lblScanStatus = new Label();
			lblScanStatus.Text = "Ожидание анализа журналов Windows Defender...";
			lblScanStatus.AutoSize = true;
			lblScanStatus.ForeColor = Ui.AccentTeal;
			lblScanStatus.Location = new Point(620, 50);

			pnlFilters.Controls.Add(btnFilterAll);
			pnlFilters.Controls.Add(btnFilterCheatDetection);
			pnlFilters.Controls.Add(btnFilterQuarantine);
			pnlFilters.Controls.Add(btnFilterMpLog);
			pnlFilters.Controls.Add(btnFilterSmartScreen);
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
			lvViolations.Columns.Add("Источник", 160);
			lvViolations.Columns.Add("Категория", 170);
			lvViolations.Columns.Add("Угроза / Запись", 220);
			lvViolations.Columns.Add("Путь к файлу", 310);
			lvViolations.Columns.Add("Чит-маркер", 125);
			lvViolations.Columns.Add("Время (UTC)", 130);
			lvViolations.Columns.Add("Правило", 65);
			lvViolations.Columns.Add("Вердикт", 210);
			lvViolations.SelectedIndexChanged += delegate { UpdateSelectedDetail(lvViolations); };

			lvAllThreats = CreateListView();
			lvAllThreats.Columns.Add("#", 40);
			lvAllThreats.Columns.Add("Источник", 155);
			lvAllThreats.Columns.Add("Категория", 165);
			lvAllThreats.Columns.Add("Угроза / Событие", 225);
			lvAllThreats.Columns.Add("Путь", 300);
			lvAllThreats.Columns.Add("Статус", 145);
			lvAllThreats.Columns.Add("Время (UTC)", 130);
			lvAllThreats.Columns.Add("Вердикт", 215);
			lvAllThreats.SelectedIndexChanged += delegate { UpdateSelectedDetail(lvAllThreats); };

			lvSources = CreateListView();
			lvSources.Columns.Add("#", 40);
			lvSources.Columns.Add("Подсистема Windows Defender / SmartScreen", 350);
			lvSources.Columns.Add("Значение", 460);
			lvSources.Columns.Add("Статус", 450);

			tabMain.AddPage("Нарушения и читы (5.01 / 5.08)", lvViolations);
			tabMain.AddPage("Все записи Defender / MPLog", lvAllThreats);
			tabMain.AddPage("Состояние источников и SmartScreen", lvSources);
			splitMain.Panel1.Controls.Add(tabMain);

			// Bottom Detail Tabs
			tabDetails = new DarkTabView();
			tabDetails.Dock = DockStyle.Fill;

			txtDetail = new DarkTextBoxMultiline();
			txtDetail.Dock = DockStyle.Fill;
			txtDetail.ReadOnly = true;

			txtBanGuide = new DarkTextBoxMultiline();
			txtBanGuide.Dock = DockStyle.Fill;
			txtBanGuide.ReadOnly = true;

			tabDetails.AddPage("Детали детекта и путь артефакта", txtDetail);
			tabDetails.AddPage("Вердикт 5.01 / 5.08 (Defender History) и Команда бана", txtBanGuide);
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
			txtDetail.Text = "Выполняется форензика DetectionHistory, Quarantine, MPLog-*.log, WMI Defender и SmartScreen...";
			txtBanGuide.Text = BuildBanSummaryText();
		}

		private void SetFilter(DefenderThreatCategory cat)
		{
			currentFilter = cat;
			btnFilterAll.AccentStyle = (cat == DefenderThreatCategory.All);
			btnFilterCheatDetection.AccentStyle = (cat == DefenderThreatCategory.CheatDetection);
			btnFilterQuarantine.AccentStyle = (cat == DefenderThreatCategory.QuarantineOrDeleted);
			btnFilterMpLog.AccentStyle = (cat == DefenderThreatCategory.MpLogHit);
			btnFilterSmartScreen.AccentStyle = (cat == DefenderThreatCategory.SmartScreenDisabled);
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
				lblScanStatus.ForeColor = Ui.AccentOrange;
				lblScanStatus.Text = "⏳ Чтение DetectionHistory, MPLog и WMI MSFT_MpThreatDetection...";
			}

			ThreadPool.QueueUserWorkItem(delegate
			{
				DefenderThreatScanResult res = null;
				string err = null;
				try
				{
					res = DefenderThreatHistoryForensicsEngine.RunScan(true);
				}
				catch (Exception ex)
				{
					err = ex.Message;
				}

				if (this.IsDisposed || this.Disposing || !this.IsHandleCreated) return;
				try
				{
					this.BeginInvoke((Action)delegate
					{
						if (this.IsDisposed || this.Disposing || activeGen != scanGeneration) return;
						isScanning = false;
						if (btnRescan != null)
						{
							btnRescan.Enabled = true;
							btnRescan.Text = "🔄 Сканировать (F5)";
						}
						if (!string.IsNullOrEmpty(err) || res == null)
						{
							lblScanStatus.ForeColor = Ui.AccentRed;
							lblScanStatus.Text = "❌ Ошибка сканирования: " + (err ?? "нет данных");
							return;
						}

						lastResult = res;
						allThreats = res.Threats ?? new List<DefenderThreatItem>();
						UpdateKpisAndButtons(res);
						RenderSourcesTab(res);
						ApplyFiltersAndRender();
						txtBanGuide.Text = BuildBanSummaryText();
					});
				}
				catch
				{
				}
			});
		}

		private void UpdateKpisAndButtons(DefenderThreatScanResult res)
		{
			int cCheat = 0, cQuar = 0, cMp = 0, cSmart = 0;
			for (int i = 0; i < allThreats.Count; i++)
			{
				DefenderThreatItem t = allThreats[i];
				if (t.Category == DefenderThreatCategory.CheatDetection) cCheat++;
				else if (t.Category == DefenderThreatCategory.QuarantineOrDeleted) cQuar++;
				else if (t.Category == DefenderThreatCategory.MpLogHit) cMp++;
				else if (t.Category == DefenderThreatCategory.SmartScreenDisabled) cSmart++;
			}

			kpiTotalThreats.SetValue(allThreats.Count);
			kpiCheatDetections.SetValue(res.CheatDetectionsCount);
			kpiViolations.SetValue(res.ViolationCount);
			kpiFilesScanned.SetValue(res.DetectionHistoryFilesScanned + res.MpLogFilesScanned + res.QuarantineFilesScanned);
			kpiSmartScreen.SetValue(res.SmartScreenDisabled ? 1 : 0);

			btnFilterAll.Text = string.Format("Все ({0})", allThreats.Count);
			btnFilterCheatDetection.Text = string.Format("🚨 Детекты читов ({0})", cCheat);
			btnFilterQuarantine.Text = string.Format("🗑 Карантин / Удалённые ({0})", cQuar);
			btnFilterMpLog.Text = string.Format("📜 MPLog ({0})", cMp);
			btnFilterSmartScreen.Text = string.Format("🛡 SmartScreen ({0})", cSmart);

			if (res.ViolationCount > 0)
			{
				lblScanStatus.ForeColor = Ui.AccentRed;
				lblScanStatus.Text = string.Format("🚨 {0} | {1} мс", res.OverallVerdict, res.ScanDurationMs);
			}
			else
			{
				lblScanStatus.ForeColor = Ui.AccentGreen;
				lblScanStatus.Text = string.Format("✅ Чисто: записей {0}, SmartScreen={1} | {2} мс",
					allThreats.Count, res.SmartScreenStatusText, res.ScanDurationMs);
			}
		}

		private void RenderSourcesTab(DefenderThreatScanResult res)
		{
			lvSources.BeginUpdate();
			lvSources.Items.Clear();

			AddSourceRow(1, "Файлы DetectionHistory", res.DetectionHistoryFilesScanned.ToString(),
				res.DetectionHistoryFilesScanned > 0 ? "Просканированы бинарные отчёты" : "Файлы отсутствуют / доступ ограничен", Ui.TextPrimary);
			AddSourceRow(2, "Файлы MPLog-*.log", res.MpLogFilesScanned.ToString(),
				res.MpLogFilesScanned > 0 ? "Проверены журналы поддержки Defender" : "Логи не найдены", Ui.TextPrimary);
			AddSourceRow(3, "Файлы Quarantine", res.QuarantineFilesScanned.ToString(),
				res.QuarantineFilesScanned > 0 ? "Проиндексирован карантин Defender" : "Карантин пуст / ограничен", Ui.TextPrimary);
			AddSourceRow(4, "WMI root\\Microsoft\\Windows\\Defender", res.WmiDefenderAccessible ? "Доступен" : "Недоступен (UAC / отключён)",
				res.WmiDefenderAccessible ? "MSFT_MpThreatDetection опрошен" : "Используется файловый парсинг DetectionHistory/MPLog",
				res.WmiDefenderAccessible ? Ui.AccentGreen : Ui.AccentOrange);
			AddSourceRow(5, "Windows SmartScreen / AppRep", res.SmartScreenStatusText,
				res.SmartScreenDisabled ? "Отключён (требует внимания модератора)" : "Штатная защита включена",
				res.SmartScreenDisabled ? Ui.AccentOrange : Ui.AccentGreen);
			AddSourceRow(6, "Итоговый вердикт (5.01 / 5.08)", res.OverallVerdict,
				string.Format("Нарушений: {0}, чит-детектов: {1}", res.ViolationCount, res.CheatDetectionsCount),
				res.ViolationCount > 0 ? Ui.AccentRed : Ui.AccentGreen);

			lvSources.EndUpdate();
		}

		private void AddSourceRow(int idx, string name, string value, string status, Color color)
		{
			ListViewItem lvi = new ListViewItem(idx.ToString());
			lvi.SubItems.Add(name);
			lvi.SubItems.Add(value);
			lvi.SubItems.Add(status);
			lvi.ForeColor = color;
			lvSources.Items.Add(lvi);
		}

		private void ApplyFiltersAndRender()
		{
			string query = (txtSearch != null ? txtSearch.Text : "").Trim().ToLowerInvariant();
			List<DefenderThreatItem> filtered = new List<DefenderThreatItem>();

			for (int i = 0; i < allThreats.Count; i++)
			{
				DefenderThreatItem t = allThreats[i];
				if (currentFilter != DefenderThreatCategory.All && t.Category != currentFilter) continue;
				if (!string.IsNullOrEmpty(query))
				{
					string hay = ((t.Source ?? "") + " " + (t.ThreatName ?? "") + " " + (t.FilePath ?? "") + " " +
						(t.MatchedCheat ?? "") + " " + (t.ActionStatus ?? "") + " " + (t.Verdict ?? "")).ToLowerInvariant();
					if (!hay.Contains(query)) continue;
				}
				filtered.Add(t);
			}

			lvViolations.BeginUpdate();
			lvViolations.Items.Clear();
			int vIdx = 1;
			for (int i = 0; i < filtered.Count; i++)
			{
				DefenderThreatItem t = filtered[i];
				if (!t.IsViolation && t.Severity == CheckSeverity.Info) continue;

				ListViewItem lvi = new ListViewItem(vIdx.ToString());
				lvi.SubItems.Add(t.Source);
				lvi.SubItems.Add(FormatCategory(t.Category));
				lvi.SubItems.Add(t.ThreatName);
				lvi.SubItems.Add(t.FilePath);
				lvi.SubItems.Add(t.MatchedCheat);
				lvi.SubItems.Add(t.DetectedTimeUtc > DateTime.MinValue ? t.DetectedTimeUtc.ToString("yyyy-MM-dd HH:mm") : "-");
				lvi.SubItems.Add(t.RuleViolation);
				lvi.SubItems.Add(t.Verdict);
				lvi.Tag = t;
				lvi.ForeColor = t.IsViolation ? Ui.AccentRed : Ui.AccentOrange;
				lvViolations.Items.Add(lvi);
				vIdx++;
			}
			lvViolations.EndUpdate();

			lvAllThreats.BeginUpdate();
			lvAllThreats.Items.Clear();
			for (int i = 0; i < filtered.Count && i < 1500; i++)
			{
				DefenderThreatItem t = filtered[i];
				ListViewItem lvi = new ListViewItem((i + 1).ToString());
				lvi.SubItems.Add(t.Source);
				lvi.SubItems.Add(FormatCategory(t.Category));
				lvi.SubItems.Add(t.ThreatName);
				lvi.SubItems.Add(t.FilePath);
				lvi.SubItems.Add(t.ActionStatus);
				lvi.SubItems.Add(t.DetectedTimeUtc > DateTime.MinValue ? t.DetectedTimeUtc.ToString("yyyy-MM-dd HH:mm") : "-");
				lvi.SubItems.Add(t.Verdict);
				lvi.Tag = t;
				lvi.ForeColor = t.IsViolation ? Ui.AccentRed : (t.Severity == CheckSeverity.Warning ? Ui.AccentOrange : Ui.TextPrimary);
				lvAllThreats.Items.Add(lvi);
			}
			lvAllThreats.EndUpdate();
		}

		private void UpdateSelectedDetail(DarkListView lv)
		{
			if (lv.SelectedItems.Count == 0) return;
			DefenderThreatItem t = lv.SelectedItems[0].Tag as DefenderThreatItem;
			if (t == null) return;

			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== ЗАПИСЬ ИСТОРИИ WINDOWS DEFENDER ===");
			sb.AppendLine("Источник: " + t.Source);
			sb.AppendLine("Категория: " + FormatCategory(t.Category));
			sb.AppendLine("Угроза: " + t.ThreatName);
			sb.AppendLine("Путь к файлу: " + t.FilePath);
			sb.AppendLine("Время (UTC): " + (t.DetectedTimeUtc > DateTime.MinValue ? t.DetectedTimeUtc.ToString("yyyy-MM-dd HH:mm:ss") : "-"));
			sb.AppendLine("Статус действия: " + t.ActionStatus);
			sb.AppendLine("Совпадение чита: " + (string.IsNullOrEmpty(t.MatchedCheat) ? "нет" : t.MatchedCheat));
			sb.AppendLine("Правило: " + (string.IsNullOrEmpty(t.RuleViolation) ? "-" : t.RuleViolation));
			sb.AppendLine("Вердикт: " + t.Verdict);
			txtDetail.Text = sb.ToString();
		}

		private static string FormatCategory(DefenderThreatCategory cat)
		{
			switch (cat)
			{
				case DefenderThreatCategory.CheatDetection: return "Детект чита";
				case DefenderThreatCategory.QuarantineOrDeleted: return "Карантин / Удалён";
				case DefenderThreatCategory.MpLogHit: return "MPLog";
				case DefenderThreatCategory.SmartScreenDisabled: return "SmartScreen отключён";
				default: return "Все";
			}
		}

		private string BuildBanSummaryText()
		{
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("АНАЛИТИКА НАРУШЕНИЙ ПО ПРАВИЛАМ ATLANTIS CPVP (5.01 / 5.08):");
			sb.AppendLine("----------------------------------------------------------------");
			if (lastResult == null)
			{
				sb.AppendLine(isScanning ? "Сканирование выполняется..." : "Данные ещё не загружены.");
				return sb.ToString();
			}

			sb.AppendLine("Игрок: " + targetPlayer);
			sb.AppendLine("Вердикт: " + lastResult.OverallVerdict);
			sb.AppendLine("SmartScreen: " + lastResult.SmartScreenStatusText);
			sb.AppendLine();

			if (lastResult.ViolationCount == 0)
			{
				sb.AppendLine("✅ Нарушений по DetectionHistory / MPLog / WMI Defender не обнаружено.");
				sb.AppendLine("Оснований для бана по 5.01 / 5.08 нет.");
			}
			else
			{
				string rule = "5.01";
				int listed = 0;
				for (int i = 0; i < allThreats.Count; i++)
				{
					DefenderThreatItem t = allThreats[i];
					if (!t.IsViolation) continue;
					if (t.RuleViolation == "5.08") rule = "5.08";
					if (listed < 15)
					{
						sb.AppendLine(string.Format("• [{0}] ({1}) {2} -> {3}",
							t.RuleViolation, t.Source, t.MatchedCheat, string.IsNullOrEmpty(t.FilePath) ? t.ThreatName : t.FilePath));
						listed++;
					}
				}
				sb.AppendLine();
				sb.AppendLine("Рекомендуемая команда бана:");
				sb.AppendLine(string.Format("/ban {0} 30d {1} Чит-артефакт в истории Windows Defender", targetPlayer, rule));
			}
			return sb.ToString();
		}

		private void CopyBanCommand()
		{
			string rule = "5.01";
			if (lastResult != null && lastResult.ViolationCount > 0)
			{
				for (int i = 0; i < allThreats.Count; i++)
				{
					if (allThreats[i].IsViolation && allThreats[i].RuleViolation == "5.08")
					{
						rule = "5.08";
						break;
					}
				}
			}
			string cmd = (lastResult != null && lastResult.ViolationCount > 0)
				? string.Format("/ban {0} 30d {1} Чит-артефакт в истории Windows Defender", targetPlayer, rule)
				: string.Format("Проверка Defender Threat History для {0}: нарушений не обнаружено.", targetPlayer);
			try
			{
				Clipboard.SetText(cmd);
				lblScanStatus.ForeColor = Ui.AccentTeal;
				lblScanStatus.Text = "📋 Скопировано: " + cmd;
			}
			catch
			{
			}
		}

		private void ExportHtmlReport()
		{
			if (lastResult == null) return;
			using (SaveFileDialog sfd = new SaveFileDialog())
			{
				sfd.Filter = "HTML Report (*.html)|*.html";
				sfd.FileName = string.Format("DefenderThreatHistory_{0}_{1:yyyyMMdd_HHmmss}.html", targetPlayer, DateTime.Now);
				if (sfd.ShowDialog() != DialogResult.OK) return;

				StringBuilder html = new StringBuilder();
				html.AppendLine("<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>Defender Threat History Report</title>");
				html.AppendLine("<style>body{background:#0f1419;color:#e6edf3;font-family:Segoe UI,sans-serif;padding:24px;}table{width:100%;border-collapse:collapse;margin-top:16px;}th,td{border:1px solid #30363d;padding:8px;text-align:left;font-size:13px;}th{background:#161b22;}.bad{color:#ff6b6b;font-weight:bold;}</style></head><body>");
				html.AppendLine("<h2>История угроз Windows Defender & SmartScreen — " + HtmlEncode(targetPlayer) + "</h2>");
				html.AppendLine("<p>Вердикт: <b>" + HtmlEncode(lastResult.OverallVerdict) + "</b> | SmartScreen: " + HtmlEncode(lastResult.SmartScreenStatusText) + "</p>");
				html.AppendLine("<table><tr><th>Источник</th><th>Категория</th><th>Угроза</th><th>Путь</th><th>Чит</th><th>Правило</th><th>Вердикт</th></tr>");
				for (int i = 0; i < allThreats.Count; i++)
				{
					DefenderThreatItem t = allThreats[i];
					html.AppendLine(string.Format("<tr class=\"{0}\"><td>{1}</td><td>{2}</td><td>{3}</td><td>{4}</td><td>{5}</td><td>{6}</td><td>{7}</td></tr>",
						t.IsViolation ? "bad" : "",
						HtmlEncode(t.Source),
						HtmlEncode(FormatCategory(t.Category)),
						HtmlEncode(t.ThreatName),
						HtmlEncode(t.FilePath),
						HtmlEncode(t.MatchedCheat),
						HtmlEncode(t.RuleViolation),
						HtmlEncode(t.Verdict)));
				}
				html.AppendLine("</table></body></html>");
				File.WriteAllText(sfd.FileName, html.ToString(), new UTF8Encoding(true));
			}
		}

		private static string HtmlEncode(string s)
		{
			if (string.IsNullOrEmpty(s)) return "";
			return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
		}
	}
}
