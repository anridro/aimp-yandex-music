using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using AIMP.SDK;
using AIMP.SDK.Actions.Objects;
using AIMP.SDK.FileManager.Objects;
using AIMP.SDK.MenuManager;
using AIMP.SDK.MenuManager.Objects;
using AIMP.SDK.MessageDispatcher;
using AIMP.SDK.PlayList.Objects;

namespace AimpYandexMusic
{
    [AimpPlugin("Яндекс Музыка", "anridro", BuildInfo.Version,
        AimpPluginType = AimpPluginType.Addons,
        Description = "Яндекс Музыка в AIMP: Моя волна, Мне нравится, плейлисты, поиск, чарт",
        FullDescription = "Слушайте Яндекс Музыку прямо в AIMP: «Моя волна», «Мне нравится», ваши плейлисты, поиск и чарт, " +
                          "лайк и дизлайк текущего трека, пропуск музыки, созданной ИИ. Меню: Утилиты → Яндекс Музыка. " +
                          "https://github.com/anridro/aimp-yandex-music")]
    public sealed class Plugin : AimpPlugin
    {
        internal static Plugin Instance;
        internal Settings Settings;
        internal YandexApi Api;

        private const string WaveName = "Яндекс: Моя волна";
        private readonly List<object> _keepAlive = new List<object>(); // меню и действия должны жить, пока жив плагин
        private readonly HashSet<string> _likes = new HashSet<string>();
        private MessageHook _hook;
        private Timer _saveTimer;
        private Timer _updateTimer;
        private const int UpdateEvery = 6 * 3600 * 1000;
        private string _updateNotified; // о какой версии уже сообщили в этом запуске AIMP
        private bool _updateBusy;
        private string _waveBatch;
        private bool _waveLoading;
        private string _currentId;
        private DateTime _lastPlaybackError = DateTime.MinValue;
        private int _failStreak;
        private LoginForm _loginForm;
        private SearchForm _searchForm;
        private PlaylistsForm _playlistsForm;
        private SettingsForm _settingsForm;
        private DonateForm _donateForm;

        public override void Initialize()
        {
            Instance = this;
            var profile = Player.Core.GetPath(AimpCorePathType.Profile);
            Log.Init(profile);
            Log.Info("Запуск " + BuildInfo.Version + " (" + Updater.Arch + "), AIMP " + AimpVersionText() + ", папка " + Updater.PluginDir);
            Settings = new Settings(profile);
            TrackCache.Init(profile);
            Api = new YandexApi(Settings);
            Ui.Init();
            Updater.CleanupOldFiles();

            Register(new YandexFileSystem(() => Api), "файловая система yandexmusic://");
            Register(new YandexFileInfoProvider(), "сведения о треках");

            BuildMenu(ParentMenuType.CommonUtilities, "main.");
            BuildMenu(ParentMenuType.PlayerTray, "tray.");
            BuildQuickLikeMenu(ParentMenuType.PlayerTray, "trayquick.");
            BuildPlaylistContextMenu();
            RegisterActions();

            _hook = new MessageHook(this);
            Player.ServiceMessageDispatcher.Hook(_hook);

            _saveTimer = new Timer { Interval = 60000 };
            _saveTimer.Tick += (s, e) => TrackCache.Save();
            _saveTimer.Start();

            // проверка обновлений: через 30 с после запуска AIMP, затем каждые 6 часов
            _updateTimer = new Timer { Interval = 30000 };
            _updateTimer.Tick += async (s, e) =>
            {
                var first = _updateTimer.Interval != UpdateEvery;
                _updateTimer.Interval = UpdateEvery;
                if (Settings.AutoUpdate) await AutoCheckUpdates();
                if (first) Safe("напоминание", DonateReminder);
            };
            _updateTimer.Start();

            if (Settings.LoggedIn) RefreshLikes();
        }

        public override void Dispose()
        {
            try
            {
                _saveTimer?.Stop();
                _updateTimer?.Stop();
                TrackCache.Save();
                Settings?.Save();
                if (_hook != null) Player.ServiceMessageDispatcher.Unhook(_hook);
                foreach (var f in new Form[] { _loginForm, _searchForm, _playlistsForm, _settingsForm, _donateForm })
                    if (f != null && !f.IsDisposed) f.Close();
                Ui.Shutdown();
                Log.Info("Остановка");
            }
            catch (Exception e)
            {
                Log.Error("Ошибка при выключении", e);
            }
            Instance = null;
        }

        private void Register(IAimpExtension ext, string what)
        {
            var r = Player.Core.RegisterExtension(ext);
            _keepAlive.Add(ext);
            if (r.ResultType != ActionResultType.OK) Log.Error("AIMP не принял расширение «" + what + "»: " + r.ResultType);
        }

        private string AimpVersionText()
        {
            try
            {
                var v = Player.Version;
                return v.Major + "." + v.Minor.ToString("00") + "." + v.Build;
            }
            catch { return "?"; }
        }

        // ================================================================ меню и горячие клавиши

        private IAimpMenuItem NewItem(string id, string name, Action click)
        {
            var r = Player.Core.CreateObject<IAimpMenuItem>();
            var item = r.Result as IAimpMenuItem ?? throw new InvalidOperationException("AIMP не создал пункт меню: " + r.ResultType);
            item.Id = "anridro.yandexmusic." + id;
            item.Name = name;
            if (click != null) item.OnExecute += (s, e) => Safe(name, click);
            _keepAlive.Add(item);
            return item;
        }

        private IAimpMenuItem Child(IAimpMenuItem parent, string id, string name, Action click)
        {
            var item = NewItem(id, name, click);
            item.Parent = parent;
            var r = Player.ServiceMenuManager.Add(item);
            if (r.ResultType != ActionResultType.OK) Log.Error("Пункт меню «" + name + "» не добавлен: " + r.ResultType);
            return item;
        }

