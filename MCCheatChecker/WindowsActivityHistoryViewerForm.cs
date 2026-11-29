using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MCCheatChecker
{
	public class WindowsActivityHistoryViewerForm : Form
	{
		private string targetPlayer;
		private ActivityHistoryScanResult lastResult;
		private List<ActivityHistoryRecordItem> allActivities = new List<ActivityHistoryRecordItem>();
		private ActivityHistoryItemCategory currentFilter = ActivityHistoryItemCategory.All;
		private bool showAllRecordsActive = false;
		private int scanGeneration = 0;
		private bool isScanning = false;

		private Label lblTitle;
		private Label lblSubtitle;
		private Label lblScanStatus;
		private DarkTextBox txtSearch;

		private KpiCard kpiTotalActivities;
		private KpiCard kpiDeletedCheats;
		private KpiCard kpiActiveCheats;
		private KpiCard kpiDbStatus;
		private KpiCard kpiVerdict;

		private DarkButton btnFilterAll;
		private DarkButton btnFilterDeletedCheats;
		private DarkButton btnFilterActiveCheats;
		private DarkButton btnFilterDeletedSuspicious;
		private DarkButton btnFilterNormal;
		private DarkButton btnFilterAllRecords;

		private DarkTabView tabMain;
		private DarkListView lvViolations;
		private DarkListView lvAllActivities;
		private DarkListView lvDbStatus;

		private DarkTabView tabDetails;
		private DarkTextBoxMultiline txtDetailProtocol;
		private DarkTextBoxMultiline txtBanGuide;

		private DarkButton btnRescan;
		private DarkButton btnExportHtml;
		private DarkButton btnCopyBan;
		private DarkButton btnClose;

		public WindowsActivityHistoryViewerForm() : this("")
		{
		}

		public WindowsActivityHistoryViewerForm(string playerName)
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
			this.Text = "🕒 Глубокая форензика Activity History (ActivitiesCache.db) (Tool 99 / Step 96) — MCCheatChecker";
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
			lblTitle.Text = "ГЛУБОКИЙ ИНСПЕКТОР WINDOWS ACTIVITY HISTORY (ACTIVITIESCACHE.DB / WAL) (5.01 / 5.08)";
			lblTitle.Font = Ui.FontTitle(12f, true);
			lblTitle.ForeColor = Ui.AccentTeal;
			lblTitle.AutoSize = true;
			lblTitle.Location = new Point(16, 10);
			pnlHeader.Controls.Add(lblTitle);

			lblSubtitle = new Label();
			lblSubtitle.Text = string.Format("Игрок: {0} | Нативный разбор SQLite B-tree/WAL базы ConnectedDevicesPlatform, поиск удалённых читов, заголовков окон и политик отключения", targetPlayer);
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

			kpiTotalActivities = new KpiCard("ВСЕГО АКТИВНОСТЕЙ", Ui.AccentTeal, "Записей из ActivitiesCache.db");
			kpiTotalActivities.Size = new Size(258, 68);
			kpiTotalActivities.Location = new Point(12, 8);
			kpiTotalActivities.Click += delegate { SetFilter(ActivityHistoryItemCategory.All, false); };

			kpiDeletedCheats = new KpiCard("УДАЛЁННЫХ ЧИТОВ", Ui.AccentRed, "Зафиксированы в БД, удалены с диска");
			kpiDeletedCheats.Size = new Size(258, 68);
			kpiDeletedCheats.Location = new Point(280, 8);
			kpiDeletedCheats.Click += delegate { SetFilter(ActivityHistoryItemCategory.DeletedCheatActivity, false); };

			kpiActiveCheats = new KpiCard("АКТИВНЫХ ЧИТОВ", Ui.AccentOrange, "Есть в БД и присутствуют на диске");
			kpiActiveCheats.Size = new Size(258, 68);
			kpiActiveCheats.Location = new Point(548, 8);
			kpiActiveCheats.Click += delegate { SetFilter(ActivityHistoryItemCategory.ActiveCheatActivity, false); };

			kpiDbStatus = new KpiCard("БАЗА CACHE (КБ)", Ui.AccentPurple, "Размер ActivitiesCache.db (КБ)");
			kpiDbStatus.Size = new Size(258, 68);
			kpiDbStatus.Location = new Point(816, 8);
			kpiDbStatus.Click += delegate { if (tabMain != null) tabMain.SelectedIndex = 2; };

			kpiVerdict = new KpiCard("ВЕРДИКТ 5.01 / 5.08", Ui.AccentBlue, "Удалённые читы / очистка истории");
			kpiVerdict.Size = new Size(262, 68);
			kpiVerdict.Location = new Point(1084, 8);
			kpiVerdict.Click += delegate { SetFilter(ActivityHistoryItemCategory.All, false); };

			pnlKpis.Controls.Add(kpiTotalActivities);
			pnlKpis.Controls.Add(kpiDeletedCheats);
			pnlKpis.Controls.Add(kpiActiveCheats);
			pnlKpis.Controls.Add(kpiDbStatus);
			pnlKpis.Controls.Add(kpiVerdict);

			// Filter & Search Panel (6 Filter Buttons)
			Panel pnlFilters = new Panel();
			pnlFilters.Dock = DockStyle.Top;
			pnlFilters.Height = 82;
			pnlFilters.BackColor = Ui.Surface;
			pnlFilters.Padding = new Padding(12, 8, 12, 8);

			btnFilterAll = CreateFilterButton("Все (0)", 12, 8, 100, delegate { SetFilter(ActivityHistoryItemCategory.All, false); });
			btnFilterAll.AccentStyle = true;
			btnFilterDeletedCheats = CreateFilterButton("🚨 Удалённые читы в истории (0)", 118, 8, 240, delegate { SetFilter(ActivityHistoryItemCategory.DeletedCheatActivity, false); });
			btnFilterActiveCheats = CreateFilterButton("🔥 Активные читы в истории (0)", 364, 8, 230, delegate { SetFilter(ActivityHistoryItemCategory.ActiveCheatActivity, false); });
			btnFilterDeletedSuspicious = CreateFilterButton("⚠️ Удалённые подозрительные файлы (0)", 600, 8, 280, delegate { SetFilter(ActivityHistoryItemCategory.DeletedSuspiciousActivity, false); });
			btnFilterNormal = CreateFilterButton("📁 Обычная активность (0)", 886, 8, 210, delegate { SetFilter(ActivityHistoryItemCategory.NormalActivity, false); });
			btnFilterAllRecords = CreateFilterButton("📄 Все записи (0)", 1102, 8, 175, delegate
			{
				if (txtSearch != null && !string.IsNullOrEmpty(txtSearch.Text))
				{
					txtSearch.Text = "";
				}
				SetFilter(ActivityHistoryItemCategory.All, true);
				if (tabMain != null) tabMain.SelectedIndex = 1;
			});

			Label lblSearch = new Label();
			lblSearch.Text = "🔍 Поиск (AppId, путь, заголовок, чит):";
			lblSearch.AutoSize = true;
			lblSearch.ForeColor = Ui.TextSecondary;
			lblSearch.Location = new Point(12, 50);

			txtSearch = new DarkTextBox();
			txtSearch.Size = new Size(310, 24);
			txtSearch.Location = new Point(280, 47);
			txtSearch.TextChanged += delegate { ApplyFiltersAndRender(); };

			lblScanStatus = new Label();
			lblScanStatus.Text = "Ожидание разбора базы ActivitiesCache.db / WAL...";
			lblScanStatus.AutoSize = true;
			lblScanStatus.ForeColor = Ui.AccentTeal;
			lblScanStatus.Location = new Point(610, 50);

			pnlFilters.Controls.Add(btnFilterAll);
			pnlFilters.Controls.Add(btnFilterDeletedCheats);
			pnlFilters.Controls.Add(btnFilterActiveCheats);
			pnlFilters.Controls.Add(btnFilterDeletedSuspicious);
			pnlFilters.Controls.Add(btnFilterNormal);
			pnlFilters.Controls.Add(btnFilterAllRecords);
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
			lvViolations.Columns.Add("Категория", 190);
			lvViolations.Columns.Add("Приложение / Заголовок", 220);
			lvViolations.Columns.Add("Исполняемый путь", 320);
			lvViolations.Columns.Add("На диске", 85);
			lvViolations.Columns.Add("Совпадение чита", 135);
			lvViolations.Columns.Add("Активность (UTC)", 130);
			lvViolations.Columns.Add("Правило", 70);
			lvViolations.Columns.Add("Вердикт", 230);
			lvViolations.SelectedIndexChanged += delegate { UpdateSelectedActivityDetail(lvViolations); };

			lvAllActivities = CreateListView();
			lvAllActivities.Columns.Add("#", 40);
			lvAllActivities.Columns.Add("Категория", 180);
			lvAllActivities.Columns.Add("DisplayText / Окно", 215);
			lvAllActivities.Columns.Add("AppId", 200);
			lvAllActivities.Columns.Add("Путь к файлу", 295);
			lvAllActivities.Columns.Add("Старт (UTC)", 130);
			lvAllActivities.Columns.Add("Длит. (с)", 75);
			lvAllActivities.Columns.Add("На диске", 75);
			lvAllActivities.Columns.Add("Вердикт", 180);
			lvAllActivities.SelectedIndexChanged += delegate { UpdateSelectedActivityDetail(lvAllActivities); };

			lvDbStatus = CreateListView();
			lvDbStatus.Columns.Add("#", 40);
			lvDbStatus.Columns.Add("Параметр базы ActivitiesCache.db и политик Windows", 330);
			lvDbStatus.Columns.Add("Значение", 500);
			lvDbStatus.Columns.Add("Статус / Оценка 5.08", 450);

			tabMain.AddPage("Нарушения и читы", lvViolations);
			tabMain.AddPage("Вся история активности (ActivitiesCache.db)", lvAllActivities);
			tabMain.AddPage("Статус базы и политик приватности", lvDbStatus);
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

			tabDetails.AddPage("Детали активности и Payload JSON (ActivitiesCache.db)", txtDetailProtocol);
			tabDetails.AddPage("Вердикт 5.01 / 5.08 (Activity History) и Команда бана", txtBanGuide);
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
			txtDetailProtocol.Text = "Выполняется чтение SQLite страниц ActivitiesCache.db / -wal и аудит политик истории активности Windows...";
			txtBanGuide.Text = BuildBanSummaryText();
		}

		private void SetFilter(ActivityHistoryItemCategory cat, bool allRecordsMode)
		{
			currentFilter = cat;
			showAllRecordsActive = allRecordsMode;
			btnFilterAll.AccentStyle = (!allRecordsMode && cat == ActivityHistoryItemCategory.All);
			btnFilterDeletedCheats.AccentStyle = (cat == ActivityHistoryItemCategory.DeletedCheatActivity);
			btnFilterActiveCheats.AccentStyle = (cat == ActivityHistoryItemCategory.ActiveCheatActivity);
			btnFilterDeletedSuspicious.AccentStyle = (cat == ActivityHistoryItemCategory.DeletedSuspiciousActivity);
			btnFilterNormal.AccentStyle = (cat == ActivityHistoryItemCategory.NormalActivity);
			btnFilterAllRecords.AccentStyle = (allRecordsMode && cat == ActivityHistoryItemCategory.All);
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
				lblScanStatus.Text = "⏳ Разбор ConnectedDevicesPlatform\\ActivitiesCache.db и журнала WAL...";
			}

			ThreadPool.QueueUserWorkItem(delegate
			{
				ActivityHistoryScanResult res = null;
				Exception scanError = null;
				try
				{
					res = WindowsActivityHistoryForensicsEngine.RunScan(true);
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
							lblScanStatus.Text = "Ошибка разбора ActivitiesCache.db: " + scanError.Message;
							txtDetailProtocol.Text = scanError.ToString();
							return;
						}
						ApplyScanResult(res);
					});
				}
				catch { }
			});
		}

		private void ApplyScanResult(ActivityHistoryScanResult res)
		{
			lastResult = res ?? new ActivityHistoryScanResult();
			allActivities = lastResult.Activities != null ? new List<ActivityHistoryRecordItem>(lastResult.Activities) : new List<ActivityHistoryRecordItem>();
			allActivities.Sort(delegate(ActivityHistoryRecordItem a, ActivityHistoryRecordItem b)
			{
				if (a.IsViolation != b.IsViolation) return b.IsViolation.CompareTo(a.IsViolation);
				int sev = b.Severity.CompareTo(a.Severity);
				if (sev != 0) return sev;
				return b.StartTimeUtc.CompareTo(a.StartTimeUtc);
			});

			kpiTotalActivities.SetValue(lastResult.TotalActivitiesAudited);
			kpiDeletedCheats.SetValue(lastResult.DeletedCheatsCount);
			kpiActiveCheats.SetValue(lastResult.ActiveCheatsCount);
			int dbKb = lastResult.DbSizeBytes > 0 ? (int)Math.Max(1, lastResult.DbSizeBytes / 1024L) : 0;
			kpiDbStatus.SetValue(dbKb);
			kpiVerdict.SetValue((lastResult.ViolationCount > 0 || lastResult.IsDbWiped) ? Math.Max(1, lastResult.ViolationCount) : 0);

			UpdateFilterCounts();
			RenderDbStatusTab();

			if (lastResult.ViolationCount > 0 || lastResult.IsDbWiped)
			{
				lblScanStatus.ForeColor = Ui.AccentRed;
				lblScanStatus.Text = string.Format("Готово ({0} мс) | 🚨 УЛИКИ В ACTIVITY HISTORY: {1} (Удалённых: {2}, Активных: {3}, Сброс БД: {4})",
					lastResult.ScanDurationMs, lastResult.ViolationCount, lastResult.DeletedCheatsCount, lastResult.ActiveCheatsCount, lastResult.IsDbWiped ? "ДА" : "Нет");
			}
			else
			{
				lblScanStatus.ForeColor = Ui.AccentGreen;
				lblScanStatus.Text = string.Format("Готово ({0} мс) | 🟢 Активностей: {1}, БД: {2}, История: {3} — Нарушений не найдено",
					lastResult.ScanDurationMs, lastResult.TotalActivitiesAudited,
					lastResult.DbSizeBytes > 0 ? FormatBytes(lastResult.DbSizeBytes) : "Нет",
					lastResult.IsActivityHistoryDisabled ? "Отключена" : "Включена");
			}

			txtDetailProtocol.Text = BuildGlobalSummaryText();
			txtBanGuide.Text = BuildBanSummaryText();
			ApplyFiltersAndRender();
		}

		private void UpdateFilterCounts()
		{
			int cAll = allActivities.Count;
			int cDelCheat = 0;
			int cActCheat = 0;
			int cDelSusp = 0;
			int cNorm = 0;

			foreach (ActivityHistoryRecordItem a in allActivities)
			{
				if (a.Category == ActivityHistoryItemCategory.DeletedCheatActivity) cDelCheat++;
				else if (a.Category == ActivityHistoryItemCategory.ActiveCheatActivity) cActCheat++;
				else if (a.Category == ActivityHistoryItemCategory.DeletedSuspiciousActivity) cDelSusp++;
				else if (a.Category == ActivityHistoryItemCategory.NormalActivity) cNorm++;
			}

			btnFilterAll.Text = string.Format("Все ({0})", cAll);
			btnFilterDeletedCheats.Text = string.Format("🚨 Удалённые читы в истории ({0})", cDelCheat);
			btnFilterActiveCheats.Text = string.Format("🔥 Активные читы в истории ({0})", cActCheat);
			btnFilterDeletedSuspicious.Text = string.Format("⚠️ Удалённые подозрительные файлы ({0})", cDelSusp);
			btnFilterNormal.Text = string.Format("📁 Обычная активность ({0})", cNorm);
			btnFilterAllRecords.Text = string.Format("📄 Все записи ({0})", cAll);
		}

		private void RenderDbStatusTab()
		{
			lvDbStatus.BeginUpdate();
			lvDbStatus.Items.Clear();
			if (lastResult == null)
			{
				lvDbStatus.EndUpdate();
				return;
			}

			AddStatusRow(1, "Путь к базе ActivitiesCache.db",
				string.IsNullOrEmpty(lastResult.ActivitiesDbPath) ? "База не обнаружена" : lastResult.ActivitiesDbPath,
				!string.IsNullOrEmpty(lastResult.ActivitiesDbPath) ? "🟢 База найдена в ConnectedDevicesPlatform" : "⚠️ База отсутствует на диске",
				!string.IsNullOrEmpty(lastResult.ActivitiesDbPath) ? Ui.AccentTeal : Ui.AccentOrange);

			AddStatusRow(2, "Размер ActivitiesCache.db",
				lastResult.DbSizeBytes > 0 ? string.Format("{0} ({1} байт)", FormatBytes(lastResult.DbSizeBytes), lastResult.DbSizeBytes) : "0 байт / отсутствует",
				lastResult.DbSizeBytes <= 0 ? "🚨 Нулевой или отсутствующий файл базы" : "🟢 Корректный размер SQLite БД",
				lastResult.DbSizeBytes <= 0 ? Ui.AccentRed : Ui.AccentGreen);

			AddStatusRow(3, "Последняя запись (UTC)",
				FormatUtc(lastResult.DbLastWriteUtc),
				"Время модификации файла ActivitiesCache.db",
				Ui.TextPrimary);

			AddStatusRow(4, "Политика приватности (PublishUserActivities / UploadUserActivities)",
				lastResult.IsActivityHistoryDisabled ? "Отключено политикой / настройкой" : "Разрешено (штатно)",
				lastResult.IsActivityHistoryDisabled ? "⚠️ Журналирование истории активности ограничено/отключено" : "🟢 История активности активна",
				lastResult.IsActivityHistoryDisabled ? Ui.AccentOrange : Ui.AccentGreen);

			AddStatusRow(5, "Детект очистки или обнуления БД (IsDbWiped)",
				lastResult.IsDbWiped ? "ДА — ПОДОЗРЕНИЕ НА ОЧИСТКУ БД (5.08)" : "Нет",
				lastResult.IsDbWiped ? "🚨 БАН 5.08: удаление/обнуление ActivitiesCache.db" : "🟢 Признаков зачистки БД нет",
				lastResult.IsDbWiped ? Ui.AccentRed : Ui.AccentGreen);

			AddStatusRow(6, "Статистика записей",
				string.Format("Всего: {0} | Удалённые читы: {1} | Активные читы: {2} | Нарушений: {3}",
					lastResult.TotalActivitiesAudited, lastResult.DeletedCheatsCount, lastResult.ActiveCheatsCount, lastResult.ViolationCount),
				string.IsNullOrEmpty(lastResult.OverallVerdict) ? "Чисто" : lastResult.OverallVerdict,
				(lastResult.ViolationCount > 0 || lastResult.IsDbWiped) ? Ui.AccentRed : Ui.AccentGreen);

			lvDbStatus.EndUpdate();
		}

		private void AddStatusRow(int idx, string paramName, string valText, string statusText, Color color)
		{
			ListViewItem lvi = new ListViewItem(idx.ToString());
			lvi.SubItems.Add(paramName);
			lvi.SubItems.Add(valText);
			lvi.SubItems.Add(statusText);
			lvi.ForeColor = color;
			lvDbStatus.Items.Add(lvi);
		}

		private void ApplyFiltersAndRender()
		{
			string search = (txtSearch != null && txtSearch.Text != null) ? txtSearch.Text.Trim() : "";

			// 1. Violations & Cheats tab
			lvViolations.BeginUpdate();
			lvViolations.Items.Clear();
			int idx = 1;
			foreach (ActivityHistoryRecordItem a in allActivities)
			{
				bool isRel = a.IsViolation ||
							 a.Category == ActivityHistoryItemCategory.DeletedCheatActivity ||
							 a.Category == ActivityHistoryItemCategory.ActiveCheatActivity ||
							 a.Category == ActivityHistoryItemCategory.DeletedSuspiciousActivity;
				if (!isRel) continue;
				if (!MatchesFilterAndSearch(a, search)) continue;
				ListViewItem lvi = new ListViewItem(idx.ToString());
				lvi.SubItems.Add(FormatCategoryName(a.Category));
				lvi.SubItems.Add(!string.IsNullOrEmpty(a.DisplayText) ? a.DisplayText : (a.AppId ?? "—"));
				lvi.SubItems.Add(string.IsNullOrEmpty(a.ExecutablePath) ? "—" : a.ExecutablePath);
				lvi.SubItems.Add(a.CurrentlyExists ? "Да" : "УДАЛЁН");
				lvi.SubItems.Add(string.IsNullOrEmpty(a.MatchedCheat) ? "—" : a.MatchedCheat);
				lvi.SubItems.Add(FormatUtc(a.StartTimeUtc));
				lvi.SubItems.Add(string.IsNullOrEmpty(a.RuleViolation) ? "5.08" : a.RuleViolation);
				lvi.SubItems.Add(a.Verdict ?? "—");
				lvi.ForeColor = GetSeverityColor(a.Severity, a.IsViolation);
				lvi.Tag = a;
				lvViolations.Items.Add(lvi);
				idx++;
			}
			lvViolations.EndUpdate();

			// 2. All Activities tab
			lvAllActivities.BeginUpdate();
			lvAllActivities.Items.Clear();
			idx = 1;
			foreach (ActivityHistoryRecordItem a in allActivities)
			{
				if (!MatchesFilterAndSearch(a, search)) continue;
				ListViewItem lvi = new ListViewItem(idx.ToString());
				lvi.SubItems.Add(FormatCategoryName(a.Category));
				lvi.SubItems.Add(string.IsNullOrEmpty(a.DisplayText) ? "—" : a.DisplayText);
				lvi.SubItems.Add(string.IsNullOrEmpty(a.AppId) ? "—" : a.AppId);
				lvi.SubItems.Add(string.IsNullOrEmpty(a.ExecutablePath) ? "—" : a.ExecutablePath);
				lvi.SubItems.Add(FormatUtc(a.StartTimeUtc));
				lvi.SubItems.Add(a.ActiveDurationSeconds.ToString());
				lvi.SubItems.Add(a.CurrentlyExists ? "Да" : "Нет");
				lvi.SubItems.Add(a.Verdict ?? "—");
				lvi.ForeColor = GetSeverityColor(a.Severity, a.IsViolation);
				lvi.Tag = a;
				lvAllActivities.Items.Add(lvi);
				idx++;
			}
			lvAllActivities.EndUpdate();

			if (isScanning && lvAllActivities.Items.Count == 0)
			{
				txtDetailProtocol.Text = "⏳ Выполняется нативный разбор записей SQLite из ActivitiesCache.db...";
			}
		}

		private bool MatchesFilterAndSearch(ActivityHistoryRecordItem a, string search)
		{
			if (!showAllRecordsActive && currentFilter != ActivityHistoryItemCategory.All && a.Category != currentFilter) return false;
			if (!string.IsNullOrEmpty(search))
			{
				return ContainsIgnoreCase(a.AppId, search) ||
					   ContainsIgnoreCase(a.DisplayText, search) ||
					   ContainsIgnoreCase(a.ExecutablePath, search) ||
					   ContainsIgnoreCase(a.PayloadJson, search) ||
					   ContainsIgnoreCase(a.MatchedCheat, search) ||
					   ContainsIgnoreCase(a.RuleViolation, search) ||
					   ContainsIgnoreCase(a.Verdict, search);
			}
			return true;
		}

		private static bool ContainsIgnoreCase(string source, string term)
		{
			if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(term)) return false;
			return source.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
		}

		private static string FormatBytes(long bytes)
		{
			if (bytes < 0) return "—";
			if (bytes < 1024) return bytes + " Б";
			if (bytes < 1024L * 1024L) return string.Format("{0:F1} КБ", bytes / 1024.0);
			return string.Format("{0:F2} МБ", bytes / (1024.0 * 1024.0));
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

		private static string FormatCategoryName(ActivityHistoryItemCategory cat)
		{
			switch (cat)
			{
				case ActivityHistoryItemCategory.DeletedCheatActivity: return "🚨 Удалённый чит в истории";
				case ActivityHistoryItemCategory.ActiveCheatActivity: return "🔥 Активный чит в истории";
				case ActivityHistoryItemCategory.DeletedSuspiciousActivity: return "⚠️ Удалённый подозрительный";
				case ActivityHistoryItemCategory.NormalActivity: return "📁 Обычная активность";
				default: return "📋 Все";
			}
		}

		private void UpdateSelectedActivityDetail(DarkListView sourceLv)
		{
			if (sourceLv == null || sourceLv.SelectedItems.Count == 0) return;
			ActivityHistoryRecordItem a = sourceLv.SelectedItems[0].Tag as ActivityHistoryRecordItem;
			if (a == null) return;

			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== КАРТОЧКА АКТИВНОСТИ WINDOWS TIMELINE (ACTIVITIESCACHE.DB) ===");
			sb.AppendLine(string.Format("DisplayText / Окно:  {0}", a.DisplayText));
			sb.AppendLine(string.Format("AppId:               {0}", a.AppId));
			sb.AppendLine(string.Format("Исполняемый путь:    {0}", a.ExecutablePath));
			sb.AppendLine(string.Format("На диске сейчас:     {0}", a.CurrentlyExists ? "Да (существует)" : "НЕТ — УДАЛЁН С ДИСКА"));
			sb.AppendLine(string.Format("Начало (UTC):        {0}", FormatUtc(a.StartTimeUtc)));
			sb.AppendLine(string.Format("Конец (UTC):         {0}", FormatUtc(a.EndTimeUtc)));
			sb.AppendLine(string.Format("Активное время (с):  {0}", a.ActiveDurationSeconds));
			sb.AppendLine(string.Format("Категория:           {0}", FormatCategoryName(a.Category)));
			sb.AppendLine(string.Format("Совпадение чита:     {0}", string.IsNullOrEmpty(a.MatchedCheat) ? "Нет" : a.MatchedCheat));
			sb.AppendLine(string.Format("Правило / Вердикт:   {0} — {1}", string.IsNullOrEmpty(a.RuleViolation) ? "ИНФО" : a.RuleViolation, a.Verdict));
			if (!string.IsNullOrEmpty(a.PayloadJson))
			{
				sb.AppendLine();
				sb.AppendLine("--- PAYLOAD JSON ИЗ SQLITE ---");
				sb.AppendLine(a.PayloadJson);
			}
			txtDetailProtocol.Text = sb.ToString();
		}

		private string BuildGlobalSummaryText()
		{
			if (lastResult == null) return "Нет данных.";
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== СВОДКА АУДИТА ACTIVITIESCACHE.DB (TOOL 99 / STEP 96) ===");
			sb.AppendLine(string.Format("Время проверки (UTC):        {0}", FormatUtc(lastResult.ScanTimeUtc)));
			sb.AppendLine(string.Format("Путь к БД:                   {0}", string.IsNullOrEmpty(lastResult.ActivitiesDbPath) ? "—" : lastResult.ActivitiesDbPath));
			sb.AppendLine(string.Format("Размер БД:                   {0}", FormatBytes(lastResult.DbSizeBytes)));
			sb.AppendLine(string.Format("Изменение БД (UTC):          {0}", FormatUtc(lastResult.DbLastWriteUtc)));
			sb.AppendLine(string.Format("Политика отключения:         {0}", lastResult.IsActivityHistoryDisabled ? "Отключена" : "Включена"));
			sb.AppendLine(string.Format("Очистка / обнуление (5.08):  {0}", lastResult.IsDbWiped ? "ДА" : "Нет"));
			sb.AppendLine(string.Format("Проанализировано записей:    {0}", lastResult.TotalActivitiesAudited));
			sb.AppendLine(string.Format("Удалённых читов:             {0}", lastResult.DeletedCheatsCount));
			sb.AppendLine(string.Format("Активных читов:              {0}", lastResult.ActiveCheatsCount));
			sb.AppendLine(string.Format("Нарушений (5.01 / 5.08):     {0}", lastResult.ViolationCount));
			sb.AppendLine(string.Format("Общий вердикт:               {0}", string.IsNullOrEmpty(lastResult.OverallVerdict) ? "Чисто" : lastResult.OverallVerdict));
			return sb.ToString();
		}

		private string BuildBanSummaryText()
		{
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== ВЕРДИКТ ПО СТАТЬЯМ 5.01 / 5.08 (WINDOWS ACTIVITY HISTORY) ===");
			if (lastResult != null && (lastResult.ViolationCount > 0 || lastResult.IsDbWiped))
			{
				sb.AppendLine("🚨 В ACTIVITIESCACHE.DB ОБНАРУЖЕНЫ ЧИТ-АКТИВНОСТИ ИЛИ СЛЕДЫ ОЧИСТКИ БАЗЫ!");
				sb.AppendLine("Рекомендуемая команда бана:");
				sb.AppendLine(BuildBanCommand());
			}
			else
			{
				sb.AppendLine("🟢 Проверка базы Windows Activity History (ActivitiesCache.db) и политик не выявила читов и очистки.");
			}
			sb.AppendLine();
			sb.AppendLine("Принцип криминалистики ActivitiesCache.db:");
			sb.AppendLine(" - Windows ConnectedDevicesPlatform фиксирует AppId, пути запуска, заголовки окон и время активности в ActivitiesCache.db / -wal.");
			sb.AppendLine(" - Даже после удаления файла чита с диска запись о его запуске сохраняется в SQLite и журнале WAL (5.08).");
			sb.AppendLine(" - Намеренное обнуление БД или отключение PublishUserActivities политикой фиксируется как сокрытие 5.08.");
			return sb.ToString();
		}

		private string BuildBanCommand()
		{
			if (lastResult != null && lastResult.IsDbWiped)
			{
				return string.Format("/ban {0} 30d 5.08 - Очистка/удаление базы активности Windows (ActivitiesCache.db)", targetPlayer);
			}
			foreach (ActivityHistoryRecordItem a in allActivities)
			{
				if (a.IsViolation)
				{
					string rule = string.IsNullOrEmpty(a.RuleViolation) ? "5.08" : a.RuleViolation;
					string target = !string.IsNullOrEmpty(a.DisplayText) ? a.DisplayText : (!string.IsNullOrEmpty(a.ExecutablePath) ? Path.GetFileName(a.ExecutablePath) : a.AppId);
					return string.Format("/ban {0} 30d {1} - Следы чита в ActivitiesCache.db: {2}", targetPlayer, rule, target);
				}
			}
			return string.Format("/ban {0} 30d 5.08 - Чит-активность или очистка в Windows Activity History (ActivitiesCache.db)", targetPlayer);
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
			sfd.FileName = string.Format("ActivityHistoryForensics_{0}_{1:yyyyMMdd_HHmm}.html", targetPlayer, DateTime.Now);

			if (sfd.ShowDialog() == DialogResult.OK)
			{
				try
				{
					StringBuilder sb = new StringBuilder();
					sb.AppendLine("<!DOCTYPE html><html><head><meta charset='utf-8'>");
					sb.AppendLine("<title>Отчёт форензики Windows Activity History (ActivitiesCache.db)</title>");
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
					sb.AppendLine(string.Format("<h1>🕒 Отчёт Windows Activity History (5.01 / 5.08): {0}</h1>", HtmlEsc(targetPlayer)));
					sb.AppendLine(string.Format("<div class='meta'>Дата: {0:dd.MM.yyyy HH:mm:ss} | Записей: {1} | Удалённых читов: {2} | Активных читов: {3} | Сброс БД: {4} | Откл. политика: {5} | Нарушений: {6}</div>",
						DateTime.Now,
						lastResult != null ? lastResult.TotalActivitiesAudited : allActivities.Count,
						lastResult != null ? lastResult.DeletedCheatsCount : 0,
						lastResult != null ? lastResult.ActiveCheatsCount : 0,
						(lastResult != null && lastResult.IsDbWiped) ? "ДА" : "Нет",
						(lastResult != null && lastResult.IsActivityHistoryDisabled) ? "ДА" : "Нет",
						lastResult != null ? lastResult.ViolationCount : 0));
					sb.AppendLine("<table>");
					sb.AppendLine("<tr><th>#</th><th>Категория</th><th>DisplayText / AppId</th><th>Путь</th><th>На диске</th><th>Старт UTC</th><th>Правило</th><th>Вердикт</th></tr>");

					int rowIdx = 1;
					foreach (ActivityHistoryRecordItem a in allActivities)
					{
						string cls = (a.Severity == CheckSeverity.Critical || a.IsViolation) ? "crit" : ((a.Severity == CheckSeverity.Warning) ? "warn" : "ok");
						string appLabel = !string.IsNullOrEmpty(a.DisplayText) ? a.DisplayText : (a.AppId ?? "—");
						sb.AppendLine(string.Format("<tr class='{0}'><td>{1}</td><td>{2}</td><td>{3}</td><td>{4}</td><td>{5}</td><td>{6}</td><td>{7}</td><td>{8}</td></tr>",
							cls, rowIdx++, HtmlEsc(FormatCategoryName(a.Category)), HtmlEsc(appLabel), HtmlEsc(a.ExecutablePath ?? "—"),
							a.CurrentlyExists ? "Да" : "УДАЛЁН", HtmlEsc(FormatUtc(a.StartTimeUtc)),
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
