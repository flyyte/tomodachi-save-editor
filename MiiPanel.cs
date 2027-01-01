using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace TomodachiWindows
{
    public class MiiPanel : Panel
    {
        static readonly Color PanelBg = Color.FromArgb(31, 31, 35);
        static readonly Color Card = Color.FromArgb(39, 39, 42);
        static readonly Color Border = Color.FromArgb(63, 63, 70);
        static readonly Color TextMain = Color.FromArgb(228, 228, 231);
        static readonly Color TextDim = Color.FromArgb(130, 130, 140);

        // Problems whose target is another Mii (from TLSE's per-problem rules).
        static readonly HashSet<ushort> MiiTargets = new HashSet<ushort>
        {
            0x149,0x14A,0x14B,0x14C,0x14D,0x14E,0x14F,0x150,0x153,0x154,
            0x156,0x157,0x158,0x159,0x15A,0x15B,0x15C,0x15D,0x15E,0x164,
            0x170,0x188,0x189,0x18A
        };
        // Problems whose target is an item id (food, clothes, hat).
        static readonly HashSet<ushort> ItemTargets = new HashSet<ushort> { 0x101, 0x126, 0x137 };

        SaveFile _save;
        MiiInfo _mii;
        readonly List<ushort> _ids = new List<ushort>();   // problem id for each picker row after "None"
        readonly HashSet<ushort> _unsafe = new HashSet<ushort>();

        Label _name, _sub, _hint;
        Label _problemLbl, _targetLbl, _itemLbl, _fullLbl, _lvlLbl, _likesLbl, _moneyLbl, _xpLbl, _cpLbl;
        ComboBox[] _likes;
        Button _applyLikes;
        ComboBox _problem, _target;
        NumericUpDown _item, _fullness, _level, _money;
        TextBox _catchphrase;
        Button _applyProblem, _clearProblem, _setFullness, _relationships, _setLevel, _setMoney, _setCp;
        Panel _sep1, _sep2;

        public event Action<string> Saved;
        public event Action RelationshipsRequested;

        public MiiPanel()
        {
            BackColor = PanelBg;
            AutoScroll = true;
            DoubleBuffered = true;
            Build();
        }

        void Build()
        {
            _name = new Label { Font = new Font("Segoe UI Semibold", 16f), ForeColor = TextMain, AutoSize = false, Height = 30 };
            _sub = new Label { Font = new Font("Segoe UI", 9f), ForeColor = TextDim, AutoSize = false, Height = 18, AutoEllipsis = true };
            _hint = new Label { Font = new Font("Segoe UI", 8f), ForeColor = TextDim, AutoSize = false, Height = 16, AutoEllipsis = true };

            _sep1 = new Panel { Height = 1, BackColor = Border };
            _sep2 = new Panel { Height = 1, BackColor = Border };

            _problemLbl = SectionLabel("Problem");
            _problem = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
                BackColor = Card, ForeColor = TextMain, Font = new Font("Segoe UI", 9f), Height = 24
            };
            BuildProblemList();
            _problem.DropDownWidth = 420;
            _problem.SelectedIndexChanged += (s, e) => { UpdateTargetVisibility(); LayoutAll(); };

            _targetLbl = SectionLabel("Target");
            _target = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
                BackColor = Card, ForeColor = TextMain, Font = new Font("Segoe UI", 9f), Height = 24, Visible = false
            };

            _itemLbl = SectionLabel("Item id");
            _item = new NumericUpDown
            {
                Minimum = 0, Maximum = 65535, BackColor = Card, ForeColor = TextMain,
                BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 9f), Visible = false
            };

            _applyProblem = FlatButton("Apply");
            _applyProblem.Click += (s, e) => ApplyProblem();
            _clearProblem = FlatButton("Clear");
            _clearProblem.Click += (s, e) => ClearProblem();

            _fullLbl = SectionLabel("Fullness");
            _fullness = new NumericUpDown
            {
                Minimum = 0, Maximum = 120, Increment = 10, BackColor = Card, ForeColor = TextMain,
                BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 9f)
            };
            _setFullness = FlatButton("Set");
            _setFullness.Click += (s, e) => ApplyFullness();

            _level = new NumericUpDown
            {
                Minimum = 1, Maximum = 99, BackColor = Card, ForeColor = TextMain,
                BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 9f)
            };
            _setLevel = FlatButton("Set");
            _setLevel.Click += (s, e) => ApplyLevel();

            _lvlLbl = SectionLabel("Happiness level");
            _xpLbl = new Label { ForeColor = TextDim, AutoSize = false, Height = 16, Font = new Font("Segoe UI", 8f) };
            _moneyLbl = SectionLabel("Pocket money");
            _money = new NumericUpDown
            {
                Minimum = 0, Maximum = 99999, Increment = 1000, BackColor = Card, ForeColor = TextMain,
                BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 9f)
            };
            _setMoney = FlatButton("Set");
            _setMoney.Click += (s, e) => ApplyMoney();

            _cpLbl = SectionLabel("Catchphrase");
            _catchphrase = new TextBox
            {
                BackColor = Card, ForeColor = TextMain, BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9f), MaxLength = 16
            };
            _setCp = FlatButton("Set");
            _setCp.Click += (s, e) => ApplyCatchphrase();

            _likesLbl = SectionLabel("Likes");
            _likes = new ComboBox[3];
            for (int i = 0; i < 3; i++)
            {
                _likes[i] = new ComboBox
                {
                    DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
                    BackColor = Card, ForeColor = TextMain, Font = new Font("Segoe UI", 9f),
                    DropDownWidth = 260
                };
                _likes[i].Items.Add("(empty)");
                foreach (var n in Foods.Names) _likes[i].Items.Add(n);
                Controls.Add(_likes[i]);
            }
            _applyLikes = FlatButton("Set likes");
            _applyLikes.Click += (s, e) => ApplyLikes();

            _relationships = FlatButton("Edit relationships");
            _relationships.Click += (s, e) => RelationshipsRequested?.Invoke();

            Controls.AddRange(new Control[]
            {
                _name, _sub, _sep1, _problemLbl, _problem, _targetLbl, _target, _itemLbl, _item,
                _applyProblem, _clearProblem, _sep2, _lvlLbl, _level, _setLevel, _xpLbl,
                _moneyLbl, _money, _setMoney, _cpLbl, _catchphrase, _setCp,
                _fullLbl, _fullness, _setFullness,
                _likesLbl, _applyLikes, _relationships, _hint
            });
        }

        Label SectionLabel(string text)
        {
            return new Label { Text = text, Font = new Font("Segoe UI", 8.75f), ForeColor = TextDim, AutoSize = false, Height = 16 };
        }

        Button FlatButton(string text)
        {
            var b = new Button
            {
                Text = text, Size = new Size(96, 26), FlatStyle = FlatStyle.Flat, BackColor = Card,
                ForeColor = TextMain, Font = new Font("Segoe UI", 9f), UseVisualStyleBackColor = false
            };
            b.FlatAppearance.BorderColor = Border;
            b.FlatAppearance.MouseOverBackColor = Border;
            return b;
        }

        public void ShowMii(SaveFile save, MiiInfo mii)
        {
            _save = save;
            _mii = mii;
            bool has = save != null && mii != null;
            foreach (Control c in Controls) c.Visible = has;
            if (!has)
            {
                _hint.Visible = true;
                _hint.Text = "Pick a window";
                _hint.Location = new Point(18, 24);
                return;
            }

            _name.Text = mii.Name;
            _sub.Text = "Apartment " + mii.Apartment + ", slot " + mii.Slot;

            _problem.Items.Clear();
            _problem.Items.Add("None");
            foreach (var n in Problems.Names) _problem.Items.Add(n);
            // rebuild the row list, adding an explicit entry for an id the picker does not offer
            _problem.Items.Clear();
            _problem.Items.Add("None");
            _ids.Clear();
            for (int i = 0; i < _offered.Count; i++)
            {
                _ids.Add(_offered[i].Key);
                bool isCurrent = mii.HasProblem && _offered[i].Key == mii.ProblemId;
                _problem.Items.Add(ProblemText.Resolve(_offered[i].Value, save, isCurrent ? mii : null));
            }
            int at = mii.HasProblem ? _ids.IndexOf(mii.ProblemId) : -1;
            if (mii.HasProblem && at < 0)
            {
                _problem.Items.Add("Problem 0x" + mii.ProblemId.ToString("X") + " (not editable here)");
                at = _ids.Count;
                _ids.Add(mii.ProblemId);
            }
            _problem.SelectedIndex = mii.HasProblem ? at + 1 : 0;

            _target.Items.Clear();
            _target.Items.Add("None");
            foreach (var other in save.Miis) _target.Items.Add(other.Name + " (" + other.Slot + ")");
            int tIdx = 0;
            if (mii.Target1 != 0xFFFF)
            {
                int i = save.Miis.FindIndex(m => m.Slot == mii.Target1);
                if (i >= 0) tIdx = i + 1;
            }
            _target.SelectedIndex = tIdx;
            _item.Value = mii.Target1 == 0xFFFF ? 0 : mii.Target1;

            int snapped = (int)Math.Round(mii.Fullness / 10.0) * 10;
            for (int i = 0; i < 3; i++)
            {
                ushort favRaw = save.FavouriteRaw(mii.Slot, i);
                int pick = 0;
                if (favRaw != 0xFFFF)
                {
                    string name = save.FoodName(favRaw);
                    int idx = name == null ? -1 : Array.IndexOf(Foods.Names, name);
                    pick = idx >= 0 ? idx + 1 : 0;
                }
                _likes[i].SelectedIndex = pick;
            }
            _level.Value = Math.Min(99, Math.Max(1, mii.Level));
            _xpLbl.Text = "Experience " + mii.Experience;
            _money.Value = Math.Min(99999, Math.Max(0, mii.Money));
            _catchphrase.Text = mii.Catchphrase;
            _fullness.Value = Math.Min(120, Math.Max(0, snapped));

            bool canEdit = save.KnownLayout;
            _applyProblem.Enabled = canEdit;
            _clearProblem.Enabled = canEdit;
            _setFullness.Enabled = canEdit;
            _setLevel.Enabled = canEdit;
            _setMoney.Enabled = canEdit;
            _setCp.Enabled = canEdit;
            _catchphrase.Enabled = canEdit;
            _relationships.Enabled = canEdit;
            _applyLikes.Enabled = canEdit;
            for (int i = 0; i < 3; i++) _likes[i].Enabled = canEdit;
            _hint.Text = !canEdit
                ? "This save is a different size than the verified EUR/USA save, so it opens read-only."
                : (mii.HasProblem ? "Targets are optional for most problems." : "");
            UpdateTargetVisibility();
            LayoutAll();
        }

        readonly List<KeyValuePair<ushort, string>> _offered = new List<KeyValuePair<ushort, string>>();

        void BuildProblemList()
        {
            // The picker only offers problems the app can write completely: ones that need
            // no parameter, plus the ones that take another Mii. Item-parameter problems
            // (food, clothes, hats) are left out on purpose: writing one without a valid
            // item id is what softlocks the game.
            _offered.Clear();
            var allowed = new HashSet<ushort>(SaveEditor.SafePool());
            foreach (var id in SaveEditor.FriendPool()) allowed.Add(id);
            foreach (var id in MiiTargets) allowed.Add(id);
            for (int i = 1; i < Problems.Names.Length; i++)
            {
                ushort id = (ushort)(0x100 + i - 1);
                if (!allowed.Contains(id)) continue;
                // needs two different Miis: the picker can only supply one
                string nm = Problems.Names[i];
                int first = nm.IndexOf("{Mii}", StringComparison.Ordinal);
                if (first >= 0 && nm.IndexOf("{Mii}", first + 5, StringComparison.Ordinal) >= 0) continue;
                _offered.Add(new KeyValuePair<ushort, string>(id, nm));
            }
        }

        ushort SelectedProblemId()
        {
            int idx = _problem.SelectedIndex;
            if (idx <= 0 || idx - 1 >= _ids.Count) return 0;
            return _ids[idx - 1];
        }

        void UpdateTargetVisibility()
        {
            ushort id = SelectedProblemId();
            _targetLbl.Visible = MiiTargets.Contains(id);
            _target.Visible = MiiTargets.Contains(id);
            _itemLbl.Visible = ItemTargets.Contains(id);
            _item.Visible = ItemTargets.Contains(id);
        }

        void LayoutAll()
        {
            int pad = 18;
            int w = Math.Max(120, ClientSize.Width - pad * 2);
            int y = 16;

            _name.SetBounds(pad, y, w, 30); y += 32;
            _sub.SetBounds(pad, y, w, 18); y += 26;
            _sep1.SetBounds(pad, y, w, 1); y += 14;

            _problemLbl.SetBounds(pad, y, w, 16); y += 20;
            _problem.SetBounds(pad, y, w, 24); y += 30;

            if (_target.Visible)
            {
                _targetLbl.SetBounds(pad, y, w, 16); y += 20;
                _target.SetBounds(pad, y, w, 24); y += 30;
            }
            if (_item.Visible)
            {
                _itemLbl.SetBounds(pad, y, w, 16); y += 20;
                _item.SetBounds(pad, y, 110, 24); y += 30;
            }

            _applyProblem.SetBounds(pad, y, 96, 26);
            _clearProblem.SetBounds(pad + 104, y, 96, 26);
            y += 36;

            _sep2.SetBounds(pad, y, w, 1); y += 14;

            _lvlLbl.SetBounds(pad, y, w, 16); y += 20;
            _level.SetBounds(pad, y, 110, 24);
            _setLevel.SetBounds(pad + 118, y, 80, 26);
            y += 30;
            _xpLbl.SetBounds(pad, y, w, 16); y += 22;

            _moneyLbl.SetBounds(pad, y, w, 16); y += 20;
            _money.SetBounds(pad, y, 130, 24);
            _setMoney.SetBounds(pad + 138, y, 80, 26);
            y += 36;

            _cpLbl.SetBounds(pad, y, w, 16); y += 20;
            _catchphrase.SetBounds(pad, y, w - 88, 24);
            _setCp.SetBounds(pad + w - 80, y, 80, 26);
            y += 36;

            _fullLbl.SetBounds(pad, y, w, 16); y += 20;
            _fullness.SetBounds(pad, y, 110, 24);
            _setFullness.SetBounds(pad + 118, y, 80, 26);
            y += 36;

            _likesLbl.SetBounds(pad, y, w, 16); y += 20;
            for (int i = 0; i < 3; i++) { _likes[i].SetBounds(pad, y, w, 24); y += 28; }
            _applyLikes.SetBounds(pad, y, 110, 26); y += 34;

            _relationships.SetBounds(pad, y, 150, 26); y += 34;

            _hint.SetBounds(pad, y, w, 16);
            AutoScrollMinSize = new Size(0, y + 24);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutAll();
        }

        void Report(string message)
        {
            Saved?.Invoke(message);
        }

        void ApplyProblem()
        {
            if (_save == null || _mii == null) return;
            try
            {
                ushort id = SelectedProblemId();
                ushort t1 = 0xFFFF, t2 = 0xFFFF;
                if (id == 0)
                {
                    // nothing to set
                }
                else if (MiiTargets.Contains(id))
                {
                    if (_target.SelectedIndex > 0)
                    {
                        var other = _save.Miis[_target.SelectedIndex - 1];
                        t1 = (ushort)other.Slot;
                    }
                }
                else if (ItemTargets.Contains(id))
                {
                    t1 = (ushort)_item.Value;
                }

                if (MiiTargets.Contains(id) && t1 == 0xFFFF)
                {
                    MessageBox.Show(this,
                        "Pick the other resident for this problem first.\n" +
                        "Writing it without one is what makes the game hang.",
                        "Not allowed", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                if (t1 != 0xFFFF && MiiTargets.Contains(id))
                {
                    string nm = (_problem.SelectedItem as string ?? "").ToLowerInvariant();
                    bool baby = nm.Contains("baby") || nm.Contains("having a child");
                    if (baby)
                    {
                        int a = _save.RelationshipType(_mii.Slot, t1);
                        int b = _save.RelationshipType(t1, _mii.Slot);
                        bool Married(int t) => t == 4 || t == 5 || t == 11;
                        if (!(Married(a) && Married(b)))
                        {
                            MessageBox.Show(this,
                                "A baby prompt needs the two of them to be married first.\n" +
                                "The game goes friends, then lovers, then spouses, then a baby.",
                                "Not allowed", MessageBoxButtons.OK, MessageBoxIcon.Information);
                            return;
                        }
                    }
                }

                string backup = SaveEditor.SetProblem(_save, _mii.Slot, id, t1, t2);
                Report("Saved. Backup: " + System.IO.Path.GetFileName(backup));
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Could not save", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void ClearProblem()
        {
            if (_save == null || _mii == null) return;
            try
            {
                string backup = SaveEditor.SetProblem(_save, _mii.Slot, 0, 0xFFFF, 0xFFFF);
                _problem.SelectedIndex = 0;
                Report("Problem cleared. Backup: " + System.IO.Path.GetFileName(backup));
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Could not save", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void ApplyLikes()
        {
            if (_save == null || _mii == null) return;
            try
            {
                var ids = new ushort[3];
                for (int i = 0; i < 3; i++)
                    ids[i] = _likes[i].SelectedIndex <= 0 ? (ushort)0xFFFF : Foods.RawIds[_likes[i].SelectedIndex - 1];
                string backup = SaveEditor.SetFavourites(_save, _mii.Slot, ids);
                Report("Likes saved. Backup: " + System.IO.Path.GetFileName(backup));
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Could not save", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void ApplyCatchphrase()
        {
            if (_save == null || _mii == null) return;
            try
            {
                string backup = SaveEditor.SetCatchphrase(_save, _mii.Slot, _catchphrase.Text);
                Report("Catchphrase saved. Backup: " + System.IO.Path.GetFileName(backup));
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Could not save", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void ApplyMoney()
        {
            if (_save == null || _mii == null) return;
            try
            {
                string backup = SaveEditor.SetMoney(_save, _mii.Slot, (int)_money.Value);
                Report("Pocket money saved. Backup: " + System.IO.Path.GetFileName(backup));
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Could not save", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void ApplyLevel()
        {
            if (_save == null || _mii == null) return;
            try
            {
                string backup = SaveEditor.SetLevel(_save, _mii.Slot, (int)_level.Value);
                Report("Saved. Backup: " + System.IO.Path.GetFileName(backup));
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Could not save", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void ApplyFullness()
        {
            if (_save == null || _mii == null) return;
            try
            {
                string backup = SaveEditor.SetFullness(_save, _mii.Slot, (int)_fullness.Value);
                Report("Saved. Backup: " + System.IO.Path.GetFileName(backup));
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Could not save", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

    }
}