        private void BuildMenu(ParentMenuType where, string prefix)
        {
            try
            {
                var root = NewItem(prefix + "root", "Яндекс Музыка", null);
                var r = Player.ServiceMenuManager.Add(where, root);
                if (r.ResultType != ActionResultType.OK) { Log.Error("Меню " + where + " не добавлено: " + r.ResultType); return; }

                // играющий трек — наверху, как в меню трека в плейлисте
                var like = Child(root, prefix + "like", "♥ Мне нравится", ToggleLikeCurrent);
                like.OnShow += (s, e) => Safe("меню", () =>
                {
                    var id = CurrentId();
                    bool liked;
                    lock (_likes) liked = id != null && _likes.Contains(id);
                    like.Visible = id != null;
                    like.Name = liked ? "♥ Убрать из «Мне нравится»" : "♥ Мне нравится";
                });
                var dislike = Child(root, prefix + "dislike", "✕ Не нравится — пропустить", DislikeCurrent);
                dislike.OnShow += (s, e) => Safe("меню", () => dislike.Visible = CurrentId() != null);
                var artist = Child(root, prefix + "artist", "Перейти к исполнителю", () => GoToArtist(CurrentId()));
                artist.OnShow += (s, e) => Safe("меню", () =>
                {
                    var id = CurrentId();
                    var t = TrackCache.Get(id);
                    var name = t?.FirstArtist ?? t?.Artist;
                    artist.Visible = id != null;
                    artist.Name = string.IsNullOrEmpty(name) ? "Перейти к исполнителю" : "Перейти к исполнителю: " + Short(name);
                });
                var album = Child(root, prefix + "album", "Перейти к альбому", () => GoToAlbum(CurrentId()));
                album.OnShow += (s, e) => Safe("меню", () =>
                {
                    var id = CurrentId();
                    var t = TrackCache.Get(id);
                    album.Visible = id != null;
                    album.Name = string.IsNullOrEmpty(t?.Album) ? "Перейти к альбому" : "Перейти к альбому: " + Short(t.Album);
                });
                var sepTrack = Child(root, prefix + "sep0", "-", null);
                sepTrack.OnShow += (s, e) => Safe("меню", () => sepTrack.Visible = CurrentId() != null);
                Child(root, prefix + "wave", "Моя волна", StartWave);
                Child(root, prefix + "likes", "Мне нравится", OpenLikes);
                Child(root, prefix + "playlists", "Мои плейлисты…", ShowPlaylists);
                Child(root, prefix + "chart", "Чарт", OpenChart);
                Child(root, prefix + "search", "Поиск…", ShowSearch);
                var quality = Child(root, prefix + "quality", "Качество", null);
                foreach (var q in new[] { Quality.Lossless, Quality.High, Quality.Economy })
                {
                    var qq = q;
                    var qi = Child(quality, prefix + "quality." + (int)q, Settings.QualityName(q), () => SetQuality(qq));
                    qi.Style = MenuItemStyle.RadioBox;
                    qi.OnShow += (s, e) => Safe("меню", () => qi.Checked = Settings.Quality == qq);
                }
                quality.OnShow += (s, e) => Safe("меню", () => quality.Name = "Качество: " + Settings.QualityName(Settings.Quality));
                Child(root, prefix + "sep2", "-", null);
                Child(root, prefix + "settings", "Настройки…", ShowSettings);
                var login = Child(root, prefix + "login", "Войти…", () => { if (Settings.LoggedIn) Logout(); else ShowLogin(); });
                login.OnShow += (s, e) => Safe("меню", () => login.Name = Settings.LoggedIn ? "Выйти (" + Settings.Login + ")" : "Войти…");
                Child(root, prefix + "sep3", "-", null);
                Child(root, prefix + "donate", "♥ Поддержать автора…", ShowDonate);
            }
            catch (Exception e)
            {
                Log.Error("Меню не построено", e);
            }
        }

        /// <summary>«♥ / ✕» для играющего трека сразу на первом уровне меню (трей) — без захода в подменю.</summary>
        private void BuildQuickLikeMenu(ParentMenuType where, string prefix)
        {
            try
            {
                var like = NewItem(prefix + "like", "♥ Мне нравится", () => ToggleLikeCurrent());
                like.OnShow += (s, e) => Safe("меню", () =>
                {
                    var id = CurrentId();
                    bool liked;
                    lock (_likes) liked = id != null && _likes.Contains(id);
                    like.Visible = id != null;
                    like.Name = liked ? "♥ Убрать из «Мне нравится»" : "♥ Мне нравится";
                });
                var dislike = NewItem(prefix + "dislike", "✕ Не нравится — пропустить", DislikeCurrent);
                dislike.OnShow += (s, e) => Safe("меню", () => dislike.Visible = CurrentId() != null);
                foreach (var it in new[] { like, dislike })
                {
                    var r = Player.ServiceMenuManager.Add(where, it);
                    if (r.ResultType != ActionResultType.OK) Log.Error("Пункт «" + it.Name + "» в меню " + where + " не добавлен: " + r.ResultType);
                }
            }
            catch (Exception e)
            {
                Log.Error("Быстрые пункты меню не добавлены", e);
            }
        }

