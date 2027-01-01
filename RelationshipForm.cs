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

        // TLSE_Jrelationships' per-Mii dropdown: the enum that matches a real island.
        // Confirmed against the user's island: 4 Spouse (Rec/Flyte), 2 Lover (Dyle/Erron),
        // 12 Best friend (Bozza/Miguel), 1 Friend.
        public static readonly string[] TypeNames =
        {
            "None", "Friend", "Lover", "Ex", "Spouse", "Spouse (1)", "Ex-spouse",
            "Parent/Child", "Sibling", "Friend (in conflict)", "Lover (in conflict)",
            "Spouse (in conflict)", "Best friend"
        };

        readonly SaveFile _save;
        readonly MiiInfo _mii;
        ListView _list;
        int _rowType;          // type byte currently stored for the selected row
        Label _rule;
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
                Text = "One way only: this is how they feel about each other resident.",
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
            _list.Columns.Add("Type", 170);
            _list.Columns.Add("In game", 150);
            _list.SelectedIndexChanged += (s, e) => LoadSelected();

            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 12, 16, 0) };
            body.Controls.Add(_list);

            var bar = new Panel { Dock = DockStyle.Bottom, Height = 72, BackColor = PanelBg };
            var valueLbl = new Label { Text = "Value", ForeColor = TextDim, AutoSize = true, Location = new Point(16, 20) };
            _value = new NumericUpDown
            {
                Minimum = 0, Maximum = 255, Location = new Point(58, 18), Width = 70,
                BackColor = Card, ForeColor = TextMain, BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9f)
            };
            var typeLbl = new Label { Text = "Type", ForeColor = TextDim, AutoSize = true, Location = new Point(140, 20) };
            _type = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
                Location = new Point(180, 18), Width = 160, BackColor = Card, ForeColor = TextMain,
                Font = new Font("Segoe UI", 9f)
            };
            _type.Items.AddRange(TypeNames);
            _type.DrawMode = DrawMode.OwnerDrawFixed;
            _type.ItemHeight = 17;
            _type.DrawItem += TypeDrawItem;
            _type.SelectedIndexChanged += (s, e) => TypePicked();
            _apply = FlatButton("Apply", 0, 17, 88);
            _apply.Click += (s, e) => Apply();
            var close = FlatButton("Close", 0, 17, 84);
            close.Click += (s, e) => Close();
            _rule = new Label { Text = "", ForeColor = TextDim, AutoSize = false, Height = 18, Location = new Point(16, 44), Width = 400 };
            bar.Controls.AddRange(new Control[] { valueLbl, _value, typeLbl, _type, _apply, close, _rule });
            bar.Resize += (s, e) =>
            {
                close.Location = new Point(bar.ClientSize.Width - 16 - close.Width, 17);
                _apply.Location = new Point(close.Left - 8 - _apply.Width, 17);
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
                Font = new Font("Segoe UI", 9f), UseVisualStyleBackColor = true
            };
            b.FlatAppearance.BorderColor = Border;
            b.FlatAppearance.MouseOverBackColor = Border;
            return b;
        }

        static string TypeText(int t)
        {
            if (t >= 0 && t < TypeNames.Length) return TypeNames[t];
            return "Other (" + t + ")";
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
                row.SubItems.Add(StatusWord(_save.RelationshipType(_mii.Slot, other.Slot),
                                            _save.RelationshipValue(_mii.Slot, other.Slot)));
                _list.Items.Add(row);
            }
            _list.EndUpdate();
            if (_list.Items.Count > 0)
            {
                int idx = Math.Min(keep, _list.Items.Count - 1);
                _list.Items[idx].Selected = true;
            }
            LoadSelected();
        }

        // Progression the game enforces: friends -> lovers (sweethearts) -> spouses -> baby.
        static bool IsLoverType(int t) => t == 2 || t == 10;
        static bool IsSpouseType(int t) => t == 4 || t == 5 || t == 11;

        bool Allowed(int wanted)
        {
            if (wanted == _rowType) return true;
            if (IsSpouseType(wanted))
                return IsLoverType(_rowType) || IsSpouseType(_rowType);
            if (IsLoverType(wanted))
                return _rowType == 1 || _rowType == 12 || IsLoverType(_rowType) || IsSpouseType(_rowType);
            return true;
        }

        string WhyNot(int wanted)
        {
            if (Allowed(wanted)) return "";
            if (IsSpouseType(wanted)) return "Spouse needs them to be lovers first.";
            if (IsLoverType(wanted)) return "Lovers need to be friends first.";
            return "";
        }

        void TypeDrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool ok = Allowed(e.Index);
            e.DrawBackground();
            var color = ok ? TextMain : Color.FromArgb(90, 90, 98);
            TextRenderer.DrawText(e.Graphics, TypeNames[e.Index], _type.Font,
                new Rectangle(e.Bounds.X + 2, e.Bounds.Y, e.Bounds.Width - 4, e.Bounds.Height),
                color, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        }

        void TypePicked()
        {
            if (_type.SelectedIndex < 0) return;
            string why = WhyNot(_type.SelectedIndex);
            _rule.Text = why;
            _apply.Enabled = why == "";
        }

        void LoadSelected()
        {
            if (_list.SelectedItems.Count == 0) return;
            var other = (MiiInfo)_list.SelectedItems[0].Tag;
            _value.Value = Math.Min(255, _save.RelationshipValue(_mii.Slot, other.Slot));
            int t = _save.RelationshipType(_mii.Slot, other.Slot);
            _rowType = t;
            _type.Invalidate();
            if (t >= 0 && t < TypeNames.Length) _type.SelectedIndex = t;
            else
            {
                _type.Items.Clear();
                _type.Items.AddRange(TypeNames);
            _type.DrawMode = DrawMode.OwnerDrawFixed;
            _type.ItemHeight = 17;
            _type.DrawItem += TypeDrawItem;
            _type.SelectedIndexChanged += (s, e) => TypePicked();
                _type.Items.Add("Other (" + t + ")");
                _type.SelectedIndex = _type.Items.Count - 1;
            }
        }

        void Apply()
        {
            if (_list.SelectedItems.Count == 0) return;
            var other = (MiiInfo)_list.SelectedItems[0].Tag;
            int type = _type.SelectedIndex;
            if (type >= TypeNames.Length) type = _save.RelationshipType(_mii.Slot, other.Slot);
            if (!Allowed(type))
            {
                MessageBox.Show(this, WhyNot(type), "Not allowed", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                string backup = SaveEditor.SetRelationship(_save, _mii.Slot, other.Slot, (int)_value.Value, type);
                Saved?.Invoke("Saved. Backup: " + System.IO.Path.GetFileName(backup));
                Reload();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Could not save", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
