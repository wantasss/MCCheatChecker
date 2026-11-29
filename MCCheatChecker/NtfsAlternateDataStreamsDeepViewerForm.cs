using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MCCheatChecker
{
	public class NtfsAlternateDataStreamsDeepViewerForm : Form
	{
		private string targetPlayer;
		private NtfsAdsScanResult lastResult;
		private List<NtfsStreamItem> allStreams = new List<NtfsStreamItem>();
		private AdsStreamCategory currentFilter = AdsStreamCategory.All;
		private int scanGeneration = 0;
		private bool isScanning = false;

		private Label lblTitle;
		private Label lblSubtitle;
		private Label lblScanStatus;
		private DarkTextBox txtSearch;

		private KpiCard kpiTotalFiles;
		private KpiCard kpiTotalStreams;
		private KpiCard kpiZoneStreams;
		private KpiCard kpiHiddenPayloads;
		private KpiCard kpiVerdict;

		private DarkButton btnFilterAll;
		private DarkButton btnFilterCheatZone;
		private DarkButton btnFilterHiddenPayloads;
		private DarkButton btnFilterAnomalous;
		private DarkButton btnFilterNormalZone;
		private DarkButton btnFilterNormalStreams;

		private DarkTabView tabMain;
		private DarkListView lvViolations;
		private DarkListView lvZoneStreams;
		private DarkListView lvHiddenStreams;

		private DarkTabView tabDetails;
		private DarkTextBoxMultiline txtDetailProtocol;
		private DarkTextBoxMultiline txtBanGuide;

		private DarkButton btnRescan;
		private DarkButton btnExportHtml;
		private DarkButton btnCopyBan;
		private DarkButton btnClose;

		public NtfsAlternateDataStreamsDeepViewerForm() : this("")
		{
		}

		public NtfsAlternateDataStreamsDeepViewerForm(string playerName)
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
			this.Text = "📎 Глубокая форензика NTFS ADS & Zone.Identifier (Tool 95 / Step 92) — MCCheatChecker";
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
			lblTitle.Text = "ГЛУБОКИЙ ИНСПЕКТОР NTFS ALTERNATE DATA STREAMS (ADS) И ZONE.IDENTIFIER (5.01 / 5.08)";
			lblTitle.Font = Ui.FontTitle(12f, true);
			lblTitle.ForeColor = Ui.AccentTeal;
			lblTitle.AutoSize = true;
			lblTitle.Location = new Point(16, 10);
			pnlHeader.Controls.Add(lblTitle);

			lblSubtitle = new Label();
			lblSubtitle.Text = string.Format("Игрок: {0} | FindFirstStreamW / CreateFileW аудит потоков :Zone.Identifier (HostUrl / ReferrerUrl), скрытых MZ/PK-пейлоадов и ADS > 64 КБ", targetPlayer);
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

			kpiTotalFiles = new KpiCard("ПРОВЕРЕНО ФАЙЛОВ", Ui.AccentTeal, "Mods, Versions, Downloads, Desktop, Temp");
			kpiTotalFiles.Size = new Size(258, 68);
			kpiTotalFiles.Location = new Point(12, 8);
			kpiTotalFiles.Click += delegate { SetFilter(AdsStreamCategory.All); };

			kpiTotalStreams = new KpiCard("ПОТОКОВ ADS", Ui.AccentBlue, "Всего найдено альтернативных потоков");
			kpiTotalStreams.Size = new Size(258, 68);
			kpiTotalStreams.Location = new Point(280, 8);
			kpiTotalStreams.Click += delegate { SetFilter(AdsStreamCategory.All); };

			kpiZoneStreams = new KpiCard("ZONE.IDENTIFIER", Ui.AccentPurple, "Меток происхождения файлов");
			kpiZoneStreams.Size = new Size(258, 68);
			kpiZoneStreams.Location = new Point(548, 8);
			kpiZoneStreams.Click += delegate { SetFilter(AdsStreamCategory.NormalZoneIdentifier); };

			kpiHiddenPayloads = new KpiCard("СКРЫТЫХ ПЕЙЛОАДОВ", Ui.AccentRed, "MZ/PK/EXE или загрузка с чит-домена");
			kpiHiddenPayloads.Size = new Size(258, 68);
			kpiHiddenPayloads.Location = new Point(816, 8);
			kpiHiddenPayloads.Click += delegate { SetFilter(AdsStreamCategory.HiddenExecutablePayload); };

			kpiVerdict = new KpiCard("ВЕРДИКТ 5.01 / 5.08", Ui.AccentOrange, "Итог проверки ADS и Zone.Identifier");
			kpiVerdict.Size = new Size(262, 68);
			kpiVerdict.Location = new Point(1084, 8);
			kpiVerdict.Click += delegate { SetFilter(AdsStreamCategory.All); };

			pnlKpis.Controls.Add(kpiTotalFiles);
			pnlKpis.Controls.Add(kpiTotalStreams);
			pnlKpis.Controls.Add(kpiZoneStreams);
			pnlKpis.Controls.Add(kpiHiddenPayloads);
			pnlKpis.Controls.Add(kpiVerdict);

			// Filter & Search Panel (6 Filter Buttons)
			Panel pnlFilters = new Panel();
			pnlFilters.Dock = DockStyle.Top;
			pnlFilters.Height = 82;
			pnlFilters.BackColor = Ui.Surface;
			pnlFilters.Padding = new Padding(12, 8, 12, 8);

			btnFilterAll = CreateFilterButton("Все (0)", 12, 8, 118, AdsStreamCategory.All);
			btnFilterAll.AccentStyle = true;
			btnFilterCheatZone = CreateFilterButton("🚨 Читы в Zone.Identifier (0)", 136, 8, 222, AdsStreamCategory.CheatUrlInZoneIdentifier);
			btnFilterHiddenPayloads = CreateFilterButton("🔥 Скрытые исполняемые потоки (0)", 364, 8, 250, AdsStreamCategory.HiddenExecutablePayload);
			btnFilterAnomalous = CreateFilterButton("⚠️ Аномальные потоки (>64KB) (0)", 620, 8, 240, AdsStreamCategory.AnomalousHiddenStream);
			btnFilterNormalZone = CreateFilterButton("🌐 Обычные Zone.Identifier (0)", 866, 8, 225, AdsStreamCategory.NormalZoneIdentifier);
			btnFilterNormalStreams = CreateFilterButton("📎 Обычные потоки (0)", 1097, 8, 200, AdsStreamCategory.NormalStream);

			Label lblSearch = new Label();
			lblSearch.Text = "🔍 Поиск (файл, поток, URL, чит):";
			lblSearch.AutoSize = true;
			lblSearch.ForeColor = Ui.TextSecondary;
			lblSearch.Location = new Point(12, 50);

			txtSearch = new DarkTextBox();
			txtSearch.Size = new Size(310, 24);
			txtSearch.Location = new Point(250, 47);
			txtSearch.TextChanged += delegate { ApplyFiltersAndRender(); };

			lblScanStatus = new Label();
			lblScanStatus.Text = "Ожидание сканирования потоков NTFS ADS...";
			lblScanStatus.AutoSize = true;
			lblScanStatus.ForeColor = Ui.AccentTeal;
			lblScanStatus.Location = new Point(580, 50);

			pnlFilters.Controls.Add(btnFilterAll);
			pnlFilters.Controls.Add(btnFilterCheatZone);
			pnlFilters.Controls.Add(btnFilterHiddenPayloads);
			pnlFilters.Controls.Add(btnFilterAnomalous);
			pnlFilters.Controls.Add(btnFilterNormalZone);
			pnlFilters.Controls.Add(btnFilterNormalStreams);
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
			lvViolations.Columns.Add("Файл", 210);
			lvViolations.Columns.Add("Поток ADS", 155);
			lvViolations.Columns.Add("Размер", 85);
			lvViolations.Columns.Add("ZoneId", 65);
			lvViolations.Columns.Add("HostUrl / Совпадение", 265);
			lvViolations.Columns.Add("Правило", 75);
			lvViolations.Columns.Add("Вердикт", 240);
			lvViolations.SelectedIndexChanged += delegate { UpdateSelectedStreamDetail(lvViolations); };

			lvZoneStreams = CreateListView();
			lvZoneStreams.Columns.Add("#", 40);
			lvZoneStreams.Columns.Add("Файл", 200);
			lvZoneStreams.Columns.Add("Полный путь", 300);
			lvZoneStreams.Columns.Add("ZoneId", 65);
			lvZoneStreams.Columns.Add("HostUrl", 280);
			lvZoneStreams.Columns.Add("ReferrerUrl", 195);
			lvZoneStreams.Columns.Add("Чит / Домен", 125);
			lvZoneStreams.Columns.Add("Вердикт", 130);
			lvZoneStreams.SelectedIndexChanged += delegate { UpdateSelectedStreamDetail(lvZoneStreams); };

			lvHiddenStreams = CreateListView();
			lvHiddenStreams.Columns.Add("#", 40);
			lvHiddenStreams.Columns.Add("Категория", 185);
			lvHiddenStreams.Columns.Add("Файл", 190);
			lvHiddenStreams.Columns.Add("Имя потока ADS", 170);
			lvHiddenStreams.Columns.Add("Размер (Б)", 100);
			lvHiddenStreams.Columns.Add("Исполняемый", 105);
			lvHiddenStreams.Columns.Add("Полный путь", 320);
			lvHiddenStreams.Columns.Add("Вердикт", 220);
			lvHiddenStreams.SelectedIndexChanged += delegate { UpdateSelectedStreamDetail(lvHiddenStreams); };

			tabMain.AddPage("Нарушения и читы", lvViolations);
			tabMain.AddPage("Все потоки Zone.Identifier", lvZoneStreams);
			tabMain.AddPage("Скрытые потоки и пейлоады", lvHiddenStreams);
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

			tabDetails.AddPage("Детали потока ADS и Zone.Identifier", txtDetailProtocol);
			tabDetails.AddPage("Вердикт 5.01 / 5.08 и Команда бана", txtBanGuide);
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

		private DarkButton CreateFilterButton(string text, int x, int y, int width, AdsStreamCategory cat)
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
			txtDetailProtocol.Text = "Выполняется аудит альтернативных потоков данных (NTFS ADS) и меток Zone.Identifier...";
			txtBanGuide.Text = BuildBanSummaryText();
		}

		private void SetFilter(AdsStreamCategory cat)
		{
			currentFilter = cat;
			btnFilterAll.AccentStyle = (cat == AdsStreamCategory.All);
			btnFilterCheatZone.AccentStyle = (cat == AdsStreamCategory.CheatUrlInZoneIdentifier);
			btnFilterHiddenPayloads.AccentStyle = (cat == AdsStreamCategory.HiddenExecutablePayload);
			btnFilterAnomalous.AccentStyle = (cat == AdsStreamCategory.AnomalousHiddenStream);
			btnFilterNormalZone.AccentStyle = (cat == AdsStreamCategory.NormalZoneIdentifier);
			btnFilterNormalStreams.AccentStyle = (cat == AdsStreamCategory.NormalStream);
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
				lblScanStatus.Text = "⏳ Анализ NTFS Alternate Data Streams (FindFirstStreamW)...";
			}

			ThreadPool.QueueUserWorkItem(delegate
			{
				NtfsAdsScanResult res = null;
				Exception scanError = null;
				try
				{
					res = NtfsAlternateDataStreamsForensicsEngine.RunScan(true);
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
							lblScanStatus.Text = "Ошибка сканирования NTFS ADS: " + scanError.Message;
							txtDetailProtocol.Text = scanError.ToString();
							return;
						}
						ApplyScanResult(res);
					});
				}
				catch { }
			});
		}

		private void ApplyScanResult(NtfsAdsScanResult res)
		{
			lastResult = res ?? new NtfsAdsScanResult();
			allStreams = lastResult.Streams != null ? new List<NtfsStreamItem>(lastResult.Streams) : new List<NtfsStreamItem>();
			allStreams.Sort(delegate(NtfsStreamItem a, NtfsStreamItem b)
			{
				if (a.IsViolation != b.IsViolation) return b.IsViolation.CompareTo(a.IsViolation);
				int sev = b.Severity.CompareTo(a.Severity);
				if (sev != 0) return sev;
				return string.Compare(a.ParentFilePath ?? "", b.ParentFilePath ?? "", StringComparison.OrdinalIgnoreCase);
			});

			kpiTotalFiles.SetValue(lastResult.TotalFilesAudited);
			kpiTotalStreams.SetValue(lastResult.TotalStreamsFound);
			kpiZoneStreams.SetValue(lastResult.ZoneIdentifierCount);
			kpiHiddenPayloads.SetValue(lastResult.HiddenPayloadsCount + lastResult.CheatUrlsCount);
			kpiVerdict.SetValue(lastResult.ViolationCount);

			UpdateFilterCounts();

			string dur = string.IsNullOrEmpty(lastResult.ScanDurationMs) ? "0" : lastResult.ScanDurationMs;
			if (lastResult.ViolationCount > 0)
			{
				lblScanStatus.ForeColor = Ui.AccentRed;
				lblScanStatus.Text = string.Format("Готово ({0} мс) | 🚨 ОБНАРУЖЕНЫ УЛИКИ ADS: {1} (Чит-URL: {2}, Пейлоады: {3})",
					dur, lastResult.ViolationCount, lastResult.CheatUrlsCount, lastResult.HiddenPayloadsCount);
			}
			else
			{
				lblScanStatus.ForeColor = Ui.AccentGreen;
				lblScanStatus.Text = string.Format("Готово ({0} мс) | 🟢 Файлов: {1}, ADS: {2}, Zone.Identifier: {3} — Нарушений не найдено",
					dur, lastResult.TotalFilesAudited, lastResult.TotalStreamsFound, lastResult.ZoneIdentifierCount);
			}

			txtDetailProtocol.Text = BuildGlobalSummaryText();
			txtBanGuide.Text = BuildBanSummaryText();
			ApplyFiltersAndRender();
		}

		private void UpdateFilterCounts()
		{
			int cAll = allStreams.Count;
			int cCheatZone = 0;
			int cHidden = 0;
			int cAnom = 0;
			int cNormZone = 0;
			int cNormStream = 0;

			foreach (NtfsStreamItem s in allStreams)
			{
				if (s.Category == AdsStreamCategory.CheatUrlInZoneIdentifier) cCheatZone++;
				else if (s.Category == AdsStreamCategory.HiddenExecutablePayload) cHidden++;
				else if (s.Category == AdsStreamCategory.AnomalousHiddenStream) cAnom++;
				else if (s.Category == AdsStreamCategory.NormalZoneIdentifier) cNormZone++;
				else if (s.Category == AdsStreamCategory.NormalStream) cNormStream++;
			}

			btnFilterAll.Text = string.Format("Все ({0})", cAll);
			btnFilterCheatZone.Text = string.Format("🚨 Читы в Zone.Identifier ({0})", cCheatZone);
			btnFilterHiddenPayloads.Text = string.Format("🔥 Скрытые исполняемые потоки ({0})", cHidden);
			btnFilterAnomalous.Text = string.Format("⚠️ Аномальные потоки (>64KB) ({0})", cAnom);
			btnFilterNormalZone.Text = string.Format("🌐 Обычные Zone.Identifier ({0})", cNormZone);
			btnFilterNormalStreams.Text = string.Format("📎 Обычные потоки ({0})", cNormStream);
		}

		private void ApplyFiltersAndRender()
		{
			string search = (txtSearch != null && txtSearch.Text != null) ? txtSearch.Text.ToLowerInvariant().Trim() : "";

			// 1. Violations & Cheat Streams tab
			lvViolations.BeginUpdate();
			lvViolations.Items.Clear();
			int idx = 1;
			foreach (NtfsStreamItem s in allStreams)
			{
				if (!s.IsViolation) continue;
				if (!MatchesFilterAndSearch(s, search)) continue;
				ListViewItem lvi = new ListViewItem(idx.ToString());
				lvi.SubItems.Add(FormatCategoryName(s.Category));
				lvi.SubItems.Add(s.ParentFileName ?? "—");
				lvi.SubItems.Add(s.StreamName ?? "—");
				lvi.SubItems.Add(FormatBytes(s.StreamSizeBytes));
				lvi.SubItems.Add(s.ZoneId >= 0 ? s.ZoneId.ToString() : "—");
				string targetInfo = !string.IsNullOrEmpty(s.MatchedCheat)
					? string.Format("[{0}] {1}", s.MatchedCheat, s.HostUrl ?? "")
					: (string.IsNullOrEmpty(s.HostUrl) ? (s.ParentFilePath ?? "—") : s.HostUrl);
				lvi.SubItems.Add(targetInfo);
				lvi.SubItems.Add(string.IsNullOrEmpty(s.RuleViolation) ? "5.08" : s.RuleViolation);
				lvi.SubItems.Add(s.Verdict ?? "—");
				lvi.ForeColor = GetSeverityColor(s.Severity, s.IsViolation);
				lvi.Tag = s;
				lvViolations.Items.Add(lvi);
				idx++;
			}
			lvViolations.EndUpdate();

			// 2. Zone.Identifier Streams tab
			lvZoneStreams.BeginUpdate();
			lvZoneStreams.Items.Clear();
			idx = 1;
			foreach (NtfsStreamItem s in allStreams)
			{
				bool isZone = s.Category == AdsStreamCategory.CheatUrlInZoneIdentifier ||
							  s.Category == AdsStreamCategory.NormalZoneIdentifier ||
							  ContainsIgnoreCase(s.StreamName, "Zone.Identifier");
				if (!isZone) continue;
				if (!MatchesFilterAndSearch(s, search)) continue;
				ListViewItem lvi = new ListViewItem(idx.ToString());
				lvi.SubItems.Add(s.ParentFileName ?? "—");
				lvi.SubItems.Add(s.ParentFilePath ?? "—");
				lvi.SubItems.Add(s.ZoneId >= 0 ? s.ZoneId.ToString() : "—");
				lvi.SubItems.Add(string.IsNullOrEmpty(s.HostUrl) ? "—" : s.HostUrl);
				lvi.SubItems.Add(string.IsNullOrEmpty(s.ReferrerUrl) ? "—" : s.ReferrerUrl);
				lvi.SubItems.Add(string.IsNullOrEmpty(s.MatchedCheat) ? "—" : s.MatchedCheat);
				lvi.SubItems.Add(s.Verdict ?? "—");
				lvi.ForeColor = GetSeverityColor(s.Severity, s.IsViolation);
				lvi.Tag = s;
				lvZoneStreams.Items.Add(lvi);
				idx++;
			}
			lvZoneStreams.EndUpdate();

			// 3. Hidden Streams & Payloads tab
			lvHiddenStreams.BeginUpdate();
			lvHiddenStreams.Items.Clear();
			idx = 1;
			foreach (NtfsStreamItem s in allStreams)
			{
				bool isHiddenOrPayload = s.Category == AdsStreamCategory.HiddenExecutablePayload ||
										 s.Category == AdsStreamCategory.AnomalousHiddenStream ||
										 s.Category == AdsStreamCategory.NormalStream ||
										 s.IsExecutablePayload ||
										 !ContainsIgnoreCase(s.StreamName, "Zone.Identifier");
				if (!isHiddenOrPayload) continue;
				if (!MatchesFilterAndSearch(s, search)) continue;
				ListViewItem lvi = new ListViewItem(idx.ToString());
				lvi.SubItems.Add(FormatCategoryName(s.Category));
				lvi.SubItems.Add(s.ParentFileName ?? "—");
				lvi.SubItems.Add(s.StreamName ?? "—");
				lvi.SubItems.Add(s.StreamSizeBytes.ToString());
				lvi.SubItems.Add(s.IsExecutablePayload ? "ДА (MZ/PK/EXE)" : "Нет");
				lvi.SubItems.Add(s.ParentFilePath ?? "—");
				lvi.SubItems.Add(s.Verdict ?? "—");
				lvi.ForeColor = GetSeverityColor(s.Severity, s.IsViolation);
				lvi.Tag = s;
				lvHiddenStreams.Items.Add(lvi);
				idx++;
			}
			lvHiddenStreams.EndUpdate();

			if (isScanning && lvZoneStreams.Items.Count == 0 && lvHiddenStreams.Items.Count == 0)
			{
				txtDetailProtocol.Text = "⏳ Идёт перечисление альтернативных потоков NTFS ADS...";
			}
		}

		private bool MatchesFilterAndSearch(NtfsStreamItem s, string search)
		{
			if (currentFilter != AdsStreamCategory.All && s.Category != currentFilter) return false;
			if (!string.IsNullOrEmpty(search))
			{
				return ContainsIgnoreCase(s.ParentFilePath, search) ||
					   ContainsIgnoreCase(s.ParentFileName, search) ||
					   ContainsIgnoreCase(s.StreamName, search) ||
					   ContainsIgnoreCase(s.HostUrl, search) ||
					   ContainsIgnoreCase(s.ReferrerUrl, search) ||
					   ContainsIgnoreCase(s.MatchedCheat, search) ||
					   ContainsIgnoreCase(s.RuleViolation, search) ||
					   ContainsIgnoreCase(s.Verdict, search);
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

		private static string FormatCategoryName(AdsStreamCategory cat)
		{
			switch (cat)
			{
				case AdsStreamCategory.CheatUrlInZoneIdentifier: return "🚨 Чит в Zone.Identifier";
				case AdsStreamCategory.HiddenExecutablePayload: return "🔥 Скрытый исполняемый ADS";
				case AdsStreamCategory.AnomalousHiddenStream: return "⚠️ Аномальный ADS (>64KB)";
				case AdsStreamCategory.NormalZoneIdentifier: return "🌐 Обычный Zone.Identifier";
				case AdsStreamCategory.NormalStream: return "📎 Обычный поток ADS";
				default: return "📋 Все";
			}
		}

		private void UpdateSelectedStreamDetail(DarkListView sourceLv)
		{
			if (sourceLv == null || sourceLv.SelectedItems.Count == 0) return;
			NtfsStreamItem s = sourceLv.SelectedItems[0].Tag as NtfsStreamItem;
			if (s == null) return;

			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== КАРТОЧКА ПОТОКА NTFS ALTERNATE DATA STREAM ===");
			sb.AppendLine(string.Format("Родительский файл:  {0}", s.ParentFileName));
			sb.AppendLine(string.Format("Полный путь:        {0}", s.ParentFilePath));
			sb.AppendLine(string.Format("Имя потока ADS:     {0}", s.StreamName));
			sb.AppendLine(string.Format("Размер потока:      {0} ({1} байт)", FormatBytes(s.StreamSizeBytes), s.StreamSizeBytes));
			sb.AppendLine(string.Format("Категория:          {0}", FormatCategoryName(s.Category)));
			sb.AppendLine(string.Format("ZoneId:             {0}", s.ZoneId >= 0 ? s.ZoneId.ToString() : "Нет"));
			sb.AppendLine(string.Format("HostUrl:            {0}", string.IsNullOrEmpty(s.HostUrl) ? "—" : s.HostUrl));
			sb.AppendLine(string.Format("ReferrerUrl:        {0}", string.IsNullOrEmpty(s.ReferrerUrl) ? "—" : s.ReferrerUrl));
			sb.AppendLine(string.Format("Исполняемый пейлоад:{0}", s.IsExecutablePayload ? " ДА (MZ/PK/ELF/EXE)" : " Нет"));
			sb.AppendLine(string.Format("Чит-URL совпадение: {0}", s.IsCheatUrl ? ("ДА (" + (s.MatchedCheat ?? "") + ")") : "Нет"));
			sb.AppendLine(string.Format("Правило / Вердикт:  {0} — {1}", string.IsNullOrEmpty(s.RuleViolation) ? "ИНФО" : s.RuleViolation, s.Verdict));
			txtDetailProtocol.Text = sb.ToString();
		}

		private string BuildGlobalSummaryText()
		{
			if (lastResult == null) return "Нет данных.";
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== СВОДКА АУДИТА NTFS ADS И ZONE.IDENTIFIER (TOOL 95 / STEP 92) ===");
			sb.AppendLine(string.Format("Время проверки (UTC):        {0}", FormatUtc(lastResult.ScanTimeUtc)));
			sb.AppendLine(string.Format("Проверено файлов:            {0}", lastResult.TotalFilesAudited));
			sb.AppendLine(string.Format("Всего потоков ADS:           {0}", lastResult.TotalStreamsFound));
			sb.AppendLine(string.Format("Меток Zone.Identifier:       {0}", lastResult.ZoneIdentifierCount));
			sb.AppendLine(string.Format("Скрытых исполняемых ADS:     {0}", lastResult.HiddenPayloadsCount));
			sb.AppendLine(string.Format("Чит-URL в Zone.Identifier:   {0}", lastResult.CheatUrlsCount));
			sb.AppendLine(string.Format("Нарушений (5.01 / 5.08):     {0}", lastResult.ViolationCount));
			sb.AppendLine(string.Format("Общий вердикт:               {0}", string.IsNullOrEmpty(lastResult.OverallVerdict) ? "Чисто" : lastResult.OverallVerdict));
			return sb.ToString();
		}

		private string BuildBanSummaryText()
		{
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== ВЕРДИКТ ПО СТАТЬЯМ 5.01 / 5.08 (NTFS ADS И ZONE.IDENTIFIER) ===");
			if (lastResult != null && lastResult.ViolationCount > 0)
			{
				sb.AppendLine("🚨 ОБНАРУЖЕНЫ ЧИТ-ЗАГРУЗКИ В ZONE.IDENTIFIER ИЛИ СКРЫТЫЕ ИСПОЛНЯЕМЫЕ ПОТОКИ NTFS ADS!");
				sb.AppendLine("Рекомендуемая команда бана:");
				sb.AppendLine(BuildBanCommand());
			}
			else
			{
				sb.AppendLine("🟢 Проверка альтернативных потоков NTFS ADS и меток Zone.Identifier не выявила загрузок с чит-ресурсов и скрытых пейлоадов.");
			}
			sb.AppendLine();
			sb.AppendLine("Принцип криминалистики NTFS ADS:");
			sb.AppendLine(" - При скачивании любого файла браузер/система записывает в поток :Zone.Identifier точные HostUrl и ReferrerUrl.");
			sb.AppendLine(" - Переименование файла или копирование в .minecraft\\mods сохраняет поток :Zone.Identifier.");
			sb.AppendLine(" - Скрытие EXE/DLL/JAR внутри потока вида file.txt:payload.exe обходит обычный поиск по расширениям, но вскрывается через FindFirstStreamW.");
			return sb.ToString();
		}

		private string BuildBanCommand()
		{
			foreach (NtfsStreamItem s in allStreams)
			{
				if (s.IsViolation)
				{
					string rule = string.IsNullOrEmpty(s.RuleViolation) ? "5.08" : s.RuleViolation;
					string reason = s.IsExecutablePayload
						? string.Format("Скрытый исполняемый поток ADS: {0}{1}", s.ParentFileName, s.StreamName)
						: string.Format("Чит загружен из сети (Zone.Identifier): {0} [{1}]", s.ParentFileName, s.MatchedCheat ?? s.HostUrl);
					return string.Format("/ban {0} 30d {1} - {2}", targetPlayer, rule, reason);
				}
			}
			return string.Format("/ban {0} 30d 5.08 - Чит в Zone.Identifier / скрытый поток NTFS ADS", targetPlayer);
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
			sfd.FileName = string.Format("NtfsAdsForensics_{0}_{1:yyyyMMdd_HHmm}.html", targetPlayer, DateTime.Now);

			if (sfd.ShowDialog() == DialogResult.OK)
			{
				try
				{
					StringBuilder sb = new StringBuilder();
					sb.AppendLine("<!DOCTYPE html><html><head><meta charset='utf-8'>");
					sb.AppendLine("<title>Глубокий отчёт NTFS ADS и Zone.Identifier</title>");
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
					sb.AppendLine(string.Format("<h1>📎 Отчёт NTFS ADS &amp; Zone.Identifier (5.01 / 5.08): {0}</h1>", HtmlEsc(targetPlayer)));
					sb.AppendLine(string.Format("<div class='meta'>Дата: {0:dd.MM.yyyy HH:mm:ss} | Файлов: {1} | Потоков: {2} | Zone.Identifier: {3} | Чит-URL: {4} | Пейлоадов: {5} | Нарушений: {6}</div>",
						DateTime.Now,
						lastResult != null ? lastResult.TotalFilesAudited : 0,
						lastResult != null ? lastResult.TotalStreamsFound : allStreams.Count,
						lastResult != null ? lastResult.ZoneIdentifierCount : 0,
						lastResult != null ? lastResult.CheatUrlsCount : 0,
						lastResult != null ? lastResult.HiddenPayloadsCount : 0,
						lastResult != null ? lastResult.ViolationCount : 0));
					sb.AppendLine("<table>");
					sb.AppendLine("<tr><th>#</th><th>Категория</th><th>Путь</th><th>Поток</th><th>Размер</th><th>ZoneId</th><th>HostUrl / Чит</th><th>Правило</th><th>Вердикт</th></tr>");

					int rowIdx = 1;
					foreach (NtfsStreamItem s in allStreams)
					{
						string cls = (s.Severity == CheckSeverity.Critical || s.IsViolation) ? "crit" : ((s.Severity == CheckSeverity.Warning) ? "warn" : "ok");
						string urlOrCheat = !string.IsNullOrEmpty(s.MatchedCheat)
							? string.Format("[{0}] {1}", s.MatchedCheat, s.HostUrl ?? "")
							: (s.HostUrl ?? "—");
						sb.AppendLine(string.Format("<tr class='{0}'><td>{1}</td><td>{2}</td><td>{3}</td><td>{4}</td><td>{5}</td><td>{6}</td><td>{7}</td><td>{8}</td><td>{9}</td></tr>",
							cls, rowIdx++, HtmlEsc(FormatCategoryName(s.Category)), HtmlEsc(s.ParentFilePath ?? "—"), HtmlEsc(s.StreamName ?? "—"),
							HtmlEsc(FormatBytes(s.StreamSizeBytes)), s.ZoneId >= 0 ? s.ZoneId.ToString() : "—",
							HtmlEsc(urlOrCheat), HtmlEsc(s.RuleViolation ?? "—"), HtmlEsc(s.Verdict ?? "—")));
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