        /// <summary>
        /// Правый щелчок по трекам в плейлисте → подменю «Яндекс Музыка»: лайк, дизлайк выделенных,
        /// переход к исполнителю и альбому. Подменю видно, только если выделены треки Яндекса.
        /// </summary>
        private void BuildPlaylistContextMenu()
        {
            try
            {
                var root = NewItem("ctx.root", "Яндекс Музыка", null);
                root.OnShow += (s, e) => Safe("меню", () => root.Visible = SelectedIds().Count > 0);
                var r = Player.ServiceMenuManager.Add(ParentMenuType.PlayerPlaylistContextFunctions, root);
                if (r.ResultType != ActionResultType.OK) { Log.Error("Меню плейлиста не добавлено: " + r.ResultType); return; }

                var like = Child(root, "ctx.like", "♥ Мне нравится", () => LikeSelected());
                like.OnShow += (s, e) => Safe("меню", () =>
                {
                    var ids = SelectedIds();
                    bool allLiked;
                    lock (_likes) allLiked = ids.Count > 0 && ids.All(_likes.Contains);
                    like.Name = allLiked ? "♥ Убрать из «Мне нравится»" : ids.Count > 1 ? "♥ Мне нравится (" + ids.Count + ")" : "♥ Мне нравится";
                });
                var dislike = Child(root, "ctx.dislike", "✕ Не нравится", () => DislikeSelected());
                dislike.OnShow += (s, e) => Safe("меню", () =>
                {
                    var n = SelectedIds().Count;
                    dislike.Name = n > 1 ? "✕ Не нравится (" + n + ")" : "✕ Не нравится";
                });
                Child(root, "ctx.sep", "-", null);
                var artist = Child(root, "ctx.artist", "Перейти к исполнителю", () => GoToArtist(SelectedIds().FirstOrDefault()));
                artist.OnShow += (s, e) => Safe("меню", () =>
                {
                    var t = TrackCache.Get(SelectedIds().FirstOrDefault());
                    var name = t?.FirstArtist ?? t?.Artist;
                    artist.Name = string.IsNullOrEmpty(name) ? "Перейти к исполнителю" : "Перейти к исполнителю: " + Short(name);
                });
                var album = Child(root, "ctx.album", "Перейти к альбому", () => GoToAlbum(SelectedIds().FirstOrDefault()));
                album.OnShow += (s, e) => Safe("меню", () =>
                {
                    var t = TrackCache.Get(SelectedIds().FirstOrDefault());
                    album.Name = string.IsNullOrEmpty(t?.Album) ? "Перейти к альбому" : "Перейти к альбому: " + Short(t.Album);
                });
            }
            catch (Exception e)
            {
                Log.Error("Меню плейлиста не построено", e);
            }
        }

        private static string Short(string s) => s.Length > 40 ? s.Substring(0, 39) + "…" : s;

        /// <summary>Свежие сведения о треке (в кэше может не быть id исполнителя и альбома).</summary>
        private async Task<Track> FreshTrack(string id)
        {
            var t = TrackCache.Get(id);
            if (t != null && !string.IsNullOrEmpty(t.ArtistId) && !string.IsNullOrEmpty(t.AlbumId)) return t;
            var list = await Task.Run(() => Api.Tracks(new List<string> { id }));
            var f = list.FirstOrDefault() ?? throw new YandexException("Яндекс не нашёл трек " + id);
            TrackCache.Put(list);
            return f;
        }

        /// <summary>Открыть плейлист «Яндекс: исполнитель» (популярное) — не прерывая то, что играет.</summary>
        private void GoToArtist(string id)
        {
            if (id == null) { Ui.Toast("Сейчас играет не трек из Яндекс Музыки"); return; }
            if (NeedLogin()) return;
            Run("Исполнитель", async () =>
            {
                var t = await FreshTrack(id);
                if (string.IsNullOrEmpty(t.ArtistId)) { Ui.Toast("У трека не указан исполнитель"); return; }
                var name = t.FirstArtist ?? t.Artist ?? "исполнитель";
                Ui.Toast("Открываю: " + name + "…");
                var tracks = await Task.Run(() => Api.ArtistTracks(t.ArtistId));
                await PlayTracksAsync("Яндекс: " + name, tracks, 0, filterAi: true, play: false);
            });
        }

        /// <summary>Открыть плейлист «Яндекс: альбом — исполнитель» — не прерывая то, что играет.</summary>
        private void GoToAlbum(string id)
        {
            if (id == null) { Ui.Toast("Сейчас играет не трек из Яндекс Музыки"); return; }
            if (NeedLogin()) return;
            Run("Альбом", async () =>
            {
                var t = await FreshTrack(id);
                if (string.IsNullOrEmpty(t.AlbumId)) { Ui.Toast("У трека не указан альбом"); return; }
                Ui.Toast("Открываю альбом «" + (t.Album ?? "") + "»…");
                var album = await Task.Run(() => Api.Album(t.AlbumId));
                var artist = t.FirstArtist ?? t.Artist;
                var name = "Яндекс: " + album.title + (string.IsNullOrEmpty(artist) ? "" : " — " + artist);
                await PlayTracksAsync(name, album.tracks, 0, filterAi: true, play: false);
            });
        }

        /// <summary>Треки Яндекса, выделенные в текущем плейлисте.</summary>
        private List<string> SelectedIds()
        {
            try
            {
                var r = Player.ServicePlaylistManager.GetActivePlaylist();
                if (r.ResultType != ActionResultType.OK || r.Result == null) return new List<string>();
                var files = r.Result.GetFiles(PlaylistGetFilesFlag.SelectedOnly);
                if (files.ResultType != ActionResultType.OK || files.Result == null) return new List<string>();
                return files.Result.Select(Track.IdFromUri).Where(x => x != null).Distinct().ToList();
            }
            catch
            {
                return new List<string>();
            }
        }

