// Hlavní okno aplikace Duplicity.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace Duplicity
{
    static class Theme
    {
        public static readonly Color Accent      = Color.FromArgb(0, 103, 192);
        public static readonly Color AccentDark  = Color.FromArgb(0, 84, 160);
        public static readonly Color AccentLight = Color.FromArgb(232, 242, 252);
        public static readonly Color Bg          = Color.FromArgb(243, 243, 243);
        public static readonly Color Text        = Color.FromArgb(32, 32, 32);
        public static readonly Color Muted       = Color.FromArgb(100, 100, 100);
        public static readonly Color Border      = Color.FromArgb(214, 214, 214);
        public static readonly Color Danger      = Color.FromArgb(196, 43, 28);
        public static readonly Color Ok          = Color.FromArgb(16, 124, 16);
        public static readonly Color GroupAlt    = Color.FromArgb(244, 248, 253);
        public static readonly Color Marked      = Color.FromArgb(164, 38, 44);
        public static readonly Color Renamed     = Color.FromArgb(0, 90, 158);

        public static Font UI(float size, FontStyle style = FontStyle.Regular) { return new Font("Segoe UI", size, style); }
        public static Font Semi(float size) { return new Font("Segoe UI Semibold", size); }

        public enum Kind { Normal, Primary, Danger }

        public static Button MakeButton(string text, Kind kind = Kind.Normal)
        {
            var b = new Button
            {
                Text = text, AutoSize = true, FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false,
                MinimumSize = new Size(0, 32), Padding = new Padding(8, 0, 8, 0), Margin = new Padding(0, 0, 6, 6),
                Cursor = Cursors.Hand, BackColor = Color.White, ForeColor = Text
            };
            b.FlatAppearance.BorderColor = Border;
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(240, 240, 240);
            b.FlatAppearance.MouseDownBackColor = Color.FromArgb(225, 225, 225);
            if (kind == Kind.Primary)
            {
                b.BackColor = Accent; b.ForeColor = Color.White; b.Font = Semi(10f);
                b.FlatAppearance.BorderSize = 0;
                b.FlatAppearance.MouseOverBackColor = AccentDark;
                b.FlatAppearance.MouseDownBackColor = AccentDark;
                b.EnabledChanged += (s, e) => b.BackColor = b.Enabled ? Accent : Color.FromArgb(200, 200, 200);
            }
            else
            {
                if (kind == Kind.Danger)
                {
                    b.ForeColor = Danger;
                    b.FlatAppearance.BorderColor = Color.FromArgb(230, 170, 165);
                    b.FlatAppearance.MouseOverBackColor = Color.FromArgb(253, 240, 239);
                }
                // neaktivní tlačítko: šedý text, světlý okraj i pozadí, aby bylo jasné, že teď nejde použít
                Color fore = b.ForeColor, border = b.FlatAppearance.BorderColor;
                b.EnabledChanged += (s, e) =>
                {
                    b.ForeColor = b.Enabled ? fore : Color.FromArgb(170, 170, 170);
                    b.BackColor = b.Enabled ? Color.White : Color.FromArgb(247, 247, 247);
                    b.FlatAppearance.BorderColor = b.Enabled ? border : Color.FromArgb(230, 230, 230);
                    b.Cursor = b.Enabled ? Cursors.Hand : Cursors.Default;
                };
            }
            return b;
        }

        public static Label MakeLabel(string text, Color? color = null, Font font = null)
        {
            var l = new Label { Text = text, AutoSize = true, ForeColor = color ?? Text, Margin = new Padding(0, 0, 0, 4) };
            if (font != null) l.Font = font;
            return l;
        }
    }

    sealed class RowTag
    {
        public readonly DupGroup Group;
        public readonly FileInfo File;
        public RowTag(DupGroup g, FileInfo f) { Group = g; File = f; }
    }

    public sealed class MainForm : Form
    {
        // levý panel
        ListView lvDirs;
        Button btnAddDir, btnAddNet, btnAddDrives, btnRemove, btnScan, btnStop;
        CheckBox chkDate, chkSystem;
        NumericUpDown numMin;
        TextBox txtExclude;
        Panel leftPanel;
        // výsledky
        Label cardGroups, cardOlder, cardWaste, cardMarked;
        Button btnMarkOlder, btnMarkFolder, btnMarkNone, btnDelete, btnRename, btnOpen, btnExport, btnErrors;
        FlowLayoutPanel actionBar;
        DataGridView grid;
        Label lblEmpty;
        // stav
        ProgressBar progress;
        Label lblStatus;
        readonly ToolTip tips = new ToolTip { AutoPopDelay = 15000 };

        List<DupGroup> groups = new List<DupGroup>();
        List<string> lastErrors = new List<string>();
        readonly Dictionary<string, string> renamed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        Scanner scanner;
        bool busy, suppressMarks, autoScan;

        public MainForm(string[] args)
        {
            Text = "Duplicity – hledání duplicitních souborů";
            Font = Theme.UI(9f);
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(1280, 800);
            MinimumSize = new Size(1000, 620);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Bg;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            SuspendLayout();
            var main = BuildMain();
            var left = BuildLeft();
            var status = BuildStatus();
            var header = BuildHeader();
            // poslední přidaný se ukotví jako první (nejvíc na kraji)
            Controls.Add(main);
            Controls.Add(left);
            Controls.Add(status);
            Controls.Add(header);
            ResumeLayout(true);

            foreach (var a in args)
            {
                if (a.Equals("/scan", StringComparison.OrdinalIgnoreCase)) autoScan = true;
                else if (Directory.Exists(a)) AddDir(a);
            }
            Shown += (s, e) => { if (autoScan && lvDirs.Items.Count > 0) StartScan(); };
            FormClosing += (s, e) => { if (scanner != null) scanner.RequestCancel(); };
            UpdateCards();
        }

        // ------------------------------------------------------------------ sestavení UI

        Control BuildHeader()
        {
            var p = new Panel { Dock = DockStyle.Top, Height = 74, BackColor = Theme.Accent };
            p.Controls.Add(new Label
            {
                Text = "Hledání duplicitních souborů", Font = Theme.Semi(17f), ForeColor = Color.White,
                AutoSize = true, Location = new Point(18, 9)
            });
            p.Controls.Add(new Label
            {
                Text = "Porovnává velikost, obsah souborů (SHA-256) a volitelně i datum – na místních discích, síťových discích i v síti.",
                ForeColor = Color.FromArgb(215, 232, 250), AutoSize = true, Location = new Point(21, 46)
            });
            return p;
        }

        static Label StepTitle(string number, string text)
        {
            return new Label
            {
                Text = number + "   " + text, Font = Theme.Semi(12f), ForeColor = Theme.Accent,
                AutoSize = true, Margin = new Padding(0, 4, 0, 6)
            };
        }

        Control BuildLeft()
        {
            leftPanel = new Panel { Dock = DockStyle.Left, Width = 390, BackColor = Color.White, Padding = new Padding(18, 14, 18, 14) };
            var line = new Panel { Dock = DockStyle.Right, Width = 1, BackColor = Theme.Border };

            // 1 – kde hledat
            var hint1 = Theme.MakeLabel("Místní disky, síťové disky (Z:\\) i síťové cesty (\\\\server\\sdílení). Složky sem můžete přetáhnout z Průzkumníka.", Theme.Muted);
            hint1.MaximumSize = new Size(350, 0);

            lvDirs = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable,
                AllowDrop = true, HideSelection = false, BorderStyle = BorderStyle.FixedSingle, MinimumSize = new Size(0, 120)
            };
            lvDirs.Columns.Add("Umístění", 235);
            lvDirs.Columns.Add("Typ", 100);
            lvDirs.KeyDown += (s, e) => { if (e.KeyCode == Keys.Delete) RemoveSelectedDirs(); };
            lvDirs.DragEnter += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            lvDirs.DragDrop += (s, e) =>
            {
                foreach (var p in (string[])e.Data.GetData(DataFormats.FileDrop))
                    if (Directory.Exists(p)) AddDir(p);
            };
            lvDirs.Resize += (s, e) => { lvDirs.Columns[0].Width = Math.Max(120, lvDirs.ClientSize.Width - lvDirs.Columns[1].Width - 4); };

            var dirButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(0, 8, 0, 4) };
            btnAddDir    = Theme.MakeButton("+ Složka…");
            btnAddNet    = Theme.MakeButton("+ Síťová cesta…");
            btnAddDrives = Theme.MakeButton("+ Všechny disky");
            btnRemove    = Theme.MakeButton("Odebrat");
            dirButtons.Controls.AddRange(new Control[] { btnAddDir, btnAddNet, btnAddDrives, btnRemove });
            tips.SetToolTip(btnAddDir, "Vyberte jednu nebo více složek – i ze sítě (položka Síť v levém panelu).");
            tips.SetToolTip(btnAddNet, "Zadejte cestu jako \\\\NAS\\Fotky. Pokud je potřeba, přihlásíte se jménem a heslem.");
            tips.SetToolTip(btnAddDrives, "Přidá všechny připojené místní, výměnné a namapované síťové disky.");
            btnAddDir.Click += (s, e) => PickFolders();
            btnAddNet.Click += (s, e) => AddNetworkPath();
            btnAddDrives.Click += (s, e) => AddAllDrives();
            btnRemove.Click += (s, e) => RemoveSelectedDirs();

            // 2 – jak porovnávat
            var opts = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
            var chkSize = new CheckBox { Text = "Stejná velikost", Checked = true, Enabled = false, AutoSize = true };
            var chkContent = new CheckBox { Text = "Stejný obsah (kontrolní součet SHA-256)", Checked = true, Enabled = false, AutoSize = true };
            chkDate = new CheckBox { Text = "Stejné datum změny", AutoSize = true, Cursor = Cursors.Hand };
            var hintDate = Theme.MakeLabel("Vypnuto (doporučeno): najde i kopie s jiným datem, takže lze určit, která je starší.", Theme.Muted);
            hintDate.MaximumSize = new Size(350, 0);
            hintDate.Margin = new Padding(18, 0, 0, 10);

            var sizeRow = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 0, 0, 6) };
            numMin = new NumericUpDown { Minimum = 0, Maximum = 100000000, Value = 1, Width = 80, ThousandsSeparator = true };
            sizeRow.Controls.Add(new Label { Text = "Ignorovat soubory menší než", AutoSize = true, Margin = new Padding(0, 6, 4, 0) });
            sizeRow.Controls.Add(numMin);
            sizeRow.Controls.Add(new Label { Text = "kB", AutoSize = true, Margin = new Padding(4, 6, 0, 0) });

            chkSystem = new CheckBox { Text = "Přeskočit systémové složky (doporučeno)", Checked = true, AutoSize = true, Cursor = Cursors.Hand, Margin = new Padding(3, 6, 3, 0) };
            var hintSystem = Theme.MakeLabel("Windows, Program Files, ProgramData, AppData – duplicity v nich jsou záměrné.", Theme.Muted);
            hintSystem.MaximumSize = new Size(350, 0);
            hintSystem.Margin = new Padding(18, 0, 0, 10);
            chkSystem.CheckedChanged += (s, e) =>
            {
                if (!chkSystem.Checked && !Ask("Opravdu prohledávat i systémové složky?\n\nDuplicity ve složkách Windows a programů jsou běžné a záměrné. " +
                                               "Jejich smazání nebo přejmenování může poškodit programy nebo samotné Windows.", MessageBoxIcon.Warning))
                    chkSystem.Checked = true;
            };

            txtExclude = new TextBox { Width = 350, Text = "Thumbs.db; desktop.ini; *.tmp; ~$*" };
            tips.SetToolTip(txtExclude, "Masky názvů souborů oddělené středníkem, např. *.tmp; *.log");
            opts.Controls.AddRange(new Control[]
            {
                chkSize, chkContent, chkDate, hintDate, chkSystem, hintSystem, sizeRow,
                Theme.MakeLabel("Vynechat soubory (masky oddělené středníkem):", Theme.Muted), txtExclude
            });

            // tlačítko hledat – pevná výška, dole v panelu
            var scanRow = new Panel { Dock = DockStyle.Bottom, Height = 58, Padding = new Padding(0, 14, 0, 2) };
            btnScan = Theme.MakeButton("Hledat duplicity", Theme.Kind.Primary);
            btnScan.AutoSize = false;
            btnScan.Dock = DockStyle.Fill;
            btnScan.Margin = new Padding(0);
            btnStop = Theme.MakeButton("Zastavit");
            btnStop.AutoSize = false;
            btnStop.Dock = DockStyle.Right;
            btnStop.Width = 100;
            btnStop.Enabled = false;
            btnScan.Click += (s, e) => StartScan();
            btnStop.Click += (s, e) => { if (scanner != null) { scanner.RequestCancel(); lblStatus.Text = "Zastavuji…"; } };
            scanRow.Controls.Add(btnScan);
            scanRow.Controls.Add(new Panel { Dock = DockStyle.Right, Width = 8 });
            scanRow.Controls.Add(btnStop);

            var title1 = StepTitle("1", "Kde hledat");
            title1.Dock = DockStyle.Top;
            hint1.Dock = DockStyle.Top;
            hint1.Padding = new Padding(0, 0, 0, 6);
            var title2 = StepTitle("2", "Jak porovnávat");
            title2.Dock = DockStyle.Bottom;
            title2.Padding = new Padding(0, 10, 0, 6);

            // ukotvení: poslední přidaný je nejvíc na kraji; seznam složek vyplní zbylé místo
            leftPanel.Controls.Add(lvDirs);
            leftPanel.Controls.Add(hint1);
            leftPanel.Controls.Add(title1);
            leftPanel.Controls.Add(dirButtons);
            leftPanel.Controls.Add(title2);
            leftPanel.Controls.Add(opts);
            leftPanel.Controls.Add(scanRow);
            leftPanel.Controls.Add(line);
            return leftPanel;
        }

        Label Card(FlowLayoutPanel host, string caption, Color valueColor)
        {
            var p = new Panel { Size = new Size(190, 72), BackColor = Color.White, Margin = new Padding(0, 0, 12, 0) };
            var v = new Label { Text = "–", Font = Theme.Semi(18f), ForeColor = valueColor, AutoSize = true, Location = new Point(14, 6) };
            var c = new Label { Text = caption, ForeColor = Theme.Muted, AutoSize = true, Location = new Point(16, 44) };
            p.Controls.Add(v);
            p.Controls.Add(c);
            host.Controls.Add(p);
            return v;
        }

        static Label BarLabel(string text)
        {
            return new Label { Text = text, AutoSize = true, ForeColor = Theme.Muted, Margin = new Padding(6, 9, 4, 0) };
        }

        Control BuildMain()
        {
            var main = new Panel { Dock = DockStyle.Fill, Padding = new Padding(18, 16, 18, 12), BackColor = Theme.Bg };

            var title = StepTitle("3", "Výsledky");
            title.Dock = DockStyle.Top;

            var cards = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Margin = new Padding(0) };
            cardGroups = Card(cards, "skupin duplicit", Theme.Text);
            cardOlder  = Card(cards, "starších kopií", Theme.Text);
            cardWaste  = Card(cards, "lze uvolnit", Theme.Accent);
            cardMarked = Card(cards, "označeno", Theme.Marked);

            actionBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, BackColor = Color.White, Padding = new Padding(8, 8, 8, 2) };
            btnMarkOlder  = Theme.MakeButton("Starší kopie");
            btnMarkFolder = Theme.MakeButton("Vše ve složce vybraného");
            btnMarkNone   = Theme.MakeButton("Nic");
            btnDelete     = Theme.MakeButton("Smazat…", Theme.Kind.Danger);
            btnRename     = Theme.MakeButton("Přejmenovat – přidat číslo…");
            btnOpen       = Theme.MakeButton("Otevřít umístění");
            btnExport     = Theme.MakeButton("Export CSV…");
            btnErrors     = Theme.MakeButton("Nepřístupné (0)");
            actionBar.Controls.AddRange(new Control[]
            {
                BarLabel("Označit:"), btnMarkOlder, btnMarkFolder, btnMarkNone,
                BarLabel("     Označené:"), btnDelete, btnRename,
                BarLabel("     "), btnOpen, btnExport, btnErrors
            });
            tips.SetToolTip(btnMarkOlder, "V každé skupině označí všechny soubory kromě nejnovějšího.");
            tips.SetToolTip(btnMarkFolder, "Označí všechny duplicity ve stejné složce jako vybraný řádek.");
            tips.SetToolTip(btnDelete, "Místní soubory přesune do Koše, soubory na síti smaže trvale.");
            tips.SetToolTip(btnRename, "Přidá k názvu číslo duplicity, např. foto (duplicita 1).jpg.");
            tips.SetToolTip(btnErrors, "Soubory a složky, které nešlo přečíst (např. chybí oprávnění).");
            btnMarkOlder.Click  += (s, e) => SetMarks(t => t.File != t.Group.Newest);
            btnMarkNone.Click   += (s, e) => SetMarks(t => false);
            btnMarkFolder.Click += (s, e) => MarkFolder();
            btnDelete.Click     += (s, e) => RunAction(true, false);
            btnRename.Click     += (s, e) => RunAction(false, false);
            btnOpen.Click       += (s, e) => { var t = SelectedTag(); if (t != null) OpenLocation(t.File.FullName); };
            btnExport.Click     += (s, e) => ExportCsv();
            btnErrors.Click     += (s, e) => ShowErrors();

            var gridHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
            BuildGrid();
            lblEmpty = new Label
            {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Theme.Muted, Font = Theme.UI(11f),
                Text = "Zatím žádné výsledky.\n\nVlevo vyberte, kde hledat, a klikněte na „Hledat duplicity“."
            };
            gridHost.Controls.Add(grid);
            gridHost.Controls.Add(lblEmpty);

            main.Controls.Add(gridHost);
            main.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Theme.Border });
            main.Controls.Add(actionBar);
            main.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 12 });
            main.Controls.Add(cards);
            main.Controls.Add(title);
            return main;
        }

        void BuildGrid()
        {
            grid = new DataGridView
            {
                Dock = DockStyle.Fill, Visible = false, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = true, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None, CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = Color.FromArgb(236, 236, 236), EnableHeadersVisualStyles = false,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = 34, ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None
            };
            grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(249, 249, 249);
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(249, 249, 249);
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
            grid.ColumnHeadersDefaultCellStyle.Font = Theme.Semi(9f);
            grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(4, 0, 0, 0);
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(204, 228, 247);
            grid.DefaultCellStyle.SelectionForeColor = Theme.Text;
            grid.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            grid.RowTemplate.Height = 28;
            typeof(DataGridView).GetProperty("DoubleBuffered", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(grid, true, null);

            grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "", FillWeight = 4, MinimumWidth = 34 });
            string[] heads = { "Skupina", "Název", "Složka", "Velikost", "Změněno", "Stav" };
            int[] weights = { 6, 24, 38, 9, 12, 17 };
            for (int i = 0; i < heads.Length; i++)
                grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = heads[i], FillWeight = weights[i], ReadOnly = true });
            grid.Columns[4].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            foreach (DataGridViewColumn c in grid.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;

            grid.CurrentCellDirtyStateChanged += (s, e) => { if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            grid.CellValueChanged += (s, e) => { if (e.ColumnIndex == 0 && e.RowIndex >= 0 && !suppressMarks) UpdateMarks(); };
            grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0 && e.ColumnIndex != 0) OpenLocation(((RowTag)grid.Rows[e.RowIndex].Tag).File.FullName); };
            grid.CellMouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Right && e.RowIndex >= 0 && !grid.Rows[e.RowIndex].Selected)
                {
                    grid.ClearSelection();
                    grid.Rows[e.RowIndex].Selected = true;
                    grid.CurrentCell = grid.Rows[e.RowIndex].Cells[1];
                }
            };
            grid.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Space || grid.SelectedRows.Count == 0) return;
                // mezerník přepne označení všech vybraných řádků
                bool val = !(grid.SelectedRows[0].Cells[0].Value is bool && (bool)grid.SelectedRows[0].Cells[0].Value);
                suppressMarks = true;
                foreach (DataGridViewRow r in grid.SelectedRows) r.Cells[0].Value = val;
                suppressMarks = false;
                UpdateMarks();
                e.Handled = true;
                e.SuppressKeyPress = true;
            };

            var menu = new ContextMenuStrip();
            menu.Items.Add("Otevřít soubor", null, (s, e) =>
            {
                var t = SelectedTag();
                if (t != null) try { System.Diagnostics.Process.Start(t.File.FullName); } catch (Exception ex) { Error(ex.Message); }
            });
            menu.Items.Add("Otevřít umístění", null, (s, e) => { var t = SelectedTag(); if (t != null) OpenLocation(t.File.FullName); });
            menu.Items.Add("Kopírovat cestu", null, (s, e) => { var t = SelectedTag(); if (t != null) Clipboard.SetText(t.File.FullName); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Označit / odznačit vybrané (mezerník)", null, (s, e) => grid.Focus());
            grid.ContextMenuStrip = menu;
        }

        Control BuildStatus()
        {
            var p = new Panel { Dock = DockStyle.Bottom, Height = 34, BackColor = Color.White, Padding = new Padding(18, 7, 18, 7) };
            progress = new ProgressBar { Dock = DockStyle.Right, Width = 260, MarqueeAnimationSpeed = 30 };
            lblStatus = new Label { Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Muted, Text = "Připraveno." };
            p.Controls.Add(lblStatus);
            p.Controls.Add(progress);
            p.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Theme.Border });
            return p;
        }

        // ------------------------------------------------------------------ kde hledat

        void AddDir(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            path = path.Trim();
            if (path.Length > 3) path = path.TrimEnd('\\');
            foreach (ListViewItem i in lvDirs.Items) if (string.Equals(i.Text, path, StringComparison.OrdinalIgnoreCase)) return;
            var item = new ListViewItem(new[] { path, FileOps.LocationType(path) });
            if (FileOps.IsNetwork(path)) item.ForeColor = Theme.Renamed;
            lvDirs.Items.Add(item);
        }

        void PickFolders()
        {
            List<string> picked = null;
            try { picked = FolderPicker.Pick(this, "Vyberte složky, ve kterých se mají hledat duplicity"); }
            catch
            {
                using (var d = new FolderBrowserDialog { Description = "Vyberte složku (síťová umístění najdete pod položkou Síť).", ShowNewFolderButton = false })
                    if (d.ShowDialog(this) == DialogResult.OK) picked = new List<string> { d.SelectedPath };
            }
            if (picked != null) foreach (var p in picked) AddDir(p);
        }

        void AddNetworkPath()
        {
            using (var d = new NetPathDialog())
                if (d.ShowDialog(this) == DialogResult.OK) AddDir(d.ResultPath);
        }

        void AddAllDrives()
        {
            Cursor = Cursors.WaitCursor;
            int added = 0, before = lvDirs.Items.Count;
            foreach (var d in DriveInfo.GetDrives())
            {
                try
                {
                    if ((d.DriveType == DriveType.Fixed || d.DriveType == DriveType.Network || d.DriveType == DriveType.Removable) && d.IsReady)
                        AddDir(d.RootDirectory.FullName);
                }
                catch { }
            }
            added = lvDirs.Items.Count - before;
            Cursor = Cursors.Default;
            lblStatus.Text = added > 0
                ? "Přidáno disků: " + added + ". Namapované síťové disky jsou vidět jen při spuštění bez práv správce."
                : "Žádné další disky nebyly nalezeny.";
        }

        void RemoveSelectedDirs()
        {
            foreach (ListViewItem i in lvDirs.SelectedItems.Cast<ListViewItem>().ToList()) lvDirs.Items.Remove(i);
        }

        // ------------------------------------------------------------------ hledání

        void SetBusy(bool b)
        {
            busy = b;
            foreach (Control c in new Control[] { lvDirs, btnAddDir, btnAddNet, btnAddDrives, btnRemove, chkDate, chkSystem, numMin, txtExclude, btnScan }) c.Enabled = !b;
            btnStop.Enabled = b;
            actionBar.Enabled = !b;
            UseWaitCursor = false;
            Cursor = b ? Cursors.AppStarting : Cursors.Default;
            if (b) { progress.Style = ProgressBarStyle.Marquee; }
        }

        void StartScan()
        {
            if (busy) return;
            if (lvDirs.Items.Count == 0)
            {
                Info("Nejdřív přidejte, kde se má hledat – složku, disk nebo síťovou cestu.");
                return;
            }
            var opt = new ScanOptions
            {
                Roots = lvDirs.Items.Cast<ListViewItem>().Select(i => i.Text).ToList(),
                MinSize = (long)numMin.Value * 1024,
                Exclude = txtExclude.Text.Split(';', ','),
                SameDate = chkDate.Checked,
                SkipSystem = chkSystem.Checked
            };

            groups = new List<DupGroup>();
            renamed.Clear();
            FillGrid();
            lblEmpty.Text = "Hledám duplicity…\n\nU síťových disků to může chvíli trvat.";
            SetBusy(true);

            scanner = new Scanner();
            scanner.Progress += (text, pct) =>
            {
                try { BeginInvoke((Action)(() => ShowProgress(text, pct))); } catch { }
            };
            var s = scanner;
            var th = new Thread(() =>
            {
                ScanResult r = null; Exception err = null;
                try { r = s.Run(opt); } catch (Exception ex) { err = ex; }
                try { BeginInvoke((Action)(() => ScanFinished(r, err))); } catch { }
            });
            th.IsBackground = true;
            th.Start();
        }

        void ShowProgress(string text, int pct)
        {
            if (!busy) return;
            lblStatus.Text = text;
            if (pct < 0) { if (progress.Style != ProgressBarStyle.Marquee) progress.Style = ProgressBarStyle.Marquee; }
            else
            {
                if (progress.Style != ProgressBarStyle.Continuous) progress.Style = ProgressBarStyle.Continuous;
                progress.Value = Math.Max(0, Math.Min(100, pct));
            }
        }

        void ScanFinished(ScanResult r, Exception err)
        {
            SetBusy(false);
            scanner = null;
            progress.Style = ProgressBarStyle.Continuous;
            if (err != null)
            {
                progress.Value = 0;
                lblEmpty.Text = "Hledání skončilo chybou.";
                Error("Při hledání došlo k chybě:\n" + err.Message);
                return;
            }

            groups = r.Groups;
            lastErrors = r.Errors;
            btnErrors.Text = "Nepřístupné (" + lastErrors.Count + ")";
            btnErrors.ForeColor = lastErrors.Count > 0 ? Theme.Danger : Theme.Text;
            progress.Value = r.Cancelled ? 0 : 100;

            FillGrid();
            SetMarks(t => t.File != t.Group.Newest);   // předvybrat starší kopie

            lblStatus.Text = string.Format("{0} Prohledáno {1} za {2:hh\\:mm\\:ss}. Dvojklikem na řádek otevřete umístění souboru.",
                r.Cancelled ? "Hledání bylo zastaveno – výsledky jsou neúplné." : "Hotovo.",
                Fmt.Count(r.FileCount, "soubor", "soubory", "souborů"), r.Elapsed);

            if (groups.Count == 0)
            {
                lblEmpty.Text = r.Cancelled
                    ? "Hledání bylo zastaveno dřív, než se našly nějaké duplicity."
                    : "Žádné duplicity nenalezeny.\n\nProhledáno " + Fmt.Count(r.FileCount, "soubor", "soubory", "souborů") + ".";
                return;
            }
            if (r.Cancelled) return;

            int older = groups.Sum(g => g.Files.Count - 1);
            long waste = groups.Sum(g => g.Wasted);
            int net = groups.Sum(g => g.Files.Take(g.Files.Count - 1).Count(f => FileOps.IsNetwork(f.FullName)));
            using (var d = new ChoiceDialog(groups.Count, older, waste, net))
            {
                d.ShowDialog(this);
                if (d.Choice == 1) RunAction(true, true);
                else if (d.Choice == 2) RunAction(false, true);
            }
        }

        // ------------------------------------------------------------------ výsledky

        void FillGrid()
        {
            grid.SuspendLayout();
            grid.Rows.Clear();
            var rows = new List<DataGridViewRow>();
            int n = 0;
            foreach (var g in groups)
            {
                var back = (n++ % 2 == 0) ? Color.White : Theme.GroupAlt;
                for (int i = 0; i < g.Files.Count; i++)
                {
                    var f = g.Files[i];
                    bool newest = i == g.Files.Count - 1;
                    string oldName;
                    bool wasRenamed = renamed.TryGetValue(f.FullName, out oldName);
                    string state = wasRenamed ? "Přejmenováno (bylo: " + oldName + ")" : newest ? "Nejnovější – ponechat" : "Starší kopie";

                    var r = new DataGridViewRow();
                    r.CreateCells(grid, false, g.Id, f.Name, f.DirectoryName, Fmt.Size(g.Size), f.LastWriteTime.ToString("d. M. yyyy  H:mm"), state);
                    r.DefaultCellStyle.BackColor = back;
                    if (wasRenamed) r.Cells[6].Style.ForeColor = Theme.Renamed;
                    else if (newest) r.Cells[6].Style.ForeColor = Theme.Ok;
                    r.Tag = new RowTag(g, f);
                    rows.Add(r);
                }
            }
            if (rows.Count > 0) grid.Rows.AddRange(rows.ToArray());
            grid.ResumeLayout();
            grid.Visible = rows.Count > 0;
            lblEmpty.Visible = rows.Count == 0;
            UpdateMarks();
        }

        List<RowTag> CheckedTags()
        {
            var list = new List<RowTag>();
            foreach (DataGridViewRow r in grid.Rows)
                if (r.Cells[0].Value is bool && (bool)r.Cells[0].Value) list.Add((RowTag)r.Tag);
            return list;
        }

        void UpdateMarks()
        {
            int count = 0; long size = 0;
            foreach (DataGridViewRow r in grid.Rows)
            {
                bool on = r.Cells[0].Value is bool && (bool)r.Cells[0].Value;
                if (on) { count++; size += ((RowTag)r.Tag).Group.Size; }
                var fore = on ? Theme.Marked : Theme.Text;
                if (r.DefaultCellStyle.ForeColor != fore) r.DefaultCellStyle.ForeColor = fore;
            }
            cardMarked.Text = count == 0 ? "0" : count.ToString("N0") + "  (" + Fmt.Size(size) + ")";
            btnDelete.Enabled = btnRename.Enabled = count > 0;
            UpdateCards();
        }

        void UpdateCards()
        {
            cardGroups.Text = groups.Count.ToString("N0");
            cardOlder.Text = groups.Sum(g => g.Files.Count - 1).ToString("N0");
            cardWaste.Text = Fmt.Size(groups.Sum(g => g.Wasted));
            bool any = groups.Count > 0;
            foreach (var b in new[] { btnMarkOlder, btnMarkFolder, btnMarkNone, btnOpen, btnExport }) b.Enabled = any;
            btnErrors.Enabled = lastErrors.Count > 0;
            if (btnErrors.Enabled) btnErrors.ForeColor = Theme.Danger;
            if (!any) { btnDelete.Enabled = btnRename.Enabled = false; }
        }

        void SetMarks(Func<RowTag, bool> rule)
        {
            suppressMarks = true;
            foreach (DataGridViewRow r in grid.Rows) r.Cells[0].Value = rule((RowTag)r.Tag);
            suppressMarks = false;
            UpdateMarks();
        }

        void MarkFolder()
        {
            var sel = SelectedTag();
            if (sel == null) { Info("Vyberte v tabulce řádek se souborem ze složky, jejíž duplicity chcete označit."); return; }
            string dir = sel.File.DirectoryName;
            suppressMarks = true;
            foreach (DataGridViewRow r in grid.Rows)
                if (string.Equals(((RowTag)r.Tag).File.DirectoryName, dir, StringComparison.OrdinalIgnoreCase)) r.Cells[0].Value = true;
            suppressMarks = false;
            UpdateMarks();
        }

        RowTag SelectedTag()
        {
            if (grid.SelectedRows.Count > 0) return (RowTag)grid.SelectedRows[0].Tag;
            if (grid.CurrentRow != null) return (RowTag)grid.CurrentRow.Tag;
            return null;
        }

        // ------------------------------------------------------------------ akce

        void RunAction(bool delete, bool fromChoice)
        {
            var tags = CheckedTags();
            if (tags.Count == 0) { Info("Nejsou označeny žádné soubory."); return; }

            // pojistka: v každé skupině musí zůstat aspoň jeden soubor
            foreach (var grp in tags.GroupBy(t => t.Group))
            {
                if (grp.Count() >= grp.Key.Files.Count)
                {
                    Warn(string.Format("Ve skupině {0} jsou označeny všechny kopie souboru „{1}“.\n\nAlespoň jedna kopie musí zůstat beze změny – zrušte u ní označení.",
                        grp.Key.Id, grp.Key.Files[0].Name));
                    return;
                }
            }

            long size = tags.Sum(t => t.Group.Size);
            int net = tags.Count(t => FileOps.IsNetwork(t.File.FullName));
            string files = Fmt.Count(tags.Count, "soubor", "soubory", "souborů");

            // pojistka: soubory ze systémových složek (pokud uživatel vypnul jejich přeskakování nebo je přidal přímo)
            var sys = tags.Where(t => FileOps.IsSystemPath(t.File.FullName)).ToList();
            if (sys.Count > 0)
            {
                string sample = string.Join("\n", sys.Take(5).Select(t => "  " + t.File.FullName));
                var ans = MessageBox.Show(this,
                    string.Format("Pozor: {0} z označených je ve složkách Windows nebo programů (Windows, Program Files, ProgramData, AppData):\n\n{1}{2}\n\n" +
                                  "Jejich {3} může poškodit programy nebo samotné Windows.\n\n" +
                                  "Ano = odznačit je a pokračovat jen s ostatními\nNe = zpracovat i je (nedoporučeno)\nStorno = nic nedělat",
                                  Fmt.Count(sys.Count, "soubor", "soubory", "souborů"), sample, sys.Count > 5 ? "\n  …" : "",
                                  delete ? "smazání" : "přejmenování"),
                    "Duplicity", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1);
                if (ans == DialogResult.Cancel) return;
                if (ans == DialogResult.Yes)
                {
                    var sysSet = new HashSet<RowTag>(sys);
                    suppressMarks = true;
                    foreach (DataGridViewRow r in grid.Rows) if (sysSet.Contains((RowTag)r.Tag)) r.Cells[0].Value = false;
                    suppressMarks = false;
                    UpdateMarks();
                    tags = tags.Where(t => !sysSet.Contains(t)).ToList();
                    if (tags.Count == 0) { Info("Po odznačení systémových souborů nezůstalo nic ke zpracování."); return; }
                    size = tags.Sum(t => t.Group.Size);
                    net = tags.Count(t => FileOps.IsNetwork(t.File.FullName));
                    files = Fmt.Count(tags.Count, "soubor", "soubory", "souborů");
                }
            }

            if (delete)
            {
                string msg = fromChoice ? "" : string.Format("Opravdu smazat {0} ({1})?\n\nSoubory na místních discích půjdou do Koše.", files, Fmt.Size(size));
                if (net > 0)
                    msg += (msg.Length > 0 ? "\n\n" : "") + string.Format("POZOR: {0} je na síťovém umístění – ty budou smazány TRVALE (síťová sdílení nemají Koš).\n\nPokračovat?",
                        Fmt.Count(net, "soubor", "soubory", "souborů"));
                if (msg.Length > 0 && !Ask(msg, MessageBoxIcon.Warning)) return;
            }
            else if (!fromChoice)
            {
                var ex = tags[0].File;
                if (!Ask(string.Format("Přejmenovat {0}?\n\nK názvu se přidá číslo duplicity, například:\n{1}   →   {2}",
                        files, ex.Name, Path.GetFileName(FileOps.DuplicateName(ex, 1))), MessageBoxIcon.Question)) return;
            }

            Cursor = Cursors.WaitCursor;
            lblStatus.Text = delete ? "Mažu soubory…" : "Přejmenovávám soubory…";
            Application.DoEvents();
            var targets = tags.Select(t => new FileTarget(t.Group, t.File)).ToList();
            var res = delete ? FileOps.Delete(targets) : FileOps.Rename(targets);
            Cursor = Cursors.Default;

            if (!delete) foreach (var d in res.Done) renamed[d.Value] = Path.GetFileName(d.Key);
            groups = FileOps.Apply(groups, res);
            FillGrid();

            string done = delete
                ? "Smazáno: " + Fmt.Count(res.Done.Count, "soubor", "soubory", "souborů") + "."
                : "Přejmenováno: " + Fmt.Count(res.Done.Count, "soubor", "soubory", "souborů") + ". Přejmenované soubory zůstávají v seznamu s modrým stavem.";
            lblStatus.Text = done;
            if (res.Failed.Count > 0)
                Warn(done + "\n\nNepodařilo se zpracovat (" + res.Failed.Count + "):\n" + string.Join("\n", res.Failed.Take(15)));
            else
                Info(done);
        }

        void ExportCsv()
        {
            using (var d = new SaveFileDialog { Filter = "CSV pro Excel (*.csv)|*.csv", FileName = "duplicity_" + DateTime.Now.ToString("yyyy-MM-dd_HHmm") + ".csv" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { FileOps.ExportCsv(groups, d.FileName); lblStatus.Text = "Uloženo do " + d.FileName; }
                catch (Exception ex) { Error("Export se nezdařil:\n" + ex.Message); }
            }
        }

        void ShowErrors()
        {
            using (var f = new Form
            {
                Text = "Nepřístupné soubory a složky (" + lastErrors.Count + ")", Size = new Size(900, 500),
                StartPosition = FormStartPosition.CenterParent, Font = Font, ShowInTaskbar = false
            })
            {
                f.Controls.Add(new TextBox
                {
                    Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Dock = DockStyle.Fill,
                    Text = string.Join("\r\n", lastErrors), BackColor = Color.White
                });
                f.ShowDialog(this);
            }
        }

        static void OpenLocation(string path)
        {
            try { System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + path + "\""); } catch { }
        }

        void Info(string text) { MessageBox.Show(this, text, "Duplicity", MessageBoxButtons.OK, MessageBoxIcon.Information); }
        void Warn(string text) { MessageBox.Show(this, text, "Duplicity", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        void Error(string text) { MessageBox.Show(this, text, "Duplicity", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        bool Ask(string text, MessageBoxIcon icon)
        {
            return MessageBox.Show(this, text, "Duplicity", MessageBoxButtons.YesNo, icon, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }
    }
}
