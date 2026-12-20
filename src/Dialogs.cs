// Dialogy aplikace Duplicity a vstupní bod.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Windows.Forms;

[assembly: AssemblyTitle("Duplicity")]
[assembly: AssemblyDescription("Hledání duplicitních souborů na místních i síťových discích")]
[assembly: AssemblyProduct("Duplicity")]
[assembly: AssemblyCopyright("2026")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
// cílení na 4.8 zapne podporu dlouhých cest (> 260 znaků)
[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace Duplicity
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += (s, e) =>
                MessageBox.Show("Neočekávaná chyba:\n" + e.Exception.Message, "Duplicity", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Application.Run(new MainForm(args));
        }
    }

    /// <summary>Nabídka po dokončení hledání: smazat / přejmenovat starší kopie, nebo jen prohlédnout.</summary>
    sealed class ChoiceDialog : Form
    {
        public int Choice;   // 0 = prohlédnout, 1 = smazat, 2 = přejmenovat

        public ChoiceDialog(int groupCount, int older, long waste, int netCount)
        {
            Text = "Hledání dokončeno";
            Font = Theme.UI(9f);
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };

            var flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
                Padding = new Padding(22, 18, 22, 12), AutoSize = true
            };
            flow.Controls.Add(new Label
            {
                Text = "Nalezeno " + Fmt.Count(groupCount, "skupina", "skupiny", "skupin") + " duplicitních souborů",
                Font = Theme.Semi(13f), AutoSize = true, Margin = new Padding(0, 0, 0, 8)
            });
            flow.Controls.Add(new Label
            {
                Text = string.Format("V každé skupině zůstane nejnovější soubor beze změny. Starších kopií je {0} a zabírají {1}.\nCo s nimi chcete udělat?",
                                     older.ToString("N0"), Fmt.Size(waste)),
                AutoSize = true, MaximumSize = new Size(500, 0), ForeColor = Theme.Muted, Margin = new Padding(0, 0, 0, 14)
            });

            string delDesc = netCount > 0
                ? string.Format("Místní soubory půjdou do Koše, {0} na síti se smaže trvale. Uvolní se {1}.", Fmt.Count(netCount, "soubor", "soubory", "souborů"), Fmt.Size(waste))
                : "Soubory půjdou do Koše, odkud je lze případně obnovit. Uvolní se " + Fmt.Size(waste) + ".";
            flow.Controls.Add(Option("Smazat starší kopie", delDesc, 1, Theme.Danger));
            flow.Controls.Add(Option("Přejmenovat starší kopie", "K názvu se přidá číslo duplicity, např. foto (duplicita 1).jpg. Nic se nesmaže.", 2, Theme.Accent));
            flow.Controls.Add(Option("Nejdřív si výsledky prohlédnu", "Nic se nezmění. Starší kopie budou v seznamu označené – můžete upravit výběr.", 0, Theme.Text));

            Controls.Add(flow);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
        }

        Control Option(string title, string desc, int choice, Color titleColor)
        {
            var p = new Panel { Size = new Size(500, 64), BackColor = Color.White, Margin = new Padding(0, 0, 0, 10), BorderStyle = BorderStyle.FixedSingle };
            var t = new Label { Text = title, Font = Theme.Semi(10.5f), ForeColor = titleColor, AutoSize = true, Location = new Point(14, 8) };
            var d = new Label { Text = desc, ForeColor = Theme.Muted, AutoSize = true, MaximumSize = new Size(470, 0), Location = new Point(14, 32) };
            p.Controls.Add(t);
            p.Controls.Add(d);
            EventHandler click = (s, e) => { Choice = choice; DialogResult = DialogResult.OK; };
            EventHandler enter = (s, e) => p.BackColor = Theme.AccentLight;
            EventHandler leave = (s, e) => { if (!p.ClientRectangle.Contains(p.PointToClient(Cursor.Position))) p.BackColor = Color.White; };
            foreach (Control c in new Control[] { p, t, d })
            {
                c.Cursor = Cursors.Hand;
                c.Click += click;
                c.MouseEnter += enter;
                c.MouseLeave += leave;
            }
            return p;
        }
    }

    /// <summary>Zadání síťové cesty, volitelně s přihlášením jiným účtem.</summary>
    sealed class NetPathDialog : Form
    {
        public string ResultPath;
        readonly TextBox txtPath, txtUser, txtPass;
        readonly CheckBox chkCred;
        readonly Label lblError;

        public NetPathDialog()
        {
            Text = "Přidat síťovou cestu";
            Font = Theme.UI(9f);
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            ClientSize = new Size(480, 330);

            Controls.Add(new Label { Text = "Cesta ke sdílené složce", Font = Theme.Semi(11f), AutoSize = true, Location = new Point(20, 16) });
            Controls.Add(new Label
            {
                Text = "Např. \\\\NAS\\Fotky,  \\\\192.168.1.10\\sdileni\\Dokumenty  nebo  \\\\server.firma.local\\data",
                ForeColor = Theme.Muted, AutoSize = true, Location = new Point(20, 42)
            });
            txtPath = new TextBox { Text = @"\\", Location = new Point(22, 66), Width = 436 };
            Controls.Add(txtPath);

            chkCred = new CheckBox { Text = "Přihlásit se jiným účtem (jméno a heslo k NAS / serveru)", AutoSize = true, Location = new Point(22, 104), Cursor = Cursors.Hand };
            Controls.Add(chkCred);
            Controls.Add(new Label { Text = "Uživatel:", AutoSize = true, Location = new Point(40, 138) });
            txtUser = new TextBox { Location = new Point(120, 135), Width = 338, Enabled = false };
            Controls.Add(txtUser);
            Controls.Add(new Label { Text = "Heslo:", AutoSize = true, Location = new Point(40, 172) });
            txtPass = new TextBox { Location = new Point(120, 169), Width = 338, Enabled = false, UseSystemPasswordChar = true };
            Controls.Add(txtPass);
            chkCred.CheckedChanged += (s, e) => { txtUser.Enabled = txtPass.Enabled = chkCred.Checked; if (chkCred.Checked) txtUser.Focus(); };

            lblError = new Label { ForeColor = Theme.Danger, Location = new Point(20, 204), Size = new Size(440, 56) };
            Controls.Add(lblError);

            var ok = Theme.MakeButton("Přidat", Theme.Kind.Primary);
            ok.AutoSize = false; ok.Size = new Size(110, 34); ok.Location = new Point(228, 276);
            var cancel = Theme.MakeButton("Zrušit");
            cancel.AutoSize = false; cancel.Size = new Size(110, 34); cancel.Location = new Point(348, 276);
            cancel.DialogResult = DialogResult.Cancel;
            ok.Click += (s, e) => TryAccept();
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
            Shown += (s, e) => { txtPath.Focus(); txtPath.SelectionStart = txtPath.Text.Length; };
        }

        void TryAccept()
        {
            string p = txtPath.Text.Trim().TrimEnd('\\').Replace('/', '\\');
            if (p.Length == 0) return;
            if (!p.StartsWith(@"\\") && !(p.Length >= 2 && p[1] == ':')) p = @"\\" + p.TrimStart('\\');
            lblError.Text = "";
            Cursor = Cursors.WaitCursor;
            try
            {
                if (chkCred.Checked)
                {
                    string err = NetConnect.Connect(p, txtUser.Text.Trim(), txtPass.Text);
                    if (err != null) { lblError.Text = "Přihlášení se nezdařilo: " + err; return; }
                }
                if (!Directory.Exists(p))
                {
                    lblError.Text = "Cesta není dostupná. Zkontrolujte název serveru a sdílené složky (\\\\server\\sdílení)" +
                                    (chkCred.Checked ? "." : ", nebo zaškrtněte přihlášení jiným účtem.");
                    if (!chkCred.Checked && p.StartsWith(@"\\")) chkCred.Checked = true;
                    return;
                }
                ResultPath = p;
                DialogResult = DialogResult.OK;
            }
            finally { Cursor = Cursors.Default; }
        }
    }

    /// <summary>Moderní výběr složek Windows (IFileOpenDialog) s vícenásobným výběrem a podporou sítě.</summary>
    static class FolderPicker
    {
        [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
        class FileOpenDialogRCW { }

        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItem
        {
            void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
            void GetParent(out IShellItem ppsi);
            void GetDisplayName(uint sigdnName, [MarshalAs(UnmanagedType.LPWStr)] out string ppszName);
            void GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
            void Compare(IShellItem psi, uint hint, out int piOrder);
        }

        [ComImport, Guid("B63EA76D-1F85-456F-A19C-48159EFA858B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItemArray
        {
            void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
            void GetPropertyStore(int flags, ref Guid riid, out IntPtr ppv);
            void GetPropertyDescriptionList(IntPtr keyType, ref Guid riid, out IntPtr ppv);
            void GetAttributes(int attribFlags, uint sfgaoMask, out uint psfgaoAttribs);
            void GetCount(out uint pdwNumItems);
            void GetItemAt(uint dwIndex, out IShellItem ppsi);
            void EnumItems(out IntPtr ppenumShellItems);
        }

        [ComImport, Guid("D57C7288-D4AD-4768-BE02-9D969532D960"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFileOpenDialog
        {
            [PreserveSig] int Show(IntPtr parent);
            void SetFileTypes(uint cFileTypes, IntPtr rgFilterSpec);
            void SetFileTypeIndex(uint iFileType);
            void GetFileTypeIndex(out uint piFileType);
            void Advise(IntPtr pfde, out uint pdwCookie);
            void Unadvise(uint dwCookie);
            void SetOptions(uint fos);
            void GetOptions(out uint pfos);
            void SetDefaultFolder(IShellItem psi);
            void SetFolder(IShellItem psi);
            void GetFolder(out IShellItem ppsi);
            void GetCurrentSelection(out IShellItem ppsi);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string pszName);
            void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string pszName);
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string pszTitle);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string pszText);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
            void GetResult(out IShellItem ppsi);
            void AddPlace(IShellItem psi, int fdap);
            void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string pszDefaultExtension);
            void Close(int hr);
            void SetClientGuid(ref Guid guid);
            void ClearClientData();
            void SetFilter(IntPtr pFilter);
            void GetResults(out IShellItemArray ppenum);
            void GetSelectedItems(out IShellItemArray ppsai);
        }

        const uint FOS_PICKFOLDERS = 0x20, FOS_FORCEFILESYSTEM = 0x40, FOS_ALLOWMULTISELECT = 0x200, FOS_PATHMUSTEXIST = 0x800;
        const uint SIGDN_FILESYSPATH = 0x80058000;

        /// <summary>Vrátí vybrané složky, nebo null při zrušení.</summary>
        public static List<string> Pick(IWin32Window owner, string title)
        {
            var dlg = (IFileOpenDialog)new FileOpenDialogRCW();
            try
            {
                uint o;
                dlg.GetOptions(out o);
                dlg.SetOptions(o | FOS_PICKFOLDERS | FOS_FORCEFILESYSTEM | FOS_ALLOWMULTISELECT | FOS_PATHMUSTEXIST);
                dlg.SetTitle(title);
                dlg.SetOkButtonLabel("Přidat");
                if (dlg.Show(owner == null ? IntPtr.Zero : owner.Handle) != 0) return null;   // zrušeno
                IShellItemArray arr;
                dlg.GetResults(out arr);
                uint n;
                arr.GetCount(out n);
                var list = new List<string>();
                for (uint i = 0; i < n; i++)
                {
                    IShellItem item;
                    arr.GetItemAt(i, out item);
                    string path;
                    item.GetDisplayName(SIGDN_FILESYSPATH, out path);
                    list.Add(path);
                }
                return list;
            }
            finally { Marshal.ReleaseComObject(dlg); }
        }
    }
}
