using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace MCCheatChecker
{
	public class LiveFileWatcherAndAntiWipeMonitorForm : Form
	{
		private string targetPlayer;
		private List<LiveFileEventItem> allEvents = new List<LiveFileEventItem>();
		private List<LiveFileEventItem> filteredEvents = new List<LiveFileEventItem>();
		private LiveWatchCategory currentFilter = LiveWatchCategory.All;
		private Action<LiveFileEventItem, bool> alertHandler;

		private Label lblTitle;
		private Label lblSubtitle;
		private Label lblWatchStatus;
		private DarkTextBox txtSearch;
		private DarkListView lvEvents;

		private KpiCard kpiTotalEvents;
		private KpiCard kpiViolations;
		private KpiCard kpiDeleted;
		private KpiCard kpiRenamed;
		private KpiCard kpiCheatMods;
		private KpiCard kpiBurst;

		private DarkButton btnFilterAll;
		private DarkButton btnFilterDeleted;
		private DarkButton btnFilterRenamed;
		private DarkButton btnFilterCheatMods;
		private DarkButton btnFilterBurst;

		private DarkTabView tabDetails;
		private DarkTextBoxMultiline txtDetailProtocol;
		private DarkTextBoxMultiline txtRawLogTab;
		private DarkTextBoxMultiline txtBanGuideTab;

		private DarkButton btnToggleWatch;
		private DarkButton btnClearHistory;
		private DarkButton btnCopyBan;
		private DarkButton btnExportHtml;
		private DarkButton btnRefresh;
		private DarkButton btnClose;

		public LiveFileWatcherAndAntiWipeMonitorForm() : this("")
		{
		}

		public LiveFileWatcherAndAntiWipeMonitorForm(string player)
		{
			this.targetPlayer = string.IsNullOrEmpty(player) ? "DefaultPlayer" : player;
			InitializeComponentCustom();
			PopulateInitialPlaceholders();
			this.Load += delegate
			{
				try
				{
					if (!LiveFileWatcherEngine.IsWatching)
					{
						LiveFileWatcherEngine.StartWatching();
					}
					alertHandler = OnEngineFileAlert;
					LiveFileWatcherEngine.OnFileAlert += alertHandler;
					RefreshFromEngine();
				}
				catch { }
			};
			this.FormClosing += delegate
			{
				try
				{
					if (alertHandler != null)
					{
						LiveFileWatcherEngine.OnFileAlert -= alertHandler;
						alertHandler = null;
					}
				}
				catch { }
			};
		}

		private void InitializeComponentCustom()
		{
			this.Text = "👁️ Монитор файловой системы в реальном времени (Tool 91 / Step 88) — MCCheatChecker";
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
					RefreshFromEngine();
				}
			};

			// Header Panel
			Panel pnlHeader = new Panel();
			pnlHeader.Dock = DockStyle.Top;
			pnlHeader.Height = 72;
			pnlHeader.BackColor = Ui.Surface;
			pnlHeader.Padding = new Padding(16, 10, 16, 6);

			lblTitle = new Label();
			lblTitle.Text = "LIVE FILE WATCHER: МОНИТОРИНГ УДАЛЕНИЙ И ЗАЧИСТКИ УЛИК (5.08)";
			lblTitle.Font = Ui.FontTitle(12f, true);
			lblTitle.ForeColor = Ui.AccentTeal;
			lblTitle.AutoSize = true;
			lblTitle.Location = new Point(16, 10);
			pnlHeader.Controls.Add(lblTitle);

			lblSubtitle = new Label();
			lblSubtitle.Text = string.Format("Игрок: {0} | Отслеживание .minecraft (--gameDir), Загрузок, Рабочего стола, Temp, Prefetch и Recent на удаления и переименования в реальном времени", targetPlayer);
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

			kpiTotalEvents = new KpiCard("ВСЕГО СОБЫТИЙ", Ui.AccentTeal, "События активного мониторинга");
			kpiTotalEvents.Size = new Size(215, 68);
			kpiTotalEvents.Location = new Point(12, 8);
			kpiTotalEvents.Click += delegate { SetFilter(LiveWatchCategory.All); };

			kpiViolations = new KpiCard("ТРЕВОГИ (5.08)", Ui.AccentRed, "Зачистка улик во время SS");
			kpiViolations.Size = new Size(215, 68);
			kpiViolations.Location = new Point(235, 8);
			kpiViolations.Click += delegate { SetFilter(LiveWatchCategory.BurstAlerts); };

			kpiDeleted = new KpiCard("УДАЛЕНИЯ ФАЙЛОВ", Ui.AccentOrange, "Зафиксировано удалений");
			kpiDeleted.Size = new Size(215, 68);
			kpiDeleted.Location = new Point(458, 8);
			kpiDeleted.Click += delegate { SetFilter(LiveWatchCategory.Deleted); };

			kpiRenamed = new KpiCard("ПЕРЕИМЕНОВАНИЯ", Ui.AccentBlue, "Переименовано объектов");
			kpiRenamed.Size = new Size(215, 68);
			kpiRenamed.Location = new Point(681, 8);
			kpiRenamed.Click += delegate { SetFilter(LiveWatchCategory.Renamed); };

			kpiCheatMods = new KpiCard("JAR / EXE / DLL / CFG", Ui.AccentPurple, "Критичные файлы и моды");
			kpiCheatMods.Size = new Size(215, 68);
			kpiCheatMods.Location = new Point(904, 8);
			kpiCheatMods.Click += delegate { SetFilter(LiveWatchCategory.CheatOrModFiles); };

			kpiBurst = new KpiCard("МАССОВОЕ УДАЛЕНИЕ", Ui.AccentGreen, "Всплеск >= 5 удалений / 15с");
			kpiBurst.Size = new Size(220, 68);
			kpiBurst.Location = new Point(1127, 8);
			kpiBurst.Click += delegate { SetFilter(LiveWatchCategory.BurstAlerts); };

			pnlKpis.Controls.Add(kpiTotalEvents);
			pnlKpis.Controls.Add(kpiViolations);
			pnlKpis.Controls.Add(kpiDeleted);
			pnlKpis.Controls.Add(kpiRenamed);
			pnlKpis.Controls.Add(kpiCheatMods);
			pnlKpis.Controls.Add(kpiBurst);

			// Filter & Search Panel
			Panel pnlFilters = new Panel();
			pnlFilters.Dock = DockStyle.Top;
			pnlFilters.Height = 82;
			pnlFilters.BackColor = Ui.Surface;
			pnlFilters.Padding = new Padding(12, 8, 12, 8);

			btnFilterAll = CreateFilterButton("Все (0)", 12, 8, 128, LiveWatchCategory.All);
			btnFilterAll.AccentStyle = true;
			btnFilterDeleted = CreateFilterButton("🗑️ Удаления (0)", 146, 8, 165, LiveWatchCategory.Deleted);
			btnFilterRenamed = CreateFilterButton("✏️ Переименования (0)", 317, 8, 192, LiveWatchCategory.Renamed);
			btnFilterCheatMods = CreateFilterButton("📦 JAR/EXE/DLL/CFG (0)", 515, 8, 200, LiveWatchCategory.CheatOrModFiles);
			btnFilterBurst = CreateFilterButton("🚨 Тревоги / Всплески (0)", 721, 8, 205, LiveWatchCategory.BurstAlerts);

			Label lblSearch = new Label();
			lblSearch.Text = "🔍 Поиск (файл, путь, событие, вердикт):";
			lblSearch.AutoSize = true;
			lblSearch.ForeColor = Ui.TextSecondary;
			lblSearch.Location = new Point(12, 50);

			txtSearch = new DarkTextBox();
			txtSearch.Size = new Size(330, 24);
			txtSearch.Location = new Point(295, 47);
			txtSearch.TextChanged += delegate { ApplyFilters(); };

			lblWatchStatus = new Label();
			lblWatchStatus.Text = "Мониторинг ФС: Инициализация...";
			lblWatchStatus.AutoSize = true;
			lblWatchStatus.ForeColor = Ui.AccentTeal;
			lblWatchStatus.Location = new Point(645, 50);

			pnlFilters.Controls.Add(btnFilterAll);
			pnlFilters.Controls.Add(btnFilterDeleted);
			pnlFilters.Controls.Add(btnFilterRenamed);
			pnlFilters.Controls.Add(btnFilterCheatMods);
			pnlFilters.Controls.Add(btnFilterBurst);
			pnlFilters.Controls.Add(lblSearch);
			pnlFilters.Controls.Add(txtSearch);
			pnlFilters.Controls.Add(lblWatchStatus);

			// SplitContainer
			DarkSplitContainer splitMain = new DarkSplitContainer();
			splitMain.Dock = DockStyle.Fill;
			splitMain.Orientation = Orientation.Horizontal;
			splitMain.SplitterDistance = 360;
			splitMain.SplitterWidth = 6;
			splitMain.BackColor = Ui.Border;

			lvEvents = new DarkListView();
			lvEvents.Dock = DockStyle.Fill;
			lvEvents.View = View.Details;
			lvEvents.FullRowSelect = true;
			lvEvents.GridLines = true;
			lvEvents.MultiSelect = false;

			lvEvents.Columns.Add("#", 44);
			lvEvents.Columns.Add("Время", 130);
			lvEvents.Columns.Add("Событие", 145);
			lvEvents.Columns.Add("Путь / Файл", 345);
			lvEvents.Columns.Add("Старый путь", 215);
			lvEvents.Columns.Add("Отслеживаемая папка", 180);
			lvEvents.Columns.Add("Правило", 75);
			lvEvents.Columns.Add("Вердикт", 210);

			lvEvents.SelectedIndexChanged += delegate { UpdateSelectedDetail(); };
			splitMain.Panel1.Controls.Add(lvEvents);

			tabDetails = new DarkTabView();
			tabDetails.Dock = DockStyle.Fill;

			txtDetailProtocol = new DarkTextBoxMultiline();
			txtDetailProtocol.Dock = DockStyle.Fill;
			txtDetailProtocol.ReadOnly = true;

			txtRawLogTab = new DarkTextBoxMultiline();
			txtRawLogTab.Dock = DockStyle.Fill;
			txtRawLogTab.ReadOnly = true;

			txtBanGuideTab = new DarkTextBoxMultiline();
			txtBanGuideTab.Dock = DockStyle.Fill;
			txtBanGuideTab.ReadOnly = true;

			tabDetails.AddPage("Детали события ФС", txtDetailProtocol);
			tabDetails.AddPage("Полный журнал и контекст", txtRawLogTab);
			tabDetails.AddPage("Правило 5.08 (Зачистка улик) и Команда бана", txtBanGuideTab);

			splitMain.Panel2.Controls.Add(tabDetails);

			// Bottom Bar
			Panel pnlBottom = new Panel();
			pnlBottom.Dock = DockStyle.Bottom;
			pnlBottom.Height = 52;
			pnlBottom.BackColor = Ui.Surface;
			pnlBottom.Padding = new Padding(12, 10, 12, 10);

			btnToggleWatch = new DarkButton();
			btnToggleWatch.Text = "⏸️ Пауза мониторинга";
			btnToggleWatch.Size = new Size(190, 32);
			btnToggleWatch.Location = new Point(12, 10);
			btnToggleWatch.Click += delegate { ToggleWatching(); };

			btnClearHistory = new DarkButton();
			btnClearHistory.Text = "🧹 Очистить журнал";
			btnClearHistory.Size = new Size(165, 32);
			btnClearHistory.Location = new Point(210, 10);
			btnClearHistory.Click += delegate { ClearEvents(); };

			btnCopyBan = new DarkButton();
			btnCopyBan.Text = "📋 Команда бана 5.08";
			btnCopyBan.Size = new Size(185, 32);
			btnCopyBan.Location = new Point(383, 10);
			btnCopyBan.Click += delegate { CopyBanCommand(); };

			btnExportHtml = new DarkButton();
			btnExportHtml.Text = "📄 Экспорт HTML";
			btnExportHtml.Size = new Size(145, 32);
			btnExportHtml.Location = new Point(576, 10);
			btnExportHtml.Click += delegate { ExportHtmlReport(); };

			btnRefresh = new DarkButton();
			btnRefresh.Text = "🔄 Обновить (F5)";
			btnRefresh.Size = new Size(145, 32);
			btnRefresh.Location = new Point(729, 10);
			btnRefresh.Click += delegate { RefreshFromEngine(); };

			btnClose = new DarkButton();
			btnClose.Text = "❌ Закрыть";
			btnClose.Size = new Size(105, 32);
			btnClose.Location = new Point(882, 10);
			btnClose.Click += delegate { this.Close(); };

			pnlBottom.Controls.Add(btnToggleWatch);
			pnlBottom.Controls.Add(btnClearHistory);
			pnlBottom.Controls.Add(btnCopyBan);
			pnlBottom.Controls.Add(btnExportHtml);
			pnlBottom.Controls.Add(btnRefresh);
			pnlBottom.Controls.Add(btnClose);

			this.Controls.Add(splitMain);
			this.Controls.Add(pnlFilters);
			this.Controls.Add(pnlKpis);
			this.Controls.Add(pnlHeader);
			this.Controls.Add(pnlBottom);
		}

		private DarkButton CreateFilterButton(string text, int x, int y, int width, LiveWatchCategory category)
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
			txtDetailProtocol.Text = "Наблюдение за файловой системой активно. Выберите событие для просмотра подробностей.";
			txtRawLogTab.Text = "Сводка всех зафиксированных операций файловой системы отобразится здесь.";
			txtBanGuideTab.Text = BuildBanGuide(null);
		}

		private void OnEngineFileAlert(LiveFileEventItem item, bool isCritical)
		{
			if (this.IsDisposed || !this.IsHandleCreated) return;
			try
			{
				this.BeginInvoke((MethodInvoker)delegate
				{
					if (!this.IsDisposed)
					{
						RefreshFromEngine();
					}
				});
			}
			catch { }
		}

		private void ToggleWatching()
		{
			if (LiveFileWatcherEngine.IsWatching)
			{
				LiveFileWatcherEngine.StopWatching();
			}
			else
			{
				LiveFileWatcherEngine.StartWatching();
			}
			RefreshFromEngine();
		}

		private void ClearEvents()
		{
			LiveFileWatcherEngine.ClearHistory();
			RefreshFromEngine();
		}

		public void RefreshFromEngine()
		{
			List<LiveFileEventItem> snap = LiveFileWatcherEngine.GetSnapshot();
			allEvents = snap != null ? new List<LiveFileEventItem>(snap) : new List<LiveFileEventItem>();
			allEvents.Sort(delegate(LiveFileEventItem a, LiveFileEventItem b)
			{
				return b.Timestamp.CompareTo(a.Timestamp);
			});

			int total = LiveFileWatcherEngine.TotalEventsCount;
			int deleted = LiveFileWatcherEngine.DeletedCount;
			int viol = LiveFileWatcherEngine.ViolationCount;
			bool hasBurst = LiveFileWatcherEngine.HasMassDeletionBurst;
			bool watching = LiveFileWatcherEngine.IsWatching;

			int renamed = 0;
			int cheatMods = 0;
			int bursts = 0;
			foreach (LiveFileEventItem ev in allEvents)
			{
				if (IsRenamedEvent(ev)) renamed++;
				if (IsCheatOrModEvent(ev)) cheatMods++;
				if (IsBurstOrViolationEvent(ev)) bursts++;
			}

			kpiTotalEvents.SetValue(total);
			kpiViolations.SetValue(viol);
			kpiDeleted.SetValue(deleted);
			kpiRenamed.SetValue(renamed);
			kpiCheatMods.SetValue(cheatMods);
			kpiBurst.SetValue(hasBurst ? 1 : 0);

			btnFilterAll.Text = string.Format("Все ({0})", allEvents.Count);
			btnFilterDeleted.Text = string.Format("🗑️ Удаления ({0})", CountCategory(LiveWatchCategory.Deleted));
			btnFilterRenamed.Text = string.Format("✏️ Переименования ({0})", renamed);
			btnFilterCheatMods.Text = string.Format("📦 JAR/EXE/DLL/CFG ({0})", cheatMods);
			btnFilterBurst.Text = string.Format("🚨 Тревоги / Всплески ({0})", bursts);

			if (btnToggleWatch != null)
			{
				btnToggleWatch.Text = watching ? "⏸️ Пауза мониторинга" : "▶️ Возобновить мониторинг";
			}

			if (hasBurst || viol > 0)
			{
				lblWatchStatus.ForeColor = Ui.AccentRed;
				lblWatchStatus.Text = string.Format("🚨 ТРЕВОГА 5.08! Нарушений: {0} | Удалений: {1} | Монитор: {2}",
					viol, deleted, watching ? "Активен" : "На паузе");
			}
			else if (watching)
			{
				lblWatchStatus.ForeColor = Ui.AccentGreen;
				lblWatchStatus.Text = string.Format("👁️ Мониторинг активен | Зафиксировано событий: {0} | Удалений: {1} | Чисто", total, deleted);
			}
			else
			{
				lblWatchStatus.ForeColor = Ui.AccentOrange;
				lblWatchStatus.Text = string.Format("⏸️ Мониторинг приостановлен | Всего событий в журнале: {0}", total);
			}

			ApplyFilters();
		}

		private int CountCategory(LiveWatchCategory cat)
		{
			int count = 0;
			foreach (LiveFileEventItem ev in allEvents)
			{
				if (MatchesCategory(ev, cat)) count++;
			}
			return count;
		}

		private static bool IsDeletedEvent(LiveFileEventItem ev)
		{
			if (ev == null || string.IsNullOrEmpty(ev.EventType)) return false;
			return string.Equals(ev.EventType, "Deleted", StringComparison.OrdinalIgnoreCase) ||
				   string.Equals(ev.EventType, "MassDeletionBurst", StringComparison.OrdinalIgnoreCase);
		}

		private static bool IsRenamedEvent(LiveFileEventItem ev)
		{
			return ev != null && string.Equals(ev.EventType ?? "", "Renamed", StringComparison.OrdinalIgnoreCase);
		}

		private static bool IsBurstOrViolationEvent(LiveFileEventItem ev)
		{
			if (ev == null) return false;
			return ev.IsViolation || string.Equals(ev.EventType ?? "", "MassDeletionBurst", StringComparison.OrdinalIgnoreCase);
		}

		private static bool IsCheatOrModEvent(LiveFileEventItem ev)
		{
			if (ev == null) return false;
			string p = (ev.FullPath ?? "").ToLowerInvariant();
			string op = (ev.OldPath ?? "").ToLowerInvariant();
			return p.EndsWith(".jar") || p.EndsWith(".exe") || p.EndsWith(".dll") || p.EndsWith(".pf") ||
				   p.EndsWith(".cfg") || p.Contains("history.db") || p.Contains("systemdlc") ||
				   op.EndsWith(".jar") || op.EndsWith(".exe") || op.EndsWith(".dll") || op.EndsWith(".pf") ||
				   (ev.IsViolation && !string.Equals(ev.EventType ?? "", "MassDeletionBurst", StringComparison.OrdinalIgnoreCase));
		}

		private static bool MatchesCategory(LiveFileEventItem ev, LiveWatchCategory cat)
		{
			switch (cat)
			{
				case LiveWatchCategory.Deleted: return IsDeletedEvent(ev);
				case LiveWatchCategory.Renamed: return IsRenamedEvent(ev);
				case LiveWatchCategory.CheatOrModFiles: return IsCheatOrModEvent(ev);
				case LiveWatchCategory.BurstAlerts: return IsBurstOrViolationEvent(ev);
				default: return true;
			}
		}

		private void SetFilter(LiveWatchCategory cat)
		{
			currentFilter = cat;
			btnFilterAll.AccentStyle = (cat == LiveWatchCategory.All);
			btnFilterDeleted.AccentStyle = (cat == LiveWatchCategory.Deleted);
			btnFilterRenamed.AccentStyle = (cat == LiveWatchCategory.Renamed);
			btnFilterCheatMods.AccentStyle = (cat == LiveWatchCategory.CheatOrModFiles);
			btnFilterBurst.AccentStyle = (cat == LiveWatchCategory.BurstAlerts);
			ApplyFilters();
		}

		private void ApplyFilters()
		{
			string search = (txtSearch != null && txtSearch.Text != null) ? txtSearch.Text.ToLowerInvariant().Trim() : "";
			filteredEvents.Clear();

			foreach (LiveFileEventItem ev in allEvents)
			{
				if (!MatchesCategory(ev, currentFilter)) continue;
				if (!string.IsNullOrEmpty(search))
				{
					bool hit = ContainsIgnoreCase(ev.EventType, search) ||
							   ContainsIgnoreCase(ev.FullPath, search) ||
							   ContainsIgnoreCase(ev.OldPath, search) ||
							   ContainsIgnoreCase(ev.WatchedRoot, search) ||
							   ContainsIgnoreCase(ev.Verdict, search) ||
							   ContainsIgnoreCase(ev.Details, search);
					if (!hit) continue;
				}
				filteredEvents.Add(ev);
			}

			RenderListView();
		}

		private static bool ContainsIgnoreCase(string source, string termLower)
		{
			return !string.IsNullOrEmpty(source) && source.ToLowerInvariant().Contains(termLower);
		}

		private void RenderListView()
		{
			lvEvents.BeginUpdate();
			lvEvents.Items.Clear();

			int idx = 1;
			foreach (LiveFileEventItem ev in filteredEvents)
			{
				ListViewItem lvi = new ListViewItem(idx.ToString());
				lvi.SubItems.Add(ev.Timestamp.ToString("HH:mm:ss.fff"));
				lvi.SubItems.Add(FormatEventType(ev.EventType));
				lvi.SubItems.Add(string.IsNullOrEmpty(ev.FullPath) ? "—" : ev.FullPath);
				lvi.SubItems.Add(string.IsNullOrEmpty(ev.OldPath) ? "—" : ev.OldPath);
				lvi.SubItems.Add(string.IsNullOrEmpty(ev.WatchedRoot) ? "—" : ev.WatchedRoot);
				lvi.SubItems.Add(string.IsNullOrEmpty(ev.RuleViolation) ? (ev.IsViolation ? "5.08" : "ИНФО") : ev.RuleViolation);
				lvi.SubItems.Add(string.IsNullOrEmpty(ev.Verdict) ? "—" : ev.Verdict);

				lvi.ForeColor = GetRowColor(ev);
				lvi.Tag = ev;
				lvEvents.Items.Add(lvi);
				idx++;
			}

			lvEvents.EndUpdate();
			if (lvEvents.Items.Count > 0)
			{
				lvEvents.Items[0].Selected = true;
			}
			else
			{
				txtDetailProtocol.Text = LiveFileWatcherEngine.IsWatching
					? "👁️ Наблюдение активно. Подозрительных удалений или переименований пока не зафиксировано."
					: "⏸️ Мониторинг приостановлен. Событий по выбранному фильтру нет.";
				txtRawLogTab.Text = BuildRawLogSummary();
				txtBanGuideTab.Text = BuildBanGuide(null);
			}
		}

		private static Color GetRowColor(LiveFileEventItem ev)
		{
			if (ev == null) return Ui.TextPrimary;
			if (ev.Severity == CheckSeverity.Critical || ev.IsViolation) return Ui.AccentRed;
			if (ev.Severity == CheckSeverity.Warning || ev.Severity == CheckSeverity.NeedsCheck) return Ui.AccentOrange;
			return Ui.AccentGreen;
		}

		private static string FormatEventType(string eventType)
		{
			if (string.IsNullOrEmpty(eventType)) return "—";
			switch (eventType.ToLowerInvariant())
			{
				case "deleted": return "🗑️ Удаление";
				case "renamed": return "✏️ Переименование";
				case "created": return "➕ Создание";
				case "modified": return "📝 Изменение";
				case "massdeletionburst": return "🚨 Массовое удаление";
				default: return eventType;
			}
		}

		private void UpdateSelectedDetail()
		{
			if (lvEvents.SelectedItems.Count == 0) return;
			LiveFileEventItem ev = lvEvents.SelectedItems[0].Tag as LiveFileEventItem;
			if (ev == null) return;

			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== КАРТОЧКА СОБЫТИЯ ФАЙЛОВОЙ СИСТЕМЫ (LIVE FILE WATCHER) ===");
			sb.AppendLine(string.Format("Время фиксации:  {0:dd.MM.yyyy HH:mm:ss.fff}", ev.Timestamp));
			sb.AppendLine(string.Format("Тип события:     {0} ({1})", FormatEventType(ev.EventType), ev.EventType));
			sb.AppendLine(string.Format("Путь к объекту:  {0}", string.IsNullOrEmpty(ev.FullPath) ? "—" : ev.FullPath));
			if (!string.IsNullOrEmpty(ev.OldPath))
			{
				sb.AppendLine(string.Format("Исходное имя:    {0}", ev.OldPath));
			}
			sb.AppendLine(string.Format("Каталог:         {0}", string.IsNullOrEmpty(ev.WatchedRoot) ? "—" : ev.WatchedRoot));
			sb.AppendLine(string.Format("Критичность:     {0}", ev.Severity));
			sb.AppendLine(string.Format("Правило:         {0}", string.IsNullOrEmpty(ev.RuleViolation) ? "—" : ev.RuleViolation));
			sb.AppendLine(string.Format("Вердикт:         {0}", string.IsNullOrEmpty(ev.Verdict) ? "—" : ev.Verdict));
			sb.AppendLine();
			sb.AppendLine("Детали:");
			sb.AppendLine(string.IsNullOrEmpty(ev.Details) ? "Дополнительные сведения отсутствуют." : ev.Details);
			txtDetailProtocol.Text = sb.ToString();

			txtRawLogTab.Text = BuildRawLogSummary();
			txtBanGuideTab.Text = BuildBanGuide(ev);
		}

		private string BuildRawLogSummary()
		{
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== СВОДКА ТЕЛЕМЕТРИИ LIVE FILE WATCHER ===");
			sb.AppendLine(string.Format("Состояние монитора:    {0}", LiveFileWatcherEngine.IsWatching ? "АКТИВЕН" : "ПАУЗА"));
			sb.AppendLine(string.Format("Всего событий:         {0}", LiveFileWatcherEngine.TotalEventsCount));
			sb.AppendLine(string.Format("Зафиксировано удалений:{0}", LiveFileWatcherEngine.DeletedCount));
			sb.AppendLine(string.Format("Тревог / Нарушений:    {0}", LiveFileWatcherEngine.ViolationCount));
			sb.AppendLine(string.Format("Массовое удаление:     {0}", LiveFileWatcherEngine.HasMassDeletionBurst ? "ДА (CRITICAL 5.08)" : "Нет"));
			sb.AppendLine();
			sb.AppendLine("Последние события (до 40):");
			int max = Math.Min(40, allEvents.Count);
			for (int i = 0; i < max; i++)
			{
				LiveFileEventItem ev = allEvents[i];
				sb.AppendLine(string.Format("[{0:HH:mm:ss.fff}] [{1}] {2} -> {3}", ev.Timestamp, ev.EventType, ev.FullPath, ev.Verdict));
			}
			return sb.ToString();
		}

		private string BuildBanGuide(LiveFileEventItem ev)
		{
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("=== ВЕРДИКТ ПО ПРАВИЛУ 5.08 И КОМАНДА БАНА ===");
			if (ev != null && ev.IsViolation)
			{
				sb.AppendLine("🚨 ЗАФИКСИРОВАНА ЗАЧИСТКА / ПОПЫТКА СОКРЫТИЯ УЛИК ВО ВРЕМЯ ПРОВЕРКИ (5.08)!");
				sb.AppendLine(string.Format("Файл/Событие: {0}", ev.FullPath));
				sb.AppendLine();
				sb.AppendLine("Команда бана:");
				sb.AppendLine(BuildBanCommandForEvent(ev));
			}
			else if (LiveFileWatcherEngine.ViolationCount > 0 || LiveFileWatcherEngine.HasMassDeletionBurst)
			{
				sb.AppendLine("🚨 В журнале мониторинга зафиксированы критические удаления или массовая зачистка!");
				sb.AppendLine("Рекомендуемая команда бана:");
				sb.AppendLine(BuildBanCommandForEvent(null));
			}
			else
			{
				sb.AppendLine("🟢 За время наблюдения подозрительного удаления модов, .exe/.dll/.pf или массовой зачистки не выявлено.");
			}

			sb.AppendLine();
			sb.AppendLine("Критерии тревоги Live File Watcher (5.08):");
			sb.AppendLine(" - Удаление >= 5 файлов за 15 секунд в контролируемых каталогах (MassDeletionBurst -> 5.08).");
			sb.AppendLine(" - Удаление или переименование .jar, .exe, .dll, .pf, .cfg, history.db или файлов с сигнатурами читов.");
			return sb.ToString();
		}

		private string BuildBanCommandForEvent(LiveFileEventItem ev)
		{
			if (ev == null)
			{
				return string.Format("/ban {0} 30d 5.08 - Массовое удаление / зачистка улик во время ScreenShare", targetPlayer);
			}
			string fileName = Path.GetFileName(ev.FullPath ?? "");
			if (string.IsNullOrEmpty(fileName)) fileName = "файлы";
			return string.Format("/ban {0} 30d 5.08 - Удаление/скрытие файла во время проверки ({1})", targetPlayer, fileName);
		}

		private void CopyBanCommand()
		{
			LiveFileEventItem selected = null;
			if (lvEvents.SelectedItems.Count > 0)
			{
				selected = lvEvents.SelectedItems[0].Tag as LiveFileEventItem;
			}
			else
			{
				foreach (LiveFileEventItem ev in allEvents)
				{
					if (ev.IsViolation)
					{
						selected = ev;
						break;
					}
				}
			}

			if (selected == null && LiveFileWatcherEngine.ViolationCount == 0 && !LiveFileWatcherEngine.HasMassDeletionBurst)
			{
				MessageBox.Show("Нарушений удаления файлов для команды бана не зафиксировано.", "Копирование", MessageBoxButtons.OK, MessageBoxIcon.Information);
				return;
			}

			string cmd = BuildBanCommandForEvent(selected);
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
			sfd.FileName = string.Format("LiveFileWatcher_{0}_{1:yyyyMMdd_HHmm}.html", targetPlayer, DateTime.Now);

			if (sfd.ShowDialog() == DialogResult.OK)
			{
				try
				{
					StringBuilder sb = new StringBuilder();
					sb.AppendLine("<!DOCTYPE html><html><head><meta charset='utf-8'>");
					sb.AppendLine("<title>Отчёт Live File Watcher (5.08)</title>");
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
					sb.AppendLine(string.Format("<h1>👁️ Отчёт Live File Watcher: {0}</h1>", HtmlEsc(targetPlayer)));
					sb.AppendLine(string.Format("<div class='meta'>Дата: {0:dd.MM.yyyy HH:mm:ss} | Событий: {1} | Нарушений (5.08): {2} | Всплеск удалений: {3}</div>",
						DateTime.Now, LiveFileWatcherEngine.TotalEventsCount, LiveFileWatcherEngine.ViolationCount, LiveFileWatcherEngine.HasMassDeletionBurst ? "ДА" : "Нет"));
					sb.AppendLine("<table>");
					sb.AppendLine("<tr><th>#</th><th>Время</th><th>Событие</th><th>Путь</th><th>Старый путь</th><th>Правило</th><th>Вердикт</th></tr>");

					int rowIdx = 1;
					foreach (LiveFileEventItem ev in allEvents)
					{
						string cls = (ev.Severity == CheckSeverity.Critical || ev.IsViolation) ? "crit" : ((ev.Severity == CheckSeverity.Warning) ? "warn" : "ok");
						sb.AppendLine(string.Format("<tr class='{0}'><td>{1}</td><td>{2:HH:mm:ss.fff}</td><td>{3}</td><td>{4}</td><td>{5}</td><td>{6}</td><td>{7}</td></tr>",
							cls,
							rowIdx++,
							ev.Timestamp,
							HtmlEsc(FormatEventType(ev.EventType)),
							HtmlEsc(ev.FullPath ?? "—"),
							HtmlEsc(ev.OldPath ?? "—"),
							HtmlEsc(ev.RuleViolation ?? "—"),
							HtmlEsc(ev.Verdict ?? "—")));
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