        private void LikeSelected()
        {
            var ids = SelectedIds();
            if (ids.Count == 0 || NeedLogin()) return;
            bool allLiked;
            lock (_likes) allLiked = ids.All(_likes.Contains);
            if (ids.Count == 1) { _ = SetLike(ids[0], !allLiked); return; }
            var on = !allLiked;
            Run(on ? "Мне нравится" : "Убрать лайки", async () =>
            {
                foreach (var id in ids) await Task.Run(() => Api.Like(id, on));
                lock (_likes) foreach (var id in ids) { if (on) _likes.Add(id); else _likes.Remove(id); }
                Ui.Toast((on ? "♥ Добавлено в «Мне нравится»: " : "Убрано из «Мне нравится»: ") + ids.Count + " трек(ов)");
                HotkeyTip();
            });
        }

        private void DislikeSelected()
        {
            var ids = SelectedIds();
            if (ids.Count == 0 || NeedLogin()) return;
            var current = CurrentId();
            Run("Не нравится", async () =>
            {
                foreach (var id in ids) await Task.Run(() => Api.Dislike(id));
                lock (_likes) foreach (var id in ids) _likes.Remove(id);
                Ui.Toast("✕ Больше не предложу " + (ids.Count == 1 ? TrackName(ids[0]) : ids.Count + " трек(ов)"));
                if (current != null && ids.Contains(current))
                    await Ui.OnUi(() => { if (CurrentId() == current) Player.ServicePlayer.GoToNext(); });
            });
        }

        /// <summary>Один раз подсказать, что лайк можно ставить горячей клавишей.</summary>
        private void HotkeyTip()
        {
            if (Settings.HotkeyTipShown) return;
            Settings.HotkeyTipShown = true;
            Settings.Save();
            Ui.Toast("Совет: лайк и дизлайк можно ставить горячей клавишей, даже когда AIMP свёрнут.\n" +
                     "Настройки AIMP → Горячие клавиши → «Яндекс Музыка».", 12000);
        }

        private void RegisterActions()
        {
            void Act(string id, string name, Action run)
            {
                try
                {
                    var a = Player.Core.CreateObject<IAimpAction>().Result as IAimpAction;
                    if (a == null) return;
                    a.Id = "anridro.yandexmusic.action." + id;
                    a.Name = name;
                    a.GroupName = "Яндекс Музыка";
                    a.OnExecute += (s, e) => Safe(name, run);
                    Player.ServiceActionManager.Register(a);
                    _keepAlive.Add(a);
                }
                catch (Exception e)
                {
                    Log.Error("Действие «" + name + "» не зарегистрировано", e);
                }
            }

            Act("like", "Мне нравится / убрать (текущий трек)", () => { Settings.HotkeyTipShown = true; ToggleLikeCurrent(); });
            Act("dislike", "Не нравится — пропустить", () => { Settings.HotkeyTipShown = true; DislikeCurrent(); });
            Act("wave", "Запустить «Мою волну»", StartWave);
            Act("quality", "Переключить качество (FLAC → 320 → 192)", () =>
                SetQuality(Settings.Quality == Quality.Lossless ? Quality.High : Settings.Quality == Quality.High ? Quality.Economy : Quality.Lossless));
        }

        private static void Safe(string what, Action a)
        {
            try { a(); }
            catch (Exception e)
            {
                Log.Error(what, e);
                Ui.Toast(what + ": " + e.Message, 5000);
            }
        }

        /// <summary>Фоновая задача с сообщением об ошибке. Продолжения выполняются в главном потоке AIMP.</summary>
        private static async void Run(string what, Func<Task> work)
        {
            try { await work(); }
            catch (Exception e)
            {
                Log.Error(what, e);
                Ui.Toast(what + ": " + e.Message, 6000);
            }
        }

        private bool NeedLogin()
        {
            if (Settings.LoggedIn) return false;
            ShowLogin();
            return true;
        }

        private static T ShowSingle<T>(ref T form, Func<T> make) where T : Form
        {
            if (form == null || form.IsDisposed) form = make();
            form.Show();
            if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
            form.Activate();
            return form;
        }

        internal void ShowLogin() => ShowSingle(ref _loginForm, () => new LoginForm());
        private void ShowSearch() { if (!NeedLogin()) ShowSingle(ref _searchForm, () => new SearchForm()); }
        private void ShowPlaylists() { if (!NeedLogin()) ShowSingle(ref _playlistsForm, () => new PlaylistsForm()); }
        private void ShowSettings() => ShowSingle(ref _settingsForm, () => new SettingsForm());
        internal void ShowDonate() => ShowSingle(ref _donateForm, () => new DonateForm());

        /// <summary>Один раз, через месяц после первого запуска — как в Qwidamp.</summary>
        private void DonateReminder()
        {
            if (Settings.DonateAsked) return;
            if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() - Settings.FirstRun < 30L * 24 * 3600) return;
            Settings.DonateAsked = true;
            Settings.Save();
            var ans = MessageBox.Show("Вы пользуетесь Яндекс Музыкой в AIMP уже месяц — спасибо!\n\n" + Donate.Why +
                                      "\n(Qwidamp: " + Donate.QwidampUrl + ")" +
                                      "\n\nПоддержать автора? Это окно больше не появится.",
                "Нравится плагин?", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if (ans == DialogResult.Yes) ShowDonate();
        }

        // ================================================================ вход

        internal void OnLoggedIn()
        {
            Ui.Toast("Вы вошли как " + Settings.Login + (Settings.HasPlus ? "" : "\nЯндекс Плюса нет — будут играть только отрывки треков"), 5000);
            RefreshLikes();
        }

        internal void Logout()
        {
            Settings.Token = "";
            Settings.Uid = "";
            Settings.Login = "";
            Settings.HasPlus = false;
            Settings.Save();
            lock (_likes) _likes.Clear();
            Log.Info("Выход из аккаунта");
            Ui.Toast("Вы вышли из Яндекс Музыки");
        }

