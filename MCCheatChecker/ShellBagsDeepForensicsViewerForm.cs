using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MCCheatChecker
{
	public class ShellBagsDeepForensicsViewerForm : Form
	{
		private string targetPlayer;
		private ShellBagsScanResult lastResult;
		private List<ShellBagFolderItem> allFolders = new List<ShellBagFolderItem>();
		private ShellBagItemCategory currentFilter = ShellBagItemCategory.All;
		private int scanGeneration = 0;
		private bool isScanning = false;

		private Label lblTitle;
		private Label lblSubtitle;
		private Label lblScanStatus;
		private DarkTextBox txtSearch;

		private KpiCard kpiTotalFolders;
		private KpiCard kpiDeletedFolders;
		private KpiCard kpiUsbFolders;
		private KpiCard kpiCheatFolders;
		private KpiCard kpiVerdict508;

		private DarkButton btnFilterAll;
		private DarkButton btnFilterDeletedCheat;
		private DarkButton btnFilterActiveCheat;
		private DarkButton btnFilterUsb;
		private DarkButton btnFilterDeletedNormal;
		private DarkButton btnFilterNormal;

		private DarkTabView tabMain;
		private DarkListView lvCheatViolations;
		private DarkListView lvAllFolders;
		private DarkListView lvUsbFolders;

		private DarkTabView tabDetails;
		private DarkTextBoxMultiline txtDetailProtocol;
		private DarkTextBoxMultiline txtBanGuide;

		private DarkButton btnRescan;
		private DarkButton btnExportHtml;
		private DarkButton btnCopyBan;
		private DarkButton btnClose;

		public ShellBagsDeepForensicsViewerForm() : this("")
		{
		}

		public ShellBagsDeepForensicsViewerForm(string playerName)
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
			this.Text = "🗂️ Глубокий инспектор ShellBags: удалённые папки и USB (Tool 94 / Step 91) — MCCheatChecker";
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
			lblTitle.Text = "ГЛУБОКИЙ ИНСПЕКТОР REGISTRY SHELLBAGS (BAGMRU): УДАЛЁННЫЕ ЧИТ-ПАПКИ И USB (5.08)";
			lblTitle.Font = Ui.FontTitle(12f, true);
			lblTitle.ForeColor = Ui.AccentTeal;
			lblTitle.AutoSize = true;
			lblTitle.Location = new Point(16, 10);
			pnlHeader.Controls.Add(lblTitle);

			lblSubtitle = new Label();
			lblSubtitle.Text = string.Format("Игрок: {0} | Бинарный парсер SHITEMID/PIDL (0xBEEF0004, FAT-метки), реконструкция удалённых папок, USB-диски и контроль очистки BagMRU", targetPlayer);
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

			kpiTotalFolders = new KpiCard("РЕКОНСТРУИРОВАНО", Ui.AccentTeal, "Папок восстановлено из BagMRU");
			kpiTotalFolders.Size = new Size(258, 68);
			kpiTotalFolders.Location = new Point(12, 8);
			kpiTotalFolders.Click += delegate { SetFilter(ShellBagItemCategory.All); };

			kpiDeletedFolders = new KpiCard("УДАЛЁННЫХ ПАПОК", Ui.AccentOrange, "Отсутствуют на диске (!Exists)");
			kpiDeletedFolders.Size = new Size(258, 68);
			kpiDeletedFolders.Location = new Point(280, 8);
			kpiDeletedFolders.Click += delegate { SetFilter(ShellBagItemCategory.DeletedNormalFolder); };

			kpiUsbFolders = new KpiCard("ПАПОК НА USB / СЪЁМНЫХ", Ui.AccentPurple, "Следы флешек и внешних дисков");
			kpiUsbFolders.Size = new Size(258, 68);
			kpiUsbFolders.Location = new Point(548, 8);
			kpiUsbFolders.Click += delegate { SetFilter(ShellBagItemCategory.RemovableMediaFolder); };

			kpiCheatFolders = new KpiCard("ЧИТ-ПАПОК ОБНАРУЖЕНО", Ui.AccentRed, "Совпадения сигнатур читов");
			kpiCheatFolders.Size = new Size(258, 68);
			kpiCheatFolders.Location = new Point(816, 8);
			kpiCheatFolders.Click += delegate { SetFilter(ShellBagItemCategory.DeletedCheatFolder); };

			kpiVerdict508 = new KpiCard("ВЕРДИКТ 5.08", Ui.AccentBlue, "Удаление / USB / очистка BagMRU");
			kpiVerdict508.Size = new Size(262, 68);
			kpiVerdict508.Location = new Point(1084, 8);
			kpiVerdict508.Click += delegate { SetFilter(ShellBagItemCategory.All); };

			pnlKpis.Controls.Add(kpiTotalFolders);
			pnlKpis.Controls.Add(kpiDeletedFolders);
			pnlKpis.Controls.Add(kpiUsbFolders);
			pnlKpis.Controls.Add(kpiCheatFolders);
			pnlKpis.Controls.Add(kpiVerdict508);

			// Filter & Search Panel (6 Filter Buttons)
			Panel pnlFilters = new Panel();
			pnlFilters.Dock = DockStyle.Top;
			pnlFilters.Height = 82;
			pnlFilters.BackColor = Ui.Surface;
			pnlFilters.Padding = new Padding(12, 8, 12, 8);

			btnFilterAll = CreateFilterButton("Все папки (0)", 12, 8, 140, ShellBagItemCategory.All);
			btnFilterAll.AccentStyle = true;
			btnFilterDeletedCheat = CreateFilterButton("🚨 Удалённые чит-папки (0)", 158, 8, 215, ShellBagItemCategory.DeletedCheatFolder);
			btnFilterActiveCheat = CreateFilterButton("🔥 Активные чит-папки (0)", 379, 8, 200, ShellBagItemCategory.ActiveCheatFolder);
			btnFilterUsb = CreateFilterButton("💾 Папки на USB-флешках (0)", 585, 8, 218, ShellBagItemCategory.RemovableMediaFolder);
			btnFilterDeletedNormal = CreateFilterButton("🗑️ Удалённые обычные (0)", 809, 8, 202, ShellBagItemCategory.DeletedNormalFolder);
			btnFilterNormal = CreateFilterButton("📁 Обычные папки (0)", 1017, 8, 180, ShellBagItemCategory.NormalFolder);

			Label lblSearch = new Label();
			lblSearch.Text = "🔍 Поиск (путь, папка, диск, чит):";
			lblSearch.AutoSize = true;
			lblSearch.ForeColor = Ui.TextSecondary;
			lblSearch.Location = new Point(12, 50);

			txtSearch = new DarkTextBox();
			txtSearch.Size = new Size(310, 24);
			txtSearch.Location = new Point(265, 47);
			txtSearch.TextChanged += delegate { ApplyFiltersAndRender(); };

			lblScanStatus = new Label();
			lblScanStatus.Text = "Ожидание разбора реестра ShellBags (BagMRU)...";
			lblScanStatus.AutoSize = true;
			lblScanStatus.ForeColor = Ui.AccentTeal;
			lblScanStatus.Location = new Point(595, 50);

			pnlFilters.Controls.Add(btnFilterAll);
			pnlFilters.Controls.Add(btnFilterDeletedCheat);
			pnlFilters.Controls.Add(btnFilterActiveCheat);
			pnlFilters.Controls.Add(btnFilterUsb);
			pnlFilters.Controls.Add(btnFilterDeletedNormal);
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

			lvCheatViolations = CreateListView();
			lvCheatViolations.Columns.Add("#", 40);
			lvCheatViolations.Columns.Add("Категория", 170);
			lvCheatViolations.Columns.Add("Путь из ShellBags", 345);
			lvCheatViolations.Columns.Add("Диск", 65);
			lvCheatViolations.Columns.Add("Совпадение чита", 155);
			lvCheatViolations.Columns.Add("На диске", 85);
			lvCheatViolations.Columns.Add("Изменена (UTC)", 135);
			lvCheatViolations.Columns.Add("Правило", 75);
			lvCheatViolations.Columns.Add("Вердикт", 250);
			lvCheatViolations.SelectedIndexChanged += delegate { UpdateSelectedFolderDetail(lvCheatViolations); };

			lvAllFolders = CreateListView();
			lvAllFolders.Columns.Add("#", 40);
			lvAllFolders.Columns.Add("Папка", 180);
			lvAllFolders.Columns.Add("Полный реконструированный путь", 360);
			lvAllFolders.Columns.Add("Диск", 65);
			lvAllFolders.Columns.Add("Slot / NodeSlot", 110);
			lvAllFolders.Columns.Add("MRU", 60);
			lvAllFolders.Columns.Add("Создана (UTC)", 135);
			lvAllFolders.Columns.Add("Изменена (UTC)", 135);
			lvAllFolders.Columns.Add("Существует", 85);
			lvAllFolders.Columns.Add("Вердикт", 150);
			lvAllFolders.SelectedIndexChanged += delegate { UpdateSelectedFolderDetail(lvAllFolders); };

			lvUsbFolders = CreateListView();
			lvUsbFolders.Columns.Add("#", 40);
			lvUsbFolders.Columns.Add("Диск", 75);
			lvUsbFolders.Columns.Add("Полный путь", 410);
			lvUsbFolders.Columns.Add("Имя папки", 190);
			lvUsbFolders.Columns.Add("MRU / Node", 100);
			lvUsbFolders.Columns.Add("Создана (UTC)", 135);
			lvUsbFolders.Columns.Add("Изменена (UTC)", 135);
			lvUsbFolders.Columns.Add("Вердикт", 235);
			lvUsbFolders.SelectedIndexChanged += delegate { UpdateSelectedFolderDetail(lvUsbFolders); };

			tabMain.AddPage("Нарушения и читы", lvCheatViolations);
			tabMain.AddPage("Все реконструированные папки", lvAllFolders);
			tabMain.AddPage("USB и съемные диски", lvUsbFolders);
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

			tabDetails.AddPage("Детали PIDL-узла и временные метки", txtDetailProtocol);
			tabDetails.AddPage("Вердикт 5.08 (ShellBags / USB / Очистка) и Команда бана", txtBanGuide);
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
			btnCopyBan.Text = "📋 Копировать бан 5.08";
			btnCopyBan.Size = new Size(205, 32);
			btnCopyBan.Location = new Point(348, 10);
			btnCopyBan.Click += delegate { CopyBanCommand(); };

			btnClose = new DarkButton();
			btnClose.Text = "❌ Закрыть";
			btnClose.Size = new Size(105, 32);
			btnClose.Location = new Point(561, 10);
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

		private DarkButton CreateFilterButton(string text, int x, int y, int width, ShellBagItemCategory cat)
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
			txtDetailProtocol.Text = "Выполняется рекурсивный парсинг ветки BagMRU и сопоставление путей с диском...";
			txtBanGuide.Text = BuildBanSummaryText();
		}

		private void SetFilter(ShellBagItemCategory cat)
		{
			currentFilter = cat;
			btnFilterAll.AccentStyle = (cat == ShellBagItemCategory.All);
			btnFilterDeletedCheat.AccentStyle = (cat == ShellBagItemCategory.DeletedCheatFolder);
			btnFilterActiveCheat.AccentStyle = (cat == ShellBagItemCategory.ActiveCheatFolder);
			btnFilterUsb.AccentStyle = (cat == ShellBagItemCategory.RemovableMediaFolder);
			btnFilterDeletedNormal.AccentStyle = (cat == ShellBagItemCategory.DeletedNormalFolder);
			btnFilterNormal.AccentStyle = (cat == ShellBagItemCategory.NormalFolder);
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
				lblScanStatus.Text = "⏳ Реконструкция бинарных SHITEMID/PIDL из BagMRU...";
			}

			ThreadPool.QueueUserWorkItem(delegate
			{
				ShellBagsScanResult res = null;
				Exception scanError = null;
				try
				{
					res = RegistryShellBagsForensicsEngine.RunScan(true);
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
							lblScanStatus.Text = "Ошибка разбора ShellBags: " + scanError.Message;
							txtDetailProtocol.Text = scanError.ToString();
							return;
						}
						ApplyScanResult(res);
					});
				}
				catch { }
			});
		}

		private void ApplyScanResult(ShellBagsScanResult res)
		{
			lastResult = res ?? new ShellBagsScanResult();
			allFolders = lastResult.Folders != null ? new List<ShellBagFolderItem>(lastResult.Folders) : new List<ShellBagFolderItem>();
			allFolders.Sort(delegate(ShellBagFolderItem a, ShellBagFolderItem b)
			{
				if (a.IsViolation != b.IsViolation) return b.IsViolation.CompareTo(a.IsViolation);
				int sev = b.Severity.CompareTo(a.Severity);
				if (sev != 0) return sev;
				return string.Compare(a.Path ?? "", b.Path ?? "", StringComparison.OrdinalIgnoreCase);
			});

			kpiTotalFolders.SetValue(lastResult.TotalFoldersReconstructed);
			kpiDeletedFolders.SetValue(lastResult.DeletedFoldersCount);
			kpiUsbFolders.SetValue(lastResult.RemovableMediaFoldersCount);
			kpiCheatFolders.SetValue(lastResult.CheatFoldersCount);
			kpiVerdict508.SetValue((lastResult.ViolationCount > 0 || lastResult.HasWiping) ? 1 : 0);

			UpdateFilterCounts();

			string dur = string.IsNullOrEmpty(lastResult.ScanDurationMs) ? "0" : lastResult.ScanDurationMs;
			if (lastResult.ViolationCount > 0 || lastResult.HasWiping)
			{
				lblScanStatus.ForeColor = Ui.AccentRed;
				lblScanStatus.Text = string.Format("Готово ({0} мс) | 🚨 5.08 ОБНАРУЖЕНЫ СЛЕДЫ ЧИТОВ / ОЧИСТКИ: {1} (Чит-папок: {2}, Очистка BagMRU: {3})",
					dur, lastResult.ViolationCount, lastResult.CheatFoldersCount, lastResult.HasWiping ? "ДА" : "Нет");
			}
			else
			{
				lblScanStatus.ForeColor = Ui.AccentGreen;
				lblScanStatus.Text = string.Format("Готово ({0} мс) | 🟢 Папок: {1}, Удалённых: {2}, USB: {3} — Чит-папок не найдено",
					dur, lastResult.TotalFoldersReconstructed, lastResult.DeletedFoldersCount, lastResult.RemovableMediaFoldersCount);
			}

			txtDetailProtocol.Text = BuildGlobalSummaryText();
			txtBanGuide.Text = BuildBanSummaryText();
			ApplyFiltersAndRender();
		}

		private void UpdateFilterCounts()
		{
			int cAll = allFolders.Count;
			int cDelCheat = 0;
			int cActCheat = 0;
			int cUsb = 0;
			int cDelNorm = 0;
			int cNorm = 0;

			foreach (ShellBagFolderItem f in allFolders)
			{
				if (f.Category == ShellBagItemCategory.DeletedCheatFolder) cDelCheat++;
				else if (f.Category == ShellBagItemCategory.ActiveCheatFolder) cActCheat++;
				else if (f.Category == ShellBagItemCategory.RemovableMediaFolder) cUsb++;
				else if (f.Category == ShellBagItemCategory.DeletedNormalFolder) cDelNorm++;
				else if (f.Category == ShellBagItemCategory.NormalFolder) cNorm++;
			}

			btnFilterAll.Text = string.Format("Все папки ({0})", cAll);
			btnFilterDeletedCheat.Text = string.Format("🚨 Удалённые чит-папки ({0})", cDelCheat);
			btnFilterActiveCheat.Text = string.Format("🔥 Активные чит-папки ({0})", cActCheat);
			btnFilterUsb.Text = string.Format("💾 Папки на USB-флешках ({0})", cUsb);
			btnFilterDeletedNormal.Text = string.Format("🗑️ Удалённые обычные ({0})", cDelNorm);
			btnFilterNormal.Text = string.Format("📁 Обычные папки ({0})", cNorm);
		}

		private void ApplyFiltersAndRender()
		{
			string search = (txtSearch != null && txtSearch.Text != null) ? txtSearch.Text.ToLowerInvariant().Trim() : "";

			// 1. Violations & Cheat Folders tab
			lvCheatViolations.BeginUpdate();
			lvCheatViolations.Items.Clear();
			int idx = 1;
			foreach (ShellBagFolderItem f in allFolders)
			{
				if (!f.IsViolation && f.Category != ShellBagItemCategory.DeletedCheatFolder && f.Category != ShellBagItemCategory.ActiveCheatFolder) continue;
				if (!MatchesFilterAndSearch(f, search)) continue;
				ListViewItem lvi = new ListViewItem(idx.ToString());
				lvi.SubItems.Add(FormatCategoryName(f.Category));
				lvi.SubItems.Add(f.Path ?? "—");
				lvi.SubItems.Add(f.DriveLetter ?? "—");
				lvi.SubItems.Add(string.IsNullOrEmpty(f.MatchedCheat) ? "—" : f.MatchedCheat);
				lvi.SubItems.Add(f.CurrentlyExists ? "Да" : "УДАЛЕНА");
				lvi.SubItems.Add(FormatUtc(f.ModifiedUtc));
				lvi.SubItems.Add(string.IsNullOrEmpty(f.RuleViolation) ? "5.08" : f.RuleViolation);
				lvi.SubItems.Add(f.Verdict ?? "—");
				lvi.ForeColor = GetSeverityColor(f.Severity, f.IsViolation);
				lvi.Tag = f;
				lvCheatViolations.Items.Add(lvi);
				idx++;
			}
			lvCheatViolations.EndUpdate();

			// 2. All Reconstructed Folders tab
			lvAllFolders.BeginUpdate();
			lvAllFolders.Items.Clear();
			idx = 1;
			foreach (ShellBagFolderItem f in allFolders)
			{
				if (!MatchesFilterAndSearch(f, search)) continue;
				ListViewItem lvi = new ListViewItem(idx.ToString());
				lvi.SubItems.Add(f.FolderName ?? "—");
				lvi.SubItems.Add(f.Path ?? "—");
				lvi.SubItems.Add(f.DriveLetter ?? "—");
				lvi.SubItems.Add(string.Format("{0} / {1}", f.SlotIndex, f.NodeSlot));
				lvi.SubItems.Add(f.MRUOrder.ToString());
				lvi.SubItems.Add(FormatUtc(f.CreatedUtc));
				lvi.SubItems.Add(FormatUtc(f.ModifiedUtc));
				lvi.SubItems.Add(f.CurrentlyExists ? "Да" : "Нет");
				lvi.SubItems.Add(f.Verdict ?? "—");
				lvi.ForeColor = GetSeverityColor(f.Severity, f.IsViolation);
				lvi.Tag = f;
				lvAllFolders.Items.Add(lvi);
				idx++;
			}
			lvAllFolders.EndUpdate();

			// 3. USB & Removable Media tab
			lvUsbFolders.BeginUpdate();
			lvUsbFolders.Items.Clear();
			idx = 1;
			foreach (ShellBagFolderItem f in allFolders)
			{
				if (!f.IsRemovableDrive && f.Category != ShellBagItemCategory.RemovableMediaFolder) continue;
				if (!MatchesFilterAndSearch(f, search)) continue;
				ListViewItem lvi = new ListViewItem(idx.ToString());
				lvi.SubItems.Add(f.DriveLetter ?? "—");
				lvi.SubItems.Add(f.Path ?? "—");
				lvi.SubItems.Add(f.FolderName ?? "—");
				lvi.SubItems.Add(string.Format("MRU={0} / Node={1}", f.MRUOrder, f.NodeSlot));
				lvi.SubItems.Add(FormatUtc(f.CreatedUtc));
				lvi.SubItems.Add(FormatUtc(f.ModifiedUtc));
				lvi.SubItems.Add(f.Verdict ?? "—");
				lvi.ForeColor = GetSeverityColor(f.Severity, f.IsViolation);
				lvi.Tag = f;
				lvUsbFolders.Items.Add(lvi);
				idx++;
			}
			lvUsbFolders.EndUpdate();

			if (isScanning && lvAllFolders.Items.Count == 0)
			{
				txtDetailProtocol.Text = "⏳ Идёт реконструкция деревьев ShellBags (BagMRU)...";
			}
		}

		private bool MatchesFilterAndSearch(ShellBagFolderItem f, string search)
		{
			if (currentFilter != ShellBagItemCategory.All && f.Category != currentFilter) return false;
			if (!string.IsNullOrEmpty(search))
			{
				return ContainsIgnoreCase(f.Path, search) ||
					   ContainsIgnoreCase(f.FolderName, search) ||
					   ContainsIgnoreCase(f.DriveLetter, search) ||
					   ContainsIgnoreCase(f.MatchedCheat, search) ||
					   ContainsIgnoreCase(f.Verdict, search);
			}
			return true;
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

		private static Color GetSeverityColor(CheckSeverity sev, bool isViol)
		{
			if (sev == CheckSeverity.Critical || isViol) return Ui.AccentRed;
			if (sev == CheckSeverity.Warning || sev == CheckSeverity.NeedsCheck) return Ui.AccentOrange;
			return Ui.AccentGreen;
		}

		private static string FormatCategoryName(ShellBagItemCategory cat)
		{
			switch (cat)
			{
				case ShellBagItemCategory.DeletedCheatFolder: return "🚨 Удалённая чит-папка";
				case ShellBagItemCategory.ActiveCheatFolder: return "🔥 Активная чит-папка";
				case ShellBagItemCategory.RemovableMediaFolder: return "💾 USB / Съёмный диск";
				case ShellBagItemCategory.DeletedNormalFolder: return "🗑️ Удалена с диска";
				case ShellBagItemCategory.NormalFolder: return "📁 Обычная папка";
				default: return "📋 Все";
			}
		}

		private void UpdateSelectedFolderDetail(DarkListView sourceLv)
		{
			if (sourceLv == null || sourceLv.SelectedItems.Count == 0) return;
			ShellBagFolderItem f = sourceLv.SelectedItems[0].Tag as ShellBagFolderItem;
			if (f == null) return;

			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== КАРТОЧКА РЕКОНСТРУИРОВАННОЙ ПАПКИ SHELLBAGS (BAGMRU) ===");
			sb.AppendLine(string.Format("Полный путь:        {0}", f.Path));
			sb.AppendLine(string.Format("Имя папки:          {0}", f.FolderName));
			sb.AppendLine(string.Format("Том / Диск:         {0} (Съёмный/USB: {1})", f.DriveLetter, f.IsRemovableDrive ? "Да" : "Нет"));
			sb.AppendLine(string.Format("Существует сейчас:  {0}", f.CurrentlyExists ? "Да (на диске)" : "НЕТ — УДАЛЕНА С ДИСКА"));
			sb.AppendLine(string.Format("PIDL / MRU / Node:  Slot={0}, MRUOrder={1}, NodeSlot={2}", f.SlotIndex, f.MRUOrder, f.NodeSlot));
			sb.AppendLine(string.Format("Создана (UTC):      {0}", FormatUtc(f.CreatedUtc)));
			sb.AppendLine(string.Format("Изменена (UTC):     {0}", FormatUtc(f.ModifiedUtc)));
			sb.AppendLine(string.Format("Доступ (UTC):       {0}", FormatUtc(f.AccessedUtc)));
			sb.AppendLine(string.Format("Совпадение чита:    {0}", string.IsNullOrEmpty(f.MatchedCheat) ? "Нет" : f.MatchedCheat));
			sb.AppendLine(string.Format("Категория:          {0}", FormatCategoryName(f.Category)));
			sb.AppendLine(string.Format("Правило / Вердикт:  {0} — {1}", string.IsNullOrEmpty(f.RuleViolation) ? "ИНФО" : f.RuleViolation, f.Verdict));
			txtDetailProtocol.Text = sb.ToString();
		}

		private string BuildGlobalSummaryText()
		{
			if (lastResult == null) return "Нет данных.";
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== СВОДКА РЕКОНСТРУКЦИИ SHELLBAGS (TOOL 94 / STEP 91) ===");
			sb.AppendLine(string.Format("Время проверки (UTC):     {0}", FormatUtc(lastResult.ScanTimeUtc)));
			sb.AppendLine(string.Format("Восстановлено папок:      {0}", lastResult.TotalFoldersReconstructed));
			sb.AppendLine(string.Format("Удалённых с диска папок:  {0}", lastResult.DeletedFoldersCount));
			sb.AppendLine(string.Format("Папок на USB / съёмных:   {0}", lastResult.RemovableMediaFoldersCount));
			sb.AppendLine(string.Format("Чит-папок обнаружено:     {0}", lastResult.CheatFoldersCount));
			sb.AppendLine(string.Format("Очистка реестра BagMRU:   {0}", lastResult.HasWiping ? "ДА (БАН 5.08)" : "Нет"));
			sb.AppendLine(string.Format("Нарушений (5.01 / 5.08):  {0}", lastResult.ViolationCount));
			sb.AppendLine(string.Format("Общий вердикт:            {0}", string.IsNullOrEmpty(lastResult.OverallVerdict) ? "Чисто" : lastResult.OverallVerdict));
			return sb.ToString();
		}

		private string BuildBanSummaryText()
		{
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== ВЕРДИКТ ПО СТАТЬЕ 5.08 (УДАЛЁННЫЕ ПАПКИ SHELLBAGS И USB) ===");
			if (lastResult != null && (lastResult.ViolationCount > 0 || lastResult.HasWiping))
			{
				sb.AppendLine("🚨 В РЕЕСТРЕ SHELLBAGS ВЫЯВЛЕНЫ УДАЛЁННЫЕ ЧИТ-ПАПКИ, USB-ЧИТЫ ИЛИ ОЧИСТКА BAGMRU!");
				sb.AppendLine("Рекомендуемая команда бана:");
				sb.AppendLine(BuildBanCommand());
			}
			else
			{
				sb.AppendLine("🟢 Реконструкция папок ShellBags (BagMRU) не выявила удалённых чит-папок, USB-читов и очистки реестра.");
			}
			sb.AppendLine();
			sb.AppendLine("Принцип криминалистики ShellBags:");
			sb.AppendLine(" - При просмотре любой папки в Проводнике Windows записывает её SHITEMID/PIDL в BagMRU.");
			sb.AppendLine(" - Даже после удаления папки чита с диска или очистки корзины, её путь, имя (0xBEEF0004) и даты остаются в реестре.");
			sb.AppendLine(" - Пустой BagMRU при старой установке ОС и активном RecentDocs -> индикатор зачистки 5.08.");
			return sb.ToString();
		}

		private string BuildBanCommand()
		{
			if (lastResult != null && lastResult.HasWiping)
			{
				return string.Format("/ban {0} 30d 5.08 - Намеренная очистка ветки реестра ShellBags (BagMRU)", targetPlayer);
			}
			foreach (ShellBagFolderItem f in allFolders)
			{
				if (f.IsViolation)
				{
					string rule = string.IsNullOrEmpty(f.RuleViolation) ? "5.08" : f.RuleViolation;
					return string.Format("/ban {0} 30d {1} - Следы чит-папки в ShellBags: {2}", targetPlayer, rule, f.FolderName ?? f.Path);
				}
			}
			return string.Format("/ban {0} 30d 5.08 - Удалённая папка читов / запуск с USB в ShellBags", targetPlayer);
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
			sfd.FileName = string.Format("ShellBagsForensics_{0}_{1:yyyyMMdd_HHmm}.html", targetPlayer, DateTime.Now);

			if (sfd.ShowDialog() == DialogResult.OK)
			{
				try
				{
					StringBuilder sb = new StringBuilder();
					sb.AppendLine("<!DOCTYPE html><html><head><meta charset='utf-8'>");
					sb.AppendLine("<title>Глубокий отчёт ShellBags (BagMRU)</title>");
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
					sb.AppendLine(string.Format("<h1>🗂️ Отчёт Registry ShellBags (5.08): {0}</h1>", HtmlEsc(targetPlayer)));
					sb.AppendLine(string.Format("<div class='meta'>Дата: {0:dd.MM.yyyy HH:mm:ss} | Папок: {1} | Удалено: {2} | USB: {3} | Чит-папок: {4} | Нарушений: {5}</div>",
						DateTime.Now,
						lastResult != null ? lastResult.TotalFoldersReconstructed : allFolders.Count,
						lastResult != null ? lastResult.DeletedFoldersCount : 0,
						lastResult != null ? lastResult.RemovableMediaFoldersCount : 0,
						lastResult != null ? lastResult.CheatFoldersCount : 0,
						lastResult != null ? lastResult.ViolationCount : 0));
					sb.AppendLine("<table>");
					sb.AppendLine("<tr><th>#</th><th>Категория</th><th>Путь</th><th>Диск</th><th>На диске</th><th>Изменена UTC</th><th>Правило</th><th>Вердикт</th></tr>");

					int rowIdx = 1;
					foreach (ShellBagFolderItem f in allFolders)
					{
						string cls = (f.Severity == CheckSeverity.Critical || f.IsViolation) ? "crit" : ((f.Severity == CheckSeverity.Warning) ? "warn" : "ok");
						sb.AppendLine(string.Format("<tr class='{0}'><td>{1}</td><td>{2}</td><td>{3}</td><td>{4}</td><td>{5}</td><td>{6}</td><td>{7}</td><td>{8}</td></tr>",
							cls, rowIdx++, HtmlEsc(FormatCategoryName(f.Category)), HtmlEsc(f.Path ?? "—"), HtmlEsc(f.DriveLetter ?? "—"),
							f.CurrentlyExists ? "Да" : "УДАЛЕНА", HtmlEsc(FormatUtc(f.ModifiedUtc)),
							HtmlEsc(f.RuleViolation ?? "—"), HtmlEsc(f.Verdict ?? "—")));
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
