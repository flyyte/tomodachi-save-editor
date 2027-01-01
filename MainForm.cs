using System;
using System.Collections.Generic;
using System.Drawing;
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
        static readonly Color Vacant = Color.FromArgb(28, 28, 31);
        static readonly Color Border = Color.FromArgb(63, 63, 70);
        static readonly Color TextMain = Color.FromArgb(228, 228, 231);
        static readonly Color TextDim = Color.FromArgb(130, 130, 140);
        static readonly Color Accent = Color.FromArgb(74, 222, 128);

        SaveFile _save;
        int _selFloor, _selRoom, _selMii = -1;
        int _hoverFloor = -1, _hoverRoom = -1;

        Label _pathLabel, _statusLabel, _warningLabel;
        BufferedPanel _grid, _info;
        System.Windows.Forms.Timer _watch;
        const int RoomsPerFloor = SaveFile.RoomsPerFloor;

        public MainForm()
        {
            Text = "Tomodachi Life - Windows";
            ClientSize = new Size(1120, 720);
            MinimumSize = new Size(920, 600);
            BackColor = Bg;
            ForeColor = TextMain;
            Font = new Font("Segoe UI", 9f);
            DoubleBuffered = true;
            StartPosition = FormStartPosition.CenterScreen;
            BuildChrome();
            _watch = new System.Windows.Forms.Timer { Interval = 1500 };
            _watch.Tick += (s, e) => { if (_save != null) _warningLabel.Visible = _save.ChangedOnDisk(); };
            _watch.Start();
            Shown += (s, e) => AutoLoad();
        }

        void BuildChrome()
        {
            var top = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = PanelBg, Padding = new Padding(16, 0, 16, 0) };
            var title = new Label { Text = "Apartments", ForeColor = TextMain, Font = new Font("Segoe UI Semibold", 13f), AutoSize = true, Location = new Point(16, 15) };
            _pathLabel = new Label { Text = "", ForeColor = TextDim, AutoSize = false, Height = 18, TextAlign = ContentAlignment.MiddleLeft, Location = new Point(140, 18), Width = 600, AutoEllipsis = true };
            var openBtn = FlatButton("Open save...", 760, 12, 110);
            openBtn.Click += (s, e) => PickFile();
            var reloadBtn = FlatButton("Reload", 878, 12, 80);
            reloadBtn.Click += (s, e) => { if (_save != null) LoadPath(_save.Path); };
            top.Controls.AddRange(new Control[] { title, _pathLabel, openBtn, reloadBtn });

            _warningLabel = new Label
            {
                Dock = DockStyle.Top, Height = 30, Visible = false,
                BackColor = Color.FromArgb(69, 26, 3), ForeColor = Color.FromArgb(253, 186, 116),
                TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(16, 0, 0, 0),
                Text = "The save changed on disk since it was loaded. Close the game, then press Reload."
            };
            _statusLabel = new Label
            {
                Dock = DockStyle.Bottom, Height = 26, BackColor = PanelBg, ForeColor = TextDim,
                TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(16, 0, 0, 0),
                Text = "Read-only preview. Nothing is written to the save."
            };

            _grid = new BufferedPanel { Dock = DockStyle.Fill, BackColor = Bg, Padding = new Padding(14) };
            _grid.Paint += GridPaint;
            _grid.MouseMove += GridMouseMove;
            _grid.MouseLeave += (s, e) => { _hoverFloor = -1; _hoverRoom = -1; _grid.Invalidate(); };
            _grid.MouseClick += GridClick;

            _info = new BufferedPanel { Dock = DockStyle.Right, Width = 360, BackColor = PanelBg, Padding = new Padding(20) };
            _info.Paint += InfoPaint;

            Controls.Add(_grid);
            Controls.Add(_info);
            Controls.Add(_statusLabel);
            Controls.Add(_warningLabel);
            Controls.Add(top);
        }

        Button FlatButton(string text, int x, int y, int w)
        {
            var b = new Button
            {
                Text = text, Location = new Point(x, y), Size = new Size(w, 28),
                FlatStyle = FlatStyle.Flat, BackColor = Card, ForeColor = TextMain, Font = new Font("Segoe UI", 9f)
            };
            b.FlatAppearance.BorderColor = Border;
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(63, 63, 70);
            return b;
        }

        void AutoLoad()
        {
            var found = SaveLocator.Find();
            if (found != null) LoadPath(found);
            else
            {
                _statusLabel.Text = "No save found under %APPDATA%\\Azahar. Use Open save... to pick savedataArc.txt.";
                PickFile();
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
                _selMii = _save.Miis.Count > 0 ? 0 : -1;
                if (_selMii >= 0) { _selFloor = _save.Miis[0].Floor; _selRoom = _save.Miis[0].Room; }
                _pathLabel.Text = path;
                _warningLabel.Visible = false;
                _statusLabel.Text = _save.Miis.Count + " Miis in " + SaveFile.Floors + " floors of " + RoomsPerFloor + " rooms. Read-only preview.";
                _grid.Invalidate();
                _info.Invalidate();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not read that save:\n" + ex.Message, "Tomodachi Life - Windows",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // geometry: floors bottom-up, each floor a row of RoomsPerFloor windows
        int FloorsShown => SaveFile.Floors;

        Rectangle CellRect(int floor, int room, int cols)
        {
            int rows = FloorsShown;
            int pad = 10;
            int availW = _grid.ClientSize.Width - 70;
            int availH = _grid.ClientSize.Height - pad * 2;
            int w = Math.Min(150, (availW - pad * (cols - 1)) / cols);
            int h = Math.Min(74, (availH - pad * (rows - 1)) / rows);
            if (w < 40) w = 40;
            if (h < 30) h = 30;
            int totalW = cols * w + (cols - 1) * pad;
            int x0 = 56 + Math.Max(0, (availW - totalW) / 2);
            int y0 = pad;
            int row = rows - floor;           // floor 1 at the bottom
            return new Rectangle(x0 + (room - 1) * (w + pad), y0 + row * (h + pad), w, h);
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
            int cols = RoomsPerFloor;
            var nameFont = new Font("Segoe UI Semibold", 9f);
            var small = new Font("Segoe UI", 7.5f);
            for (int f = 1; f <= FloorsShown; f++)
            {
                var first = CellRect(f, 1, cols);
                TextRenderer.DrawText(g, "F" + f, new Font("Segoe UI", 8f),
                    new Rectangle(8, first.Y + first.Height / 2 - 8, 40, 16), TextDim,
                    TextFormatFlags.Right);
                for (int r = 1; r <= cols; r++)
                {
                    var rect = CellRect(f, r, cols);
                    var mii = _save.MiiAt(f, r);
                    bool sel = _selMii >= 0 && _selFloor == f && _selRoom == r;
                    bool hov = _hoverFloor == f && _hoverRoom == r;
                    using (var b = new SolidBrush(mii == null ? Vacant : (sel ? Color.FromArgb(45, 45, 50) : Card)))
                        g.FillRectangle(b, rect);
                    using (var p = new Pen(sel ? Accent : (hov ? Color.FromArgb(140, 140, 150) : (mii == null ? Color.FromArgb(45, 45, 50) : Border)), sel ? 1.6f : 1f))
                        g.DrawRectangle(p, rect);

                    TextRenderer.DrawText(g, (f * 100 + r).ToString(), small,
                        new Rectangle(rect.X + 4, rect.Y + 2, rect.Width - 8, 12),
                        mii == null ? Color.FromArgb(70, 70, 78) : TextDim, TextFormatFlags.Left);

                    if (mii != null)
                    {
                        TextRenderer.DrawText(g, mii.Name, nameFont,
                            new Rectangle(rect.X + 4, rect.Y + 20, rect.Width - 8, 18), TextMain,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis);
                        if (mii.HasProblem)
                            TextRenderer.DrawText(g, "needs help", small,
                                new Rectangle(rect.X + 4, rect.Y + 40, rect.Width - 8, 14),
                                Color.FromArgb(253, 186, 116), TextFormatFlags.HorizontalCenter);
                    }
                }
            }
        }

        void HitTest(Point p, out int floor, out int room)
        {
            floor = -1; room = -1;
            if (_save == null) return;
            for (int f = 1; f <= FloorsShown; f++)
                for (int r = 1; r <= RoomsPerFloor; r++)
                    if (CellRect(f, r, RoomsPerFloor).Contains(p)) { floor = f; room = r; return; }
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
            _selFloor = f; _selRoom = r; _selMii = _save.Miis.IndexOf(mii);
            _grid.Invalidate(); _info.Invalidate();
        }

        void InfoPaint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(PanelBg);
            if (_save == null || _selMii < 0 || _selMii >= _save.Miis.Count)
            {
                TextRenderer.DrawText(g, "Pick a window", new Font("Segoe UI", 11f), new Point(20, 24), TextDim);
                return;
            }
            var mii = _save.Miis[_selMii];
            int y = 20;
            TextRenderer.DrawText(g, mii.Name, new Font("Segoe UI Semibold", 18f), new Point(20, y), TextMain);
            y += 40;
            TextRenderer.DrawText(g, "apartment " + mii.Apartment + "  -  slot " + mii.Slot, new Font("Segoe UI", 9f), new Point(20, y), TextDim);
            y += 34;
            DrawRow(g, "Problem", mii.HasProblem ? mii.ProblemName : "none", ref y);
            DrawRow(g, "Needs", mii.HasProblem ? TargetText(mii) : "-", ref y);
            DrawRow(g, "Fullness", mii.Fullness.ToString(), ref y);
            y += 8;
            using (var p = new Pen(Border)) g.DrawLine(p, 20, y, _info.Width - 20, y);
            y += 14;
            TextRenderer.DrawText(g, "Next build", new Font("Segoe UI Semibold", 9.5f), new Point(20, y), TextMain);
            y += 20;
            TextRenderer.DrawText(g, "Level, happiness and relationships are still being", new Font("Segoe UI", 8.5f), new Point(20, y), TextDim);
            y += 15;
            TextRenderer.DrawText(g, "mapped for this save version. Editing comes with them.", new Font("Segoe UI", 8.5f), new Point(20, y), TextDim);
        }

        string TargetText(MiiInfo mii)
        {
            string T(ushort v)
            {
                if (v == 0xFFFF) return "nothing";
                if (v < 100) return _save.Miis.FirstOrDefault(x => x.Slot == v)?.Name ?? ("Mii " + v);
                int idx = v - 0x100;
                if (idx >= 0 && idx < Problems.Names.Length) return Problems.Names[idx];
                return "0x" + v.ToString("X");
            }
            if (mii.Target1 == mii.Target2) return T(mii.Target1);
            return T(mii.Target1) + ", " + T(mii.Target2);
        }

        void DrawRow(Graphics g, string label, string value, ref int y)
        {
            TextRenderer.DrawText(g, label, new Font("Segoe UI", 9f), new Point(20, y), TextDim);
            TextRenderer.DrawText(g, value, new Font("Segoe UI", 9.5f),
                new Rectangle(110, y - 1, _info.Width - 140, 20), TextMain, TextFormatFlags.EndEllipsis);
            y += 26;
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