        private void RefreshLikes()
        {
            Run("Список лайков", async () =>
            {
                if (string.IsNullOrEmpty(Settings.Uid)) await Task.Run(() => Api.RefreshAccount());
                var ids = await Task.Run(() => Api.LikeIds());
                lock (_likes)
                {
                    _likes.Clear();
                    foreach (var x in ids) _likes.Add(x.Split(':')[0]);
                }
            });
        }

        // ================================================================ плейлисты AIMP

        private IAimpPlaylist FindPlaylist(string name)
        {
            var r = Player.ServicePlaylistManager.GetLoadedPlaylistByName(name);
            return r.ResultType == ActionResultType.OK ? r.Result : null;
        }

        private IAimpPlaylist GetOrCreatePlaylist(string name)
        {
            var pm = Player.ServicePlaylistManager;
            var pl = FindPlaylist(name);
            if (pl == null)
            {
                var c = pm.CreatePlaylist(name, true);
                if (c.ResultType != ActionResultType.OK || c.Result == null) throw new InvalidOperationException("AIMP не создал плейлист (" + c.ResultType + ")");
                return c.Result;
            }
            pl.DeleteAll();
            pm.SetActivePlaylist(pl);
            return pl;
        }

        private void AddToPlaylist(IAimpPlaylist pl, IList<Track> tracks)
        {
            var infos = new List<IAimpFileInfo>();
            foreach (var t in tracks)
            {
                var r = Player.Core.CreateObject<IAimpFileInfo>();
                if (!(r.Result is IAimpFileInfo fi)) continue;
                YandexFileInfoProvider.Fill(fi, t);
                infos.Add(fi);
            }
            const PlaylistFlags flags = PlaylistFlags.NoCheckFormat | PlaylistFlags.NoExpand | PlaylistFlags.NoAsync | PlaylistFlags.FileInfo;
            var res = pl.AddList(infos, flags, PlaylistFilePosition.EndPosition);
            if (res.ResultType != ActionResultType.OK)
            {
                Log.Error("AddList не сработал (" + res.ResultType + "), добавляю по одному");
                foreach (var fi in infos) pl.Add(fi, flags, PlaylistFilePosition.EndPosition);
            }
            foreach (var fi in infos)
            {
                try { fi.Dispose(); } catch { }
            }
        }

        internal void PlayTracks(string name, List<Track> tracks, int start, bool filterAi) =>
            Run(name, () => PlayTracksAsync(name, tracks, start, filterAi));

        private async Task PlayTracksAsync(string name, List<Track> tracks, int start, bool filterAi, bool play = true)
        {
            var startTrack = start >= 0 && start < tracks.Count ? tracks[start] : null;
            var list = tracks.Where(t => t.Available).ToList();
            if (filterAi && Settings.Ai != AiMode.Off && list.Count <= 300)
                list = await Task.Run(() => Api.FilterAi(list));
            if (list.Count == 0)
            {
                Ui.Toast(tracks.Count == 0 ? "Список пуст" : "Нет доступных треков (недоступны или помечены как ИИ)");
                return;
            }
            TrackCache.Put(list);
            var idx = startTrack == null ? 0 : Math.Max(0, list.IndexOf(startTrack));
            await Ui.OnUi(() =>
            {
                var pl = GetOrCreatePlaylist(name);
                AddToPlaylist(pl, list);
                if (!play) return;
                var item = pl.GetItem(idx);
                var played = item.ResultType == ActionResultType.OK && item.Result != null
                    ? Player.ServicePlayer.Play(item.Result)
                    : Player.ServicePlayer.Play(pl);
                if (played.ResultType != ActionResultType.OK) Log.Error("AIMP не начал воспроизведение: " + played.ResultType);
            });
            Log.Info("«" + name + "»: " + list.Count + " треков");
        }

        internal void AppendToActive(List<Track> tracks)
        {
            if (tracks.Count == 0) return;
            Run("Добавление в плейлист", async () =>
            {
                var list = tracks.Where(t => t.Available).ToList();
                list = await Task.Run(() => Api.FilterAi(list));
                TrackCache.Put(list);
                var plName = await Ui.OnUi(() =>
                {
                    var r = Player.ServicePlaylistManager.GetActivePlaylist();
                    var pl = r.ResultType == ActionResultType.OK && r.Result != null ? r.Result : GetOrCreatePlaylist("Яндекс Музыка");
                    AddToPlaylist(pl, list);
                    return pl.Name;
                });
                Ui.Toast("Добавлено треков: " + list.Count + " → «" + plName + "»");
            });
        }

        // ================================================================ разделы

        internal void OpenLikes()
        {
            if (NeedLogin()) return;
            Run("Мне нравится", async () =>
            {
                Ui.Toast("Загружаю «Мне нравится»…");
                var tracks = await Task.Run(() => Api.Likes());
                lock (_likes)
                {
                    _likes.Clear();
                    foreach (var t in tracks) _likes.Add(t.Id);
                }
                // ИИ-пометки для большого списка проверяем по ходу воспроизведения, а не заранее
                await PlayTracksAsync("Яндекс: Мне нравится", tracks, 0, filterAi: true);
            });
        }

        internal void OpenPlaylist(string owner, string kind, string title)
        {
            Run("Плейлист «" + title + "»", async () =>
            {
                Ui.Toast("Загружаю «" + title + "»…");
                var tracks = await Task.Run(() => Api.Playlist(owner, kind));
                await PlayTracksAsync("Яндекс: " + title, tracks, 0, filterAi: true);
            });
        }

