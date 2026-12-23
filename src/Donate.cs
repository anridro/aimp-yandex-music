using System;
using System.Drawing;
using System.Windows.Forms;

namespace AimpYandexMusic
{
    /// <summary>
    /// Поддержать автора: Boosty и ссылка на адреса USDT в README (как в Qwidamp:
    /// anridro/qwidamp, app.js и browser/common/options.js).
    /// </summary>
    internal static class Donate
    {
        public const string Boosty = "https://boosty.to/anridro";
        public const string QwidampUrl = "https://github.com/anridro/qwidamp";
        public const string Why = "Плагин бесплатный, без рекламы и с открытым кодом. Ваша поддержка помогает развивать его и Qwidamp — " +
                                  "это время на новые функции и исправления.";

        /// <summary>Адреса USDT в плагине не храним: они меняются, а старые версии живут долго. Актуальные — в README.</summary>
        public const string CryptoUrl = "https://github.com/anridro/aimp-yandex-music/blob/main/README.ru.md#поддержать-проект";
    }

    internal sealed class DonateForm : BaseForm
    {
        public DonateForm() : base("♥ Поддержать автора", 560, 300)
        {
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            var p = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, Padding = new Padding(14), WrapContents = false, AutoScroll = true };
            // «Qwidamp» в тексте — ссылка на проект
            var why = new LinkLabel { AutoSize = true, MaximumSize = new Size(520, 0), Text = Donate.Why };
            var at = Donate.Why.IndexOf("Qwidamp", StringComparison.Ordinal);
            if (at >= 0) why.LinkArea = new LinkArea(at, "Qwidamp".Length);
            else why.LinkArea = new LinkArea(0, 0);
            why.LinkClicked += (s, e) => Ui.OpenUrl(Donate.QwidampUrl);
            p.Controls.Add(why);
            p.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(520, 0), ForeColor = SystemColors.GrayText,
                Text = "Qwidamp — плеер Яндекс Музыки в интерфейсе Winamp для Android, Windows и браузеров." });
            var boosty = Btn("♥ Поддержать на Boosty", (s, e) => Ui.OpenUrl(Donate.Boosty));
            boosty.Font = Ui.Font(10f, FontStyle.Bold);
            boosty.Margin = new Padding(4, 12, 4, 12);
            p.Controls.Add(boosty);
            p.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(520, 0), ForeColor = SystemColors.GrayText,
                Text = "Или переводом USDT (TRON TRC20 или Ethereum ERC20). Актуальные адреса кошельков — на странице проекта на GitHub:" });
            p.Controls.Add(Btn("Адреса USDT на GitHub", (s, e) => Ui.OpenUrl(Donate.CryptoUrl)));
            Controls.Add(p);
        }
    }
}
