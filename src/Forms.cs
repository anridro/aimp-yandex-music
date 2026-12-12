using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace AimpYandexMusic
{
    internal class BaseForm : Form
    {
        protected BaseForm(string title, int w, int h)
        {
            Text = title;
            Font = Ui.Font();
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(w, h);
            MinimizeBox = false;
            ShowInTaskbar = true;
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        }

        protected static Button Btn(string text, EventHandler click, int width = 0)
        {
            var b = new Button { Text = text, AutoSize = width == 0, Height = 30, Margin = new Padding(4) };
            if (width > 0) b.Width = width;
            b.Click += click;
            return b;
        }
    }

    // ================================================================ вход

    internal sealed class LoginForm : BaseForm
    {
        private readonly Label _info;
        private readonly TextBox _code;
        private readonly TextBox _token;
        private string _url = "https://ya.ru/device";
        private bool _closed;

        public LoginForm() : base("Вход в Яндекс Музыку", 460, 330)
        {
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, Padding = new Padding(14), WrapContents = false };
            _info = new Label { AutoSize = true, MaximumSize = new Size(420, 0), Text = "Получаю код входа…" };
            _code = new TextBox { ReadOnly = true, Font = Ui.Font(20f, FontStyle.Bold), Width = 220, TextAlign = HorizontalAlignment.Center, Margin = new Padding(4, 10, 4, 10) };
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            row.Controls.Add(Btn("Открыть страницу входа", (s, e) => Ui.OpenUrl(_url)));
            row.Controls.Add(Btn("Копировать код", (s, e) => { if (_code.Text != "") Clipboard.SetText(_code.Text); }));
            var hint = new Label
            {
                AutoSize = true, MaximumSize = new Size(420, 0), Margin = new Padding(4, 16, 4, 4), ForeColor = SystemColors.GrayText,
                Text = "Или вставьте готовый токен Яндекс Музыки (OAuth), если он у вас есть:"
            };
            _token = new TextBox { Width = 300, UseSystemPasswordChar = true };
            var row2 = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            row2.Controls.Add(_token);
            row2.Controls.Add(Btn("Войти по токену", async (s, e) =>
            {
                var t = _token.Text.Trim();
                if (t.Length < 10) { MessageBox.Show("Токен слишком короткий", Text); return; }
                await Complete(t);
            }));
            panel.Controls.AddRange(new Control[] { _info, _code, row, hint, row2 });
            Controls.Add(panel);
            Shown += async (s, e) => await Run();
            FormClosed += (s, e) => _closed = true;
        }

        private async Task Run()
        {
            var api = Plugin.Instance.Api;
            try
            {
                var st = await Task.Run(() => api.LoginStart());
                _url = st.url;
                _code.Text = st.userCode;
                _info.Text = "1. Нажмите «Открыть страницу входа» (" + st.url + ").\n2. Войдите в Яндекс и введите код ниже.\n3. Вернитесь сюда — вход завершится сам.";
                Ui.OpenUrl(st.url);
                var until = DateTime.UtcNow.AddSeconds(st.expires);
                while (!_closed && DateTime.UtcNow < until)
                {
                    await Task.Delay(st.interval * 1000);
                    if (_closed) return;
                    string tok;
                    try { tok = await Task.Run(() => api.LoginPoll(st.deviceCode)); }
                    catch (YandexException ex) { _info.Text = "Яндекс отказал во входе: " + ex.Message; Log.Error("Вход: " + ex.Message); return; }
                    if (tok != null) { await Complete(tok); return; }
                }
                if (!_closed) _info.Text = "Код устарел. Закройте окно и попробуйте снова.";
            }
            catch (Exception ex)
            {
                Log.Error("Вход не начался", ex);
                if (!_closed) _info.Text = "Не получилось начать вход: " + ex.Message;
            }
        }

        private async Task Complete(string token)
        {
            var s = Plugin.Instance.Settings;
            s.Token = token;
            try
            {
                var login = await Task.Run(() => Plugin.Instance.Api.RefreshAccount());
                Log.Info("Вход выполнен: " + login + (s.HasPlus ? " (Плюс)" : " (без Плюса)"));
                if (!_closed) Close();
                Plugin.Instance.OnLoggedIn();
            }
            catch (Exception ex)
            {
                s.Token = "";
                s.Save();
                Log.Error("Токен не подошёл", ex);
                if (!_closed) _info.Text = "Войти не удалось: " + ex.Message;
            }
        }
    }

    // ================================================================ список треков (поиск, плейлист)

    internal class TrackListView : ListView
    {
        public List<Track> Tracks = new List<Track>();

        public TrackListView()
        {
            View = View.Details;
            FullRowSelect = true;
            HideSelection = false;
            Dock = DockStyle.Fill;
            Columns.Add("Название", 260);
            Columns.Add("Исполнитель", 180);
            Columns.Add("Альбом", 160);
            Columns.Add("Время", 60, HorizontalAlignment.Right);
        }

        public void SetTracks(List<Track> tracks)
        {
            Tracks = tracks;
            BeginUpdate();
            Items.Clear();
            foreach (var t in tracks)
            {
                var it = new ListViewItem(new[] { t.Title, t.Artist, t.Album, Track.FormatDuration(t.DurationSec) });
                if (!t.Available) it.ForeColor = SystemColors.GrayText;
                Items.Add(it);
            }
            EndUpdate();
        }

        public int SelectedIndex => SelectedIndices.Count > 0 ? SelectedIndices[0] : -1;

        public List<Track> SelectedTracks => SelectedIndices.Cast<int>().Select(i => Tracks[i]).ToList();
    }

    internal sealed class SearchForm : BaseForm
    {
        private readonly TextBox _query;
        private readonly TrackListView _list;
        private readonly Label _status;
        private string _lastQuery = "";

        public SearchForm() : base("Яндекс Музыка — поиск", 720, 480)
        {
            var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(6), WrapContents = false };
            _query = new TextBox { Width = 420, Margin = new Padding(4, 8, 4, 4) };
            _query.KeyDown += async (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await Find(); } };
            top.Controls.Add(_query);
            top.Controls.Add(Btn("Найти", async (s, e) => await Find()));
            _list = new TrackListView();
            _list.DoubleClick += (s, e) => PlayFrom(_list.SelectedIndex);
            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(6) };
            bottom.Controls.Add(Btn("▶ Играть с выбранного", (s, e) => PlayFrom(Math.Max(0, _list.SelectedIndex))));
            bottom.Controls.Add(Btn("+ В конец текущего плейлиста", (s, e) => Plugin.Instance.AppendToActive(_list.SelectedTracks.Count > 0 ? _list.SelectedTracks : _list.Tracks)));
            bottom.Controls.Add(Btn("♥ Мне нравится", async (s, e) => { foreach (var t in _list.SelectedTracks) await Plugin.Instance.SetLike(t.Id, true); }));
            _status = new Label { AutoSize = true, Margin = new Padding(10, 12, 4, 4), ForeColor = SystemColors.GrayText };
            bottom.Controls.Add(_status);
            Controls.Add(_list);
            Controls.Add(top);
            Controls.Add(bottom);
            Shown += (s, e) => _query.Focus();
        }

        private async Task Find()
        {
            var q = _query.Text.Trim();
            if (q == "") return;
            _status.Text = "Ищу…";
            try
            {
                var res = await Task.Run(() => Plugin.Instance.Api.Search(q));
                _lastQuery = q;
                _list.SetTracks(res);
                _status.Text = res.Count == 0 ? "Ничего не найдено" : "Найдено: " + res.Count + ". Двойной щелчок — играть.";
            }
            catch (Exception ex)
            {
                Log.Error("Поиск «" + q + "»", ex);
                _status.Text = "Ошибка: " + ex.Message;
            }
        }

        private void PlayFrom(int index)
        {
            if (_list.Tracks.Count == 0 || index < 0) return;
            Plugin.Instance.PlayTracks("Яндекс: поиск «" + _lastQuery + "»", _list.Tracks, index, filterAi: true);
        }
    }

    // ================================================================ мои плейлисты

    internal sealed class PlaylistsForm : BaseForm
    {
        private readonly ListView _list;
        private readonly Label _status;
        private List<(string owner, string kind, string title, long count)> _items = new List<(string, string, string, long)>();

        public PlaylistsForm() : base("Яндекс Музыка — мои плейлисты", 460, 440)
        {
            _list = new ListView { View = View.Details, FullRowSelect = true, Dock = DockStyle.Fill, HideSelection = false };
            _list.Columns.Add("Плейлист", 320);
            _list.Columns.Add("Треков", 70, HorizontalAlignment.Right);
            _list.DoubleClick += (s, e) => Open();
            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(6) };
            bottom.Controls.Add(Btn("▶ Открыть и играть", (s, e) => Open()));
            bottom.Controls.Add(Btn("Обновить", async (s, e) => await Reload()));
            _status = new Label { AutoSize = true, Margin = new Padding(10, 12, 4, 4), ForeColor = SystemColors.GrayText };
            bottom.Controls.Add(_status);
            Controls.Add(_list);
            Controls.Add(bottom);
            Shown += async (s, e) => await Reload();
        }

        private async Task Reload()
        {
            _status.Text = "Загружаю…";
            try
            {
                _items = await Task.Run(() => Plugin.Instance.Api.Playlists());
                _list.BeginUpdate();
                _list.Items.Clear();
                _list.Items.Add(new ListViewItem(new[] { "♥ Мне нравится", "" }));
                foreach (var p in _items) _list.Items.Add(new ListViewItem(new[] { p.title, p.count.ToString() }));
                _list.EndUpdate();
                _status.Text = "Двойной щелчок — открыть в AIMP";
            }
            catch (Exception ex)
            {
                Log.Error("Список плейлистов", ex);
                _status.Text = "Ошибка: " + ex.Message;
            }
        }

        private void Open()
        {
            if (_list.SelectedIndices.Count == 0) return;
            var i = _list.SelectedIndices[0];
            if (i == 0) Plugin.Instance.OpenLikes();
            else
            {
                var p = _items[i - 1];
                Plugin.Instance.OpenPlaylist(p.owner, p.kind, p.title);
            }
        }
    }

    // ================================================================ настройки

    internal sealed class SettingsForm : BaseForm
    {
        private readonly Label _account;
        private readonly Button _loginBtn;
        private readonly ComboBox _quality;
        private readonly ComboBox _ai;
        private readonly CheckBox _auto;
        private readonly CheckBox _beta;
        private readonly Label _updStatus;

        public SettingsForm() : base("Яндекс Музыка — настройки", 480, 540)
        {
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            var s = Plugin.Instance.Settings;
            var p = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, Padding = new Padding(14), WrapContents = false, AutoScroll = true };

            p.Controls.Add(Head("Аккаунт"));
            _account = new Label { AutoSize = true, MaximumSize = new Size(440, 0) };
            p.Controls.Add(_account);
            _loginBtn = Btn("", (o, e) =>
            {
                if (Plugin.Instance.Settings.LoggedIn) Plugin.Instance.Logout();
                else Plugin.Instance.ShowLogin();
                Close();
            });
            p.Controls.Add(_loginBtn);

            p.Controls.Add(Head("Воспроизведение"));
            p.Controls.Add(new Label { AutoSize = true, Text = "Качество:" });
            _quality = Combo(Settings.QualityName(Quality.Economy), Settings.QualityName(Quality.High), Settings.QualityName(Quality.Lossless) + " — если у трека нет FLAC, играет MP3 320");
            _quality.SelectedIndex = (int)s.Quality;
            p.Controls.Add(_quality);
            p.Controls.Add(new Label { AutoSize = true, Text = "Музыка, созданная ИИ (по пометкам Яндекса):" });
            _ai = Combo("Играть всё", "Пропускать треки с пометкой «ИИ» и «частично ИИ»", "Пропускать всё, где есть пометка об ИИ (и «возможно»)");
            _ai.SelectedIndex = (int)s.Ai;
            p.Controls.Add(_ai);

            p.Controls.Add(Head("Горячие клавиши"));
            p.Controls.Add(new Label
            {
                AutoSize = true, MaximumSize = new Size(440, 0), ForeColor = SystemColors.GrayText,
                Text = "Лайк, дизлайк, «Моя волна» и смена качества — горячими клавишами, даже когда AIMP свёрнут: " +
                       "Настройки AIMP → Горячие клавиши → группа «Яндекс Музыка». " +
                       "А ещё — правый щелчок по треку в плейлисте и меню значка AIMP в трее."
            });

            p.Controls.Add(Head("Обновления"));
            _auto = new CheckBox { AutoSize = true, Text = "Проверять обновления (при запуске AIMP и каждые 6 часов)", Checked = s.AutoUpdate };
            _beta = new CheckBox { AutoSize = true, Text = "Получать бета-версии", Checked = s.BetaUpdates };
            p.Controls.Add(_auto);
            p.Controls.Add(_beta);
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            row.Controls.Add(Btn("Проверить сейчас", async (o, e) =>
            {
                Apply();
                _updStatus.Text = "Проверяю…";
                _updStatus.Text = await Plugin.Instance.CheckUpdates(manual: true);
            }));
            _updStatus = new Label { AutoSize = true, Margin = new Padding(6, 12, 4, 4), ForeColor = SystemColors.GrayText, Text = "Версия " + BuildInfo.Version + " (" + Updater.Arch + ")" };
            row.Controls.Add(_updStatus);
            p.Controls.Add(row);

            p.Controls.Add(Head("Помощь"));
            p.Controls.Add(Btn("♥ Поддержать автора", (o, e) => Plugin.Instance.ShowDonate()));
            p.Controls.Add(Btn("Самодиагностика и отчёт об ошибке", async (o, e) =>
            {
                Apply();
                var f = new ReportForm();
                f.Show();
                await f.Run();
            }));

            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
            bottom.Controls.Add(Btn("Закрыть", (o, e) => Close(), 100));
            Controls.Add(p);
            Controls.Add(bottom);
            FormClosing += (o, e) => Apply();
            UpdateAccount();
        }

        private static Label Head(string text) =>
            new Label { AutoSize = true, Text = text, Font = Ui.Font(10f, FontStyle.Bold), Margin = new Padding(0, 12, 0, 4) };

        private static ComboBox Combo(params string[] items)
        {
            var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 430 };
            c.Items.AddRange(items);
            return c;
        }

        private void UpdateAccount()
        {
            var s = Plugin.Instance.Settings;
            if (s.LoggedIn)
            {
                _account.Text = "Вы вошли как " + s.Login + ". " + (s.HasPlus ? "Яндекс Плюс есть — треки целиком." : "Яндекс Плюса нет — Яндекс отдаёт только отрывки треков.");
                _loginBtn.Text = "Выйти";
            }
            else
            {
                _account.Text = "Вход не выполнен.";
                _loginBtn.Text = "Войти…";
            }
        }

        private void Apply()
        {
            var s = Plugin.Instance.Settings;
            s.Ai = (AiMode)Math.Max(0, _ai.SelectedIndex);
            s.AutoUpdate = _auto.Checked;
            s.BetaUpdates = _beta.Checked;
            s.Save();
            var q = (Quality)Math.Max(0, _quality.SelectedIndex);
            if (q != s.Quality) Plugin.Instance.SetQuality(q);
        }
    }

    // ================================================================ отчёт об ошибке

    internal sealed class ReportForm : BaseForm
    {
        private readonly TextBox _text;

        public ReportForm() : base("Яндекс Музыка — самодиагностика", 640, 520)
        {
            _text = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Dock = DockStyle.Fill, Font = new Font("Consolas", 9f), Text = "Проверяю…" };
            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(6) };
            bottom.Controls.Add(Btn("Копировать", (s, e) => Clipboard.SetText(_text.Text)));
            bottom.Controls.Add(Btn("Отправить на GitHub", (s, e) => Send()));
            bottom.Controls.Add(new Label
            {
                AutoSize = true, MaximumSize = new Size(360, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(8, 6, 4, 4),
                Text = "В отчёте нет токена и названий ваших плейлистов. Отчёт на GitHub виден всем — проверьте текст."
            });
            Controls.Add(_text);
            Controls.Add(bottom);
        }

        public async Task Run()
        {
            _text.Text = await Plugin.Instance.BuildReport();
            _text.SelectionStart = 0;
        }

        private void Send()
        {
            Clipboard.SetText(_text.Text);
            var body = "Опишите, что случилось:\n\n\n---\nПолный отчёт самодиагностики скопирован в буфер обмена — вставьте его сюда (Ctrl+V).\n";
            var url = "https://github.com/" + BuildInfo.Repo + "/issues/new?title=" + Uri.EscapeDataString("Ошибка в плагине " + BuildInfo.Version) +
                      "&body=" + Uri.EscapeDataString(body);
            MessageBox.Show("Откроется страница GitHub (нужен аккаунт GitHub). Опишите проблему, вставьте отчёт из буфера обмена (Ctrl+V) и нажмите «Create».", Text);
            Ui.OpenUrl(url);
        }
    }
}
