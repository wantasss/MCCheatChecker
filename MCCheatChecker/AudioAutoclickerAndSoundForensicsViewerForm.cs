using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MCCheatChecker
{
	public class AudioAutoclickerAndSoundForensicsViewerForm : Form
	{
		private string targetPlayer;
		private AudioAutoclickerScanResult lastResult;
		private List<AudioAnomalyItem> allAnomalies = new List<AudioAnomalyItem>();
		private List<AudioResourcepackAuditItem> allResourcepacks = new List<AudioResourcepackAuditItem>();
		private AudioForensicCategory currentFilter = AudioForensicCategory.All;
		private int scanGeneration = 0;
		private bool isScanning = false;

		private Label lblTitle;
		private Label lblSubtitle;
		private Label lblScanStatus;
		private DarkTextBox txtSearch;

		private KpiCard kpiSoundFiles;
		private KpiCard kpiMicSessions;
		private KpiCard kpiVirtualCables;
		private KpiCard kpiPayloads;
		private KpiCard kpiVerdict;

		private DarkButton btnFilterAll;
		private DarkButton btnFilterClickers;
		private DarkButton btnFilterRpPayloads;
		private DarkButton btnFilterMic;
		private DarkButton btnFilterCables;
		private DarkButton btnFilterDlls;

		private DarkTabView tabMain;
		private DarkListView lvAnomalies;
		private DarkListView lvResourcepacks;
		private DarkListView lvAudioSessions;

		private DarkTabView tabDetails;
		private DarkTextBoxMultiline txtDetailProtocol;
		private DarkTextBoxMultiline txtBanGuide;

		private DarkButton btnRescan;
		private DarkButton btnExportHtml;
		private DarkButton btnCopyBan;
		private DarkButton btnClose;

		public AudioAutoclickerAndSoundForensicsViewerForm() : this("")
		{
		}

		public AudioAutoclickerAndSoundForensicsViewerForm(string playerName)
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
			this.Text = "🎧 Инспектор звуковых автокликеров, Audio DLL и ресурспаков (Tool 93 / Step 90) — MCCheatChecker";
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
			lblTitle.Text = "ИНСПЕКТОР ЗВУКОВЫХ КЛИКЕРОВ, AUDIO-HOOK И ПЕЙЛОАДОВ В РЕСУРСПАКАХ (5.01 / 5.04 / 5.08)";
			lblTitle.Font = Ui.FontTitle(12f, true);
			lblTitle.ForeColor = Ui.AccentTeal;
			lblTitle.AutoSize = true;
			lblTitle.Location = new Point(16, 10);
			pnlHeader.Controls.Add(lblTitle);

			lblSubtitle = new Label();
			lblSubtitle.Text = string.Format("Игрок: {0} | Звуковые автокликеры, захват микрофона, виртуальные аудио-кабели, аудит магик-байтов .ogg/.wav (MZ/PK/скрипты) и Audio DLL в javaw.exe", targetPlayer);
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

			kpiSoundFiles = new KpiCard("АУДИОФАЙЛОВ (RP)", Ui.AccentTeal, "Проверено звуков в ресурспаках");
			kpiSoundFiles.Size = new Size(258, 68);
			kpiSoundFiles.Location = new Point(12, 8);
			kpiSoundFiles.Click += delegate { SetFilter(AudioForensicCategory.ResourcepackPayload); };

			kpiMicSessions = new KpiCard("ЗАХВАТ МИКРОФОНА", Ui.AccentBlue, "Активные аудио-сессии ОС");
			kpiMicSessions.Size = new Size(258, 68);
			kpiMicSessions.Location = new Point(280, 8);
			kpiMicSessions.Click += delegate { SetFilter(AudioForensicCategory.MicCaptureSession); };

			kpiVirtualCables = new KpiCard("ВИРТУАЛЬНЫЕ КАБЕЛИ", Ui.AccentPurple, "VB-Audio / VoiceMeeter / VAC");
			kpiVirtualCables.Size = new Size(258, 68);
			kpiVirtualCables.Location = new Point(548, 8);
			kpiVirtualCables.Click += delegate { SetFilter(AudioForensicCategory.VirtualAudioCable); };

			kpiPayloads = new KpiCard("ПЕЙЛОАДЫ И КЛИКЕРЫ", Ui.AccentOrange, "Поддельные звуки / скрипты / DLL");
			kpiPayloads.Size = new Size(258, 68);
			kpiPayloads.Location = new Point(816, 8);
			kpiPayloads.Click += delegate { SetFilter(AudioForensicCategory.All); };

			kpiVerdict = new KpiCard("ВЕРДИКТ 5.01 / 5.08", Ui.AccentRed, "Нарушения звуковой форензики");
			kpiVerdict.Size = new Size(262, 68);
			kpiVerdict.Location = new Point(1084, 8);
			kpiVerdict.Click += delegate { SetFilter(AudioForensicCategory.All); };

			pnlKpis.Controls.Add(kpiSoundFiles);
			pnlKpis.Controls.Add(kpiMicSessions);
			pnlKpis.Controls.Add(kpiVirtualCables);
			pnlKpis.Controls.Add(kpiPayloads);
			pnlKpis.Controls.Add(kpiVerdict);

			// Filter & Search Panel (6 Filter Buttons)
			Panel pnlFilters = new Panel();
			pnlFilters.Dock = DockStyle.Top;
			pnlFilters.Height = 82;
			pnlFilters.BackColor = Ui.Surface;
			pnlFilters.Padding = new Padding(12, 8, 12, 8);

			btnFilterAll = CreateFilterButton("Все (0)", 12, 8, 118, AudioForensicCategory.All);
			btnFilterAll.AccentStyle = true;
			btnFilterClickers = CreateFilterButton("🎵 Звуковые кликеры (0)", 136, 8, 200, AudioForensicCategory.SoundClickerProcess);
			btnFilterRpPayloads = CreateFilterButton("📦 Фейковые звуки/скрипты в RP (0)", 342, 8, 255, AudioForensicCategory.ResourcepackPayload);
			btnFilterMic = CreateFilterButton("🎙️ Захват микрофона (0)", 603, 8, 192, AudioForensicCategory.MicCaptureSession);
			btnFilterCables = CreateFilterButton("🔌 Виртуальные кабели (0)", 801, 8, 198, AudioForensicCategory.VirtualAudioCable);
			btnFilterDlls = CreateFilterButton("💉 Инжекты DLL в игру (0)", 1005, 8, 200, AudioForensicCategory.InjectedAudioDll);

			Label lblSearch = new Label();
			lblSearch.Text = "🔍 Поиск (кликер, ресурспак, DLL, вердикт):";
			lblSearch.AutoSize = true;
			lblSearch.ForeColor = Ui.TextSecondary;
			lblSearch.Location = new Point(12, 50);

			txtSearch = new DarkTextBox();
			txtSearch.Size = new Size(310, 24);
			txtSearch.Location = new Point(305, 47);
			txtSearch.TextChanged += delegate { ApplyFiltersAndRender(); };

			lblScanStatus = new Label();
			lblScanStatus.Text = "Ожидание запуска звукового и ресурспак-аудита...";
			lblScanStatus.AutoSize = true;
			lblScanStatus.ForeColor = Ui.AccentTeal;
			lblScanStatus.Location = new Point(635, 50);

			pnlFilters.Controls.Add(btnFilterAll);
			pnlFilters.Controls.Add(btnFilterClickers);
			pnlFilters.Controls.Add(btnFilterRpPayloads);
			pnlFilters.Controls.Add(btnFilterMic);
			pnlFilters.Controls.Add(btnFilterCables);
			pnlFilters.Controls.Add(btnFilterDlls);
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

			lvAnomalies = CreateListView();
			lvAnomalies.Columns.Add("#", 40);
			lvAnomalies.Columns.Add("Категория", 175);
			lvAnomalies.Columns.Add("Цель / Объект", 240);
			lvAnomalies.Columns.Add("Тип детекта", 210);
			lvAnomalies.Columns.Add("Правило", 80);
			lvAnomalies.Columns.Add("Уровень", 90);
			lvAnomalies.Columns.Add("Вердикт", 485);
			lvAnomalies.SelectedIndexChanged += delegate { UpdateSelectedAnomalyDetail(); };

			lvResourcepacks = CreateListView();
			lvResourcepacks.Columns.Add("#", 40);
			lvResourcepacks.Columns.Add("Ресурспак", 220);
			lvResourcepacks.Columns.Add("Файл в паке", 315);
			lvResourcepacks.Columns.Add("Реальный тип", 160);
			lvResourcepacks.Columns.Add("Магик-байты (HEX)", 165);
			lvResourcepacks.Columns.Add("Фейк аудио", 95);
			lvResourcepacks.Columns.Add("Скрипт", 85);
			lvResourcepacks.Columns.Add("Вердикт", 240);
			lvResourcepacks.SelectedIndexChanged += delegate { UpdateSelectedResourcepackDetail(); };

			lvAudioSessions = CreateListView();
			lvAudioSessions.Columns.Add("#", 40);
			lvAudioSessions.Columns.Add("Тип канала", 190);
			lvAudioSessions.Columns.Add("Процесс / Аудио-устройство", 420);
			lvAudioSessions.Columns.Add("Статус", 150);
			lvAudioSessions.Columns.Add("Примечание", 520);
			lvAudioSessions.SelectedIndexChanged += delegate { UpdateSelectedSessionDetail(); };

			tabMain.AddPage("Нарушения и аномалии", lvAnomalies);
			tabMain.AddPage("Аудит ресурспаков", lvResourcepacks);
			tabMain.AddPage("Аудио-сессии и кабели", lvAudioSessions);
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

			tabDetails.AddPage("Протокол звуковой форензики", txtDetailProtocol);
			tabDetails.AddPage("Вердикт 5.01/5.04/5.08 и Команда бана", txtBanGuide);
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

		private DarkButton CreateFilterButton(string text, int x, int y, int width, AudioForensicCategory cat)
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
			txtDetailProtocol.Text = "Запуск аудита звуковых автокликеров, захвата микрофона, виртуальных аудио-кабелей, ресурспаков и Audio DLL...";
			txtBanGuide.Text = BuildBanSummaryText();
		}

		private void SetFilter(AudioForensicCategory cat)
		{
			currentFilter = cat;
			btnFilterAll.AccentStyle = (cat == AudioForensicCategory.All);
			btnFilterClickers.AccentStyle = (cat == AudioForensicCategory.SoundClickerProcess);
			btnFilterRpPayloads.AccentStyle = (cat == AudioForensicCategory.ResourcepackPayload);
			btnFilterMic.AccentStyle = (cat == AudioForensicCategory.MicCaptureSession);
			btnFilterCables.AccentStyle = (cat == AudioForensicCategory.VirtualAudioCable);
			btnFilterDlls.AccentStyle = (cat == AudioForensicCategory.InjectedAudioDll);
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
				lblScanStatus.Text = "⏳ Проверка аудио-кликеров, микрофона, кабелей, звуков .ogg/.wav и модулей javaw.exe...";
			}

			ThreadPool.QueueUserWorkItem(delegate
			{
				AudioAutoclickerScanResult res = null;
				Exception scanError = null;
				try
				{
					res = AudioAutoclickerAndSoundForensicsEngine.RunScan(true);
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
							lblScanStatus.Text = "Ошибка звуковой проверки: " + scanError.Message;
							txtDetailProtocol.Text = scanError.ToString();
							return;
						}
						ApplyScanResult(res);
					});
				}
				catch { }
			});
		}

		private void ApplyScanResult(AudioAutoclickerScanResult res)
		{
			lastResult = res ?? new AudioAutoclickerScanResult();
			allAnomalies = lastResult.Anomalies != null ? new List<AudioAnomalyItem>(lastResult.Anomalies) : new List<AudioAnomalyItem>();
			allResourcepacks = lastResult.ResourcepackAudits != null ? new List<AudioResourcepackAuditItem>(lastResult.ResourcepackAudits) : new List<AudioResourcepackAuditItem>();

			int micCount = lastResult.ActiveMicProcesses != null ? lastResult.ActiveMicProcesses.Count : 0;
			int cableCount = lastResult.VirtualCables != null ? lastResult.VirtualCables.Count : 0;

			kpiSoundFiles.SetValue(lastResult.TotalSoundFilesAudited);
			kpiMicSessions.SetValue(micCount);
			kpiVirtualCables.SetValue(cableCount);
			kpiPayloads.SetValue(lastResult.ViolationCount);
			kpiVerdict.SetValue(lastResult.HasViolation ? 1 : 0);

			UpdateFilterCounts();

			string dur = string.IsNullOrEmpty(lastResult.ScanDurationMs) ? "0" : lastResult.ScanDurationMs;
			if (lastResult.HasViolation || lastResult.ViolationCount > 0)
			{
				lblScanStatus.ForeColor = Ui.AccentRed;
				lblScanStatus.Text = string.Format("Готово ({0} мс) | 🚨 НАЙДЕНО НАРУШЕНИЙ: {1} (Паков: {2}, Файлов: {3})",
					dur, lastResult.ViolationCount, lastResult.TotalPacksScanned, lastResult.TotalSoundFilesAudited);
			}
			else
			{
				lblScanStatus.ForeColor = Ui.AccentGreen;
				lblScanStatus.Text = string.Format("Готово ({0} мс) | 🟢 Паков: {1}, Звуков: {2}, Микрофон: {3}, Кабелей: {4} — Чисто",
					dur, lastResult.TotalPacksScanned, lastResult.TotalSoundFilesAudited, micCount, cableCount);
			}

			txtDetailProtocol.Text = BuildGlobalSummaryText();
			txtBanGuide.Text = BuildBanSummaryText();
			ApplyFiltersAndRender();
		}

		private void UpdateFilterCounts()
		{
			int cAll = allAnomalies.Count;
			int cClick = 0;
			int cRp = 0;
			int cMic = 0;
			int cCab = 0;
			int cDll = 0;

			foreach (AudioAnomalyItem a in allAnomalies)
			{
				if (a.Category == AudioForensicCategory.SoundClickerProcess) cClick++;
				else if (a.Category == AudioForensicCategory.ResourcepackPayload) cRp++;
				else if (a.Category == AudioForensicCategory.MicCaptureSession) cMic++;
				else if (a.Category == AudioForensicCategory.VirtualAudioCable) cCab++;
				else if (a.Category == AudioForensicCategory.InjectedAudioDll) cDll++;
			}

			btnFilterAll.Text = string.Format("Все ({0})", cAll);
			btnFilterClickers.Text = string.Format("🎵 Звуковые кликеры ({0})", cClick);
			btnFilterRpPayloads.Text = string.Format("📦 Фейковые звуки/скрипты в RP ({0})", cRp);
			btnFilterMic.Text = string.Format("🎙️ Захват микрофона ({0})", cMic);
			btnFilterCables.Text = string.Format("🔌 Виртуальные кабели ({0})", cCab);
			btnFilterDlls.Text = string.Format("💉 Инжекты DLL в игру ({0})", cDll);
		}

		private void ApplyFiltersAndRender()
		{
			string search = (txtSearch != null && txtSearch.Text != null) ? txtSearch.Text.ToLowerInvariant().Trim() : "";

			// 1. Anomalies
			lvAnomalies.BeginUpdate();
			lvAnomalies.Items.Clear();
			int idx = 1;
			foreach (AudioAnomalyItem a in allAnomalies)
			{
				if (currentFilter != AudioForensicCategory.All && a.Category != currentFilter) continue;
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
				lvi.SubItems.Add(string.IsNullOrEmpty(a.RuleViolation) ? (a.IsViolation ? "5.08" : "ИНФО") : a.RuleViolation);
				lvi.SubItems.Add(a.Severity.ToString());
				lvi.SubItems.Add(a.Verdict ?? "—");
				lvi.ForeColor = GetSeverityColor(a.Severity, a.IsViolation);
				lvi.Tag = a;
				lvAnomalies.Items.Add(lvi);
				idx++;
			}
			lvAnomalies.EndUpdate();

			// 2. Resourcepack Audits
			lvResourcepacks.BeginUpdate();
			lvResourcepacks.Items.Clear();
			idx = 1;
			foreach (AudioResourcepackAuditItem rp in allResourcepacks)
			{
				if (!string.IsNullOrEmpty(search))
				{
					bool hit = ContainsIgnoreCase(rp.PackName, search) ||
							   ContainsIgnoreCase(rp.RelativePath, search) ||
							   ContainsIgnoreCase(rp.ActualFileType, search) ||
							   ContainsIgnoreCase(rp.MagicBytesHex, search);
					if (!hit) continue;
				}
				ListViewItem lvi = new ListViewItem(idx.ToString());
				lvi.SubItems.Add(rp.PackName ?? "—");
				lvi.SubItems.Add(rp.RelativePath ?? "—");
				lvi.SubItems.Add(rp.ActualFileType ?? "—");
				lvi.SubItems.Add(rp.MagicBytesHex ?? "—");
				lvi.SubItems.Add(rp.IsFakeAudio ? "ДА (MZ/PK)" : "Нет");
				lvi.SubItems.Add(rp.HasEmbeddedScript ? "ДА" : "Нет");
				lvi.SubItems.Add(rp.IsViolation ? "🚨 БАН 5.08" : "🟢 Штатный файл");
				lvi.ForeColor = GetSeverityColor(rp.Severity, rp.IsViolation);
				lvi.Tag = rp;
				lvResourcepacks.Items.Add(lvi);
				idx++;
			}
			lvResourcepacks.EndUpdate();

			// 3. Audio Sessions & Virtual Cables
			lvAudioSessions.BeginUpdate();
			lvAudioSessions.Items.Clear();
			idx = 1;
			if (lastResult != null && lastResult.ActiveMicProcesses != null)
			{
				foreach (string micProc in lastResult.ActiveMicProcesses)
				{
					if (!string.IsNullOrEmpty(search) && !ContainsIgnoreCase(micProc, search)) continue;
					ListViewItem lvi = new ListViewItem(idx.ToString());
					lvi.SubItems.Add("🎙️ Активный микрофон");
					lvi.SubItems.Add(micProc);
					lvi.SubItems.Add("Захват аудио");
					lvi.SubItems.Add("Зарегистрирован активный доступ через ConsentStore\\microphone\\NonPackaged");
					lvi.ForeColor = Ui.AccentBlue;
					lvi.Tag = "MIC|" + micProc;
					lvAudioSessions.Items.Add(lvi);
					idx++;
				}
			}
			if (lastResult != null && lastResult.VirtualCables != null)
			{
				foreach (string vc in lastResult.VirtualCables)
				{
					if (!string.IsNullOrEmpty(search) && !ContainsIgnoreCase(vc, search)) continue;
					ListViewItem lvi = new ListViewItem(idx.ToString());
					lvi.SubItems.Add("🔌 Виртуальный кабель");
					lvi.SubItems.Add(vc);
					lvi.SubItems.Add("Loopback / VAC");
					lvi.SubItems.Add("Виртуальное аудиоустройство (VB-Audio / VoiceMeeter / Virtual Audio Cable)");
					lvi.ForeColor = Ui.AccentPurple;
					lvi.Tag = "VAC|" + vc;
					lvAudioSessions.Items.Add(lvi);
					idx++;
				}
			}
			lvAudioSessions.EndUpdate();

			if (isScanning && lvAnomalies.Items.Count == 0 && lvResourcepacks.Items.Count == 0)
			{
				txtDetailProtocol.Text = "⏳ Идёт проверка аудиопотоков и звуковых ресурсов...";
			}
		}

		private static bool ContainsIgnoreCase(string source, string termLower)
		{
			return !string.IsNullOrEmpty(source) && source.ToLowerInvariant().Contains(termLower);
		}

		private static Color GetSeverityColor(CheckSeverity sev, bool isViol)
		{
			if (sev == CheckSeverity.Critical || isViol) return Ui.AccentRed;
			if (sev == CheckSeverity.Warning || sev == CheckSeverity.NeedsCheck) return Ui.AccentOrange;
			return Ui.AccentGreen;
		}

		private static string FormatCategoryName(AudioForensicCategory cat)
		{
			switch (cat)
			{
				case AudioForensicCategory.SoundClickerProcess: return "🎵 Звуковой кликер";
				case AudioForensicCategory.MicCaptureSession: return "🎙️ Захват микрофона";
				case AudioForensicCategory.VirtualAudioCable: return "🔌 Виртуальный кабель";
				case AudioForensicCategory.ResourcepackPayload: return "📦 Ресурспак / Скрипт";
				case AudioForensicCategory.InjectedAudioDll: return "💉 Audio DLL инъекция";
				default: return "📋 Все";
			}
		}

		private void UpdateSelectedAnomalyDetail()
		{
			if (lvAnomalies.SelectedItems.Count == 0) return;
			AudioAnomalyItem a = lvAnomalies.SelectedItems[0].Tag as AudioAnomalyItem;
			if (a == null) return;

			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== КАРТОЧКА АУДИО-АНОМАЛИИ (TOOL 93 / STEP 90) ===");
			sb.AppendLine(string.Format("Категория:     {0}", FormatCategoryName(a.Category)));
			sb.AppendLine(string.Format("Цель:          {0}", a.Target));
			sb.AppendLine(string.Format("Тип детекта:   {0}", a.DetectionType));
			sb.AppendLine(string.Format("Правило:       {0}", a.RuleViolation));
			sb.AppendLine(string.Format("Критичность:   {0}", a.Severity));
			sb.AppendLine(string.Format("Вердикт:       {0}", a.Verdict));
			sb.AppendLine();
			sb.AppendLine("Описание:");
			sb.AppendLine(string.IsNullOrEmpty(a.Description) ? "—" : a.Description);
			sb.AppendLine();
			sb.AppendLine("Подробные данные:");
			sb.AppendLine(string.IsNullOrEmpty(a.FullDetails) ? "—" : a.FullDetails);
			txtDetailProtocol.Text = sb.ToString();
		}

		private void UpdateSelectedResourcepackDetail()
		{
			if (lvResourcepacks.SelectedItems.Count == 0) return;
			AudioResourcepackAuditItem rp = lvResourcepacks.SelectedItems[0].Tag as AudioResourcepackAuditItem;
			if (rp == null) return;

			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== АУДИТ ЗВУКОВОГО ФАЙЛА РЕСУРСПАКА ===");
			sb.AppendLine(string.Format("Ресурспак:         {0}", rp.PackName));
			sb.AppendLine(string.Format("Относительный путь:{0}", rp.RelativePath));
			sb.AppendLine(string.Format("Определённый тип:  {0}", rp.ActualFileType));
			sb.AppendLine(string.Format("Магик-байты (HEX): {0}", rp.MagicBytesHex));
			sb.AppendLine(string.Format("Поддельное аудио:  {0}", rp.IsFakeAudio ? "ДА (Не OggS/RIFF)" : "Нет"));
			sb.AppendLine(string.Format("Вложенный скрипт:  {0}", rp.HasEmbeddedScript ? "ДА" : "Нет"));
			sb.AppendLine(string.Format("Нарушение (5.08):  {0}", rp.IsViolation ? "ДА (КРИТИЧНО)" : "Нет"));
			txtDetailProtocol.Text = sb.ToString();
		}

		private void UpdateSelectedSessionDetail()
		{
			if (lvAudioSessions.SelectedItems.Count == 0) return;
			string raw = lvAudioSessions.SelectedItems[0].Tag as string;
			if (string.IsNullOrEmpty(raw)) return;
			txtDetailProtocol.Text = "Выбранный аудио-объект:\r\n" + raw + "\r\n\r\n" + BuildGlobalSummaryText();
		}

		private string BuildGlobalSummaryText()
		{
			if (lastResult == null) return "Нет данных.";
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== СВОДКА АУДИО-ФОРЕНЗИКИ И ПРОВЕРКИ РЕСУРСПАКОВ ===");
			sb.AppendLine(string.Format("Время проверки (UTC):  {0:dd.MM.yyyy HH:mm:ss}", lastResult.ScanTimeUtc));
			sb.AppendLine(string.Format("Проверено ресурспаков: {0}", lastResult.TotalPacksScanned));
			sb.AppendLine(string.Format("Проверено звуков:      {0}", lastResult.TotalSoundFilesAudited));
			sb.AppendLine(string.Format("Активный микрофон:     {0}", lastResult.ActiveMicProcesses != null ? lastResult.ActiveMicProcesses.Count : 0));
			sb.AppendLine(string.Format("Виртуальных кабелей:   {0}", lastResult.VirtualCables != null ? lastResult.VirtualCables.Count : 0));
			sb.AppendLine(string.Format("Выявлено нарушений:    {0}", lastResult.ViolationCount));
			sb.AppendLine(string.Format("Общий вердикт:         {0}", string.IsNullOrEmpty(lastResult.OverallVerdict) ? "Чисто" : lastResult.OverallVerdict));
			return sb.ToString();
		}

		private string BuildBanSummaryText()
		{
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== ВЕРДИКТ ПО ПРАВИЛАМ 5.01 / 5.04 / 5.08 ===");
			if (lastResult != null && (lastResult.HasViolation || lastResult.ViolationCount > 0))
			{
				sb.AppendLine("🚨 ОБНАРУЖЕНЫ ЗАПРЕЩЁННЫЕ ЗВУКОВЫЕ УТИЛИТЫ ИЛИ ПОДМЕНА РЕСУРСПАКА!");
				sb.AppendLine("Рекомендуемая команда бана:");
				sb.AppendLine(BuildBanCommand());
			}
			else
			{
				sb.AppendLine("🟢 Звуковых кликеров, подменённых аудиофайлов (.ogg/.wav с MZ/PK), скриптов в ресурспаках и rogue Audio DLL не обнаружено.");
			}
			sb.AppendLine();
			sb.AppendLine("Что проверяется:");
			sb.AppendLine(" - Процессы/окна звуковых автокликеров и нештатный захват микрофона (5.04 / 5.08).");
			sb.AppendLine(" - Виртуальные аудио-кабели (VoiceMeeter / VAC) в паре с подозрительным аудиозахватом.");
			sb.AppendLine(" - Магик-байты звуковых файлов ресурспаков (OggS / RIFF vs MZ/PK/скрипты -> 5.08).");
			sb.AppendLine(" - Подменённые Audio DLL (OpenAL / dsound / dinput8 / XAudio2) в javaw.exe.");
			return sb.ToString();
		}

		private string BuildBanCommand()
		{
			if (lastResult != null && lastResult.Anomalies != null)
			{
				foreach (AudioAnomalyItem a in lastResult.Anomalies)
				{
					if (a.IsViolation)
					{
						string rule = string.IsNullOrEmpty(a.RuleViolation) ? "5.08" : a.RuleViolation;
						return string.Format("/ban {0} 30d {1} - {2} ({3})", targetPlayer, rule, a.DetectionType ?? "Audio/Resourcepack чит", a.Target ?? "артефакт");
					}
				}
			}
			return string.Format("/ban {0} 30d 5.08 - Звуковой автокликер / сокрытие файлов в ресурспаке", targetPlayer);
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
			sfd.FileName = string.Format("AudioForensics_{0}_{1:yyyyMMdd_HHmm}.html", targetPlayer, DateTime.Now);

			if (sfd.ShowDialog() == DialogResult.OK)
			{
				try
				{
					StringBuilder sb = new StringBuilder();
					sb.AppendLine("<!DOCTYPE html><html><head><meta charset='utf-8'>");
					sb.AppendLine("<title>Отчёт звуковой форензики и ресурспаков (5.01/5.08)</title>");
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
					sb.AppendLine(string.Format("<h1>🎧 Отчёт аудио-форензики и ресурспаков: {0}</h1>", HtmlEsc(targetPlayer)));
					sb.AppendLine(string.Format("<div class='meta'>Дата: {0:dd.MM.yyyy HH:mm:ss} | Паков: {1} | Звуков: {2} | Нарушений: {3}</div>",
						DateTime.Now,
						lastResult != null ? lastResult.TotalPacksScanned : 0,
						lastResult != null ? lastResult.TotalSoundFilesAudited : 0,
						lastResult != null ? lastResult.ViolationCount : 0));

					sb.AppendLine("<h2>Аномалии</h2><table>");
					sb.AppendLine("<tr><th>Категория</th><th>Цель</th><th>Тип</th><th>Правило</th><th>Вердикт</th></tr>");
					foreach (AudioAnomalyItem a in allAnomalies)
					{
						string cls = (a.Severity == CheckSeverity.Critical || a.IsViolation) ? "crit" : ((a.Severity == CheckSeverity.Warning) ? "warn" : "ok");
						sb.AppendLine(string.Format("<tr class='{0}'><td>{1}</td><td>{2}</td><td>{3}</td><td>{4}</td><td>{5}</td></tr>",
							cls, HtmlEsc(FormatCategoryName(a.Category)), HtmlEsc(a.Target ?? "—"), HtmlEsc(a.DetectionType ?? "—"),
							HtmlEsc(a.RuleViolation ?? "—"), HtmlEsc(a.Verdict ?? "—")));
					}
					sb.AppendLine("</table>");

					sb.AppendLine("<h2>Аудит файлов ресурспаков</h2><table>");
					sb.AppendLine("<tr><th>Пак</th><th>Файл</th><th>Тип</th><th>Магик HEX</th><th>Фейк/Скрипт</th></tr>");
					foreach (AudioResourcepackAuditItem rp in allResourcepacks)
					{
						string cls = rp.IsViolation ? "crit" : "ok";
						sb.AppendLine(string.Format("<tr class='{0}'><td>{1}</td><td>{2}</td><td>{3}</td><td>{4}</td><td>{5}</td></tr>",
							cls, HtmlEsc(rp.PackName ?? "—"), HtmlEsc(rp.RelativePath ?? "—"), HtmlEsc(rp.ActualFileType ?? "—"),
							HtmlEsc(rp.MagicBytesHex ?? "—"), (rp.IsFakeAudio || rp.HasEmbeddedScript) ? "ДА (5.08)" : "Нет"));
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
