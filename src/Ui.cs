using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace AimpYandexMusic
{
    /// <summary>Выполнение в главном потоке AIMP и всплывающие подсказки.</summary>
    internal static class Ui
    {
        private static Control _ctl;

        public static void Init()
        {
            // чтобы после await код продолжался в главном потоке AIMP
            if (!(System.Threading.SynchronizationContext.Current is WindowsFormsSynchronizationContext))
                System.Threading.SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            _ctl = new Control();
            _ctl.CreateControl();
            var _ = _ctl.Handle; // окно создаётся в главном потоке — через него и возвращаемся
        }

        public static void Shutdown()
        {
            try { _ctl?.Dispose(); } catch { }
            _ctl = null;
        }

        public static void Post(Action a)
        {
            var c = _ctl;
            if (c == null || c.IsDisposed) return;
            try
            {
                c.BeginInvoke((MethodInvoker)(() =>
                {
                    try { a(); }
                    catch (Exception e) { Log.Error("Ошибка в интерфейсе", e); }
                }));
            }
            catch (Exception e)
            {
                Log.Error("Не удалось вернуться в главный поток", e);
            }
        }

        /// <summary>
        /// Выполнить в главном потоке AIMP и дождаться результата. AIMP отвечает AccessDenied,
        /// если плейлистами и плеером управляют из другого потока, поэтому все вызовы AIMP
        /// после сетевых запросов идут через этот метод.
        /// </summary>
        public static Task<T> OnUi<T>(Func<T> f)
        {
            var c = _ctl;
            if (c == null || c.IsDisposed) return Task.FromException<T>(new InvalidOperationException("Плагин остановлен"));
            if (!c.InvokeRequired)
            {
                try { return Task.FromResult(f()); }
                catch (Exception e) { return Task.FromException<T>(e); }
            }
            var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            try
            {
                c.BeginInvoke((MethodInvoker)(() =>
                {
                    try { tcs.SetResult(f()); }
                    catch (Exception e) { tcs.SetException(e); }
                }));
            }
            catch (Exception e)
            {
                tcs.TrySetException(e);
            }
            return tcs.Task;
        }

        public static Task OnUi(Action a) => OnUi(() => { a(); return true; });

        public static void Toast(string text, int ms = 2500, Action onClick = null) => Post(() => ToastForm.Show(text, ms, onClick));

        public static void Error(string title, string text) =>
            Post(() => MessageBox.Show(text, title, MessageBoxButtons.OK, MessageBoxIcon.Warning));

        public static void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception e) { Log.Error("Ссылка не открылась: " + url, e); }
        }

        public static Font Font(float size = 9f, FontStyle style = FontStyle.Regular) => new Font("Segoe UI", size, style);
    }

    /// <summary>Маленькое окошко в углу экрана, которое само исчезает.</summary>
    internal sealed class ToastForm : Form
    {
        private static ToastForm _current;

        private ToastForm(string text, int ms, Action onClick)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(32, 32, 32);
            Padding = new Padding(1);
            var label = new Label
            {
                Text = "Яндекс Музыка\n" + text,
                ForeColor = Color.White,
                Font = Ui.Font(10f),
                AutoSize = true,
                MaximumSize = new Size(420, 0),
                Padding = new Padding(12, 10, 12, 10),
                BackColor = Color.FromArgb(48, 48, 48)
            };
            Controls.Add(label);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            if (onClick != null) label.Cursor = Cursors.Hand;
            label.Click += (s, e) =>
            {
                Close();
                if (onClick != null)
                {
                    try { onClick(); }
                    catch (Exception ex) { Log.Error("Щелчок по сообщению", ex); }
                }
            };
            var timer = new Timer { Interval = ms };
            timer.Tick += (s, e) => { timer.Stop(); timer.Dispose(); Close(); };
            Shown += (s, e) =>
            {
                var wa = Screen.PrimaryScreen.WorkingArea;
                Location = new Point(wa.Right - Width - 16, wa.Bottom - Height - 16);
                timer.Start();
            };
        }

        protected override bool ShowWithoutActivation => true;

        public static void Show(string text, int ms, Action onClick = null)
        {
            try { _current?.Close(); } catch { }
            _current = new ToastForm(text, ms, onClick);
            _current.Show();
        }
    }
}
