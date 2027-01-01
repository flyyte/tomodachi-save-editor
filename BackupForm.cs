using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace TomodachiWindows
{
    public class BackupForm : Form
    {
        static readonly Color Bg = Color.FromArgb(24, 24, 27);
        static readonly Color PanelBg = Color.FromArgb(31, 31, 35);
        static readonly Color Card = Color.FromArgb(39, 39, 42);
        static readonly Color Border = Color.FromArgb(63, 63, 70);
        static readonly Color TextMain = Color.FromArgb(228, 228, 231);
        static readonly Color TextDim = Color.FromArgb(130, 130, 140);
        static readonly Color Accent = Color.FromArgb(74, 222, 128);

        readonly string _savePath;
        ListView _list;
        Label _empty;
        Label _sub;
        Button _restoreBtn, _deleteBtn;

        public event Action Restored;

        public BackupForm(string savePath)
        {
            _savePath = savePath;
            Text = "Backups";
            ClientSize = new Size(760, 470);
            MinimumSize = new Size(620, 380);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Bg;
            ForeColor = TextMain;
            Font = new Font("Segoe UI", 9f);
            ShowInTaskbar = false;
            MinimizeBox = false;
            BuildUi();
            Reload();
        }

        void BuildUi()
        {
            var head = new Panel { Dock = DockStyle.Top, Height = 62, BackColor = PanelBg };
            var title = new Label
            {
                Text = "Backups", ForeColor = TextMain, AutoSize = true,
                Font = new Font("Segoe UI Semibold", 12f), Location = new Point(16, 12)
            };
            _sub = new Label
            {
                Text = Path.GetFileName(_savePath), ForeColor = TextDim, AutoSize = false,
                Height = 18, Width = 500, Location = new Point(16, 36), AutoEllipsis = true
            };

            var folder = FlatButton("Open folder", 0, 16, 110);
            folder.Click += (s, e) =>
            {
                string dir = BackupManager.FolderFor(_savePath);
                Directory.CreateDirectory(dir);
                Process.Start(new ProcessStartInfo { FileName = dir, UseShellExecute = true });
            };
            head.Controls.AddRange(new Control[] { title, _sub, folder });
            head.Resize += (s, e) => folder.Location = new Point(head.ClientSize.Width - folder.Width - 16, 16);

            _list = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true,
                MultiSelect = false, BackColor = Card, ForeColor = TextMain, BorderStyle = BorderStyle.None,
                HeaderStyle = ColumnHeaderStyle.Nonclickable, HideSelection = false,
                Font = new Font("Segoe UI", 9f)
            };
            _list.Columns.Add("When", 190);
            _list.Columns.Add("Size", 90);
            _list.Columns.Add("Type", 240);
            _list.Columns.Add("File", 220);
            _list.SelectedIndexChanged += (s, e) => UpdateButtons();
            _list.DoubleClick += (s, e) => RestoreSelected();

            _empty = new Label
            {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = TextDim,
                Text = "No backups yet.\nThe app copies the save here before it writes anything.", Visible = false
            };

            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 12, 16, 0) };
            body.Controls.Add(_empty);
            body.Controls.Add(_list);

            var bar = new Panel { Dock = DockStyle.Bottom, Height = 58, BackColor = PanelBg, Padding = new Padding(16, 14, 16, 14) };
            var undo = FlatButton("Undo last change", 0, 14, 136);
            undo.Click += (s, e) => UndoLast();
            var backupNow = FlatButton("Back up now", 0, 14, 118);
            backupNow.Click += (s, e) => BackupNow();
            _restoreBtn = FlatButton("Restore", 0, 14, 96);
            _restoreBtn.Click += (s, e) => RestoreSelected();
            _deleteBtn = FlatButton("Delete", 0, 14, 84);
            _deleteBtn.Click += (s, e) => DeleteSelected();
            var close = FlatButton("Close", 0, 14, 84);
            close.Click += (s, e) => Close();
            bar.Controls.AddRange(new Control[] { undo, backupNow, _restoreBtn, _deleteBtn, close });
            bar.Resize += (s, e) =>
            {
                int x = bar.ClientSize.Width - 16;
                foreach (var b in new Control[] { close, _deleteBtn, _restoreBtn, backupNow, undo })
                {
                    x -= b.Width;
                    b.Location = new Point(x, 14);
                    x -= 8;
                }
            };

            Controls.Add(body);
            Controls.Add(bar);
            Controls.Add(head);
        }

        Button FlatButton(string text, int x, int y, int w)
        {
            var b = new Button
            {
                Text = text, Location = new Point(x, y), Size = new Size(w, 28),
                FlatStyle = FlatStyle.Flat, BackColor = Card, ForeColor = TextMain,
                Font = new Font("Segoe UI", 9f), UseVisualStyleBackColor = false
            };
            b.FlatAppearance.BorderColor = Border;
            b.FlatAppearance.MouseOverBackColor = Border;
            return b;
        }

        void Reload()
        {
            var items = BackupManager.List(_savePath);
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (var b in items)
            {
                var row = new ListViewItem(b.WhenText) { Tag = b };
                row.SubItems.Add(b.SizeText);
                row.SubItems.Add(b.ReasonText);
                row.SubItems.Add(Path.GetFileName(b.Path));
                _list.Items.Add(row);
            }
            _list.EndUpdate();

            if (items.Count > 0)
            {
                _sub.Text = items.Count + (items.Count == 1 ? " backup, newest " : " backups, newest ") + items[0].WhenText;
            }
            else _sub.Text = Path.GetFileName(_savePath);

            bool any = items.Count > 0;
            _empty.Visible = !any;
            _list.Visible = any;
            if (any) _list.Items[0].Selected = true;
            UpdateButtons();
        }

        void UpdateButtons()
        {
            bool has = _list.SelectedItems.Count > 0;
            _restoreBtn.Enabled = has;
            _deleteBtn.Enabled = has;
        }

        void UndoLast()
        {
            var items = BackupManager.List(_savePath);
            if (items.Count == 0)
            {
                MessageBox.Show(this, "There is nothing to undo yet.", "Undo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var newest = items[0];
            if (MessageBox.Show(this,
                "Put the save back to how it was at " + newest.WhenText + "?\n\n" +
                "That is the newest backup, so it undoes the last change. The current save is copied aside first.",
                "Undo last change", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try
            {
                BackupManager.Restore(newest.Path, _savePath);
                Restored?.Invoke();
                Reload();
                MessageBox.Show(this, "Undone. The save is back to " + newest.WhenText + ".", "Undo");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not undo:\n" + ex.Message, "Undo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void BackupNow()
        {
            try
            {
                string made = BackupManager.Create(_savePath, "manual");
                if (made == null) MessageBox.Show(this, "There is no save loaded to back up.", "Backups");
                Reload();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not make a backup:\n" + ex.Message, "Backups", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void RestoreSelected()
        {
            if (_list.SelectedItems.Count == 0) return;
            var info = (BackupInfo)_list.SelectedItems[0].Tag;
            var answer = MessageBox.Show(this,
                "Put this backup back over the save?\n\n" + info.WhenText + "  (" + info.SizeText + ")\n\n" +
                "The current save is copied aside first, so this can be undone.",
                "Restore backup", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;

            try
            {
                BackupManager.Restore(info.Path, _savePath);
                Restored?.Invoke();
                Reload();
                MessageBox.Show(this, "Backup restored.", "Backups");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not restore that backup:\n" + ex.Message, "Backups",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void DeleteSelected()
        {
            if (_list.SelectedItems.Count == 0) return;
            var info = (BackupInfo)_list.SelectedItems[0].Tag;
            if (MessageBox.Show(this, "Delete this backup?\n\n" + info.WhenText + "  (" + info.SizeText + ")",
                    "Delete backup", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try
            {
                BackupManager.Delete(info.Path);
                Reload();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not delete that backup:\n" + ex.Message, "Backups",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