        private void OpenChart()
        {
            if (NeedLogin()) return;
            Run("Чарт", async () =>
            {
                Ui.Toast("Загружаю чарт…");
                var chart = await Task.Run(() => Api.Chart());
                await PlayTracksAsync("Яндекс: " + chart.title, chart.tracks, 0, filterAi: true);
            });
        }

        // ================================================================ Моя волна

        private void StartWave()
        {
            if (NeedLogin()) return;
            Run("Моя волна", async () =>
            {
                Ui.Toast("Запускаю «Мою волну»…");
                var tracks = await NextWaveTracks(null, new HashSet<string>());
                if (tracks.Count == 0) { Ui.Toast("«Моя волна» не вернула треков"); return; }
                await PlayTracksAsync(WaveName, tracks, 0, filterAi: false);
                var batch = _waveBatch;
                _ = Task.Run(() => Api.WaveFeedback(batch, "radioStarted"));
            });
        }

        /// <summary>Следующая пачка волны без ИИ-треков и повторов (до трёх попыток).</summary>
        private async Task<List<Track>> NextWaveTracks(string queueId, HashSet<string> have)
        {
            for (var tries = 0; tries < 3; tries++)
            {
                var res = await Task.Run(() => Api.WaveTracks(queueId));
                _waveBatch = res.batchId;
                if (res.tracks.Count == 0) break;
                var ok = res.tracks.Where(t => t.Available && !have.Contains(t.Id)).ToList();
                ok = await Task.Run(() => Api.FilterAi(ok));
                if (ok.Count > 0) return ok;
                queueId = res.tracks[res.tracks.Count - 1].QueueId;
            }
            return new List<Track>();
        }

        private async Task WaveMore()
        {
            if (_waveLoading) return;
            _waveLoading = true;
            try
            {
                var have = new HashSet<string>();
                string lastId = null;
                var found = await Ui.OnUi(() =>
                {
                    var pl0 = FindPlaylist(WaveName);
                    if (pl0 == null) return false;
                    var n = pl0.GetItemCount();
                    for (var i = 0; i < n; i++)
                    {
                        var id = Track.IdFromUri(pl0.GetItem(i).Result?.FileName);
                        if (id == null) continue;
                        have.Add(id);
                        lastId = id;
                    }
                    return true;
                });
                if (!found) return;
                var tracks = await NextWaveTracks(TrackCache.Get(lastId)?.QueueId ?? lastId, have);
                if (tracks.Count == 0) return;
                TrackCache.Put(tracks);
                await Ui.OnUi(() =>
                {
                    var pl = FindPlaylist(WaveName); // за время загрузки плейлист могли закрыть
                    if (pl != null) AddToPlaylist(pl, tracks);
                });
            }
            finally
            {
                _waveLoading = false;
            }
        }

        // ================================================================ качество

        /// <summary>Сменить качество и сразу перезапустить играющий трек Яндекса с той же секунды.</summary>
        internal void SetQuality(Quality q)
        {
            var changed = Settings.Quality != q;
            Settings.Quality = q;
            Settings.Save();
            Api.ForgetLinks();
            TrackBuffer.Forget();
            Log.Info("Качество: " + Settings.QualityName(q));
            if (!changed) return;

            var id = CurrentId();
            IAimpPlaylistItem item = null;
            double pos = 0;
            var playing = false;
            try
            {
                item = Player.ServicePlayer.CurrentPlaylistItem;
                pos = Player.ServicePlayer.Position;
                playing = Player.ServicePlayer.State == AimpPlayerState.Playing;
            }
            catch { }
            if (id == null || item == null || !playing)
            {
                Ui.Toast("Качество: " + Settings.QualityName(q) + "\nСо следующего трека");
                return;
            }
            Ui.Toast("Качество: " + Settings.QualityName(q) + "\nПерезапускаю трек…");
            Run("Смена качества", async () =>
            {
                await Ui.OnUi(() => { Player.ServicePlayer.Play(item); });
                // позицию ставим, когда AIMP откроет новый файл
                for (var i = 0; i < 40; i++)
                {
                    await Task.Delay(250);
                    var ready = await Ui.OnUi(() => CurrentId() == id && Player.ServicePlayer.Duration > 0);
                    if (!ready) continue;
                    if (pos > 1) await Ui.OnUi(() => { Player.ServicePlayer.Position = pos; });
                    break;
                }
                var link = TrackBuffer.LastLink;
                if (link.id == id && link.link != null) Ui.Toast("Играет: " + link.link.Describe());
            });
        }

        // ================================================================ текущий трек

        private string CurrentId()
        {
            try { return Track.IdFromUri(Player.ServicePlayer.CurrentFileInfo?.FileName); }
            catch { return null; }
        }

        private string TrackName(string id)
        {
            var t = TrackCache.Get(id);
            return t == null ? "трек " + id : "«" + t.Display + "»";
        }

        internal async Task SetLike(string id, bool on)
        {
            if (NeedLogin()) return;
            try
            {
                await Task.Run(() => Api.Like(id, on));
                lock (_likes)
                {
                    if (on) _likes.Add(id);
                    else _likes.Remove(id);
                }
                Ui.Toast((on ? "♥ Добавлено в «Мне нравится»:\n" : "Убрано из «Мне нравится»:\n") + TrackName(id));
                HotkeyTip();
            }
            catch (Exception e)
            {
                Log.Error("Лайк " + id, e);
                Ui.Toast("Не получилось: " + e.Message, 5000);
            }
        }

        private void ToggleLikeCurrent()
        {
            var id = CurrentId();
            if (id == null) { Ui.Toast("Сейчас играет не трек из Яндекс Музыки"); return; }
            bool liked;
            lock (_likes) liked = _likes.Contains(id);
            _ = SetLike(id, !liked);
        }

