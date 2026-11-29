using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MCCheatChecker
{
	public class ArchiverAndEditorForensicsViewerForm : Form
	{
		private string targetPlayer;
		private ArchiverEditorScanResult lastResult;
		private List<ArchiverEditorEvidenceItem> allItems = new List<ArchiverEditorEvidenceItem>();
		private ArchiverEditorCategory currentFilter = ArchiverEditorCategory.All;
		private int scanGeneration = 0;
		private bool isScanning = false;

		private Label lblTitle;
		private Label lblSubtitle;
		private Label lblScanStatus;
		private DarkTextBox txtSearch;

		private KpiCard kpiTotalScanned;
		private KpiCard kpiCheatsFound;
		private KpiCard kpiDeletedCheats;
		private KpiCard kpiViolations;
		private KpiCard kpiVerdict;

		private FlowLayoutPanel filterPanel;
		private Dictionary<ArchiverEditorCategory, Button> filterButtons = new Dictionary<ArchiverEditorCategory, Button>();

		private DarkListView lvEvidence;
		private TextBox txtDetails;
		private TextBox txtBanVerdict;

		private Button btnRefresh;
		private Button btnExportHtml;
		private Button btnCopyBan;
		private Button btnClose;

		public ArchiverAndEditorForensicsViewerForm(string playerName = "Player")
		{
			this.targetPlayer = string.IsNullOrEmpty(playerName) ? "Player" : playerName;

			InitializeComponentCustom();
			StartScanAsync();
		}

		private void InitializeComponentCustom()
		{
			this.Text = "MCCheatChecker · Аудит архиваторов и редакторов кода (Step 100 · Tool 103)";
			this.Size = new Size(1280, 800);
			this.MinimumSize = new Size(1100, 700);
			this.StartPosition = FormStartPosition.CenterScreen;
			this.BackColor = Ui.Backdrop;
			this.ForeColor = Ui.TextPrimary;
			this.Font = Ui.FontBody(9f);
			this.KeyPreview = true;
			this.DoubleBuffered = true;

			this.KeyDown += delegate(object sender, KeyEventArgs e)
			{
				if (e.KeyCode == Keys.Escape)
				{
					this.Close();
					e.Handled = true;
				}
				else if (e.KeyCode == Keys.F5)
				{
					StartScanAsync();
					e.Handled = true;
				}
			};

			// Header Panel
			Panel pnlHeader = new Panel
			{
				Dock = DockStyle.Top,
				Height = 85,
				BackColor = Ui.Surface,
				Padding = new Padding(20, 12, 20, 10)
			};
			pnlHeader.Paint += delegate(object s, PaintEventArgs e)
			{
				using (Pen pen = new Pen(Ui.Border, 1f))
				{
					e.Graphics.DrawLine(pen, 0, pnlHeader.Height - 1, pnlHeader.Width, pnlHeader.Height - 1);
				}
			};

			lblTitle = new Label
			{
				Text = "📦  АУДИТ АРХИВАТОРОВ И РЕДАКТОРОВ КОДА (STEP 100 · TOOL 103)",
				Font = Ui.FontTitle(12f, true),
				ForeColor = Ui.AccentTeal,
				AutoSize = true,
				Location = new Point(18, 12)
			};

			lblSubtitle = new Label
			{
				Text = "WinRAR ArcHistory, 7-Zip FM, Notepad++ session/backup, VS Code workspaceStorage, Sublime & удалённые читы (5.01 / 5.04 / 5.08)",
				Font = Ui.FontBody(8.75f),
				ForeColor = Ui.TextSecondary,
				AutoSize = true,
				Location = new Point(20, 42)
			};

			lblScanStatus = new Label
			{
				Text = "Готов к глубокому криминалистическому анализу",
				Font = Ui.FontBody(8.5f, false),
				ForeColor = Ui.AccentGreen,
				AutoSize = true,
				Location = new Point(20, 62)
			};

			pnlHeader.Controls.Add(lblTitle);
			pnlHeader.Controls.Add(lblSubtitle);
			pnlHeader.Controls.Add(lblScanStatus);

			// KPI Panel
			Panel pnlKpi = new Panel
			{
				Dock = DockStyle.Top,
				Height = 88,
				BackColor = Ui.Backdrop,
				Padding = new Padding(15, 8, 15, 8)
			};

			kpiTotalScanned = new KpiCard("Всего записей", Ui.AccentBlue, "В архиваторах и IDE");
			kpiCheatsFound = new KpiCard("Следов читов", Ui.AccentRed, "Сигнатуры софта");
			kpiDeletedCheats = new KpiCard("Удалено с диска", Ui.AccentOrange, "Вайп улик (5.04)");
			kpiViolations = new KpiCard("Нарушений правил", Ui.AccentPurple, "Atlantis 5.01/5.08");
			kpiVerdict = new KpiCard("Вердикт регламента", Ui.AccentGreen, "Статус проверки");

			kpiTotalScanned.Size = new Size(210, 72);
			kpiCheatsFound.Size = new Size(210, 72);
			kpiDeletedCheats.Size = new Size(210, 72);
			kpiViolations.Size = new Size(210, 72);
			kpiVerdict.Size = new Size(280, 72);

			kpiTotalScanned.Location = new Point(15, 8);
			kpiCheatsFound.Location = new Point(235, 8);
			kpiDeletedCheats.Location = new Point(455, 8);
			kpiViolations.Location = new Point(675, 8);
			kpiVerdict.Location = new Point(895, 8);

			pnlKpi.Controls.Add(kpiTotalScanned);
			pnlKpi.Controls.Add(kpiCheatsFound);
			pnlKpi.Controls.Add(kpiDeletedCheats);
			pnlKpi.Controls.Add(kpiViolations);
			pnlKpi.Controls.Add(kpiVerdict);

			// Filter & Search Panel
			Panel pnlControls = new Panel
			{
				Dock = DockStyle.Top,
				Height = 44,
				BackColor = Ui.Surface,
				Padding = new Padding(15, 6, 15, 6)
			};
			pnlControls.Paint += delegate(object s, PaintEventArgs e)
			{
				using (Pen pen = new Pen(Ui.Border, 1f))
				{
					e.Graphics.DrawLine(pen, 0, pnlControls.Height - 1, pnlControls.Width, pnlControls.Height - 1);
				}
			};

			filterPanel = new FlowLayoutPanel
			{
				Dock = DockStyle.Left,
				Width = 840,
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				BackColor = Color.Transparent
			};

			AddFilterButton(ArchiverEditorCategory.All, "Все артефакты");
			AddFilterButton(ArchiverEditorCategory.WinRarHistory, "WinRAR ArcHistory");
			AddFilterButton(ArchiverEditorCategory.SevenZipHistory, "7-Zip History");
			AddFilterButton(ArchiverEditorCategory.NotepadPlusPlus, "Notepad++ (Tabs/Backups)");
			AddFilterButton(ArchiverEditorCategory.VsCodeAndIdes, "VS Code / IDEs");
			AddFilterButton(ArchiverEditorCategory.DeletedCheatArtifacts, "⚠️ Удалённый софт (5.04)");

			txtSearch = new DarkTextBox
			{
				Dock = DockStyle.Right,
				Width = 280,
				Height = 28
			};
			txtSearch.TextChanged += delegate { ApplyFilters(); };

			Label lblSearch = new Label
			{
				Text = "🔍 Поиск:",
				ForeColor = Ui.TextSecondary,
				Dock = DockStyle.Right,
				AutoSize = true,
				Padding = new Padding(0, 6, 8, 0)
			};

			pnlControls.Controls.Add(filterPanel);
			pnlControls.Controls.Add(txtSearch);
			pnlControls.Controls.Add(lblSearch);

			// Bottom Button Bar
			Panel pnlBottom = new Panel
			{
				Dock = DockStyle.Bottom,
				Height = 52,
				BackColor = Ui.Surface,
				Padding = new Padding(15, 8, 15, 8)
			};
			pnlBottom.Paint += delegate(object s, PaintEventArgs e)
			{
				using (Pen pen = new Pen(Ui.Border, 1f))
				{
					e.Graphics.DrawLine(pen, 0, 0, pnlBottom.Width, 0);
				}
			};

			btnRefresh = new Button
			{
				Text = "🔄 Пересканировать (F5)",
				FlatStyle = FlatStyle.Flat,
				BackColor = Ui.SurfaceAlt,
				ForeColor = Ui.TextPrimary,
				Height = 34,
				Width = 180,
				Location = new Point(15, 9),
				Cursor = Cursors.Hand
			};
			btnRefresh.FlatAppearance.BorderColor = Ui.Border;
			btnRefresh.Click += delegate { StartScanAsync(); };

			btnExportHtml = new Button
			{
				Text = "📄 Экспорт HTML-досье",
				FlatStyle = FlatStyle.Flat,
				BackColor = Ui.SurfaceAlt,
				ForeColor = Ui.AccentTeal,
				Height = 34,
				Width = 180,
				Location = new Point(205, 9),
				Cursor = Cursors.Hand
			};
			btnExportHtml.FlatAppearance.BorderColor = Ui.Border;
			btnExportHtml.Click += delegate { ExportHtmlReport(); };

			btnCopyBan = new Button
			{
				Text = "📋 Скопировать вердикт (Atlantis CPVP)",
				FlatStyle = FlatStyle.Flat,
				BackColor = Ui.AccentRed,
				ForeColor = Color.White,
				Height = 34,
				Width = 260,
				Location = new Point(395, 9),
				Cursor = Cursors.Hand
			};
			btnCopyBan.FlatAppearance.BorderColor = Ui.AccentRed;
			btnCopyBan.Click += delegate { CopyBanVerdictToClipboard(); };

			btnClose = new Button
			{
				Text = "Закрыть (Esc)",
				FlatStyle = FlatStyle.Flat,
				BackColor = Ui.SurfaceAlt,
				ForeColor = Ui.TextPrimary,
				Height = 34,
				Width = 120,
				Anchor = AnchorStyles.Top | AnchorStyles.Right,
				Location = new Point(pnlBottom.Width - 135, 9),
				Cursor = Cursors.Hand
			};
			btnClose.FlatAppearance.BorderColor = Ui.Border;
			btnClose.Click += delegate { this.Close(); };

			pnlBottom.Controls.Add(btnRefresh);
			pnlBottom.Controls.Add(btnExportHtml);
			pnlBottom.Controls.Add(btnCopyBan);
			pnlBottom.Controls.Add(btnClose);

			// Center Splitter & Main View
			SplitContainer splitMain = new SplitContainer
			{
				Dock = DockStyle.Fill,
				Orientation = Orientation.Horizontal,
				SplitterDistance = 420,
				BackColor = Ui.Border
			};

			// Top: ListView
			lvEvidence = new DarkListView
			{
				Dock = DockStyle.Fill,
				View = View.Details,
				FullRowSelect = true,
				GridLines = true,
				MultiSelect = false,
				Font = Ui.FontBody(9f)
			};

			lvEvidence.Columns.Add("#", 45);
			lvEvidence.Columns.Add("Приложение", 110);
			lvEvidence.Columns.Add("Тип артефакта", 145);
			lvEvidence.Columns.Add("Статус на диске", 135);
			lvEvidence.Columns.Add("Чит / Софт", 120);
			lvEvidence.Columns.Add("Правило", 85);
			lvEvidence.Columns.Add("Путь к файлу / проекту", 460);

			lvEvidence.SelectedIndexChanged += delegate { UpdateSelectedItemDetails(); };

			splitMain.Panel1.Controls.Add(lvEvidence);

			// Bottom: Tabs for Details & Ban Verdict
			TabControl tabDetails = new TabControl
			{
				Dock = DockStyle.Fill,
				Font = Ui.FontBody(9f)
			};

			TabPage tabDetail = new TabPage("📝 Криминалистические детали артефакта")
			{
				BackColor = Ui.Backdrop
			};
			txtDetails = new TextBox
			{
				Dock = DockStyle.Fill,
				Multiline = true,
				ReadOnly = true,
				ScrollBars = ScrollBars.Both,
				BackColor = Ui.Surface,
				ForeColor = Ui.TextPrimary,
				Font = new Font("Consolas", 9.25f, FontStyle.Regular),
				BorderStyle = BorderStyle.None
			};
			tabDetail.Controls.Add(txtDetails);

			TabPage tabBan = new TabPage("⚖️ Готовый вердикт для модератора (Atlantis CPVP 5.01 / 5.04 / 5.08)")
			{
				BackColor = Ui.Backdrop
			};
			txtBanVerdict = new TextBox
			{
				Dock = DockStyle.Fill,
				Multiline = true,
				ReadOnly = true,
				ScrollBars = ScrollBars.Both,
				BackColor = Ui.Surface,
				ForeColor = Ui.AccentTeal,
				Font = new Font("Consolas", 9.25f, FontStyle.Regular),
				BorderStyle = BorderStyle.None
			};
			tabBan.Controls.Add(txtBanVerdict);

			tabDetails.TabPages.Add(tabDetail);
			tabDetails.TabPages.Add(tabBan);

			splitMain.Panel2.Controls.Add(tabDetails);

			// Add Controls to Form
			this.Controls.Add(splitMain);
			this.Controls.Add(pnlControls);
			this.Controls.Add(pnlKpi);
			this.Controls.Add(pnlHeader);
			this.Controls.Add(pnlBottom);
		}

		private void AddFilterButton(ArchiverEditorCategory category, string text)
		{
			Button btn = new Button
			{
				Text = text,
				Tag = category,
				FlatStyle = FlatStyle.Flat,
				Height = 28,
				AutoSize = true,
				Margin = new Padding(2, 2, 4, 2),
				Cursor = Cursors.Hand,
				Font = Ui.FontBody(8.5f),
				BackColor = (category == currentFilter) ? Ui.AccentBlue : Ui.SurfaceAlt,
				ForeColor = (category == currentFilter) ? Color.White : Ui.TextPrimary
			};
			btn.FlatAppearance.BorderColor = Ui.Border;
			btn.Click += delegate
			{
				currentFilter = (ArchiverEditorCategory)btn.Tag;
				UpdateFilterButtonsVisuals();
				ApplyFilters();
			};

			filterButtons[category] = btn;
			filterPanel.Controls.Add(btn);
		}

		private void UpdateFilterButtonsVisuals()
		{
			foreach (KeyValuePair<ArchiverEditorCategory, Button> kvp in filterButtons)
			{
				bool isSelected = (kvp.Key == currentFilter);
				kvp.Value.BackColor = isSelected ? Ui.AccentBlue : Ui.SurfaceAlt;
				kvp.Value.ForeColor = isSelected ? Color.White : Ui.TextPrimary;
			}
		}

		private void StartScanAsync()
		{
			if (isScanning) return;
			isScanning = true;
			int gen = ++scanGeneration;

			lblScanStatus.Text = "⏳ Сканирование реестра WinRAR, 7-Zip, сессий Notepad++, VS Code, Sublime Text...";
			lblScanStatus.ForeColor = Ui.AccentOrange;

			ThreadPool.QueueUserWorkItem(delegate
			{
				try
				{
					ArchiverEditorScanResult res = ArchiverAndEditorForensicsEngine.RunFullScan(targetPlayer);

					if (this.IsDisposed || gen != scanGeneration) return;

					this.BeginInvoke(new Action(delegate
					{
						if (this.IsDisposed || gen != scanGeneration) return;
						isScanning = false;
						this.lastResult = res;
						this.allItems = res.EvidenceList;

						// Update KPIs
						kpiTotalScanned.SetValue(res.TotalEntriesScanned);
						kpiCheatsFound.SetValue(res.CheatEntriesFound);
						kpiDeletedCheats.SetValue(res.DeletedCheatsCount);
						kpiViolations.SetValue(res.ViolationsCount);
						kpiVerdict.SetValue(res.ViolationsCount > 0 ? Math.Max(1, res.ViolationsCount) : 0);

						if (res.ViolationsCount > 0)
						{
							lblScanStatus.Text = "⚠️ " + res.OverallVerdict;
							lblScanStatus.ForeColor = Ui.AccentRed;
						}
						else
						{
							lblScanStatus.Text = "✅ Чисто: Подозрительных читов или удаленных скриптов в архиваторах/редакторах не найдено";
							lblScanStatus.ForeColor = Ui.AccentGreen;
						}

						txtBanVerdict.Text = res.DetailedBanReport;
						ApplyFilters();
					}));
				}
				catch (Exception ex)
				{
					if (this.IsDisposed || gen != scanGeneration) return;
					this.BeginInvoke(new Action(delegate
					{
						isScanning = false;
						lblScanStatus.Text = "❌ Ошибка сканирования: " + ex.Message;
						lblScanStatus.ForeColor = Ui.AccentRed;
					}));
				}
			});
		}

		private void ApplyFilters()
		{
			lvEvidence.BeginUpdate();
			lvEvidence.Items.Clear();

			string search = txtSearch != null ? txtSearch.Text.Trim().ToLowerInvariant() : "";

			foreach (ArchiverEditorEvidenceItem item in allItems)
			{
				// Category filter
				if (currentFilter != ArchiverEditorCategory.All)
				{
					if (currentFilter == ArchiverEditorCategory.DeletedCheatArtifacts)
					{
						if (!item.IsCheatArtifact || item.FileExistsOnDisk)
							continue;
					}
					else if (item.Category != currentFilter)
					{
						continue;
					}
				}

				// Search filter
				if (!string.IsNullOrEmpty(search))
				{
					bool match = (item.SourceApp != null && item.SourceApp.ToLowerInvariant().Contains(search)) ||
								 (item.ArtifactType != null && item.ArtifactType.ToLowerInvariant().Contains(search)) ||
								 (item.FilePathOrTarget != null && item.FilePathOrTarget.ToLowerInvariant().Contains(search)) ||
								 (item.DetectedCheatFamily != null && item.DetectedCheatFamily.ToLowerInvariant().Contains(search)) ||
								 (item.Details != null && item.Details.ToLowerInvariant().Contains(search));
					if (!match) continue;
				}

				ListViewItem lvi = new ListViewItem(item.Index.ToString());
				lvi.SubItems.Add(item.SourceApp ?? "");
				lvi.SubItems.Add(item.ArtifactType ?? "");
				lvi.SubItems.Add(item.FileExistsOnDisk ? "Существует на диске" : "❌ УДАЛЕН ПЕРЕД СС");
				lvi.SubItems.Add(item.IsCheatArtifact ? ("⚠️ " + item.DetectedCheatFamily) : "—");
				lvi.SubItems.Add(item.TargetRule ?? "");
				lvi.SubItems.Add(item.FilePathOrTarget ?? "");
				lvi.Tag = item;

				if (item.IsCheatArtifact)
				{
					if (!item.FileExistsOnDisk)
					{
						lvi.BackColor = Color.FromArgb(48, 16, 16);
						lvi.ForeColor = Color.FromArgb(255, 120, 120);
					}
					else
					{
						lvi.BackColor = Color.FromArgb(42, 28, 10);
						lvi.ForeColor = Color.FromArgb(255, 190, 80);
					}
				}
				else if (item.Severity == "SUSPICIOUS")
				{
					lvi.ForeColor = Ui.AccentOrange;
				}
				else
				{
					lvi.ForeColor = Ui.TextPrimary;
				}

				lvEvidence.Items.Add(lvi);
			}

			lvEvidence.EndUpdate();

			if (lvEvidence.Items.Count > 0)
			{
				lvEvidence.Items[0].Selected = true;
			}
			else
			{
				txtDetails.Text = "Нет артефактов, соответствующих текущему фильтру.";
			}
		}

		private void UpdateSelectedItemDetails()
		{
			if (lvEvidence.SelectedItems.Count == 0)
			{
				txtDetails.Text = string.Empty;
				return;
			}

			ArchiverEditorEvidenceItem item = lvEvidence.SelectedItems[0].Tag as ArchiverEditorEvidenceItem;
			if (item == null) return;

			StringBuilder sb = new StringBuilder();
			sb.AppendLine("================================================================================");
			sb.AppendLine("  КРИМИНАЛИСТИЧЕСКАЯ КАРТОЧКА АРТЕФАКТА АРХИВАТОРА / РЕДАКТОРА");
			sb.AppendLine("================================================================================");
			sb.AppendLine("Индекс записи       : #" + item.Index);
			sb.AppendLine("Приложение          : " + item.SourceApp);
			sb.AppendLine("Тип артефакта       : " + item.ArtifactType);
			sb.AppendLine("Путь / Значение     : " + item.FilePathOrTarget);
			sb.AppendLine("Статус на диске     : " + (item.FileExistsOnDisk ? "СУЩЕСТВУЕТ" : "❌ УДАЛЕН С ДИСКА (СОКРЫТИЕ УЛИК 5.04)"));
			sb.AppendLine("Чит-сигнатура       : " + (item.IsCheatArtifact ? ("ОБНАРУЖЕНО: " + item.DetectedCheatFamily) : "Чисто"));
			sb.AppendLine("Уровень угрозы      : " + item.Severity);
			sb.AppendLine("Нарушение правил    : " + (string.IsNullOrEmpty(item.TargetRule) ? "Нет" : ("Статья " + item.TargetRule)));
			sb.AppendLine("Временная метка     : " + (item.Timestamp.HasValue ? item.Timestamp.Value.ToString("yyyy-MM-dd HH:mm:ss") : "Недоступна"));
			sb.AppendLine("--------------------------------------------------------------------------------");
			sb.AppendLine("Подробности и аудит :");
			sb.AppendLine(item.Details);
			sb.AppendLine("================================================================================");

			txtDetails.Text = sb.ToString();
		}

		private void CopyBanVerdictToClipboard()
		{
			try
			{
				if (lastResult != null && !string.IsNullOrEmpty(lastResult.DetailedBanReport))
				{
					Clipboard.SetText(lastResult.DetailedBanReport);
					MessageBox.Show("Вердикт успешно скопирован в буфер обмена для тикета Atlantis CPVP!",
						"Копирование вердикта", MessageBoxButtons.OK, MessageBoxIcon.Information);
				}
				else
				{
					MessageBox.Show("Сначала дождитесь завершения сканирования.", "Информация", MessageBoxButtons.OK, MessageBoxIcon.Warning);
				}
			}
			catch (Exception ex)
			{
				MessageBox.Show("Ошибка буфера обмена: " + ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
			}
		}

		private void ExportHtmlReport()
		{
			if (lastResult == null) return;

			try
			{
				SaveFileDialog sfd = new SaveFileDialog
				{
					Filter = "HTML Files (*.html)|*.html",
					FileName = string.Format("Archiver_Editor_Forensics_{0}_{1}.html", targetPlayer, DateTime.Now.ToString("yyyyMMdd_HHmmss"))
				};

				if (sfd.ShowDialog() == DialogResult.OK)
				{
					StringBuilder sb = new StringBuilder();
					sb.AppendLine("<!DOCTYPE html><html><head><meta charset='utf-8'><title>Archiver & Editor Forensics Dossier</title>");
					sb.AppendLine("<style>body{background:#121214;color:#e0e0e0;font-family:Segoe UI,sans-serif;padding:20px;}");
					sb.AppendLine("table{width:100%;border-collapse:collapse;margin-top:15px;}th,td{border:1px solid #333;padding:8px;font-size:13px;}");
					sb.AppendLine("th{background:#1e1e24;color:#4daafc;}.critical{background:#451818;color:#ff8888;}.warning{background:#3a2910;color:#ffbb44;}");
					sb.AppendLine(".banner{padding:15px;border-radius:6px;background:#1b1b22;border:1px solid #333;margin-bottom:20px;}h2{color:#f5b041;}</style></head><body>");
					sb.AppendLine(string.Format("<div class='banner'><h2>📦 Досье аудита архиваторов и редакторов кода</h2><p>Игрок: <b>{0}</b> | Время: {1}</p><p>Вердикт: <b>{2}</b></p></div>",
						targetPlayer, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), lastResult.OverallVerdict));

					sb.AppendLine("<table><tr><th>#</th><th>Приложение</th><th>Тип</th><th>Статус</th><th>Чит</th><th>Правило</th><th>Путь</th></tr>");
					foreach (ArchiverEditorEvidenceItem item in allItems)
					{
						string cls = item.IsCheatArtifact ? (!item.FileExistsOnDisk ? "critical" : "warning") : "";
						sb.AppendLine(string.Format("<tr class='{0}'><td>{1}</td><td>{2}</td><td>{3}</td><td>{4}</td><td>{5}</td><td>{6}</td><td>{7}</td></tr>",
							cls, item.Index, item.SourceApp, item.ArtifactType, item.FileExistsOnDisk ? "Существует" : "УДАЛЕН (5.04)",
							item.DetectedCheatFamily ?? "—", item.TargetRule ?? "", item.FilePathOrTarget));
					}
					sb.AppendLine("</table></body></html>");

					File.WriteAllText(sfd.FileName, sb.ToString(), Encoding.UTF8);
					MessageBox.Show("HTML-отчет успешно сохранен:\n" + sfd.FileName, "Экспорт отчета", MessageBoxButtons.OK, MessageBoxIcon.Information);
				}
			}
			catch (Exception ex)
			{
				MessageBox.Show("Ошибка при экспорте HTML: " + ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
			}
		}
	}
}
