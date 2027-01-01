using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace TomodachiWindows
{
    public class RelationshipForm : Form
    {
        static readonly Color Bg = Color.FromArgb(24, 24, 27);
        static readonly Color PanelBg = Color.FromArgb(31, 31, 35);
        static readonly Color Card = Color.FromArgb(39, 39, 42);
        static readonly Color Border = Color.FromArgb(63, 63, 70);
        static readonly Color TextMain = Color.FromArgb(228, 228, 231);
        static readonly Color TextDim = Color.FromArgb(130, 130, 140);

        // Only labels confirmed against a real island are named. Everything else shows
        // the raw code, because writing a wrong label would misdescribe a real relationship.
        public static string TypeText(int t)
        {
            switch (t)
            {
                case 0: return "None";
                case 1: return "Friend";
                case 4: return "Married";
                default: return "Type " + t;
            }
        }

        readonly SaveFile _save;
        readonly MiiInfo _mii;
        ListView _list;
        NumericUpDown _value;
        ComboBox _type;
        Button _apply;

        public event Action<string> Saved;

        public RelationshipForm(SaveFile save, MiiInfo mii)
        {
            _save = save;
            _mii = mii;
            Text = "Relationships";
            ClientSize = new Size(620, 480);
            MinimumSize = new Size(520, 380);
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
            var head = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = PanelBg, Padding = new Padding(16, 12, 16, 0) };
            var title = new Label
            {
                Text = _mii.Name + " - how they feel", ForeColor = TextMain, AutoSize = true,
                Font = new Font("Segoe UI Semibold", 12f), Location = new Point(16, 10)
            };
            var sub = new Label
            {
                Text = "Read-only for now. One way only: this is how they feel about each other resident.",
                ForeColor = TextDim, AutoSize = true, Font = new Font("Segoe UI", 8.5f), Location = new Point(16, 36)
            };
            head.Controls.AddRange(new Control[] { title, sub });

            _list = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false,
                BackColor = Card, ForeColor = TextMain, BorderStyle = BorderStyle.None,
                HeaderStyle = ColumnHeaderStyle.Nonclickable, HideSelection = false,
                Font = new Font("Segoe UI", 9f)
            };
            _list.Columns.Add("Resident", 220);
            _list.Columns.Add("Value", 90);
            _list.Columns.Add("Type", 200);

            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 12, 16, 0) };
            body.Controls.Add(_list);

            var bar = new Panel { Dock = DockStyle.Bottom, Height = 56, BackColor = PanelBg };
            var note = new Label
            {
                Text = "Editing relationships is off until the type codes are confirmed.",
                ForeColor = TextDim, AutoSize = true, Font = new Font("Segoe UI", 8.5f), Location = new Point(16, 20)
            };
            var close = FlatButton("Close", 0, 14, 84);
            close.Click += (s, e) => Close();
            bar.Controls.AddRange(new Control[] { note, close });
            bar.Resize += (s, e) => close.Location = new Point(bar.ClientSize.Width - 16 - close.Width, 14);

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
                Font = new Font("Segoe UI", 9f), UseVisualStyleBackColor = true
            };
            b.FlatAppearance.BorderColor = Border;
            b.FlatAppearance.MouseOverBackColor = Border;
            return b;
        }

        void Reload()
        {
            int keep = _list.SelectedIndices.Count > 0 ? _list.SelectedIndices[0] : 0;
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (var other in _save.Miis)
            {
                if (other.Slot == _mii.Slot) continue;
                var row = new ListViewItem(other.Name) { Tag = other };
                row.SubItems.Add(_save.RelationshipValue(_mii.Slot, other.Slot).ToString());
                row.SubItems.Add(TypeText(_save.RelationshipType(_mii.Slot, other.Slot)));
                _list.Items.Add(row);
            }
            _list.EndUpdate();
            if (_list.Items.Count > 0)
            {
                int idx = Math.Min(keep, _list.Items.Count - 1);
                _list.Items[idx].Selected = true;
            }
        }

    }
}
