using System;
using System.Drawing;
using System.Windows.Forms;

namespace TomodachiWindows
{
    public class IslandNameForm : Form
    {
        static readonly Color Bg = Color.FromArgb(24, 24, 27);
        static readonly Color PanelBg = Color.FromArgb(31, 31, 35);
        static readonly Color Card = Color.FromArgb(39, 39, 42);
        static readonly Color Border = Color.FromArgb(63, 63, 70);
        static readonly Color TextMain = Color.FromArgb(228, 228, 231);
        static readonly Color TextDim = Color.FromArgb(130, 130, 140);

        readonly SaveFile _save;
        TextBox _name;

        public string BackupPath = "";

        public IslandNameForm(SaveFile save)
        {
            _save = save;
            Text = "Island name";
            ClientSize = new Size(420, 170);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Bg;
            ForeColor = TextMain;
            Font = new Font("Segoe UI", 9f);
            ShowInTaskbar = false;
            MaximizeBox = false;
            MinimizeBox = false;

            var head = new Panel { Dock = DockStyle.Top, Height = 46, BackColor = PanelBg };
            head.Controls.Add(new Label
            {
                Text = "Island name", ForeColor = TextMain, AutoSize = true,
                Font = new Font("Segoe UI Semibold", 11f), Location = new Point(14, 13)
            });

            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 14, 14, 0) };
            body.Controls.Add(new Label { Text = "Up to 10 characters", ForeColor = TextDim, AutoSize = true, Location = new Point(0, 0) });
            _name = new TextBox
            {
                Text = save.IslandName ?? "", MaxLength = 10, Location = new Point(0, 22),
                Width = 380, BackColor = Card, ForeColor = TextMain, BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 10f)
            };
            body.Controls.Add(_name);

            var bar = new Panel { Dock = DockStyle.Bottom, Height = 52, BackColor = PanelBg };
            var ok = FlatButton("Save name", 0, 12, 110);
            ok.Click += (s, e) => Save();
            var cancel = FlatButton("Cancel", 0, 12, 84);
            cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            bar.Controls.AddRange(new Control[] { ok, cancel });
            bar.Resize += (s, e) =>
            {
                cancel.Location = new Point(bar.ClientSize.Width - 14 - cancel.Width, 12);
                ok.Location = new Point(cancel.Left - 8 - ok.Width, 12);
            };

            Controls.Add(body);
            Controls.Add(bar);
            Controls.Add(head);
            AcceptButton = null;
            Shown += (s, e) => { _name.Focus(); _name.SelectAll(); };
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

        void Save()
        {
            try
            {
                BackupPath = SaveEditor.SetIslandName(_save, _name.Text);
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Could not save", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