        private void DislikeCurrent()
        {
            var id = CurrentId();
            if (id == null) { Ui.Toast("Сейчас играет не трек из Яндекс Музыки"); return; }
            if (NeedLogin()) return;
            var played = SafePosition();
            var wave = IsWavePlaying();
            Run("Не нравится", async () =>
            {
                await Task.Run(() => Api.Dislike(id));
                lock (_likes) _likes.Remove(id);
                if (wave)
                {
                    var batch = _waveBatch;
                    var q = TrackCache.Get(id)?.QueueId ?? id;
                    _ = Task.Run(() => Api.WaveFeedback(batch, "skip", q, played));
                }
                Ui.Toast("✕ Больше не предложу " + TrackName(id));
                await Ui.OnUi(() => { if (CurrentId() == id) Player.ServicePlayer.GoToNext(); });
            });
        }

        private double SafePosition()
        {
            try { return Player.ServicePlayer.Position; } catch { return 0; }
        }

        private bool IsWavePlaying()
        {
            try
            {
                var r = Player.ServicePlaylistManager.GetPlayingPlaylist();
                return r.ResultType == ActionResultType.OK && r.Result != null && r.Result.Name == WaveName;
            }
            catch { return false; }
        }

        /// <summary>Начался новый трек: пропуск ИИ, подгрузка волны, обложка.</summary>
        internal void OnTrackStarted()
        {
            var id = CurrentId();
            _currentId = id;
            if (id == null) return;
            var wave = false;
            var left = int.MaxValue;
            try
            {
                var r = Player.ServicePlaylistManager.GetPlayingPlaylist();
                if (r.ResultType == ActionResultType.OK && r.Result != null)
                {
                    wave = r.Result.Name == WaveName;
                    left = r.Result.GetItemCount() - 1 - r.Result.PlayingIndex;
                }
            }
            catch { }

            Run("Новый трек", async () =>
            {
                if (wave)
                {
                    var batch = _waveBatch;
                    var q = TrackCache.Get(id)?.QueueId ?? id;
                    _ = Task.Run(() => Api.WaveFeedback(batch, "trackStarted", q));
                }
                if (Settings.Ai != AiMode.Off && Settings.LoggedIn)
                {
                    var lvl = await Task.Run(() => Api.AiLevel(id));
                    if (Api.AiBlocked(lvl) && _currentId == id)
                    {
                        Log.Info("Пропуск ИИ-трека " + id + " (" + lvl + ")");
                        Ui.Toast(TrackName(id) + " — помечен как ИИ, пропускаю");
                        await Ui.OnUi(() => { if (CurrentId() == id) Player.ServicePlayer.GoToNext(); });
                        return;
                    }
                }
                if (wave && left <= 3) await WaveMore();
                if (await TrackCache.LoadCover(id) && _currentId == id)
                {
                    try { await Ui.OnUi(() => { Player.ServicePlayer.CurrentPlaylistItem?.ReloadInfo(); }); }
                    catch (Exception e) { Log.Info("Обложка не обновлена: " + e.Message); }
                }
            });
        }

        /// <summary>
        /// Трек не открылся. Если подряд не открываются несколько треков, останавливаем плеер,
        /// иначе AIMP за секунды пролистает весь плейлист.
        /// </summary>
        internal void NotifyPlaybackError(string id, string message)
        {
            var now = DateTime.UtcNow;
            _failStreak = now - _lastPlaybackError < TimeSpan.FromSeconds(15) ? _failStreak + 1 : 1;
            _lastPlaybackError = now;
            if (_failStreak == 3)
            {
                Log.Error("Три трека подряд не открылись — останавливаю воспроизведение");
                Ui.Post(() => Player.ServicePlayer.Stop());
                Ui.Toast("Треки не открываются, воспроизведение остановлено:\n" + message +
                         "\n\nНастройки → «Самодиагностика и отчёт об ошибке»", 10000);
            }
            else if (_failStreak == 1)
            {
                Ui.Toast("Не удалось открыть " + TrackName(id) + ":\n" + message, 6000);
            }
        }

        /// <summary>Трек успешно открылся — сбрасываем счётчик ошибок.</summary>
        internal void NotifyPlaybackOk() => _failStreak = 0;

        // ================================================================ обновления и диагностика

        /// <summary>
        /// Фоновая проверка: о новой версии — сообщение в углу экрана (не мешает),
        /// по щелчку — окно установки. Об одной версии напоминаем раз за запуск AIMP.
        /// </summary>
        private async Task AutoCheckUpdates()
        {
            try
            {
                var u = await Task.Run(() => Updater.Check(Settings.BetaUpdates));
                Settings.UpdateChecked = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                Settings.Save();
                if (!u.Newer || _updateNotified == u.Version) return;
                _updateNotified = u.Version;
                Log.Info("Доступно обновление " + u.Version);
                Ui.Toast((u.Version.Contains("-") ? "Доступна бета-версия " : "Доступна новая версия ") + u.Version +
                         " (у вас " + BuildInfo.Version + ").\nНажмите здесь, чтобы обновить.", 20000,
                    () => Run("Обновление", () => OfferUpdate(u)));
            }
            catch (Exception e)
            {
                Log.Info("Фоновая проверка обновлений: " + e.Message);
            }
        }

        internal async Task<string> CheckUpdates(bool manual)
        {
            try
            {
                var u = await Task.Run(() => Updater.Check(Settings.BetaUpdates));
                Settings.UpdateChecked = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                Settings.Save();
                if (!u.Newer) return "У вас последняя версия (" + BuildInfo.Version + ")";
                return await OfferUpdate(u);
            }
            catch (Exception e)
            {
                Log.Error("Проверка обновлений", e);
                if (manual) MessageBox.Show("Не удалось обновиться: " + e.Message, "Яндекс Музыка");
                return "Не удалось: " + e.Message;
            }
        }

