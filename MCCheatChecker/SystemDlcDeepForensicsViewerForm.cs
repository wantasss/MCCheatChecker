using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MCCheatChecker
{
	public class SystemDlcDeepForensicsViewerForm : Form
	{
		private string targetPlayer;
		private SystemDlcScanResult lastResult;
		private List<SystemDlcEvidenceItem> allItems = new List<SystemDlcEvidenceItem>();
		private SystemDlcCategory currentFilter = SystemDlcCategory.All;
		private int scanGeneration = 0;
		private bool isScanning = false;

		private Label lblTitle;
		private Label lblSubtitle;
		private Label lblScanStatus;
		private DarkTextBox txtSearch;

		private KpiCard kpiTotalScanned;
		private KpiCard kpiViolations;
		private KpiCard kpiMemoryAndLogs;
		private KpiCard kpiSafeModeUsn;
		private KpiCard kpiVerdict;

		private FlowLayoutPanel filterPanel;
		private Dictionary<SystemDlcCategory, Button> filterButtons = new Dictionary<SystemDlcCategory, Button>();

		private DarkListView lvEvidence;
		private TextBox txtDetails;
		private TextBox txtBanVerdict;

		private Button btnRefresh;
		private Button btnExportHtml;
		private Button btnCopyBan;
		private Button btnClose;

		public SystemDlcDeepForensicsViewerForm() : this("")
		{
		}

		public SystemDlcDeepForensicsViewerForm(string playerName)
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
			this.Text = "🧬 Глубокий специализированный инспектор SystemDLC (21 слой / knlghtikk & derbsik34) — Tool 102";
			this.Size = new Size(1280, 840);
			this.MinimumSize = new Size(1080, 680);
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
			lblTitle.Text = "🧬 ГЛУБОКИЙ СПЕЦИАЛИЗИРОВАННЫЙ ИНСПЕКТОР SYSTEMDLC (21 СЛОЙ / TOOL 102)";
			lblTitle.Font = Ui.FontTitle(11.5f, true);
			lblTitle.ForeColor = Ui.AccentTeal;
			lblTitle.AutoSize = true;
			lblTitle.Location = new Point(15, 10);
			topPanel.Controls.Add(lblTitle);

			lblSubtitle = new Label();
			lblSubtitle.Text = string.Format("Игрок: {0} | Детект SystemDLC / SafeMod по гайдам knlghtikk & derbsik34: логи mixins, RAM javaw, USN вайп, Telegram, RunMRU, ресурспаки", targetPlayer);
			lblSubtitle.Font = Ui.FontBody(8.5f);
			lblSubtitle.ForeColor = Ui.TextSecondary;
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
			kpiPanel.Height = 95;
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

			kpiTotalScanned = new KpiCard("ОБЪЕКТОВ АУДИТА", Ui.AccentTeal, "21 слой анализа");
			kpiViolations = new KpiCard("СЛЕДЫ SYSTEMDLC", Ui.AccentRed, "Правило 5.01 CPVP");
			kpiMemoryAndLogs = new KpiCard("ПАМЯТЬ И ЛОГИ", Ui.AccentOrange, "RAM javaw / mixins");
			kpiSafeModeUsn = new KpiCard("SAFEMODE И USN", Ui.AccentPurple, "Следы самоочистки 5.08");
			kpiVerdict = new KpiCard("ВЕРДИКТ 5.01/5.08", Ui.AccentGreen, "Регламент проверок");

			kpiLayout.Controls.Add(kpiTotalScanned, 0, 0);
			kpiLayout.Controls.Add(kpiViolations, 1, 0);
			kpiLayout.Controls.Add(kpiMemoryAndLogs, 2, 0);
			kpiLayout.Controls.Add(kpiSafeModeUsn, 3, 0);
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

			CreateFilterButton(SystemDlcCategory.All, "Все улики");
			CreateFilterButton(SystemDlcCategory.FilesAndFolders, "Файлы и папки");
			CreateFilterButton(SystemDlcCategory.MemoryAndInjection, "Память javaw.exe");
			CreateFilterButton(SystemDlcCategory.LogsAndCrashReports, "Логи и Crash Reports");
			CreateFilterButton(SystemDlcCategory.UsnAndSafeMode, "USN и SafeMode вайп");
			CreateFilterButton(SystemDlcCategory.TelegramAndDownloads, "Telegram и загрузки");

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
			btnCopyBan.Text = "📋 Скопировать вердикт бана (5.01/5.08)";
			btnCopyBan.Font = Ui.FontBody(9f);
			btnCopyBan.Size = new Size(280, 34);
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
			btnClose.Location = new Point(1120, 9);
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
			mainSplit.SplitterDistance = 380;
			mainSplit.BackColor = Ui.Border;

			lvEvidence = new DarkListView();
			lvEvidence.Dock = DockStyle.Fill;
			lvEvidence.View = View.Details;
			lvEvidence.FullRowSelect = true;
			lvEvidence.GridLines = true;
			lvEvidence.HeaderStyle = ColumnHeaderStyle.Nonclickable;

			lvEvidence.Columns.Add("Категория", 150);
			lvEvidence.Columns.Add("Слой анализа", 220);
			lvEvidence.Columns.Add("Улика / Обнаруженный след", 380);
			lvEvidence.Columns.Add("Правило", 85);
			lvEvidence.Columns.Add("Вердикт", 280);
			lvEvidence.Columns.Add("Время", 120);

			mainSplit.Panel1.Controls.Add(lvEvidence);

			TabControl detailsTabControl = new TabControl();
			detailsTabControl.Dock = DockStyle.Fill;
			detailsTabControl.Font = Ui.FontBody(9f);

			TabPage tabDetails = new TabPage("ℹ️ Детали улики SystemDLC");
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

			TabPage tabBanInfo = new TabPage("⚖️ Готовый вердикт бана (Atlantis CPVP 5.01 / 5.08)");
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

			lvEvidence.SelectedIndexChanged += delegate
			{
				if (lvEvidence.SelectedItems.Count > 0)
				{
					SystemDlcEvidenceItem item = lvEvidence.SelectedItems[0].Tag as SystemDlcEvidenceItem;
					ShowItemDetails(item);
				}
			};

			UpdateFilterButtonStyles();
		}

		private void CreateFilterButton(SystemDlcCategory cat, string text)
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
				currentFilter = (SystemDlcCategory)btn.Tag;
				UpdateFilterButtonStyles();
				ApplyFilterAndSearch();
			};
			filterPanel.Controls.Add(btn);
			filterButtons[cat] = btn;
		}

		private void UpdateFilterButtonStyles()
		{
			foreach (KeyValuePair<SystemDlcCategory, Button> kvp in filterButtons)
			{
				bool active = kvp.Key == currentFilter;
				kvp.Value.BackColor = active ? Ui.AccentTeal : Ui.Backdrop;
				kvp.Value.ForeColor = active ? Color.White : Ui.TextMuted;
				kvp.Value.FlatAppearance.BorderColor = active ? Ui.AccentTeal : Ui.Border;
			}
		}

		private void PopulateInitialPlaceholders()
		{
			txtDetails.Text = "Выберите улику из списка выше для просмотра подробного криминалистического анализа.";
			txtBanVerdict.Text = "Нажмите 'Сканировать заново (F5)' для проведения глубокого 21-слойного аудита SystemDLC.";
		}

		private void StartAsyncScan()
		{
			if (isScanning) return;
			isScanning = true;
			int gen = Interlocked.Increment(ref scanGeneration);

			lblScanStatus.Text = "Статус: Выполняется 21-слойный глубокий аудит SystemDLC (RAM, логи, USN, Telegram, реестр)...";
			lblScanStatus.ForeColor = Ui.AccentOrange;
			btnRefresh.Enabled = false;

			ThreadPool.QueueUserWorkItem(delegate
			{
				SystemDlcScanResult res = null;
				try
				{
					res = DeepSystemDlcAndHealthIndicatorEngine.RunDetailedSystemDlcScan(null, null, null);
				}
				catch (Exception ex)
				{
					res = new SystemDlcScanResult();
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

		private void DisplayScanResults(SystemDlcScanResult res)
		{
			lastResult = res;
			allItems = res.Items != null ? new List<SystemDlcEvidenceItem>(res.Items) : new List<SystemDlcEvidenceItem>();

			kpiTotalScanned.SetValue(res.TotalObjectsScanned);
			kpiViolations.SetValue(res.ViolationsCount);
			kpiMemoryAndLogs.SetValue(res.MemoryHitsCount + res.LogHitsCount);
			kpiSafeModeUsn.SetValue(res.UsnSafeModeHitsCount);
			kpiVerdict.SetValue(res.ViolationsCount > 0 ? Math.Max(1, res.ViolationsCount) : 0);

			lblScanStatus.Text = string.Format("Статус: Завершено за {0} мс | Проверено {1} объектов, выявлено {2} нарушений",
				res.DurationMs, res.TotalObjectsScanned, res.ViolationsCount);
			lblScanStatus.ForeColor = res.ViolationsCount > 0 ? Ui.AccentRed : Ui.AccentGreen;

			ApplyFilterAndSearch();
			UpdateBanVerdictText(res);
		}

		private void ApplyFilterAndSearch()
		{
			if (lastResult == null) return;

			string search = txtSearch != null ? txtSearch.Text.Trim().ToLowerInvariant() : "";

			List<SystemDlcEvidenceItem> filtered = new List<SystemDlcEvidenceItem>();
			for (int i = 0; i < allItems.Count; i++)
			{
				SystemDlcEvidenceItem item = allItems[i];
				if (currentFilter != SystemDlcCategory.All && item.Category != currentFilter)
				{
					continue;
				}

				if (!string.IsNullOrEmpty(search))
				{
					bool match = (item.LayerName != null && item.LayerName.ToLowerInvariant().Contains(search))
						|| (item.TargetPathOrSource != null && item.TargetPathOrSource.ToLowerInvariant().Contains(search))
						|| (item.Details != null && item.Details.ToLowerInvariant().Contains(search))
						|| (item.Verdict != null && item.Verdict.ToLowerInvariant().Contains(search));

					if (!match) continue;
				}

				filtered.Add(item);
			}

			PopulateListView(filtered);
		}

		private void PopulateListView(List<SystemDlcEvidenceItem> items)
		{
			lvEvidence.BeginUpdate();
			lvEvidence.Items.Clear();

			for (int i = 0; i < items.Count; i++)
			{
				SystemDlcEvidenceItem it = items[i];
				ListViewItem lvi = new ListViewItem(GetCategoryDisplayName(it.Category));
				lvi.SubItems.Add(it.LayerName);
				lvi.SubItems.Add(it.TargetPathOrSource);
				lvi.SubItems.Add(it.RuleViolation);
				lvi.SubItems.Add(it.Verdict);
				lvi.SubItems.Add(it.DetectedTime.ToString("HH:mm:ss"));
				lvi.Tag = it;

				lvi.ForeColor = it.IsViolation ? Ui.AccentRed : Ui.AccentOrange;
				lvEvidence.Items.Add(lvi);
			}

			lvEvidence.EndUpdate();
		}

		private string GetCategoryDisplayName(SystemDlcCategory cat)
		{
			switch (cat)
			{
				case SystemDlcCategory.FilesAndFolders: return "Файлы / Папки";
				case SystemDlcCategory.MemoryAndInjection: return "Память javaw";
				case SystemDlcCategory.LogsAndCrashReports: return "Логи / Краши";
				case SystemDlcCategory.UsnAndSafeMode: return "USN / SafeMode";
				case SystemDlcCategory.TelegramAndDownloads: return "Telegram / Загрузки";
				default: return "Все улики";
			}
		}

		private void ShowItemDetails(SystemDlcEvidenceItem it)
		{
			if (it == null) return;

			StringBuilder sb = new StringBuilder();
			sb.AppendLine("================================================================================");
			sb.AppendLine("КРИМИНАЛИСТИЧЕСКАЯ УЛИКА SYSTEMDLC / SAFEMOD (ГАЙДЫ KNLUGHTIKK & DERBSIK34)");
			sb.AppendLine("================================================================================");
			sb.AppendLine(string.Format("СЛОЙ АНАЛИЗА: {0}", it.LayerName));
			sb.AppendLine(string.Format("КАТЕГОРИЯ:    {0}", GetCategoryDisplayName(it.Category)));
			sb.AppendLine(string.Format("НАРУШЕНИЕ:    Правило CPVP Atlantis {0}", it.RuleViolation));
			sb.AppendLine(string.Format("ВРЕМЯ:        {0}", it.DetectedTime.ToString("dd.MM.yyyy HH:mm:ss")));
			sb.AppendLine("================================================================================");
			sb.AppendLine();
			sb.AppendLine("ПОДРОБНОСТИ И ПУТЬ АРТЕФАКТА:");
			sb.AppendLine(it.Details);
			sb.AppendLine();
			sb.AppendLine("ЭКСПЕРТНЫЙ ВЕРДИКТ:");
			sb.AppendLine(it.Verdict);

			txtDetails.Text = sb.ToString();
		}

		private void UpdateBanVerdictText(SystemDlcScanResult res)
		{
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("================================================================================");
			sb.AppendLine(string.Format("КРИМИНАЛИСТИЧЕСКИЙ ВЕРДИКТ SYSTEMDLC — ИГРОК: {0}", targetPlayer));
			sb.AppendLine(string.Format("ДАТА И ВРЕМЯ ПРОВЕРКИ: {0}", DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss")));
			sb.AppendLine("================================================================================");
			sb.AppendLine();

			if (res.ViolationsCount > 0)
			{
				sb.AppendLine("🚨 ВЕРДИКТ: БАН (ПРАВИЛО 5.01 / 5.08 — ИСПОЛЬЗОВАНИЕ / ОЧИСТКА ЧИТ-КЛИЕНТА SYSTEMDLC)");
				sb.AppendLine(string.Format("Всего подтверждённых улик: {0}", res.ViolationsCount));
				sb.AppendLine(string.Format("  - Артефакты в оперативной памяти / инжекты: {0}", res.MemoryHitsCount));
				sb.AppendLine(string.Format("  - Записи в логах Minecraft и JVM Crash Reports: {0}", res.LogHitsCount));
				sb.AppendLine(string.Format("  - Следы самоочистки SafeMode / DelRoot / USN вайпа: {0}", res.UsnSafeModeHitsCount));
				sb.AppendLine();
				sb.AppendLine("СПИСОК ВЫЯВЛЕННЫХ АРТЕФАКТОВ:");

				int count = 0;
				for (int i = 0; i < res.Items.Count && count < 30; i++)
				{
					SystemDlcEvidenceItem it = res.Items[i];
					count++;
					sb.AppendLine(string.Format("  {0}. [{1}] {2}", count, it.LayerName, it.Details));
				}
			}
			else
			{
				sb.AppendLine("🟢 ВЕРДИКТ: ЧИСТО (СЛЕДОВ SYSTEMDLC / SAFEMOD НЕ ОБНАРУЖЕНО)");
				sb.AppendLine("Проверены все 21 уровень детекта:");
				sb.AppendLine("  1. Директории чита на всех дисках и профилях");
				sb.AppendLine("  2. Конфиги system.cfg, safemod.cfg, safemod.json");
				sb.AppendLine("  3. Моды JAR (Fabric, Forge), скрытые mixins.json");
				sb.AppendLine("  4. Prefetch и Recent LNK");
				sb.AppendLine("  5. DNS Cache (системный кэш доменов systemdlc)");
				sb.AppendLine("  6. История браузеров и загрузки");
				sb.AppendLine("  7. BAM (Background Activity Moderator) и AppCompatCache (ShimCache)");
				sb.AppendLine("  8. PCA (Program Compatibility Assistant) и UserAssist (ROT13)");
				sb.AppendLine("  9. Корзина .Bin (* метаданные)");
				sb.AppendLine("  10. Уведомления Windows и буфер обмена");
				sb.AppendLine("  11. Discord LevelDB база данных");
				sb.AppendLine("  12. Логи Minecraft (latest.log, *.log.gz) на mixins и лоадер");
				sb.AppendLine("  13. Crash Reports (crash-*.txt, hs_err_pid*.log)");
				sb.AppendLine("  14. Оперативная память javaw.exe (дампы heap и строки)");
				sb.AppendLine("  15. Telegram Desktop (tdata и загрузки)");
				sb.AppendLine("  16. RunMRU (Win+R) и TypedPaths Проводника");
				sb.AppendLine("  17. OpenSavePidlMRU диалогов открытия файлов");
				sb.AppendLine("  18. Ресурспаки (.zip) на замаскированные .class/.jar пейлоады");
				sb.AppendLine("  19. NTFS USN Journal на удаление файлов после SafeMode / DelRoot");
				sb.AppendLine(string.Format("Проверено {0} объектов за {1} мс.", res.TotalObjectsScanned, res.DurationMs));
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
			sfd.FileName = string.Format("SystemDLC_Forensics_{0}_{1}.html", targetPlayer, DateTime.Now.ToString("yyyyMMdd_HHmmss"));

			if (sfd.ShowDialog() == DialogResult.OK)
			{
				try
				{
					StringBuilder sb = new StringBuilder();
					sb.AppendLine("<!DOCTYPE html><html><head><meta charset='utf-8'/><title>SystemDLC Deep Forensics Report</title>");
					sb.AppendLine("<style>");
					sb.AppendLine("body { font-family: 'Segoe UI', Tahoma, sans-serif; background: #18191c; color: #dcddde; margin: 20px; }");
					sb.AppendLine("h1 { color: #00bcd4; } h2 { color: #f04747; } table { width: 100%; border-collapse: collapse; margin-top: 15px; }");
					sb.AppendLine("th, td { border: 1px solid #2f3136; padding: 8px 12px; text-align: left; }");
					sb.AppendLine("th { background: #202225; color: #b9bbbe; } tr:nth-child(even) { background: #2f3136; }");
					sb.AppendLine(".violation { color: #f04747; font-weight: bold; }");
					sb.AppendLine("</style></head><body>");

					sb.AppendLine(string.Format("<h1>Отчёт глубокого аудита SystemDLC (Tool 102) — Игрок: {0}</h1>", targetPlayer));
					sb.AppendLine(string.Format("<p>Дата проверки: {0} | Вердикт: <b>{1}</b></p>", DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss"), lastResult.OverallVerdict));

					sb.AppendLine("<h2>Выявленные улики и следы SystemDLC / SafeMod (5.01 / 5.08)</h2>");
					sb.AppendLine("<table><tr><th>Категория</th><th>Слой</th><th>Правило</th><th>След / Улика</th></tr>");

					for (int i = 0; i < lastResult.Items.Count; i++)
					{
						SystemDlcEvidenceItem it = lastResult.Items[i];
						sb.AppendLine(string.Format("<tr class='violation'><td>{0}</td><td>{1}</td><td>{2}</td><td>{3}</td></tr>",
							GetCategoryDisplayName(it.Category), it.LayerName, it.RuleViolation, it.Details));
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