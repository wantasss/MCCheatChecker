using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MCCheatChecker
{
	public class WindowsMultiAccountAndHiddenProfileViewerForm : Form
	{
		private string targetPlayer;
		private MultiAccountScanSummary lastSummary;
		private List<MultiAccountEvidenceItem> allItems = new List<MultiAccountEvidenceItem>();
		private List<MultiAccountEvidenceItem> filteredItems = new List<MultiAccountEvidenceItem>();
		private MultiAccountCategory currentFilter = MultiAccountCategory.All;
		private int scanGeneration = 0;
		private bool isScanning = false;

		private Label lblTitle;
		private Label lblSubtitle;
		private Label lblScanStatus;
		private DarkTextBox txtSearch;
		private DarkListView lvItems;

		private KpiCard kpiTotal;
		private KpiCard kpiViolations;
		private KpiCard kpiWinUsers;
		private KpiCard kpiHiddenSessions;
		private KpiCard kpiCrossMcMs;
		private KpiCard kpiLaunchers;

		private DarkButton btnFilterAll;
		private DarkButton btnFilterViolations;
		private DarkButton btnFilterWinUsers;
		private DarkButton btnFilterHiddenSessions;
		private DarkButton btnFilterCrossProfile;
		private DarkButton btnFilterMsXbox;
		private DarkButton btnFilterLaunchers;

		private DarkTabView tabDetails;
		private DarkTextBoxMultiline txtDetailProtocol;
		private DarkTextBoxMultiline txtRawDumpTab;
		private DarkTextBoxMultiline txtBanAndGuideTab;

		private DarkButton btnCopyBan;
		private DarkButton btnCopyDiscord;
		private DarkButton btnExportHtml;
		private DarkButton btnRescan;
		private DarkButton btnClose;

		public WindowsMultiAccountAndHiddenProfileViewerForm() : this("")
		{
		}

		public WindowsMultiAccountAndHiddenProfileViewerForm(string player)
		{
			this.targetPlayer = string.IsNullOrEmpty(player) ? "DefaultPlayer" : player;
			InitializeComponentCustom();
			PopulateInitialPlaceholders();
			this.Load += delegate
			{
				StartAsyncScan();
			};
		}

		private void InitializeComponentCustom()
		{
			this.Text = "👥 Инспектор мультиаккаунтов и скрытых профилей Windows (Tool 90 / Step 87) — MCCheatChecker";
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
			lblTitle.Text = "ИНСПЕКТОР МУЛЬТИАККАУНТОВ И СКРЫТЫХ ПРОФИЛЕЙ WINDOWS (5.01 / 5.08)";
			lblTitle.Font = Ui.FontTitle(12f, true);
			lblTitle.ForeColor = Ui.AccentTeal;
			lblTitle.AutoSize = true;
			lblTitle.Location = new Point(16, 10);
			pnlHeader.Controls.Add(lblTitle);

			lblSubtitle = new Label();
			lblSubtitle.Text = string.Format("Игрок: {0} | Локальные пользователи Windows, скрытые профили входа, активные/фоновые сессии, кросс-профили MC, MS/Xbox и альт-аккаунты лаунчеров", targetPlayer);
			lblSubtitle.Font = Ui.FontBody(8.8f);
			lblSubtitle.ForeColor = Ui.TextSecondary;
			lblSubtitle.AutoSize = true;
			lblSubtitle.Location = new Point(17, 38);
			pnlHeader.Controls.Add(lblSubtitle);

			// KPI Panel
			Panel pnlKpis = new Panel();
			pnlKpis.Dock = DockStyle.Top;
			pnlKpis.Height = 86;
			pnlKpis.BackColor = Ui.Backdrop;
			pnlKpis.Padding = new Padding(10, 8, 10, 8);

			kpiTotal = new KpiCard("ВСЕГО ЗАПИСЕЙ", Ui.AccentTeal, "Полный аудит ОС и профилей");
			kpiTotal.Size = new Size(215, 68);
			kpiTotal.Location = new Point(12, 8);
			kpiTotal.Click += delegate { SetFilter(MultiAccountCategory.All); };

			kpiViolations = new KpiCard("НАРУШЕНИЯ (5.01/5.08)", Ui.AccentRed, "Скрытый вход / 2-я сессия / читы");
			kpiViolations.Size = new Size(215, 68);
			kpiViolations.Location = new Point(235, 8);
			kpiViolations.Click += delegate { SetFilter(MultiAccountCategory.Violations); };

			kpiWinUsers = new KpiCard("ПОЛЬЗОВАТЕЛИ WIN", Ui.AccentBlue, "Локальные учётки и ProfileList");
			kpiWinUsers.Size = new Size(215, 68);
			kpiWinUsers.Location = new Point(458, 8);
			kpiWinUsers.Click += delegate { SetFilter(MultiAccountCategory.WindowsUsers); };

			kpiHiddenSessions = new KpiCard("СКРЫТЫЕ / СЕССИИ", Ui.AccentOrange, "Скрытые учётки и WTS сессии");
			kpiHiddenSessions.Size = new Size(215, 68);
			kpiHiddenSessions.Location = new Point(681, 8);
			kpiHiddenSessions.Click += delegate { SetFilter(MultiAccountCategory.HiddenOrSessions); };

			kpiCrossMcMs = new KpiCard("КРОСС-MC / MS XBOX", Ui.AccentPurple, "Другие профили MC и Xbox");
			kpiCrossMcMs.Size = new Size(215, 68);
			kpiCrossMcMs.Location = new Point(904, 8);
			kpiCrossMcMs.Click += delegate { SetFilter(MultiAccountCategory.CrossProfileMc); };

			kpiLaunchers = new KpiCard("ЛАУНЧЕРЫ И АЛЬТЫ", Ui.AccentGreen, "MC аккаунты и профили ДС");
			kpiLaunchers.Size = new Size(220, 68);
			kpiLaunchers.Location = new Point(1127, 8);
			kpiLaunchers.Click += delegate { SetFilter(MultiAccountCategory.LauncherAndDiscord); };

			pnlKpis.Controls.Add(kpiTotal);
			pnlKpis.Controls.Add(kpiViolations);
			pnlKpis.Controls.Add(kpiWinUsers);
			pnlKpis.Controls.Add(kpiHiddenSessions);
			pnlKpis.Controls.Add(kpiCrossMcMs);
			pnlKpis.Controls.Add(kpiLaunchers);

			// Filter & Search Panel
			Panel pnlFilters = new Panel();
			pnlFilters.Dock = DockStyle.Top;
			pnlFilters.Height = 82;
			pnlFilters.BackColor = Ui.Surface;
			pnlFilters.Padding = new Padding(12, 8, 12, 8);

			btnFilterAll = CreateFilterButton("Все (0)", 12, 8, 112, MultiAccountCategory.All);
			btnFilterAll.AccentStyle = true;
			btnFilterViolations = CreateFilterButton("🚨 Нарушения (0)", 130, 8, 152, MultiAccountCategory.Violations);
			btnFilterWinUsers = CreateFilterButton("👤 Профили Win (0)", 288, 8, 166, MultiAccountCategory.WindowsUsers);
			btnFilterHiddenSessions = CreateFilterButton("🕵️ Скрытые/Сессии (0)", 460, 8, 184, MultiAccountCategory.HiddenOrSessions);
			btnFilterCrossProfile = CreateFilterButton("📁 Кросс-MC (0)", 650, 8, 154, MultiAccountCategory.CrossProfileMc);
			btnFilterMsXbox = CreateFilterButton("🎮 MS / Xbox (0)", 810, 8, 148, MultiAccountCategory.MicrosoftXbox);
			btnFilterLaunchers = CreateFilterButton("🧩 Лаунчеры/ДС (0)", 964, 8, 174, MultiAccountCategory.LauncherAndDiscord);

			Label lblSearch = new Label();
			lblSearch.Text = "🔍 Поиск (аккаунт, профиль, путь, статус):";
			lblSearch.AutoSize = true;
			lblSearch.ForeColor = Ui.TextSecondary;
			lblSearch.Location = new Point(12, 50);

			txtSearch = new DarkTextBox();
			txtSearch.Size = new Size(330, 24);
			txtSearch.Location = new Point(295, 47);
			txtSearch.TextChanged += delegate { ApplyFilters(); };

			lblScanStatus = new Label();
			lblScanStatus.Text = "Ожидание запуска аудита мультиаккаунтов Windows...";
			lblScanStatus.AutoSize = true;
			lblScanStatus.ForeColor = Ui.AccentTeal;
			lblScanStatus.Location = new Point(645, 50);

			pnlFilters.Controls.Add(btnFilterAll);
			pnlFilters.Controls.Add(btnFilterViolations);
			pnlFilters.Controls.Add(btnFilterWinUsers);
			pnlFilters.Controls.Add(btnFilterHiddenSessions);
			pnlFilters.Controls.Add(btnFilterCrossProfile);
			pnlFilters.Controls.Add(btnFilterMsXbox);
			pnlFilters.Controls.Add(btnFilterLaunchers);
			pnlFilters.Controls.Add(lblSearch);
			pnlFilters.Controls.Add(txtSearch);
			pnlFilters.Controls.Add(lblScanStatus);

			// SplitContainer: ListView on top, Detail Tabs on bottom
			DarkSplitContainer splitMain = new DarkSplitContainer();
			splitMain.Dock = DockStyle.Fill;
			splitMain.Orientation = Orientation.Horizontal;
			splitMain.SplitterDistance = 360;
			splitMain.SplitterWidth = 6;
			splitMain.BackColor = Ui.Border;

			// Top Panel: ListView
			lvItems = new DarkListView();
			lvItems.Dock = DockStyle.Fill;
			lvItems.View = View.Details;
			lvItems.FullRowSelect = true;
			lvItems.GridLines = true;
			lvItems.MultiSelect = false;

			lvItems.Columns.Add("#", 44);
			lvItems.Columns.Add("Аккаунт / Цель", 195);
			lvItems.Columns.Add("Категория", 145);
			lvItems.Columns.Add("Источник", 155);
			lvItems.Columns.Add("Профиль / Путь", 265);
			lvItems.Columns.Add("Время / Статус", 155);
			lvItems.Columns.Add("Уровень", 90);
			lvItems.Columns.Add("Правило", 80);
			lvItems.Columns.Add("Вердикт", 215);

			lvItems.SelectedIndexChanged += delegate { UpdateSelectedDetail(); };
			splitMain.Panel1.Controls.Add(lvItems);

			// Bottom Panel: Details TabControl
			tabDetails = new DarkTabView();
			tabDetails.Dock = DockStyle.Fill;

			txtDetailProtocol = new DarkTextBoxMultiline();
			txtDetailProtocol.Dock = DockStyle.Fill;
			txtDetailProtocol.ReadOnly = true;

			txtRawDumpTab = new DarkTextBoxMultiline();
			txtRawDumpTab.Dock = DockStyle.Fill;
			txtRawDumpTab.ReadOnly = true;

			txtBanAndGuideTab = new DarkTextBoxMultiline();
			txtBanAndGuideTab.Dock = DockStyle.Fill;
			txtBanAndGuideTab.ReadOnly = true;

			tabDetails.AddPage("Протокол аккаунта / профиля", txtDetailProtocol);
			tabDetails.AddPage("Пути профилей и телеметрия ОС", txtRawDumpTab);
			tabDetails.AddPage("Регламент мультиаккаунтов Windows и Команда бана", txtBanAndGuideTab);

			splitMain.Panel2.Controls.Add(tabDetails);

			// Bottom Button Bar
			Panel pnlBottom = new Panel();
			pnlBottom.Dock = DockStyle.Bottom;
			pnlBottom.Height = 52;
			pnlBottom.BackColor = Ui.Surface;
			pnlBottom.Padding = new Padding(12, 10, 12, 10);

			btnCopyBan = new DarkButton();
			btnCopyBan.Text = "📋 Скопировать команду бана";
			btnCopyBan.Size = new Size(215, 32);
			btnCopyBan.Location = new Point(12, 10);
			btnCopyBan.Click += delegate { CopyBanCommand(); };

			btnCopyDiscord = new DarkButton();
			btnCopyDiscord.Text = "💬 Discord отчет";
			btnCopyDiscord.Size = new Size(155, 32);
			btnCopyDiscord.Location = new Point(235, 10);
			btnCopyDiscord.Click += delegate { CopyDiscordSummary(); };

			btnExportHtml = new DarkButton();
			btnExportHtml.Text = "📄 Экспорт HTML";
			btnExportHtml.Size = new Size(145, 32);
			btnExportHtml.Location = new Point(398, 10);
			btnExportHtml.Click += delegate { ExportHtmlReport(); };

			btnRescan = new DarkButton();
			btnRescan.Text = "🔄 Пересканировать (F5)";
			btnRescan.Size = new Size(180, 32);
			btnRescan.Location = new Point(551, 10);
			btnRescan.Click += delegate { StartAsyncScan(); };

			btnClose = new DarkButton();
			btnClose.Text = "❌ Закрыть";
			btnClose.Size = new Size(105, 32);
			btnClose.Location = new Point(739, 10);
			btnClose.Click += delegate { this.Close(); };

			pnlBottom.Controls.Add(btnCopyBan);
			pnlBottom.Controls.Add(btnCopyDiscord);
			pnlBottom.Controls.Add(btnExportHtml);
			pnlBottom.Controls.Add(btnRescan);
			pnlBottom.Controls.Add(btnClose);

			this.Controls.Add(splitMain);
			this.Controls.Add(pnlFilters);
			this.Controls.Add(pnlKpis);
			this.Controls.Add(pnlHeader);
			this.Controls.Add(pnlBottom);
		}

		private DarkButton CreateFilterButton(string text, int x, int y, int width, MultiAccountCategory category)
		{
			DarkButton btn = new DarkButton();
			btn.Text = text;
			btn.Size = new Size(width, 30);
			btn.Location = new Point(x, y);
			btn.Click += delegate { SetFilter(category); };
			return btn;
		}

		private void PopulateInitialPlaceholders()
		{
			txtDetailProtocol.Text = "Запуск глубокого аудита учётных записей Windows, скрытых профилей, активных сессий и альт-аккаунтов...";
			txtRawDumpTab.Text = "Сбор телеметрии локальных профилей и сессий ОС...";
			txtBanAndGuideTab.Text = BuildBanAndManualGuide(null);
		}

		private void SetFilter(MultiAccountCategory category)
		{
			currentFilter = category;
			UpdateFilterButtonHighlights();
			ApplyFilters();
		}

		private void UpdateFilterButtonHighlights()
		{
			btnFilterAll.AccentStyle = (currentFilter == MultiAccountCategory.All);
			btnFilterViolations.AccentStyle = (currentFilter == MultiAccountCategory.Violations);
			btnFilterWinUsers.AccentStyle = (currentFilter == MultiAccountCategory.WindowsUsers);
			btnFilterHiddenSessions.AccentStyle = (currentFilter == MultiAccountCategory.HiddenOrSessions);
			btnFilterCrossProfile.AccentStyle = (currentFilter == MultiAccountCategory.CrossProfileMc);
			btnFilterMsXbox.AccentStyle = (currentFilter == MultiAccountCategory.MicrosoftXbox);
			btnFilterLaunchers.AccentStyle = (currentFilter == MultiAccountCategory.LauncherAndDiscord);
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
				lblScanStatus.Text = "⏳ Проверка профилей Windows, WTS-сессий, кросс-профилей MC, MS/Xbox и лаунчеров...";
			}

			ThreadPool.QueueUserWorkItem(delegate
			{
				MultiAccountScanSummary summary = null;
				Exception scanError = null;
				try
				{
					summary = WindowsMultiAccountForensicsEngine.RunScan(true);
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
							btnRescan.Text = "🔄 Пересканировать (F5)";
						}
						if (scanError != null)
						{
							lblScanStatus.ForeColor = Ui.AccentRed;
							lblScanStatus.Text = "Ошибка сканирования: " + scanError.Message;
							txtDetailProtocol.Text = "Ошибка при выполнении WindowsMultiAccountForensicsEngine.RunScan:\r\n" + scanError.ToString();
							return;
						}
						ApplyScanSummary(summary);
					});
				}
				catch { }
			});
		}

		private void ApplyScanSummary(MultiAccountScanSummary summary)
		{
			lastSummary = summary ?? new MultiAccountScanSummary();
			allItems = lastSummary.Items != null ? new List<MultiAccountEvidenceItem>(lastSummary.Items) : new List<MultiAccountEvidenceItem>();

			allItems.Sort(delegate(MultiAccountEvidenceItem a, MultiAccountEvidenceItem b)
			{
				if (a.IsViolation != b.IsViolation) return b.IsViolation.CompareTo(a.IsViolation);
				int sevCmp = b.Severity.CompareTo(a.Severity);
				if (sevCmp != 0) return sevCmp;
				return string.Compare(a.AccountOrTarget ?? "", b.AccountOrTarget ?? "", StringComparison.OrdinalIgnoreCase);
			});

			kpiTotal.SetValue(lastSummary.TotalItems);
			kpiViolations.SetValue(lastSummary.ViolationCount);
			kpiWinUsers.SetValue(lastSummary.WindowsUserCount);
			kpiHiddenSessions.SetValue(lastSummary.HiddenOrDualSessionCount);
			kpiCrossMcMs.SetValue(lastSummary.CrossProfileHitCount + lastSummary.MicrosoftAccountCount);
			kpiLaunchers.SetValue(lastSummary.McAltAccountCount);

			UpdateFilterButtonCounts();

			string dur = string.IsNullOrEmpty(lastSummary.ScanDurationMs) ? "0" : lastSummary.ScanDurationMs;
			if (lastSummary.ViolationCount > 0)
			{
				lblScanStatus.ForeColor = Ui.AccentRed;
				lblScanStatus.Text = string.Format("Готово ({0} мс) | 🚨 Найдено нарушений / скрытых профилей: {1}", dur, lastSummary.ViolationCount);
			}
			else if (lastSummary.HiddenOrDualSessionCount > 0 || lastSummary.CrossProfileHitCount > 0)
			{
				lblScanStatus.ForeColor = Ui.AccentOrange;
				lblScanStatus.Text = string.Format("Готово ({0} мс) | ⚠️ Профили/сессии требуют внимания (Windows: {1}, альты: {2})", dur, lastSummary.WindowsUserCount, lastSummary.McAltAccountCount);
			}
			else
			{
				lblScanStatus.ForeColor = Ui.AccentGreen;
				lblScanStatus.Text = string.Format("Готово ({0} мс) | 🟢 Скрытых профилей и вторых аккаунтов с читами не выявлено", dur);
			}

			ApplyFilters();
		}

		private void UpdateFilterButtonCounts()
		{
			int cAll = allItems.Count;
			int cViol = 0;
			int cWin = 0;
			int cHidden = 0;
			int cCross = 0;
			int cMs = 0;
			int cLaunch = 0;

			foreach (MultiAccountEvidenceItem it in allItems)
			{
				if (it.IsViolation || it.Category == MultiAccountCategory.Violations) cViol++;
				if (it.Category == MultiAccountCategory.WindowsUsers) cWin++;
				else if (it.Category == MultiAccountCategory.HiddenOrSessions) cHidden++;
				else if (it.Category == MultiAccountCategory.CrossProfileMc) cCross++;
				else if (it.Category == MultiAccountCategory.MicrosoftXbox) cMs++;
				else if (it.Category == MultiAccountCategory.LauncherAndDiscord) cLaunch++;
			}

			btnFilterAll.Text = string.Format("Все ({0})", cAll);
			btnFilterViolations.Text = string.Format("🚨 Нарушения ({0})", cViol);
			btnFilterWinUsers.Text = string.Format("👤 Профили Win ({0})", cWin);
			btnFilterHiddenSessions.Text = string.Format("🕵️ Скрытые/Сессии ({0})", cHidden);
			btnFilterCrossProfile.Text = string.Format("📁 Кросс-MC ({0})", cCross);
			btnFilterMsXbox.Text = string.Format("🎮 MS / Xbox ({0})", cMs);
			btnFilterLaunchers.Text = string.Format("🧩 Лаунчеры/ДС ({0})", cLaunch);
		}

		private void ApplyFilters()
		{
			string search = (txtSearch != null && txtSearch.Text != null) ? txtSearch.Text.ToLowerInvariant().Trim() : "";
			filteredItems.Clear();

			foreach (MultiAccountEvidenceItem it in allItems)
			{
				bool matchCat = true;
				switch (currentFilter)
				{
					case MultiAccountCategory.Violations:
						matchCat = it.IsViolation || it.Category == MultiAccountCategory.Violations;
						break;
					case MultiAccountCategory.All:
						matchCat = true;
						break;
					default:
						matchCat = (it.Category == currentFilter);
						break;
				}
				if (!matchCat) continue;

				if (!string.IsNullOrEmpty(search))
				{
					bool matchSearch = ContainsIgnoreCase(it.AccountOrTarget, search) ||
									   ContainsIgnoreCase(it.Source, search) ||
									   ContainsIgnoreCase(it.ProfileOrPath, search) ||
									   ContainsIgnoreCase(it.TimeOrStatus, search) ||
									   ContainsIgnoreCase(it.Verdict, search) ||
									   ContainsIgnoreCase(it.RuleViolation, search) ||
									   ContainsIgnoreCase(it.Description, search) ||
									   ContainsIgnoreCase(it.FullDetails, search);
					if (!matchSearch) continue;
				}

				filteredItems.Add(it);
			}

			RenderListView();
		}

		private static bool ContainsIgnoreCase(string source, string termLower)
		{
			return !string.IsNullOrEmpty(source) && source.ToLowerInvariant().Contains(termLower);
		}

		private void RenderListView()
		{
			lvItems.BeginUpdate();
			lvItems.Items.Clear();

			int idx = 1;
			foreach (MultiAccountEvidenceItem it in filteredItems)
			{
				ListViewItem lvi = new ListViewItem(idx.ToString());
				lvi.SubItems.Add(string.IsNullOrEmpty(it.AccountOrTarget) ? "—" : it.AccountOrTarget);
				lvi.SubItems.Add(FormatCategoryName(it.Category));
				lvi.SubItems.Add(string.IsNullOrEmpty(it.Source) ? "—" : it.Source);
				lvi.SubItems.Add(string.IsNullOrEmpty(it.ProfileOrPath) ? "—" : it.ProfileOrPath);
				lvi.SubItems.Add(string.IsNullOrEmpty(it.TimeOrStatus) ? "—" : it.TimeOrStatus);
				lvi.SubItems.Add(it.Severity.ToString());
				lvi.SubItems.Add(string.IsNullOrEmpty(it.RuleViolation) ? (it.IsViolation ? "5.08" : "ИНФО") : it.RuleViolation);
				lvi.SubItems.Add(string.IsNullOrEmpty(it.Verdict) ? "—" : it.Verdict);

				lvi.ForeColor = GetRowColor(it);
				lvi.Tag = it;
				lvItems.Items.Add(lvi);
				idx++;
			}

			lvItems.EndUpdate();
			if (lvItems.Items.Count > 0)
			{
				lvItems.Items[0].Selected = true;
			}
			else
			{
				txtDetailProtocol.Text = isScanning
					? "⏳ Сканирование профилей Windows и мультиаккаунтов ещё выполняется..."
					: "Записей не найдено по выбранному фильтру или поисковому запросу.";
				txtRawDumpTab.Text = BuildSummaryTelemetryText();
				txtBanAndGuideTab.Text = BuildBanAndManualGuide(null);
			}
		}

		private static Color GetRowColor(MultiAccountEvidenceItem it)
		{
			if (it == null) return Ui.TextPrimary;
			if (it.Severity == CheckSeverity.Critical) return Ui.AccentRed;
			if (it.Severity == CheckSeverity.NeedsCheck) return Ui.AccentPurple;
			if (it.Severity == CheckSeverity.Warning) return Ui.AccentOrange;
			if (it.IsViolation) return Ui.AccentRed;
			return Ui.AccentGreen;
		}

		private static string FormatCategoryName(MultiAccountCategory cat)
		{
			switch (cat)
			{
				case MultiAccountCategory.WindowsUsers: return "👤 Профиль Win";
				case MultiAccountCategory.HiddenOrSessions: return "🕵️ Скрытый/Сессия";
				case MultiAccountCategory.CrossProfileMc: return "📁 Кросс-MC";
				case MultiAccountCategory.MicrosoftXbox: return "🎮 MS / Xbox";
				case MultiAccountCategory.LauncherAndDiscord: return "🧩 Лаунчер/ДС";
				case MultiAccountCategory.Violations: return "🚨 Нарушение";
				default: return "📋 Все";
			}
		}

		private void UpdateSelectedDetail()
		{
			if (lvItems.SelectedItems.Count == 0) return;
			MultiAccountEvidenceItem it = lvItems.SelectedItems[0].Tag as MultiAccountEvidenceItem;
			if (it == null) return;

			// Tab 1: Протокол
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== СУДЕБНО-КРИМИНАЛИСТИЧЕСКИЙ ПРОТОКОЛ УЧЁТНОЙ ЗАПИСИ / ПРОФИЛЯ WINDOWS ===");
			sb.AppendLine(string.Format("Аккаунт / Цель:      {0}", string.IsNullOrEmpty(it.AccountOrTarget) ? "—" : it.AccountOrTarget));
			sb.AppendLine(string.Format("Категория:           {0}", FormatCategoryName(it.Category)));
			sb.AppendLine(string.Format("Источник проверки:   {0}", string.IsNullOrEmpty(it.Source) ? "—" : it.Source));
			sb.AppendLine(string.Format("Профиль / Путь:      {0}", string.IsNullOrEmpty(it.ProfileOrPath) ? "—" : it.ProfileOrPath));
			sb.AppendLine(string.Format("Статус / Время:      {0}", string.IsNullOrEmpty(it.TimeOrStatus) ? "—" : it.TimeOrStatus));
			sb.AppendLine(string.Format("Уровень критичности: {0}", it.Severity));
			sb.AppendLine(string.Format("Статья регламента:   {0}", string.IsNullOrEmpty(it.RuleViolation) ? "—" : it.RuleViolation));
			sb.AppendLine(string.Format("Вердикт:             {0}", string.IsNullOrEmpty(it.Verdict) ? "—" : it.Verdict));
			sb.AppendLine();
			sb.AppendLine("Описание:");
			sb.AppendLine(string.IsNullOrEmpty(it.Description) ? "Без дополнительного описания." : it.Description);
			sb.AppendLine();
			sb.AppendLine("Подробные сведения:");
			sb.AppendLine(string.IsNullOrEmpty(it.FullDetails) ? "Нет расширенных данных." : it.FullDetails);
			txtDetailProtocol.Text = sb.ToString();

			// Tab 2: Пути профилей и телеметрия ОС
			StringBuilder sbRaw = new StringBuilder();
			sbRaw.AppendLine("=== ТЕХНИЧЕСКАЯ ТЕЛЕМЕТРИЯ ПРОФИЛЕЙ И СЕССИЙ ОС ===");
			if (!string.IsNullOrEmpty(it.FullDetails))
			{
				sbRaw.AppendLine(it.FullDetails);
				sbRaw.AppendLine();
			}
			AppendDirectoryMetadataIfExists(sbRaw, it.ProfileOrPath);
			sbRaw.AppendLine();
			sbRaw.AppendLine(BuildSummaryTelemetryText());
			txtRawDumpTab.Text = sbRaw.ToString();

			// Tab 3: Регламент и команда бана
			txtBanAndGuideTab.Text = BuildBanAndManualGuide(it);
		}

		private static void AppendDirectoryMetadataIfExists(StringBuilder sb, string rawPath)
		{
			if (string.IsNullOrEmpty(rawPath)) return;
			try
			{
				string clean = rawPath.Trim().Trim('"', '\'');
				if (clean.Length >= 3 && clean[1] == ':' && Directory.Exists(clean))
				{
					DirectoryInfo di = new DirectoryInfo(clean);
					sb.AppendLine("Метаданные каталога профиля:");
					sb.AppendLine(string.Format("  Путь:         {0}", di.FullName));
					sb.AppendLine(string.Format("  Создан:       {0:dd.MM.yyyy HH:mm:ss}", di.CreationTime));
					sb.AppendLine(string.Format("  Изменён:      {0:dd.MM.yyyy HH:mm:ss}", di.LastWriteTime));
					sb.AppendLine(string.Format("  Атрибуты:     {0}", di.Attributes));
				}
			}
			catch { }
		}

		private string BuildSummaryTelemetryText()
		{
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("--- ТЕЛЕМЕТРИЯ ПРОВЕРКИ МУЛЬТИАККАУНТОВ И СКРЫТЫХ ПРОФИЛЕЙ ---");
			if (lastSummary == null)
			{
				sb.AppendLine("Данные сканирования отсутствуют.");
				return sb.ToString();
			}
			sb.AppendLine(string.Format("Время сканирования:          {0} мс", string.IsNullOrEmpty(lastSummary.ScanDurationMs) ? "—" : lastSummary.ScanDurationMs));
			sb.AppendLine(string.Format("Всего записей:               {0}", lastSummary.TotalItems));
			sb.AppendLine(string.Format("Подтверждено нарушений:      {0}", lastSummary.ViolationCount));
			sb.AppendLine(string.Format("Пользователей Windows:       {0}", lastSummary.WindowsUserCount));
			sb.AppendLine(string.Format("Скрытые учётки / 2-я сессия: {0}", lastSummary.HiddenOrDualSessionCount));
			sb.AppendLine(string.Format("Кросс-профильные MC-следы:   {0}", lastSummary.CrossProfileHitCount));
			sb.AppendLine(string.Format("Связанных MS / Xbox записей: {0}", lastSummary.MicrosoftAccountCount));
			sb.AppendLine(string.Format("MC альт-аккаунтов лаунчеров: {0}", lastSummary.McAltAccountCount));
			return sb.ToString();
		}

		private string BuildBanAndManualGuide(MultiAccountEvidenceItem it)
		{
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== ВЕРДИКТ ПО ВЫБРАННОМУ ПРОФИЛЮ И КОМАНДА БАНА ===");
			if (it != null && it.IsViolation)
			{
				string rule = string.IsNullOrEmpty(it.RuleViolation) ? "5.08" : it.RuleViolation;
				sb.AppendLine(string.Format("🚨 ОБНАРУЖЕНО НАРУШЕНИЕ РЕГЛАМЕНТА {0}!", rule));
				sb.AppendLine(string.Format("Объект: {0} | Источник: {1}", it.AccountOrTarget, it.Source));
				sb.AppendLine(string.Format("Вердикт: {0}", it.Verdict));
				sb.AppendLine();
				sb.AppendLine("Рекомендуемая команда бана:");
				sb.AppendLine(BuildBanCommandForItem(it));
			}
			else if (it != null)
			{
				sb.AppendLine("🟢 Выбранная запись носит информационный характер или представляет легитимный профиль системы.");
			}
			else
			{
				sb.AppendLine("Выберите строку в таблице сверху для формирования прицельной команды бана.");
			}

			sb.AppendLine();
			sb.AppendLine("============================================================================");
			sb.AppendLine("=== МЕТОДИКА ПРОВЕРКИ ВТОРЫХ АККАУНТОВ И СКРЫТЫХ ПРОФИЛЕЙ WINDOWS       ===");
			sb.AppendLine("============================================================================");
			sb.AppendLine();
			sb.AppendLine("1. ЛОКАЛЬНЫЕ УЧЁТНЫЕ ЗАПИСИ И СКРЫТЫЕ ПРОФИЛИ (5.08):");
			sb.AppendLine("   - Проверка активных/включённых пользователей ОС (за исключением системных встроенных записей).");
			sb.AppendLine("   - Проверка скрытых аккаунтов экрана входа: сокрытие учётки -> КРИТИЧЕСКОЕ (5.08).");
			sb.AppendLine("   - Анализ журнала безопасности Windows на недавнее создание/активацию профиля (4720, 4722) и входы (4624).");
			sb.AppendLine();
			sb.AppendLine("2. АКТИВНЫЕ И ФОНОВЫЕ СЕССИИ WINDOWS (WTS):");
			sb.AppendLine("   - Выявление второй параллельной активной или отключённой пользовательской сессии в фоне во время проверки.");
			sb.AppendLine();
			sb.AppendLine("3. КРОСС-ПРОФИЛЬНЫЙ АУДИТ MINECRAFT И ЧИТ-КЛИЕНТОВ (5.01 / 5.08):");
			sb.AppendLine("   - Проверка соседних каталогов профилей пользователей на наличие отдельных установок Minecraft,");
			sb.AppendLine("     лаунчеров (Feather/Lunar/Prism/EvoVis) и каталогов запрещённых модификаций.");
			sb.AppendLine();
			sb.AppendLine("4. СВЯЗАННЫЕ ПРОФИЛИ MICROSOFT/XBOX И АЛЬТ-АККАУНТЫ:");
			sb.AppendLine("   - Безопасный подсчёт привязанных имён учётных записей Xbox/Microsoft (без чтения секретов) и никнеймов в лаунчерах.");
			return sb.ToString();
		}

		private string BuildBanCommandForItem(MultiAccountEvidenceItem it)
		{
			if (it == null)
			{
				return string.Format("/ban {0} 30d 5.08 - Сокрытие читов / второй скрытый профиль Windows", targetPlayer);
			}
			string rule = string.IsNullOrEmpty(it.RuleViolation) ? "5.08" : it.RuleViolation;
			string target = string.IsNullOrEmpty(it.AccountOrTarget) ? "профиль" : it.AccountOrTarget;
			if (target.Length > 45) target = target.Substring(0, 42) + "...";

			if (rule.Contains("5.01"))
			{
				return string.Format("/ban {0} 30d 5.01 - Обнаружены читы в другом профиле Windows ({1})", targetPlayer, target);
			}
			return string.Format("/ban {0} 30d {1} - Скрытый профиль / вторая сессия / обход проверки ({2})", targetPlayer, rule, target);
		}

		private void CopyBanCommand()
		{
			MultiAccountEvidenceItem selected = null;
			if (lvItems.SelectedItems.Count > 0)
			{
				selected = lvItems.SelectedItems[0].Tag as MultiAccountEvidenceItem;
			}
			else
			{
				foreach (MultiAccountEvidenceItem it in allItems)
				{
					if (it.IsViolation)
					{
						selected = it;
						break;
					}
				}
			}

			if (selected == null)
			{
				MessageBox.Show("Нет нарушений или выбранного профиля для формирования команды бана.", "Копирование", MessageBoxButtons.OK, MessageBoxIcon.Information);
				return;
			}

			string cmd = BuildBanCommandForItem(selected);
			try
			{
				Clipboard.SetText(cmd);
				MessageBox.Show("Команда бана скопирована в буфер обмена:\n\n" + cmd, "Успешно", MessageBoxButtons.OK, MessageBoxIcon.Information);
			}
			catch (Exception ex)
			{
				MessageBox.Show("Не удалось скопировать в буфер: " + ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
			}
		}

		private void CopyDiscordSummary()
		{
			int total = lastSummary != null ? lastSummary.TotalItems : allItems.Count;
			int viol = lastSummary != null ? lastSummary.ViolationCount : 0;
			int winUsers = lastSummary != null ? lastSummary.WindowsUserCount : 0;
			int hidden = lastSummary != null ? lastSummary.HiddenOrDualSessionCount : 0;
			int cross = lastSummary != null ? lastSummary.CrossProfileHitCount : 0;
			int msXbox = lastSummary != null ? lastSummary.MicrosoftAccountCount : 0;
			int alts = lastSummary != null ? lastSummary.McAltAccountCount : 0;

			StringBuilder sb = new StringBuilder();
			sb.AppendLine("```yaml");
			sb.AppendLine(string.Format("ОТЧЕТ ПО МУЛЬТИАККАУНТАМ И СКРЫТЫМ ПРОФИЛЯМ WINDOWS — ИГРОК: {0}", targetPlayer));
			sb.AppendLine(string.Format("Всего записей:               {0}", total));
			sb.AppendLine(string.Format("Нарушения (5.01 / 5.08):     {0}", viol));
			sb.AppendLine(string.Format("Пользователей Windows:       {0}", winUsers));
			sb.AppendLine(string.Format("Скрытые профили / сессии:    {0}", hidden));
			sb.AppendLine(string.Format("Кросс-профильные следы MC:   {0}", cross));
			sb.AppendLine(string.Format("MS / Xbox записи:            {0}", msXbox));
			sb.AppendLine(string.Format("Альт-ники лаунчеров MC:      {0}", alts));
			if (viol > 0)
			{
				sb.AppendLine("Ключевые нарушения:");
				int added = 0;
				foreach (MultiAccountEvidenceItem it in allItems)
				{
					if (!it.IsViolation) continue;
					sb.AppendLine(string.Format(" - [{0}] {1} -> {2} ({3})", it.RuleViolation, it.AccountOrTarget, it.ProfileOrPath, it.Verdict));
					added++;
					if (added >= 8) break;
				}
			}
			else
			{
				sb.AppendLine("Вердикт: ЧИСТО (скрытых профилей и читов на вторых аккаунтах ОС не выявлено)");
			}
			sb.AppendLine("```");

			try
			{
				Clipboard.SetText(sb.ToString());
				MessageBox.Show("Discord отчёт по профилям Windows скопирован в буфер обмена!", "Успешно", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
			sfd.FileName = string.Format("WindowsMultiAccountAudit_{0}_{1:yyyyMMdd_HHmm}.html", targetPlayer, DateTime.Now);

			if (sfd.ShowDialog() == DialogResult.OK)
			{
				try
				{
					StringBuilder sb = new StringBuilder();
					sb.AppendLine("<!DOCTYPE html><html><head><meta charset='utf-8'>");
					sb.AppendLine("<title>Отчёт по мультиаккаунтам и скрытым профилям Windows</title>");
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
					sb.AppendLine(string.Format("<h1>👥 Отчёт по мультиаккаунтам и скрытым профилям Windows: {0}</h1>", HtmlEsc(targetPlayer)));
					sb.AppendLine(string.Format("<div class='meta'>Дата проверки: {0:dd.MM.yyyy HH:mm:ss} | Регламент «Атлантис» 5.01–5.08 | Нарушений: {1} | Записей: {2}</div>",
						DateTime.Now, lastSummary != null ? lastSummary.ViolationCount : 0, allItems.Count));
					sb.AppendLine("<table>");
					sb.AppendLine("<tr><th>#</th><th>Аккаунт / Цель</th><th>Категория</th><th>Источник</th><th>Профиль / Путь</th><th>Время / Статус</th><th>Уровень</th><th>Правило</th><th>Вердикт</th></tr>");

					int rowIdx = 1;
					foreach (MultiAccountEvidenceItem it in allItems)
					{
						string cls = (it.Severity == CheckSeverity.Critical || it.IsViolation) ? "crit" : ((it.Severity == CheckSeverity.Warning || it.Severity == CheckSeverity.NeedsCheck) ? "warn" : "ok");
						sb.AppendLine(string.Format("<tr class='{0}'><td>{1}</td><td>{2}</td><td>{3}</td><td>{4}</td><td>{5}</td><td>{6}</td><td>{7}</td><td>{8}</td><td>{9}</td></tr>",
							cls,
							rowIdx++,
							HtmlEsc(it.AccountOrTarget ?? "—"),
							HtmlEsc(FormatCategoryName(it.Category)),
							HtmlEsc(it.Source ?? "—"),
							HtmlEsc(it.ProfileOrPath ?? "—"),
							HtmlEsc(it.TimeOrStatus ?? "—"),
							HtmlEsc(it.Severity.ToString()),
							HtmlEsc(it.RuleViolation ?? "—"),
							HtmlEsc(it.Verdict ?? "—")));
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
