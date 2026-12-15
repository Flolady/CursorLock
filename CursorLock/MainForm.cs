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
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        private static extern int SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        private const int HOTKEY_ID = 0xC011;
        private const int WM_HOTKEY = 0x0312;
        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_SHIFT = 0x0004;
        private const uint MOD_WIN = 0x0008;
        private bool _hotkeyRegistered;
        private bool _recordingHotkey;
        private Keys _configuredHotkey = Keys.F11;
        private bool _darkTheme;
        private List<string> _windowList = new List<string>();
        private bool _taskbarNotificationShown;
        private bool _cursorFree = false;
        public static bool IsChinese { get; private set; } = false;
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
                MessageBox.Show(IsChinese ? "检测到多个程序实例，无法关闭其他实例。" : "There are multiple instances of this app running and I could not kill the others.",
                    "CursorLock",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }

            lblVersion.Text = Application.ProductVersion;
            loadSettings();
            _configuredHotkey = ParseHotkey(Properties.Settings.Default.hotkey);
            _darkTheme = Properties.Settings.Default.darktheme;
            ApplyLanguage();
            RegisterConfiguredHotkey();
            ApplyTheme();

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

        private void ToggleManualLock()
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

        private Keys ParseHotkey(string value)
        {
            Keys parsed;
            if (!string.IsNullOrWhiteSpace(value) && Enum.TryParse<Keys>(value, true, out parsed))
                return parsed;
            return Keys.F11;
        }

        private uint GetHotkeyModifiers(Keys keys)
        {
            uint modifiers = 0;
            if ((keys & Keys.Control) == Keys.Control) modifiers |= MOD_CONTROL;
            if ((keys & Keys.Alt) == Keys.Alt) modifiers |= MOD_ALT;
            if ((keys & Keys.Shift) == Keys.Shift) modifiers |= MOD_SHIFT;
            if ((keys & Keys.LWin) == Keys.LWin || (keys & Keys.RWin) == Keys.RWin) modifiers |= MOD_WIN;
            return modifiers;
        }

        private void RegisterConfiguredHotkey()
        {
            if (_hotkeyRegistered)
            {
                UnregisterHotKey(Handle, HOTKEY_ID);
                _hotkeyRegistered = false;
            }

            Keys key = _configuredHotkey & Keys.KeyCode;
            if (key == Keys.None || key == Keys.ControlKey || key == Keys.ShiftKey ||
                key == Keys.Menu || key == Keys.LWin || key == Keys.RWin)
                return;

            _hotkeyRegistered = RegisterHotKey(Handle, HOTKEY_ID,
                GetHotkeyModifiers(_configuredHotkey), (uint)key);

            if (!_hotkeyRegistered)
                MessageBox.Show(IsChinese
                    ? "无法注册此快捷键。它可能已被其他程序占用，请尝试其他组合。"
                    : "Could not register this hotkey. It may already be in use; please choose another combination.",
                    "CursorLock", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (_recordingHotkey)
            {
                e.SuppressKeyPress = true;
                e.Handled = true;

                if (e.KeyCode == Keys.Escape)
                {
                    _recordingHotkey = false;
                    UpdateHotkeyLabel();
                    return;
                }

                if (e.KeyCode == Keys.ControlKey || e.KeyCode == Keys.ShiftKey ||
                    e.KeyCode == Keys.Menu || e.KeyCode == Keys.LWin || e.KeyCode == Keys.RWin)
                    return;

                Keys oldHotkey = _configuredHotkey;
                _configuredHotkey = e.KeyData;
                RegisterConfiguredHotkey();

                if (!_hotkeyRegistered)
                {
                    _configuredHotkey = oldHotkey;
                    RegisterConfiguredHotkey();
                }
                else
                {
                    Properties.Settings.Default.hotkey = _configuredHotkey.ToString();
                    Properties.Settings.Default.Save();
                }

                _recordingHotkey = false;
                UpdateHotkeyLabel();
                return;
            }

            base.OnKeyDown(e);
        }

        private void UpdateHotkeyLabel()
        {
            label1.Text = _recordingHotkey
                ? (IsChinese ? "请按下新快捷键（Esc 取消）" : "Press a shortcut (Esc to cancel)")
                : (IsChinese ? "锁定快捷键：" + _configuredHotkey : "Hotkey: " + _configuredHotkey);
            btnHotkey.Text = IsChinese ? "更改" : "Change";
        }

        private void btnHotkey_Click(object sender, EventArgs e)
        {
            _recordingHotkey = true;
            UpdateHotkeyLabel();
            Focus();
        }

        private void btnTheme_Click(object sender, EventArgs e)
        {
            _darkTheme = !_darkTheme;
            Properties.Settings.Default.darktheme = _darkTheme;
            Properties.Settings.Default.Save();
            ApplyTheme();
            ApplyLanguage();
        }

        private void ApplyTheme()
        {
            Color background = _darkTheme ? Color.FromArgb(35, 38, 43) : Color.White;
            Color surface = _darkTheme ? Color.FromArgb(48, 52, 59) : Color.FromArgb(224, 224, 224);
            Color foreground = _darkTheme ? Color.FromArgb(232, 234, 237) : Color.FromArgb(35, 35, 35);
            Color muted = _darkTheme ? Color.FromArgb(165, 172, 182) : Color.Silver;

            BackColor = background;
            ApplyThemeToControls(this, background, surface, foreground, muted);
            notifyIconMenu.BackColor = surface;
            notifyIconMenu.ForeColor = foreground;
        }

        private void ApplyThemeToControls(Control parent, Color background, Color surface, Color foreground, Color muted)
        {
            foreach (Control control in parent.Controls)
            {
                control.BackColor = (control == panelMenu || control is Button) ? surface : background;
                control.ForeColor = (control == lblGithub || control == label1 || control == cbAutostart)
                    ? muted : foreground;

                if (control is Button)
                {
                    ((Button)control).FlatStyle = FlatStyle.Flat;
                    ((Button)control).FlatAppearance.BorderSize = 0;
                }
                ApplyThemeToControls(control, background, surface, foreground, muted);
            }
        }

        private void ApplyLanguage()
        {
            Text = IsChinese ? "鼠标锁定" : "CursorLock";
            btnAdd.Text = IsChinese ? "添加窗口到列表" : "Add window to list";
            btnFind.Text = IsChinese ? "查找" : "Find";
            btnRemove.Text = IsChinese ? "删除选中的窗口" : "Delete selected window";
            cbAutostart.Text = IsChinese ? "开机时启动" : "Start with windows";
            lblGithub.Text = "GitHub";
            UpdateHotkeyLabel();
            btnLanguage.Text = IsChinese ? "EN" : "中";
            btnTheme.Text = _darkTheme ? (IsChinese ? "白" : "Light") : (IsChinese ? "黑" : "Dark");
            menuVisibility.Text = IsChinese ? "隐藏" : "Hide";
            menuExit.Text = IsChinese ? "退出" : "Exit";
            notifyIcon.Text = IsChinese ? "鼠标锁定" : "CursorLock";
        }

        private void btnLanguage_Click(object sender, EventArgs e)
        {
            IsChinese = !IsChinese;
            ApplyLanguage();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_ID)
            {
                ToggleManualLock();
                return;
            }

            const int WM_NCHITTEST = 0x84;
            const int HTBOTTOMRIGHT = 17;

            if (m.Msg == WM_NCHITTEST && WindowState == FormWindowState.Normal)
            {
                base.WndProc(ref m);
                if ((int)m.Result == 1)
                {
                    long packed = m.LParam.ToInt64();
                    int screenX = unchecked((short)(packed & 0xffff));
                    int screenY = unchecked((short)((packed >> 16) & 0xffff));
                    Point clientPoint = PointToClient(new Point(screenX, screenY));
                    if (clientPoint.X >= ClientSize.Width - 18 &&
                        clientPoint.Y >= ClientSize.Height - 18)
                    {
                        m.Result = (IntPtr)HTBOTTOMRIGHT;
                        return;
                    }
                }
                return;
            }

            base.WndProc(ref m);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            ControlPaint.DrawSizeGrip(e.Graphics, BackColor,
                new Rectangle(ClientSize.Width - 16, ClientSize.Height - 16, 16, 16));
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
                makeBallonPopup(IsChinese ? "程序已最小化到系统托盘。" : "Running minimized.", 1000);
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
                MessageBox.Show(IsChinese ? "请输入窗口名称，或点击“查找”从当前窗口中选择。" : "Enter a window name into the box or press Find to select from an active window.",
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

            if (_hotkeyRegistered)
            {
                UnregisterHotKey(Handle, HOTKEY_ID);
                _hotkeyRegistered = false;
            }

            Cursor.Clip = Rectangle.Empty;
            notifyIcon.Visible = false;
        }

        private void lblGithub_Click(object sender, EventArgs e)
        {
            Process.Start("https://github.com/Flolady/CursorLock");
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
            if (_recordingHotkey)
                return;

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
