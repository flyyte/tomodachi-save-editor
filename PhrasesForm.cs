using System;
using System.Drawing;
using System.Windows.Forms;

namespace TomodachiWindows
{
    /// <summary>The five things a resident says, plus the gesture that goes with each.</summary>
    public class PhrasesForm : Form
    {
        static readonly Color Bg = Color.FromArgb(24, 24, 27);
        static readonly Color PanelBg = Color.FromArgb(31, 31, 35);
        static readonly Color Card = Color.FromArgb(39, 39, 42);
        static readonly Color Border = Color.FromArgb(63, 63, 70);
        static readonly Color TextMain = Color.FromArgb(228, 228, 231);
        static readonly Color TextDim = Color.FromArgb(130, 130, 140);

        static readonly string[] Labels = { "Catchphrase", "Happy", "Mad", "Sad", "Worried" };

        readonly SaveFile _save;
        readonly MiiInfo _mii;
        TextBox[] _text;
        ComboBox[] _gesture;

        public event Action<string> Saved;

        public PhrasesForm(SaveFile save, MiiInfo mii)
        {
            _save = save;
            _mii = mii;
            Text = "Phrases";
            ClientSize = new Size(560, 420);
            MinimumSize = new Size(500, 380);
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
            head.Controls.Add(new Label
            {
                Text = _mii.Name + " - phrases", ForeColor = TextMain, AutoSize = true,
                Font = new Font("Segoe UI Semibold", 12f), Location = new Point(16, 10)
            });
            head.Controls.Add(new Label
            {
                Text = "Up to 16 characters each. The gesture is what they do while they say it.",
                ForeColor = TextDim, AutoSize = true, Font = new Font("Segoe UI", 8.5f), Location = new Point(16, 34)
            });

            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 12, 16, 0) };
            _text = new TextBox[5];
            _gesture = new ComboBox[5];
            for (int i = 0; i < 5; i++)
            {
                body.Controls.Add(new Label { Text = Labels[i], ForeColor = TextDim, AutoSize = false, Height = 16, Width = 92 });
                _text[i] = new TextBox
                {
                    BackColor = Card, ForeColor = TextMain, BorderStyle = BorderStyle.FixedSingle,
                    Font = new Font("Segoe UI", 9f), MaxLength = 16
                };
                _gesture[i] = new ComboBox
                {
                    DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
                    BackColor = Card, ForeColor = TextMain, Font = new Font("Segoe UI", 9f)
                };
                _gesture[i].Items.Add("No gesture");
                for (int g = 1; g <= 9; g++) _gesture[i].Items.Add("Gesture " + g);
                body.Controls.Add(_text[i]);
                body.Controls.Add(_gesture[i]);
            }

            var bar = new Panel { Dock = DockStyle.Bottom, Height = 54, BackColor = PanelBg };
            var apply = FlatButton("Save phrases", 0, 13, 120);
            apply.Click += (s, e) => Apply();
            var close = FlatButton("Close", 0, 13, 84);
            close.Click += (s, e) => Close();
            bar.Controls.AddRange(new Control[] { apply, close });
            bar.Resize += (s, e) =>
            {
                close.Location = new Point(bar.ClientSize.Width - 16 - close.Width, 13);
                apply.Location = new Point(close.Left - 8 - apply.Width, 13);
            };

            Action layout = () =>
            {
                int y = 8;
                for (int i = 0; i < 5; i++)
                {
                    body.Controls[i * 3].SetBounds(0, y + 5, 92, 16);
                    int gw = 118;
                    _text[i].SetBounds(96, y, Math.Max(120, body.ClientSize.Width - 96 - gw - 10), 24);
                    _gesture[i].SetBounds(body.ClientSize.Width - gw, y, gw, 24);
                    y += 44;
                }
            };
            body.Resize += (s, e) => layout();
            Shown += (s, e) => layout();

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

        void Load()
        {
            _text[0].Text = _mii.Catchphrase ?? "";
            for (int k = 0; k < 4; k++) _text[k + 1].Text = _mii.MoodPhrases[k] ?? "";
            for (int k = 0; k < 5; k++)
            {
                byte g = _mii.Gestures[k];
                _gesture[k].SelectedIndex = g <= 9 ? g : 0;
            }
        }

        void Apply()
        {
            try
            {
                var phrases = new string[5];
                var gestures = new byte[5];
                for (int k = 0; k < 5; k++)
                {
                    phrases[k] = _text[k].Text;
                    gestures[k] = (byte)Math.Max(0, _gesture[k].SelectedIndex);
                }
                string backup = SaveEditor.SetPhrases(_save, _mii.Slot, phrases, gestures);
                Saved?.Invoke("Phrases saved. Backup: " + System.IO.Path.GetFileName(backup));
                _mii.Catchphrase = phrases[0];
                for (int k = 0; k < 4; k++) _mii.MoodPhrases[k] = phrases[k + 1];
                Array.Copy(gestures, _mii.Gestures, 5);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Could not save", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
