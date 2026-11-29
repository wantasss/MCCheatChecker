using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MCCheatChecker
{
	public class WindowsSearchIndexDeepViewerForm : Form
	{
		private string targetPlayer;
		private SearchIndexScanResult lastResult;
		private List<SearchIndexFileItem> allItems = new List<SearchIndexFileItem>();
		private SearchIndexItemCategory currentFilter = SearchIndexItemCategory.All;
		private bool showAllFilesButtonActive = false;
		private int scanGeneration = 0;
		private bool isScanning = false;

		private Label lblTitle;
		private Label lblSubtitle;
		private Label lblScanStatus;
		private DarkTextBox txtSearch;

		private KpiCard kpiTotalIndexed;
		private KpiCard kpiDeletedCheats;
		private KpiCard kpiActiveCheats;
		private KpiCard kpiEdbStatus;
		private KpiCard kpiVerdict;

		private DarkButton btnFilterAll;
		private DarkButton btnFilterDeletedCheats;
		private DarkButton btnFilterActiveCheats;
		private DarkButton btnFilterDeletedSuspicious;
		private DarkButton btnFilterNormal;
		private DarkButton btnFilterAllFiles;

		private DarkTabView tabMain;
		private DarkListView lvViolations;
		private DarkListView lvAllItems;
		private DarkListView lvEdbStatus;

		private DarkTabView tabDetails;
		private DarkTextBoxMultiline txtDetailProtocol;
		private DarkTextBoxMultiline txtBanGuide;

		private DarkButton btnRescan;
		private DarkButton btnExportHtml;
		private DarkButton btnCopyBan;
		private DarkButton btnClose;

		public WindowsSearchIndexDeepViewerForm() : this("")
		{
		}

		public WindowsSearchIndexDeepViewerForm(string playerName)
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
			this.Text = "🔎 Глубокая форензика индекса Windows Search (Windows.edb) (Tool 96 / Step 93) — MCCheatChecker";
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
			lblTitle.Text = "ГЛУБОКИЙ ИНСПЕКТОР ПОИСКОВОГО ИНДЕКСА WINDOWS SEARCH (WINDOWS.EDB / WSEARCH) (5.01 / 5.08)";
			lblTitle.Font = Ui.FontTitle(12f, true);
			lblTitle.ForeColor = Ui.AccentTeal;
			lblTitle.AutoSize = true;
			lblTitle.Location = new Point(16, 10);
			pnlHeader.Controls.Add(lblTitle);

			lblSubtitle = new Label();
			lblSubtitle.Text = string.Format("Игрок: {0} | Запрос SYSTEMINDEX (Search.CollatorDSO), поиск удалённых читов по индексу, аудит Windows.edb/Windows.db и службы WSearch", targetPlayer);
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

			kpiTotalIndexed = new KpiCard("ПРОИНДЕКСИРОВАНО", Ui.AccentTeal, "Файлов из Windows Search Index");
			kpiTotalIndexed.Size = new Size(258, 68);
			kpiTotalIndexed.Location = new Point(12, 8);
			kpiTotalIndexed.Click += delegate { SetFilter(SearchIndexItemCategory.All, false); };

			kpiDeletedCheats = new KpiCard("УДАЛЁННЫХ ЧИТОВ", Ui.AccentRed, "В индексе есть, на диске удалены");
			kpiDeletedCheats.Size = new Size(258, 68);
			kpiDeletedCheats.Location = new Point(280, 8);
			kpiDeletedCheats.Click += delegate { SetFilter(SearchIndexItemCategory.DeletedCheatFile, false); };

			kpiActiveCheats = new KpiCard("АКТИВНЫХ ЧИТОВ", Ui.AccentOrange, "Есть и в индексе, и на диске");
			kpiActiveCheats.Size = new Size(258, 68);
			kpiActiveCheats.Location = new Point(548, 8);
			kpiActiveCheats.Click += delegate { SetFilter(SearchIndexItemCategory.ActiveCheatFile, false); };

			kpiEdbStatus = new KpiCard("WINDOWS.EDB (МБ)", Ui.AccentPurple, "Размер базы (0=ACL SYSTEM)");
			kpiEdbStatus.Size = new Size(258, 68);
			kpiEdbStatus.Location = new Point(816, 8);
			kpiEdbStatus.Click += delegate { tabMain.SelectedIndex = 2; };

			kpiVerdict = new KpiCard("ВЕРДИКТ 5.01 / 5.08", Ui.AccentBlue, "Удалённые читы / очистка индекса");
			kpiVerdict.Size = new Size(262, 68);
			kpiVerdict.Location = new Point(1084, 8);
			kpiVerdict.Click += delegate { SetFilter(SearchIndexItemCategory.All, false); };

			pnlKpis.Controls.Add(kpiTotalIndexed);
			pnlKpis.Controls.Add(kpiDeletedCheats);
			pnlKpis.Controls.Add(kpiActiveCheats);
			pnlKpis.Controls.Add(kpiEdbStatus);
			pnlKpis.Controls.Add(kpiVerdict);

			// Filter & Search Panel (6 Filter Buttons)
			Panel pnlFilters = new Panel();
			pnlFilters.Dock = DockStyle.Top;
			pnlFilters.Height = 82;
			pnlFilters.BackColor = Ui.Surface;
			pnlFilters.Padding = new Padding(12, 8, 12, 8);

			btnFilterAll = CreateFilterButton("Все (0)", 12, 8, 105, delegate { SetFilter(SearchIndexItemCategory.All, false); });
			btnFilterAll.AccentStyle = true;
			btnFilterDeletedCheats = CreateFilterButton("🚨 Удалённые читы в индексе (0)", 123, 8, 245, delegate { SetFilter(SearchIndexItemCategory.DeletedCheatFile, false); });
			btnFilterActiveCheats = CreateFilterButton("🔥 Активные читы в индексе (0)", 374, 8, 235, delegate { SetFilter(SearchIndexItemCategory.ActiveCheatFile, false); });
			btnFilterDeletedSuspicious = CreateFilterButton("⚠️ Удалённые подозрительные файлы (0)", 615, 8, 285, delegate { SetFilter(SearchIndexItemCategory.DeletedSuspiciousFile, false); });
			btnFilterNormal = CreateFilterButton("📁 Обычные файлы (0)", 906, 8, 195, delegate { SetFilter(SearchIndexItemCategory.NormalIndexedFile, false); });
			btnFilterAllFiles = CreateFilterButton("📄 Все файлы (0)", 1107, 8, 175, delegate
			{
				if (txtSearch != null && !string.IsNullOrEmpty(txtSearch.Text))
				{
					txtSearch.Text = "";
				}
				SetFilter(SearchIndexItemCategory.All, true);
				if (tabMain != null) tabMain.SelectedIndex = 1;
			});

			Label lblSearch = new Label();
			lblSearch.Text = "🔍 Поиск (имя, путь, чит, правило):";
			lblSearch.AutoSize = true;
			lblSearch.ForeColor = Ui.TextSecondary;
			lblSearch.Location = new Point(12, 50);

			txtSearch = new DarkTextBox();
			txtSearch.Size = new Size(310, 24);
			txtSearch.Location = new Point(265, 47);
			txtSearch.TextChanged += delegate { ApplyFiltersAndRender(); };

			lblScanStatus = new Label();
			lblScanStatus.Text = "Ожидание запроса к индексу Windows Search (SYSTEMINDEX)...";
			lblScanStatus.AutoSize = true;
			lblScanStatus.ForeColor = Ui.AccentTeal;
			lblScanStatus.Location = new Point(595, 50);

			pnlFilters.Controls.Add(btnFilterAll);
			pnlFilters.Controls.Add(btnFilterDeletedCheats);
			pnlFilters.Controls.Add(btnFilterActiveCheats);
			pnlFilters.Controls.Add(btnFilterDeletedSuspicious);
			pnlFilters.Controls.Add(btnFilterNormal);
			pnlFilters.Controls.Add(btnFilterAllFiles);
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
			lvViolations.Columns.Add("Файл", 200);
			lvViolations.Columns.Add("Путь из Windows Search", 335);
			lvViolations.Columns.Add("На диске", 85);
			lvViolations.Columns.Add("Совпадение чита", 145);
			lvViolations.Columns.Add("Изменён (UTC)", 130);
			lvViolations.Columns.Add("Правило", 70);
			lvViolations.Columns.Add("Вердикт", 230);
			lvViolations.SelectedIndexChanged += delegate { UpdateSelectedItemDetail(lvViolations); };

			lvAllItems = CreateListView();
			lvAllItems.Columns.Add("#", 40);
			lvAllItems.Columns.Add("Категория", 185);
			lvAllItems.Columns.Add("Имя файла", 200);
			lvAllItems.Columns.Add("Полный путь", 355);
			lvAllItems.Columns.Add("Размер", 90);
			lvAllItems.Columns.Add("Создан (UTC)", 130);
			lvAllItems.Columns.Add("Изменён (UTC)", 130);
			lvAllItems.Columns.Add("На диске", 80);
			lvAllItems.Columns.Add("Вердикт", 180);
			lvAllItems.SelectedIndexChanged += delegate { UpdateSelectedItemDetail(lvAllItems); };

			lvEdbStatus = CreateListView();
			lvEdbStatus.Columns.Add("#", 40);
			lvEdbStatus.Columns.Add("Параметр аудита WSearch / Windows.edb", 300);
			lvEdbStatus.Columns.Add("Значение", 520);
			lvEdbStatus.Columns.Add("Статус / Оценка 5.08", 460);

			tabMain.AddPage("Нарушения и читы", lvViolations);
			tabMain.AddPage("Все проиндексированные файлы", lvAllItems);
			tabMain.AddPage("Статус базы Windows.edb и службы WSearch", lvEdbStatus);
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

			tabDetails.AddPage("Детали индексированного файла и базы Windows.edb", txtDetailProtocol);
			tabDetails.AddPage("Вердикт 5.01 / 5.08 (Windows Search) и Команда бана", txtBanGuide);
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
			txtDetailProtocol.Text = "Выполняется подключение к Windows Search (Search.CollatorDSO) и проверка Windows.edb / WSearch...";
			txtBanGuide.Text = BuildBanSummaryText();
		}

		private void SetFilter(SearchIndexItemCategory cat, bool allFilesMode)
		{
			currentFilter = cat;
			showAllFilesButtonActive = allFilesMode;
			btnFilterAll.AccentStyle = (!allFilesMode && cat == SearchIndexItemCategory.All);
			btnFilterDeletedCheats.AccentStyle = (cat == SearchIndexItemCategory.DeletedCheatFile);
			btnFilterActiveCheats.AccentStyle = (cat == SearchIndexItemCategory.ActiveCheatFile);
			btnFilterDeletedSuspicious.AccentStyle = (cat == SearchIndexItemCategory.DeletedSuspiciousFile);
			btnFilterNormal.AccentStyle = (cat == SearchIndexItemCategory.NormalIndexedFile);
			btnFilterAllFiles.AccentStyle = (allFilesMode && cat == SearchIndexItemCategory.All);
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
				lblScanStatus.Text = "⏳ Опрос SYSTEMINDEX (Windows Search) и аудит базы Windows.edb...";
			}

			ThreadPool.QueueUserWorkItem(delegate
			{
				SearchIndexScanResult res = null;
				Exception scanError = null;
				try
				{
					res = WindowsSearchIndexForensicsEngine.RunScan(true);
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
							lblScanStatus.Text = "Ошибка аудита Windows Search: " + scanError.Message;
							txtDetailProtocol.Text = scanError.ToString();
							return;
						}
						ApplyScanResult(res);
					});
				}
				catch { }
			});
		}

		private void ApplyScanResult(SearchIndexScanResult res)
		{
			lastResult = res ?? new SearchIndexScanResult();
			allItems = lastResult.IndexedItems != null ? new List<SearchIndexFileItem>(lastResult.IndexedItems) : new List<SearchIndexFileItem>();
			allItems.Sort(delegate(SearchIndexFileItem a, SearchIndexFileItem b)
			{
				if (a.IsViolation != b.IsViolation) return b.IsViolation.CompareTo(a.IsViolation);
				int sev = b.Severity.CompareTo(a.Severity);
				if (sev != 0) return sev;
				return string.Compare(a.ItemPath ?? "", b.ItemPath ?? "", StringComparison.OrdinalIgnoreCase);
			});

			kpiTotalIndexed.SetValue(lastResult.TotalItemsAudited);
			kpiDeletedCheats.SetValue(lastResult.DeletedCheatsCount);
			kpiActiveCheats.SetValue(lastResult.ActiveCheatsCount);
			int edbMb = lastResult.EdbSizeBytes > 0 ? (int)Math.Max(1, (lastResult.EdbSizeBytes + 1048575L) / 1048576L) : 0;
			kpiEdbStatus.SetValue(edbMb);
			kpiVerdict.SetValue((lastResult.ViolationCount > 0 || lastResult.HasWiping) ? Math.Max(1, lastResult.ViolationCount) : 0);

			UpdateFilterCounts();
			RenderEdbStatusTab();

			string dur = string.IsNullOrEmpty(lastResult.ScanDurationMs) ? "0" : lastResult.ScanDurationMs;
			string svcText = lastResult.WSearchServiceRunning ? "WSearch: ON" : "WSearch: OFF";
			if (lastResult.ViolationCount > 0 || lastResult.HasWiping)
			{
				lblScanStatus.ForeColor = Ui.AccentRed;
				lblScanStatus.Text = string.Format("Готово ({0} мс) | 🚨 НАРУШЕНИЯ В ИНДЕКСЕ: {1} (Удалённых: {2}, Активных: {3}, Очистка: {4}) | {5}",
					dur, lastResult.ViolationCount, lastResult.DeletedCheatsCount, lastResult.ActiveCheatsCount, lastResult.HasWiping ? "ДА" : "Нет", svcText);
			}
			else
			{
				lblScanStatus.ForeColor = Ui.AccentGreen;
				lblScanStatus.Text = string.Format("Готово ({0} мс) | 🟢 В индексе: {1}, {2}, Чит-файлов: 0 — Нарушений не найдено",
					dur, lastResult.TotalItemsAudited, svcText);
			}

			txtDetailProtocol.Text = BuildGlobalSummaryText();
			txtBanGuide.Text = BuildBanSummaryText();
			ApplyFiltersAndRender();
		}

		private void UpdateFilterCounts()
		{
			int cAll = allItems.Count;
			int cDelCheat = 0;
			int cActCheat = 0;
			int cDelSusp = 0;
			int cNorm = 0;

			foreach (SearchIndexFileItem it in allItems)
			{
				if (it.Category == SearchIndexItemCategory.DeletedCheatFile) cDelCheat++;
				else if (it.Category == SearchIndexItemCategory.ActiveCheatFile) cActCheat++;
				else if (it.Category == SearchIndexItemCategory.DeletedSuspiciousFile) cDelSusp++;
				else if (it.Category == SearchIndexItemCategory.NormalIndexedFile) cNorm++;
			}

			btnFilterAll.Text = string.Format("Все ({0})", cAll);
			btnFilterDeletedCheats.Text = string.Format("🚨 Удалённые читы в индексе ({0})", cDelCheat);
			btnFilterActiveCheats.Text = string.Format("🔥 Активные читы в индексе ({0})", cActCheat);
			btnFilterDeletedSuspicious.Text = string.Format("⚠️ Удалённые подозрительные файлы ({0})", cDelSusp);
			btnFilterNormal.Text = string.Format("📁 Обычные файлы ({0})", cNorm);
			btnFilterAllFiles.Text = string.Format("📄 Все файлы ({0})", cAll);
		}

		private void RenderEdbStatusTab()
		{
			lvEdbStatus.BeginUpdate();
			lvEdbStatus.Items.Clear();
			if (lastResult == null)
			{
				lvEdbStatus.EndUpdate();
				return;
			}

			AddEdbStatusRow(1, "Состояние службы WSearch",
				lastResult.WSearchServiceRunning ? "Работает (Running)" : "Остановлена (Stopped)",
				lastResult.WSearchServiceRunning ? "🟢 Служба активна" : "⚠️ Остановлена — возможна попытка сокрытия 5.08",
				lastResult.WSearchServiceRunning ? Ui.AccentGreen : Ui.AccentOrange);

			AddEdbStatusRow(2, "Режим запуска WSearch (StartMode)",
				string.IsNullOrEmpty(lastResult.WSearchStartMode) ? "Неизвестно" : lastResult.WSearchStartMode,
				string.Equals(lastResult.WSearchStartMode, "Disabled", StringComparison.OrdinalIgnoreCase)
					? "🚨 ОТКЛЮЧЕНА (Disabled) — признак сокрытия индекса 5.08"
					: "🟢 Штатный режим запуска",
				string.Equals(lastResult.WSearchStartMode, "Disabled", StringComparison.OrdinalIgnoreCase) ? Ui.AccentRed : Ui.AccentGreen);

			AddEdbStatusRow(3, "Путь к базе индекса (Windows.edb / Windows.db)",
				string.IsNullOrEmpty(lastResult.EdbPath) ? "Не обнаружен" : lastResult.EdbPath,
				!string.IsNullOrEmpty(lastResult.EdbPath) ? "🟢 База обнаружена" : "⚠️ База отсутствует на стандартном пути",
				!string.IsNullOrEmpty(lastResult.EdbPath) ? Ui.AccentTeal : Ui.AccentOrange);

			string sizeDisplay = lastResult.EdbSizeBytes > 0
				? string.Format("{0} ({1} байт)", FormatBytes(lastResult.EdbSizeBytes), lastResult.EdbSizeBytes)
				: "Защищена ACL (SYSTEM) / недоступна без прав SYSTEM";
			AddEdbStatusRow(4, "Размер базы данных индекса",
				sizeDisplay,
				(lastResult.EdbSizeBytes > 0 && lastResult.EdbSizeBytes < 512L * 1024L)
					? "🚨 Аномально малый размер (<512 КБ) — возможное обрезание"
					: "🟢 Норма / системная защита ACL",
				(lastResult.EdbSizeBytes > 0 && lastResult.EdbSizeBytes < 512L * 1024L) ? Ui.AccentRed : Ui.AccentGreen);

			AddEdbStatusRow(5, "Последнее изменение базы (UTC)",
				FormatUtc(lastResult.EdbLastWriteUtc),
				"Фиксируется при индексации или пересоздании базы",
				Ui.TextPrimary);

			AddEdbStatusRow(6, "Признак зачистки Windows Search (HasWiping)",
				lastResult.HasWiping ? "ДА — ВЫЯВЛЕНА ОЧИСТКА / ОТКЛЮЧЕНИЕ (5.08)" : "Нет",
				lastResult.HasWiping ? "🚨 БАН 5.08: очистка или отключение индекса поиска" : "🟢 Следов очистки индекса нет",
				lastResult.HasWiping ? Ui.AccentRed : Ui.AccentGreen);

			AddEdbStatusRow(7, "Проиндексировано записей / Нарушений",
				string.Format("Всего: {0} | Удалённые читы: {1} | Активные читы: {2} | Нарушений: {3}",
					lastResult.TotalItemsAudited, lastResult.DeletedCheatsCount, lastResult.ActiveCheatsCount, lastResult.ViolationCount),
				string.IsNullOrEmpty(lastResult.OverallVerdict) ? "Чисто" : lastResult.OverallVerdict,
				(lastResult.ViolationCount > 0 || lastResult.HasWiping) ? Ui.AccentRed : Ui.AccentGreen);

			lvEdbStatus.EndUpdate();
		}

		private void AddEdbStatusRow(int idx, string paramName, string valText, string statusText, Color color)
		{
			ListViewItem lvi = new ListViewItem(idx.ToString());
			lvi.SubItems.Add(paramName);
			lvi.SubItems.Add(valText);
			lvi.SubItems.Add(statusText);
			lvi.ForeColor = color;
			lvEdbStatus.Items.Add(lvi);
		}

		private void ApplyFiltersAndRender()
		{
			string search = (txtSearch != null && txtSearch.Text != null) ? txtSearch.Text.Trim() : "";

			// 1. Violations & Cheats tab
			lvViolations.BeginUpdate();
			lvViolations.Items.Clear();
			int idx = 1;
			foreach (SearchIndexFileItem it in allItems)
			{
				bool isViolOrCheat = it.IsViolation ||
									 it.Category == SearchIndexItemCategory.DeletedCheatFile ||
									 it.Category == SearchIndexItemCategory.ActiveCheatFile ||
									 it.Category == SearchIndexItemCategory.DeletedSuspiciousFile;
				if (!isViolOrCheat) continue;
				if (!MatchesFilterAndSearch(it, search)) continue;
				ListViewItem lvi = new ListViewItem(idx.ToString());
				lvi.SubItems.Add(FormatCategoryName(it.Category));
				lvi.SubItems.Add(it.ItemName ?? "—");
				lvi.SubItems.Add(it.ItemPath ?? "—");
				lvi.SubItems.Add(it.CurrentlyExists ? "Да" : "УДАЛЁН");
				lvi.SubItems.Add(string.IsNullOrEmpty(it.MatchedCheat) ? "—" : it.MatchedCheat);
				lvi.SubItems.Add(FormatUtc(it.DateModifiedUtc));
				lvi.SubItems.Add(string.IsNullOrEmpty(it.RuleViolation) ? "5.08" : it.RuleViolation);
				lvi.SubItems.Add(it.Verdict ?? "—");
				lvi.ForeColor = GetSeverityColor(it.Severity, it.IsViolation);
				lvi.Tag = it;
				lvViolations.Items.Add(lvi);
				idx++;
			}
			lvViolations.EndUpdate();

			// 2. All Indexed Files tab
			lvAllItems.BeginUpdate();
			lvAllItems.Items.Clear();
			idx = 1;
			foreach (SearchIndexFileItem it in allItems)
			{
				if (!MatchesFilterAndSearch(it, search)) continue;
				ListViewItem lvi = new ListViewItem(idx.ToString());
				lvi.SubItems.Add(FormatCategoryName(it.Category));
				lvi.SubItems.Add(it.ItemName ?? "—");
				lvi.SubItems.Add(it.ItemPath ?? "—");
				lvi.SubItems.Add(FormatBytes(it.SizeBytes));
				lvi.SubItems.Add(FormatUtc(it.DateCreatedUtc));
				lvi.SubItems.Add(FormatUtc(it.DateModifiedUtc));
				lvi.SubItems.Add(it.CurrentlyExists ? "Да" : "Нет");
				lvi.SubItems.Add(it.Verdict ?? "—");
				lvi.ForeColor = GetSeverityColor(it.Severity, it.IsViolation);
				lvi.Tag = it;
				lvAllItems.Items.Add(lvi);
				idx++;
			}
			lvAllItems.EndUpdate();

			if (isScanning && lvAllItems.Items.Count == 0)
			{
				txtDetailProtocol.Text = "⏳ Идёт выборка записей из индекса Windows Search (SYSTEMINDEX)...";
			}
		}

		private bool MatchesFilterAndSearch(SearchIndexFileItem it, string search)
		{
			if (!showAllFilesButtonActive && currentFilter != SearchIndexItemCategory.All && it.Category != currentFilter) return false;
			if (!string.IsNullOrEmpty(search))
			{
				return ContainsIgnoreCase(it.ItemPath, search) ||
					   ContainsIgnoreCase(it.ItemName, search) ||
					   ContainsIgnoreCase(it.ItemUrl, search) ||
					   ContainsIgnoreCase(it.MatchedCheat, search) ||
					   ContainsIgnoreCase(it.RuleViolation, search) ||
					   ContainsIgnoreCase(it.Verdict, search);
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

		private static string FormatCategoryName(SearchIndexItemCategory cat)
		{
			switch (cat)
			{
				case SearchIndexItemCategory.DeletedCheatFile: return "🚨 Удалённый чит в индексе";
				case SearchIndexItemCategory.ActiveCheatFile: return "🔥 Активный чит в индексе";
				case SearchIndexItemCategory.DeletedSuspiciousFile: return "⚠️ Удалённый подозрительный";
				case SearchIndexItemCategory.NormalIndexedFile: return "📁 Обычный файл в индексе";
				default: return "📋 Все";
			}
		}

		private void UpdateSelectedItemDetail(DarkListView sourceLv)
		{
			if (sourceLv == null || sourceLv.SelectedItems.Count == 0) return;
			SearchIndexFileItem it = sourceLv.SelectedItems[0].Tag as SearchIndexFileItem;
			if (it == null) return;

			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== КАРТОЧКА ОБЪЕКТА В ПОИСКОВОМ ИНДЕКСЕ WINDOWS SEARCH ===");
			sb.AppendLine(string.Format("Имя файла:          {0}", it.ItemName));
			sb.AppendLine(string.Format("Путь на диске:      {0}", it.ItemPath));
			sb.AppendLine(string.Format("System.ItemUrl:     {0}", it.ItemUrl));
			sb.AppendLine(string.Format("Размер (байт):      {0} ({1})", FormatBytes(it.SizeBytes), it.SizeBytes));
			sb.AppendLine(string.Format("На диске сейчас:    {0}", it.CurrentlyExists ? "Да (существует)" : "НЕТ — УДАЛЁН С ДИСКА"));
			sb.AppendLine(string.Format("Создан (UTC):       {0}", FormatUtc(it.DateCreatedUtc)));
			sb.AppendLine(string.Format("Изменён (UTC):      {0}", FormatUtc(it.DateModifiedUtc)));
			sb.AppendLine(string.Format("Категория:          {0}", FormatCategoryName(it.Category)));
			sb.AppendLine(string.Format("Совпадение чита:    {0}", string.IsNullOrEmpty(it.MatchedCheat) ? "Нет" : it.MatchedCheat));
			sb.AppendLine(string.Format("Правило / Вердикт:  {0} — {1}", string.IsNullOrEmpty(it.RuleViolation) ? "ИНФО" : it.RuleViolation, it.Verdict));
			txtDetailProtocol.Text = sb.ToString();
		}

		private string BuildGlobalSummaryText()
		{
			if (lastResult == null) return "Нет данных.";
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== СВОДКА АУДИТА WINDOWS SEARCH INDEX / WINDOWS.EDB (TOOL 96 / STEP 93) ===");
			sb.AppendLine(string.Format("Время проверки (UTC):        {0}", FormatUtc(lastResult.ScanTimeUtc)));
			sb.AppendLine(string.Format("Служба WSearch:              {0} (StartMode={1})", lastResult.WSearchServiceRunning ? "Работает" : "Остановлена", lastResult.WSearchStartMode));
			sb.AppendLine(string.Format("База индекса:                {0}", string.IsNullOrEmpty(lastResult.EdbPath) ? "—" : lastResult.EdbPath));
			sb.AppendLine(string.Format("Размер базы:                 {0}", lastResult.EdbSizeBytes > 0 ? FormatBytes(lastResult.EdbSizeBytes) : "ACL SYSTEM / недоступна"));
			sb.AppendLine(string.Format("Проиндексировано объектов:   {0}", lastResult.TotalItemsAudited));
			sb.AppendLine(string.Format("Удалённых читов в индексе:   {0}", lastResult.DeletedCheatsCount));
			sb.AppendLine(string.Format("Активных читов в индексе:    {0}", lastResult.ActiveCheatsCount));
			sb.AppendLine(string.Format("Признаки очистки (5.08):     {0}", lastResult.HasWiping ? "ДА" : "Нет"));
			sb.AppendLine(string.Format("Всего нарушений:             {0}", lastResult.ViolationCount));
			sb.AppendLine(string.Format("Общий вердикт:               {0}", string.IsNullOrEmpty(lastResult.OverallVerdict) ? "Чисто" : lastResult.OverallVerdict));
			return sb.ToString();
		}

		private string BuildBanSummaryText()
		{
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== ВЕРДИКТ ПО СТАТЬЯМ 5.01 / 5.08 (WINDOWS SEARCH / WINDOWS.EDB) ===");
			if (lastResult != null && (lastResult.ViolationCount > 0 || lastResult.HasWiping))
			{
				sb.AppendLine("🚨 В ИНДЕКСЕ WINDOWS SEARCH ОБНАРУЖЕНЫ УДАЛЁННЫЕ/АКТИВНЫЕ ЧИТЫ ИЛИ ПРИЗНАКИ ОЧИСТКИ WSEARCH!");
				sb.AppendLine("Рекомендуемая команда бана:");
				sb.AppendLine(BuildBanCommand());
			}
			else
			{
				sb.AppendLine("🟢 Аудит базы Windows Search (Windows.edb / Windows.db) и службы WSearch не выявил читов и следов очистки.");
			}
			sb.AppendLine();
			sb.AppendLine("Принцип криминалистики Windows Search Index:");
			sb.AppendLine(" - Windows Search индексирует имена, пути и метаданные файлов в системной БД Windows.edb / Windows.db.");
			sb.AppendLine(" - После быстрого удаления чита с диска запись может сохраняться в SYSTEMINDEX, доказывая его прошлое наличие (5.08).");
			sb.AppendLine(" - Отключение службы WSearch или пересоздание/обрезание БД прямо перед проверкой фиксируется как сокрытие 5.08.");
			return sb.ToString();
		}

		private string BuildBanCommand()
		{
			if (lastResult != null && lastResult.HasWiping)
			{
				return string.Format("/ban {0} 30d 5.08 - Очистка/отключение поискового индекса Windows Search (Windows.edb)", targetPlayer);
			}
			foreach (SearchIndexFileItem it in allItems)
			{
				if (it.IsViolation)
				{
					string rule = string.IsNullOrEmpty(it.RuleViolation) ? "5.08" : it.RuleViolation;
					string state = it.CurrentlyExists ? "Чит в индексе Windows Search" : "Удалённый чит в индексе Windows.edb";
					return string.Format("/ban {0} 30d {1} - {2}: {3}", targetPlayer, rule, state, it.ItemName ?? it.ItemPath);
				}
			}
			return string.Format("/ban {0} 30d 5.08 - Следы чита или зачистки в индексе Windows Search", targetPlayer);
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
			sfd.FileName = string.Format("WindowsSearchForensics_{0}_{1:yyyyMMdd_HHmm}.html", targetPlayer, DateTime.Now);

			if (sfd.ShowDialog() == DialogResult.OK)
			{
				try
				{
					StringBuilder sb = new StringBuilder();
					sb.AppendLine("<!DOCTYPE html><html><head><meta charset='utf-8'>");
					sb.AppendLine("<title>Отчёт форензики Windows Search (Windows.edb)</title>");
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
					sb.AppendLine(string.Format("<h1>🔎 Отчёт Windows Search Index (5.01 / 5.08): {0}</h1>", HtmlEsc(targetPlayer)));
					sb.AppendLine(string.Format("<div class='meta'>Дата: {0:dd.MM.yyyy HH:mm:ss} | WSearch: {1} | Объектов: {2} | Удалённых читов: {3} | Активных читов: {4} | Очистка: {5} | Нарушений: {6}</div>",
						DateTime.Now,
						(lastResult != null && lastResult.WSearchServiceRunning) ? "Running" : "Stopped",
						lastResult != null ? lastResult.TotalItemsAudited : allItems.Count,
						lastResult != null ? lastResult.DeletedCheatsCount : 0,
						lastResult != null ? lastResult.ActiveCheatsCount : 0,
						(lastResult != null && lastResult.HasWiping) ? "ДА" : "Нет",
						lastResult != null ? lastResult.ViolationCount : 0));
					sb.AppendLine("<table>");
					sb.AppendLine("<tr><th>#</th><th>Категория</th><th>Файл</th><th>Путь</th><th>На диске</th><th>Чит</th><th>Правило</th><th>Вердикт</th></tr>");

					int rowIdx = 1;
					foreach (SearchIndexFileItem it in allItems)
					{
						string cls = (it.Severity == CheckSeverity.Critical || it.IsViolation) ? "crit" : ((it.Severity == CheckSeverity.Warning) ? "warn" : "ok");
						sb.AppendLine(string.Format("<tr class='{0}'><td>{1}</td><td>{2}</td><td>{3}</td><td>{4}</td><td>{5}</td><td>{6}</td><td>{7}</td><td>{8}</td></tr>",
							cls, rowIdx++, HtmlEsc(FormatCategoryName(it.Category)), HtmlEsc(it.ItemName ?? "—"), HtmlEsc(it.ItemPath ?? "—"),
							it.CurrentlyExists ? "Да" : "УДАЛЁН", HtmlEsc(string.IsNullOrEmpty(it.MatchedCheat) ? "—" : it.MatchedCheat),
							HtmlEsc(it.RuleViolation ?? "—"), HtmlEsc(it.Verdict ?? "—")));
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
