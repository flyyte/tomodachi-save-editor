using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace TomodachiWindows
{
    /// <summary>The seven food slots the game keeps for a resident, in one window.</summary>
    public class FoodForm : Form
    {
        static readonly Color Bg = Color.FromArgb(24, 24, 27);
        static readonly Color PanelBg = Color.FromArgb(31, 31, 35);
        static readonly Color Card = Color.FromArgb(39, 39, 42);
        static readonly Color Border = Color.FromArgb(63, 63, 70);
        static readonly Color TextMain = Color.FromArgb(228, 228, 231);
        static readonly Color TextDim = Color.FromArgb(130, 130, 140);

        // label, offset from the resident record
        static readonly (string label, int offset)[] Slots =
        {
            ("Really loves", 0x2298),
            ("Loves",        0x229C),
            ("Like 1",       0x22A0),
            ("Like 2",       0x22A2),
            ("Like 3",       0x22A4),
            ("Dislikes",     0x229E),
            ("Really dislikes", 0x229A)
        };

        readonly SaveFile _save;
        readonly MiiInfo _mii;
        ComboBox[] _picks;
        Button _apply;

        public event Action<string> Saved;

        public FoodForm(SaveFile save, MiiInfo mii)
        {
            _save = save;
            _mii = mii;
            Text = "Foods";
            ClientSize = new Size(520, 400);
            MinimumSize = new Size(460, 340);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Bg;
            ForeColor = TextMain;
            Font = new Font("Segoe UI", 9f);
            ShowInTaskbar = false;
            MinimizeBox = false;
            BuildUi();
            Load();
        }

        void BuildUi()
        {
            var head = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = PanelBg };
            var title = new Label
            {
                Text = _mii.Name + " - food", ForeColor = TextMain, AutoSize = true,
                Font = new Font("Segoe UI Semibold", 12f), Location = new Point(16, 10)
            };
            var sub = new Label
            {
                Text = "Foods they have not eaten yet read as ??? in game. Saving here marks the food as eaten so the name shows.",
                ForeColor = TextDim, AutoSize = true, Font = new Font("Segoe UI", 8.5f), Location = new Point(16, 34)
            };
            head.Controls.AddRange(new Control[] { title, sub });

            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 10, 16, 0) };
            _picks = new ComboBox[Slots.Length];
            for (int i = 0; i < Slots.Length; i++)
            {
                var lbl = new Label { Text = Slots[i].label, ForeColor = TextDim, AutoSize = false, Height = 16, Width = 110 };
                var box = new ComboBox
                {
                    DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
                    BackColor = Card, ForeColor = TextMain, Font = new Font("Segoe UI", 9f),
                    DropDownWidth = 240, Width = 320
                };
                box.Items.Add("(empty)");
                foreach (var n in Foods.Names) box.Items.Add(n);
                _picks[i] = box;
                body.Controls.Add(lbl);
                body.Controls.Add(box);
                int index = i;
                lbl.Tag = box;
            }
            Action layout = () =>
            {
                int y = 6;
                for (int i = 0; i < Slots.Length; i++)
                {
                    var lbl = body.Controls[i * 2];
                    var box = body.Controls[i * 2 + 1];
                    lbl.SetBounds(0, y + 4, 110, 16);
                    box.SetBounds(116, y, Math.Max(160, body.ClientSize.Width - 116), 24);
                    y += 34;
                }
            };
            body.Resize += (s, e) => layout();

            var bar = new Panel { Dock = DockStyle.Bottom, Height = 54, BackColor = PanelBg };
            _apply = FlatButton("Save foods", 0, 13, 110);
            _apply.Click += (s, e) => Apply();
            var close = FlatButton("Close", 0, 13, 84);
            close.Click += (s, e) => Close();
            bar.Controls.AddRange(new Control[] { _apply, close });
            bar.Resize += (s, e) =>
            {
                close.Location = new Point(bar.ClientSize.Width - 16 - close.Width, 13);
                _apply.Location = new Point(close.Left - 8 - _apply.Width, 13);
            };

            Controls.Add(body);
            Controls.Add(bar);
            Controls.Add(head);
            Shown += (s, e) => layout();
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

        ushort RawAt(int offset)
        {
            int at = SaveFile.MiiBase + _mii.Slot * SaveFile.MiiStride + (offset - SaveFile.MiiBase);
            return at + 1 < _save.Data.Length ? BitConverter.ToUInt16(_save.Data, at) : (ushort)0xFFFF;
        }

        void Load()
        {
            for (int i = 0; i < Slots.Length; i++)
            {
                ushort raw = RawAt(Slots[i].offset);
                int pick = 0;
                if (raw != 0xFFFF)
                {
                    string name = _save.FoodName(raw);
                    int idx = name == null ? -1 : Array.IndexOf(Foods.Names, name);
                    pick = idx >= 0 ? idx + 1 : 0;
                }
                _picks[i].SelectedIndex = pick;
            }
        }

        void Apply()
        {
            try
            {
                var ids = new ushort[Slots.Length];
                for (int i = 0; i < Slots.Length; i++)
                    ids[i] = _picks[i].SelectedIndex <= 0 ? (ushort)0xFFFF : Foods.RawIds[_picks[i].SelectedIndex - 1];
                string backup = SaveEditor.SetFoods(_save, _mii.Slot, Slots.Select(x => x.offset).ToArray(), ids);
                Saved?.Invoke("Foods saved. Backup: " + System.IO.Path.GetFileName(backup));
                Load();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Could not save", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
