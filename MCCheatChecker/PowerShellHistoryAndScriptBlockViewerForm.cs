using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MCCheatChecker
{
	public class PowerShellHistoryAndScriptBlockViewerForm : Form
	{
		private string targetPlayer;
		private PowerShellScanResult lastResult;
		private List<PsCommandItem> allCommands = new List<PsCommandItem>();
		private PsCommandCategory currentFilter = PsCommandCategory.All;
		private int scanGeneration = 0;
		private bool isScanning = false;

		private Label lblTitle;
		private Label lblSubtitle;
		private Label lblScanStatus;
		private DarkTextBox txtSearch;

		private KpiCard kpiTotalCommands;
		private KpiCard kpiScriptBlocks;
		private KpiCard kpiWipingCommands;
		private KpiCard kpiCheatCommands;
		private KpiCard kpiVerdict;

		private DarkButton btnFilterAll;
		private DarkButton btnFilterWiping;
		private DarkButton btnFilterCheat;
		private DarkButton btnFilterBase64;
		private DarkButton btnFilterSuspicious;
		private DarkButton btnFilterNormal;

		private DarkTabView tabMain;
		private DarkListView lvViolations;
		private DarkListView lvHistory;
		private DarkListView lvScriptBlocks;

		private DarkTabView tabDetails;
		private DarkTextBoxMultiline txtDetailProtocol;
		private DarkTextBoxMultiline txtBanGuide;

		private DarkButton btnRescan;
		private DarkButton btnExportHtml;
		private DarkButton btnCopyBan;
		private DarkButton btnClose;

		public PowerShellHistoryAndScriptBlockViewerForm() : this("")
		{
		}

		public PowerShellHistoryAndScriptBlockViewerForm(string playerName)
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
			this.Text = "🐚 Форензика истории PowerShell и логов ScriptBlock (Tool 97 / Step 94) — MCCheatChecker";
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
			lblTitle.Text = "ГЛУБОКАЯ ФОРЕНЗИКА ИСТОРИИ POWERSHELL (PSREADLINE) И СОБЫТИЙ 4104 / 400 (5.01 / 5.08)";
			lblTitle.Font = Ui.FontTitle(12f, true);
			lblTitle.ForeColor = Ui.AccentPurple;
			lblTitle.AutoSize = true;
			lblTitle.Location = new Point(16, 10);
			pnlHeader.Controls.Add(lblTitle);

			lblSubtitle = new Label();
			lblSubtitle.Text = string.Format("Игрок: {0} | Аудит ConsoleHost_history.txt, Event ID 4104/400/600, декодер Base64/Unicode и выявление зачистки истории PowerShell", targetPlayer);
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

			kpiTotalCommands = new KpiCard("КОМАНД ПРОВЕРЕНО", Ui.AccentTeal, "ConsoleHost + Event Logs");
			kpiTotalCommands.Size = new Size(258, 68);
			kpiTotalCommands.Location = new Point(12, 8);
			kpiTotalCommands.Click += delegate { SetFilter(PsCommandCategory.All); };

			kpiScriptBlocks = new KpiCard("СКРИПТ-БЛОКИ (4104)", Ui.AccentBlue, "Журналы PowerShell 4104 / 400");
			kpiScriptBlocks.Size = new Size(258, 68);
			kpiScriptBlocks.Location = new Point(280, 8);
			kpiScriptBlocks.Click += delegate { if (tabMain != null) tabMain.SelectedIndex = 2; };

			kpiWipingCommands = new KpiCard("ОЧИСТКА И СОКРЫТИЕ", Ui.AccentRed, "Команды зачистки и сброс истории");
			kpiWipingCommands.Size = new Size(258, 68);
			kpiWipingCommands.Location = new Point(548, 8);
			kpiWipingCommands.Click += delegate { SetFilter(PsCommandCategory.WipingAndAntiForensic); };

			kpiCheatCommands = new KpiCard("ЗАГРУЗКА / ЧИТЫ", Ui.AccentOrange, "Чит-URL и скрипты загрузки");
			kpiCheatCommands.Size = new Size(258, 68);
			kpiCheatCommands.Location = new Point(816, 8);
			kpiCheatCommands.Click += delegate { SetFilter(PsCommandCategory.CheatDownloadOrLaunch); };

			kpiVerdict = new KpiCard("ВЕРДИКТ 5.01 / 5.08", Ui.AccentPurple, "Нарушения / очистка истории");
			kpiVerdict.Size = new Size(262, 68);
			kpiVerdict.Location = new Point(1084, 8);
			kpiVerdict.Click += delegate { SetFilter(PsCommandCategory.All); };

			pnlKpis.Controls.Add(kpiTotalCommands);
			pnlKpis.Controls.Add(kpiScriptBlocks);
			pnlKpis.Controls.Add(kpiWipingCommands);
			pnlKpis.Controls.Add(kpiCheatCommands);
			pnlKpis.Controls.Add(kpiVerdict);

			// Filter & Search Panel (6 Filter Buttons)
			Panel pnlFilters = new Panel();
			pnlFilters.Dock = DockStyle.Top;
			pnlFilters.Height = 82;
			pnlFilters.BackColor = Ui.Surface;
			pnlFilters.Padding = new Padding(12, 8, 12, 8);

			btnFilterAll = CreateFilterButton("Все (0)", 12, 8, 100, PsCommandCategory.All);
			btnFilterAll.AccentStyle = true;
			btnFilterWiping = CreateFilterButton("🚨 Очистка и сокрытие (5.08) (0)", 118, 8, 235, PsCommandCategory.WipingAndAntiForensic);
			btnFilterCheat = CreateFilterButton("🔥 Загрузка и запуск читов (0)", 359, 8, 230, PsCommandCategory.CheatDownloadOrLaunch);
			btnFilterBase64 = CreateFilterButton("🔐 Закодированные Base64 (0)", 595, 8, 220, PsCommandCategory.ObfuscatedBase64);
			btnFilterSuspicious = CreateFilterButton("⚠️ Подозрительные команды (0)", 821, 8, 230, PsCommandCategory.SuspiciousCommand);
			btnFilterNormal = CreateFilterButton("📁 Обычные команды (0)", 1057, 8, 210, PsCommandCategory.NormalCommand);

			Label lblSearch = new Label();
			lblSearch.Text = "🔍 Поиск (команда, Base64, профиль):";
			lblSearch.AutoSize = true;
			lblSearch.ForeColor = Ui.TextSecondary;
			lblSearch.Location = new Point(12, 50);

			txtSearch = new DarkTextBox();
			txtSearch.Size = new Size(310, 24);
			txtSearch.Location = new Point(275, 47);
			txtSearch.TextChanged += delegate { ApplyFiltersAndRender(); };

			lblScanStatus = new Label();
			lblScanStatus.Text = "Ожидание анализа истории PowerShell и событий 4104/400...";
			lblScanStatus.AutoSize = true;
			lblScanStatus.ForeColor = Ui.AccentTeal;
			lblScanStatus.Location = new Point(605, 50);

			pnlFilters.Controls.Add(btnFilterAll);
			pnlFilters.Controls.Add(btnFilterWiping);
			pnlFilters.Controls.Add(btnFilterCheat);
			pnlFilters.Controls.Add(btnFilterBase64);
			pnlFilters.Controls.Add(btnFilterSuspicious);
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
			lvViolations.Columns.Add("Источник", 145);
			lvViolations.Columns.Add("Профиль", 120);
			lvViolations.Columns.Add("Время (UTC)", 130);
			lvViolations.Columns.Add("Команда / Скрипт", 360);
			lvViolations.Columns.Add("Base64 Декод", 170);
			lvViolations.Columns.Add("Правило", 70);
			lvViolations.Columns.Add("Вердикт", 210);
			lvViolations.SelectedIndexChanged += delegate { UpdateSelectedCommandDetail(lvViolations); };

			lvHistory = CreateListView();
			lvHistory.Columns.Add("#", 40);
			lvHistory.Columns.Add("Категория", 185);
			lvHistory.Columns.Add("Источник", 150);
			lvHistory.Columns.Add("Профиль Windows", 130);
			lvHistory.Columns.Add("Команда ConsoleHost_history", 470);
			lvHistory.Columns.Add("Декодированный Base64", 180);
			lvHistory.Columns.Add("Вердикт", 200);
			lvHistory.SelectedIndexChanged += delegate { UpdateSelectedCommandDetail(lvHistory); };

			lvScriptBlocks = CreateListView();
			lvScriptBlocks.Columns.Add("#", 40);
			lvScriptBlocks.Columns.Add("Категория", 185);
			lvScriptBlocks.Columns.Add("Событие", 155);
			lvScriptBlocks.Columns.Add("Время (UTC)", 135);
			lvScriptBlocks.Columns.Add("Текст скрипт-блока (4104 / 400 / 600)", 455);
			lvScriptBlocks.Columns.Add("Base64 Декод", 180);
			lvScriptBlocks.Columns.Add("Вердикт", 200);
			lvScriptBlocks.SelectedIndexChanged += delegate { UpdateSelectedCommandDetail(lvScriptBlocks); };

			tabMain.AddPage("Нарушения и читы", lvViolations);
			tabMain.AddPage("История ConsoleHost_history", lvHistory);
			tabMain.AddPage("Логи скрипт-блоков (Event 4104/400)", lvScriptBlocks);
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

			tabDetails.AddPage("Детали команды PowerShell и декодированный Base64", txtDetailProtocol);
			tabDetails.AddPage("Вердикт 5.01 / 5.08 (PowerShell / Зачистка) и Команда бана", txtBanGuide);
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

		private DarkButton CreateFilterButton(string text, int x, int y, int width, PsCommandCategory cat)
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
			txtDetailProtocol.Text = "Выполняется чтение PSReadLine ConsoleHost_history.txt, Event ID 4104/400/600 и декодирование Base64...";
			txtBanGuide.Text = BuildBanSummaryText();
		}

		private void SetFilter(PsCommandCategory cat)
		{
			currentFilter = cat;
			btnFilterAll.AccentStyle = (cat == PsCommandCategory.All);
			btnFilterWiping.AccentStyle = (cat == PsCommandCategory.WipingAndAntiForensic);
			btnFilterCheat.AccentStyle = (cat == PsCommandCategory.CheatDownloadOrLaunch);
			btnFilterBase64.AccentStyle = (cat == PsCommandCategory.ObfuscatedBase64);
			btnFilterSuspicious.AccentStyle = (cat == PsCommandCategory.SuspiciousCommand);
			btnFilterNormal.AccentStyle = (cat == PsCommandCategory.NormalCommand);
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
				lblScanStatus.Text = "⏳ Аудит истории PowerShell (PSReadLine) и журналов ScriptBlock 4104/400...";
			}

			ThreadPool.QueueUserWorkItem(delegate
			{
				PowerShellScanResult res = null;
				Exception scanError = null;
				try
				{
					res = PowerShellHistoryAndScriptBlockForensicsEngine.RunScan(true);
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
							lblScanStatus.Text = "Ошибка аудита PowerShell: " + scanError.Message;
							txtDetailProtocol.Text = scanError.ToString();
							return;
						}
						ApplyScanResult(res);
					});
				}
				catch { }
			});
		}

		private void ApplyScanResult(PowerShellScanResult res)
		{
			lastResult = res ?? new PowerShellScanResult();
			allCommands = lastResult.Commands != null ? new List<PsCommandItem>(lastResult.Commands) : new List<PsCommandItem>();
			allCommands.Sort(delegate(PsCommandItem a, PsCommandItem b)
			{
				if (a.IsViolation != b.IsViolation) return b.IsViolation.CompareTo(a.IsViolation);
				int sev = b.Severity.CompareTo(a.Severity);
				if (sev != 0) return sev;
				return b.TimestampUtc.CompareTo(a.TimestampUtc);
			});

			kpiTotalCommands.SetValue(lastResult.TotalCommandsAudited);
			kpiScriptBlocks.SetValue(lastResult.ScriptBlocksAudited);
			kpiWipingCommands.SetValue(lastResult.WipingCommandsCount);
			kpiCheatCommands.SetValue(lastResult.CheatCommandsCount);
			kpiVerdict.SetValue((lastResult.ViolationCount > 0 || lastResult.HasWiping) ? Math.Max(1, lastResult.ViolationCount) : 0);

			UpdateFilterCounts();

			string dur = string.IsNullOrEmpty(lastResult.ScanDurationMs) ? "0" : lastResult.ScanDurationMs;
			if (lastResult.ViolationCount > 0 || lastResult.HasWiping)
			{
				lblScanStatus.ForeColor = Ui.AccentRed;
				lblScanStatus.Text = string.Format("Готово ({0} мс) | 🚨 УЛИКИ В POWERSHELL: {1} (Зачистка: {2}, Читы: {3}, Base64: {4})",
					dur, lastResult.ViolationCount, lastResult.WipingCommandsCount, lastResult.CheatCommandsCount, lastResult.ObfuscatedCommandsCount);
			}
			else
			{
				lblScanStatus.ForeColor = Ui.AccentGreen;
				lblScanStatus.Text = string.Format("Готово ({0} мс) | 🟢 Файлов истории: {1}, Команд: {2}, ScriptBlock: {3} — Нарушений нет",
					dur, lastResult.HistoryFilesAudited, lastResult.TotalCommandsAudited, lastResult.ScriptBlocksAudited);
			}

			txtDetailProtocol.Text = BuildGlobalSummaryText();
			txtBanGuide.Text = BuildBanSummaryText();
			ApplyFiltersAndRender();
		}

		private void UpdateFilterCounts()
		{
			int cAll = allCommands.Count;
			int cWipe = 0;
			int cCheat = 0;
			int cB64 = 0;
			int cSusp = 0;
			int cNorm = 0;

			foreach (PsCommandItem c in allCommands)
			{
				if (c.Category == PsCommandCategory.WipingAndAntiForensic) cWipe++;
				else if (c.Category == PsCommandCategory.CheatDownloadOrLaunch) cCheat++;
				else if (c.Category == PsCommandCategory.ObfuscatedBase64) cB64++;
				else if (c.Category == PsCommandCategory.SuspiciousCommand) cSusp++;
				else if (c.Category == PsCommandCategory.NormalCommand) cNorm++;
			}

			btnFilterAll.Text = string.Format("Все ({0})", cAll);
			btnFilterWiping.Text = string.Format("🚨 Очистка и сокрытие (5.08) ({0})", cWipe);
			btnFilterCheat.Text = string.Format("🔥 Загрузка и запуск читов ({0})", cCheat);
			btnFilterBase64.Text = string.Format("🔐 Закодированные Base64 ({0})", cB64);
			btnFilterSuspicious.Text = string.Format("⚠️ Подозрительные команды ({0})", cSusp);
			btnFilterNormal.Text = string.Format("📁 Обычные команды ({0})", cNorm);
		}

		private void ApplyFiltersAndRender()
		{
			string search = (txtSearch != null && txtSearch.Text != null) ? txtSearch.Text.Trim() : "";

			// 1. Violations & Cheats tab
			lvViolations.BeginUpdate();
			lvViolations.Items.Clear();
			int idx = 1;
			foreach (PsCommandItem c in allCommands)
			{
				bool isRel = c.IsViolation ||
							 c.Category == PsCommandCategory.WipingAndAntiForensic ||
							 c.Category == PsCommandCategory.CheatDownloadOrLaunch ||
							 c.Category == PsCommandCategory.ObfuscatedBase64;
				if (!isRel) continue;
				if (!MatchesFilterAndSearch(c, search)) continue;
				ListViewItem lvi = new ListViewItem(idx.ToString());
				lvi.SubItems.Add(FormatCategoryName(c.Category));
				lvi.SubItems.Add(c.SourceType ?? "—");
				lvi.SubItems.Add(string.IsNullOrEmpty(c.UserProfile) ? "—" : c.UserProfile);
				lvi.SubItems.Add(FormatUtc(c.TimestampUtc));
				lvi.SubItems.Add(ClipText(c.CommandLine, 140));
				lvi.SubItems.Add(string.IsNullOrEmpty(c.DecodedPayload) ? "—" : ClipText(c.DecodedPayload, 90));
				lvi.SubItems.Add(string.IsNullOrEmpty(c.RuleViolation) ? "5.08" : c.RuleViolation);
				lvi.SubItems.Add(c.Verdict ?? "—");
				lvi.ForeColor = GetSeverityColor(c.Severity, c.IsViolation);
				lvi.Tag = c;
				lvViolations.Items.Add(lvi);
				idx++;
			}
			lvViolations.EndUpdate();

			// 2. ConsoleHost_history tab
			lvHistory.BeginUpdate();
			lvHistory.Items.Clear();
			idx = 1;
			foreach (PsCommandItem c in allCommands)
			{
				bool isHist = ContainsIgnoreCase(c.SourceType, "ConsoleHost") ||
							  ContainsIgnoreCase(c.SourceType, "PSReadLine");
				if (!isHist) continue;
				if (!MatchesFilterAndSearch(c, search)) continue;
				ListViewItem lvi = new ListViewItem(idx.ToString());
				lvi.SubItems.Add(FormatCategoryName(c.Category));
				lvi.SubItems.Add(c.SourceType ?? "ConsoleHost_history");
				lvi.SubItems.Add(string.IsNullOrEmpty(c.UserProfile) ? "—" : c.UserProfile);
				lvi.SubItems.Add(ClipText(c.CommandLine, 180));
				lvi.SubItems.Add(string.IsNullOrEmpty(c.DecodedPayload) ? "—" : ClipText(c.DecodedPayload, 100));
				lvi.SubItems.Add(c.Verdict ?? "—");
				lvi.ForeColor = GetSeverityColor(c.Severity, c.IsViolation);
				lvi.Tag = c;
				lvHistory.Items.Add(lvi);
				idx++;
			}
			lvHistory.EndUpdate();

			// 3. ScriptBlock / Event Logs (4104/400/600) tab
			lvScriptBlocks.BeginUpdate();
			lvScriptBlocks.Items.Clear();
			idx = 1;
			foreach (PsCommandItem c in allCommands)
			{
				bool isEvt = ContainsIgnoreCase(c.SourceType, "Event");
				if (!isEvt) continue;
				if (!MatchesFilterAndSearch(c, search)) continue;
				ListViewItem lvi = new ListViewItem(idx.ToString());
				lvi.SubItems.Add(FormatCategoryName(c.Category));
				lvi.SubItems.Add(c.SourceType ?? "Event 4104");
				lvi.SubItems.Add(FormatUtc(c.TimestampUtc));
				lvi.SubItems.Add(ClipText(c.CommandLine, 180));
				lvi.SubItems.Add(string.IsNullOrEmpty(c.DecodedPayload) ? "—" : ClipText(c.DecodedPayload, 100));
				lvi.SubItems.Add(c.Verdict ?? "—");
				lvi.ForeColor = GetSeverityColor(c.Severity, c.IsViolation);
				lvi.Tag = c;
				lvScriptBlocks.Items.Add(lvi);
				idx++;
			}
			lvScriptBlocks.EndUpdate();

			if (isScanning && lvHistory.Items.Count == 0 && lvScriptBlocks.Items.Count == 0)
			{
				txtDetailProtocol.Text = "⏳ Выполняется анализ истории ConsoleHost_history.txt и событий 4104/400...";
			}
		}

		private bool MatchesFilterAndSearch(PsCommandItem c, string search)
		{
			if (currentFilter != PsCommandCategory.All && c.Category != currentFilter) return false;
			if (!string.IsNullOrEmpty(search))
			{
				return ContainsIgnoreCase(c.CommandLine, search) ||
					   ContainsIgnoreCase(c.DecodedPayload, search) ||
					   ContainsIgnoreCase(c.SourceType, search) ||
					   ContainsIgnoreCase(c.UserProfile, search) ||
					   ContainsIgnoreCase(c.RuleViolation, search) ||
					   ContainsIgnoreCase(c.Verdict, search);
			}
			return true;
		}

		private static bool ContainsIgnoreCase(string source, string term)
		{
			if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(term)) return false;
			return source.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
		}

		private static string ClipText(string text, int maxLen)
		{
			if (string.IsNullOrEmpty(text)) return "—";
			string single = text.Replace("\r\n", " ").Replace("\n", " ").Replace("\r", " ").Trim();
			if (single.Length <= maxLen) return single;
			return single.Substring(0, maxLen - 3) + "...";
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

		private static string FormatCategoryName(PsCommandCategory cat)
		{
			switch (cat)
			{
				case PsCommandCategory.WipingAndAntiForensic: return "🚨 Очистка и анти-форензика";
				case PsCommandCategory.CheatDownloadOrLaunch: return "🔥 Загрузка / запуск чита";
				case PsCommandCategory.ObfuscatedBase64: return "🔐 Обфускация Base64";
				case PsCommandCategory.SuspiciousCommand: return "⚠️ Подозрительная команда";
				case PsCommandCategory.NormalCommand: return "📁 Обычная команда";
				default: return "📋 Все";
			}
		}

		private void UpdateSelectedCommandDetail(DarkListView sourceLv)
		{
			if (sourceLv == null || sourceLv.SelectedItems.Count == 0) return;
			PsCommandItem c = sourceLv.SelectedItems[0].Tag as PsCommandItem;
			if (c == null) return;

			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== КАРТОЧКА КОМАНДЫ / СКРИПТ-БЛОКА POWERSHELL ===");
			sb.AppendLine(string.Format("Источник:           {0}", c.SourceType));
			sb.AppendLine(string.Format("Профиль Windows:    {0}", string.IsNullOrEmpty(c.UserProfile) ? "—" : c.UserProfile));
			sb.AppendLine(string.Format("Время (UTC):        {0}", FormatUtc(c.TimestampUtc)));
			sb.AppendLine(string.Format("Категория:          {0}", FormatCategoryName(c.Category)));
			sb.AppendLine(string.Format("Правило / Вердикт:  {0} — {1}", string.IsNullOrEmpty(c.RuleViolation) ? "ИНФО" : c.RuleViolation, c.Verdict));
			sb.AppendLine();
			sb.AppendLine("--- ИСХОДНАЯ КОМАНДА / СКРИПТ-БЛОК ---");
			sb.AppendLine(c.CommandLine ?? "");
			if (!string.IsNullOrEmpty(c.DecodedPayload))
			{
				sb.AppendLine();
				sb.AppendLine("--- ДЕКОДИРОВАННЫЙ BASE64 / UNICODE ПЕЙЛОАД ---");
				sb.AppendLine(c.DecodedPayload);
			}
			txtDetailProtocol.Text = sb.ToString();
		}

		private string BuildGlobalSummaryText()
		{
			if (lastResult == null) return "Нет данных.";
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== СВОДКА ФОРЕНЗИКИ POWERSHELL И SCRIPTBLOCK 4104 (TOOL 97 / STEP 94) ===");
			sb.AppendLine(string.Format("Время проверки (UTC):          {0}", FormatUtc(lastResult.ScanTimeUtc)));
			sb.AppendLine(string.Format("Файлов ConsoleHost_history:    {0}", lastResult.HistoryFilesAudited));
			sb.AppendLine(string.Format("Всего команд и блоков:         {0}", lastResult.TotalCommandsAudited));
			sb.AppendLine(string.Format("Скрипт-блоков (4104/400/600):  {0}", lastResult.ScriptBlocksAudited));
			sb.AppendLine(string.Format("Команд зачистки (5.08):        {0}", lastResult.WipingCommandsCount));
			sb.AppendLine(string.Format("Чит-загрузок / запуска:        {0}", lastResult.CheatCommandsCount));
			sb.AppendLine(string.Format("Закодированных Base64 команд:  {0}", lastResult.ObfuscatedCommandsCount));
			sb.AppendLine(string.Format("Очистка истории PSReadLine:    {0}", lastResult.HasWiping ? "ДА (БАН 5.08)" : "Нет"));
			sb.AppendLine(string.Format("Нарушений (5.01 / 5.08):       {0}", lastResult.ViolationCount));
			sb.AppendLine(string.Format("Общий вердикт:                 {0}", string.IsNullOrEmpty(lastResult.OverallVerdict) ? "Чисто" : lastResult.OverallVerdict));
			return sb.ToString();
		}

		private string BuildBanSummaryText()
		{
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== ВЕРДИКТ ПО СТАТЬЯМ 5.01 / 5.08 (POWERSHELL HISTORY И SCRIPTBLOCK) ===");
			if (lastResult != null && (lastResult.ViolationCount > 0 || lastResult.HasWiping))
			{
				sb.AppendLine("🚨 В ИСТОРИИ POWERSHELL ИЛИ ЖУРНАЛАХ SCRIPTBLOCK ВЫЯВЛЕНЫ УЛИКИ ЗАЧИСТКИ / ЧИТОВ!");
				sb.AppendLine("Рекомендуемая команда бана:");
				sb.AppendLine(BuildBanCommand());
			}
			else
			{
				sb.AppendLine("🟢 Аудит ConsoleHost_history.txt и событий PowerShell 4104/400/600 не выявил команд зачистки и загрузки читов.");
			}
			sb.AppendLine();
			sb.AppendLine("Принцип криминалистики PowerShell:");
			sb.AppendLine(" - Каждая команда в интерактивном PowerShell сохраняется в ConsoleHost_history.txt.");
			sb.AppendLine(" - Даже если игрок очистил ConsoleHost_history.txt, события EngineLifecycle (400/600) и ScriptBlock (4104) фиксируют активность и полные тексты скриптов.");
			sb.AppendLine(" - Обфускация -enc / -EncodedCommand / FromBase64String автоматически декодируется для проверки на чит-домены и команды зачистки USN/журналов.");
			return sb.ToString();
		}

		private string BuildBanCommand()
		{
			if (lastResult != null && lastResult.HasWiping)
			{
				return string.Format("/ban {0} 30d 5.08 - Очистка истории PowerShell (ConsoleHost_history) или анти-форензик команды", targetPlayer);
			}
			foreach (PsCommandItem c in allCommands)
			{
				if (c.IsViolation)
				{
					string rule = string.IsNullOrEmpty(c.RuleViolation) ? "5.08" : c.RuleViolation;
					return string.Format("/ban {0} 30d {1} - PowerShell [{2}]: {3}", targetPlayer, rule, c.SourceType ?? "PS", ClipText(c.CommandLine, 60));
				}
			}
			return string.Format("/ban {0} 30d 5.08 - Анти-форензика или загрузка чита через PowerShell", targetPlayer);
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
			sfd.FileName = string.Format("PowerShellForensics_{0}_{1:yyyyMMdd_HHmm}.html", targetPlayer, DateTime.Now);

			if (sfd.ShowDialog() == DialogResult.OK)
			{
				try
				{
					StringBuilder sb = new StringBuilder();
					sb.AppendLine("<!DOCTYPE html><html><head><meta charset='utf-8'>");
					sb.AppendLine("<title>Отчёт форензики PowerShell и ScriptBlock 4104</title>");
					sb.AppendLine("<style>");
					sb.AppendLine("body { background: #0c1017; color: #c9d1d9; font-family: 'Segoe UI', Tahoma, sans-serif; padding: 22px; }");
					sb.AppendLine("h1 { color: #a371f7; margin-bottom: 6px; }");
					sb.AppendLine(".meta { color: #8b949e; margin-bottom: 18px; }");
					sb.AppendLine("table { width: 100%; border-collapse: collapse; margin-top: 16px; font-size: 13px; }");
					sb.AppendLine("th, td { border: 1px solid #30363d; padding: 8px 10px; text-align: left; word-break: break-word; }");
					sb.AppendLine("th { background: #161b22; color: #8b949e; }");
					sb.AppendLine("tr:nth-child(even) { background: #111620; }");
					sb.AppendLine(".crit { color: #f85149; font-weight: bold; }");
					sb.AppendLine(".warn { color: #ffa726; }");
					sb.AppendLine(".ok { color: #66bb6a; }");
					sb.AppendLine("</style></head><body>");
					sb.AppendLine(string.Format("<h1>🐚 Отчёт PowerShell History &amp; ScriptBlock 4104 (5.01 / 5.08): {0}</h1>", HtmlEsc(targetPlayer)));
					sb.AppendLine(string.Format("<div class='meta'>Дата: {0:dd.MM.yyyy HH:mm:ss} | Историй: {1} | Команд: {2} | ScriptBlock: {3} | Зачистка: {4} | Читы: {5} | Нарушений: {6}</div>",
						DateTime.Now,
						lastResult != null ? lastResult.HistoryFilesAudited : 0,
						lastResult != null ? lastResult.TotalCommandsAudited : allCommands.Count,
						lastResult != null ? lastResult.ScriptBlocksAudited : 0,
						lastResult != null ? lastResult.WipingCommandsCount : 0,
						lastResult != null ? lastResult.CheatCommandsCount : 0,
						lastResult != null ? lastResult.ViolationCount : 0));
					sb.AppendLine("<table>");
					sb.AppendLine("<tr><th>#</th><th>Категория</th><th>Источник</th><th>Профиль</th><th>Время UTC</th><th>Команда</th><th>Base64 Декод</th><th>Правило</th><th>Вердикт</th></tr>");

					int rowIdx = 1;
					foreach (PsCommandItem c in allCommands)
					{
						string cls = (c.Severity == CheckSeverity.Critical || c.IsViolation) ? "crit" : ((c.Severity == CheckSeverity.Warning) ? "warn" : "ok");
						sb.AppendLine(string.Format("<tr class='{0}'><td>{1}</td><td>{2}</td><td>{3}</td><td>{4}</td><td>{5}</td><td>{6}</td><td>{7}</td><td>{8}</td><td>{9}</td></tr>",
							cls, rowIdx++, HtmlEsc(FormatCategoryName(c.Category)), HtmlEsc(c.SourceType ?? "—"), HtmlEsc(c.UserProfile ?? "—"),
							HtmlEsc(FormatUtc(c.TimestampUtc)), HtmlEsc(ClipText(c.CommandLine, 300)),
							HtmlEsc(string.IsNullOrEmpty(c.DecodedPayload) ? "—" : ClipText(c.DecodedPayload, 200)),
							HtmlEsc(c.RuleViolation ?? "—"), HtmlEsc(c.Verdict ?? "—")));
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
