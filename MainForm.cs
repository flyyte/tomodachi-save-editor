using System;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace TomodachiWindows
{
    public class BufferedPanel : Panel
    {
        public BufferedPanel()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            UpdateStyles();
        }
    }

    public class MainForm : Form
    {
        static readonly Color Bg = Color.FromArgb(24, 24, 27);
        static readonly Color PanelBg = Color.FromArgb(31, 31, 35);
        static readonly Color Card = Color.FromArgb(39, 39, 42);
        static readonly Color CardSel = Color.FromArgb(46, 46, 51);
        static readonly Color Vacant = Color.FromArgb(28, 28, 31);
        static readonly Color Border = Color.FromArgb(63, 63, 70);
        static readonly Color BorderHover = Color.FromArgb(140, 140, 150);
        static readonly Color BorderVacant = Color.FromArgb(45, 45, 50);
        static readonly Color TextMain = Color.FromArgb(228, 228, 231);
        static readonly Color TextDim = Color.FromArgb(130, 130, 140);
        static readonly Color TextFaint = Color.FromArgb(70, 70, 78);
        static readonly Color Accent = Color.FromArgb(74, 222, 128);
        static readonly Color Warn = Color.FromArgb(251, 191, 36);

        const int Gap = 8;
        const int GridMargin = 12;
        const int FloorLabelWidth = 0;
        const int MinCellW = 56;
        const int MinCellH = 30;
        const int InfoWidth = 330;

        SaveFile _save;
        int _selFloor, _selRoom, _selMii = -1;
        int _hoverFloor = -1, _hoverRoom = -1;
        float _pulse;                       // 0..1, fades the selection highlight in
        System.Windows.Forms.Timer _pulseTimer;

        Label _titleLabel, _pathLabel, _statusLabel, _warningLabel;
        Panel _top, _tabs, _viewHost, _aptView, _miiHost, _islandView, _backupsView;
        Label[] _tabLabels;
        int _tab;
        Label _islandNameLbl, _islandFacts, _backupFacts;
        TextBox _islandNameBox, _islandPronunBox;
        Panel _miiBar;
        ComboBox _miiPick;
        Button _prevMii, _nextMii;
        bool _fillingPick;
        TextBox _find;
        ListView _islandList, _backupList;
        Label _buildingsL, _buildingsR, _buildingsNote, _islandStats;
        Button _restoreBtn, _undoBtn, _deleteBtn, _backupNowBtn;
        Button _islandSave, _islandBackups;
        Button _openBtn, _reloadBtn, _backupBtn, _allBtn;
        BufferedPanel _grid;
        MiiPanel _info;
        Panel _empty;
        System.Windows.Forms.Timer _watch;
        const int RoomsPerFloor = SaveFile.RoomsPerFloor;

        public MainForm()
        {
            Text = "Tomodachi Life save editor";
            ClientSize = new Size(1180, 780);
            MinimumSize = new Size(1040, 700);
            BackColor = Bg;
            ForeColor = TextMain;
            Font = new Font("Segoe UI", 9f);
            DoubleBuffered = true;
            StartPosition = FormStartPosition.CenterScreen;
            BuildChrome();
            Resize += (s, e) => LayoutTop();
            _pulseTimer = new System.Windows.Forms.Timer { Interval = 16 };
            _pulseTimer.Tick += (s, e) =>
            {
                _pulse = Math.Min(1f, _pulse + 0.12f);
                _grid.Invalidate();
                if (_pulse >= 1f) _pulseTimer.Stop();
            };
            _watch = new System.Windows.Forms.Timer { Interval = 1500 };
            _watch.Tick += (s, e) => { if (_save != null) _warningLabel.Visible = _save.ChangedOnDisk(); };
            _watch.Start();
            Shown += (s, e) =>
            {
                ApplySavedBounds();
                AutoLoad();
            };
            FormClosing += (s, e) => SaveBounds();
        }

        void BuildChrome()
        {
            _top = new Panel { Dock = DockStyle.Top, Height = 56, BackColor = PanelBg };
            _titleLabel = new Label
            {
                Text = "Apartments", ForeColor = TextMain, AutoSize = true,
                Font = new Font("Segoe UI Semibold", 13f), Location = new Point(16, 16)
            };
            _pathLabel = new Label
            {
                Text = "", ForeColor = TextDim, AutoSize = false, Height = 18,
                TextAlign = ContentAlignment.MiddleLeft, Location = new Point(140, 19),
                Width = 400, AutoEllipsis = true
            };
            _openBtn = FlatButton("Open save", 0, 14, 100);
            _openBtn.Click += (s, e) => PickFile();
            _reloadBtn = FlatButton("Reload", 0, 14, 76);
            _reloadBtn.Click += (s, e) => { if (_save != null) LoadPath(_save.Path); };
            _backupBtn = FlatButton("Backups", 0, 14, 88);
            _backupBtn.Click += (s, e) => ShowBackups();
            _allBtn = FlatButton("All residents", 0, 14, 108);
            _allBtn.Click += (s, e) => ShowAllMenu();
            var tips = new ToolTip { AutoPopDelay = 8000, InitialDelay = 400 };
            tips.SetToolTip(_openBtn, "Open a savedataArc.txt from another folder");
            tips.SetToolTip(_reloadBtn, "Read the save from disk again");
            tips.SetToolTip(_backupBtn, "Copies this app made before every change - restore any of them");
            tips.SetToolTip(_allBtn, "Clear every problem, or give everyone a random one");
            _top.Controls.AddRange(new Control[] { _titleLabel, _pathLabel, _openBtn, _reloadBtn, _backupBtn, _allBtn });

            _warningLabel = new Label
            {
                Dock = DockStyle.Top, Height = 30, Visible = false,
                BackColor = Color.FromArgb(69, 26, 3), ForeColor = Color.FromArgb(253, 186, 116),
                TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(16, 0, 0, 0),
                Text = "The save changed on disk. Close the game, then press Reload."
            };
            _statusLabel = new Label
            {
                Dock = DockStyle.Bottom, Height = 26, BackColor = PanelBg, ForeColor = TextDim,
                TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(16, 0, 0, 0),
                Text = "Read-only preview"
            };

            _grid = new BufferedPanel { Dock = DockStyle.Fill, BackColor = Bg };
            BuildEmptyState();
            _grid.Paint += GridPaint;
            _grid.MouseMove += GridMouseMove;
            _grid.MouseLeave += (s, e) => { _hoverFloor = -1; _hoverRoom = -1; _grid.Invalidate(); };
            _grid.MouseClick += GridClick;
            _grid.TabStop = true;
            KeyPreview = true;
            KeyDown += GridKeyDown;

            _info = new MiiPanel { Dock = DockStyle.Right, Width = InfoWidth, BackColor = PanelBg };
            _info.Saved += AfterWrite;
            _info.RelationshipsRequested += ShowRelationships;
            _info.FoodsRequested += ShowFoods;
            _info.PhrasesRequested += ShowPhrases;

            BuildTabs();
            BuildIslandView();
            BuildBackupsView();

            _aptView = new Panel { Dock = DockStyle.Fill, BackColor = Bg };
            _aptView.Controls.Add(_grid);
            _aptView.Controls.Add(_info);

            _miiHost = new Panel { Dock = DockStyle.Fill, BackColor = Bg };
            BuildMiiBar();
            _miiHost.Resize += (s2, e2) => LayoutMiiHost();

            _viewHost = new Panel { Dock = DockStyle.Fill, BackColor = Bg };
            _viewHost.Controls.Add(_miiHost);
            _viewHost.Controls.Add(_islandView);
            _viewHost.Controls.Add(_backupsView);
            _viewHost.Controls.Add(_aptView);

            Controls.Add(_viewHost);
            Controls.Add(_tabs);
            Controls.Add(_statusLabel);
            Controls.Add(_warningLabel);
            Controls.Add(_top);
            SetTab(2);   // the apartment grid is home
        }

        void BuildTabs()
        {
            _tabs = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = PanelBg };
            _tabLabels = new Label[4];
            string[] names = { "Mii", "Island", "Apartments", "Backups" };
            int x = 8;
            for (int i = 0; i < names.Length; i++)
            {
                int idx = i;
                var l = new Label
                {
                    Text = names[i], AutoSize = false, TextAlign = ContentAlignment.MiddleCenter,
                    Font = new Font("Segoe UI", 9f), ForeColor = TextDim, Location = new Point(x, 0),
                    Size = new Size(112, 38), Cursor = Cursors.Hand
                };
                l.Click += (s2, e2) => SetTab(idx);
                var underline = new Panel { Height = 2, BackColor = Accent, Visible = false, Location = new Point(x + 14, 36), Size = new Size(84, 2), Tag = "u" };
                l.Controls.Add(new Panel { Height = 0 });
                _tabLabels[i] = l;
                _tabs.Controls.Add(l);
                _tabs.Controls.Add(underline);
                l.Tag = underline;
                x += 112;
            }
            _find = new TextBox
            {
                Width = 190, BackColor = Card, ForeColor = TextMain, BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9f), PlaceholderText = "Find a resident",
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _find.Location = new Point(_tabs.ClientSize.Width - 198, 9);
            _find.KeyDown += (s2, e2) => { if (e2.KeyCode == Keys.Enter) { e2.SuppressKeyPress = true; FindResident(); } };
            _tabs.Controls.Add(_find);
            _tabs.Resize += (s2, e2) => _find.Location = new Point(_tabs.ClientSize.Width - 198, 9);

            UpdateTabStrip();
        }

        void FindResident()
        {
            if (_save == null) return;
            string q = (_find.Text ?? "").Trim();
            if (q.Length == 0) return;
            var hit = _save.Miis.FirstOrDefault(m => m.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
            if (hit == null)
            {
                _statusLabel.Text = "No resident matches \"" + q + "\".";
                System.Media.SystemSounds.Beep.Play();
                return;
            }
            SelectResident(hit);
            _statusLabel.Text = hit.Name + " - apartment " + (hit.Floor * 100 + hit.Room);
        }

        void UpdateTabStrip()
        {
            for (int i = 0; i < _tabLabels.Length; i++)
            {
                _tabLabels[i].ForeColor = i == _tab ? TextMain : TextDim;
                if (_tabLabels[i].Tag is Panel u) u.Visible = i == _tab;
            }
        }

        void SetTab(int index)
        {
            _tab = index;
            UpdateTabStrip();
            if (_aptView == null) return;
            _aptView.Visible = index == 2;
            _miiHost.Visible = index == 0;
            _islandView.Visible = index == 1;
            _backupsView.Visible = index == 3;

            if (index == 2)
            {
                _aptView.Controls.Add(_info);
                _info.Dock = DockStyle.Right;
                _info.Width = InfoWidth;
            }
            else if (index == 0)
            {
                _miiHost.Controls.Add(_info);
                _info.Dock = DockStyle.None;
                LayoutMiiHost();
            }
            _info.Relayout();
            if (index == 1 || index == 3) UpdateIslandTab();
            if (index == 3) ReloadBackupList();
        }

        void BuildMiiBar()
        {
            _miiBar = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = PanelBg };
            _miiPick = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
                BackColor = Card, ForeColor = TextMain, Font = new Font("Segoe UI", 9f),
                Location = new Point(16, 9), Width = 240, DropDownWidth = 300
            };
            _miiPick.SelectedIndexChanged += (s, e) => PickMii();
            _prevMii = FlatButton("\u2039", 264, 8, 34);
            _prevMii.Click += (s, e) => StepMii(-1);
            _nextMii = FlatButton("\u203a", 302, 8, 34);
            _nextMii.Click += (s, e) => StepMii(1);
            _miiBar.Controls.AddRange(new Control[] { _miiPick, _prevMii, _nextMii });
            _miiHost.Controls.Add(_miiBar);
        }

        void FillMiiPicker()
        {
            if (_miiPick == null) return;
            _fillingPick = true;
            _miiPick.Items.Clear();
            if (_save != null) foreach (var m in _save.Miis) _miiPick.Items.Add(m.Name + "  -  " + (m.Floor * 100 + m.Room));
            if (_selMii >= 0 && _selMii < _miiPick.Items.Count) _miiPick.SelectedIndex = _selMii;
            else if (_miiPick.Items.Count > 0) _miiPick.SelectedIndex = 0;
            _fillingPick = false;
        }

        void PickMii()
        {
            if (_fillingPick || _save == null) return;
            int i = _miiPick.SelectedIndex;
            if (i < 0 || i >= _save.Miis.Count) return;
            SelectResident(_save.Miis[i]);
        }

        void StepMii(int delta)
        {
            if (_save == null || _save.Miis.Count == 0) return;
            int i = _selMii < 0 ? 0 : (_selMii + delta + _save.Miis.Count) % _save.Miis.Count;
            SelectResident(_save.Miis[i]);
        }

        void SelectResident(MiiInfo mii)
        {
            _selFloor = mii.Floor; _selRoom = mii.Room; _selMii = _save.Miis.IndexOf(mii);
            _pulse = 0f; _pulseTimer.Start();
            _grid.Invalidate();
            ShowSelected();
            if (_miiPick != null && !_fillingPick && _miiPick.SelectedIndex != _selMii)
            {
                _fillingPick = true;
                _miiPick.SelectedIndex = _selMii;
                _fillingPick = false;
            }
        }

        void LayoutMiiHost()
        {
            if (_miiHost == null || _info.Parent != _miiHost) return;
            int w = Math.Min(720, Math.Max(340, _miiHost.ClientSize.Width - 48));
            int h = Math.Max(200, _miiHost.ClientSize.Height - 24 - _miiBar.Height);
            _info.SetBounds((_miiHost.ClientSize.Width - w) / 2, 12 + _miiBar.Height, w, h);
        }

        void BuildIslandView()
        {
            _islandView = new Panel { Dock = DockStyle.Fill, BackColor = Bg, Visible = false };
            var card = new Panel { BackColor = PanelBg, Location = new Point(28, 24), Size = new Size(520, 330) };
            card.Paint += (s, e) => ControlPaint.DrawBorder(e.Graphics, card.ClientRectangle, Border, ButtonBorderStyle.Solid);

            var title = new Label { Text = "Island", ForeColor = TextMain, Font = new Font("Segoe UI Semibold", 12f), AutoSize = true, Location = new Point(18, 16) };
            _islandNameLbl = new Label { Text = "Name", ForeColor = TextDim, Font = new Font("Segoe UI", 8f), AutoSize = true, Location = new Point(18, 54) };
            _islandNameBox = new TextBox
            {
                Location = new Point(18, 74), Width = 300, MaxLength = SaveFile.IslandNameChars,
                BackColor = Card, ForeColor = TextMain, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 10f)
            };
            _islandSave = FlatButton("Save name", 326, 73, 100);
            _islandSave.Click += (s, e) => SaveIslandName();
            var pronunLbl = new Label { Text = "Pronounced", ForeColor = TextDim, Font = new Font("Segoe UI", 8f), AutoSize = true, Location = new Point(18, 100) };
            _islandPronunBox = new TextBox
            {
                Location = new Point(18, 118), Width = 300, MaxLength = SaveFile.IslandPronunChars,
                BackColor = Card, ForeColor = TextMain, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 10f)
            };
            card.Controls.Add(pronunLbl);
            card.Controls.Add(_islandPronunBox);
            _islandFacts = new Label { ForeColor = TextDim, Font = new Font("Segoe UI", 9f), AutoSize = false, Location = new Point(18, 150), Size = new Size(480, 20) };
            var clearAll = FlatButton("Clear all problems", 18, 176, 150);
            clearAll.Click += (s2, e2) => ClearAll();
            var randomAll = FlatButton("Random problems for everyone", 176, 176, 190);
            randomAll.Click += (s2, e2) => RandomAll();
            _islandStats = new Label { ForeColor = TextDim, Font = new Font("Segoe UI", 9f), AutoSize = false, Location = new Point(18, 214), Size = new Size(480, 106) };
            card.Controls.AddRange(new Control[] { title, _islandNameLbl, _islandNameBox, _islandSave, _islandFacts, clearAll, randomAll, _islandStats });

            _islandList = new ListView
            {
                View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable,
                BackColor = PanelBg, ForeColor = TextMain, BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 9f), Location = new Point(28, 372),
                Size = new Size(900, 330), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom,
                MultiSelect = false
            };
            _islandList.Columns.Add("Resident", 200);
            _islandList.Columns.Add("Apartment", 100);
            _islandList.Columns.Add("Level", 70);
            _islandList.Columns.Add("Doing", 460);
            _islandList.SelectedIndexChanged += (s2, e2) =>
            {
                if (_save == null || _islandList.SelectedIndices.Count == 0) return;
                int i = _islandList.SelectedIndices[0];
                if (i >= 0 && i < _save.Miis.Count) SelectResident(_save.Miis[i]);
            };

            var bcard = new Panel { BackColor = PanelBg, Location = new Point(568, 24), Size = new Size(360, 330), Anchor = AnchorStyles.Top | AnchorStyles.Left };
            bcard.Paint += (s2, e2) => ControlPaint.DrawBorder(e2.Graphics, bcard.ClientRectangle, Border, ButtonBorderStyle.Solid);
            var btitle = new Label { Text = "Buildings", ForeColor = TextMain, Font = new Font("Segoe UI Semibold", 12f), AutoSize = true, Location = new Point(18, 16) };
            _buildingsL = new Label { ForeColor = TextDim, Font = new Font("Segoe UI", 8.5f), AutoSize = false, Location = new Point(18, 48), Size = new Size(170, 180) };
            _buildingsR = new Label { ForeColor = TextDim, Font = new Font("Segoe UI", 8.5f), AutoSize = false, Location = new Point(190, 48), Size = new Size(160, 180) };
            _buildingsNote = new Label { ForeColor = TextDim, Font = new Font("Segoe UI", 7.5f), AutoSize = false, Location = new Point(18, 218), Size = new Size(330, 16) };
            bcard.Controls.AddRange(new Control[] { btitle, _buildingsL, _buildingsR, _buildingsNote });

            _islandView.Controls.Add(card);
            _islandView.Controls.Add(bcard);
            _islandView.Controls.Add(_islandList);
        }

        void BuildBackupsView()
        {
            _backupsView = new Panel { Dock = DockStyle.Fill, BackColor = Bg, Visible = false };
            var card = new Panel { BackColor = PanelBg, Location = new Point(28, 24), Size = new Size(520, 170) };
            card.Paint += (s, e) => ControlPaint.DrawBorder(e.Graphics, card.ClientRectangle, Border, ButtonBorderStyle.Solid);
            var title = new Label { Text = "Backups", ForeColor = TextMain, Font = new Font("Segoe UI Semibold", 12f), AutoSize = true, Location = new Point(18, 16) };
            _backupFacts = new Label { ForeColor = TextDim, Font = new Font("Segoe UI", 9f), AutoSize = false, Location = new Point(18, 50), Size = new Size(480, 40) };
            _islandBackups = FlatButton("Open folder", 18, 100, 120);
            _islandBackups.Click += (s, e) => OpenBackupFolder();
            _backupNowBtn = FlatButton("Back up now", 146, 100, 120);
            _backupNowBtn.Click += (s, e) => MakeBackupNow();
            card.Controls.AddRange(new Control[] { title, _backupFacts, _islandBackups, _backupNowBtn });

            _backupList = new ListView
            {
                View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable,
                BackColor = PanelBg, ForeColor = TextMain, BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 9f), Location = new Point(28, 212),
                Size = new Size(880, 460), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom,
                MultiSelect = false
            };
            _backupList.Columns.Add("When", 190);
            _backupList.Columns.Add("Size", 90);
            _backupList.Columns.Add("Why", 220);
            _backupList.Columns.Add("File", 360);
            _backupList.SelectedIndexChanged += (s2, e2) => UpdateBackupButtons();

            _restoreBtn = FlatButton("Restore", 0, 0, 100);
            _restoreBtn.Click += (s2, e2) => RestoreBackup();
            _undoBtn = FlatButton("Undo last change", 0, 0, 140);
            _undoBtn.Click += (s2, e2) => UndoLastChange();
            _deleteBtn = FlatButton("Delete", 0, 0, 90);
            _deleteBtn.Click += (s2, e2) => DeleteBackup();
            var bar = new Panel { Dock = DockStyle.Bottom, Height = 46, BackColor = PanelBg };
            bar.Controls.AddRange(new Control[] { _restoreBtn, _undoBtn, _deleteBtn });
            bar.Resize += (s2, e2) =>
            {
                _restoreBtn.Location = new Point(16, 9);
                _undoBtn.Location = new Point(124, 9);
                _deleteBtn.Location = new Point(272, 9);
            };

            _backupsView.Controls.Add(card);
            _backupsView.Controls.Add(_backupList);
            _backupsView.Controls.Add(bar);
        }

        void ReloadBackupList()
        {
            if (_backupList == null) return;
            _backupList.BeginUpdate();
            _backupList.Items.Clear();
            if (_save != null)
            {
                foreach (var b in BackupManager.List(_save.Path))
                {
                    var row = new ListViewItem(b.WhenText) { Tag = b };
                    row.SubItems.Add(b.SizeText);
                    row.SubItems.Add(b.ReasonText);
                    row.SubItems.Add(System.IO.Path.GetFileName(b.Path));
                    _backupList.Items.Add(row);
                }
            }
            _backupList.EndUpdate();
            UpdateBackupButtons();
        }

        void UpdateBackupButtons()
        {
            if (_restoreBtn == null) return;
            bool has = _backupList.SelectedItems.Count > 0;
            _restoreBtn.Enabled = has && _save != null;
            _deleteBtn.Enabled = has;
            _undoBtn.Enabled = _save != null && _backupList.Items.Count > 0;
            _backupNowBtn.Enabled = _save != null;
        }

        void OpenBackupFolder()
        {
            if (_save == null) { MessageBox.Show(this, "Load a save first.", "Backups"); return; }
            try { Process.Start(new ProcessStartInfo(BackupManager.FolderFor(_save.Path)) { UseShellExecute = true }); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Backups"); }
        }

        void MakeBackupNow()
        {
            if (_save == null) { MessageBox.Show(this, "Load a save first.", "Backups"); return; }
            try
            {
                string made = BackupManager.Create(_save.Path, "manual");
                _statusLabel.Text = made == null ? "Nothing to back up." : "Backup made: " + System.IO.Path.GetFileName(made);
                ReloadBackupList();
                UpdateIslandTab();
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Backups", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        void RestoreBackup()
        {
            if (_save == null || _backupList.SelectedItems.Count == 0) return;
            var info = (BackupInfo)_backupList.SelectedItems[0].Tag;
            if (MessageBox.Show(this,
                "Put this backup back over the save?\n\n" + info.WhenText + "  (" + info.SizeText + ")\n\n" +
                "The current save is copied aside first, so this can be undone.",
                "Restore backup", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try
            {
                BackupManager.Restore(info.Path, _save.Path);
                LoadPath(_save.Path);
                _statusLabel.Text = "Backup restored: " + info.WhenText;
                System.Media.SystemSounds.Asterisk.Play();
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Backups", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        void UndoLastChange()
        {
            if (_save == null) return;
            var items = BackupManager.List(_save.Path);
            if (items.Count == 0) { MessageBox.Show(this, "There is nothing to undo yet.", "Undo"); return; }
            var newest = items[0];
            if (MessageBox.Show(this,
                "Put the save back to how it was at " + newest.WhenText + "?\n\n" +
                "That is the newest backup, so it undoes the last change. The current save is copied aside first.",
                "Undo last change", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try
            {
                BackupManager.Restore(newest.Path, _save.Path);
                LoadPath(_save.Path);
                _statusLabel.Text = "Undone. The save is back to " + newest.WhenText + ".";
                System.Media.SystemSounds.Asterisk.Play();
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Undo", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        void DeleteBackup()
        {
            if (_backupList.SelectedItems.Count == 0) return;
            var info = (BackupInfo)_backupList.SelectedItems[0].Tag;
            if (MessageBox.Show(this, "Delete this backup?\n\n" + info.WhenText + "  (" + info.SizeText + ")",
                    "Delete backup", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try
            {
                BackupManager.Delete(info.Path);
                ReloadBackupList();
                UpdateIslandTab();
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Backups", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        void SaveIslandName()
        {
            if (_save == null) { MessageBox.Show(this, "Load a save first.", "Island"); return; }
            try
            {
                string backup = SaveEditor.SetIslandInfo(_save, _islandNameBox.Text, _islandPronunBox.Text);
                _save.Refresh();
                _statusLabel.Text = "Island name saved. Backup: " + System.IO.Path.GetFileName(backup);
                System.Media.SystemSounds.Asterisk.Play();
                UpdateIslandTab();
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Could not save", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        void UpdateIslandTab()
        {
            if (_islandFacts == null) return;
            if (_save == null)
            {
                _islandFacts.Text = "No save loaded.";
                _backupFacts.Text = "";
                if (_islandList != null) _islandList.Items.Clear();
                return;
            }
            _islandNameBox.Text = _save.IslandName;
            _islandPronunBox.Text = _save.IslandPronun;
            _islandList.BeginUpdate();
            _islandList.Items.Clear();
            foreach (var m in _save.Miis)
            {
                var row = new ListViewItem(m.Name);
                row.SubItems.Add((m.Floor * 100 + m.Room).ToString());
                row.SubItems.Add(m.Level.ToString());
                row.SubItems.Add(m.IsStateEntry ? m.StateText : (m.HasProblem ? m.ProblemName : ""));
                _islandList.Items.Add(row);
            }
            _islandList.EndUpdate();

            if (_buildingsL != null)
            {
                var left = new System.Text.StringBuilder();
                var right = new System.Text.StringBuilder();
                int built = 0;
                for (int i = 0; i < SaveFile.BuildingNames.Length; i++)
                {
                    byte st = i < _save.IslandBuildings.Length ? _save.IslandBuildings[i] : (byte)0;
                    bool on = st != 0;
                    if (on) built++;
                    var line = SaveFile.BuildingNames[i] + "  " + (on ? "built" : "not built");
                    if (i < 12) left.AppendLine(line); else right.AppendLine(line);
                }
                _buildingsL.Text = left.ToString();
                _buildingsR.Text = right.ToString();
                _buildingsNote.Text = built + " of 24 built" + (_save.IslandRenovation > 0 ? "  -  renovation " + _save.IslandRenovation : "");
                _islandStats.Text =
                    "StreetPass encounters " + _save.StreetPassEncounters + "\r\n" +
                    "Travelers received " + _save.TravelersReceived + ", sent " + _save.TravelersSent + "\r\n" +
                    "Weddings " + _save.Weddings + ", children born " + _save.ChildrenBorn + "\r\n" +
                    "Problems solved " + _save.ProblemsSolved + "\r\n" +
                    "Babies " + (_save.BabiesAllowed ? "allowed" : "not allowed") +
                    "  -  SpotPass " + (_save.SpotPassActive ? "on" : "off") +
                    "  -  StreetPass " + (_save.StreetPassActive ? "on" : "off");
            }
            var floors = new HashSet<int>();
            foreach (var m in _save.Miis) floors.Add(m.Floor);
            _islandFacts.Text = _save.Miis.Count + " residents on " + floors.Count + " floors\r\n" + _save.Path;
            try
            {
                int n = BackupManager.List(_save.Path).Count;
                _backupFacts.Text = n + (n == 1 ? " backup" : " backups") + " for this save.";
            }
            catch { _backupFacts.Text = ""; }
        }

        void ApplySavedBounds()
        {
            var raw = AppSettings.WindowBounds;
            if (string.IsNullOrEmpty(raw)) return;
            var parts = raw.Split(',');
            if (parts.Length != 4) return;
            int x, y, w, h;
            if (!int.TryParse(parts[0], out x) || !int.TryParse(parts[1], out y) ||
                !int.TryParse(parts[2], out w) || !int.TryParse(parts[3], out h)) return;
            var screen = Screen.FromPoint(new Point(x, y)).WorkingArea;
            if (w < MinimumSize.Width || h < MinimumSize.Height) return;
            if (x < screen.Left - 50 || y < screen.Top - 50) return;
            Bounds = new Rectangle(x, y, w, h);
        }

        void SaveBounds()
        {
            Rectangle b = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            AppSettings.SaveAll(AppSettings.LastSavePath, b.X + "," + b.Y + "," + b.Width + "," + b.Height);
        }

        void BuildEmptyState()
        {
            _empty = new Panel { Dock = DockStyle.Fill, BackColor = Bg, Visible = false };
            var title = new Label
            {
                Text = "Tomodachi Life save editor", ForeColor = TextMain, AutoSize = false,
                Font = new Font("Segoe UI Semibold", 16f), Height = 34, TextAlign = ContentAlignment.MiddleCenter
            };
            var body = new Label
            {
                Text = "Your save is normally at %APPDATA%\\Azahar, in a folder called savedataArc.txt.\n" +
                       "Pick that file, or let the app look again.",
                ForeColor = TextDim, AutoSize = false, Height = 52, TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 9.5f)
            };
            var find = FlatButton("Look again", 0, 0, 120);
            find.Click += (s, e) => AutoLoad();
            var browse = FlatButton("Open a save file", 0, 0, 140);
            browse.Click += (s, e) => PickFile();

            _empty.Controls.AddRange(new Control[] { title, body, find, browse });
            _empty.Resize += (s, e) =>
            {
                int w = Math.Min(520, _empty.ClientSize.Width - 40);
                int x = (_empty.ClientSize.Width - w) / 2;
                int y = Math.Max(40, _empty.ClientSize.Height / 2 - 90);
                title.SetBounds(x, y, w, 34);
                body.SetBounds(x, y + 40, w, 52);
                find.SetBounds(x + w / 2 - 136, y + 108, 120, 30);
                browse.SetBounds(x + w / 2 + 16, y + 108, 140, 30);
            };
            _grid.Controls.Add(_empty);
        }

        void LayoutTop()
        {
            if (_top == null) return;
            const int pad = 16;
            int right = _top.ClientSize.Width - pad;
            _reloadBtn.Location = new Point(right - _reloadBtn.Width, 14);
            _openBtn.Location = new Point(_reloadBtn.Left - 8 - _openBtn.Width, 14);
            _backupBtn.Location = new Point(_openBtn.Left - 8 - _backupBtn.Width, 14);
            _allBtn.Location = new Point(_backupBtn.Left - 8 - _allBtn.Width, 14);
            int x = _titleLabel.Right + 18;
            _pathLabel.Location = new Point(x, 19);
            _pathLabel.Width = Math.Max(40, _allBtn.Left - 12 - x);
        }

        Button FlatButton(string text, int x, int y, int w)
        {
            var b = new Button
            {
                Text = text, Location = new Point(x, y), Size = new Size(w, 28),
                FlatStyle = FlatStyle.Flat, BackColor = Card, ForeColor = TextMain, Font = new Font("Segoe UI", 9f),
                UseVisualStyleBackColor = false
            };
            b.FlatAppearance.BorderColor = Border;
            b.FlatAppearance.MouseOverBackColor = Border;
            return b;
        }

        void ShowAllMenu()
        {
            var menu = new ContextMenuStrip { ShowImageMargin = false, Font = new Font("Segoe UI", 9f) };
            var clear = new ToolStripMenuItem("Clear all problems...");
            clear.Click += (s, e) => ClearAll();
            var random = new ToolStripMenuItem("Random problems for everyone...");
            random.Click += (s, e) => RandomAll();
            var island = new ToolStripMenuItem("Island name...");
            island.Click += (s, e) => EditIslandName();
            menu.Items.Add(clear);
            menu.Items.Add(random);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(island);
            menu.Show(_allBtn, new Point(0, _allBtn.Height));
        }

        void EditIslandName()
        {
            if (_save == null) { MessageBox.Show(this, "Load a save first.", "Island name"); return; }
            using (var dlg = new IslandNameForm(_save))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _save.Refresh();
                    _statusLabel.Text = "Island name saved. Backup: " + System.IO.Path.GetFileName(dlg.BackupPath);
                    System.Media.SystemSounds.Asterisk.Play();
                }
            }
        }

        void ClearAll()
        {
            if (_save == null) { MessageBox.Show(this, "Load a save first.", "All residents"); return; }
            int count = 0;
            foreach (var m in _save.Miis) if (m.HasProblem) count++;
            if (count == 0) { MessageBox.Show(this, "Nobody has a problem right now.", "All residents"); return; }
            if (MessageBox.Show(this, "Clear the problem on all " + count + " residents?\n\nA backup is taken first.",
                    "Clear all problems", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try
            {
                string backup = SaveEditor.ClearAllProblems(_save);
                _save.Refresh();
                _statusLabel.Text = "All problems cleared. Backup: " + System.IO.Path.GetFileName(backup);
                System.Media.SystemSounds.Asterisk.Play();
                _warningLabel.Visible = false;
                _grid.Invalidate();
                ShowSelected();
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Could not save", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        void RandomAll()
        {
            if (_save == null) { MessageBox.Show(this, "Load a save first.", "All residents"); return; }
            if (MessageBox.Show(this,
                "Give every resident a random problem?\n\n" +
                "Only problems that need no extra data are used: no food, clothes or hats, and nothing to do with love or friends. " +
                "A backup is taken first.",
                "Random problems", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try
            {
                string backup = SaveEditor.RandomProblems(_save, Environment.TickCount);
                _save.Refresh();
                _statusLabel.Text = "Random problems set. Backup: " + System.IO.Path.GetFileName(backup);
                System.Media.SystemSounds.Asterisk.Play();
                _warningLabel.Visible = false;
                _grid.Invalidate();
                ShowSelected();
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Could not save", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        void ShowBackups()
        {
            if (_save == null)
            {
                MessageBox.Show(this, "Load a save first.", "Backups", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (var dlg = new BackupForm(_save.Path))
            {
                dlg.Restored += () => LoadPath(_save.Path);
                dlg.ShowDialog(this);
            }
        }

        void AutoLoad()
        {
            LayoutTop();
            string last = AppSettings.LastSavePath;
            var found = (last != null && System.IO.File.Exists(last)) ? last : SaveLocator.Find();
            if (found != null) LoadPath(found);
            else
            {
                _statusLabel.Text = "No save loaded yet.";
                _empty.Visible = true;
                _empty.BringToFront();
            }
        }

        void PickFile()
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = "Pick savedataArc.txt";
                dlg.Filter = "Tomodachi Life save (savedataArc.txt)|savedataArc.txt|All files|*.*";
                if (dlg.ShowDialog(this) == DialogResult.OK) LoadPath(dlg.FileName);
            }
        }

        void LoadPath(string path)
        {
            try
            {
                _save = SaveFile.Load(path);
                AppSettings.LastSavePath = path;
                _selMii = _save.Miis.Count > 0 ? 0 : -1;
                if (_selMii >= 0) { _selFloor = _save.Miis[0].Floor; _selRoom = _save.Miis[0].Room; }
                _pathLabel.Text = path;
                _empty.Visible = false;
                _warningLabel.Visible = false;
                _statusLabel.Text = _save.KnownLayout
                    ? _save.Miis.Count + " residents loaded. Every change is backed up first."
                    : "Read-only: this save is " + _save.Data.Length + " bytes, not the verified " + SaveFile.KnownSize + ".";
                _grid.Invalidate();
                ShowSelected();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not read that save:\n" + ex.Message, "Tomodachi Life save editor",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        int FloorsShown => SaveFile.Floors;

        // Cell geometry shared by painting and hit testing.
        void GridMetrics(out int w, out int h, out int x0, out int y0)
        {
            int cols = RoomsPerFloor;
            int rows = FloorsShown;
            int availW = Math.Max(0, _grid.ClientSize.Width - FloorLabelWidth - GridMargin * 2);
            int availH = Math.Max(0, _grid.ClientSize.Height - GridMargin * 2);

            w = (availW - Gap * (cols - 1)) / cols;
            h = (availH - Gap * (rows - 1)) / rows;
            if (w > 150) w = 150;
            if (h > 78) h = 78;
            if (w < MinCellW) w = MinCellW;
            if (h < MinCellH) h = MinCellH;

            int totalW = cols * w + Gap * (cols - 1);
            int totalH = rows * h + Gap * (rows - 1);
            x0 = GridMargin + FloorLabelWidth + Math.Max(0, (availW - totalW) / 2);
            y0 = GridMargin + Math.Max(0, (availH - totalH) / 2);
        }

        Rectangle CellRect(int floor, int room, int w, int h, int x0, int y0)
        {
            int row = FloorsShown - floor;   // floor 1 sits at the bottom
            return new Rectangle(x0 + (room - 1) * (w + Gap), y0 + row * (h + Gap), w, h);
        }

        void GridPaint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Bg);
            if (_save == null)
            {
                TextRenderer.DrawText(g, "No save loaded", new Font("Segoe UI", 11f), new Point(24, 24), TextDim);
                return;
            }

            int w, h, x0, y0;
            GridMetrics(out w, out h, out x0, out y0);

            // legend sits in the bottom margin when the grid leaves room for it
            int usedBottom = y0 + FloorsShown * h + (FloorsShown - 1) * Gap;
            if (_grid.ClientSize.Height - usedBottom >= 22) DrawLegend(g, usedBottom + 8);

            int cols = RoomsPerFloor;
            float nameSize = h >= 56 ? 9.5f : (h >= 42 ? 8.5f : 7.75f);
            var nameFont = new Font("Segoe UI Semibold", nameSize);
            var small = new Font("Segoe UI", 7.5f);

            for (int f = 1; f <= FloorsShown; f++)
            {
                for (int r = 1; r <= cols; r++)
                {
                    var rect = CellRect(f, r, w, h, x0, y0);
                    var mii = _save.MiiAt(f, r);
                    bool sel = _selMii >= 0 && _selFloor == f && _selRoom == r;
                    bool hov = _hoverFloor == f && _hoverRoom == r;

                    Color cellFill = mii == null ? Vacant : Card;
                    if (sel && mii != null)
                    {
                        int t = (int)(90 * _pulse);
                        cellFill = Color.FromArgb(Card.R + (CardSel.R - Card.R) * t / 90,
                                                  Card.G + (CardSel.G - Card.G) * t / 90,
                                                  Card.B + (CardSel.B - Card.B) * t / 90);
                    }
                    using (var b = new SolidBrush(cellFill))
                        FillRounded(g, rect, 4, b);
                    using (var p = new Pen(sel ? Accent : (hov ? BorderHover : (mii == null ? BorderVacant : Border)), sel ? 1.6f : 1f))
                        DrawRounded(g, rect, 4, p);

                    bool showNumber = h >= 36 && w >= 52;
                    if (showNumber)
                    {
                        TextRenderer.DrawText(g, (f * 100 + r).ToString(), small,
                            new Rectangle(rect.X + 5, rect.Y + 4, rect.Width - 10, 15),
                            mii == null ? TextFaint : TextDim,
                            TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                    }

                    if (mii != null)
                    {
                        int nameTop = showNumber
                            ? rect.Y + 17 + Math.Max(0, (h - 17 - 18) / 2)
                            : rect.Y + Math.Max(0, (h - 18) / 2);
                        TextRenderer.DrawText(g, mii.Name, nameFont,
                            new Rectangle(rect.X + 4, nameTop, rect.Width - 8, 18), TextMain,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

                        if (mii.HasProblem && w >= 40)
                        {
                            using (var dot = new SolidBrush(ProblemCategory.For(mii.ProblemName)))
                                g.FillEllipse(dot, rect.Right - 11, rect.Y + 7, 6, 6);
                        }
                    }
                }
            }
        }

        static void FillRounded(Graphics g, Rectangle r, int radius, Brush b)
        {
            using (var path = Rounded(r, radius)) g.FillPath(b, path);
        }

        static void DrawRounded(Graphics g, Rectangle r, int radius, Pen p)
        {
            using (var path = Rounded(r, radius)) g.DrawPath(p, path);
        }

        static GraphicsPath Rounded(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            int d = Math.Max(2, radius * 2);
            if (r.Width <= d || r.Height <= d) { path.AddRectangle(r); return path; }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        void DrawLegend(Graphics g, int y)
        {
            var font = new Font("Segoe UI", 8f);
            var pairs = new (Color colour, string label)[]
            {
                (ProblemCategory.Normal, "normal"),
                (ProblemCategory.Game, "game"),
                (ProblemCategory.Friend, "friend"),
                (ProblemCategory.Love, "love"),
                (ProblemCategory.Sad, "sad")
            };
            int x = GridMargin + 4;
            foreach (var (colour, label) in pairs)
            {
                using (var b = new SolidBrush(colour)) g.FillEllipse(b, x, y + 4, 6, 6);
                TextRenderer.DrawText(g, label, font, new Point(x + 11, y), TextDim,
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                x += 11 + TextRenderer.MeasureText(g, label, font).Width + 14;
            }
        }

        void HitTest(Point p, out int floor, out int room)
        {
            floor = -1; room = -1;
            if (_save == null) return;
            int w, h, x0, y0;
            GridMetrics(out w, out h, out x0, out y0);
            for (int f = 1; f <= FloorsShown; f++)
                for (int r = 1; r <= RoomsPerFloor; r++)
                    if (CellRect(f, r, w, h, x0, y0).Contains(p)) { floor = f; room = r; return; }
        }

        void GridMouseMove(object sender, MouseEventArgs e)
        {
            int f, r; HitTest(e.Location, out f, out r);
            if (f != _hoverFloor || r != _hoverRoom) { _hoverFloor = f; _hoverRoom = r; _grid.Invalidate(); }
            _grid.Cursor = (f > 0 && _save.MiiAt(f, r) != null) ? Cursors.Hand : Cursors.Default;
        }

        void GridClick(object sender, MouseEventArgs e)
        {
            int f, r; HitTest(e.Location, out f, out r);
            if (f < 0) return;
            var mii = _save.MiiAt(f, r);
            if (mii == null) return;
            SelectResident(mii);
        }

        void GridKeyDown(object sender, KeyEventArgs e)
        {
            if (_save == null || _selMii < 0) return;
            int f = _selFloor, r = _selRoom;
            if (e.KeyCode == Keys.Left) r--;
            else if (e.KeyCode == Keys.Right) r++;
            else if (e.KeyCode == Keys.Up) f++;
            else if (e.KeyCode == Keys.Down) f--;
            else return;

            if (f < 1 || f > SaveFile.Floors || r < 1 || r > SaveFile.RoomsPerFloor) return;
            var mii = _save.MiiAt(f, r);
            if (mii == null) return;
            e.Handled = true;
            _selFloor = f; _selRoom = r; _selMii = _save.Miis.IndexOf(mii);
            _pulse = 0f; _pulseTimer.Start();
            _grid.Invalidate();
            ShowSelected();
        }

        void ShowSelected()
        {
            if (_save == null || _selMii < 0 || _selMii >= _save.Miis.Count) { _info.ShowMii(null, null); return; }
            _info.ShowMii(_save, _save.Miis[_selMii]);
            if (_tab == 1) UpdateIslandTab();
            FillMiiPicker();
            ReloadBackupList();
        }

        void AfterWrite(string message)
        {
            if (_save == null) return;
            int slot = _selMii >= 0 && _selMii < _save.Miis.Count ? _save.Miis[_selMii].Slot : -1;
            _save.Refresh();
            var again = slot >= 0 ? _save.Miis.FirstOrDefault(m => m.Slot == slot) : null;
            if (again != null)
            {
                _selMii = _save.Miis.IndexOf(again);
                _selFloor = again.Floor;
                _selRoom = again.Room;
            }
            _statusLabel.Text = message;
            System.Media.SystemSounds.Asterisk.Play();
            _warningLabel.Visible = false;
            _grid.Invalidate();
            ShowSelected();
        }

        void ShowPhrases()
        {
            if (_save == null || _selMii < 0 || _selMii >= _save.Miis.Count) return;
            using (var dlg = new PhrasesForm(_save, _save.Miis[_selMii]))
            {
                dlg.Saved += AfterWrite;
                dlg.ShowDialog(this);
                ShowSelected();
            }
        }

        void ShowFoods()
        {
            if (_save == null || _selMii < 0 || _selMii >= _save.Miis.Count) return;
            using (var dlg = new FoodForm(_save, _save.Miis[_selMii]))
            {
                dlg.Saved += AfterWrite;
                dlg.ShowDialog(this);
            }
        }

        void ShowRelationships()
        {
            if (_save == null || _selMii < 0 || _selMii >= _save.Miis.Count) return;
            using (var dlg = new RelationshipForm(_save, _save.Miis[_selMii]))
            {
                dlg.Saved += AfterWrite;
                dlg.ShowDialog(this);
            }
        }
    }

    public static class SaveLocator
    {
        public static string Find()
        {
            var roots = new List<string>();
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (!string.IsNullOrEmpty(appData))
            {
                roots.Add(Path.Combine(appData, "Azahar"));
                roots.Add(Path.Combine(appData, "Citra"));
            }
            foreach (var root in roots)
            {
                if (!Directory.Exists(root)) continue;
                try
                {
                    var hits = Directory.EnumerateFiles(root, "savedataArc.txt", SearchOption.AllDirectories)
                                        .Select(p => new FileInfo(p))
                                        .OrderByDescending(f => f.LastWriteTimeUtc)
                                        .ToList();
                    if (hits.Count > 0) return hits[0].FullName;
                }
                catch { }
            }
            return null;
        }
    }
}
