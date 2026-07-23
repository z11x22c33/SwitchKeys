using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace AutoLayout
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new TrayContext());
        }
    }

    internal sealed class TrayContext : ApplicationContext
    {
        private readonly NotifyIcon tray;
        private readonly KeyboardHook hook;
        private readonly Control uiDispatcher;
        private DictionarySuggestionForm dictionarySuggestion;
        private bool enabled = true;

        public TrayContext()
        {
            var menu = new ContextMenuStrip();
            var enabledItem = new ToolStripMenuItem("Автозамена включена") { Checked = true, CheckOnClick = true };
            enabledItem.CheckedChanged += delegate { enabled = enabledItem.Checked; enabledItem.Text = enabled ? "Автозамена включена" : "Автозамена выключена"; };
            menu.Items.Add(enabledItem);
            menu.Items.Add("О программе", null, delegate { MessageBox.Show("Автораскладка\n\nПечать: ghbdtn → привет\nГорячая клавиша: Ctrl+Alt+Space\n\nАвтозамена работает после пробела, Enter или знака пунктуации.", "Автораскладка"); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Выход", null, delegate { ExitThread(); });

            tray = new NotifyIcon { Icon = System.Drawing.SystemIcons.Information, Text = "Автораскладка", Visible = true, ContextMenuStrip = menu };
            tray.DoubleClick += delegate { enabled = !enabled; enabledItem.Checked = enabled; };
            uiDispatcher = new Control();
            uiDispatcher.CreateControl();
            hook = new KeyboardHook();
            hook.WordReady += delegate(string word)
            {
                return enabled ? FindReplacement(word, false) : null;
            };
            hook.HotkeyPressed += delegate(string word, bool repeat)
            {
                string replacement = enabled ? FindReplacement(word, true) : null;
                if (replacement == null) return;
                Input.SendReport report = Input.ReplaceLastWord(word.Length, replacement);
                bool layoutChanged = LayoutSwitcher.SwitchForegroundTo(LayoutConverter.TargetLayoutForReplacement(word));
                DiagnosticsLog.Write("hotkey replace requested=" + report.Requested + " sent=" + report.Sent + " error=" + report.Error + " layoutChanged=" + layoutChanged);
                ShowReplacement(word, replacement, report, Input.SendReport.Empty);
                if (report.Success && !repeat) OfferDictionaryWord(replacement);
            };
            hook.HotkeyAfterDelimiterPressed += delegate(string word, ushort delimiter, int delimiterCount, bool repeat)
            {
                string replacement = enabled ? FindReplacement(word, true) : null;
                if (replacement == null) return;
                Input.SendReport report = Input.ReplaceWordBeforeDelimiters(word.Length, replacement, delimiter, delimiterCount);
                bool layoutChanged = LayoutSwitcher.SwitchForegroundTo(LayoutConverter.TargetLayoutForReplacement(word));
                DiagnosticsLog.Write("hotkeyAfterDelimiter replace requested=" + report.Requested + " sent=" + report.Sent + " error=" + report.Error + " layoutChanged=" + layoutChanged);
                ShowReplacement(word, replacement, report, Input.SendReport.Empty);
                if (report.Success && !repeat) OfferDictionaryWord(replacement);
            };
            hook.ReplacementCompleted += ShowReplacement;
        }

        private string FindReplacement(string source, bool force)
        {
            if (String.IsNullOrEmpty(source) || source.Length > 64 || !LayoutConverter.IsConvertible(source)) return null;
            string converted = LayoutConverter.Convert(source);
            if (converted == source || (!force && !LanguageGuesser.IsLikelyWrongLayout(source, converted))) return null;
            return converted;
        }

        private void ShowReplacement(string source, string converted)
        {
            tray.ShowBalloonTip(1200, "Автораскладка", source + " → " + converted, ToolTipIcon.Info);
        }

        private void ShowReplacement(string source, string converted, Input.SendReport replace, Input.SendReport delimiter)
        {
            string details = replace.Success && delimiter.Success
                ? source + " → " + converted
                : "Ввод не прошёл: replace " + replace.Sent + "/" + replace.Requested + ", delimiter " + delimiter.Sent + "/" + delimiter.Requested + ", err " + Math.Max(replace.Error, delimiter.Error);
            tray.ShowBalloonTip(1200, "Автораскладка", details, replace.Success && delimiter.Success ? ToolTipIcon.Info : ToolTipIcon.Warning);
        }

        private void OfferDictionaryWord(string word)
        {
            if (LanguageGuesser.ContainsWord(word) || uiDispatcher.IsDisposed) return;
            try
            {
                uiDispatcher.BeginInvoke((MethodInvoker)delegate
                {
                    if (dictionarySuggestion != null && !dictionarySuggestion.IsDisposed)
                        dictionarySuggestion.Close();
                    dictionarySuggestion = new DictionarySuggestionForm(word, delegate
                    {
                        bool saved = LanguageGuesser.AddUserWord(word);
                        tray.ShowBalloonTip(1200, "Автораскладка", saved ? "Слово «" + word + "» добавлено в словарь" : "Не удалось сохранить слово", saved ? ToolTipIcon.Info : ToolTipIcon.Warning);
                    });
                    dictionarySuggestion.Show();
                });
            }
            catch (InvalidOperationException) { }
        }

        protected override void ExitThreadCore()
        {
            hook.Dispose();
            if (dictionarySuggestion != null) dictionarySuggestion.Close();
            uiDispatcher.Dispose();
            tray.Visible = false;
            tray.Dispose();
            base.ExitThreadCore();
        }
    }

    internal sealed class DictionarySuggestionForm : Form
    {
        private readonly System.Windows.Forms.Timer closeTimer;

        public DictionarySuggestionForm(string word, Action save)
        {
            Text = "Автораскладка";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = System.Drawing.Color.White;
            ClientSize = new System.Drawing.Size(340, 96);
            Padding = new Padding(12);

            var title = new Label
            {
                AutoSize = false,
                Text = "Добавить «" + word + "» в словарь?",
                Location = new System.Drawing.Point(14, 13),
                Size = new System.Drawing.Size(310, 28),
                Font = new System.Drawing.Font(System.Drawing.SystemFonts.MessageBoxFont, System.Drawing.FontStyle.Regular)
            };
            var add = new Button
            {
                Text = "Добавить",
                Location = new System.Drawing.Point(14, 49),
                Size = new System.Drawing.Size(105, 31)
            };
            var dismiss = new Button
            {
                Text = "Не сейчас",
                Location = new System.Drawing.Point(126, 49),
                Size = new System.Drawing.Size(105, 31)
            };
            add.Click += delegate
            {
                closeTimer.Stop();
                save();
                Close();
            };
            dismiss.Click += delegate { Close(); };
            Controls.Add(title);
            Controls.Add(add);
            Controls.Add(dismiss);

            System.Drawing.Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new System.Drawing.Point(area.Right - Width - 16, area.Bottom - Height - 16);

            closeTimer = new System.Windows.Forms.Timer { Interval = 3000 };
            closeTimer.Tick += delegate { closeTimer.Stop(); Close(); };
            closeTimer.Start();
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override void Dispose(bool disposing)
        {
            if (disposing && closeTimer != null) closeTimer.Dispose();
            base.Dispose(disposing);
        }
    }

    internal static class LayoutConverter
    {
        // Символы стоят в одном физическом порядке на стандартных раскладках US и Russian.
        private const string English = "qwertyuiop[]asdfghjkl;'zxcvbnm,./QWERTYUIOP{}ASDFGHJKL:\"ZXCVBNM<>?`~@#$^&";
        private const string Russian = "йцукенгшщзхъфывапролджэячсмитьбю.ЙЦУКЕНГШЩЗХЪФЫВАПРОЛДЖЭЯЧСМИТЬБЮ,ёЁ\"№;:?";

        public static bool IsConvertible(string text)
        {
            foreach (char ch in text)
                if (English.IndexOf(ch) < 0 && Russian.IndexOf(ch) < 0) return false;
            return true;
        }

        public static string Convert(string text)
        {
            var output = new StringBuilder(text.Length);
            foreach (char ch in text)
            {
                int index = English.IndexOf(ch);
                output.Append(index >= 0 && index < Russian.Length ? Russian[index] : (Russian.IndexOf(ch) >= 0 ? English[Russian.IndexOf(ch)] : ch));
            }
            return output.ToString();
        }

        public static KeyboardLayout TargetLayoutForReplacement(string source)
        {
            foreach (char ch in source)
                if ((ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z')) return KeyboardLayout.Russian;
            return KeyboardLayout.English;
        }
    }

    internal enum KeyboardLayout { English, Russian }

    internal static class LanguageGuesser
    {
        private static readonly object Sync = new object();
        private static readonly string UserDictionaryPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "AutoLayout.user-dictionary.txt");
        private static readonly string RussianDictionaryPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dictionary-ru.txt");
        private static readonly string EnglishDictionaryPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dictionary-en.txt");
        private static readonly HashSet<string> Russian = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> English = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        static LanguageGuesser()
        {
            LoadDictionary(RussianDictionaryPath, Russian);
            LoadDictionary(EnglishDictionaryPath, English);
            try
            {
                if (!File.Exists(UserDictionaryPath)) return;
                foreach (string line in File.ReadAllLines(UserDictionaryPath, Encoding.UTF8))
                {
                    int separator = line.IndexOf('\t');
                    if (separator <= 0 || separator == line.Length - 1) continue;
                    string language = line.Substring(0, separator);
                    string word = line.Substring(separator + 1);
                    if (language == "en") English.Add(word);
                    else if (language == "ru") Russian.Add(word);
                }
            }
            catch { }
        }

        private static void LoadDictionary(string path, HashSet<string> dictionary)
        {
            try
            {
                if (!File.Exists(path)) return;
                foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string word = line.Trim();
                    if (word.Length > 0 && !word.StartsWith("#", StringComparison.Ordinal))
                        dictionary.Add(word);
                }
            }
            catch { }
        }

        public static bool IsLikelyWrongLayout(string source, string converted)
        {
            bool sourceEnglish = IsEnglish(source);
            lock (Sync)
                return sourceEnglish
                    ? !English.Contains(source) && Russian.Contains(converted)
                    : !Russian.Contains(source) && English.Contains(converted);
        }

        public static bool ContainsWord(string word)
        {
            lock (Sync) return Russian.Contains(word) || English.Contains(word);
        }

        public static bool AddUserWord(string word)
        {
            if (String.IsNullOrWhiteSpace(word)) return false;
            word = word.Trim();
            if (word.Length > 64 || !LayoutConverter.IsConvertible(word)) return false;
            string language = IsEnglish(word) ? "en" : "ru";
            lock (Sync)
            {
                HashSet<string> dictionary = language == "en" ? English : Russian;
                if (dictionary.Contains(word)) return true;
                try
                {
                    File.AppendAllText(UserDictionaryPath, language + "\t" + word + Environment.NewLine, Encoding.UTF8);
                    dictionary.Add(word);
                    return true;
                }
                catch
                {
                    return false;
                }
            }
        }

        private static bool IsEnglish(string word)
        {
            foreach (char ch in word) if ((ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z')) return true;
            return false;
        }
    }

    internal sealed class KeyboardHook : IDisposable
    {
        private const int WH_KEYBOARD_LL = 13, WM_KEYDOWN = 0x0100, WM_SYSKEYDOWN = 0x0104;
        private const int VK_SPACE = 0x20, VK_RETURN = 0x0D, VK_BACK = 0x08;
        private readonly LowLevelKeyboardProc callback;
        private IntPtr handle;
        private readonly StringBuilder current = new StringBuilder();
        private ushort pendingDelimiter;
        private int pendingDelimiterCount;
        private string repeatHotkeyWord;
        private ushort repeatHotkeyDelimiter;
        private int repeatHotkeyDelimiterCount;
        public string LastWord { get; private set; }
        public event Func<string, string> WordReady;
        public event Action<string, bool> HotkeyPressed;
        public event Action<string, ushort, int, bool> HotkeyAfterDelimiterPressed;
        public event Action<string, string, Input.SendReport, Input.SendReport> ReplacementCompleted;

        public KeyboardHook()
        {
            callback = HookCallback;
            using (Process process = Process.GetCurrentProcess())
            using (ProcessModule module = process.MainModule)
                handle = SetWindowsHookEx(WH_KEYBOARD_LL, callback, GetModuleHandle(module.ModuleName), 0);
            if (handle == IntPtr.Zero) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }

        private IntPtr HookCallback(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0 && ((int)wParam == WM_KEYDOWN || (int)wParam == WM_SYSKEYDOWN))
            {
                var data = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
                if (data.dwExtraInfo.ToInt64() != Input.InjectionMarker) // Ignore only our own SendInput events.
                {
                    bool ctrl = (GetAsyncKeyState(0x11) & 0x8000) != 0;
                    bool alt = (GetAsyncKeyState(0x12) & 0x8000) != 0;
                    if (ctrl && alt && data.vkCode == VK_SPACE)
                    {
                        bool afterDelimiter = current.Length == 0 && !String.IsNullOrEmpty(LastWord) && pendingDelimiterCount > 0;
                        bool repeat = current.Length == 0 && !afterDelimiter && !String.IsNullOrEmpty(repeatHotkeyWord);
                        string word = repeat ? repeatHotkeyWord : (afterDelimiter ? LastWord : current.ToString());
                        ushort delimiter = repeat ? repeatHotkeyDelimiter : pendingDelimiter;
                        int delimiterCount = repeat ? repeatHotkeyDelimiterCount : pendingDelimiterCount;
                        afterDelimiter = delimiterCount > 0;
                        current.Clear();
                        pendingDelimiter = 0;
                        pendingDelimiterCount = 0;
                        if (!String.IsNullOrEmpty(word) && HotkeyPressed != null)
                        {
                            repeatHotkeyWord = LayoutConverter.Convert(word);
                            repeatHotkeyDelimiter = delimiter;
                            repeatHotkeyDelimiterCount = delimiterCount;
                            ThreadPool.QueueUserWorkItem(delegate
                            {
                                WaitForHotkeyRelease();
                                if (afterDelimiter && HotkeyAfterDelimiterPressed != null) HotkeyAfterDelimiterPressed(word, delimiter, delimiterCount, repeat);
                                else HotkeyPressed(word, repeat);
                            });
                        }
                        return (IntPtr)1;
                    }
                    if (data.vkCode == VK_BACK)
                    {
                        ClearHotkeyRepeat();
                        if (current.Length > 0) current.Remove(current.Length - 1, 1);
                        else if (pendingDelimiterCount > 0) pendingDelimiterCount--;
                    }
                    else if (IsDelimiter(data.vkCode))
                    {
                        ClearHotkeyRepeat();
                        string source = current.ToString();
                        string replacement = Commit();
                        if (!String.IsNullOrEmpty(source))
                        {
                            pendingDelimiter = (ushort)data.vkCode;
                            pendingDelimiterCount = 1;
                        }
                        else if (pendingDelimiter == (ushort)data.vkCode && pendingDelimiterCount > 0)
                        {
                            pendingDelimiterCount++;
                        }
                        if (replacement != null)
                        {
                            // Исходный разделитель ещё не дошёл до активного приложения.
                            // Блокируем его, заменяем слово и добавляем разделитель в правильном порядке.
                            ushort delimiter = (ushort)data.vkCode;
                            IntPtr targetWindow = GetForegroundWindow();
                            pendingDelimiter = 0;
                            pendingDelimiterCount = 0;
                            ThreadPool.QueueUserWorkItem(delegate
                            {
                                Thread.Sleep(80);
                                IntPtr foregroundBefore = GetForegroundWindow();
                                Input.SendReport replaceReport = Input.ReplaceLastWord(source.Length, replacement);
                                Input.SendReport delimiterReport = Input.SendVirtualKey(delimiter);
                                bool layoutChanged = LayoutSwitcher.SwitchWindowTo(targetWindow, LayoutConverter.TargetLayoutForReplacement(source));
                                IntPtr foregroundAfter = GetForegroundWindow();
                                DiagnosticsLog.Write(
                                    "auto replaceEvents=" + replaceReport.Requested +
                                    " replaceSent=" + replaceReport.Sent +
                                    " replaceError=" + replaceReport.Error +
                                    " delimiterEvents=" + delimiterReport.Requested +
                                    " delimiterSent=" + delimiterReport.Sent +
                                    " delimiterError=" + delimiterReport.Error +
                                    " layoutChanged=" + layoutChanged +
                                    " sameBefore=" + (foregroundBefore == targetWindow) +
                                    " sameAfter=" + (foregroundAfter == targetWindow));
                                if (ReplacementCompleted != null) ReplacementCompleted(source, replacement, replaceReport, delimiterReport);
                            });
                            return (IntPtr)1;
                        }
                    }
                    else
                    {
                        char ch;
                        if (TryGetCharacter(data.vkCode, data.scanCode, out ch))
                        {
                            ClearHotkeyRepeat();
                            pendingDelimiter = 0;
                            pendingDelimiterCount = 0;
                            current.Append(ch);
                        }
                    }
                }
            }
            return CallNextHookEx(handle, code, wParam, lParam);
        }

        private string Commit()
        {
            if (current.Length == 0) return null;
            LastWord = current.ToString();
            current.Clear();
            return WordReady == null ? null : WordReady(LastWord);
        }

        private void ClearHotkeyRepeat()
        {
            repeatHotkeyWord = null;
            repeatHotkeyDelimiter = 0;
            repeatHotkeyDelimiterCount = 0;
        }

        private static void WaitForHotkeyRelease()
        {
            for (int i = 0; i < 50; i++)
            {
                bool ctrl = (GetAsyncKeyState(0x11) & 0x8000) != 0;
                bool alt = (GetAsyncKeyState(0x12) & 0x8000) != 0;
                if (!ctrl && !alt) break;
                Thread.Sleep(20);
            }
            Thread.Sleep(60);
        }

        private static bool IsDelimiter(uint vk) { return vk == VK_SPACE || vk == VK_RETURN || vk == 0x09; }

        private static bool TryGetCharacter(uint vk, uint scan, out char character)
        {
            character = '\0';
            uint thread = GetWindowThreadProcessId(GetForegroundWindow(), IntPtr.Zero);
            IntPtr layout = GetKeyboardLayout(thread);
            const uint RussianLanguage = 0x0419;

            // ToUnicodeEx из глобального хука иногда видит состояние не того потока
            // (например, в Chromium/TSF-редакторах). Для букв используем прямую
            // карту стандартных RU/US клавиатур: VK_A...VK_Z соответствуют физическим клавишам.
            bool isRussian = ((uint)layout.ToInt64() & 0xFFFF) == RussianLanguage;
            int keyIndex = PhysicalKeyIndex(vk);
            if (keyIndex < 0) return false;
            const string EnglishByVirtualKey = "abcdefghijklmnopqrstuvwxyz;[]',./`";
            const string RussianByVirtualKey = "фисвуапршолдьтщзйкыегмцчняжхъэбю.ё";
            character = isRussian ? RussianByVirtualKey[keyIndex] : EnglishByVirtualKey[keyIndex];

            bool shift = (GetAsyncKeyState(0x10) & 0x8000) != 0;
            bool capsLock = (GetKeyState(0x14) & 1) != 0;
            if (shift ^ capsLock)
                character = Char.ToUpper(character, isRussian ? CultureInfo.GetCultureInfo("ru-RU") : CultureInfo.InvariantCulture);
            return true;
        }

        private static int PhysicalKeyIndex(uint vk)
        {
            if (vk >= 0x41 && vk <= 0x5A) return (int)(vk - 0x41);
            switch (vk)
            {
                case 0xBA: return 26; // ;
                case 0xDB: return 27; // [
                case 0xDD: return 28; // ]
                case 0xDE: return 29; // '
                case 0xBC: return 30; // ,
                case 0xBE: return 31; // .
                case 0xBF: return 32; // /
                case 0xC0: return 33; // `
                default: return -1;
            }
        }

        public void Dispose()
        {
            if (handle != IntPtr.Zero) { UnhookWindowsHookEx(handle); handle = IntPtr.Zero; }
        }
        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);
        [StructLayout(LayoutKind.Sequential)] private struct KBDLLHOOKSTRUCT { public uint vkCode, scanCode, flags, time; public IntPtr dwExtraInfo; }
        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hmod, uint threadId);
        [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hhk, int code, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll", CharSet = CharSet.Auto)] private static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] private static extern short GetKeyState(int key);
        [DllImport("user32.dll")] private static extern IntPtr GetKeyboardLayout(uint thread);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, IntPtr process);
    }

    internal static class Input
    {
        internal const long InjectionMarker = 0x41554C59; // "AULY"
        private const uint INPUT_KEYBOARD = 1, KEYEVENTF_KEYUP = 2, KEYEVENTF_UNICODE = 4;
        public struct SendReport
        {
            public static readonly SendReport Empty = new SendReport(0, 0, 0);
            public readonly int Requested;
            public readonly uint Sent;
            public readonly int Error;
            public bool Success { get { return Sent == Requested; } }
            public SendReport(int requested, uint sent, int error) { Requested = requested; Sent = sent; Error = error; }
            public static SendReport Combine(SendReport first, SendReport second)
            {
                return new SendReport(first.Requested + second.Requested, first.Sent + second.Sent, first.Error != 0 ? first.Error : second.Error);
            }
        }

        public static SendReport ReplaceLastWord(int length, string replacement)
        {
            SendReport deleteReport = DeleteCharacters(length);
            Thread.Sleep(40);
            SendReport pasteReport = PasteText(replacement);
            return SendReport.Combine(deleteReport, pasteReport);
        }

        public static SendReport ReplaceWordBeforeDelimiters(int length, string replacement, ushort delimiter, int delimiterCount)
        {
            SendReport deleteReport = DeleteCharacters(length + delimiterCount);
            Thread.Sleep(40);
            SendReport pasteReport = PasteText(replacement);
            Thread.Sleep(80);
            SendReport delimiterReport = SendRepeatedVirtualKey(delimiter, delimiterCount);
            return SendReport.Combine(SendReport.Combine(deleteReport, pasteReport), delimiterReport);
        }

        public static SendReport SendVirtualKey(ushort virtualKey)
        {
            return Send(new[] { Key(virtualKey, 0), Key(virtualKey, KEYEVENTF_KEYUP) });
        }
        private static SendReport SendRepeatedVirtualKey(ushort virtualKey, int count)
        {
            var inputs = new List<INPUT>();
            for (int i = 0; i < count; i++) { inputs.Add(Key(virtualKey, 0)); inputs.Add(Key(virtualKey, KEYEVENTF_KEYUP)); }
            return Send(inputs.ToArray());
        }
        private static SendReport DeleteCharacters(int count)
        {
            var inputs = new List<INPUT>();
            for (int i = 0; i < count; i++) { inputs.Add(Key(0x08, 0)); inputs.Add(Key(0x08, KEYEVENTF_KEYUP)); }
            return Send(inputs.ToArray());
        }
        private static SendReport Send(INPUT[] inputs)
        {
            uint sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(INPUT)));
            int error = sent == inputs.Length ? 0 : Marshal.GetLastWin32Error();
            return new SendReport(inputs.Length, sent, error);
        }
        private static SendReport PasteText(string text)
        {
            int clipboardError = SetClipboardText(text);
            if (clipboardError != 0) return new SendReport(4, 0, clipboardError);
            return Send(new[] { Key(0x11, 0), Key(0x56, 0), Key(0x56, KEYEVENTF_KEYUP), Key(0x11, KEYEVENTF_KEYUP) });
        }

        private static int SetClipboardText(string text)
        {
            int error = 0;
            IDataObject previous = null;
            Thread thread = new Thread((ThreadStart)delegate
            {
                try
                {
                    previous = Clipboard.GetDataObject();
                    Clipboard.SetText(text, TextDataFormat.UnicodeText);
                }
                catch (Exception ex) { error = ex.HResult; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (error == 0 && previous != null) RestoreClipboardLater(previous);
            return error;
        }

        private static void RestoreClipboardLater(IDataObject previous)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                Thread.Sleep(2500);
                Thread thread = new Thread((ThreadStart)delegate
                {
                    try { Clipboard.SetDataObject(previous, true); }
                    catch { }
                });
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                thread.Join();
            });
        }
        private static INPUT Key(int key, uint flags) { return new INPUT { type = INPUT_KEYBOARD, u = new InputUnion { ki = new KEYBDINPUT { wVk = (ushort)(flags == KEYEVENTF_UNICODE || (flags & KEYEVENTF_UNICODE) != 0 ? 0 : key), wScan = (ushort)(flags == KEYEVENTF_UNICODE || (flags & KEYEVENTF_UNICODE) != 0 ? key : 0), dwFlags = flags, dwExtraInfo = new IntPtr(InjectionMarker) } } }; }
        [StructLayout(LayoutKind.Sequential)] private struct INPUT { public uint type; public InputUnion u; }
        [StructLayout(LayoutKind.Explicit)] private struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
            [FieldOffset(0)] public HARDWAREINPUT hi;
        }
        [StructLayout(LayoutKind.Sequential)] private struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)] private struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)] private struct HARDWAREINPUT { public uint uMsg; public ushort wParamL, wParamH; }
        [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint count, INPUT[] inputs, int size);
    }

    internal static class LayoutSwitcher
    {
        private const int WM_INPUTLANGCHANGEREQUEST = 0x0050;
        private const uint KLF_ACTIVATE = 0x00000001;
        private const string EnglishLayout = "00000409";
        private const string RussianLayout = "00000419";

        public static bool SwitchForegroundTo(KeyboardLayout layout)
        {
            return SwitchWindowTo(GetForegroundWindow(), layout);
        }

        public static bool SwitchWindowTo(IntPtr window, KeyboardLayout layout)
        {
            if (window == IntPtr.Zero) return false;
            IntPtr hkl = LoadKeyboardLayout(layout == KeyboardLayout.Russian ? RussianLayout : EnglishLayout, KLF_ACTIVATE);
            if (hkl == IntPtr.Zero) return false;
            return PostMessage(window, WM_INPUTLANGCHANGEREQUEST, IntPtr.Zero, hkl);
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)] private static extern IntPtr LoadKeyboardLayout(string pwszKLID, uint flags);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    }

    internal static class DiagnosticsLog
    {
        private static readonly object Sync = new object();

        public static void Write(string message)
        {
            try
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "AutoLayout.log");
                lock (Sync)
                    File.AppendAllText(path, DateTime.Now.ToString("s") + " " + message + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
        }
    }
}
