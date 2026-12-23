using System;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace AimpYandexMusic
{
    /// <summary>
    /// Поддержать автора: Boosty и USDT. Те же реквизиты, что в Qwidamp
    /// (anridro/qwidamp: app.js и browser/common/options.js) — меняете там, поменяйте и здесь.
    /// </summary>
    internal static class Donate
    {
        public const string Boosty = "https://boosty.to/anridro";
        public const string QwidampUrl = "https://github.com/anridro/qwidamp";
        public const string Why = "Плагин бесплатный, без рекламы и с открытым кодом. Ваша поддержка помогает развивать его и Qwidamp — " +
                                  "это время на новые функции и исправления.";

        internal sealed class Wallet
        {
            public string Net, Note, Address, Qr;
            public int Size;
        }

        public static readonly Wallet[] Wallets =
        {
            new Wallet { Net = "TRON (TRC20)", Note = "комиссия ниже", Address = "TPWYFSkfRvgfuWxnu4uxaJnJhthtBYAEPG", Size = 29,
                Qr = "M0 0h7v1h-7zM9 0h1v1h-1zM12 0h2v1h-2zM16 0h4v1h-4zM22 0h7v1h-7zM0 1h1v1h-1zM6 1h1v1h-1zM8 1h4v1h-4zM14 1h3v1h-3zM18 1h2v1h-2zM22 1h1v1h-1zM28 1h1v1h-1zM0 2h1v1h-1zM2 2h3v1h-3zM6 2h1v1h-1zM9 2h1v1h-1zM11 2h4v1h-4zM16 2h1v1h-1zM18 2h3v1h-3zM22 2h1v1h-1zM24 2h3v1h-3zM28 2h1v1h-1zM0 3h1v1h-1zM2 3h3v1h-3zM6 3h1v1h-1zM9 3h2v1h-2zM12 3h4v1h-4zM17 3h2v1h-2zM22 3h1v1h-1zM24 3h3v1h-3zM28 3h1v1h-1zM0 4h1v1h-1zM2 4h3v1h-3zM6 4h1v1h-1zM8 4h1v1h-1zM11 4h2v1h-2zM14 4h1v1h-1zM17 4h2v1h-2zM22 4h1v1h-1zM24 4h3v1h-3zM28 4h1v1h-1zM0 5h1v1h-1zM6 5h1v1h-1zM9 5h5v1h-5zM19 5h2v1h-2zM22 5h1v1h-1zM28 5h1v1h-1zM0 6h7v1h-7zM8 6h1v1h-1zM10 6h1v1h-1zM12 6h1v1h-1zM14 6h1v1h-1zM16 6h1v1h-1zM18 6h1v1h-1zM20 6h1v1h-1zM22 6h7v1h-7zM9 7h1v1h-1zM11 7h4v1h-4zM16 7h2v1h-2zM19 7h1v1h-1zM0 8h1v1h-1zM2 8h1v1h-1zM4 8h1v1h-1zM6 8h1v1h-1zM10 8h2v1h-2zM14 8h4v1h-4zM20 8h1v1h-1zM24 8h1v1h-1zM27 8h1v1h-1zM0 9h2v1h-2zM4 9h1v1h-1zM7 9h2v1h-2zM10 9h3v1h-3zM14 9h2v1h-2zM20 9h1v1h-1zM22 9h1v1h-1zM25 9h2v1h-2zM0 10h1v1h-1zM6 10h5v1h-5zM12 10h2v1h-2zM18 10h1v1h-1zM20 10h3v1h-3zM25 10h4v1h-4zM1 11h3v1h-3zM5 11h1v1h-1zM7 11h3v1h-3zM12 11h1v1h-1zM16 11h2v1h-2zM19 11h1v1h-1zM28 11h1v1h-1zM1 12h1v1h-1zM3 12h2v1h-2zM6 12h1v1h-1zM9 12h1v1h-1zM16 12h2v1h-2zM19 12h1v1h-1zM21 12h2v1h-2zM26 12h3v1h-3zM0 13h1v1h-1zM3 13h1v1h-1zM8 13h1v1h-1zM10 13h2v1h-2zM13 13h1v1h-1zM15 13h4v1h-4zM20 13h1v1h-1zM1 14h2v1h-2zM4 14h1v1h-1zM6 14h1v1h-1zM9 14h1v1h-1zM12 14h1v1h-1zM14 14h1v1h-1zM16 14h1v1h-1zM21 14h3v1h-3zM27 14h2v1h-2zM2 15h4v1h-4zM7 15h1v1h-1zM9 15h7v1h-7zM17 15h1v1h-1zM19 15h2v1h-2zM22 15h1v1h-1zM27 15h1v1h-1zM0 16h1v1h-1zM2 16h1v1h-1zM4 16h1v1h-1zM6 16h1v1h-1zM9 16h4v1h-4zM14 16h1v1h-1zM17 16h1v1h-1zM21 16h2v1h-2zM25 16h2v1h-2zM28 16h1v1h-1zM14 17h3v1h-3zM20 17h1v1h-1zM22 17h1v1h-1zM25 17h1v1h-1zM0 18h1v1h-1zM3 18h1v1h-1zM5 18h3v1h-3zM10 18h1v1h-1zM12 18h2v1h-2zM18 18h1v1h-1zM20 18h1v1h-1zM25 18h1v1h-1zM27 18h2v1h-2zM1 19h2v1h-2zM4 19h1v1h-1zM7 19h2v1h-2zM11 19h2v1h-2zM15 19h3v1h-3zM19 19h3v1h-3zM27 19h1v1h-1zM0 20h1v1h-1zM3 20h1v1h-1zM5 20h3v1h-3zM11 20h2v1h-2zM16 20h2v1h-2zM20 20h5v1h-5zM27 20h2v1h-2zM8 21h1v1h-1zM10 21h1v1h-1zM12 21h2v1h-2zM15 21h4v1h-4zM20 21h1v1h-1zM24 21h3v1h-3zM0 22h7v1h-7zM9 22h1v1h-1zM12 22h1v1h-1zM14 22h1v1h-1zM19 22h2v1h-2zM22 22h1v1h-1zM24 22h2v1h-2zM27 22h2v1h-2zM0 23h1v1h-1zM6 23h1v1h-1zM9 23h1v1h-1zM11 23h1v1h-1zM13 23h3v1h-3zM17 23h1v1h-1zM19 23h2v1h-2zM24 23h1v1h-1zM27 23h2v1h-2zM0 24h1v1h-1zM2 24h3v1h-3zM6 24h1v1h-1zM8 24h2v1h-2zM11 24h2v1h-2zM14 24h1v1h-1zM16 24h1v1h-1zM20 24h5v1h-5zM28 24h1v1h-1zM0 25h1v1h-1zM2 25h3v1h-3zM6 25h1v1h-1zM9 25h1v1h-1zM13 25h5v1h-5zM24 25h1v1h-1zM27 25h2v1h-2zM0 26h1v1h-1zM2 26h3v1h-3zM6 26h1v1h-1zM8 26h2v1h-2zM11 26h3v1h-3zM17 26h4v1h-4zM23 26h2v1h-2zM28 26h1v1h-1zM0 27h1v1h-1zM6 27h1v1h-1zM9 27h3v1h-3zM14 27h2v1h-2zM17 27h1v1h-1zM20 27h1v1h-1zM22 27h3v1h-3zM27 27h1v1h-1zM0 28h7v1h-7zM8 28h1v1h-1zM10 28h3v1h-3zM15 28h1v1h-1zM19 28h2v1h-2zM24 28h5v1h-5z" },
            new Wallet { Net = "Ethereum (ERC20)", Note = "", Address = "0x0c62fCa2812d196F8502415bE695035ac796d2B2", Size = 29,
                Qr = "M0 0h7v1h-7zM11 0h4v1h-4zM19 0h1v1h-1zM22 0h7v1h-7zM0 1h1v1h-1zM6 1h1v1h-1zM9 1h1v1h-1zM12 1h1v1h-1zM15 1h2v1h-2zM22 1h1v1h-1zM28 1h1v1h-1zM0 2h1v1h-1zM2 2h3v1h-3zM6 2h1v1h-1zM8 2h2v1h-2zM14 2h1v1h-1zM16 2h1v1h-1zM18 2h2v1h-2zM22 2h1v1h-1zM24 2h3v1h-3zM28 2h1v1h-1zM0 3h1v1h-1zM2 3h3v1h-3zM6 3h1v1h-1zM8 3h2v1h-2zM12 3h2v1h-2zM15 3h4v1h-4zM20 3h1v1h-1zM22 3h1v1h-1zM24 3h3v1h-3zM28 3h1v1h-1zM0 4h1v1h-1zM2 4h3v1h-3zM6 4h1v1h-1zM8 4h1v1h-1zM10 4h3v1h-3zM14 4h1v1h-1zM19 4h1v1h-1zM22 4h1v1h-1zM24 4h3v1h-3zM28 4h1v1h-1zM0 5h1v1h-1zM6 5h1v1h-1zM8 5h2v1h-2zM11 5h1v1h-1zM13 5h4v1h-4zM18 5h1v1h-1zM22 5h1v1h-1zM28 5h1v1h-1zM0 6h7v1h-7zM8 6h1v1h-1zM10 6h1v1h-1zM12 6h1v1h-1zM14 6h1v1h-1zM16 6h1v1h-1zM18 6h1v1h-1zM20 6h1v1h-1zM22 6h7v1h-7zM8 7h1v1h-1zM0 8h1v1h-1zM2 8h5v1h-5zM9 8h1v1h-1zM11 8h1v1h-1zM13 8h3v1h-3zM17 8h2v1h-2zM20 8h1v1h-1zM22 8h5v1h-5zM2 9h3v1h-3zM8 9h2v1h-2zM12 9h1v1h-1zM16 9h1v1h-1zM19 9h1v1h-1zM22 9h1v1h-1zM24 9h1v1h-1zM27 9h2v1h-2zM1 10h8v1h-8zM10 10h1v1h-1zM12 10h1v1h-1zM14 10h3v1h-3zM20 10h2v1h-2zM23 10h4v1h-4zM0 11h1v1h-1zM2 11h1v1h-1zM4 11h2v1h-2zM7 11h4v1h-4zM15 11h1v1h-1zM20 11h3v1h-3zM24 11h1v1h-1zM27 11h1v1h-1zM2 12h1v1h-1zM4 12h6v1h-6zM11 12h3v1h-3zM15 12h1v1h-1zM17 12h1v1h-1zM20 12h1v1h-1zM23 12h1v1h-1zM25 12h3v1h-3zM1 13h1v1h-1zM3 13h3v1h-3zM7 13h2v1h-2zM10 13h3v1h-3zM14 13h1v1h-1zM16 13h1v1h-1zM18 13h2v1h-2zM21 13h2v1h-2zM24 13h2v1h-2zM28 13h1v1h-1zM0 14h2v1h-2zM3 14h1v1h-1zM5 14h2v1h-2zM9 14h5v1h-5zM15 14h4v1h-4zM24 14h1v1h-1zM26 14h2v1h-2zM5 15h1v1h-1zM7 15h4v1h-4zM15 15h2v1h-2zM18 15h1v1h-1zM21 15h1v1h-1zM27 15h1v1h-1zM1 16h1v1h-1zM3 16h1v1h-1zM6 16h1v1h-1zM8 16h2v1h-2zM12 16h1v1h-1zM14 16h3v1h-3zM19 16h3v1h-3zM23 16h1v1h-1zM25 16h4v1h-4zM0 17h1v1h-1zM3 17h3v1h-3zM7 17h1v1h-1zM10 17h3v1h-3zM18 17h2v1h-2zM22 17h1v1h-1zM24 17h1v1h-1zM28 17h1v1h-1zM0 18h1v1h-1zM2 18h2v1h-2zM5 18h2v1h-2zM9 18h1v1h-1zM11 18h1v1h-1zM13 18h1v1h-1zM15 18h2v1h-2zM21 18h1v1h-1zM26 18h1v1h-1zM0 19h1v1h-1zM2 19h4v1h-4zM11 19h1v1h-1zM19 19h2v1h-2zM24 19h2v1h-2zM27 19h1v1h-1zM0 20h1v1h-1zM2 20h1v1h-1zM4 20h4v1h-4zM11 20h1v1h-1zM13 20h1v1h-1zM15 20h4v1h-4zM20 20h5v1h-5zM26 20h2v1h-2zM8 21h3v1h-3zM14 21h1v1h-1zM20 21h1v1h-1zM24 21h2v1h-2zM28 21h1v1h-1zM0 22h7v1h-7zM13 22h1v1h-1zM15 22h1v1h-1zM17 22h1v1h-1zM20 22h1v1h-1zM22 22h1v1h-1zM24 22h1v1h-1zM26 22h2v1h-2zM0 23h1v1h-1zM6 23h1v1h-1zM8 23h1v1h-1zM15 23h1v1h-1zM18 23h3v1h-3zM24 23h2v1h-2zM27 23h2v1h-2zM0 24h1v1h-1zM2 24h3v1h-3zM6 24h1v1h-1zM8 24h3v1h-3zM12 24h1v1h-1zM15 24h4v1h-4zM20 24h5v1h-5zM27 24h2v1h-2zM0 25h1v1h-1zM2 25h3v1h-3zM6 25h1v1h-1zM8 25h2v1h-2zM12 25h2v1h-2zM17 25h1v1h-1zM20 25h2v1h-2zM23 25h1v1h-1zM27 25h2v1h-2zM0 26h1v1h-1zM2 26h3v1h-3zM6 26h1v1h-1zM8 26h1v1h-1zM10 26h4v1h-4zM15 26h2v1h-2zM18 26h2v1h-2zM22 26h1v1h-1zM24 26h4v1h-4zM0 27h1v1h-1zM6 27h1v1h-1zM9 27h1v1h-1zM11 27h6v1h-6zM19 27h7v1h-7zM27 27h1v1h-1zM0 28h7v1h-7zM8 28h3v1h-3zM13 28h6v1h-6zM24 28h1v1h-1zM26 28h1v1h-1z" }
        };

        /// <summary>QR-код из той же записи, что в Qwidamp («M x y h w v1 h-w z» — чёрные полоски).</summary>
        public static Bitmap QrImage(Wallet w, int scale)
        {
            const int quiet = 2;
            var side = (w.Size + quiet * 2) * scale;
            var bmp = new Bitmap(side, side);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White);
                foreach (Match m in Regex.Matches(w.Qr, @"M(\d+) (\d+)h(\d+)"))
                {
                    var x = int.Parse(m.Groups[1].Value);
                    var y = int.Parse(m.Groups[2].Value);
                    var len = int.Parse(m.Groups[3].Value);
                    g.FillRectangle(Brushes.Black, (x + quiet) * scale, (y + quiet) * scale, len * scale, scale);
                }
            }
            return bmp;
        }
    }

    internal sealed class DonateForm : BaseForm
    {
        public DonateForm() : base("♥ Поддержать автора", 560, 470)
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
                Text = "Или переводом USDT — наведите камеру кошелька на QR-код или скопируйте адрес:" });
            foreach (var w in Donate.Wallets)
            {
                var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 8, 0, 0) };
                row.Controls.Add(new PictureBox { Image = Donate.QrImage(w, 4), SizeMode = PictureBoxSizeMode.AutoSize });
                var col = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
                col.Controls.Add(new Label { AutoSize = true, Font = Ui.Font(9.5f, FontStyle.Bold),
                    Text = "USDT · " + w.Net + (w.Note == "" ? "" : "  (" + w.Note + ")") });
                col.Controls.Add(new TextBox { Text = w.Address, ReadOnly = true, Width = 330, Font = new Font("Consolas", 9f) });
                var addr = w.Address;
                col.Controls.Add(Btn("Скопировать адрес", (s, e) => { Clipboard.SetText(addr); Ui.Toast("Адрес " + w.Net + " скопирован"); }));
                row.Controls.Add(col);
                p.Controls.Add(row);
            }
            p.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(520, 0), ForeColor = Color.Firebrick, Margin = new Padding(4, 12, 4, 4),
                Text = "Отправляйте только USDT и только в той сети, чей адрес выбрали, — иначе перевод потеряется." });
            Controls.Add(p);
        }
    }
}
