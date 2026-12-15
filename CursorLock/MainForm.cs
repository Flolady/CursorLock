using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
using Microsoft.Win32;

namespace CursorLock
{
    public partial class MainForm : Form
    {
        private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
        private const uint WINEVENT_OUTOFCONTEXT = 0x0000;

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

        [DllImport("user32.dll")]
        private static extern IntPtr SetWinEventHook(
            uint eventMin, uint eventMax, IntPtr hmodWinEventProc,
            WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWinEvent(IntPtr hWinEventHook);

        private delegate void WinEventDelegate(
            IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
            int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

        [DllImport("user32.dll")]
        private static extern int SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        private globalKeyboardHook _hotkey = new globalKeyboardHook();
        private List<string> _windowList = new List<string>();
        private bool _taskbarNotificationShown;
        private bool _cursorFree = false;
        private IntPtr _foregroundHook = IntPtr.Zero;
        // Keep the delegate alive for as long as the native WinEvent hook is installed.
        private WinEventDelegate _foregroundEventDelegate;

        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HT_CAPTION = 0x2;

        protected override CreateParams CreateParams
        {
            get
            {
                const int CS_DROPSHADOW = 0x20000;
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= CS_DROPSHADOW;
                return cp;
            }
        }

        public MainForm()
        {
            InitializeComponent();
        }

        private void MainForm_Load(object sender, EventArgs e)
        {
            if (!killDuplicates())
            {
                MessageBox.Show("There are multiple instances of this app running and I could not kill the others.",
                    "CursorLock",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }

            lblVersion.Text = Application.ProductVersion;
            loadSettings();

            _hotkey.HookedKeys.Add(Keys.F11);
            _hotkey.KeyUp += _hotkey_KeyUp;

            InstallForegroundHook();
            // Apply the current foreground window immediately instead of waiting for the timer.
            lockCursor();
        }

        private void InstallForegroundHook()
        {
            _foregroundEventDelegate = ForegroundWindowChanged;
            _foregroundHook = SetWinEventHook(
                EVENT_SYSTEM_FOREGROUND,
                EVENT_SYSTEM_FOREGROUND,
                IntPtr.Zero,
                _foregroundEventDelegate,
                0,
                0,
                WINEVENT_OUTOFCONTEXT);
        }

        private void ForegroundWindowChanged(
            IntPtr hook, uint eventType, IntPtr hwnd,
            int idObject, int idChild, uint eventThread, uint eventTime)
        {
            // WinEvent callbacks can arrive while Windows is switching foreground windows.
            // Post the check to the WinForms UI thread and query the latest foreground window.
            if (IsDisposed || Disposing || !IsHandleCreated)
                return;

            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    if (!IsDisposed && !Disposing)
                        lockCursor();
                });
            }
            catch (InvalidOperationException)
            {
                // The form is closing; there is nothing left to update.
            }
        }