        /// <summary>Окно «Доступна версия…» с описанием и установкой.</summary>
        private async Task<string> OfferUpdate(UpdateInfo u)
        {
            if (_updateBusy) return "Обновление уже идёт";
            _updateBusy = true;
            try
            {
                var notes = u.Notes.Length > 700 ? u.Notes.Substring(0, 700) + "…" : u.Notes;
                var ans = MessageBox.Show("Доступна версия " + u.Version + " (у вас " + BuildInfo.Version + ").\n\n" + notes +
                                          "\n\nУстановить сейчас? После установки перезапустите AIMP." +
                                          "\n\n♥ Плагин бесплатный — поддержать автора: " + Donate.Boosty,
                    "Яндекс Музыка — обновление", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                if (ans != DialogResult.Yes) return "Обновление " + u.Version + " отложено — напомню при следующем запуске AIMP";
                Ui.Toast("Скачиваю версию " + u.Version + "…");
                try { await Task.Run(() => Updater.Install(u)); }
                catch (Exception e)
                {
                    Log.Error("Установка обновления " + u.Version, e);
                    MessageBox.Show("Не удалось установить " + u.Version + ": " + e.Message + "\n\nМожно скачать вручную: " + u.PageUrl, "Яндекс Музыка");
                    return "Не удалось: " + e.Message;
                }
                _updateNotified = u.Version;
                MessageBox.Show("Версия " + u.Version + " установлена. Перезапустите AIMP, чтобы она заработала.", "Яндекс Музыка");
                return "Установлена " + u.Version + " — перезапустите AIMP";
            }
            finally
            {
                _updateBusy = false;
            }
        }

        internal async Task<string> BuildReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine("Яндекс Музыка для AIMP " + BuildInfo.Version + " (" + Updater.Arch + ")");
            sb.AppendLine("AIMP " + AimpVersionText());
            sb.AppendLine("Windows: " + Environment.OSVersion.VersionString + (Environment.Is64BitOperatingSystem ? " x64" : " x86") + ", CLR " + Environment.Version);
            sb.AppendLine("Вход: " + (Settings.LoggedIn ? "да" : "нет") + ", Плюс: " + (Settings.HasPlus ? "есть" : "нет"));
            sb.AppendLine("Качество: " + Settings.QualityName(Settings.Quality) + ", ИИ-фильтр: " + Settings.Ai + ", автообновление: " + (Settings.AutoUpdate ? "да" : "нет") + (Settings.BetaUpdates ? " (бета)" : ""));
            sb.AppendLine();
            sb.AppendLine("— Проверки");

            async Task Step(string name, Func<Task<string>> f)
            {
                var sw = Stopwatch.StartNew();
                try
                {
                    var r = await Task.Run(f);
                    sb.AppendLine(name + ": OK, " + sw.ElapsedMilliseconds + " мс" + (string.IsNullOrEmpty(r) ? "" : " — " + r));
                }
                catch (Exception e)
                {
                    sb.AppendLine(name + ": ОШИБКА — " + e.Message);
                }
            }

            await Step("Яндекс API (api.music.yandex.net)", async () =>
            {
                using (var r = await YandexApi.Send(new HttpRequestMessage(HttpMethod.Get, "https://api.music.yandex.net/"), 10))
                    return "HTTP " + (int)r.StatusCode;
            });
            if (Settings.LoggedIn)
            {
                await Step("Аккаунт", async () => { await Api.RefreshAccount(); return Settings.HasPlus ? "Плюс есть" : "без Плюса"; });
                string testId = null;
                await Step("Чарт", async () =>
                {
                    var c = await Api.Chart();
                    testId = c.tracks.FirstOrDefault(t => t.Available)?.Id;
                    return c.tracks.Count + " треков";
                });
                if (testId != null)
                {
                    string url = null;
                    await Step("Ссылка на файл трека", async () =>
                    {
                        var l = await Api.ResolveUrl(testId);
                        url = l.Url;
                        return l.Describe();
                    });
                    if (url != null)
                        await Step("Загрузка файла (64 КБ)", async () =>
                        {
                            var req = new HttpRequestMessage(HttpMethod.Get, url);
                            req.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(0, 65535);
                            using (var r = await YandexApi.Send(req, 20))
                            {
                                var b = await r.Content.ReadAsByteArrayAsync();
                                return "HTTP " + (int)r.StatusCode + ", " + b.Length + " байт";
                            }
                        });
                    await Step("Пометки ИИ", async () => { var l = await Api.AiLevel(testId); return l == "" ? "нет пометки" : l; });
                }
            }
            await Step("GitHub (обновления)", async () =>
            {
                var u = await Updater.Check(Settings.BetaUpdates);
                return "последняя версия " + (u.Version == "" ? "—" : u.Version) + (u.Newer ? " (новее вашей)" : "");
            });
            var last = TrackBuffer.LastLink;
            if (last.link != null) sb.AppendLine("Последний открытый трек " + last.id + ": " + last.link.Describe());
            sb.AppendLine();
            sb.AppendLine("— Журнал (последние 80 строк)");
            sb.AppendLine(Log.Tail(80));
            return sb.ToString();
        }

        // ================================================================ события AIMP

        private sealed class MessageHook : IAimpMessageHook
        {
            private readonly Plugin _p;
            public MessageHook(Plugin p) { _p = p; }

            public AimpActionResult CoreMessage(AimpCoreMessageType message, int param1, IntPtr param2)
            {
                if (message == AimpCoreMessageType.EventStreamStart)
                    Ui.Post(_p.OnTrackStarted);
                return new AimpActionResult(ActionResultType.OK);
            }
        }
    }
}
