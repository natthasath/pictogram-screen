using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace PictogramScreen
{
    class SettingsForm : Form
    {
        const int ColScreen = 0, ColHotkey = 1, ColNote = 2, ColAccent = 3;
        const string NoHotkey = "—";

        readonly List<ScreenDef> screens;
        readonly HashSet<string> unavailable;
        readonly TextBox nameBox = new TextBox();
        readonly TextBox roleBox = new TextBox();
        readonly ComboBox themeBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        readonly ComboBox designBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        readonly CheckBox lockBox = new CheckBox { AutoSize = true, Text = "ล็อก Windows เมื่อปิดหน้าจอพัก (ต้องใส่รหัสผ่านเพื่อกลับเข้าใช้งาน) · Lock Windows on dismiss" };
        readonly CheckBox startBox = new CheckBox { AutoSize = true, Text = "เริ่มพร้อม Windows · Start with Windows" };
        readonly DataGridView grid = new DataGridView();
        readonly PreviewView preview = new PreviewView { Size = new Size(352, 198) };
        readonly ComboBox sizeBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 352, Margin = new Padding(0, 8, 0, 0) };
        readonly List<Size> sizes = new List<Size>();

        public AppSettings Result { get; private set; }

        public SettingsForm(List<ScreenDef> screens, AppSettings current, HashSet<string> unavailable, Task<CoreWebView2Environment> env)
        {
            this.screens = screens;
            this.unavailable = new HashSet<string>(unavailable);
            Text = "ตั้งค่า · Settings — " + Program.AppName;
            Font = new Font("Leelawadee UI", 10f);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1100, 780);
            MinimumSize = new Size(900, 600);
            TopMost = true;

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 3 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            nameBox.Dock = roleBox.Dock = DockStyle.Fill;
            nameBox.Text = current.Name;
            roleBox.Text = current.Role;
            themeBox.Items.AddRange(new object[] { "dark", "light" });
            themeBox.SelectedItem = current.Theme == "light" ? "light" : "dark";
            designBox.Items.AddRange(new object[] { "Pictogram", "Dot Matrix" }); // index 0 = pictogram, 1 = dotmatrix
            designBox.SelectedIndex = current.DotMatrix ? 1 : 0;
            lockBox.Checked = current.LockOnDismiss;
            startBox.Checked = AppSettings.StartWithWindows;

            AddRow(layout, "ชื่อ-นามสกุล · Name", nameBox);
            AddRow(layout, "ตำแหน่ง · หน่วยงาน · Role", roleBox);
            AddRow(layout, "ดีไซน์ · Design", designBox);
            AddRow(layout, "ธีม · Theme", themeBox);
            AddRow(layout, "", lockBox);
            AddRow(layout, "", startBox);

            // Live preview of the selected screen with the settings in this window, beside the rows above.
            var previewBox = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Margin = new Padding(24, 0, 0, 0) };
            previewBox.Controls.Add(new Label { Text = "ตัวอย่าง · Preview", AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(0, 0, 0, 4) });
            previewBox.Controls.Add(preview);
            SetupSizes();
            var saveImage = new Button { Text = "บันทึกรูป · Save image…", AutoSize = true, Margin = new Padding(0, 6, 0, 0) };
            saveImage.Click += async delegate
            {
                saveImage.Enabled = false;
                try { await SaveImage(); }
                finally { saveImage.Enabled = true; }
            };
            previewBox.Controls.Add(sizeBox);
            previewBox.Controls.Add(saveImage);
            layout.Controls.Add(previewBox, 2, 0);
            layout.SetRowSpan(previewBox, layout.RowCount);

            var hint = new Label
            {
                AutoSize = true,
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(0, 14, 0, 6),
                Text = "คีย์ลัด: เลือกช่องแล้วกดปุ่มที่ต้องการ (ต้องมี Ctrl หรือ Alt), กด Delete เพื่อยกเลิก · สี: ดับเบิลคลิกเพื่อเลือก\n"
                     + "Hotkey: select the cell and press the combination (needs Ctrl or Alt), Delete to clear · Accent: double-click to pick.\n"
                     + "ช่องสีแดง = ถูกโปรแกรมอื่นใช้อยู่ ให้เปลี่ยนเป็นปุ่มอื่น · Red = taken by another program, pick another.",
            };
            layout.Controls.Add(hint, 0, layout.RowCount);
            layout.SetColumnSpan(hint, 3);
            layout.RowCount++;

            SetupGrid(current);
            layout.Controls.Add(grid, 0, layout.RowCount);
            layout.SetColumnSpan(grid, 3);
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowCount++;

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Margin = new Padding(0, 12, 0, 0) };
            var ok = new Button { Text = "บันทึก · Save", AutoSize = true, MinimumSize = new Size(120, 40) };
            var cancel = new Button { Text = "ยกเลิก · Cancel", AutoSize = true, MinimumSize = new Size(120, 40), DialogResult = DialogResult.Cancel };
            var reset = new Button { Text = "คืนค่าเริ่มต้นทุกหน้าจอ · Reset screens", AutoSize = true, MinimumSize = new Size(120, 40) };
            ok.Click += delegate { Save(); };
            var resetWho = new Button { Text = "คืนค่าชื่อ · ตำแหน่ง · Reset name & role", AutoSize = true, MinimumSize = new Size(120, 40) };
            reset.Click += delegate { FillGrid(new AppSettings()); };
            resetWho.Click += delegate
            {
                var defaults = new AppSettings();
                nameBox.Text = defaults.Name;
                roleBox.Text = defaults.Role;
            };
            buttons.Controls.AddRange(new Control[] { ok, cancel, reset, resetWho });
            layout.Controls.Add(buttons, 0, layout.RowCount);
            layout.SetColumnSpan(buttons, 3);
            layout.RowCount++;

            Controls.Add(layout);
            AcceptButton = ok;
            CancelButton = cancel;

            designBox.SelectedIndexChanged += delegate { UpdatePreview(); };
            themeBox.SelectedIndexChanged += delegate { UpdatePreview(); };
            nameBox.TextChanged += delegate { UpdatePreview(); };
            roleBox.TextChanged += delegate { UpdatePreview(); };
            grid.CurrentCellChanged += delegate { UpdatePreview(); };
            grid.CellValueChanged += delegate { UpdatePreview(); };
            preview.Init(env);
            UpdatePreview();
        }

        // Shows the screen of the selected grid row, as it would look with the values in this window.
        void UpdatePreview()
        {
            if (grid.Rows.Count == 0) return;
            int i = grid.CurrentCell != null ? grid.CurrentCell.RowIndex : 0;
            var s = screens[i];
            var row = grid.Rows[i];
            var accent = (string)row.Cells[ColAccent].Value;
            bool light = (string)themeBox.SelectedItem == "light";
            bool dotMatrix = designBox.SelectedIndex == 1;
            preview.ShowScreen(
                TrayApp.Payload(s.Id, nameBox.Text.Trim(), roleBox.Text.Trim(), light, dotMatrix,
                    (string)row.Cells[ColNote].Value ?? "",
                    string.Equals(accent, s.Accent, StringComparison.OrdinalIgnoreCase) ? null : accent),
                TrayApp.Background(light, dotMatrix));
        }

        // Image sizes for "Save image": this monitor in real pixels first, then common 16:9 sizes.
        void SetupSizes()
        {
            var b = Screen.FromPoint(Cursor.Position).Bounds;
            sizes.Add(new Size(b.Width, b.Height));
            sizeBox.Items.Add("หน้าจอนี้ · This screen " + b.Width + " × " + b.Height);
            foreach (var s in new[] { new Size(1920, 1080), new Size(2560, 1440), new Size(3840, 2160) })
            {
                if (s == sizes[0]) continue;
                sizes.Add(s);
                sizeBox.Items.Add(s.Width + " × " + s.Height + (s.Width == 1920 ? " Full HD" : s.Width == 2560 ? " QHD" : " 4K"));
            }
            sizeBox.SelectedIndex = 0;
        }

        async Task SaveImage()
        {
            if (!preview.Ready || grid.Rows.Count == 0) return;
            var size = sizes[sizeBox.SelectedIndex];
            var s = screens[grid.CurrentCell != null ? grid.CurrentCell.RowIndex : 0];
            using (var dlg = new SaveFileDialog
            {
                Filter = "PNG (*.png)|*.png",
                FileName = s.Id + "-" + (designBox.SelectedIndex == 1 ? "dotmatrix" : "pictogram") + "-" + size.Width + "x" + size.Height + ".png",
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    File.WriteAllBytes(dlg.FileName, await preview.CaptureAsync(size.Width, size.Height));
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "บันทึกรูปไม่สำเร็จ · Could not save the image.\n\n" + ex.Message,
                        Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        static void AddRow(TableLayoutPanel layout, string label, Control control)
        {
            layout.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 16, 6) }, 0, layout.RowCount);
            layout.Controls.Add(control, 1, layout.RowCount);
            layout.RowCount++;
        }

        void SetupGrid(AppSettings current)
        {
            grid.Dock = DockStyle.Fill;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.RowHeadersVisible = false;
            grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
            grid.MultiSelect = false;
            grid.BackgroundColor = SystemColors.Window;
            grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            grid.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;

            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "หน้าจอ · Screen", ReadOnly = true, AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "คีย์ลัด · Hotkey", ReadOnly = true, Width = 170 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ข้อความ · Note", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "สี · Accent", ReadOnly = true, Width = 100 });

            grid.KeyDown += OnGridKeyDown;
            grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0 && e.ColumnIndex == ColAccent) PickAccent(e.RowIndex); };
            FillGrid(current);
        }

        void FillGrid(AppSettings source)
        {
            grid.Rows.Clear();
            foreach (var s in screens)
            {
                var hk = source.HotkeyFor(s);
                int i = grid.Rows.Add(s.Label, hk.Length > 0 ? hk : NoHotkey, source.NoteFor(s), "");
                SetHotkey(grid.Rows[i].Cells[ColHotkey], hk.Length > 0 ? hk : NoHotkey);
                SetAccent(i, source.AccentFor(s));
            }
        }

        void SetHotkey(DataGridViewCell cell, string text)
        {
            cell.Value = text;
            bool taken = unavailable.Contains(text);
            cell.Style.BackColor = taken ? Color.FromArgb(0xFD, 0xE2, 0xE2) : Color.Empty;
            cell.Style.ForeColor = cell.Style.SelectionForeColor = taken ? Color.FromArgb(0xB4, 0x23, 0x18) : Color.Empty;
            cell.ToolTipText = taken ? "ถูกโปรแกรมอื่นใช้อยู่ · Taken by another program" : "";
        }

        void SetAccent(int row, string hex)
        {
            var cell = grid.Rows[row].Cells[ColAccent];
            cell.Value = hex;
            var c = ColorTranslator.FromHtml(hex);
            cell.Style.BackColor = c;
            cell.Style.SelectionBackColor = c;
            cell.Style.ForeColor = cell.Style.SelectionForeColor = Color.White;
        }

        void PickAccent(int row)
        {
            using (var dlg = new ColorDialog { FullOpen = true, Color = ColorTranslator.FromHtml((string)grid.Rows[row].Cells[ColAccent].Value) })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    SetAccent(row, string.Format("#{0:X2}{1:X2}{2:X2}", dlg.Color.R, dlg.Color.G, dlg.Color.B));
            }
        }

        void OnGridKeyDown(object sender, KeyEventArgs e)
        {
            var cell = grid.CurrentCell;
            if (cell == null) return;

            if (cell.ColumnIndex == ColAccent && e.KeyCode == Keys.Enter)
            {
                PickAccent(cell.RowIndex);
                e.Handled = e.SuppressKeyPress = true;
                return;
            }
            if (cell.ColumnIndex != ColHotkey) return;

            if (e.Modifiers == Keys.None && (e.KeyCode == Keys.Delete || e.KeyCode == Keys.Back))
            {
                SetHotkey(cell, NoHotkey);
                e.Handled = e.SuppressKeyPress = true;
            }
            else if (Hotkeys.IsValid(e.KeyData))
            {
                // Check the new combination now, so a taken one shows red before saving.
                var text = Hotkeys.Format(e.KeyData);
                using (var probe = new Hotkeys())
                {
                    if (probe.Register(text, "probe")) unavailable.Remove(text);
                    else unavailable.Add(text);
                }
                SetHotkey(cell, text);
                e.Handled = e.SuppressKeyPress = true;
            }
        }

        void Save()
        {
            var result = new AppSettings
            {
                Name = nameBox.Text.Trim(),
                Role = roleBox.Text.Trim(),
                Theme = (string)themeBox.SelectedItem,
                Design = designBox.SelectedIndex == 1 ? "dotmatrix" : "pictogram",
                LockOnDismiss = lockBox.Checked,
            };

            var used = new Dictionary<string, string>();
            for (int i = 0; i < screens.Count; i++)
            {
                var s = screens[i];
                var row = grid.Rows[i];
                var hk = (string)row.Cells[ColHotkey].Value;
                if (hk == NoHotkey) hk = "";
                if (hk.Length > 0)
                {
                    string other;
                    if (used.TryGetValue(hk, out other))
                    {
                        MessageBox.Show(this, "คีย์ลัด " + hk + " ซ้ำกัน:\n" + other + "\n" + s.Label + "\n\nDuplicate hotkey.",
                            Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        grid.CurrentCell = row.Cells[ColHotkey];
                        return;
                    }
                    used[hk] = s.Label;
                }

                var note = (string)row.Cells[ColNote].Value ?? "";
                var accent = (string)row.Cells[ColAccent].Value;
                var pref = new ScreenPref
                {
                    Hotkey = hk == s.DefaultHotkey ? null : hk,
                    Note = note == s.Note ? null : note,
                    Accent = string.Equals(accent, s.Accent, StringComparison.OrdinalIgnoreCase) ? null : accent,
                };
                if (pref.Hotkey != null || pref.Note != null || pref.Accent != null) result.Screens[s.Id] = pref;
            }

            try
            {
                AppSettings.StartWithWindows = startBox.Checked;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            Result = result;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