        private void _hotkey_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F11)
            {
                if (_cursorFree)
                {
                    _cursorFree = false;
                    lockCursor();
                }
                else
                {
                    _cursorFree = true;
                    Cursor.Clip = Rectangle.Empty;
                }
            }
        }

        private void panelMenu_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ReleaseCapture();
                SendMessage(Handle, WM_NCLBUTTONDOWN, HT_CAPTION, 0);
            }
        }

        private void btnHide_Click(object sender, EventArgs e)
        {
            Hide();

            if (!_taskbarNotificationShown)
            {
                makeBallonPopup("Running minimized.", 1000);
                _taskbarNotificationShown = true;
            }
        }

        private void btnAdd_Click(object sender, EventArgs e)
        {
            string input = txtInput.Text;

            if (!string.IsNullOrWhiteSpace(input))
                addWindowToList(input);
            else
            {
                MessageBox.Show("Enter a window name into the box or press Find to select from an active window.",
                    "CursorLock",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
        }

        private void btnRemove_Click(object sender, EventArgs e)
        {
            var selectedWindowName = (string)listboxWindows.SelectedItem;
            if (!string.IsNullOrWhiteSpace(selectedWindowName))
            {
                _windowList.Remove(selectedWindowName);
                refreshWindowList();
                lockCursor();
            }
        }

        private void btnFind_Click(object sender, EventArgs e)
        {
            var browseWindowsForm = new FindForm();
            browseWindowsForm.ShowDialog();

            addWindowToList(browseWindowsForm.SelectedWindow);
        }

        private void menuVisibility_Click(object sender, EventArgs e)
        {
            toggleFormVisibility();
        }

        private void notifyIcon_MouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
                toggleFormVisibility();
        }

        private void menuExit_Click(object sender, EventArgs e)
        {
            Close();
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (_foregroundHook != IntPtr.Zero)
            {
                UnhookWinEvent(_foregroundHook);
                _foregroundHook = IntPtr.Zero;
            }

            if (_hotkey != null)
                _hotkey.unhook();

            Cursor.Clip = Rectangle.Empty;
            notifyIcon.Visible = false;
        }

        private void lblGithub_Click(object sender, EventArgs e)
        {
            Process.Start("https://github.com/Ezzpify");
        }

        private void lblGithub_MouseEnter(object sender, EventArgs e)
        {
            lblGithub.ForeColor = Color.FromArgb(79, 93, 115);
        }

        private void lblGithub_MouseLeave(object sender, EventArgs e)
        {
            lblGithub.ForeColor = Color.Silver;
        }

        private void gameTimer_Tick(object sender, EventArgs e)
        {
            // Fallback in case a foreground event is missed by Windows.
            lockCursor();
        }

        private void updateTimer_Tick(object sender, EventArgs e)
        {
            updateTimer.Enabled = false;
            if (Properties.Settings.Default.ignoreupdate)
                return;

            if (UpdateCheck.IsUpdateAvailable())
            {
                DialogResult dialogResult = MessageBox.Show("There's an update available for CursorLock.\n"
                    + "Click Yes and you will be redirected to the download page.\n\n"
                    + "Click Cancel if you don't want to be notified of updates.", "CursorLock update", MessageBoxButtons.YesNoCancel);

                if (dialogResult == DialogResult.Yes)
                {
                    Process.Start("https://github.com/Ezzpify/CursorLock/releases/latest");
                }
                else if (dialogResult == DialogResult.Cancel)
                {
                    Properties.Settings.Default.ignoreupdate = true;
                    Properties.Settings.Default.Save();
                }
            }
        }

        private void txtInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                e.Handled = true;

                addWindowToList(txtInput.Text);
            }
        }

        private void cbAutostart_CheckedChanged(object sender, EventArgs e)
        {
            try
            {
                string currentProcessName = Process.GetCurrentProcess().ProcessName;
                var regKey = Registry.CurrentUser.OpenSubKey(Const.REGISTRYKEY_PATH, true);

                if (regKey == null)
                    throw new InvalidOperationException("The startup registry key could not be opened.");

                if (cbAutostart.Checked)
                    regKey.SetValue(currentProcessName, Application.ExecutablePath);
                else if (regKey.GetValue(currentProcessName) != null)
                    regKey.DeleteValue(currentProcessName);
            }
            catch
            {
                MessageBox.Show("Could not modify the registry. Run me as administrator to change the autostart option.",
                    "CursorLock",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void lockCursor()
        {
            if (_cursorFree)
                return;

            IntPtr handle = GetForegroundWindow();
            if (handle == IntPtr.Zero)
            {
                Cursor.Clip = Rectangle.Empty;
                return;
            }

            string windowName = getWindowName(handle);
            if (_windowList.Contains(windowName))
            {
                // Screen.Bounds covers the complete monitor, including portrait displays
                // and monitors positioned at negative virtual-desktop coordinates.
                Rectangle monitorBounds = Screen.FromHandle(handle).Bounds;
                if (Cursor.Clip != monitorBounds)
                    Cursor.Clip = monitorBounds;
            }
            else
            {
                // Releasing the clip when the game loses focus makes Alt+Tab work normally.
                Cursor.Clip = Rectangle.Empty;
            }
        }

        private void addWindowToList(string name)
        {
            if (!string.IsNullOrWhiteSpace(name))
            {
                if (!_windowList.Contains(name))
                    _windowList.Add(name);

                txtInput.Text = string.Empty;
                refreshWindowList();
                lockCursor();
            }
        }

        private void refreshWindowList()
        {
            var sc = new StringCollection();
            sc.AddRange(_windowList.ToArray());

            Properties.Settings.Default.windowlist = sc;
            Properties.Settings.Default.Save();

            listboxWindows.Items.Clear();
            _windowList.ForEach(o => listboxWindows.Items.Add(o));
        }

        private void loadSettings()
        {
            if (Properties.Settings.Default.windowlist == null)
                Properties.Settings.Default.windowlist = new StringCollection();

            _windowList = Properties.Settings.Default.windowlist.Cast<string>().ToList();
            refreshWindowList();

            var regKey = Registry.CurrentUser.OpenSubKey(Const.REGISTRYKEY_PATH, true);
            cbAutostart.Checked = regKey != null &&
                regKey.GetValue(Process.GetCurrentProcess().ProcessName) != null;
        }

        private string getWindowName(IntPtr hWnd)
        {
            const int chars = 512;
            var buffer = new StringBuilder(chars);

            if (GetWindowText(hWnd, buffer, chars) > 0)
                return buffer.ToString();

            return string.Empty;
        }

        private bool killDuplicates()
        {
            bool success = true;
            var currentProcess = Process.GetCurrentProcess();
            var duplicates = Process.GetProcessesByName(currentProcess.ProcessName).Where(o => o.Id != currentProcess.Id);

            foreach (var proc in duplicates)
            {
                try { proc.Kill(); }
                catch { success = false; }
            }

            return success;
        }

        private void makeBallonPopup(string text, int duration)
        {
            notifyIcon.BalloonTipText = text;
            notifyIcon.ShowBalloonTip(duration);
        }

        private void toggleFormVisibility()
        {
            if (Visible)
            {
                menuVisibility.Text = "Show";
                Hide();
            }
            else
            {
                menuVisibility.Text = "Hide";
                Show();
            }
        }
    }
}
